using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using ZombieRush.Data;
using ZombieRush.World;

namespace ZombieRush.EditorTools
{
    /// The downtown street grid (sizes and counts in Assets/Data/CityGridConfig.asset).
    ///   Zombie Rush > Level > City Grid > Write Road Kit Spec: the street sizes to Blender/road_kit_spec.json; then run
    ///     blender -b -P Blender/build_road_kit.py  (road pieces and textures into Assets/Models/2026-11-24_RoadKit).
    ///   ... > Build Road Kit Prefabs: URP materials from the Blender textures, prefabs with colliders in Assets/Prefabs/City.
    ///   ... > Lay Out City: centred on the fortress, a square grid of streets (Map/CityRoads); every city building is moved
    ///     and turned to line the blocks, its roof units (air conditioners, antennas) riding along; rubble goes to a few
    ///     collapsed lots; a few blocks stay open as plazas (Map/PlazaMarkers, used by the survival layout); street lamps,
    ///     traffic lights and wrecked cars go on the streets (Map/CityStreets); terrain trees on streets or under buildings
    ///     are removed. The old random cars and lamps of Map/CityProps are switched off in CityPropsConfig. Scene saved;
    ///     then re-run Build Survival Layout and Place City Props, which re-bake the zombie paths.
    ///   The scene and terrain from before are in Backups/2026-11-24_BeforeCityGrid.
    public static class CityGridTools
    {
        const string ConfigPath = "Assets/Data/CityGridConfig.asset";
        const string KitDir = "Assets/Models/2026-11-24_RoadKit";
        const string KitTex = KitDir + "/Textures";
        const string KitMat = KitDir + "/Materials";
        const string PrefabDir = "Assets/Prefabs/City";
        const string SpecPath = "Blender/road_kit_spec.json";
        const string RoadsRoot = "CityRoads", StreetsRoot = "CityStreets", PlazaMarkers = "PlazaMarkers";
        static readonly string[] Straights = { "ZR_Road_Straight_A", "ZR_Road_Straight_B", "ZR_Road_Straight_C" };
        const string Cross = "ZR_Road_Cross";
        const string LotGravel = "ZR_Lot_Gravel", LotDirt = "ZR_Lot_Dirt", LotParking = "ZR_Lot_Parking", LotYard = "ZR_Lot_Yard";
        static readonly string[] Lots = { LotGravel, LotDirt, LotParking, LotYard };
        // Map children that are not city buildings: left alone
        static readonly string[] Keep = { "Terrain", "Directional Light", "Global Volume", "Reflection Probe", "GameObject", "CityProps",
                                          "PlazaMarkers", "BaseCompound", "SurvivalLayout", "FortressHaven", RoadsRoot, StreetsRoot, "CityDress" };

        public static CityGridConfig Config()
        {
            var c = AssetDatabase.LoadAssetAtPath<CityGridConfig>(ConfigPath);
            if (c != null) return c;
            c = ScriptableObject.CreateInstance<CityGridConfig>();
            AssetDatabase.CreateAsset(c, ConfigPath);
            AssetDatabase.SaveAssets();
            return c;
        }

        [MenuItem("Zombie Rush/Level/City Grid/Write Road Kit Spec")]
        static void MenuSpec() => Debug.Log("Zombie Rush: " + WriteSpec());
        [MenuItem("Zombie Rush/Level/City Grid/Build Road Kit Prefabs")]
        static void MenuKit() => Debug.Log("Zombie Rush: " + BuildKit());
        [MenuItem("Zombie Rush/Level/City Grid/Lay Out City (moves buildings)")]
        static void MenuLayout() => Debug.Log("Zombie Rush: " + LayOut());

        // ================================================================ the road kit

        public static string WriteSpec()
        {
            var c = Config();
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string F(float v) => v.ToString("0.###", inv);
            var json = "{\n" + string.Join(",\n", new[]
            {
                $"  \"blockPitch\": {F(c.blockPitch)}", $"  \"roadWidth\": {F(c.roadWidth)}", $"  \"sidewalkWidth\": {F(c.sidewalkWidth)}",
                $"  \"curbHeight\": {F(c.curbHeight)}", $"  \"asphaltLift\": {F(c.asphaltLift)}", $"  \"paintLift\": {F(c.paintLift)}",
                $"  \"cornerRadius\": {F(c.cornerRadius)}", $"  \"asphaltTile\": {F(c.asphaltTile)}", $"  \"sidewalkTile\": {F(c.sidewalkTile)}",
                $"  \"paintRepeat\": {F(c.paintRepeat)}", $"  \"dash\": {F(c.dash)}", $"  \"dashGap\": {F(c.dashGap)}",
                $"  \"lineWidth\": {F(c.lineWidth)}", $"  \"edgeLineInset\": {F(c.edgeLineInset)}", $"  \"zebraBar\": {F(c.zebraBar)}",
                $"  \"zebraGap\": {F(c.zebraGap)}", $"  \"zebraLength\": {F(c.zebraLength)}", $"  \"drainSpacing\": {F(c.drainSpacing)}",
                $"  \"textureSize\": {c.textureSize}", $"  \"lotLift\": {F(c.lotLift)}", $"  \"lotTile\": {F(c.lotTile)}",
                $"  \"concreteTile\": {F(c.concreteTile)}", $"  \"slabSize\": {F(c.slabSize)}", $"  \"stallWidth\": {F(c.stallWidth)}",
                $"  \"stallDepth\": {F(c.stallDepth)}", $"  \"yardBorder\": {F(c.yardBorder)}",
            }) + "\n}\n";
            File.WriteAllText(SpecPath, json);
            return $"Road kit spec written to {SpecPath}. Now run: blender -b -P Blender/build_road_kit.py";
        }

        static void ImportTexture(string file, bool normal, bool linear)
        {
            var path = $"{KitTex}/{file}";
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) return;
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !normal && !linear;
            ti.alphaIsTransparency = file.Contains("Paint");
            ti.mipmapEnabled = true;
            ti.anisoLevel = 8;              // streets are seen at grazing angles
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.maxTextureSize = Config().textureSize;
            ti.SaveAndReimport();
        }

