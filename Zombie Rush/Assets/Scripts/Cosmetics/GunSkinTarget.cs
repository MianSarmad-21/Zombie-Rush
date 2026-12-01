using System.Collections.Generic;
using UnityEngine;

namespace ZombieRush.Cosmetics
{
    /// Shows the equipped gun skins on every renderer under this object: each material a skin replaces is swapped
    /// (the default look's materials are remembered, so taking a skin off brings them back). Follows GunSkins.Changed.
    /// A legendary skin (GunSkin.fx) also gets its animated glow and its particles here (GunSkinFx builds them).
    /// Put on: the first-person arms (BodyGunPose), the third-person gun copies (PlayerBodyLink), a shop preview model.
    public class GunSkinTarget : MonoBehaviour
    {
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        readonly Dictionary<Renderer, Material[]> originals = new Dictionary<Renderer, Material[]>();

        class Glowing { public Renderer renderer; public Color emission; public SkinFx fx; }
        readonly List<Glowing> glowing = new List<Glowing>();
        readonly List<(SkinFx fx, List<Renderer> renderers)> particleSkins = new List<(SkinFx, List<Renderer>)>();
        readonly List<(GameObject go, List<Renderer> renderers)> particles = new List<(GameObject, List<Renderer>)>();
        MaterialPropertyBlock block;
        int buildIn;          // frames until the particles are placed (the gun must be posed first)
        float seed;

        /// Adds the component (once) to a spawned gun or arms model.
        public static GunSkinTarget Attach(GameObject go)
        {
            if (go == null) return null;
            if (!go.TryGetComponent(out GunSkinTarget t)) t = go.AddComponent<GunSkinTarget>();
            return t;
        }

        void OnEnable()
        {
            seed = Random.value * 100f;
            GunSkins.Changed += OnChanged;
            Apply();
        }

        void OnDisable() => GunSkins.Changed -= OnChanged;

        void OnChanged(string weaponKey) => Apply();

        /// Re-reads the renderers (call after adding parts) and shows the equipped skins.
        public void Apply()
        {
            var cat = GunSkinCatalog.Current;
            var on = new List<GunSkin>();
            foreach (var s in cat.skins)
                if (s != null && GunSkins.Equipped(s.weaponKey) == s.id && !on.Contains(s)) on.Add(s);

            ClearFx();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (!originals.TryGetValue(r, out var orig)) originals[r] = orig = r.sharedMaterials;
                Material[] mats = null;
                for (int i = 0; i < orig.Length; i++)
                {
                    Material m = orig[i];
                    foreach (var s in on)
                    {
                        var to = s.SwapFor(orig[i]);
                        if (to == null) continue;
                        m = to;
                        if (s.HasFx) Track(r, to, s.fx);
                        break;
                    }
                    if (m != orig[i] || r.sharedMaterials[i] != orig[i])
                    {
                        mats ??= (Material[])orig.Clone();
                        mats[i] = m;
                    }
                }
                if (mats != null) r.sharedMaterials = mats;
            }
            buildIn = particleSkins.Count > 0 ? 2 : 0;
            enabled = true;
        }

        void Track(Renderer r, Material to, SkinFx fx)
        {
            if (fx.glow != SkinGlow.None && to.IsKeywordEnabled("_EMISSION"))
                glowing.Add(new Glowing { renderer = r, emission = to.GetColor(EmissionId), fx = fx });
            if (fx.particles == SkinParticles.None) return;
            foreach (var p in particleSkins)
                if (p.fx == fx) { p.renderers.Add(r); return; }
            particleSkins.Add((fx, new List<Renderer> { r }));
        }

        void ClearFx()
        {
            foreach (var g in glowing)
                if (g.renderer != null) g.renderer.SetPropertyBlock(null);
            glowing.Clear();
            foreach (var p in particles) if (p.go != null) Destroy(p.go);
            particles.Clear();
            particleSkins.Clear();
            // particles copied in with this model (a copy made of an already dressed gun) are not ours to keep
            foreach (var ps in GetComponentsInChildren<ParticleSystem>(true))
                if (ps != null && ps.name.StartsWith("SkinFx_")) Destroy(ps.gameObject);
        }

        void LateUpdate()
        {
            if (buildIn > 0 && --buildIn == 0) BuildParticles();
            // a gun that is not drawn (the hidden camera gun under arms with their own gun) shows no particles
            foreach (var p in particles)
            {
                if (p.go == null) continue;
                bool drawn = false;
                foreach (var r in p.renderers) if (r != null && r.enabled && !r.forceRenderingOff && r.gameObject.activeInHierarchy) { drawn = true; break; }
                if (p.go.activeSelf != drawn) p.go.SetActive(drawn);
            }
            if (glowing.Count == 0) return;
            block ??= new MaterialPropertyBlock();
            float t = Time.time;
            foreach (var g in glowing)
            {
                if (g.renderer == null) continue;
                var fx = g.fx;
                float k;
                if (fx.glow == SkinGlow.Pulse)
                    k = 0.5f + 0.5f * Mathf.Sin((t + seed) * fx.glowSpeed * Mathf.PI * 2f) * (0.8f + 0.2f * Mathf.PerlinNoise(t * 3f, seed));
                else
                {
                    // flicker: a nervous buzz with sudden surges and drop-outs
                    k = Mathf.PerlinNoise((t + seed) * fx.glowSpeed * 4f, seed);
                    float r = Mathf.Repeat(Mathf.Sin(Mathf.Floor((t + seed) * 20f) * 12.9898f) * 43758.55f, 1f);
                    if (r > 0.93f) k = 1.5f; else if (r < 0.04f) k = 0.05f;
                }
                g.renderer.GetPropertyBlock(block);
                block.SetColor(EmissionId, g.emission * Mathf.LerpUnclamped(fx.glowMin, fx.glowMax, k));
                g.renderer.SetPropertyBlock(block);
            }
        }

        /// The particles go on the gun's Gun bone (or this object), in a box around the skinned parts as they sit now.
        void BuildParticles()
        {
            Transform gun = null;
            foreach (var tr in GetComponentsInChildren<Transform>(true))
                if (tr.name == "Gun") { gun = tr; break; }
            if (gun == null) gun = transform;
            foreach (var (fx, renderers) in particleSkins)
            {
                bool any = false;
                var box = new Bounds();
                foreach (var r in renderers)
                {
                    if (r == null) continue;
                    Bounds lb = r.localBounds;
                    Transform space = r is SkinnedMeshRenderer smr && smr.rootBone != null ? smr.rootBone : r.transform;
                    for (int i = 0; i < 8; i++)
                    {
                        var c = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                        var p = gun.InverseTransformPoint(space.TransformPoint(c));
                        if (!any) { box = new Bounds(p, Vector3.zero); any = true; } else box.Encapsulate(p);
                    }
                }
                if (!any) continue;
                box.size *= 0.85f;   // inside the outline, so specks leave the metal, not the air around it
                var ps = GunSkinFx.GunParticles(fx, gun, box, renderers[0] != null ? renderers[0].gameObject.layer : gameObject.layer);
                if (ps != null) particles.Add((ps.gameObject, renderers));
            }
        }

        void OnDestroy() => ClearFx();
    }
}
