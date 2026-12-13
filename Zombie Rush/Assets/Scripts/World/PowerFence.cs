using System.Collections.Generic;
using UnityEngine;
using ZombieRush.Audio;
using ZombieRush.Data;
using ZombieRush.Effects;
using ZombieRush.Zombie;

namespace ZombieRush.World
{
    /// The safe base's power fence at play time: the live wires on the wall top glow with pulses running along them,
    /// little crackles jump between them now and then, and every zombie that gets up to the fence sparks and buzzes
    /// (ShockEffect; on every machine, the push back itself is ZombieAI's). The gates' own current is GateCurrent.
    /// Built by Level > Safe Zone Power Fence (PowerFenceTools) under PlayerBase.
    public class PowerFence : MonoBehaviour
    {
        public SafeBase safeBase;
        public SafeZonePowerConfig config;
        [Tooltip("The live wires along the wall (one line per wire per wall run).")]
        public LineRenderer[] wires = new LineRenderer[0];
        [Tooltip("Spare lines for the crackles between the wall wires.")]
        public LineRenderer[] crackles = new LineRenderer[0];
        [Tooltip("The gates' currents (GateCurrent under each Gate).")]
        public GateCurrent[] gates = new GateCurrent[0];

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        const float ScanInterval = 0.1f;
        const float ZombieRadius = 0.4f;

        Material wireMat, crackleMat;
        readonly Dictionary<ZombieHealth, float> lastShock = new Dictionary<ZombieHealth, float>();
        readonly List<ZombieHealth> gone = new List<ZombieHealth>();
        readonly float[] crackleUntil = new float[8];
        float nextScan, nextCrackle;

        void Awake()
        {
            // one runtime copy each for all the wires and all the crackles: colour and scroll change every frame
            wireMat = Share(wires);
            crackleMat = Share(crackles);
            foreach (var c in crackles) if (c != null) c.enabled = false;
        }

        static Material Share(LineRenderer[] lines)
        {
            Material m = null;
            foreach (var l in lines)
            {
                if (l == null) continue;
                if (m == null) m = new Material(l.sharedMaterial) { name = l.sharedMaterial.name + " (run)" };
                l.sharedMaterial = m;
            }
            return m;
        }

        void OnDestroy()
        {
            if (wireMat != null) Destroy(wireMat);
            if (crackleMat != null) Destroy(crackleMat);
        }

        void Update()
        {
            if (config == null) return;
            float t = Time.time;
            float power = Power(t);
            float flick = 1f - config.arcFlicker * 0.3f * Mathf.PerlinNoise(t * 9f, 0.37f);

            if (wireMat != null)
            {
                Color c = config.currentColor * config.arcGlow; c.a = config.wireAlpha * power * flick;
                wireMat.SetColor(BaseColor, c);
                wireMat.mainTextureOffset = new Vector2(-t * config.wireScroll, 0f);
            }
            Crackles(t, power);

            if (t >= nextScan && !BaseGates.PowerIsDown)   // no power, no shock
            {
                nextScan = t + ScanInterval;
                Shocks(t);
            }
        }

        /// The fence's power share right now (1 = full, 0 = dead), from the base gates: hard flicker in the closing
        /// seconds, a stutter and then dead when the power fails (BaseGatesConfig).
        public static float Power(float t)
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

        /// Now and then a short jagged spark jumps between two wires at a random spot along the wall.
        void Crackles(float t, float power)
        {
            if (crackleMat != null)
            {
                Color c = config.currentColor * config.arcGlow; c.a = power;
                crackleMat.SetColor(BaseColor, c);
            }
            for (int i = 0; i < crackles.Length && i < crackleUntil.Length; i++)
                if (crackles[i] != null && crackles[i].enabled && t >= crackleUntil[i]) crackles[i].enabled = false;
            if (t < nextCrackle || power < 0.5f || wires.Length < 2) return;
            nextCrackle = t + Random.Range(config.crackleEvery.x, config.crackleEvery.y);

            int slot = -1;
            for (int i = 0; i < crackles.Length && i < crackleUntil.Length; i++) if (crackles[i] != null && !crackles[i].enabled) { slot = i; break; }
            if (slot < 0) return;
            // two wires of the same run share their point count: wires are laid out run by run, wireHeights.Length each
            int perRun = Mathf.Max(2, config.wireHeights.Length);
            int run = Random.Range(0, wires.Length / perRun);
            var lo = wires[run * perRun];
            var hi = wires[run * perRun + perRun - 1];
            if (lo == null || hi == null || lo.positionCount < 2 || lo.positionCount != hi.positionCount) return;
            int k = Random.Range(0, lo.positionCount - 1);
            float f = Random.value;
            Vector3 a = Vector3.Lerp(lo.GetPosition(k), lo.GetPosition(k + 1), f);
            Vector3 b = Vector3.Lerp(hi.GetPosition(k), hi.GetPosition(k + 1), f);
            Jag(crackles[slot], a, b, 5, config.arcJitter * 0.35f);
            crackles[slot].enabled = true;
            crackleUntil[slot] = t + config.crackleSeconds;
            // silent through the intro: its crackle every second or two, heard from the helicopter far out over the city, was noise
            if (config.zap != null && !ZombieRush.Effects.IntroCutscene.Playing) SoundManager.PlayAt(config.zap, (a + b) * 0.5f, config.crackleVolume, config.humDistance);
        }

        /// A jagged line from a to b: `points` points, the inner ones pushed sideways at random up to `jitter` metres.
        public static void Jag(LineRenderer line, Vector3 a, Vector3 b, int points, float jitter)
        {
            points = Mathf.Max(2, points);
            if (line.positionCount != points) line.positionCount = points;
            Vector3 d = b - a;
            Vector3 side1 = Vector3.Cross(d, Vector3.up);
            if (side1.sqrMagnitude < 1e-6f) side1 = Vector3.Cross(d, Vector3.right);
            side1.Normalize();
            Vector3 side2 = Vector3.Cross(d.normalized, side1);
            for (int i = 0; i < points; i++)
            {
                float k = i / (float)(points - 1);
                Vector3 p = a + d * k;
                if (i > 0 && i < points - 1)
                {
                    float taper = Mathf.Sin(k * Mathf.PI);   // ends stay on the insulators
                    p += (side1 * Random.Range(-1f, 1f) + side2 * Random.Range(-1f, 1f)) * (jitter * taper);
                }
                line.SetPosition(i, p);
            }
        }

        /// Zombies at the fence spark and buzz (each one no more than every shockCooldown seconds).
        void Shocks(float t)
        {
            if (safeBase == null || !safeBase.HasOutline) return;
            foreach (var z in ZombieHealth.Active)
            {
                if (z == null || z.IsDead) continue;
                var p = z.transform.position;
                if (!safeBase.Contains(p, ZombieRadius + config.shockRange)) continue;
                if (lastShock.TryGetValue(z, out float at) && t - at < config.shockCooldown) continue;
                lastShock[z] = t;
                Vector3 toward = safeBase.Center - p;
                ShockEffect.Play(p + Vector3.up * 1.15f, toward, config);
                if (config.zap != null) SoundManager.PlayAt(config.zap, p + Vector3.up * 1.2f, config.zapVolume, config.zapDistance);
            }
            if (lastShock.Count > 64)
            {
                gone.Clear();
                foreach (var kv in lastShock) if (kv.Key == null || kv.Key.IsDead || t - kv.Value > 10f) gone.Add(kv.Key);
                foreach (var z in gone) lastShock.Remove(z);
            }
        }
    }
}