        static Material KitMaterial(string name, string albedo, string normalMap, string metalSmooth, bool cutout)
        {
            Directory.CreateDirectory(KitMat);
            var path = $"{KitMat}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{KitTex}/{albedo}"));
            m.SetColor("_BaseColor", Color.white);
            if (normalMap != null)
            {
                m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{KitTex}/{normalMap}"));
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            if (metalSmooth != null)
            {
                m.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{KitTex}/{metalSmooth}"));
                m.SetFloat("_Smoothness", 1f);
                m.SetFloat("_SmoothnessTextureChannel", 0f);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else m.SetFloat("_Smoothness", 0.25f);
            m.SetFloat("_Metallic", 0f);
            if (cutout)
            {
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.45f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        public static string BuildKit()
        {
            if (!AssetDatabase.IsValidFolder(KitDir)) return $"FAILED: no {KitDir}: run Blender/build_road_kit.py first.";
            AssetDatabase.Refresh();
            ImportTexture("ZR_Asphalt_Albedo.png", false, false);
            ImportTexture("ZR_Asphalt_Normal.png", true, true);
            ImportTexture("ZR_Asphalt_MetalSmooth.png", false, true);
            ImportTexture("ZR_Sidewalk_Albedo.png", false, false);
            ImportTexture("ZR_Sidewalk_Normal.png", true, true);
            ImportTexture("ZR_Sidewalk_MetalSmooth.png", false, true);
            ImportTexture("ZR_RoadPaint.png", false, false);
            foreach (var g in new[] { "Gravel", "Concrete", "Dirt" })
            {
                ImportTexture($"ZR_{g}_Albedo.png", false, false);
                ImportTexture($"ZR_{g}_Normal.png", true, true);
                ImportTexture($"ZR_{g}_MetalSmooth.png", false, true);
            }
            var mats = new Dictionary<string, Material>
            {
                { "ZR_Road_Asphalt", KitMaterial("ZR_Road_Asphalt", "ZR_Asphalt_Albedo.png", "ZR_Asphalt_Normal.png", "ZR_Asphalt_MetalSmooth.png", false) },
                { "ZR_Road_Sidewalk", KitMaterial("ZR_Road_Sidewalk", "ZR_Sidewalk_Albedo.png", "ZR_Sidewalk_Normal.png", "ZR_Sidewalk_MetalSmooth.png", false) },
                { "ZR_Road_Paint", KitMaterial("ZR_Road_Paint", "ZR_RoadPaint.png", null, null, true) },
                { "ZR_Lot_Gravel", KitMaterial("ZR_Lot_Gravel", "ZR_Gravel_Albedo.png", "ZR_Gravel_Normal.png", "ZR_Gravel_MetalSmooth.png", false) },
                { "ZR_Lot_Concrete", KitMaterial("ZR_Lot_Concrete", "ZR_Concrete_Albedo.png", "ZR_Concrete_Normal.png", "ZR_Concrete_MetalSmooth.png", false) },
                { "ZR_Lot_Dirt", KitMaterial("ZR_Lot_Dirt", "ZR_Dirt_Albedo.png", "ZR_Dirt_Normal.png", "ZR_Dirt_MetalSmooth.png", false) },
            };
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory(PrefabDir);
            var sb = new StringBuilder();
            foreach (var piece in Straights.Append(Cross).Concat(Lots))
            {
                var fbx = $"{KitDir}/{piece}.fbx";
                var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
                if (mi == null) { sb.AppendLine($"  missing {fbx}"); continue; }
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                foreach (var kv in mats) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
                mi.addCollider = false;
                mi.importAnimation = false;
                mi.animationType = ModelImporterAnimationType.None;
                mi.SaveAndReimport();
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                go.name = piece;
                bool isLot = Lots.Contains(piece);
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                {
                    // block ground is only a look: no collider, so plants and props still stand on the terrain under it
                    if (!isLot) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                    var r = mf.GetComponent<MeshRenderer>();
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // flat ground: its shadow is never seen
                }
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ContributeGI);
                PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{piece}.prefab");
                Object.DestroyImmediate(go);
                var b = model.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
                sb.AppendLine($"  {piece}: {b.size.x:0.0} x {b.size.z:0.0} m (height {b.size.y:0.00})");
            }
            AssetDatabase.SaveAssets();
            return "Road kit prefabs in " + PrefabDir + ":\n" + sb;
        }

        // ================================================================ the grid

        /// The grid round `origin`: street lines every blockPitch, offset half a block so the fortress sits mid-block.
        class Grid
        {
            public Vector3 origin; public float pitch, corr, road, radius;
            public int K;
            public float Line(int i) => pitch * (i + 0.5f);
            public bool Node(int i, int j) => i >= -K && i < K && j >= -K && j < K && new Vector2(Line(i), Line(j)).magnitude <= radius;
            public Vector3 World(float x, float z) => origin + new Vector3(x, 0f, z);
            /// On the street (asphalt or sidewalk), `x` and `z` from the fortress.
            public bool OnStreet(float x, float z, float margin = 0f)
            {
                float fx = Mathf.Abs(Mathf.Repeat(x - pitch * 0.5f + pitch * 0.5f, pitch) - pitch * 0.5f);
                float fz = Mathf.Abs(Mathf.Repeat(z - pitch * 0.5f + pitch * 0.5f, pitch) - pitch * 0.5f);
                return fx < corr * 0.5f + margin || fz < corr * 0.5f + margin;
            }
        }

        class Street { public Vector3 a, b; public Vector3 Mid => (a + b) * 0.5f; public Vector3 Dir => (b - a).normalized; }

        class Block
        {
            public int i, j; public Vector3 centre; public float half; public float dist;
            public List<Rect> rects = new List<Rect>(); public float used;
            public string kind = "city";   // city, park, ruin, base
        }

        class Bld
        {
            public Transform t; public Vector2 size; public Vector3 localCentre; public float area, top, bottom; public bool rubble;
            public List<(Transform t, Vector3 pos, Quaternion rot)> riders = new List<(Transform, Vector3, Quaternion)>();
            public bool placed;
        }

        /// Footprint in the object's own turn (yaw) frame: size along its x and z, and the footprint centre
        /// relative to the pivot (in that frame); also its world height range.
        static bool Footprint(Transform t, out Vector2 size, out Vector3 localCentre, out float bottom, out float top)
        {
            size = Vector2.zero; localCentre = Vector3.zero; bottom = top = 0f;
            var inv = Quaternion.Inverse(Quaternion.Euler(0f, t.eulerAngles.y, 0f));
            Vector3 mn = Vector3.one * 1e9f, mx = -mn; int n = 0;
            foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var b = mf.sharedMesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    var p = new Vector3((k & 1) == 0 ? b.min.x : b.max.x, (k & 2) == 0 ? b.min.y : b.max.y, (k & 4) == 0 ? b.min.z : b.max.z);
                    var w = mf.transform.TransformPoint(p);
                    var l = inv * (w - t.position);
                    mn = Vector3.Min(mn, l); mx = Vector3.Max(mx, l); n++;
                    bottom = n == 1 ? w.y : Mathf.Min(bottom, w.y); top = n == 1 ? w.y : Mathf.Max(top, w.y);
                }
            }
            if (n == 0) return false;
            size = new Vector2(mx.x - mn.x, mx.z - mn.z);
            localCentre = new Vector3((mn.x + mx.x) * 0.5f, 0f, (mn.z + mx.z) * 0.5f);
            return true;
        }

        static bool InFootprint(Bld b, Vector3 p, float grow)
        {
            var l = Quaternion.Inverse(Quaternion.Euler(0f, b.t.eulerAngles.y, 0f)) * (p - b.t.position) - b.localCentre;
            return Mathf.Abs(l.x) <= b.size.x * 0.5f + grow && Mathf.Abs(l.z) <= b.size.y * 0.5f + grow;
        }

        static string BaseName(string n) { int k = n.IndexOf(" ("); return k > 0 ? n.Substring(0, k) : n; }

        /// Turns the building to `yaw` and puts its footprint centre at `centre` (keeps its height).
        static void Put(Bld b, Vector3 centre, float yaw)
        {
            var e = b.t.eulerAngles;
            var rot = Quaternion.Euler(e.x, yaw, e.z);
            var pos = centre - Quaternion.Euler(0f, yaw, 0f) * b.localCentre;
            Undo.RecordObject(b.t, "Lay out city");
            b.t.SetPositionAndRotation(new Vector3(pos.x, b.t.position.y, pos.z), rot);
            foreach (var (rt, lp, lr) in b.riders)
            {
                Undo.RecordObject(rt, "Lay out city");
                rt.SetPositionAndRotation(b.t.TransformPoint(lp), b.t.rotation * lr);
            }
        }

        public static string LayOut()
        {
            var cfg = Config();
            var zone = Object.FindAnyObjectByType<ZoneManager>(FindObjectsInactive.Include);
            var safe = Object.FindAnyObjectByType<SafeBase>(FindObjectsInactive.Include);
            var mapT = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.parent == null && t.name == "Map");
            if (zone == null || safe == null || mapT == null) return "FAILED: open MainLevel first.";
            var straightP = Straights.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{n}.prefab")).ToArray();
            var crossP = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{Cross}.prefab");
            if (crossP == null || straightP.Any(p => p == null)) return "FAILED: build the road kit prefabs first.";
            var terrain = Terrain.activeTerrain;
            var rnd = new System.Random(cfg.seed);
            float U() => (float)rnd.NextDouble();
            var sb = new StringBuilder();
            Undo.SetCurrentGroupName("Lay out city");
            int undo = Undo.GetCurrentGroup();

            var o = zone.playerBase != null ? zone.playerBase.position : zone.center;
            var g = new Grid
            {
                origin = new Vector3(o.x, 0f, o.z), pitch = cfg.blockPitch, road = cfg.roadWidth,
                corr = cfg.roadWidth + 2f * cfg.sidewalkWidth, radius = cfg.cityRadius,
                K = Mathf.CeilToInt(cfg.cityRadius / cfg.blockPitch) + 1,
            };
            float inner = cfg.blockPitch - g.corr - 2f * cfg.buildingSetback;   // buildable square in a block
            float H(Vector3 p) => terrain != null ? terrain.SampleHeight(p) + terrain.transform.position.y : 0f;

            // ---- old roads and street furniture go (running again replaces them)
            foreach (var n in new[] { RoadsRoot, StreetsRoot, DressRoot })   // the dressing belongs to the old layout
            {
                var old = mapT.Find(n);
                if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            }

            // ---- blocks
            var blocks = new List<Block>();
            for (int i = -g.K; i < g.K; i++)
                for (int j = -g.K; j < g.K; j++)
                {
                    // block (i, j) lies between lines i-1 and i (x) and j-1 and j (z): its centre is pitch * (i, j)
                    if (!(g.Node(i - 1, j - 1) && g.Node(i, j - 1) && g.Node(i - 1, j) && g.Node(i, j))) continue;
                    var c = new Vector3(i * g.pitch, 0f, j * g.pitch);
                    blocks.Add(new Block { i = i, j = j, centre = c, half = inner * 0.5f, dist = c.magnitude, kind = i == 0 && j == 0 ? "base" : "city" });
                }
            // parks and collapsed lots: inside the zone, never in the first ring round the base (its streets stay built up)
            var inZone = blocks.Where(b => b.kind == "city" && b.dist + inner * 0.5f < zone.maxRadius && b.dist > g.pitch * 1.5f).OrderBy(_ => rnd.Next()).ToList();
            foreach (var b in inZone.Take(cfg.parkBlocks)) b.kind = "park";
            foreach (var b in inZone.Skip(cfg.parkBlocks).Take(cfg.ruinBlocks)) b.kind = "ruin";

            // ---- what is in the map: buildings, their roof units, rubble
            var bld = new List<Bld>(); var riders = new List<Transform>(); var rubble = new List<Bld>();
            var baseBlock = blocks.First(b => b.kind == "base");
            foreach (Transform t in mapT)
            {
                if (Keep.Contains(t.name) || t == safe.building) continue;
                string bn = BaseName(t.name);
                if (bn.StartsWith("ac-") || bn.StartsWith("antenna")) { riders.Add(t); continue; }
                if (!Footprint(t, out var size, out var lc, out float bottom, out float top)) continue;
                var b = new Bld { t = t, size = size, localCentre = lc, area = size.x * size.y, bottom = bottom, top = top };
                // inside the fortress block and clear of its streets: part of the base, stays
                var wc = t.position + Quaternion.Euler(0f, t.eulerAngles.y, 0f) * lc - g.origin;
                float reach = Mathf.Max(size.x, size.y) * 0.5f;
                if (Mathf.Abs(wc.x) + reach < baseBlock.half + cfg.buildingSetback && Mathf.Abs(wc.z) + reach < baseBlock.half + cfg.buildingSetback) continue;
                b.rubble = b.area < cfg.minBuildingFootprint || bn.StartsWith("rubble") || bn.StartsWith("broken-wall") || bn.StartsWith("broken-roof") || bn.StartsWith("broken-pillar");
                (b.rubble ? rubble : bld).Add(b);
            }
            int hosted = 0, loose = 0;
            foreach (var r in riders)
            {
                var host = bld.Concat(rubble).Where(b => r.position.y > b.bottom + 1f && r.position.y < b.top + cfg.rooftopReach && InFootprint(b, r.position, 0.5f))
                              .OrderBy(b => b.area).FirstOrDefault();
                if (host == null)
                {
                    loose++;
                    if (Footprint(r, out var s, out var lc, out float bt, out float tp)) rubble.Add(new Bld { t = r, size = s, localCentre = lc, area = s.x * s.y, bottom = bt, top = tp, rubble = true });
                    continue;
                }
                host.riders.Add((r, host.t.InverseTransformPoint(r.position), Quaternion.Inverse(host.t.rotation) * r.rotation));
                hosted++;
            }
            sb.AppendLine($"Found {bld.Count} buildings, {rubble.Count} rubble pieces, {riders.Count} roof units ({hosted} on a roof, {loose} loose).");

            // ---- buildings into the blocks: biggest first, each into the emptiest block it fits (inner blocks a little first),
            // its front against a street, its long side along it
            float gap = cfg.buildingGap;
            bool TryPlace(Block k, Bld b)
            {
                float h2 = k.half;
                var options = new List<(float yaw, float w, float d)>();
                float baseYaw = rnd.Next(2) * 180f;
                // world extents for each quarter turn: (x size, z size)
                options.Add((baseYaw, b.size.x, b.size.y));
                options.Add((baseYaw + 90f, b.size.y, b.size.x));
                // the side facing the fortress first (the streets players see first), then the two sides, the far side last
                var toBase = -new Vector2(k.centre.x, k.centre.z).normalized;
                var normals = new[] { new Vector2(0f, -1f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(-1f, 0f) };
                foreach (int e in Enumerable.Range(0, 4).OrderByDescending(n => Vector2.Dot(normals[n], toBase) + U() * 0.2f))
                {
                    // edges 0/2 run along x (south/north), 1/3 along z (east/west): the long side lies along the edge
                    var opt = options.OrderByDescending(op => e % 2 == 0 ? op.w : op.d).First();
                    float w = opt.w, d = opt.d;
                    if (w > 2f * h2 || d > 2f * h2) { opt = options.First(op => op != opt); w = opt.w; d = opt.d; if (w > 2f * h2 || d > 2f * h2) continue; }
                    float along = e % 2 == 0 ? w : d;
                    for (float s = -h2 + along * 0.5f; s <= h2 - along * 0.5f + 0.01f; s += 2f)
                    {
                        float x = e == 0 || e == 2 ? s : (e == 1 ? h2 - w * 0.5f : -h2 + w * 0.5f);
                        float z = e == 1 || e == 3 ? s : (e == 2 ? h2 - d * 0.5f : -h2 + d * 0.5f);
                        var r = new Rect(x - w * 0.5f - gap * 0.5f, z - d * 0.5f - gap * 0.5f, w + gap, d + gap);
                        if (k.rects.Any(q => q.Overlaps(r))) continue;
                        k.rects.Add(r); k.used += w * d;
                        // which way the building faces: toward its street
                        float faceYaw = opt.yaw;
                        Put(b, g.World(k.centre.x + x, k.centre.z + z), faceYaw);
                        b.placed = true;
                        return true;
                    }
                }
                return false;
            }
            // the collapsed lots each get one ruined tower first
            bool IsRuin(Bld q) => q.t.name.Contains("rubble") || q.t.name.StartsWith("broken");
            foreach (var k in blocks.Where(q => q.kind == "ruin"))
            {
                var r = bld.Where(q => !q.placed && IsRuin(q)).OrderByDescending(q => q.area).FirstOrDefault(q => TryPlace(k, q));
            }
            // then block by block from the fortress out, each taking buildings (a random mix, bigger ones likelier) until
            // nothing more fits; a block holds at most one ruin, and only now and then; inside the zone the very tallest
            // towers come last (they rise further out)
            foreach (var k in blocks.Where(q => q.kind == "city").OrderBy(q => q.dist + U()))
            {
                bool inZoneBlock = k.dist + k.half < zone.maxRadius;
                bool nearBase = k.dist <= g.pitch * (cfg.nearBaseRings + 0.5f);
                bool ruinAllowed = U() < cfg.ruinShare;
                while (true)
                {
                    var next = bld.Where(q => !q.placed && (ruinAllowed || !IsRuin(q)) && (!nearBase || q.top - q.bottom <= cfg.nearBaseMaxHeight))
                                  .Select(q => (q, key: (inZoneBlock && q.top - q.bottom > cfg.tallInZone ? 0f : 1f) * Mathf.Sqrt(q.area) * (0.4f + U())))
                                  .OrderByDescending(x => x.key).Select(x => x.q).ToList();
                    Bld put = null;
                    foreach (var b in next) if (TryPlace(k, b)) { put = b; break; }
                    if (put == null) break;
                    if (IsRuin(put)) ruinAllowed = false;
                }
            }
            int placed = bld.Count(b => b.placed), inZoneBuildings = bld.Count(b => b.placed && (b.t.position - g.origin).magnitude < zone.maxRadius);

            // ---- the ones that didn't fit: a skyline ring in the fog
            var ringSpots = new List<(Vector3 p, float r)>();
            int skyline = 0;
            foreach (var b in bld.Where(q => !q.placed))
            {
                float rad = b.size.magnitude * 0.5f;
                for (int tries = 0; tries < 200; tries++)
                {
                    float a = U() * Mathf.PI * 2f, d = Mathf.Lerp(cfg.skylineRing.x, cfg.skylineRing.y, U());
                    var p = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                    if (tries < 190 && ringSpots.Any(q => (q.p - p).magnitude < q.r + rad + gap)) continue;
                    ringSpots.Add((p, rad));
                    Put(b, g.World(p.x, p.z), Mathf.Round((Mathf.Atan2(-p.x, -p.z) * Mathf.Rad2Deg) / 90f) * 90f);
                    skyline++;
                    break;
                }
            }
            sb.AppendLine($"Buildings: {placed} line the blocks ({inZoneBuildings} inside the zone), {skyline} stand in the skyline ring past the city.");

            // ---- rubble into the collapsed lots (or the edges of the parks if there are no ruin blocks)
            var lots = blocks.Where(b => b.kind == "ruin").ToList();
            if (lots.Count == 0) lots = blocks.Where(b => b.kind == "park").ToList();
            int rubbleMoved = 0;
            foreach (var b in rubble)
            {
                if (lots.Count == 0) break;
                var k = lots[rubbleMoved % lots.Count];
                for (int tries = 0; tries < 60; tries++)
                {
                    float x = (U() * 2f - 1f) * (k.half - Mathf.Max(b.size.x, b.size.y) * 0.5f), z = (U() * 2f - 1f) * (k.half - Mathf.Max(b.size.x, b.size.y) * 0.5f);
                    var r = new Rect(x - b.size.x * 0.5f, z - b.size.y * 0.5f, b.size.x, b.size.y);
                    if (tries < 50 && k.rects.Any(q => q.Overlaps(r))) continue;
                    k.rects.Add(r);
                    Put(b, g.World(k.centre.x + x, k.centre.z + z), U() * 360f);
                    rubbleMoved++;
                    break;
                }
            }
            sb.AppendLine($"Rubble: {rubbleMoved} pieces moved into {blocks.Count(b => b.kind == "ruin")} collapsed lots.");

            // ---- plazas: the survival layout puts its bonfires and trees on these spots
            var markers = mapT.Find(PlazaMarkers);
            if (markers != null) Undo.DestroyObjectImmediate(markers.gameObject);
            var mk = new GameObject(PlazaMarkers).transform;
            mk.SetParent(mapT, false);
            Undo.RegisterCreatedObjectUndo(mk.gameObject, "Lay out city");
            foreach (var k in blocks.Where(b => b.kind == "park"))
            {
                var m = new GameObject("Plaza").transform; m.SetParent(mk, false);
                var p = g.World(k.centre.x, k.centre.z); m.position = new Vector3(p.x, H(p), p.z);
            }

            // ---- streets
            var roads = new GameObject(RoadsRoot).transform;
            roads.SetParent(mapT, false);
            Undo.RegisterCreatedObjectUndo(roads.gameObject, "Lay out city");
            var streets = new List<Street>();
            int crossings = 0;
            GameObject Spawn(GameObject prefab, Transform parent, Vector3 pos, Quaternion rot)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                go.transform.SetPositionAndRotation(pos, rot);
                return go;
            }
            for (int i = -g.K; i < g.K; i++)
                for (int j = -g.K; j < g.K; j++)
                {
                    if (!g.Node(i, j)) continue;
                    var n = g.World(g.Line(i), g.Line(j));
                    n.y = H(n);
                    Spawn(crossP, roads, n, Quaternion.identity).name = $"Cross {i},{j}";
                    crossings++;
                    if (g.Node(i + 1, j))
                    {
                        var m = g.World(g.Line(i) + g.pitch * 0.5f, g.Line(j)); m.y = H(m);
                        Spawn(straightP[rnd.Next(straightP.Length)], roads, m, Quaternion.Euler(0f, 90f + rnd.Next(2) * 180f, 0f)).name = $"Street x {i},{j}";
                        streets.Add(new Street { a = new Vector3(n.x, m.y, n.z), b = g.World(g.Line(i + 1), g.Line(j)) + Vector3.up * m.y });
                    }
                    if (g.Node(i, j + 1))
                    {
                        var m = g.World(g.Line(i), g.Line(j) + g.pitch * 0.5f); m.y = H(m);
                        Spawn(straightP[rnd.Next(straightP.Length)], roads, m, Quaternion.Euler(0f, rnd.Next(2) * 180f, 0f)).name = $"Street z {i},{j}";
                        streets.Add(new Street { a = new Vector3(n.x, m.y, n.z), b = g.World(g.Line(i), g.Line(j + 1)) + Vector3.up * m.y });
                    }
                }
            // block ground: the base yard, gravel, dirt and old parking lots; the plazas keep their grass
            var lotP = Lots.ToDictionary(n => n, n => AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{n}.prefab"));
            int lotCount = 0;
            foreach (var k in blocks)
            {
                string kind = k.kind == "base" ? LotYard : k.kind == "ruin" ? LotDirt : k.kind == "park" ? null
                            : U() < cfg.parkingLotShare ? LotParking : U() < cfg.dirtLotShare / Mathf.Max(0.01f, 1f - cfg.parkingLotShare) ? LotDirt : LotGravel;
                if (kind == null || lotP[kind] == null) continue;
                var c = g.World(k.centre.x, k.centre.z); c.y = H(c);
                Spawn(lotP[kind], roads, c, Quaternion.Euler(0f, rnd.Next(4) * 90f, 0f)).name = $"{kind} {k.i},{k.j}";
                lotCount++;
            }
            sb.AppendLine($"Block ground: {lotCount} blocks paved, gravelled or dirt; {blocks.Count(b => b.kind == "park")} plazas kept green.");
            sb.AppendLine($"Streets: {streets.Count} streets and {crossings} crossings, {g.corr:0} m wide, blocks every {g.pitch:0} m, out to {cfg.cityRadius:0} m.");

            // ---- terrain trees on a street or under a building go
            if (terrain != null)
            {
                var td = terrain.terrainData;
                Undo.RegisterCompleteObjectUndo(td, "Lay out city");
                var keepTrees = new List<TreeInstance>();
                int cut = 0;
                foreach (var tr in td.treeInstances)
                {
                    var wp = Vector3.Scale(tr.position, td.size) + terrain.transform.position - g.origin;
                    bool onStreet = wp.magnitude < cfg.cityRadius + g.corr && g.OnStreet(wp.x, wp.z, 1f);
                    bool underBuilding = bld.Any(b => InFootprint(b, wp + g.origin, 1f));
                    if (onStreet || underBuilding) { cut++; continue; }
                    keepTrees.Add(tr);
                }
                td.treeInstances = keepTrees.ToArray();
                EditorUtility.SetDirty(td);
                sb.AppendLine($"Terrain trees: removed {cut} on streets or under buildings, {keepTrees.Count} kept.");
            }

            sb.Append(StreetFurniture(cfg, g, streets, zone, mapT, rnd));

            // ---- the old random cars and lamps go: the streets have their own now
            var propsCfg = CityPropsTools.Config();
            Undo.RecordObject(propsCfg, "Lay out city");
            propsCfg.cars = propsCfg.policeCars = propsCfg.buses = propsCfg.streetLamps = propsCfg.trafficLights = 0;
            EditorUtility.SetDirty(propsCfg);
            AssetDatabase.SaveAssets();
            sb.AppendLine("CityPropsConfig: random cars, buses, lamps and traffic lights off (the streets have their own); re-run Place City Props.");

            Undo.CollapseUndoOperations(undo);
            Physics.SyncTransforms();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(mapT.gameObject.scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(mapT.gameObject.scene);
            sb.AppendLine("Scene saved. Next: Build Survival Layout, then Place City Props (both re-bake the zombie paths).");
            return sb.ToString();
        }

        // ================================================================ dressing: sidewalks, crossings, lots, the base yard

        const string DressRoot = "CityDress";

        [MenuItem("Zombie Rush/Level/City Grid/Dress City (after Survival Layout and City Props)")]
        static void MenuDress() => Debug.Log("Zombie Rush: " + Dress());

        /// Street furniture on the sidewalks (dense near the base), signs at the crossings, billboards and power poles,
        /// chain-link fences in the gaps between buildings round the base, and the base yard: checkpoints where the
        /// streets meet it, the HAVEN sign, a vehicle park and container stacks. Everything is checked against what
        /// already stands there (buildings, props, the base compound), so run it last; it re-bakes the zombie paths.
        public static string Dress()
        {
            var cfg = Config();
            var zone = Object.FindAnyObjectByType<ZoneManager>(FindObjectsInactive.Include);
            var mapT = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.parent == null && t.name == "Map");
            if (zone == null || mapT == null) return "FAILED: open MainLevel first.";
            var roads = mapT.Find(RoadsRoot);
            if (roads == null) return "FAILED: lay out the city first.";
            GameObject P(string n) => CityPropsTools.Prefab(n);
            if (P("ZR_Hydrant") == null || P("ZR_GuardBooth") == null) return "FAILED: build the city prop prefabs first (Blender/build_street_props.py, then Build City Prop Prefabs).";
            var terrain = Terrain.activeTerrain;
            float H(Vector3 q) => terrain != null ? terrain.SampleHeight(q) + terrain.transform.position.y : 0f;
            var rnd = new System.Random(cfg.seed + 7);
            float U() => (float)rnd.NextDouble();
            Undo.SetCurrentGroupName("Dress city");
            int undo = Undo.GetCurrentGroup();

            var old = mapT.Find(DressRoot);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            Physics.SyncTransforms();
            var root = new GameObject(DressRoot).transform;
            root.SetParent(mapT, false);
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Dress city");
            Transform Group(string n) { var t = new GameObject(n).transform; t.SetParent(root, false); return t; }
            var sideT = Group("Sidewalks"); var crossT = Group("Crossings"); var lotT = Group("Lots"); var baseT = Group("BaseYard");

            var o = zone.playerBase != null ? zone.playerBase.position : zone.center;
            var g = new Grid { origin = new Vector3(o.x, 0f, o.z), pitch = cfg.blockPitch, road = cfg.roadWidth, corr = cfg.roadWidth + 2f * cfg.sidewalkWidth,
                               radius = cfg.cityRadius, K = Mathf.CeilToInt(cfg.cityRadius / cfg.blockPitch) + 1 };
            float hw = cfg.roadWidth * 0.5f, len = cfg.blockPitch - g.corr, lotHalf = len * 0.5f;
            float reach = zone.maxRadius + g.pitch * 0.5f, dense = g.pitch * (cfg.denseRings + 0.5f);
            var fwd = CityPropsTools.BlenderForward();
            Quaternion Face(Vector3 dir) { dir.y = 0f; return Quaternion.Euler(0f, Quaternion.FromToRotation(fwd, dir.normalized).eulerAngles.y, 0f); }

            // free of everything but the terrain and the street pieces, with a gap round it
            bool Fits(GameObject prefab, Vector3 pos, Quaternion rot, float gap)
            {
                var b = CityPropsTools.PrefabBounds(prefab);
                var c = pos + rot * b.center + Vector3.up * 0.15f;
                var half = new Vector3(b.extents.x + gap, Mathf.Max(0.05f, b.extents.y - 0.15f), b.extents.z + gap);
                foreach (var col in Physics.OverlapBox(c, half, rot, ~0, QueryTriggerInteraction.Ignore))
                    if (!(col is TerrainCollider) && !col.transform.IsChildOf(roads)) return false;
                return true;
            }
            GameObject Put(GameObject prefab, Transform parent, Vector3 pos, Quaternion rot)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                go.transform.SetPositionAndRotation(pos, rot);
                Physics.SyncTransforms();
                return go;
            }
            bool TryPut(GameObject prefab, Transform parent, Vector3 pos, Quaternion rot, float gap)
            {
                if (prefab == null || !Fits(prefab, pos, rot, gap)) return false;
                Put(prefab, parent, pos, rot);
                return true;
            }

            // ---- the streets (as the layout made them)
            var streets = new List<Street>();
            for (int i = -g.K; i < g.K; i++)
                for (int j = -g.K; j < g.K; j++)
                {
                    if (!g.Node(i, j)) continue;
                    var n = g.World(g.Line(i), g.Line(j));
                    if (g.Node(i + 1, j)) streets.Add(new Street { a = n, b = g.World(g.Line(i + 1), g.Line(j)) });
                    if (g.Node(i, j + 1)) streets.Add(new Street { a = n, b = g.World(g.Line(i), g.Line(j + 1)) });
                }
            streets = streets.Where(s => (s.Mid - g.origin).magnitude < reach).ToList();

            // ---- sidewalks
            var items = new (string prefab, float share, float lateral, bool faceRoad)[]
            {
                ("ZR_Hydrant", cfg.hydrantShare, 0.5f, true), ("ZR_TrashBin", cfg.binShare, 0.6f, true),
                ("ZR_Bench", cfg.benchShare, cfg.sidewalkWidth - 0.9f, true), ("ZR_NewsBox", cfg.newsBoxShare * 0.5f, 0.7f, true),
                ("ZR_NewsBox_Red", cfg.newsBoxShare * 0.5f, 0.7f, true), ("ZR_TrashBags", cfg.bagsShare, cfg.sidewalkWidth - 1.0f, false),
                ("ZR_BusShelter", cfg.shelterShare, 1.3f, true),
            };
            var counts = new Dictionary<string, int>();
            foreach (var s in streets)
            {
                var dir = s.Dir; var side = Vector3.Cross(Vector3.up, dir);
                float spacing = (s.Mid - g.origin).magnitude <= dense ? cfg.itemSpacingDense : cfg.itemSpacingSparse;
                foreach (float sd in new[] { 1f, -1f })
                    for (float t = -len * 0.5f + 5f + U() * spacing * 0.5f; t < len * 0.5f - 5f; t += spacing * (0.8f + U() * 0.4f))
                    {
                        float r = U(), acc = 0f;
                        foreach (var it in items)
                        {
                            acc += it.share;
                            if (r >= acc) continue;
                            var p = s.Mid + dir * t + side * sd * (hw + it.lateral);
                            p.y = H(p) + cfg.asphaltLift + cfg.curbHeight;
                            var rot = it.faceRoad ? Face(-side * sd) : Quaternion.Euler(0f, U() * 360f, 0f);
                            if (TryPut(P(it.prefab), sideT, p, rot, cfg.dressGap)) counts[it.prefab] = counts.TryGetValue(it.prefab, out var c) ? c + 1 : 1;
                            break;
                        }
                    }
            }

            // ---- crossings: a street name sign on one corner, now and then a crooked stop sign on another
            int signs = 0;
            foreach (var n in streets.SelectMany(s => new[] { s.a, s.b }).Distinct())
            {
                float sx = U() < 0.5f ? 1f : -1f, sz = U() < 0.5f ? 1f : -1f;
                var c0 = n + new Vector3(sx * (hw + 0.7f), 0f, sz * (hw + 0.7f)); c0.y = H(c0) + cfg.asphaltLift + cfg.curbHeight;
                if (U() < cfg.streetSignShare && TryPut(P("ZR_StreetSign"), crossT, c0, Quaternion.Euler(0f, rnd.Next(4) * 90f, 0f), 0.3f)) signs++;
                var c1 = n + new Vector3(-sx * (hw + 0.7f), 0f, sz * (hw + 0.7f)); c1.y = H(c1) + cfg.asphaltLift + cfg.curbHeight;
                if (U() < cfg.stopSignShare && TryPut(P("ZR_StopSign"), crossT, c1, Face(new Vector3(sx, 0f, 0f)), 0.3f)) signs++;
            }

            // ---- power poles along some streets, on the building side of the sidewalk
            int poles = 0;
            foreach (var s in streets)
            {
                if (U() >= cfg.powerPoleShare) continue;
                var dir = s.Dir; var side = Vector3.Cross(Vector3.up, dir) * (U() < 0.5f ? 1f : -1f);
                for (float t = -len * 0.5f + 8f; t < len * 0.5f - 6f; t += cfg.powerPoleSpacing)
                {
                    var p = s.Mid + dir * t + side * (hw + cfg.sidewalkWidth - 0.4f); p.y = H(p) + cfg.asphaltLift + cfg.curbHeight;
                    if (TryPut(P("ZR_PowerPole"), sideT, p, Face(dir), 0.3f)) poles++;
                }
            }

            // ---- block lots: billboards in courtyards facing a street, fences in the gaps between buildings near the base
            var blocks = new List<(Vector3 c, float dist, string ground)>();
            foreach (Transform t in roads)
                if (t.name.StartsWith("ZR_Lot_")) blocks.Add((t.position, (t.position - g.origin).magnitude, t.name));
            int boards = 0;
            foreach (var b in blocks.Where(q => q.dist > 1f && q.dist + lotHalf < zone.maxRadius).OrderBy(_ => rnd.Next()))
            {
                if (boards >= cfg.billboards) break;
                for (int tries = 0; tries < 12; tries++)
                {
                    int e = rnd.Next(4);
                    var nrm = Quaternion.Euler(0f, e * 90f, 0f) * Vector3.forward;
                    var p = b.c + nrm * (lotHalf - 7f) + Vector3.Cross(Vector3.up, nrm) * ((U() * 2f - 1f) * (lotHalf - 12f));
                    p.y = H(p) + cfg.lotLift;
                    if (TryPut(P("ZR_Billboard"), lotT, p, Face(nrm), 1f)) { boards++; break; }
                }
            }
            int fences = 0;
            var fence = P("ZR_ChainFence");
            foreach (var b in blocks.Where(q => q.dist > 1f && q.dist <= g.pitch * (cfg.fenceRings + 0.5f)))
                for (int e = 0; e < 4; e++)
                {
                    var nrm = Quaternion.Euler(0f, e * 90f, 0f) * Vector3.forward;
                    var along = Vector3.Cross(Vector3.up, nrm);
                    for (float t = -lotHalf + 4f; t <= lotHalf - 4f; t += 4f)
                    {
                        if (U() < cfg.fenceGapShare) continue;
                        var p = b.c + nrm * (lotHalf - 1f) + along * t; p.y = H(p) + cfg.lotLift;
                        // not in front of a building: those already make the street wall
                        if (Physics.CheckBox(p - nrm * 3.5f + Vector3.up * 2f, new Vector3(2f, 1.5f, 2f), Quaternion.LookRotation(nrm), ~0, QueryTriggerInteraction.Ignore)) continue;
                        if (TryPut(fence, lotT, p, Face(nrm) * Quaternion.Euler(0f, (U() * 2f - 1f) * 3f, 0f), 0.05f)) fences++;
                    }
                }

            // ---- the base yard
            string baseNote = "";
            if (cfg.dressBase)
            {
                var c = g.origin; c.y = H(c) + cfg.lotLift;
                int checkpoints = 0, parked = 0, stacks = 0; bool sign = false;
                for (int e = 0; e < 4; e++)
                {
                    var d = Quaternion.Euler(0f, e * 90f, 0f) * Vector3.forward;   // toward this street
                    var perp = Vector3.Cross(Vector3.up, d);
                    for (float slide = 0f; slide <= 16f; slide += 4f)
                    {
                        bool done = false;
                        foreach (float sg in new[] { 1f, -1f })
                        {
                            var mid = c + d * (lotHalf - 2.5f) + perp * slide * sg;
                            var booth = mid + perp * 4.5f - d * 1.5f;
                            if (!Fits(P("ZR_GuardBooth"), booth, Face(d), 0.4f) || !Fits(P("ZR_BoomBarrier"), mid - perp * 2.5f, Face(-perp), 0.2f)) continue;
                            Put(P("ZR_GuardBooth"), baseT, booth, Face(d));
                            Put(P("ZR_BoomBarrier"), baseT, mid - perp * 2.5f, Face(-perp));
                            if (!sign) sign = TryPut(P("ZR_HavenSign"), baseT, mid - perp * 9f, Face(d), 0.3f);
                            checkpoints++; done = true; break;
                        }
                        if (done) break;
                    }
                }
                // corners: a vehicle park under a camouflage net, and container stacks
                for (int k = 0; k < 4; k++)
                {
                    float sx = k % 2 == 0 ? 1f : -1f, sz = k < 2 ? 1f : -1f;
                    var corner = c + new Vector3(sx * (lotHalf - 9f), 0f, sz * (lotHalf - 9f));
                    var alongX = new Vector3(1f, 0f, 0f);
                    if (k % 2 == 0)
                    {
                        if (TryPut(P("ZR_MilitaryTruck"), baseT, corner, Face(Vector3.forward * sz), 0.5f))
                        {
                            parked++;
                            Put(P("ZR_CamoNet"), baseT, corner, Quaternion.identity);
                        }
                        if (TryPut(P("ZR_Jeep"), baseT, corner - alongX * sx * 5f, Face(Vector3.forward * sz), 0.5f)) parked++;
                    }
                    else
                    {
                        var names = new[] { "ZR_Container_Olive", "ZR_Container_Red", "ZR_Container_Blue" };
                        var rot = Face(alongX);
                        var a = corner + Vector3.forward * sz * 1.4f;
                        var b2 = corner - Vector3.forward * sz * 1.4f;
                        if (TryPut(P(names[rnd.Next(3)]), baseT, a, rot, 0.05f))
                        {
                            stacks++;
                            if (TryPut(P(names[rnd.Next(3)]), baseT, b2, rot, 0.05f))
                                Put(P(names[rnd.Next(3)]), baseT, (a + b2) * 0.5f + Vector3.up * 2.6f, rot * Quaternion.Euler(0f, 8f, 0f));
                        }
                    }
                }
                baseNote = $"Base yard: {checkpoints} checkpoints, HAVEN sign {(sign ? "up" : "found no room")}, {parked} vehicles parked, {stacks} container stacks.\n";
            }

            Undo.CollapseUndoOperations(undo);
            var report = $"Dressed the city under Map/{DressRoot}:\n  sidewalks: {string.Join(", ", counts.Select(kv => $"{kv.Value} {kv.Key.Replace("ZR_", "")}"))}\n" +
                         $"  {signs} street and stop signs, {poles} power poles, {boards} billboards, {fences} fence panels.\n  " + baseNote;
            return report + MapCleanupTools.RebakeAndSave(mapT);
        }

        // ================================================================ lamps, traffic lights, wrecks

        static string StreetFurniture(CityGridConfig cfg, Grid g, List<Street> streets, ZoneManager zone, Transform mapT, System.Random rnd)
        {
            float U() => (float)rnd.NextDouble();
            var root = new GameObject(StreetsRoot).transform;
            root.SetParent(mapT, false);
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Lay out city");
            Transform Group(string n) { var t = new GameObject(n).transform; t.SetParent(root, false); return t; }
            var lampsT = Group("StreetLamps"); var trafficT = Group("TrafficLights"); var carsT = Group("Vehicles");
            var lampOn = CityPropsTools.Prefab("ZR_StreetLamp_On");
            var lampOff = CityPropsTools.Prefab("ZR_StreetLamp_Broken");
            var traffic = CityPropsTools.Prefab("ZR_TrafficLight");
            var bus = CityPropsTools.Prefab("ZR_Bus_Wreck");
            var police = CityPropsTools.Prefab("ZR_Car_Police");
            var cars = new[] { "ZR_Car_Sedan_Burnt", "ZR_Car_Sedan_Blue", "ZR_Car_Hatch_Red", "ZR_Car_Hatch_Cream" }.Select(CityPropsTools.Prefab).ToArray();
            if (lampOn == null || lampOff == null || traffic == null || bus == null || cars.Any(c => c == null)) return "Street furniture: SKIPPED, city prop prefabs missing (props build).\n";
            var armLamp = CityPropsTools.ArmDir(CityPropsTools.PrefabBounds(lampOn));
            var armTraffic = CityPropsTools.ArmDir(CityPropsTools.PrefabBounds(traffic));
            float hw = cfg.roadWidth * 0.5f, len = cfg.blockPitch - g.corr;
            float reach = zone.maxRadius + g.pitch * 0.5f;   // past this the fog hides the street: nothing to place
            GameObject Spawn(GameObject prefab, Transform parent, Vector3 pos, Quaternion rot)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                go.transform.SetPositionAndRotation(pos, rot);
                return go;
            }
            Quaternion Arm(Vector3 arm, Vector3 toward) => Quaternion.Euler(0f, Quaternion.FromToRotation(arm, toward).eulerAngles.y, 0f);

            int lamps = 0, working = 0, lights = 0, vehicles = 0, buses = 0;
            var usable = streets.Where(s => (s.Mid - g.origin).magnitude < reach).ToList();
            foreach (var s in usable)
            {
                var dir = s.Dir; var side = Vector3.Cross(Vector3.up, dir);
                bool inZone = (s.Mid - g.origin).magnitude < zone.maxRadius;
                // lamps: alternating sides along the street
                int k = 0;
                for (float t = -len * 0.5f + cfg.lampSpacing * 0.5f; t < len * 0.5f - 4f; t += cfg.lampSpacing, k++)
                {
                    float sd = (k % 2 == 0) ? 1f : -1f;
                    var p = s.Mid + dir * t + side * sd * (hw + cfg.lampFromCurb);
                    p.y += cfg.asphaltLift + cfg.curbHeight;
                    bool on = inZone && working < cfg.maxWorkingLamps && U() < cfg.lampsWorkingShare;
                    var go = Spawn(on ? lampOn : lampOff, lampsT, p, Arm(armLamp, -side * sd));
                    if (on)
                    {
                        working++;
                        if (U() < cfg.flickerShare)
                        {
                            var l = go.GetComponentInChildren<Light>();
                            if (l != null) l.gameObject.AddComponent<FlickerLight>().style = FlickerLight.Style.FailingLamp;
                        }
                    }
                    lamps++;
                }
                // wrecks: parked along the curb, crashed across the lanes, now and then a bus
                if ((s.Mid - g.origin).magnitude < cfg.vehicleClearOfBase) continue;
                var spots = new List<float>();
                int count = rnd.Next(cfg.carsPerStreet.x, cfg.carsPerStreet.y + 1);
                bool withBus = U() < cfg.busShare;
                for (int c = 0; c < count + (withBus ? 1 : 0); c++)
                {
                    bool isBus = withBus && c == 0;
                    var prefab = isBus ? bus : (U() < cfg.policeShare && police != null ? police : cars[rnd.Next(cars.Length)]);
                    float size = CityPropsTools.PrefabSize(prefab).magnitude;
                    for (int tries = 0; tries < 12; tries++)
                    {
                        float t = (U() * 2f - 1f) * (len * 0.5f - size);
                        if (spots.Any(q => Mathf.Abs(q - t) < size + 2f)) continue;
                        bool crashed = !isBus && U() < cfg.crashedShare;
                        float sd = U() < 0.5f ? 1f : -1f;
                        float lateral = crashed ? (U() * 2f - 1f) * (hw - 2f) : sd * (hw - cfg.parkedFromCurb - (isBus ? 0.4f : 0f));
                        var p = s.Mid + dir * t + side * lateral;
                        p.y += cfg.asphaltLift;
                        var heading = Quaternion.Euler(0f, crashed ? (U() * 2f - 1f) * 65f : (U() * 2f - 1f) * 4f + (U() < 0.5f ? 180f : 0f), 0f) * dir;
                        var rot = CityPropsTools.AlongAxis(prefab, heading);
                        if (crashed) rot *= Quaternion.Euler((U() * 2f - 1f) * 2f, 0f, (U() * 2f - 1f) * 3f);
                        Spawn(prefab, carsT, p, rot);
                        spots.Add(t); vehicles++; if (isBus) buses++;
                        break;
                    }
                }
            }
            // traffic lights: dead ones, on one corner of some crossings
            var nodes = usable.SelectMany(s => new[] { s.a, s.b }).Distinct().ToList();
            foreach (var n in nodes)
            {
                if (U() >= cfg.trafficLightShare) continue;
                float sx = U() < 0.5f ? 1f : -1f, sz = U() < 0.5f ? 1f : -1f;
                var p = n + new Vector3(sx * (hw + 1.2f), cfg.asphaltLift + cfg.curbHeight, sz * (hw + 1.2f));
                Spawn(traffic, trafficT, p, Arm(armTraffic, new Vector3(-sx, 0f, -sz)));
                lights++;
            }
            return $"Street furniture: {lamps} lamps ({working} working), {lights} traffic lights, {vehicles} wrecks ({buses} buses) on {usable.Count} streets.\n";
        }
    }
}
