using System.Collections.Generic;
using UnityEngine;
using ZombieRush.Audio;
using ZombieRush.Core;
using ZombieRush.Data;
using ZombieRush.Effects;
using ZombieRush.Player;

namespace ZombieRush.World
{
    /// One gate's current: jagged arcs jumping between the two gate pylons, a glow and a hum. While it is live a player
    /// can't walk through: stepping into it zaps them back the way they came. The gate switches (GateSwitch) cut it:
    ///   - the one inside works whenever the fence has power (walk out any time);
    ///   - the one outside only while the gates aren't sealed (BaseGates: walk in between waves);
    ///   - the current comes back once the player who cut it is through (passThrough metres past the line), or after
    ///     switchOffSeconds, sputtering back for the last switchWarnSeconds.
    /// The host decides every switch (MatchNet passes it to everyone, Apply); blocking and the "I'm through" report run on
    /// each player's own machine for their own player. With the fence power down (BaseGates) the current is dead.
    public class GateCurrent : MonoBehaviour
    {
        public static readonly List<GateCurrent> All = new List<GateCurrent>();

        public SafeZonePowerConfig config;
        public SafeBase safeBase;
        [Tooltip("Index in PowerFence.gates (how the network names this gate).")]
        public int index;
        [Tooltip("The current's line, world: pylon to pylon at ground height.")]
        public Vector3 lineA, lineB;
        [Tooltip("Flat way out of the base across this gate.")]
        public Vector3 outward = Vector3.forward;
        public LineRenderer[] arcs = new LineRenderer[0];
        public Light glow;
        public AudioSource hum;

        /// The current is cut by a switch right now.
        public bool SwitchedOff => Time.time < offUntil;
        /// The current blocks the gate (fence powered, not switched off).
        public bool Live => !BaseGates.PowerIsDown && !SwitchedOff;
        /// Seconds left before a switched-off current comes back.
        public float OffSecondsLeft => Mathf.Max(0f, offUntil - Time.time);

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        float offUntil = float.NegativeInfinity;
        bool localOwns;       // this machine's player cut it: their crossing brings it back
        int ownerSide;        // the side they cut it from: +1 outside, -1 inside
        bool askedOn;
        int lastSide;         // the local player's side when last clear of the current
        float nextArc, nextNotice;
        bool wasLive = true;
        Material arcMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

        void Awake()
        {
            foreach (var l in arcs)
            {
                if (l == null) continue;
                if (arcMat == null) arcMat = new Material(l.sharedMaterial) { name = l.sharedMaterial.name + " (run)" };
                l.sharedMaterial = arcMat;
            }
            if (hum != null && config != null && config.hum != null)
            {
                hum.clip = config.hum; hum.loop = true; hum.volume = config.humVolume;
                hum.maxDistance = config.humDistance;
                hum.Play();
            }
        }

        void OnDestroy() { if (arcMat != null) Destroy(arcMat); }

        public static GateCurrent ByIndex(int i)
        {
            foreach (var g in All) if (g != null && g.index == i) return g;
            return null;
        }

        // ---- rules (host checks them; every machine uses them for the prompt)

        /// Can a player use this gate's switch from that side right now?
        public bool CanSwitch(bool fromOutside, out string why)
        {
            why = null;
            if (config == null) return false;
            if (BaseGates.PowerIsDown) { why = config.promptNoPower; return false; }
            if (SwitchedOff) { why = config.promptOff; return false; }
            if (fromOutside && BaseGates.Active && !BaseGates.Instance.PitStop && BaseGates.Instance.Phase == GatePhase.Sealed) { why = config.promptSealed; return false; }
            return true;
        }

        /// The local player pressed a switch: ask the host (MatchNet), or switch straight away without a match.
        public void RequestOff(bool fromOutside)
        {
            if (!CanSwitch(fromOutside, out _)) return;
            if (ZombieRush.Net.MatchNet.Instance != null) ZombieRush.Net.MatchNet.Instance.RequestGateSwitch(index, fromOutside);
            else Apply(true, config.switchOffSeconds, true, fromOutside);
        }

        /// Every machine: a switch was thrown (off for `seconds`; this machine's player threw it: `local`), or the current
        /// came back (`off` false).
        public void Apply(bool off, float seconds, bool local, bool fromOutside)
        {
            if (config == null) return;
            if (off)
            {
                offUntil = Time.time + seconds;
                localOwns = local;
                ownerSide = fromOutside ? 1 : -1;
                askedOn = false;
                if (config.switchSound != null) SoundManager.PlayAt(config.switchSound, Mid + Vector3.up, config.switchVolume, config.humDistance);
            }
            else if (SwitchedOff)
            {
                offUntil = Time.time;
                localOwns = false;
            }
        }

        Vector3 Mid => (lineA + lineB) * 0.5f;

