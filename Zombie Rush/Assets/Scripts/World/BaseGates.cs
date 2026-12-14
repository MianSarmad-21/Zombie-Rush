using System;
using System.Collections;
using UnityEngine;
using ZombieRush.Audio;
using ZombieRush.Core;
using ZombieRush.Data;
using ZombieRush.Player;

namespace ZombieRush.World
{
    public enum GatePhase : byte { Idle, Open, Sealed }

    /// The base gates (BaseGatesConfig). Idle until the fight starts (players gear up freely), then open for a set time
    /// before each wave and sealed while it runs:
    ///   - a player outside at the seal is locked out (PlayerHealth.LockedOut): walking into the zone puts them back out;
    ///   - if any living player is inside at the seal, the fence power fails for that wave (PowerDown): the base protects
    ///     nobody, firing is allowed in it, zombies walk in (SafeBase.Powered, ZombieAI, PowerFence, GateCurrent);
    ///   - clearing the wave opens the gates again and brings the power back.
    /// The host runs the timer (WaveManager calls OpenFor); MatchNet passes each change to everyone else (Apply).
    public class BaseGates : MonoBehaviour
    {
        public static BaseGates Instance { get; private set; }

        public BaseGatesConfig config;
        public SafeBase safeBase;

        /// Host only: phase, power down, seconds left. MatchNet sends it on.
        public static event Action<GatePhase, bool, float> OnServerStateChanged;

        public static bool Active => Instance != null && Instance.config != null && Instance.config.gatesEnabled;
        public static bool PowerIsDown => Active && Instance.PowerDown;

        public GatePhase Phase { get; private set; }
        public bool PowerDown { get; private set; }
        /// Time.time the power failed (lamp stutter starts here).
        public float PowerFailedAt { get; private set; } = float.NegativeInfinity;
        public float SecondsLeft => Phase == GatePhase.Open ? Mathf.Max(0f, closesAt - Time.time) : 0f;
        /// The closing seconds of an open window, or (pit stop) the base power running low with someone inside.
        public bool Warning => config != null && (Phase == GatePhase.Open && SecondsLeft <= config.warnSeconds || LowPower);

        /// Pit stop: base power left (1 = full). The host runs the meter; with squads hidden it is not sent to others yet.
        public float PowerShare => config != null && config.pitStop ? Mathf.Clamp01(power / Mathf.Max(0.01f, config.powerSeconds)) : 1f;
        /// Pit stop: the power is low and someone is inside the base during a wave.
        public bool LowPower => config != null && config.pitStop && Phase == GatePhase.Sealed && !PowerDown && someoneInside
                                && PowerShare <= config.lowPowerShare;
        public bool PitStop => config != null && config.pitStop;

        float power = float.MaxValue;
        bool someoneInside, localWasInside;
        float nextPitStopNotice, nextLowAlarm;

        float closesAt;
        int lastAlarmSecond = -1;
        bool haveBreach; Vector3 breach;
        readonly System.Collections.Generic.Dictionary<PlayerHealth, float> highSince = new System.Collections.Generic.Dictionary<PlayerHealth, float>();
        float nextClimb;

        /// While the fence power is down and `target` is inside the base: the walkable spot at the gate zombies route to
        /// (the walk map does not cover the base). From there they walk straight in (ZombieAI).
        public static bool TryBreachPoint(Vector3 target, out Vector3 point)
        {
            point = default;
            if (!PowerIsDown || Instance.safeBase == null || !Instance.safeBase.Contains(target)) return false;
            var g = Instance;
            if (!g.haveBreach) g.haveBreach = g.FindBreach(out g.breach);
            point = g.breach;
            return g.haveBreach;
        }

