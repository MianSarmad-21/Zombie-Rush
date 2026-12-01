using UnityEngine;
using UnityEngine.Serialization;
using ZombieRush.Core;
using ZombieRush.Data;
using ZombieRush.Player;

namespace ZombieRush.World
{
    /// The playable area. It starts small and opens up on its own as the match goes on: one step after
    /// every few cleared waves (ZoneExpandConfig), up to maxRadius. Nobody pays for it. The boundary is a
    /// hard wall: nobody can walk past it.
    /// Half circle mode: the base backs onto a straight edge just behind it and the zone
    /// opens toward the PlayerBase marker's forward (blue arrow) - rotate the marker to aim it.
    public class ZoneManager : MonoBehaviour
    {
        public static ZoneManager Instance { get; private set; }

        [Header("Zone")]
        public Vector3 center = new Vector3(500f, 0f, 500f);
        [Tooltip("Optional: the player's base. Drag it anywhere on the map - the zone is centred there.")]
        public Transform playerBase;
        [Tooltip("The zone's size at the start of a match (keep it well clear of the safe base).")]
        [FormerlySerializedAs("startRadius")] public float minRadius = 30f;
        [Tooltip("The zone's full size, reached after the last expansion.")]
        public float maxRadius = 90f;

        [Header("Expanding")]
        [Tooltip("When and how fast the zone opens up. Empty = the config's defaults.")]
        [FormerlySerializedAs("shrink")] public ZoneExpandConfig expand;

        [Header("Half circle")]
        [Tooltip("Zone is a half circle opening toward the PlayerBase's forward, with its straight edge behind the base.")]
        public bool halfCircle;
        [Tooltip("Metres from the PlayerBase back to the straight edge.")]
        public float backOffset = 10f;

        [Header("Visual")]
        public Transform boundaryVisual; // ZoneBoundaryFX wall, or a plain cylinder scaled to match the current radius

        [Header("Deploy")]
        [Tooltip("Place the player on clear ground at the base (or zone centre) when the level starts.")]
        public bool deployPlayerAtCenter = true;

        public ZoneExpandConfig Config => expand != null ? expand : ZoneExpandConfig.Defaults;
        /// Metres gained per expansion.
        public float ExpandStep => Mathf.Max(0.5f, (maxRadius - minRadius) / Mathf.Max(1, Config.expansionsToFull));

        /// The wall's radius this frame (it moves toward TargetRadius while expanding).
        public float CurrentRadius { get; private set; }
        /// Where the wall is heading: the zone's size once the current expansion is done.
        public float TargetRadius { get; private set; }
        public bool CanExpand => TargetRadius < maxRadius - 0.01f;
        /// The wave after which the zone expands next (0 = it is already full size).
        public int NextExpandWave => CanExpand ? (lastCleared / Mathf.Max(1, Config.wavesPerExpand) + 1) * Mathf.Max(1, Config.wavesPerExpand) : 0;

        /// Flat direction the half circle opens toward (zero for a full circle).
        public Vector3 Forward
        {
            get
            {
                if (!halfCircle || playerBase == null) return Vector3.zero;
                var f = playerBase.forward;
                f.y = 0f;
                return f.sqrMagnitude > 0.0001f ? f.normalized : Vector3.zero;
            }
        }

        /// Centre of the round edge: on the straight edge behind the base in half circle mode.
        public Vector3 ArcCenter => playerBase == null ? center : playerBase.position - Forward * backOffset;

        public ZoneShape Shape => new ZoneShape(center, CurrentRadius, Forward);
        public ZoneShape ShapeAt(float radius) => new ZoneShape(ArcCenter, radius, Forward);

        CharacterController playerController;
        Transform player;
        int lastCleared;          // the last wave cleared (every machine hears the wave events)
        float expandAt = -1f;     // host / solo: when the pending expansion starts (Time.time), -1 = none

        /// Solo or the host decides when the zone expands; a joined player follows the host's radius.
        static bool HasAuthority => !ZombieRush.Net.NetSession.IsRunning || ZombieRush.Net.NetSession.IsServer;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            maxRadius = Mathf.Max(maxRadius, minRadius);
            CurrentRadius = TargetRadius = minRadius;
            if (playerBase != null) center = ArcCenter;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable()
        {
            GameEvents.OnWaveAnnounced += HandleWaveAnnounced;
            GameEvents.OnWaveCompleted += HandleWaveCompleted;
        }

        void OnDisable()
        {
            GameEvents.OnWaveAnnounced -= HandleWaveAnnounced;
            GameEvents.OnWaveCompleted -= HandleWaveCompleted;
        }

        void Start()
        {
            var playerGo = PlayerHealth.Instance != null ? PlayerHealth.Instance.gameObject : GameObject.FindGameObjectWithTag(GameTags.Player);
            if (playerGo != null)
            {
                player = playerGo.transform;
                playerController = playerGo.GetComponent<CharacterController>();
            }
            ArenaGround.Ignore = boundaryVisual;
            if (deployPlayerAtCenter) DeployPlayer();
            ApplyVisual();
            RaiseChanged();
        }