        /// Flat position of a point against the current: along the line (metres from A) and across it (+ outside).
        void Measure(Vector3 p, out float along, out float across, out float length)
        {
            Vector3 ab = lineB - lineA; ab.y = 0f;
            length = ab.magnitude;
            Vector3 dir = length > 1e-4f ? ab / length : Vector3.right;
            Vector3 ap = p - lineA; ap.y = 0f;
            along = Vector3.Dot(ap, dir);
            across = Vector3.Dot(ap, outward);
        }

        void Update()
        {
            if (config == null) return;
            float t = Time.time;
            bool live = Live;
            if (live && !wasLive && !BaseGates.PowerIsDown && config.powerUpSound != null)
                SoundManager.PlayAt(config.powerUpSound, Mid + Vector3.up, config.powerUpVolume, config.humDistance);
            wasLive = live;

            Visuals(t, live);
            LocalPlayer(t, live);
        }

        void Visuals(float t, bool live)
        {
            float power = PowerFence.Power(t);
            float show = live ? power : 0f;
            // a switched-off current sputters back in its last seconds
            if (!live && SwitchedOff && !BaseGates.PowerIsDown && OffSecondsLeft <= config.switchWarnSeconds)
                show = Mathf.PerlinNoise(t * 22f, 0.4f) > 0.55f ? 0.6f : 0f;
            bool on = show > 0.02f;
            foreach (var l in arcs) if (l != null && l.enabled != on) l.enabled = on;
            if (on && t >= nextArc)
            {
                nextArc = t + config.arcRefresh;
                Vector3 along = lineB - lineA; along.y = 0f; along = along.sqrMagnitude > 1e-6f ? along.normalized : Vector3.right;
                for (int i = 0; i < arcs.Length; i++)
                {
                    if (arcs[i] == null) continue;
                    float h = i < config.gateArcHeights.Length ? config.gateArcHeights[i] : 1f;
                    Vector3 a = lineA + Vector3.up * h + along * 0.1f, b = lineB + Vector3.up * h - along * 0.1f;
                    PowerFence.Jag(arcs[i], a, b, config.arcPoints, config.arcJitter);
                }
            }
            if (arcMat != null)
            {
                Color c = config.currentColor * config.arcGlow;
                c.a = show * (1f - config.arcFlicker * Mathf.PerlinNoise(t * 17f, index * 3.1f));
                arcMat.SetColor(BaseColor, c);
            }
            if (glow != null)
            {
                glow.enabled = on;
                glow.intensity = config.gateLightIntensity * show * (1f - config.arcFlicker * Mathf.PerlinNoise(t * 13f, 0.7f + index));
            }
            if (hum != null) hum.volume = config.humVolume * (live ? power : 0f);
        }

        /// This machine's own player: zapped back out of a live current; when they cut it, reports them through.
        void LocalPlayer(float t, bool live)
        {
            var p = PlayerHealth.Instance;
            if (p == null || p.IsDead) return;
            Measure(p.transform.position, out float along, out float across, out float length);
            bool atGate = along > -0.3f && along < length + 0.3f && Mathf.Abs(across) < config.blockDepth + config.passThrough + 1f;
            int side = across >= 0f ? 1 : -1;
            if (!atGate) { lastSide = side; return; }
            if (Mathf.Abs(across) >= config.blockDepth || lastSide == 0) lastSide = side;

            // through: the current comes back for everyone
            if (localOwns && SwitchedOff && !askedOn && across * ownerSide <= -config.passThrough)
            {
                askedOn = true;
                if (ZombieRush.Net.MatchNet.Instance != null) ZombieRush.Net.MatchNet.Instance.RequestGateOn(index);
                else Apply(false, 0f, true, false);
            }

            if (!live || Mathf.Abs(across) >= config.blockDepth) return;
            // walked into the live current: zap back the way they came
            Vector3 dir = outward * lastSide;
            Vector3 to = p.transform.position + outward * (lastSide * (config.blockDepth + config.shockPushBack) - across);
            var cc = p.GetComponent<CharacterController>();
            bool had = cc != null && cc.enabled;
            if (had) cc.enabled = false;
            p.transform.position = new Vector3(to.x, p.transform.position.y, to.z);
            if (had) cc.enabled = true;
            ShockEffect.Play(p.transform.position + Vector3.up * 1.1f, -dir, config);
            if (config.zap != null) SoundManager.PlayAt(config.zap, p.transform.position + Vector3.up, config.zapVolume, config.zapDistance);
            CameraShake.Add(config.shockShake);
            if (t >= nextNotice)
            {
                nextNotice = t + config.shockNoticeCooldown;
                GameEvents.RaiseNotice(config.noticeShockTitle, config.noticeShockSub);
            }
        }
    }
}
