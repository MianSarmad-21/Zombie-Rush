using UnityEngine;
using ZombieRush.Data;
using ZombieRush.Effects;

namespace ZombieRush.World
{
    /// A loot chest's beacon, so a chest is seen from anywhere in the zone: a tall gold light beam straight up, flare
    /// smoke rising from it and a flickering light on the ground (ChestConfig "Beacon"; gold, as the zone wall is red). LootChest adds it while
    /// the chest is locked; once it is opened or sinks away the beacon fades out and removes itself.
    public class ChestBeacon : MonoBehaviour
    {
        LootChest chest;
        LineRenderer beam;
        ParticleSystem smoke;
        Light flare;
        float fade = 0f;          // 0..1: comes up when the chest lands, goes when it is opened
        float seed;

        public static void Attach(LootChest chest)
        {
            var cfg = ChestConfig.Current;
            if (cfg == null || !cfg.beacon || chest == null) return;
            var go = new GameObject("ChestBeacon");
            go.transform.SetParent(chest.transform, false);
            var b = go.AddComponent<ChestBeacon>();
            b.chest = chest;
            b.Build(cfg);
        }

        void Build(ChestConfig cfg)
        {
            seed = Random.value * 10f;
            // the beam: a billboarded line from the chest straight up, soft across, fading toward the top
            var beamGo = new GameObject("Beam");
            beamGo.transform.SetParent(transform, false);
            beam = beamGo.AddComponent<LineRenderer>();
            beam.useWorldSpace = true;
            beam.positionCount = 2;
            beam.numCapVertices = 0;
            beam.textureMode = LineTextureMode.Stretch;
            beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beam.receiveShadows = false;
            beam.sharedMaterial = FxMaterials.Particle(Color.white);
            beam.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.35f));
            beam.widthMultiplier = cfg.beaconWidth;

            // flare smoke rising from the chest
            var smokeGo = new GameObject("FlareSmoke");
            smokeGo.transform.SetParent(transform, false);
            smokeGo.transform.localPosition = Vector3.up * 0.6f;
            smokeGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            smoke = smokeGo.AddComponent<ParticleSystem>();
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = smoke.main;
            main.loop = true;
            main.duration = 5f;
            main.startLifetime = cfg.smokeLife;
            main.startSpeed = cfg.smokeRise;
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = cfg.smokeColor;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.CeilToInt(cfg.smokeRate * cfg.smokeLife) + 4;
            var emission = smoke.emission;
            emission.rateOverTime = cfg.smokeRate;
            var shape = smoke.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 0.15f;
            var size = smoke.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 3.2f)));
            var col = smoke.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.55f, 0.5f, 0.5f), 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.5f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var drift = smoke.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            drift.x = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            drift.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            drift.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            var r = smoke.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = FxMaterials.Fx("Fx_Smoke", Color.white, false);   // glows on its own: a flare, seen at night
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            smoke.Play();

            // a flickering light on the ground under it
            var lightGo = new GameObject("FlareLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = Vector3.up * 1.2f;
            flare = lightGo.AddComponent<Light>();
            flare.type = LightType.Point;
            flare.color = cfg.beaconColor;
            flare.range = cfg.lightRange;
            flare.shadows = LightShadows.None;
            flare.intensity = 0f;
        }

        void Update()
        {
            var cfg = ChestConfig.Current;
            bool live = chest != null && chest.Locked;
            fade = Mathf.MoveTowards(fade, live ? 1f : 0f, Time.deltaTime / (live ? 0.8f : 1.5f));
            if (!live && fade <= 0f) { Destroy(gameObject); return; }
            if (smoke != null)
            {
                var em = smoke.emission;
                em.enabled = live;
            }

            float t = Time.time + seed;
            float pulse = 0.8f + 0.2f * Mathf.Sin(t * 2.2f);
            Vector3 foot = transform.position;
            if (beam != null)
            {
                beam.SetPosition(0, foot);
                beam.SetPosition(1, foot + Vector3.up * cfg.beaconHeight);
                var c = cfg.beaconColor;
                beam.startColor = new Color(c.r, c.g, c.b, c.a * fade * pulse);
                beam.endColor = new Color(c.r, c.g, c.b, 0f);
            }
            if (flare != null)
            {
                // a road flare: an uneven flicker
                float flicker = 0.75f + 0.25f * Mathf.PerlinNoise(t * 9f, 0.3f);
                flare.intensity = cfg.lightIntensity * fade * flicker;
            }
        }
    }
}