        void DeployPlayer()
        {
            if (player == null) return;
            // the base's start point inside the hall (the clear-spot search from above lands outside: the roof is in the way)
            if (SafeBase.Instance != null && SafeBase.Instance.playerStart != null)
            {
                if (playerController != null) playerController.enabled = false;   // off first: its own capsule isn't "in the way"
                if (SafeBase.Instance.TryGetStart(out var startPos, out var startRot)) player.SetPositionAndRotation(startPos, startRot);
                if (playerController != null) playerController.enabled = true;
                return;
            }
            var at = playerBase != null ? playerBase.position : center;
            if (!ArenaGround.TryFindClearSpot(at, at.y, minRadius * 0.8f, out var spot))
            {
                Debug.LogWarning("ZoneManager: no clear ground near the zone centre; leaving the player where it is.", this);
                return;
            }
            if (playerController != null) playerController.enabled = false;
            player.position = spot + Vector3.up * 0.05f;
            if (playerController != null) playerController.enabled = true;
        }

        void HandleWaveAnnounced(int wave)
        {
            lastCleared = Mathf.Max(lastCleared, wave - 1);   // a late joiner catches up here
            if (CanExpand && wave == NextExpandWave) UI.PickupToast.Show(Config.warnMessage, UI.UITheme.Gold);
            RaiseChanged();
        }

        void HandleWaveCompleted(int wave, float breather)
        {
            lastCleared = Mathf.Max(lastCleared, wave);
            if (HasAuthority && CanExpand && wave % Mathf.Max(1, Config.wavesPerExpand) == 0)
                expandAt = Time.time + Config.expandDelay;
            RaiseChanged();
        }

        void Update()
        {
            if (expandAt >= 0f && Time.time >= expandAt)
            {
                expandAt = -1f;
                Expand();
            }
            if (!Mathf.Approximately(CurrentRadius, TargetRadius))
            {
                CurrentRadius = Mathf.MoveTowards(CurrentRadius, TargetRadius, Config.expandSpeed * Time.deltaTime);
                ApplyVisual();
            }
        }

        // LateUpdate so this clamps after PlayerController has already moved the
        // player for this frame.
        void LateUpdate()
        {
            if (player == null) return;
            // the match intro carries the player in the helicopter from outside the zone: no wall until it ends
            if (ZombieRush.Effects.IntroCutscene.Playing) return;

            var shape = Shape;
            if (shape.Contains(player.position)) return;

            Vector3 clamped = shape.ClampInside(player.position);

            // put the controller back as it was (something else may have it off on purpose)
            bool controllerWasOn = playerController != null && playerController.enabled;
            if (playerController != null) playerController.enabled = false;
            player.position = clamped;
            if (playerController != null) playerController.enabled = controllerWasOn;
        }

        /// Host / solo: the zone opens up one step (the wall then moves there over a few seconds).
        public void Expand()
        {
            if (!CanExpand) return;
            MoveTo(Mathf.Min(maxRadius, TargetRadius + ExpandStep));
        }

        /// A joined player's machine: the zone size the host has. `snap` jumps straight there (joining mid-match).
        public void SetNetRadius(float radius, bool snap = false)
        {
            radius = Mathf.Clamp(radius, minRadius, maxRadius);
            if (snap)
            {
                CurrentRadius = TargetRadius = radius;
                ApplyVisual();
                RaiseChanged();
                return;
            }
            if (!Mathf.Approximately(radius, TargetRadius)) MoveTo(radius);
        }

        void MoveTo(float radius)
        {
            bool growing = radius > TargetRadius + 0.01f;
            TargetRadius = radius;
            if (growing)
            {
                UI.PickupToast.Show(string.Format(Config.expandMessage, radius), UI.UITheme.Gold);
                GameEvents.RaiseZoneExpanding(radius);
                if (boundaryVisual != null && boundaryVisual.TryGetComponent<ZoneBoundaryFX>(out var fx)) fx.Flash();
            }
            RaiseChanged();
        }

        void RaiseChanged() => GameEvents.RaiseZoneChanged(TargetRadius, maxRadius, NextExpandWave);

        void ApplyVisual()
        {
            if (boundaryVisual == null) return;
            if (boundaryVisual.TryGetComponent<ZoneBoundaryFX>(out var fx))
            {
                fx.SetShape(Forward, straightEdge: true);
                fx.SetZone(center, CurrentRadius, animate: false);
                return;
            }
            boundaryVisual.position = new Vector3(center.x, boundaryVisual.position.y, center.z);
            float diameter = CurrentRadius * 2f;
            var scale = boundaryVisual.localScale;
            boundaryVisual.localScale = new Vector3(diameter, scale.y, diameter);
        }
    }
}
