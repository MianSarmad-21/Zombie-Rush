using UnityEngine;
using ZombieRush.Audio;
using ZombieRush.Core;
using ZombieRush.Data;

namespace ZombieRush.Effects
{
    /// The night's mood, all tuned in AtmosphereConfig: a storm far off (the sky and moonlight flash, thunder
    /// rolls in a moment later), ash drifting down around the player, and zombies moaning somewhere out in the
    /// dark. Sits in the level; nothing here touches gameplay.
    public class AtmosphereDirector : MonoBehaviour
    {
        public AtmosphereConfig config;

        float nextFlash, flashTime = -1f, thunderAt = -1f, nextMoan;
        Light moon;
        float moonBase;
        Color ambSky, ambEq, ambGround;
        ParticleSystem ashFx;

        static float Between(Vector2 range) => Random.Range(range.x, range.y);

        void Start()
        {
            if (config == null) { enabled = false; return; }
            nextFlash = Time.time + Between(config.lightningInterval) * config.firstFlashShare;
            nextMoan = Time.time + Between(config.moanInterval);
            if (config.ash) BuildAsh();
        }

        void OnDisable() => EndFlash();

        void Update()
        {
            if (config == null) return;
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Paused) return;
            Storm();
            Moans();
            FollowCamera();
        }

        // ------------------------------------------------------------------ storm

        void Storm()
        {
            if (config.lightning && flashTime < 0f && Time.time >= nextFlash) BeginFlash();
            if (flashTime >= 0f)
            {
                flashTime += Time.deltaTime;
                float length = Mathf.Max(0.01f, config.flashLength);
                ApplyFlash(Mathf.Clamp01(config.flashShape.Evaluate(flashTime / length)));
                if (flashTime >= length) EndFlash();
            }
            if (thunderAt >= 0f && Time.time >= thunderAt)
            {
                thunderAt = -1f;
                SoundManager.Play(ProceduralSfx.Thunder, config.thunderVolume, config.thunderPitchJitter);
            }
        }

        void BeginFlash()
        {
            moon = RenderSettings.sun;
            if (moon == null)
                foreach (var l in FindObjectsByType<Light>())
                    if (l.type == LightType.Directional && (moon == null || l.intensity > moon.intensity)) moon = l;
            moonBase = moon != null ? moon.intensity : 0f;
            ambSky = RenderSettings.ambientSkyColor; ambEq = RenderSettings.ambientEquatorColor; ambGround = RenderSettings.ambientGroundColor;
            flashTime = 0f;
            thunderAt = Time.time + Between(config.thunderDelay);
            nextFlash = Time.time + Between(config.lightningInterval);
        }

        void ApplyFlash(float k)
        {
            if (moon != null) moon.intensity = moonBase * Mathf.Lerp(1f, config.flashBrightness, k);
            Color lift = config.flashTint * (config.flashAmbient * k);
            RenderSettings.ambientSkyColor = ambSky + lift;
            RenderSettings.ambientEquatorColor = ambEq + lift * config.flashEquatorShare;
            RenderSettings.ambientGroundColor = ambGround + lift * config.flashGroundShare;
        }

        void EndFlash()
        {
            if (flashTime < 0f) return;
            flashTime = -1f;
            if (moon != null) moon.intensity = moonBase;
            RenderSettings.ambientSkyColor = ambSky; RenderSettings.ambientEquatorColor = ambEq; RenderSettings.ambientGroundColor = ambGround;
        }

        // ------------------------------------------------------------------ moans

        void Moans()
        {
            if (!config.distantMoans || Time.time < nextMoan) return;
            nextMoan = Time.time + Between(config.moanInterval);
            var lib = SoundManager.Library;
            var cam = Camera.main;
            if (lib == null || lib.zombieGroan == null || lib.zombieGroan.Length == 0 || cam == null) return;
            Vector2 d = Random.insideUnitCircle.normalized * Between(config.moanDistance);
            Vector3 at = cam.transform.position + new Vector3(d.x, 0f, d.y);
            SoundManager.PlayAtPitched(SoundManager.Pick(lib.zombieGroan), at, config.moanVolume, Between(config.moanPitch),
                                       config.moanDistance.y * config.moanHearingScale);
        }

        // ------------------------------------------------------------------ ash

        void BuildAsh()
        {
            var go = new GameObject("Ash");
            go.transform.SetParent(transform, false);
            ashFx = go.AddComponent<ParticleSystem>();
            ashFx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ashFx.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(config.ashLifetime.x, config.ashLifetime.y);
            main.duration = config.ashLifetime.y;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(config.ashSize.x, config.ashSize.y);
            main.startColor = config.ashColor;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = config.ashMaxFlakes;
            var emission = ashFx.emission;
            emission.rateOverTime = config.ashRate * (MobilePerformance.Active ? config.ashPhoneShare : 1f);
            var shape = ashFx.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = config.ashArea;
            var vel = ashFx.velocityOverLifetime;
            vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(config.ashDriftX.x, config.ashDriftX.y);
            vel.y = new ParticleSystem.MinMaxCurve(-config.ashFall * (1f + config.ashFallSpread), -config.ashFall * (1f - config.ashFallSpread));
            vel.z = new ParticleSystem.MinMaxCurve(config.ashDriftZ.x, config.ashDriftZ.y);
            var noise = ashFx.noise;
            noise.enabled = config.ashTurbulence > 0f; noise.strength = config.ashTurbulence; noise.frequency = config.ashTurbulenceFrequency;
            var rot = ashFx.rotationOverLifetime;
            rot.enabled = config.ashSpin > 0f; rot.z = new ParticleSystem.MinMaxCurve(-config.ashSpin, config.ashSpin);
            var fade = ashFx.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();   // fade in and out so flakes never pop
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, config.ashFadeShare), new GradientAlphaKey(1f, 1f - config.ashFadeShare), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = FxMaterials.Fx("Ash", Color.white, true);   // lit: moonlight and lamp pools catch it
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ashFx.Play();
        }

        void FollowCamera()
        {
            if (ashFx == null) return;
            var cam = Camera.main;
            if (cam != null) ashFx.transform.position = cam.transform.position + Vector3.up * (config.ashArea.y * config.ashAboveCamera);
        }
    }
}
