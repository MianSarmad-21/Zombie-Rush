using System.Collections.Generic;
using UnityEngine;
using ZombieRush.Audio;
using ZombieRush.Data;
using ZombieRush.Effects;
using ZombieRush.Zombie;

namespace ZombieRush.World
{
    /// The safe base's UV perimeter at play time: the wall lamps flicker, the gate light curtains shimmer, the ground
    /// strip glows, and every zombie that gets up to the light smokes and sizzles (UVBurnEffect; on every machine, the
    /// push back itself is ZombieAI's). Built by Level > Safe Zone UV Perimeter (SafeZoneUVTools) under PlayerBase.
    public class UVPerimeter : MonoBehaviour
    {
        public SafeBase safeBase;
        public SafeZoneUVConfig config;
        [Tooltip("Real spot lights (gate lamps only).")]
        public Light[] lights = new Light[0];
        [Tooltip("Lamp lens renderers (emission flickers with the lights).")]
        public Renderer[] lenses = new Renderer[0];
        [Tooltip("Gate light curtains (colour alpha shimmers).")]
        public Renderer[] curtains = new Renderer[0];
        [Tooltip("Glow strip on the ground outside the wall.")]
        public Renderer[] ground = new Renderer[0];

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        const float ScanInterval = 0.1f;
        const float ZombieRadius = 0.4f;

        MaterialPropertyBlock block;
        readonly Dictionary<ZombieHealth, float> lastBurn = new Dictionary<ZombieHealth, float>();
        readonly List<ZombieHealth> gone = new List<ZombieHealth>();
        float nextScan;

        void Update()
        {
            if (config == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            float t = Time.time;
            float flick = (1f - config.flicker * Mathf.PerlinNoise(t * config.flickerSpeed, 0.37f)) * GatePower(t);

            foreach (var l in lights)
                if (l != null) l.intensity = config.lightIntensity * flick;
            Color lens = config.uvColor * (config.lensGlow * flick);
            foreach (var r in lenses) Tint(r, EmissionColor, lens);

            float pulse = 1f - config.curtainPulseAmount * (0.5f + 0.5f * Mathf.Sin(t * config.curtainPulse * Mathf.PI * 2f));
            Color curtain = config.uvColor; curtain.a = config.curtainAlpha * pulse * flick;
            foreach (var r in curtains) Tint(r, BaseColor, curtain);
            Color strip = config.uvColor; strip.a = config.groundAlpha * flick;
            foreach (var r in ground) Tint(r, BaseColor, strip);

            if (t >= nextScan && !BaseGates.PowerIsDown)   // no light, no burn
            {
                nextScan = t + ScanInterval;
                Burns(t);
            }
        }

        /// Brightness share from the base gates: hard flicker in the closing seconds, a stutter and then dark when the
        /// power fails (BaseGatesConfig), full otherwise.
        static float GatePower(float t)
        {
            if (!BaseGates.Active) return 1f;
            var g = BaseGates.Instance;
            var c = g.config;
            if (g.PowerDown)
            {
                float k = (t - g.PowerFailedAt) / Mathf.Max(0.01f, c.powerFailSeconds);
                if (k >= 1f) return c.powerDownGlow;
                bool on = Mathf.PerlinNoise(t * c.warnFlickerSpeed, 0.81f) > 0.35f + 0.5f * k;   // stutters, then mostly off
                return on ? 1f - k * 0.6f : c.powerDownGlow;
            }
            if (g.Warning) return 1f - c.warnFlicker * Mathf.PerlinNoise(t * c.warnFlickerSpeed, 0.53f);
            return 1f;
        }

        void Tint(Renderer r, int id, Color c)
        {
            if (r == null) return;
            r.GetPropertyBlock(block);
            block.SetColor(id, c);
            r.SetPropertyBlock(block);
        }

        /// Zombies at the light's edge smoke and sizzle (each one no more than every burnCooldown seconds).
        void Burns(float t)
        {
            if (safeBase == null || !safeBase.HasOutline) return;
            foreach (var z in ZombieHealth.Active)
            {
                if (z == null || z.IsDead) continue;
                var p = z.transform.position;
                if (!safeBase.Contains(p, ZombieRadius + config.burnRange)) continue;
                if (lastBurn.TryGetValue(z, out float at) && t - at < config.burnCooldown) continue;
                lastBurn[z] = t;
                Vector3 toward = safeBase.Center - p;
                UVBurnEffect.Play(p + Vector3.up * 1.15f, toward, config);
                if (config.sizzle != null) SoundManager.PlayAt(config.sizzle, p + Vector3.up * 1.2f, config.sizzleVolume, 25f);
            }
            if (lastBurn.Count > 64)
            {
                gone.Clear();
                foreach (var kv in lastBurn) if (kv.Key == null || kv.Key.IsDead || t - kv.Value > 10f) gone.Add(kv.Key);
                foreach (var z in gone) lastBurn.Remove(z);
            }
        }
    }
}
