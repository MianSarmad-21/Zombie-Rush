using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ZombieRush.Data;
using ZombieRush.World;

namespace ZombieRush.EditorTools
{
    /// Zombie Rush > Level > Safe Zone UV Perimeter (marker Temp/ZR_RunMapCleanup "uvperimeter"): shrinks the safe zone
    /// to the base's yard wall and gives the reason the dead stay out, a UV perimeter.
    ///   - SafeBase.outline = the yard wall's outer line (convex hull of FortressHaven/YardWall, gates bridged), radius =
    ///     its farthest point plus the light strip (spawners keep that clear);
    ///   - UV lamps (Blender/uv_perimeter_build.py: UVLamp.fbx) along the wall top every lampSpacing metres, heads tipped at
    ///     the strip outside, and on both pillars of each gate; one real spot light per gate (phones);
    ///   - a light curtain across each gate, a violet glow strip on the ground outside the wall, a UV PERIMETER sign
    ///     beside each gate on the outside face;
    ///   - everything under PlayerBase/UVPerimeter (UVPerimeter drives flicker, shimmer and the burn); the old one is
    ///     replaced. Saves the scene. (The intro's landing radio line names the UV lights: IntroConfig.lines.)
    public static class SafeZoneUVTools
    {
        const string ArtDir = "Assets/Models/2026-11-30_UVPerimeter";
        const string ConfigPath = "Assets/Data/SafeZoneUVConfig.asset";
        const string SizzlePath = "Assets/Audio/SFX/UV_Sizzle.wav";
        const string RootName = "UVPerimeter";
        const string GlowBase = "Assets/Resources/ZombieRush/Fx/Fx_Glow.mat";
        const float GateMinWidth = 2.5f;

        [MenuItem("Zombie Rush/Level/Safe Zone UV Perimeter")]
        static void Menu() => Debug.Log("Zombie Rush: " + Run());

        public static string Run()
        {
            var sb = new StringBuilder();
            var safe = Object.FindAnyObjectByType<SafeBase>(FindObjectsInactive.Include);
            if (safe == null) return "FAILED: no SafeBase (open MainLevel).";
            var wall = GameObject.Find("FortressHaven/YardWall");
            if (wall == null) return "FAILED: no FortressHaven/YardWall.";
            var lampModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{ArtDir}/UVLamp.fbx");
            var signModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{ArtDir}/UVSign.fbx");
            if (lampModel == null || signModel == null) return "FAILED: run Blender/uv_perimeter_build.py first (no UVLamp/UVSign in " + ArtDir + ").";
            var cfg = Config();

            // ---- the wall line
            var hull = Hull(wall);
            if (hull.Count < 3) return "FAILED: YardWall outline has " + hull.Count + " points.";
            Undo.RecordObject(safe, "UV perimeter");
            safe.uv = cfg;
            safe.outline = hull.ToArray();
            safe.halfCircle = false;
            var c2 = new Vector2(safe.Center.x, safe.Center.z);
            safe.radius = hull.Max(p => (p - c2).magnitude) + cfg.wallClearance + cfg.lightBand;
            EditorUtility.SetDirty(safe);
            float perimeter = 0f;
            for (int i = 0; i < hull.Count; i++) perimeter += (hull[(i + 1) % hull.Count] - hull[i]).magnitude;
            sb.AppendLine($"Outline: {hull.Count} points, {perimeter:0} m round, safe radius (for spawners) {safe.radius:0.0} m, light strip {cfg.lightBand + cfg.wallClearance:0.0} m.");

            var gates = Gates(hull, c2);
            sb.AppendLine($"Gates: {gates.Count} ({string.Join(", ", gates.Select(g => $"{(g.b - g.a).magnitude:0.0} m at ({(g.a.x + g.b.x) / 2f:0.0}, {(g.a.y + g.b.y) / 2f:0.0})"))}).");

            // ---- the root
            var old = safe.transform.Find(RootName);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "UV perimeter");
            root.transform.SetParent(safe.transform, false);
            root.transform.position = Vector3.zero; root.transform.rotation = Quaternion.identity;
            var per = root.AddComponent<UVPerimeter>();
            per.safeBase = safe; per.config = cfg;

            var lensMat = LensMaterial(cfg);
            var curtainMat = GlowMaterial("UV_Curtain", cfg, wrapRepeat: false);
            var groundMat = GlowMaterial("UV_GroundStrip", cfg, wrapRepeat: true);
            var lights = new List<Light>(); var lenses = new List<Renderer>(); var curtains = new List<Renderer>();
            int winding = Winding(hull);

