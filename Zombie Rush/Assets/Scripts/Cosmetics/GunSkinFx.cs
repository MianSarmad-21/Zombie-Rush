using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using ZombieRush.Data;
using ZombieRush.Zombie;

namespace ZombieRush.Cosmetics
{
    /// The legendary skins' effects (GunSkin.fx), all built in code from the skin's numbers:
    ///   - gun particles (embers / sparks) and the animated glow: GunSkinTarget asks for them;
    ///   - a burst at the muzzle on every shot: WeaponViewModel (first person) and BodyGunPose (third person) call Muzzle;
    ///   - the tracer colour: WeaponBase asks TracerColor;
    ///   - the kill effect: WeaponBase marks each zombie it hits (MarkHit); a marked zombie dying soon after gets
    ///     the skin's Burn or Zap on it (only the local player's own kills show it).
    public static class GunSkinFx
    {
        // ------------------------------------------------------------ lookups

        /// The skin key of a weapon: its data asset name without "Weapon_" (Weapon_Pistol -> pistol).
        public static string KeyOf(WeaponData d)
        {
            if (d == null) return "";
            string n = d.name;
            return (n.StartsWith("Weapon_") ? n.Substring(7) : n).ToLowerInvariant();
        }

        /// The equipped skin's effects for a weapon, or null (no skin, a skin without effects, or its pack not loaded).
        public static SkinFx FxFor(WeaponData d)
        {
            var s = GunSkins.EquippedSkin(KeyOf(d));
            return s != null && s.HasFx && SkinPacks.Look(s.id) != null ? s.fx : null;
        }

        /// The tracer colour for a weapon's shots; alpha 0 = the game's default.
        public static Color TracerColor(WeaponData d)
        {
            var fx = FxFor(d);
            return fx != null ? fx.tracerColor : Color.clear;
        }

        // ------------------------------------------------------------ materials and textures

        static Texture2D dot, line;

        /// Soft across its width, full along its length: for lightning bolts.
        static Texture2D LineTex
        {
            get
            {
                if (line != null) return line;
                const int n = 32;
                line = new Texture2D(2, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SkinFxLine" };
                var px = new Color32[2 * n];
                for (int y = 0; y < n; y++)
                {
                    float v = Mathf.Abs(y / (n - 1f) * 2f - 1f);
                    byte a = (byte)(Mathf.Clamp01(1f - v * v) * 255);
                    px[y * 2] = px[y * 2 + 1] = new Color32(255, 255, 255, a);
                }
                line.SetPixels32(px);
                line.Apply(false, true);
                return line;
            }
        }
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        static Texture2D Dot
        {
            get
            {
                if (dot != null) return dot;
                const int n = 32;
                dot = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SkinFxDot" };
                var px = new Color32[n * n];
                float h = (n - 1) * 0.5f;
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float r = Mathf.Sqrt((x - h) * (x - h) + (y - h) * (y - h)) / h;
                        float a = Mathf.Clamp01(1f - r); a = a * a;
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                    }
                dot.SetPixels32(px);
                dot.Apply(false, true);
                return dot;
            }
        }

