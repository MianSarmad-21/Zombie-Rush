using System.Collections.Generic;
using UnityEngine;
using ZombieRush.Data;

namespace ZombieRush.Effects
{
    /// A zap at the safe base's power fence: a puff of smoke off the skin and a spray of electric sparks thrown back
    /// towards the fence. Pooled; plays on every machine (PowerFence for zombies, GateCurrent for players).
    public static class ShockEffect
    {
        const int MaxPool = 10;

        class Burn
        {
            public GameObject go;
            public ParticleSystem smoke, sparks;
            public float started = -99f;
            public bool Busy => Time.time - started < 2.2f;
        }

        static readonly List<Burn> pool = new List<Burn>();

        /// Smoke at `position` (the chest); `towardLight` is the flat way to the fence, where the sparks fly.
        public static void Play(Vector3 position, Vector3 towardLight, SafeZonePowerConfig cfg)
        {
            var b = GetFree(cfg);
            if (b == null) return;
            towardLight.y = 0f;
            var rot = towardLight.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(towardLight.normalized, Vector3.up) : Quaternion.identity;
            b.go.transform.SetPositionAndRotation(position, rot);
            b.started = Time.time;
            b.go.SetActive(true);
            b.smoke.Clear(true); b.smoke.Play(true);
            b.sparks.Clear(true); b.sparks.Play(true);
        }

        static Burn GetFree(SafeZonePowerConfig cfg)
        {
            foreach (var b in pool)
                if (b.go != null && !b.Busy) return b;
            if (pool.Count >= MaxPool) return null;
            var nb = Make(cfg);
            pool.Add(nb);
            return nb;
        }

        static Burn Make(SafeZonePowerConfig cfg)
        {
            var go = new GameObject("FenceShock");
            Object.DontDestroyOnLoad(go);

            var smoke = Particles(go, "Smoke", FxMaterials.Fx("Fx_Smoke", Color.white, true), cfg.smokeColor, 1.6f);
            {
                var m = smoke.main;
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
                m.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.6f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.gravityModifier = -0.12f;   // rises off the skin
                var e = smoke.emission; e.SetBursts(new[] { new ParticleSystem.Burst(0f, 5, 7), new ParticleSystem.Burst(0.25f, 3, 4) });
                var sh = smoke.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.3f;
                var sz = smoke.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.9f));
                FadeOut(smoke);
            }
            var sparks = Particles(go, "Sparks", FxMaterials.Particle(cfg.sparkColor), cfg.sparkColor, 0.6f);
            {
                var m = sparks.main;
                m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
                m.gravityModifier = 0.6f;
                var e = sparks.emission; e.SetBursts(new[] { new ParticleSystem.Burst(0f, 12, 18) });
                var sh = sparks.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 35f; sh.radius = 0.15f;
                FadeOut(sparks);
            }
            go.SetActive(false);
            return new Burn { go = go, smoke = smoke, sparks = sparks };
        }

        static ParticleSystem Particles(GameObject parent, string name, Material mat, Color color, float duration)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent.transform, false);
            var ps = g.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main;
            m.startColor = color; m.duration = duration; m.loop = false; m.playOnAwake = false;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = ps.emission; e.rateOverTime = 0f;
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static void FadeOut(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }
    }
}