            // ---- lamps along the wall (not across the gates)
            var lampRoot = Child(root, "Lamps");
            int lamps = 0;
            float run = cfg.lampSpacing * 0.5f;
            for (int i = 0; i < hull.Count; i++)
            {
                Vector2 a = hull[i], b = hull[(i + 1) % hull.Count];
                float len = (b - a).magnitude;
                Vector2 n = Outward(a, b, winding);
                for (; run < len; run += cfg.lampSpacing)
                {
                    var q = Vector2.Lerp(a, b, run / len);
                    if (gates.Any(g => SegDist(q, g.a, g.b) < 1.2f)) continue;
                    if (PlaceLamp(lampModel, lampRoot.transform, q - n * 0.25f, n, cfg, lensMat, lenses, out _)) lamps++;
                }
                run -= len;
            }
            // ---- each gate: lamps on both pillars, one real light, a curtain, a sign
            var gateRoot = Child(root, "Gates");
            int gi = 0;
            foreach (var g in gates)
            {
                var gr = Child(gateRoot, "Gate" + gi++);
                Vector2 along = (g.b - g.a).normalized;
                Vector2 n = Outward(g.a, g.b, winding);
                foreach (var end in new[] { g.a - along * 0.35f, g.b + along * 0.35f })
                    if (PlaceLamp(lampModel, gr.transform, end - n * 0.25f, n, cfg, lensMat, lenses, out _)) lamps++;
                // the gate's real light: over the middle, aimed out and down at the strip
                Vector2 mid = (g.a + g.b) * 0.5f;
                float ground = Ground(mid + n * 0.5f);
                var lgo = new GameObject("UVLight");
                lgo.transform.SetParent(gr.transform, false);
                lgo.transform.position = new Vector3(mid.x, ground + cfg.curtainHeight + 0.6f, mid.y) - new Vector3(n.x, 0f, n.y) * 0.4f;
                lgo.transform.rotation = Quaternion.LookRotation(new Vector3(n.x, -1.1f, n.y).normalized, Vector3.up);
                var light = lgo.AddComponent<Light>();
                light.type = LightType.Spot; light.color = cfg.uvColor; light.intensity = cfg.lightIntensity;
                light.range = cfg.lightRange; light.spotAngle = cfg.spotAngle; light.shadows = LightShadows.None;
                lights.Add(light);
                // curtains: two sheets a little apart across the opening, from the ground up
                for (int k = 0; k < 2; k++)
                {
                    var cgo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    cgo.name = "Curtain" + k;
                    Object.DestroyImmediate(cgo.GetComponent<Collider>());
                    cgo.transform.SetParent(gr.transform, false);
                    Vector2 at = mid + n * (cfg.wallClearance + 0.15f + k * 0.35f);
                    float width = (g.b - g.a).magnitude + 0.6f;
                    cgo.transform.position = new Vector3(at.x, ground + cfg.curtainHeight * 0.5f, at.y);
                    cgo.transform.rotation = Quaternion.LookRotation(new Vector3(n.x, 0f, n.y), Vector3.up);
                    cgo.transform.localScale = new Vector3(width, cfg.curtainHeight, 1f);
                    var r = cgo.GetComponent<MeshRenderer>();
                    r.sharedMaterial = curtainMat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                    curtains.Add(r);
                }
                // sign on the wall's outside face, beside the gate
                Vector2 sp = g.b + along * 2.0f + n * 0.06f;
                var sign = (GameObject)PrefabUtility.InstantiatePrefab(signModel, gr.transform);
                sign.name = "UVSign";
                sign.transform.position = new Vector3(sp.x, Ground(sp + n * 0.4f) + 1.55f, sp.y);
                sign.transform.rotation = Quaternion.LookRotation(new Vector3(n.x, 0f, n.y), Vector3.up);
                foreach (var r in sign.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // ---- the glow strip on the ground outside the wall (round the whole line, gates too)
            var strip = new GameObject("GroundStrip");
            strip.transform.SetParent(root.transform, false);
            var mesh = StripMesh(hull, winding, cfg);
            string meshPath = $"{ArtDir}/UV_GroundStrip_Mesh.asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);
            strip.AddComponent<MeshFilter>().sharedMesh = mesh;
            var sr = strip.AddComponent<MeshRenderer>();
            sr.sharedMaterial = groundMat;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; sr.receiveShadows = false;

            per.lights = lights.ToArray(); per.lenses = lenses.ToArray(); per.curtains = curtains.ToArray(); per.ground = new Renderer[] { sr };
            EditorUtility.SetDirty(per);
            sb.AppendLine($"Placed {lamps} lamps, {lights.Count} lights, {curtains.Count} curtain sheets, {gates.Count} signs, ground strip {mesh.vertexCount} verts.");

            // ---- inside check: the base gear and the start point must be in the zone
            foreach (var bp in Object.FindObjectsByType<BasePickup>(FindObjectsInactive.Include))
                if (!safe.Contains(bp.transform.position)) sb.AppendLine("WARNING: pickup outside the zone: " + bp.name);
            if (safe.playerStart != null && !safe.Contains(safe.playerStart.position)) sb.AppendLine("WARNING: player start outside the zone.");

            var scene = safe.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            sb.AppendLine(EditorSceneManager.SaveScene(scene) ? "Saved " + scene.path + "." : "FAILED to save the scene.");
            return sb.ToString();
        }

        // ------------------------------------------------------------ pieces

        static SafeZoneUVConfig Config()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<SafeZoneUVConfig>(ConfigPath);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<SafeZoneUVConfig>();
                AssetDatabase.CreateAsset(cfg, ConfigPath);
            }
            if (cfg.sizzle == null) cfg.sizzle = AssetDatabase.LoadAssetAtPath<AudioClip>(SizzlePath);
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        /// The convex hull of the yard wall's mesh, seen from above (anticlockwise), with points closer than 0.4 m merged.
        static List<Vector2> Hull(GameObject wall)
        {
            var pts = new List<Vector2>();
            foreach (var mf in wall.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null)
                    pts.AddRange(mf.sharedMesh.vertices.Select(v => mf.transform.TransformPoint(v)).Select(p => new Vector2(p.x, p.z)));
            pts = pts.Distinct().OrderBy(p => p.x).ThenBy(p => p.y).ToList();
            var hull = new List<Vector2>();
            for (int pass = 0; pass < 2; pass++)
            {
                int start = hull.Count;
                var seq = pass == 0 ? pts : Enumerable.Reverse(pts).ToList();
                foreach (var p in seq)
                {
                    while (hull.Count >= start + 2 && Cross(hull[hull.Count - 2], hull[hull.Count - 1], p) <= 0f) hull.RemoveAt(hull.Count - 1);
                    hull.Add(p);
                }
                hull.RemoveAt(hull.Count - 1);
            }
            var merged = new List<Vector2>();
            foreach (var p in hull)
                if (merged.Count == 0 || (p - merged[merged.Count - 1]).magnitude > 0.4f) merged.Add(p);
            if (merged.Count > 2 && (merged[0] - merged[merged.Count - 1]).magnitude <= 0.4f) merged.RemoveAt(merged.Count - 1);
            return merged;
        }

