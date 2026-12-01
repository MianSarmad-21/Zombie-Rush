using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ZombieRush.Data;

namespace ZombieRush.Core
{
    /// Phones only (PC keeps the full look): runs on every level load and trims what costs the most on a
    /// mobile GPU without changing the game. Every number lives in PerformanceConfig:
    ///   - only the nearest few scene lights (lanterns, fires, lamps) stay on (MobileLightCuller);
    ///   - foliage and small static props cast no shadows and half the grass/weed tufts are left out;
    ///   - the view distance is cut (the fog hides it) and buildings switch to their simpler LOD sooner;
    ///   - bloom works on a smaller image;
    ///   - zombies cast no shadow and use their detailed model only up close (TuneZombie, from ZombiePool).
    /// The URP mobile asset itself (Assets/Settings/Mobile_RPAsset) does the rest. ForceInEditor tries it in
    /// the editor (captures).
    public static class MobilePerformance
    {
        public static bool ForceInEditor;
        public static bool Active => Application.isMobilePlatform || ForceInEditor;

        static bool hooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { hooked = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!hooked)
            {
                hooked = true;
                UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) => { if (Active) Apply(); };
            }
            if (Active) Apply();
        }

        /// Returns a short report (for captures).
        public static string Apply()
        {
            var cfg = PerformanceConfig.Current;
            QualitySettings.lodBias = Mathf.Min(QualitySettings.lodBias, cfg.lodBias);

            int cams = 0;
            foreach (var cam in Object.FindObjectsByType<Camera>())
                if (cam.farClipPlane > cfg.farClip && cam.CompareTag("MainCamera")) { cam.farClipPlane = cfg.farClip; cams++; }

            int noShadow = 0, smallProps = 0, thinned = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>())
            {
                if (r.shadowCastingMode != ShadowCastingMode.Off)
                {
                    if (StartsWithAny(r.gameObject.name, cfg.noShadowPrefixes)) { r.shadowCastingMode = ShadowCastingMode.Off; noShadow++; }
                    else if (cfg.smallPropShadowSize > 0f && MaxSide(r.bounds.size) < cfg.smallPropShadowSize && IsSceneProp(r))
                    {
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        smallProps++;
                    }
                }

                if (StartsWithAny(r.gameObject.name, cfg.thinPrefixes) && r.enabled)
                {
                    // every other tuft, picked by position so it is the same on every phone and every load
                    Vector3 p = r.transform.position;
                    if (((Mathf.FloorToInt(p.x * 3.1f) ^ Mathf.FloorToInt(p.z * 2.7f)) & 1) == 0) { r.enabled = false; thinned++; }
                }
            }

            int blooms = 0;
            foreach (var v in Object.FindObjectsByType<Volume>())
            {
                if (v.sharedProfile == null) continue;
                var prof = v.profile;   // a runtime copy: the project's profile asset is never changed
                if (prof.TryGet<Bloom>(out var bloom))
                {
                    bloom.highQualityFiltering.Override(cfg.bloomHighQuality);
                    bloom.downscale.Override(cfg.bloomDownscale);
                    bloom.maxIterations.Override(cfg.bloomMaxIterations);
                    blooms++;
                }
            }

            if (Object.FindAnyObjectByType<MobileLightCuller>() == null)
                new GameObject("MobileLightCuller").AddComponent<MobileLightCuller>();

            return $"mobile perf: far clip {cfg.farClip} on {cams} camera(s), lod bias {QualitySettings.lodBias:0.0}, {noShadow} foliage pieces and {smallProps} small props without shadows, {thinned} grass tufts left out, {blooms} bloom(s) trimmed, light culler on";
        }

        /// Phone trims for one zombie instance (called once when the pool creates it).
        public static void TuneZombie(GameObject zombie)
        {
            if (!Active || zombie == null) return;
            var cfg = PerformanceConfig.Current;
            if (!cfg.zombieShadows)
                foreach (var r in zombie.GetComponentsInChildren<Renderer>(true))
                    r.shadowCastingMode = ShadowCastingMode.Off;

            if (cfg.zombieDetailScreenHeight <= 0f) return;
            foreach (var group in zombie.GetComponentsInChildren<LODGroup>(true))
            {
                var lods = group.GetLODs();
                if (lods.Length < 2 || lods[0].screenRelativeTransitionHeight >= cfg.zombieDetailScreenHeight) continue;
                lods[0].screenRelativeTransitionHeight = cfg.zombieDetailScreenHeight;
                group.SetLODs(lods);
            }
        }

        /// Part of the level, not a character, a held gun or a turret (those keep their shadows).
        static bool IsSceneProp(Renderer r) =>
            r.GetComponentInParent<Player.PlayerHealth>() == null && r.GetComponentInParent<Zombie.ZombieHealth>() == null
            && r.GetComponentInParent<Weapons.WeaponBase>() == null && r.GetComponentInParent<Weapons.Turret>() == null;

        static float MaxSide(Vector3 s) => Mathf.Max(s.x, Mathf.Max(s.y, s.z));

        static bool StartsWithAny(string s, string[] prefixes)
        {
            if (prefixes == null) return false;
            foreach (var p in prefixes) if (!string.IsNullOrEmpty(p) && s.StartsWith(p)) return true;
            return false;
        }
    }

    /// Keeps only the nearest PerformanceConfig.maxLights scene point/spot lights switched on (within lightRange
    /// of the camera), re-checked every lightInterval. Lights that belong to players, zombies, turrets or guns
    /// (muzzle flashes) and lights made later are never touched. Each light shades every pixel it reaches, so on
    /// a phone 60 lanterns/fires/lamps cost far more than the few you can actually see nearby.
    public class MobileLightCuller : MonoBehaviour
    {
        readonly List<Light> lights = new List<Light>();
        readonly List<(float d, Light l)> order = new List<(float, Light)>();
        float next;

        void Start()
        {
            foreach (var l in FindObjectsByType<Light>())
            {
                if (l.type != LightType.Point && l.type != LightType.Spot) continue;
                if (!l.enabled) continue;
                if (l.GetComponentInParent<Player.PlayerHealth>() != null) continue;
                if (l.GetComponentInParent<Zombie.ZombieHealth>() != null) continue;
                if (l.GetComponentInParent<Weapons.Turret>() != null) continue;
                if (l.GetComponentInParent<Weapons.WeaponBase>() != null) continue;
                lights.Add(l);
            }
        }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            var cfg = PerformanceConfig.Current;
            next = Time.unscaledTime + cfg.lightInterval;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 eye = cam.transform.position;
            order.Clear();
            for (int i = lights.Count - 1; i >= 0; i--)
            {
                var l = lights[i];
                if (l == null) { lights.RemoveAt(i); continue; }
                // distance to the edge of the light's reach: a big floodlight further off still counts
                float d = Vector3.Distance(eye, l.transform.position) - l.range * 0.5f;
                order.Add((d, l));
            }
            order.Sort((a, b) => a.d.CompareTo(b.d));
            for (int i = 0; i < order.Count; i++)
            {
                bool on = i < cfg.maxLights && order[i].d < cfg.lightRange;
                if (order[i].l.enabled != on) order[i].l.enabled = on;
            }
        }

        public int LitCount { get { int n = 0; foreach (var l in lights) if (l != null && l.enabled) n++; return n; } }
        public int Managed => lights.Count;
    }
}
