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
    /// The walled play area (settings: Assets/Data/PerimeterConfig.asset; models: Blender/build_perimeter_props.py).
    ///   Prefabs(): the perimeter props' prefabs (CityPropsTools, that model folder only) and the beam material.
    ///   Build():   Map/Perimeter, rebuilt from scratch: a square concrete wall round the base along the second street
    ///              ring, corner pillars, guard towers (corners and along the sides) with sweeping searchlight shafts,
    ///              checkpoint barricades where streets meet the wall and clutter along the inside streets. Clears what
    ///              stands across the wall line, deletes small props beyond it, sets the fight zone's full size, re-bakes
    ///              the zombie walk map and saves the scene.
    static class PerimeterTools
    {
        const string ConfigPath = "Assets/Data/PerimeterConfig.asset";
        const string ModelDir = "Assets/Models/2026-12-13_PerimeterProps";
        const string PrefabDir = "Assets/Prefabs/CityProps";
        const string BeamShader = "ZombieRush/LightBeam", BeamMatPath = "Assets/Environment/Perimeter/LightBeam.mat";
        static readonly string[] KeepRoots = { "Perimeter", "CityRoads", "FortressHaven", "BaseCompound", "PlazaMarkers", "Terrain (1)",
                                               "Directional Light", "Global Volume", "Reflection Probe", "GameObject" };
        static readonly string[] PropRoots = { "CityStreets", "CityDress", "CityProps", "SurvivalLayout", "TerrainRubble" };
        static readonly string[] Containers = { "ZR_Container_Red", "ZR_Container_Blue", "ZR_Container_Olive" };

        [MenuItem("Zombie Rush/Level/Perimeter/1. Prefabs")]
        static void PrefabsMenu() => Debug.Log(Prefabs());
        [MenuItem("Zombie Rush/Level/Perimeter/2. Build")]
        static void BuildMenu() => Debug.Log(Build());

        public static string Prefabs()
        {
            string r = CityPropsTools.BuildPrefabs(ModelDir);
            BeamMaterial();
            return r;
        }

        static Material BeamMaterial()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(BeamMatPath);
            if (m == null) { m = new Material(Shader.Find(BeamShader)); AssetDatabase.CreateAsset(m, BeamMatPath); }
            return m;
        }

        static PerimeterConfig Config()
        {
            var c = AssetDatabase.LoadAssetAtPath<PerimeterConfig>(ConfigPath);
            if (c == null) { c = ScriptableObject.CreateInstance<PerimeterConfig>(); AssetDatabase.CreateAsset(c, ConfigPath); }
            return c;
        }

        static GameObject P(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{name}.prefab");

        public static string Build()
        {
            var cfg = Config();
            var zone = Object.FindAnyObjectByType<ZoneManager>(FindObjectsInactive.Include);
            var map = GameObject.Find("Map");
            if (zone == null || map == null) return "FAILED: no ZoneManager or Map in the open scene.";
            var wallP = P("ZR_PerimeterWall"); var pillarP = P("ZR_PerimeterPillar"); var towerP = P("ZR_GuardTower");
            if (new[] { wallP, pillarP, towerP, P("ZR_SearchlightHead"), P("ZR_SearchlightBeam") }.Any(x => x == null)) return "FAILED: run Perimeter > 1. Prefabs first.";
            var beamMat = BeamMaterial();
            beamMat.SetColor("_Color", cfg.beamColor); beamMat.SetFloat("_Intensity", cfg.beamIntensity); EditorUtility.SetDirty(beamMat);

            var sb = new StringBuilder();
            var o = zone.playerBase != null ? zone.playerBase.position : zone.center;
            float h = cfg.halfSize;
            var rnd = new System.Random(cfg.seed);
            var mapT = map.transform;
            var old = mapT.Find("Perimeter"); if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Perimeter").transform; root.SetParent(mapT, false);

            // 1. clear the wall line, prune what is out of reach
            int cleared = 0, pruned = 0;
            foreach (Transform c in mapT.Cast<Transform>().ToList())
            {
                if (c == root || KeepRoots.Contains(c.name) || PropRoots.Contains(c.name)) continue;
                if (TryBounds(c, out var b) && Crosses(b, o, h, cfg.clearBand)) { Object.DestroyImmediate(c.gameObject); cleared++; }
            }
            foreach (var rn in PropRoots)
            {
                var pr = mapT.Find(rn); if (pr == null) continue;
                foreach (var item in Items(pr))
                {
                    if (item == null) continue;
                    var pos = item.position - o;
                    if (Mathf.Max(Mathf.Abs(pos.x), Mathf.Abs(pos.z)) > h + cfg.pruneBeyond) { Object.DestroyImmediate(item.gameObject); pruned++; continue; }
                    if (TryBounds(item, out var b) && Crosses(b, o, h, cfg.clearBand)) { Object.DestroyImmediate(item.gameObject); cleared++; }
                }
            }
            sb.AppendLine($"Cleared {cleared} things across the wall line, deleted {pruned} props beyond it.");

            // 2. the wall: four sides of segments, a pillar at each corner
            var wallRoot = new GameObject("Wall").transform; wallRoot.SetParent(root, false);
            var segSize = LocalSize(wallP);
            bool alongX = segSize.x >= segSize.z;
            float segLen = alongX ? segSize.x : segSize.z;
            int n = Mathf.CeilToInt(2f * h / segLen);
            float step = 2f * h / n;
            int segs = 0;
            for (int side = 0; side < 4; side++)
            {
                var along = Side(side, out var normal);
                for (int k = 0; k < n; k++)
                {
                    var p = o + normal * h + along * (-h + step * (k + 0.5f));
                    var go = Place(wallP, wallRoot, Ground(p), Align(alongX ? Vector3.right : Vector3.forward, along));
                    var sc = go.transform.localScale; if (alongX) sc.x = step / segLen; else sc.z = step / segLen; go.transform.localScale = sc;
                    segs++;
                }
            }
            for (int c = 0; c < 4; c++)
            {
                var p = o + new Vector3((c & 1) == 0 ? -h : h, 0f, (c & 2) == 0 ? -h : h);
                Place(pillarP, wallRoot, Ground(p), Quaternion.identity);
            }

            // 3. towers with searchlights
            var towerRoot = new GameObject("Towers").transform; towerRoot.SetParent(root, false);
            var spots = new List<(Vector3 pos, Vector3 outward)>();
            float hi = h - cfg.towerInset;
            for (int c = 0; c < 4; c++)
            {
                var d = new Vector3((c & 1) == 0 ? -1f : 1f, 0f, (c & 2) == 0 ? -1f : 1f);
                spots.Add((o + d * hi, d.normalized));
            }
            for (int side = 0; side < 4; side++)
            {
                var along = Side(side, out var normal);
                foreach (var share in cfg.towerShares) spots.Add((o + normal * hi + along * (-h + 2f * h * share), normal));
            }
            int ti = 0;
            foreach (var (pos, outward) in spots)
            {
                var tower = Place(towerP, towerRoot, Ground(pos), Quaternion.LookRotation(-outward, Vector3.up));
                tower.name = "GuardTower_" + ti;
                float yawOff = (float)(rnd.NextDouble() * 50.0 - 25.0);    // neighbours don't sweep in step
                AddSearchlight(tower.transform, Quaternion.Euler(0f, yawOff, 0f) * outward, cfg.lightTilt, cfg.beamLength, cfg, rnd, null);
                ti++;
            }

            // 4. barricades: checkpoints where streets meet the wall, clutter along the inside streets
            var grid = AssetDatabase.LoadAssetAtPath<CityGridConfig>("Assets/Data/CityGridConfig.asset");
            float pitch = grid != null ? grid.blockPitch : 104f;
            var lines = new List<float>();
            for (int i = -6; i < 6; i++) { float l = pitch * (i + 0.5f); if (Mathf.Abs(l) < h - 10f) lines.Add(l); }
            var barRoot = new GameObject("Barricades").transform; barRoot.SetParent(root, false);
            Physics.SyncTransforms();
            int placed = 0;
            foreach (var l in lines)
                for (int axis = 0; axis < 2; axis++)
                {
                    // axis 0: the street runs along z at x = l; axis 1: along x at z = l
                    var run = axis == 0 ? Vector3.forward : Vector3.right;
                    var across = axis == 0 ? Vector3.right : Vector3.forward;
                    var line0 = o + across * l;
                    foreach (int end in new[] { -1, 1 }) placed += Checkpoint(barRoot, line0 + run * end * (h - cfg.checkpointInset), run * end, across, rnd);
                    for (float s = -h + cfg.checkpointInset + 14f; s < h - cfg.checkpointInset - 14f; s += cfg.clutterSpacing)
                    {
                        if (lines.Any(x => Mathf.Abs(s - x) < 14f)) continue;                       // keep crossings open
                        var p = line0 + run * s;
                        if ((p - o).magnitude < cfg.keepClearOfBase) continue;
                        if (rnd.NextDouble() > cfg.clutterChance) continue;
                        float sideSign = rnd.NextDouble() < 0.5 ? -1f : 1f;
                        placed += Clutter(barRoot, p + across * sideSign * cfg.clutterFromCentre, run, across * sideSign, rnd);
                    }
                }
            sb.AppendLine($"Wall: {segs} segments ({step:0.00} m), 4 pillars; {ti} guard towers with searchlights; {placed} barricade pieces.");

            // 5. the fight zone fits the wall; zombie paths; save
            Undo.RecordObject(zone, "Perimeter zone");
            zone.maxRadius = cfg.zoneMaxRadius;
            EditorUtility.SetDirty(zone);
            sb.AppendLine($"Zone full size {zone.maxRadius} m (start {zone.minRadius} m).");
            sb.AppendLine(MapCleanupTools.RebakeAndSave(mapT));
            return sb.ToString();
        }

        /// A sweeping searchlight on a tower's roof: the lamp head, its light shaft and (optional) a real spot light.
        static void AddSearchlight(Transform tower, Vector3 outward, float tilt, float length, PerimeterConfig cfg, System.Random rnd, Light keepLight)
        {
            var headP = P("ZR_SearchlightHead"); var beamP = P("ZR_SearchlightBeam");
            var beamAxis = LongAxis(beamP);
            var fix = Quaternion.FromToRotation(beamAxis, Vector3.forward);
            var beamSize = LocalSize(beamP);
            var pivot = new GameObject("Searchlight").transform;
            pivot.SetParent(tower, false);
            pivot.position = tower.position + Vector3.up * cfg.lightHeight;
            outward.y = 0f;
            pivot.rotation = Quaternion.LookRotation(outward.normalized, Vector3.up) * Quaternion.Euler(-tilt, 0f, 0f);
            var sweep = pivot.gameObject.AddComponent<SearchlightSweep>();
            sweep.arc = cfg.sweepArc; sweep.speed = cfg.sweepSpeed * (0.8f + 0.4f * (float)rnd.NextDouble());
            var head = (GameObject)PrefabUtility.InstantiatePrefab(headP, pivot);
            head.transform.localPosition = Vector3.zero; head.transform.localRotation = fix;
            var beam = (GameObject)PrefabUtility.InstantiatePrefab(beamP, pivot);
            beam.transform.localPosition = Vector3.forward * 0.3f; beam.transform.localRotation = fix;
            var axisAbs = new Vector3(Mathf.Abs(beamAxis.x), Mathf.Abs(beamAxis.y), Mathf.Abs(beamAxis.z));
            beam.transform.localScale = Vector3.Scale(Vector3.one * cfg.beamWidth, Vector3.one - axisAbs) + axisAbs * (length / Mathf.Max(0.01f, Vector3.Dot(beamSize, axisAbs)));
            var beamMat = BeamMaterial();
            foreach (var r in beam.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.sharedMaterial = beamMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            }
            if (keepLight != null)
            {
                keepLight.transform.SetParent(pivot, false);
                keepLight.transform.localPosition = Vector3.forward * 0.4f; keepLight.transform.localRotation = Quaternion.identity;
            }
            foreach (var t in pivot.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            foreach (var col in pivot.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
        }

        [MenuItem("Zombie Rush/Level/Perimeter/3. Base Towers")]
        static void BaseTowersMenu() => Debug.Log(BaseTowers());

        /// The base compound's old scaffold searchlight towers become guard towers (same spots, facing out, their
        /// spot lights kept and aimed down at the yard by the new searchlights). Saves the scene.
        public static string BaseTowers()
        {
            var cfg = Config();
            var zone = Object.FindAnyObjectByType<ZoneManager>(FindObjectsInactive.Include);
            var holder = GameObject.Find("Map/BaseCompound/Towers");
            var towerP = P("ZR_GuardTower");
            if (zone == null || holder == null || towerP == null) return "FAILED: needs Map/BaseCompound/Towers and the perimeter prefabs.";
            var o = zone.playerBase != null ? zone.playerBase.position : zone.center;
            var rnd = new System.Random(cfg.seed + 1);
            int n = 0;
            foreach (Transform old in holder.transform.Cast<Transform>().ToList())
            {
                if (!old.name.Contains("SearchlightTower")) continue;
                var outward = old.position - o; outward.y = 0f;
                if (outward.sqrMagnitude < 0.01f) outward = Vector3.forward;
                var tower = Place(towerP, holder.transform, Ground(old.position), Quaternion.LookRotation(-outward.normalized, Vector3.up));
                tower.name = "GuardTower_Base" + n;
                var light = old.GetComponentInChildren<Light>(true);
                if (light != null) { light.transform.SetParent(null, true); }
                AddSearchlight(tower.transform, outward, cfg.baseLightTilt, cfg.baseBeamLength, cfg, rnd, light);
                Object.DestroyImmediate(old.gameObject);
                n++;
            }
            var scene = holder.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return $"Base towers: {n} old searchlight towers replaced by guard towers; scene saved.";
        }

        // ---------------------------------------------------------------- barricades

        static int Checkpoint(Transform parent, Vector3 p, Vector3 towardWall, Vector3 across, System.Random rnd)
        {
            int n = 0;
            var bar = P("ZR_Barrier_Concrete"); var fire = P("ZR_Barrel_Fire"); var coil = P("ZR_RazorCoil"); var bags = P("ZR_Sandbags");
            var cont = P(Containers[rnd.Next(Containers.Length)]);
            // staggered barriers across the road with a lane open between them
            n += Try(bar, parent, p - across * 3.6f, across, rnd);
            n += Try(bar, parent, p + across * 1.4f + towardWall * 2.2f, across, rnd);
            n += Try(bar, parent, p + across * 4.4f + towardWall * 2.2f, across, rnd);
            // a container dragged half across the road nearer the wall
            n += Try(cont, parent, p + towardWall * 6.5f + across * (rnd.NextDouble() < 0.5 ? -3.5f : 3.5f), Quaternion.Euler(0f, (float)(rnd.NextDouble() * 24 - 12), 0f) * across, rnd);
            n += Try(coil, parent, p - towardWall * 3f - across * 2.5f, across, rnd);
            n += Try(fire, parent, p + across * 6.2f - towardWall * 1f, across, rnd);
            if (bags != null) n += Try(bags, parent, p - across * 6.5f + towardWall * 1.5f, towardWall, rnd);
            return n;
        }

        static int Clutter(Transform parent, Vector3 p, Vector3 run, Vector3 outward, System.Random rnd)
        {
            double r = rnd.NextDouble();
            if (r < 0.28) return Try(P(Containers[rnd.Next(Containers.Length)]), parent, p + outward * 0.8f, Quaternion.Euler(0f, (float)(rnd.NextDouble() * 16 - 8), 0f) * run, rnd);
            if (r < 0.5)
            {
                int n = Try(P("ZR_Barrier_Concrete"), parent, p, Quaternion.Euler(0f, 35f, 0f) * run, rnd);
                return n + Try(P("ZR_Barrel_Fire"), parent, p + run * 2.5f + outward * 0.8f, run, rnd);
            }
            if (r < 0.68) return Try(P("ZR_RazorCoil"), parent, p, Quaternion.Euler(0f, (float)(rnd.NextDouble() * 40 - 20), 0f) * run, rnd);
            if (r < 0.84)
            {
                int n = Try(P("ZR_Barrel_Fire"), parent, p, run, rnd);
                n += Try(P("ZR_Barrel_Rust"), parent, p + run * 1.1f + outward * 0.3f, run, rnd);
                return n + Try(P("ZR_Barrel_Rust"), parent, p - run * 0.9f + outward * 0.5f, run, rnd);
            }
            return Try(P("ZR_Sandbags") ?? P("ZR_SandbagWall_Tall"), parent, p + outward * 0.5f, run, rnd);
        }

        /// Places `prefab` with its long side along `dir` unless something already stands there.
        static int Try(GameObject prefab, Transform parent, Vector3 pos, Vector3 dir, System.Random rnd)
        {
            if (prefab == null) return 0;
            var size = LocalSize(prefab);
            bool alongX = size.x >= size.z;
            var rot = Align(alongX ? Vector3.right : Vector3.forward, dir);
            var g = Ground(pos);
            var half = new Vector3(size.x * 0.5f, 0.6f, size.z * 0.5f);
            if (Physics.CheckBox(g + Vector3.up * 1.4f, half, rot, ~0, QueryTriggerInteraction.Ignore)) return 0;
            Place(prefab, parent, g, rot);
            Physics.SyncTransforms();
            return 1;
        }

        // ---------------------------------------------------------------- helpers

        static GameObject Place(GameObject prefab, Transform parent, Vector3 pos, Quaternion rot)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetPositionAndRotation(pos, rot);
            return go;
        }

        static Vector3 Side(int side, out Vector3 normal)
        {
            switch (side)
            {
                case 0: normal = Vector3.forward; return Vector3.right;
                case 1: normal = Vector3.right; return Vector3.back;
                case 2: normal = Vector3.back; return Vector3.left;
                default: normal = Vector3.left; return Vector3.forward;
            }
        }

        /// Rotation about Y that turns `local` (flat) onto `dir` (flat).
        static Quaternion Align(Vector3 local, Vector3 dir)
        {
            dir.y = 0f;
            return Quaternion.Euler(0f, Vector3.SignedAngle(local, dir, Vector3.up), 0f);
        }

        static Vector3 Ground(Vector3 p)
        {
            var t = Terrain.activeTerrain;
            float y = t != null ? t.SampleHeight(p) + t.transform.position.y : p.y;
            return new Vector3(p.x, y, p.z);
        }

        /// Renderer bounds of a prefab at the origin, unrotated.
        static Vector3 LocalSize(GameObject prefab) => LocalBounds(prefab).size;

        static Bounds LocalBounds(GameObject prefab)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var rs = go.GetComponentsInChildren<Renderer>(true);
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                return b;
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// The beam's direction in its prefab: from the origin (the lamp) toward the far end.
        static Vector3 LongAxis(GameObject prefab)
        {
            var b = LocalBounds(prefab);
            var c = b.center;
            var s = b.size;
            if (s.x >= s.y && s.x >= s.z) return new Vector3(Mathf.Sign(c.x), 0f, 0f);
            if (s.y >= s.z) return new Vector3(0f, Mathf.Sign(c.y), 0f);
            return new Vector3(0f, 0f, Mathf.Sign(c.z));
        }

        static bool TryBounds(Transform t, out Bounds b)
        {
            var rs = t.GetComponentsInChildren<Renderer>(true).Where(r => !(r is ParticleSystemRenderer)).ToArray();
            b = default;
            if (rs.Length == 0) return false;
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return true;
        }

        /// The bounds reach across the square's edge (inside the outer square, not fully inside the inner one).
        static bool Crosses(Bounds b, Vector3 o, float h, float band)
        {
            float x0 = b.min.x - o.x, x1 = b.max.x - o.x, z0 = b.min.z - o.z, z1 = b.max.z - o.z;
            float hi = h + band, lo = h - band;
            bool overlapsOuter = x1 > -hi && x0 < hi && z1 > -hi && z0 < hi;
            bool insideInner = x0 > -lo && x1 < lo && z0 > -lo && z1 < lo;
            return overlapsOuter && !insideInner;
        }

        /// The separate things under a prop root: prefab instances, and loose renderers or lights outside instances.
        static List<Transform> Items(Transform root)
        {
            var list = new List<Transform>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == root) continue;
                if (PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)) { list.Add(t); continue; }
                if (PrefabUtility.IsPartOfPrefabInstance(t.gameObject)) continue;
                if (t.GetComponent<Renderer>() != null || t.GetComponent<Light>() != null) list.Add(t);
            }
            return list;
        }
    }
}