        static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);

        static int Winding(List<Vector2> poly)
        {
            float area = 0f;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++) area += poly[j].x * poly[i].y - poly[i].x * poly[j].y;
            return area >= 0f ? 1 : -1;
        }

        static Vector2 Outward(Vector2 a, Vector2 b, int winding) => new Vector2(b.y - a.y, -(b.x - a.x)).normalized * winding;

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            return (p - (a + ab * t)).magnitude;
        }

        /// Openings in the wall: runs along the line (0.6 m inside it) with nothing solid at body height.
        static List<(Vector2 a, Vector2 b)> Gates(List<Vector2> hull, Vector2 centre)
        {
            var gates = new List<(Vector2, Vector2)>();
            bool open = false; Vector2 from = Vector2.zero; float openLen = 0f;
            for (int i = 0; i <= hull.Count; i++)
            {
                Vector2 a = hull[i % hull.Count], b = hull[(i + 1) % hull.Count];
                float len = (b - a).magnitude;
                for (float s = 0f; s < len; s += 0.25f)
                {
                    var q = Vector2.Lerp(a, b, s / len);
                    var p = q + (centre - q).normalized * 0.6f;
                    bool solid = Physics.CheckCapsule(new Vector3(p.x, 0.6f, p.y), new Vector3(p.x, 1.6f, p.y), 0.45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    if (!solid && !open) { open = true; from = q; openLen = 0f; }
                    else if (!solid && open) openLen += 0.25f;
                    else if (solid && open)
                    {
                        open = false;
                        if (openLen >= GateMinWidth && !gates.Any(g => (g.Item1 - from).magnitude < 1f)) gates.Add((from, q));
                    }
                }
                if (i == hull.Count) break;
            }
            return gates;
        }

        static float Ground(Vector2 p)
        {
            return Physics.Raycast(new Vector3(p.x, 40f, p.y), Vector3.down, out var hit, 80f, ZombieRush.Core.GameLayers.WorldMask, QueryTriggerInteraction.Ignore)
                ? hit.point.y : 0f;
        }

        /// A lamp on the wall top at `at` (just inside the outer face), facing out along `n`, head tipped down.
        static bool PlaceLamp(GameObject model, Transform parent, Vector2 at, Vector2 n, SafeZoneUVConfig cfg, Material lens, List<Renderer> lenses, out GameObject lamp)
        {
            lamp = null;
            if (!Physics.Raycast(new Vector3(at.x, 40f, at.y), Vector3.down, out var hit, 80f, ZombieRush.Core.GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) return false;
            if (hit.point.y < 0.8f) return false;   // no wall top here (the ground): skip
            lamp = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
            lamp.name = "UVLamp";
            lamp.transform.position = hit.point;
            lamp.transform.rotation = Quaternion.LookRotation(new Vector3(n.x, 0f, n.y), Vector3.up);
            var head = lamp.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Head");
            if (head != null) head.localRotation = Quaternion.Euler(cfg.lampTilt, 0f, 0f) * head.localRotation;
            foreach (var r in lamp.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (r.name == "Lens") { r.sharedMaterial = lens; lenses.Add(r); }
            }
            return true;
        }

        /// Ribbon on the ground from the wall's outer face out past the light strip, following the line and the ground.
        static Mesh StripMesh(List<Vector2> hull, int winding, SafeZoneUVConfig cfg)
        {
            float inner = cfg.wallClearance * 0.5f, outer = cfg.wallClearance + cfg.lightBand + 0.6f;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            float u = 0f;
            int n = hull.Count;
            for (int i = 0; i <= n; i++)
            {
                // corner normal: the average of the two sides' outward normals
                Vector2 p = hull[i % n];
                Vector2 nPrev = Outward(hull[(i - 1 + n) % n], p, winding), nNext = Outward(p, hull[(i + 1) % n], winding);
                Vector2 nn = (nPrev + nNext).normalized;
                float scale = 1f / Mathf.Max(0.5f, Vector2.Dot(nn, nNext));
                if (i > 0) u += (p - hull[(i - 1) % n]).magnitude / 6f;
                // split long sides so the strip follows the ground
                if (i > 0)
                {
                    Vector2 a = hull[(i - 1) % n];
                    int steps = Mathf.Max(1, Mathf.CeilToInt((p - a).magnitude / 1.5f));
                    Vector2 na = Outward(a, p, winding);
                    for (int s = 1; s < steps; s++)
                    {
                        Vector2 q = Vector2.Lerp(a, p, s / (float)steps);
                        float uq = u - (p - a).magnitude / 6f * (1f - s / (float)steps);
                        AddPair(verts, uvs, q + na * inner, q + na * outer, uq);
                    }
                }
                AddPair(verts, uvs, p + nn * inner * scale, p + nn * outer * scale, u);
            }
            for (int k = 0; k + 3 < verts.Count; k += 2)
            {
                tris.Add(k); tris.Add(k + 1); tris.Add(k + 2);
                tris.Add(k + 2); tris.Add(k + 1); tris.Add(k + 3);
            }
            var mesh = new Mesh { name = "UV_GroundStrip" };
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        static void AddPair(List<Vector3> verts, List<Vector2> uvs, Vector2 a, Vector2 b, float u)
        {
            verts.Add(new Vector3(a.x, Ground(a) + 0.05f, a.y)); uvs.Add(new Vector2(u, 0f));
            verts.Add(new Vector3(b.x, Ground(b) + 0.05f, b.y)); uvs.Add(new Vector2(u, 1f));
        }

        static GameObject Child(GameObject parent, string name)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent.transform, false);
            return g;
        }

        /// Additive copy of the effects' glow material with one of the UV textures (curtain: clamped; strip: tiles along u).
        static Material GlowMaterial(string texName, SafeZoneUVConfig cfg, bool wrapRepeat)
        {
            string texPath = $"{ArtDir}/Textures/{texName}.png";
            var imp = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (imp != null)
            {
                imp.alphaIsTransparency = true; imp.mipmapEnabled = true;
                imp.wrapModeU = wrapRepeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                imp.wrapModeV = TextureWrapMode.Clamp;
                imp.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            string matPath = $"{ArtDir}/Materials/{texName}.mat";
            System.IO.Directory.CreateDirectory($"{ArtDir}/Materials");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(AssetDatabase.LoadAssetAtPath<Material>(GlowBase)) { name = texName };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);   // light adds up
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            var c = cfg.uvColor; c.a = 0.5f;
            mat.color = c;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material LensMaterial(SafeZoneUVConfig cfg)
        {
            string matPath = $"{ArtDir}/Materials/UV_Lens.mat";
            System.IO.Directory.CreateDirectory($"{ArtDir}/Materials");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "UV_Lens" };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetColor("_BaseColor", new Color(0.18f, 0.08f, 0.3f, 1f));
            mat.SetFloat("_Smoothness", 0.85f);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            mat.SetColor("_EmissionColor", cfg.uvColor * cfg.lensGlow);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