        /// A see-through glow material: added on top of what is behind (fire, sparks, arcs) or blended (smoke).
        static Material Mat(bool additive, Texture2D tex = null)
        {
            string key = (additive ? "add" : "blend") + (tex != null ? tex.name : "dot");
            if (mats.TryGetValue(key, out var m) && m != null) return m;
            var baseMat = Resources.Load<Material>(ZombieRush.Effects.FxMaterials.GlowBase);
            if (baseMat != null) m = new Material(baseMat);
            else
            {
                var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                m = new Material(sh != null ? sh : Shader.Find("Sprites/Default"));
                m.SetFloat("_Surface", 1f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            var t = tex != null ? tex : Dot;
            m.mainTexture = t;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
            m.color = Color.white;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.renderQueue = (int)RenderQueue.Transparent;
            m.name = "SkinFx_" + key;
            mats[key] = m;
            return m;
        }

        static Gradient Fade(Color a, Color b, float peak = 0.15f)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, peak), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        /// A particle system with the settings every skin effect shares: world space, no auto play, no shadows.
        static ParticleSystem NewSystem(string name, Transform parent, int layer, Material mat, int max)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission; em.rateOverTime = 0f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        // ------------------------------------------------------------ gun particles (GunSkinTarget)

        /// Particles coming off a gun: placed in `box` (the gun's outline in `parent` space), looping while the gun is out.
        public static ParticleSystem GunParticles(SkinFx fx, Transform parent, Bounds box, int layer)
        {
            if (fx == null || fx.particles == SkinParticles.None) return null;
            bool sparks = fx.particles == SkinParticles.Sparks;
            var ps = NewSystem("SkinFx_" + fx.particles, parent, layer, Mat(true), 48);
            var main = ps.main;
            main.loop = true;
            main.scalingMode = ParticleSystemScalingMode.Shape;   // the gun's import scale sizes the box, not the specks
            main.startLifetime = new ParticleSystem.MinMaxCurve(fx.particleLife * (sparks ? 0.1f : 0.6f), fx.particleLife * (sparks ? 0.25f : 1.2f));
            main.startSize = new ParticleSystem.MinMaxCurve(fx.particleSize * 0.5f, fx.particleSize * 1.2f);
            main.startColor = new ParticleSystem.MinMaxGradient(fx.particleColor, fx.particleColor * 1.6f);
            main.startSpeed = sparks ? new ParticleSystem.MinMaxCurve(fx.particleSpeed * 4f, fx.particleSpeed * 10f) : new ParticleSystem.MinMaxCurve(0f, 0.02f);
            main.gravityModifier = sparks ? 0.25f : 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = box.center;
            shape.scale = box.size;
            shape.randomDirectionAmount = 1f;
            var em = ps.emission;
            if (sparks)
            {
                em.rateOverTime = 0f;   // crackles: little bursts at random moments
                em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)2, (short)5, 0, 0.12f) { probability = Mathf.Clamp01(fx.particleRate / 30f) } });
                var r = ps.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.04f; r.lengthScale = 1.5f;
            }
            else
            {
                em.rateOverTime = fx.particleRate;
                var vel = ps.velocityOverLifetime;   // embers drift up and sway
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(-fx.particleSpeed * 0.3f, fx.particleSpeed * 0.3f);
                vel.y = new ParticleSystem.MinMaxCurve(fx.particleSpeed * 0.5f, fx.particleSpeed * 1.5f);
                vel.z = new ParticleSystem.MinMaxCurve(-fx.particleSpeed * 0.3f, fx.particleSpeed * 0.3f);
                var noise = ps.noise;
                noise.enabled = true; noise.strength = fx.particleSpeed * 0.6f; noise.frequency = 3f; noise.quality = ParticleSystemNoiseQuality.Low;
            }
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Fade(Color.white, sparks ? Color.white : new Color(1f, 0.35f, 0.2f), 0.1f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            ps.Play(true);
            return ps;
        }

        // ------------------------------------------------------------ muzzle burst

        static readonly Dictionary<string, ParticleSystem> bursts = new Dictionary<string, ParticleSystem>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { bursts.Clear(); marks.Clear(); mats.Clear(); dot = null; line = null; }

        /// The equipped skin's burst at a gun's muzzle (one shot), shot along `direction`.
        public static void Muzzle(WeaponData d, Transform at, Vector3 direction, int layer)
        {
            var skin = GunSkins.EquippedSkin(KeyOf(d));
            if (skin == null || !skin.HasFx || SkinPacks.Look(skin.id) == null || at == null || skin.fx.muzzleColor.a <= 0f) return;
            var fx = skin.fx;
            string key = skin.id + "/" + layer;
            if (!bursts.TryGetValue(key, out var ps) || ps == null) bursts[key] = ps = MuzzleSystem(fx, layer);
            ps.transform.SetPositionAndRotation(at.position, Quaternion.LookRotation(direction.sqrMagnitude > 1e-6f ? direction : at.forward));
            ps.Emit(Mathf.Max(1, fx.muzzleCount));
        }

        static ParticleSystem MuzzleSystem(SkinFx fx, int layer)
        {
            bool sparks = fx.particles == SkinParticles.Sparks;
            var ps = NewSystem("SkinMuzzleFx", null, layer, Mat(true), 96);
            Object.DontDestroyOnLoad(ps.gameObject);
            var main = ps.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(sparks ? 0.05f : 0.06f, sparks ? 0.14f : 0.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(sparks ? 3f : 0.8f, sparks ? 8f : 3f);
            main.startSize = new ParticleSystem.MinMaxCurve(fx.muzzleSize * (sparks ? 0.12f : 0.6f), fx.muzzleSize * (sparks ? 0.3f : 1.4f));
            main.startColor = new ParticleSystem.MinMaxGradient(fx.muzzleColor, Color.Lerp(fx.muzzleColor, Color.white, 0.5f));
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = sparks ? 40f : 16f;
            shape.radius = 0.004f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Fade(Color.white, sparks ? Color.white : new Color(1f, 0.3f, 0.1f), 0.05f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, sparks ? AnimationCurve.Linear(0f, 1f, 1f, 0.3f) : new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.3f, 1.2f), new Keyframe(1f, 0.6f)));
            if (sparks)
            {
                var r = ps.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.03f; r.lengthScale = 1.2f;
            }
            return ps;
        }

        // ------------------------------------------------------------ kill effects

        struct Mark { public SkinFx fx; public float time; }
        static readonly Dictionary<ZombieHealth, Mark> marks = new Dictionary<ZombieHealth, Mark>();
        const float MarkSeconds = 2.5f;   // a death this long after the hit still counts as this skin's kill

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Listen()
        {
            ZombieHealth.AnyDied -= OnDied;
            ZombieHealth.AnyDied += OnDied;
        }

        /// The local player's gun hit this zombie (call before the damage, so a killing hit is marked first).
        public static void MarkHit(ZombieHealth z, WeaponData d)
        {
            if (z == null || z.IsDead) return;
            var fx = FxFor(d);
            if (fx == null || fx.kill == SkinKill.None) { marks.Remove(z); return; }
            if (marks.Count > 64)
            {
                var old = new List<ZombieHealth>();
                foreach (var kv in marks) if (kv.Key == null || Time.time - kv.Value.time > MarkSeconds) old.Add(kv.Key);
                foreach (var k in old) marks.Remove(k);
            }
            marks[z] = new Mark { fx = fx, time = Time.time };
        }

        static void OnDied(ZombieHealth z)
        {
            if (z == null || !marks.TryGetValue(z, out var m)) return;
            marks.Remove(z);
            if (Time.time - m.time > MarkSeconds || m.fx == null || m.fx.kill == SkinKill.None) return;
            var go = new GameObject("SkinKillFx_" + m.fx.kill) { layer = z.gameObject.layer };
            go.transform.SetParent(z.transform, false);
            go.AddComponent<SkinKillFx>().Begin(z, m.fx);
        }

        // ------------------------------------------------------------ pieces the kill effect uses

        internal static ParticleSystem Flames(Transform parent, Bounds b, SkinFx fx, float seconds)
        {
            var ps = NewSystem("Flames", parent, parent.gameObject.layer, Mat(true), 160);
            var main = ps.main;
            main.duration = seconds; main.loop = false;
            float s = Mathf.Max(0.5f, b.size.y / 1.8f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f * s, 0.5f * s);
            main.startColor = new ParticleSystem.MinMaxGradient(fx.killColor, Color.Lerp(fx.killColor, new Color(1f, 0.85f, 0.4f), 0.6f));
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var em = ps.emission;
            em.rateOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 120f, 1f, 15f));
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = b.center; shape.scale = new Vector3(b.size.x * 0.6f, b.size.y * 0.85f, b.size.z * 0.6f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f); vel.y = new ParticleSystem.MinMaxCurve(0.8f * s, 1.8f * s); vel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = Fade(Color.white, new Color(0.8f, 0.15f, 0.05f), 0.12f);
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.2f)));
            ps.Play(true);
            return ps;
        }

        internal static ParticleSystem Sparks(Transform parent, Bounds b, Color color, int burst, float rate, float seconds, bool rise)
        {
            var ps = NewSystem("Sparks", parent, parent.gameObject.layer, Mat(true), 200);
            var main = ps.main;
            main.duration = seconds; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(rise ? 0.6f : 0.1f, rise ? 1.3f : 0.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(rise ? 1.5f : 3f, rise ? 4.5f : 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.6f));
            main.gravityModifier = rise ? -0.15f : 0.6f;
            var em = ps.emission;
            em.rateOverTime = rate;
            if (burst > 0) em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burst) });
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = b.center; shape.scale = b.size * 0.7f; shape.randomDirectionAmount = rise ? 0.4f : 1f;
            if (rise) shape.rotation = new Vector3(-90f, 0f, 0f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = rise ? 0.02f : 0.035f; r.lengthScale = 1.5f;
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = Fade(Color.white, Color.white, 0.05f);
            ps.Play(true);
            return ps;
        }

        internal static ParticleSystem Smoke(Transform parent, Bounds b, Color color, float seconds)
        {
            var tex = ZombieRush.Effects.FxMaterials.Tex("Fx_Smoke");
            var ps = NewSystem("Smoke", parent, parent.gameObject.layer, Mat(false, tex), 60);
            var main = ps.main;
            main.duration = seconds; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            main.startColor = color;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var em = ps.emission; em.rateOverTime = 14f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = b.center + Vector3.up * b.size.y * 0.2f; shape.scale = new Vector3(b.size.x * 0.5f, b.size.y * 0.5f, b.size.z * 0.5f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f); vel.y = new ParticleSystem.MinMaxCurve(0.5f, 1f); vel.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = Fade(Color.white, Color.white, 0.2f);
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
            ps.Play(true);
            return ps;
        }

        internal static LineRenderer Arc(Transform parent, Color color)
        {
            var go = new GameObject("Arc") { layer = parent.gameObject.layer };
            go.transform.SetParent(parent, false);
            var l = go.AddComponent<LineRenderer>();
            l.useWorldSpace = true;
            l.positionCount = 9;
            l.widthMultiplier = 0.03f;
            l.widthCurve = new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.4f));
            l.numCapVertices = 0;
            l.textureMode = LineTextureMode.Stretch;
            l.shadowCastingMode = ShadowCastingMode.Off;
            l.receiveShadows = false;
            l.sharedMaterial = Mat(true, LineTex);
            l.startColor = l.endColor = color;
            return l;
        }
    }

    /// One zombie's kill effect (Burn or Zap): built on its body, tints it charred or scorched, cleans itself up.
    /// Lives on a child of the zombie, so a zombie going back to the pool takes it away and gets its colour back.
    public class SkinKillFx : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        SkinFx fx;
        Renderer[] bodies;
        Color[] baseColors;
        MaterialPropertyBlock block;
        Light glow;
        LineRenderer[] arcs;
        Bounds box;   // the body's outline, in this object's space
        float t, nextArc;
        bool tinted;

        public void Begin(ZombieHealth z, SkinFx effects)
        {
            fx = effects;
            bodies = z.GetComponentsInChildren<Renderer>(false);
            var list = new List<Renderer>();
            foreach (var r in bodies) if (r is SkinnedMeshRenderer || r is MeshRenderer) list.Add(r);
            bodies = list.ToArray();
            baseColors = new Color[bodies.Length];
            bool any = false;
            Bounds world = new Bounds(z.transform.position + Vector3.up * 0.9f, new Vector3(0.6f, 1.8f, 0.6f));
            for (int i = 0; i < bodies.Length; i++)
            {
                var m = bodies[i].sharedMaterial;
                baseColors[i] = m != null && m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : Color.white;
                if (bodies[i] is SkinnedMeshRenderer) { if (!any) world = bodies[i].bounds; else world.Encapsulate(bodies[i].bounds); any = true; }
            }
            box = new Bounds(transform.InverseTransformPoint(world.center), world.size);
            block = new MaterialPropertyBlock();

            float secs = Mathf.Max(0.3f, fx.killTime);
            if (fx.kill == SkinKill.Burn)
            {
                GunSkinFx.Flames(transform, box, fx, secs);
                GunSkinFx.Sparks(transform, box, fx.killColor, 30, 18f, secs, true);
                GunSkinFx.Smoke(transform, box, new Color(0.08f, 0.07f, 0.065f, 0.7f), secs * 1.3f);
            }
            else if (fx.kill == SkinKill.Zap)
            {
                GunSkinFx.Sparks(transform, box, fx.killColor, 50, 45f, secs * 0.6f, false);
                arcs = new LineRenderer[6];
                for (int i = 0; i < arcs.Length; i++) arcs[i] = GunSkinFx.Arc(transform, fx.killColor);
            }
            if (fx.killLight > 0f)
            {
                var lg = new GameObject("KillLight");
                lg.transform.SetParent(transform, false);
                lg.transform.localPosition = box.center;
                glow = lg.AddComponent<Light>();
                glow.type = LightType.Point;
                glow.range = 5f;
                glow.color = new Color(Mathf.Clamp01(fx.killColor.r), Mathf.Clamp01(fx.killColor.g), Mathf.Clamp01(fx.killColor.b));
                glow.intensity = fx.killLight;
                glow.shadows = LightShadows.None;
            }
        }

        void Update()
        {
            if (fx == null) return;
            t += Time.deltaTime;
            float secs = Mathf.Max(0.3f, fx.killTime);
            float k = Mathf.Clamp01(t / secs);
            if (t > secs + 3f)
            {
                // the particles' tails are gone: drop the pieces, keep this (the tint stays until the zombie is reused)
                for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
                fx = null;
                return;
            }

            // charred / scorched: the body darkens over the first part of the effect
            float tint = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / (secs * 0.5f)));
            for (int i = 0; i < bodies.Length; i++)
            {
                var r = bodies[i];
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(BaseColorId, Color.Lerp(baseColors[i], baseColors[i] * fx.killTint, tint));
                r.SetPropertyBlock(block);
            }
            tinted = true;

            if (glow != null)
            {
                float flick = fx.kill == SkinKill.Zap ? (Random.value < 0.5f ? 1f : 0.2f) : 0.75f + 0.25f * Mathf.PerlinNoise(t * 12f, 0.3f);
                glow.intensity = fx.killLight * flick * (1f - k);
                if (k >= 1f) { Destroy(glow.gameObject); glow = null; }
            }

            if (arcs != null)
            {
                bool live = k < 0.7f;
                if (Time.time >= nextArc && live)
                {
                    nextArc = Time.time + 0.05f;
                    foreach (var a in arcs) Bolt(a);
                }
                if (!live) { foreach (var a in arcs) if (a != null) Destroy(a.gameObject); arcs = null; }
            }
        }

        /// A jagged bolt between two random points on the body, redrawn every few frames.
        void Bolt(LineRenderer l)
        {
            if (l == null) return;
            l.enabled = Random.value > 0.25f;
            Vector3 P() => transform.TransformPoint(box.center + Vector3.Scale(box.extents, new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f))));
            Vector3 a = P(), b = P();
            int n = l.positionCount;
            float jag = Vector3.Distance(a, b) * 0.15f;
            for (int i = 0; i < n; i++)
            {
                float u = i / (n - 1f);
                Vector3 p = Vector3.Lerp(a, b, u);
                if (i > 0 && i < n - 1) p += Random.insideUnitSphere * jag;
                l.SetPosition(i, p);
            }
            l.widthMultiplier = Random.Range(0.03f, 0.07f);
        }

        void OnDisable()
        {
            if (!tinted || bodies == null) return;
            for (int i = 0; i < bodies.Length; i++)
            {
                var r = bodies[i];
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(BaseColorId, baseColors[i]);
                r.SetPropertyBlock(block);
            }
            tinted = false;
            Destroy(gameObject);
        }
    }
}