        /// Host, power down: a player out of reach up high in the base (roof, helipad) for roofClimbDelay gets zombies
        /// climbing out onto the deck near them (ZombieSpawnRise), roofClimbers at a time every roofClimbCooldown.
        void RoofClimbers()
        {
            if (!TryBreachPoint(safeBase.Center, out var gate)) return;
            float now = Time.time;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null) continue;
                bool high = !p.IsDead && safeBase.Contains(p.transform.position) && p.transform.position.y - gate.y > config.roofHeight;
                if (!high) { highSince.Remove(p); continue; }
                if (!highSince.TryGetValue(p, out float since)) { highSince[p] = now; continue; }
                if (now - since < config.roofClimbDelay || now < nextClimb) continue;
                nextClimb = now + config.roofClimbCooldown;
                int sent = 0;
                foreach (var z in ZombieRush.Zombie.ZombieHealth.Active)
                {
                    if (sent >= config.roofClimbers) break;
                    if (z == null || z.IsDead || !z.isActiveAndEnabled) continue;
                    var ai = z.GetComponent<ZombieRush.Zombie.ZombieAI>();
                    var rise = z.GetComponent<ZombieRush.Zombie.ZombieSpawnRise>();
                    if (ai == null || !ai.enabled || rise == null) continue;   // still rising, or not a hunter
                    if (Vector3.Distance(z.transform.position, p.transform.position) <= config.roofLeaveNear) continue;
                    if (!TryDeckSpot(p.transform.position, out var spot)) break;
                    rise.Begin(spot);
                    sent++;
                }
            }
        }

        /// A clear spot on the player's deck, roofClimbDistance from them.
        bool TryDeckSpot(Vector3 player, out Vector3 spot)
        {
            spot = default;
            float tol = config.roofSurfaceTolerance;
            for (int i = 0; i < config.roofSpotTries; i++)
            {
                float r = UnityEngine.Random.Range(config.roofClimbDistance.x, config.roofClimbDistance.y);
                Vector3 p = player + Quaternion.Euler(0f, UnityEngine.Random.value * 360f, 0f) * Vector3.forward * r;
                if (!Physics.Raycast(p + Vector3.up * (tol + 1f), Vector3.down, out var hit, tol * 2f + 1f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) continue;
                if (Mathf.Abs(hit.point.y - player.y) > tol || hit.normal.y < 0.8f) continue;
                if (Physics.CheckCapsule(hit.point + Vector3.up * 0.5f, hit.point + Vector3.up * 1.6f, 0.35f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) continue;
                spot = hit.point;
                return true;
            }
            return false;
        }

        bool FindBreach(out Vector3 point)
        {
            point = default;
            var exit = safeBase.transform.Find(config.exitMarkerName);
            if (exit == null || safeBase.playerStart == null || !ArenaNavMesh.Ready) return false;
            Vector3 dir = exit.position - safeBase.playerStart.position; dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) return false;
            dir.Normalize();
            for (float d = 0f; d <= config.breachSearch; d += Mathf.Max(0.1f, config.breachStep))
                if (ArenaNavMesh.TrySnap(exit.position + dir * d, out point, config.breachStep)) return true;
            return false;
        }
        float nextLockedNotice;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            if (safeBase == null) safeBase = GetComponent<SafeBase>();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ---- host

        /// Host: open the gates for `seconds`, then seal them (and fail the power if anyone is still inside).
        public IEnumerator OpenFor(float seconds)
        {
            SetState(GatePhase.Open, false, seconds);
            while (Time.time < closesAt) yield return null;
            SetState(GatePhase.Sealed, AnyoneInside(), 0f);
        }

        /// Host: seal the gates now, with no open window first (and fail the power if anyone is inside).
        public void SealNow() => SetState(GatePhase.Sealed, !PitStop && AnyoneInside(), 0f);

        bool AnyoneInside()
        {
            if (safeBase == null) return false;
            foreach (var p in PlayerHealth.All)
                if (p != null && !p.IsDead && safeBase.Contains(p.transform.position)) return true;
            return false;
        }

        void SetState(GatePhase phase, bool powerDown, float seconds)
        {
            Apply(phase, powerDown, seconds);
            OnServerStateChanged?.Invoke(phase, powerDown, seconds);
        }

        // ---- every machine

        /// Takes a gate state (the host's own, or one MatchNet passed on).
        public void Apply(GatePhase phase, bool powerDown, float secondsLeft)
        {
            var prev = Phase;
            bool wasDown = PowerDown;
            Phase = phase;
            PowerDown = phase == GatePhase.Sealed && powerDown;
            closesAt = Time.time + Mathf.Max(0f, secondsLeft);
            lastAlarmSecond = -1;
            if (config == null) return;

            if (phase == GatePhase.Open && prev != GatePhase.Open)
            {
                foreach (var p in PlayerHealth.All) if (p != null) p.LockedOut = false;
                GameEvents.RaiseNotice(config.noticeOpenTitle, string.Format(config.noticeOpenSub, Mathf.RoundToInt(secondsLeft)));
            }
            else if (phase == GatePhase.Sealed && prev != GatePhase.Sealed && config.pitStop)
            {
                // pit stop: nobody is locked out; the gates stay a door for players, the power meter does the rest
                foreach (var p in PlayerHealth.All) if (p != null) p.LockedOut = false;
                if (power == float.MaxValue) power = config.powerSeconds;
            }
            else if (phase == GatePhase.Sealed && prev != GatePhase.Sealed)
            {
                // everyone outside the zone right now stays out until the wave is cleared
                foreach (var p in PlayerHealth.All)
                    if (p != null && !p.IsDead) p.LockedOut = safeBase == null || !safeBase.Contains(p.transform.position);
                if (PowerDown) GameEvents.RaiseNotice(config.noticePowerTitle, config.noticePowerSub);
                else GameEvents.RaiseNotice(config.noticeSealedTitle, config.noticeSealedSub);
                nextLockedNotice = Time.time + config.lockedNoticeCooldown;
            }
            if (config.pitStop && phase == GatePhase.Sealed && prev == GatePhase.Sealed && wasDown && !PowerDown)
                GameEvents.RaiseNotice(config.noticePowerBackTitle, config.noticePowerBackSub);
            if (config.pitStop && PowerDown && !wasDown) GameEvents.RaiseNotice(config.noticePowerTitle, config.noticePowerSub);

            if (PowerDown && !wasDown)
            {
                PowerFailedAt = Time.time;
                if (config.powerDown != null) SoundManager.PlayUI(config.powerDown, config.powerDownVolume);
            }
        }

        /// Pit stop, every frame: the power meter (host decides failure and restore), the walk-in reminder and the
        /// low-power alarm for the local player.
        void PitStopTick()
        {
            if (power == float.MaxValue) power = config.powerSeconds;
            someoneInside = AnyoneInside();
            bool wave = Phase == GatePhase.Sealed;
            if (ZombieRush.Net.NetSession.IsServer || !ZombieRush.Net.NetSession.IsRunning)
            {
                if (wave && someoneInside && !PowerDown) power = Mathf.Max(0f, power - Time.deltaTime);
                else if (!someoneInside || !wave) power = Mathf.Min(config.powerSeconds, power + config.rechargePerSecond * Time.deltaTime);
                if (wave && !PowerDown && power <= 0f) SetState(GatePhase.Sealed, true, 0f);
                else if (wave && PowerDown && !someoneInside && PowerShare >= config.restoreShare) SetState(GatePhase.Sealed, false, 0f);
            }

            var local = PlayerHealth.Instance;
            bool localInside = local != null && !local.IsDead && safeBase != null && safeBase.Contains(local.transform.position);
            if (wave && localInside && !localWasInside && !PowerDown && Time.time >= nextPitStopNotice)
            {
                nextPitStopNotice = Time.time + config.pitStopNoticeGap;
                GameEvents.RaiseNotice(config.noticePitStopTitle, config.noticePitStopSub);
            }
            localWasInside = localInside;
            if (LowPower && localInside && config.alarm != null && Time.time >= nextLowAlarm)
            {
                nextLowAlarm = Time.time + 1f;
                SoundManager.PlayUI(config.alarm, config.alarmVolume);
            }
        }

        void Update()
        {
            if (!Active) return;
            if (PowerDown && ZombieRush.Net.NetSession.IsServer) RoofClimbers();
            if (config.pitStop) { PitStopTick(); return; }

            // closing alarm: one whoop a second through the warning
            if (Warning && config.alarm != null)
            {
                int s = Mathf.CeilToInt(SecondsLeft);
                if (s != lastAlarmSecond && s > 0) { lastAlarmSecond = s; SoundManager.PlayUI(config.alarm, config.alarmVolume); }
            }

            // a locked-out player can't walk back in: put them back outside the zone's edge
            var local = PlayerHealth.Instance;
            if (Phase != GatePhase.Sealed || local == null || local.IsDead || !local.LockedOut || safeBase == null) return;
            var pos = local.transform.position;
            if (!safeBase.Contains(pos)) return;
            // straight to the ground just past the edge (a walk could be stopped by the wall when deep inside)
            var to = safeBase.EdgePoint(pos, config.pushOutside);
            if (Physics.Raycast(to + Vector3.up * config.groundProbeHeight, Vector3.down, out var ground, config.groundProbeHeight * 2f,
                                ~0, QueryTriggerInteraction.Ignore))
                to.y = ground.point.y + config.groundLift;
            var cc = local.GetComponent<CharacterController>();
            bool had = cc != null && cc.enabled;
            if (had) cc.enabled = false;
            local.transform.position = to;
            if (had) cc.enabled = true;
            if (Time.time >= nextLockedNotice)
            {
                nextLockedNotice = Time.time + config.lockedNoticeCooldown;
                GameEvents.RaiseNotice(config.noticeLockedTitle, config.noticeLockedSub);
            }
        }
    }
}
