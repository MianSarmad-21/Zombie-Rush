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
    /// Zombie Rush > Level > Safe Zone Power Fence (marker Temp/ZR_RunMapCleanup "powerfence"): shrinks the safe zone to
    /// the base's yard wall and gives the reason the dead stay out, an electric fence.
    ///   - SafeBase.outline = the yard wall's outer line (convex hull of FortressHaven/YardWall, gates bridged), radius =
    ///     its farthest point plus the shock reach (spawners keep that clear);
    ///   - insulator posts (Blender/power_fence_build.py: FencePost.fbx) along the wall top every postSpacing metres, and
    ///     live wires (glowing lines, PowerFence scrolls pulses along them) strung between them run by run, broken at the
    ///     gates; spare lines for the crackles between the wires;
    ///   - each gate: a pylon on both pillars (GatePylon.fbx), arcs between them (GateCurrent), a glow light and a hum;
    ///     a power switch (Blender/power_switch_build.py: PowerSwitch.fbx, GateSwitch) on the wall inside the gate and
    ///     another outside;
    ///   - everything under PlayerBase/PowerFence (the old UVPerimeter is removed). Saves the scene.
    /// Art: Blender/power_fence_build.py. Sounds: Tools/Audio/make_power_sounds.py. Tuning: Assets/Data/SafeZonePowerConfig.
    public static class PowerFenceTools
    {
        const string ArtDir = "Assets/Models/2026-12-02_PowerFence";
        const string ConfigPath = "Assets/Data/SafeZonePowerConfig.asset";
        const string SfxDir = "Assets/Audio/SFX";
        const string RootName = "PowerFence";
        const string OldRootName = "UVPerimeter";
        const string GlowBase = "Assets/Resources/ZombieRush/Fx/Fx_Glow.mat";
        const float GateMinWidth = 2.5f;
        const int Crackles = 3;

        [MenuItem("Zombie Rush/Level/Safe Zone Power Fence")]
        static void Menu() => Debug.Log("Zombie Rush: " + Run());

        public static string Run()
        {
            var sb = new StringBuilder();
            var safe = Object.FindAnyObjectByType<SafeBase>(FindObjectsInactive.Include);
            if (safe == null) return "FAILED: no SafeBase (open MainLevel).";
            var wall = GameObject.Find("FortressHaven/YardWall");
            if (wall == null) return "FAILED: no FortressHaven/YardWall.";
            var postModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{ArtDir}/FencePost.fbx");
            var pylonModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{ArtDir}/GatePylon.fbx");
            var switchModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{ArtDir}/PowerSwitch.fbx");
            if (postModel == null || pylonModel == null || switchModel == null)
                return "FAILED: run Blender/power_fence_build.py first (no FencePost/GatePylon/PowerSwitch in " + ArtDir + ").";
            var cfg = Config();
            floorY = safe.Center.y;

            // ---- the wall line
            var hull = Hull(wall);
            if (hull.Count < 3) return "FAILED: YardWall outline has " + hull.Count + " points.";
            Undo.RecordObject(safe, "Power fence");
            safe.power = cfg;
            safe.outline = hull.ToArray();
            safe.halfCircle = false;
            var c2 = new Vector2(safe.Center.x, safe.Center.z);
            safe.radius = hull.Max(p => (p - c2).magnitude) + cfg.wallClearance + cfg.shockReach;
            EditorUtility.SetDirty(safe);
            int winding = Winding(hull);
            var cum = new float[hull.Count + 1];
            for (int i = 0; i < hull.Count; i++) cum[i + 1] = cum[i] + (hull[(i + 1) % hull.Count] - hull[i]).magnitude;
            float perimeter = cum[hull.Count];
            sb.AppendLine($"Outline: {hull.Count} points, {perimeter:0} m round, safe radius (for spawners) {safe.radius:0.0} m, shock reach {cfg.shockReach + cfg.wallClearance:0.0} m.");

            var gates = Gates(hull, c2);
            sb.AppendLine($"Gates: {gates.Count} ({string.Join(", ", gates.Select(g => $"{(g.b - g.a).magnitude:0.0} m at ({(g.a.x + g.b.x) / 2f:0.0}, {(g.a.y + g.b.y) / 2f:0.0})"))}).");

            // ---- the root (the old one and the old UV perimeter go)
            foreach (var n in new[] { RootName, OldRootName })
            {
                var old = safe.transform.Find(n);
                if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            }
            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Power fence");
            root.transform.SetParent(safe.transform, false);
            root.transform.position = Vector3.zero; root.transform.rotation = Quaternion.identity;
            var fence = root.AddComponent<PowerFence>();
            fence.safeBase = safe; fence.config = cfg;

            var wireMat = GlowMaterial("Fence_Wire", cfg, repeat: true);
            wireMat.mainTextureScale = new Vector2(cfg.wireTiling, 1f);
            var arcMat = GlowMaterial("Fence_Arc", cfg, repeat: false);
            var lampMat = LampMaterial(cfg);

            // ---- posts along the wall, not across the gates; a last post each side of every gate (on the wall, not the pillar)
            var gateSpans = gates.Select(g => (from: Param(hull, cum, g.a), to: Param(hull, cum, g.b))).ToList();
            float typical = TypicalWallTop(wall, hull, winding, cfg);
            var posts = new List<(float s, Vector3 pos, Vector3 n)>();
            for (float s = cfg.postSpacing * 0.5f; s < perimeter; s += cfg.postSpacing)
            {
                if (gateSpans.Any(g => InSpan(s, g.from - 1.5f, g.to + 1.5f, perimeter))) continue;
                if (TryPost(wall, hull, cum, winding, s, cfg, typical, out var at)) posts.Add((s, at.pos, at.n));
            }
            foreach (var g in gateSpans)
                foreach (var (s0, dir) in new[] { (g.from, -1f), (g.to, 1f) })
                    for (float step = 0.4f; step <= 3f; step += 0.2f)
                    {
                        float s = Wrap(s0 + dir * step, perimeter);
                        if (!TryPost(wall, hull, cum, winding, s, cfg, typical, out var at)) continue;
                        posts.RemoveAll(p => Mathf.Abs(Wrap(p.s - s + perimeter * 0.5f, perimeter) - perimeter * 0.5f) < cfg.postSpacing * 0.5f);
                        posts.Add((s, at.pos, at.n));
                        break;
                    }
            posts.Sort((x, y) => x.s.CompareTo(y.s));
            var postRoot = Child(root, "Posts");
            foreach (var p in posts)
            {
                var post = (GameObject)PrefabUtility.InstantiatePrefab(postModel, postRoot.transform);
                post.name = "FencePost";
                post.transform.SetPositionAndRotation(p.pos, Facing(p.n, postModel));
                NoShadows(post);
            }

            // ---- wires: one line per height for each run of posts between two gates
            var runs = new List<List<(float s, Vector3 pos, Vector3 n)>>();
            if (posts.Count > 0)
            {
                // start the walk just after a gate so no run is split by the loop's seam
                int start = 0;
                for (int i = 0; i < posts.Count; i++)
                {
                    var prev = posts[(i - 1 + posts.Count) % posts.Count];
                    if (gateSpans.Any(g => Between(prev.s, posts[i].s, g, perimeter))) { start = i; break; }
                }
                var cur = new List<(float, Vector3, Vector3)>();
                for (int k = 0; k < posts.Count; k++)
                {
                    var p = posts[(start + k) % posts.Count];
                    if (cur.Count > 0 && gateSpans.Any(g => Between(cur[cur.Count - 1].Item1, p.s, g, perimeter))) { runs.Add(cur); cur = new List<(float, Vector3, Vector3)>(); }
                    cur.Add(p);
                }
                if (cur.Count > 0) runs.Add(cur);
                if (gates.Count == 0 && runs.Count == 1) runs[0].Add(runs[0][0]);   // no gate: a closed loop
            }
            var wireRoot = Child(root, "Wires");
            var wires = new List<LineRenderer>();
            for (int r = 0; r < runs.Count; r++)
            {
                if (runs[r].Count < 2) continue;
                foreach (float h in cfg.wireHeights)
                {
                    var pts = new List<Vector3>();
                    for (int i = 0; i < runs[r].Count; i++)
                    {
                        var p = runs[r][i];
                        Vector3 at = p.pos + Vector3.up * h + p.n * cfg.wireOffset;
                        if (i > 0)
                        {
                            var q = runs[r][i - 1];
                            Vector3 from = q.pos + Vector3.up * h + q.n * cfg.wireOffset;
                            pts.Add((from + at) * 0.5f + Vector3.down * cfg.wireSag);
                        }
                        pts.Add(at);
                    }
                    var line = Line(wireRoot, $"Wire{r}_{h:0.00}", wireMat, cfg.wireWidth, LineTextureMode.Tile);
                    line.positionCount = pts.Count; line.SetPositions(pts.ToArray());
                    wires.Add(line);
                }
            }
            var crackleRoot = Child(root, "Crackles");
            var crackles = new List<LineRenderer>();
            for (int i = 0; i < Crackles; i++)
            {
                var l = Line(crackleRoot, "Crackle" + i, arcMat, cfg.arcWidth * 0.6f, LineTextureMode.Stretch);
                l.positionCount = 2; l.SetPositions(new[] { Vector3.zero, Vector3.up });
                crackles.Add(l);
            }

            // ---- each gate: pylons, arcs, glow, hum, two switches
            var gateRoot = Child(root, "Gates");
            var currents = new List<GateCurrent>();
            int switches = 0;
            for (int gi = 0; gi < gates.Count; gi++)
            {
                var g = gates[gi];
                var gr = Child(gateRoot, "Gate" + gi);
                Vector2 along2 = (g.b - g.a).normalized;
                Vector2 n2 = Outward(g.a, g.b, winding);
                Vector3 along = new Vector3(along2.x, 0f, along2.y), n = new Vector3(n2.x, 0f, n2.y);
                Vector2 mid2 = (g.a + g.b) * 0.5f - n2 * cfg.gateLineInset;
                float groundMid = LowGround(mid2);
                Vector3 mid = new Vector3(mid2.x, groundMid + 1.0f, mid2.y);
                // the pillar faces: cast out from the middle of the opening along the line each way
                Vector3 faceA = PillarFace(wall, mid, -along, (g.b - g.a).magnitude + 2f) ?? new Vector3(g.a.x, 0f, g.a.y) - n * cfg.gateLineInset;
                Vector3 faceB = PillarFace(wall, mid, along, (g.b - g.a).magnitude + 2f) ?? new Vector3(g.b.x, 0f, g.b.y) - n * cfg.gateLineInset;
                Vector3 footA = faceA + along * 0.12f, footB = faceB - along * 0.12f;
                footA.y = LowGround(new Vector2(footA.x, footA.z)); footB.y = LowGround(new Vector2(footB.x, footB.z));
                foreach (var (foot, face) in new[] { (footA, along), (footB, -along) })
                {
                    var py = (GameObject)PrefabUtility.InstantiatePrefab(pylonModel, gr.transform);
                    py.name = "GatePylon";
                    py.transform.SetPositionAndRotation(foot, Facing(face, pylonModel));
                    NoShadows(py);
                }
                var cur = gr.AddComponent<GateCurrent>();
                cur.config = cfg; cur.safeBase = safe; cur.index = gi;
                cur.lineA = footA; cur.lineB = footB; cur.outward = n;
                var arcs = new List<LineRenderer>();
                var arcRoot = Child(gr, "Arcs");
                for (int k = 0; k < cfg.gateArcHeights.Length; k++)
                {
                    var l = Line(arcRoot, "Arc" + k, arcMat, cfg.arcWidth, LineTextureMode.Stretch);
                    float h = cfg.gateArcHeights[k];
                    l.positionCount = 2; l.SetPositions(new[] { footA + Vector3.up * h, footB + Vector3.up * h });
                    arcs.Add(l);
                }
                cur.arcs = arcs.ToArray();
                var lgo = new GameObject("Glow");
                lgo.transform.SetParent(gr.transform, false);
                lgo.transform.position = (footA + footB) * 0.5f + Vector3.up * 1.3f;
                var light = lgo.AddComponent<Light>();
                light.type = LightType.Point; light.color = cfg.currentColor; light.intensity = cfg.gateLightIntensity;
                light.range = cfg.gateLightRange; light.shadows = LightShadows.None;
                cur.glow = light;
                var hum = lgo.AddComponent<AudioSource>();
                hum.playOnAwake = false; hum.loop = true; hum.spatialBlend = 1f; hum.rolloffMode = AudioRolloffMode.Linear;
                hum.minDistance = 1f; hum.maxDistance = cfg.humDistance; hum.dopplerLevel = 0f;
                cur.hum = hum;
                currents.Add(cur);

                // switches: inside on the pillar by A, outside on the pillar by B
                foreach (var (face, outside) in new[] { (faceA - along * cfg.switchBeside, false), (faceB + along * cfg.switchBeside, true) })
                {
                    Vector3 side = outside ? n : -n;
                    Vector3 from = new Vector3(face.x, 0f, face.z) + side * 2.5f;
                    float ground = LowGround(new Vector2(from.x, from.z));
                    from.y = ground + cfg.switchHeight;
                    var hit = WallHit(wall, from, -side, 4f);
                    if (hit == null) { sb.AppendLine($"WARNING: gate {gi}: no wall for the {(outside ? "outside" : "inside")} switch."); continue; }
                    Vector3 wn = hit.Value.normal; wn.y = 0f; wn = wn.sqrMagnitude > 1e-4f ? wn.normalized : side;
                    var sw = (GameObject)PrefabUtility.InstantiatePrefab(switchModel, gr.transform);
                    sw.name = outside ? "SwitchOutside" : "SwitchInside";
                    sw.transform.SetPositionAndRotation(hit.Value.point, Facing(wn, switchModel));
                    NoShadows(sw);
                    var gs = sw.AddComponent<GateSwitch>();
                    gs.gate = cur; gs.outsideSwitch = outside; gs.front = wn;
                    gs.lever = sw.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Lever");
                    gs.lamp = sw.GetComponentsInChildren<Renderer>(true).FirstOrDefault(x => x.name == "LampLive");
                    gs.lampOff = sw.GetComponentsInChildren<Renderer>(true).FirstOrDefault(x => x.name == "LampOff");
                    if (gs.lamp != null) gs.lamp.sharedMaterial = lampMat;
                    if (gs.lampOff != null) gs.lampOff.sharedMaterial = lampMat;
                    switches++;
                }
            }

            fence.wires = wires.ToArray(); fence.crackles = crackles.ToArray(); fence.gates = currents.ToArray();
            EditorUtility.SetDirty(fence);
            sb.AppendLine($"Placed {posts.Count} posts, {wires.Count} wires in {runs.Count} runs, {currents.Count} gate currents, {switches} switches.");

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

        static SafeZonePowerConfig Config()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<SafeZonePowerConfig>(ConfigPath);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<SafeZonePowerConfig>();
                AssetDatabase.CreateAsset(cfg, ConfigPath);
            }
            AudioClip Clip(string n) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxDir}/{n}.wav");
            if (cfg.zap == null) cfg.zap = Clip("Fence_Zap");
            if (cfg.hum == null) cfg.hum = Clip("Fence_Hum");
            if (cfg.switchSound == null) cfg.switchSound = Clip("Fence_Switch");
            if (cfg.powerUpSound == null) cfg.powerUpSound = Clip("Fence_PowerUp");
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

        // ---- distance round the outline

        static float Param(List<Vector2> hull, float[] cum, Vector2 p)
        {
            float best = float.MaxValue, at = 0f;
            for (int i = 0; i < hull.Count; i++)
            {
                Vector2 a = hull[i], b = hull[(i + 1) % hull.Count], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                float d = (p - (a + ab * t)).sqrMagnitude;
                if (d < best) { best = d; at = cum[i] + t * ab.magnitude; }
            }
            return at;
        }

        static void PointAt(List<Vector2> hull, float[] cum, int winding, float s, out Vector2 q, out Vector2 n)
        {
            int i = 0;
            while (i < hull.Count - 1 && cum[i + 1] < s) i++;
            Vector2 a = hull[i], b = hull[(i + 1) % hull.Count];
            float len = Mathf.Max(1e-4f, cum[i + 1] - cum[i]);
            q = Vector2.Lerp(a, b, (s - cum[i]) / len);
            n = Outward(a, b, winding);
        }

        static float Wrap(float s, float per) => ((s % per) + per) % per;

        static bool InSpan(float s, float from, float to, float per)
        {
            float len = Wrap(to - from, per);
            return Wrap(s - from, per) <= len;
        }

        /// A gate lies on the way round from post x to post y.
        static bool Between(float x, float y, (float from, float to) g, float per)
        {
            float span = Wrap(y - x, per);
            return Wrap(g.from - x, per) < span && Wrap(g.to - x, per) < span;
        }

        // ---- the wall

        /// Height of the yard wall's top at a point (only the wall itself: the fortress or a roof over it don't count), or
        /// -1 where there is no wall.
        static float WallTop(GameObject wall, Vector2 p)
        {
            float best = -1f;
            foreach (var h in Physics.RaycastAll(new Vector3(p.x, 40f, p.y), Vector3.down, 80f, ZombieRush.Core.GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
                if (h.collider.transform.IsChildOf(wall.transform) && h.point.y > best) best = h.point.y;
            return best;
        }

        /// The wall's usual top height (pillars stand higher): the most common height round the line.
        static float TypicalWallTop(GameObject wall, List<Vector2> hull, int winding, SafeZonePowerConfig cfg)
        {
            var hs = new List<float>();
            for (int i = 0; i < hull.Count; i++)
            {
                Vector2 a = hull[i], b = hull[(i + 1) % hull.Count], n = Outward(a, b, winding);
                for (float k = 0.25f; k < 1f; k += 0.25f)
                {
                    float h = WallTop(wall, Vector2.Lerp(a, b, k) - n * cfg.postInset);
                    if (h > 0.8f) hs.Add(Mathf.Round(h * 10f) / 10f);
                }
            }
            return hs.Count == 0 ? 2.5f : hs.GroupBy(h => h).OrderByDescending(gr => gr.Count()).First().Key;
        }

        /// A post on the wall top at distance s round the line; not on a pillar or anything higher than the usual wall.
        static bool TryPost(GameObject wall, List<Vector2> hull, float[] cum, int winding, float s, SafeZonePowerConfig cfg, float typical,
                            out (Vector3 pos, Vector3 n) at)
        {
            PointAt(hull, cum, winding, s, out var q, out var n2);
            Vector2 p = q - n2 * cfg.postInset;
            float top = WallTop(wall, p);
            at = default;
            if (top < 0.8f || Mathf.Abs(top - typical) > 0.3f) return false;
            at = (new Vector3(p.x, top, p.y), new Vector3(n2.x, 0f, n2.y));
            return true;
        }

        /// The first yard wall face along a ray (props in front are skipped).
        static RaycastHit? WallHit(GameObject wall, Vector3 from, Vector3 dir, float range)
        {
            var hits = Physics.RaycastAll(from, dir, range, ZombieRush.Core.GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
            foreach (var h in hits) if (h.collider.transform.IsChildOf(wall.transform)) return h;
            return null;
        }

        static Vector3? PillarFace(GameObject wall, Vector3 from, Vector3 dir, float range)
        {
            var h = WallHit(wall, from, dir, range);
            if (h == null) return null;
            var p = h.Value.point; p.y = 0f;
            return p;
        }

        static float Ground(Vector2 p)
        {
            return Physics.Raycast(new Vector3(p.x, 40f, p.y), Vector3.down, out var hit, 80f, ZombieRush.Core.GameLayers.WorldMask, QueryTriggerInteraction.Ignore)
                ? hit.point.y : 0f;
        }

        /// Height of the base's floor (SafeBase centre), set at the start of Run.
        static float floorY;
        const float FloorProbe = 1.2f;

        /// The ground under a point: the first surface down from a little over the base's floor (tents, crates and the
        /// wall top stand higher; the fortress model has faces buried under the floor, which a probe from high up finds).
        static float LowGround(Vector2 p)
        {
            return Physics.Raycast(new Vector3(p.x, floorY + FloorProbe, p.y), Vector3.down, out var hit, FloorProbe + 3f,
                                   ZombieRush.Core.GameLayers.WorldMask, QueryTriggerInteraction.Ignore) ? hit.point.y : Ground(p);
        }

        // ---- objects and materials

        static GameObject Child(GameObject parent, string name)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent.transform, false);
            return g;
        }

        /// Turn a Blender model to face `dir` (its front, Blender -Y, along dir), keeping the import's own axis turn
        /// (Blender Z up comes in as a -90 degree X turn on the model's root).
        static Quaternion Facing(Vector3 dir, GameObject model) =>
            Quaternion.LookRotation(dir, Vector3.up) * model.transform.localRotation;

        static void NoShadows(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static LineRenderer Line(GameObject parent, string name, Material mat, float width, LineTextureMode mode)
        {
            var go = Child(parent, name);
            var l = go.AddComponent<LineRenderer>();
            l.useWorldSpace = true;
            l.sharedMaterial = mat;
            l.widthMultiplier = width;
            l.textureMode = mode;
            l.alignment = LineAlignment.View;
            l.numCapVertices = 0; l.numCornerVertices = 1;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; l.receiveShadows = false;
            l.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            l.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return l;
        }

        /// Additive copy of the effects' glow material with one of the fence textures (wire: tiles along u).
        static Material GlowMaterial(string texName, SafeZonePowerConfig cfg, bool repeat)
        {
            string texPath = $"{ArtDir}/Textures/{texName}.png";
            var imp = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (imp != null)
            {
                imp.alphaIsTransparency = true; imp.mipmapEnabled = true;
                imp.wrapModeU = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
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
            // light adds up: _Blend 2 (additive) too, or URP's material check puts the blend back to plain alpha
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            var c = cfg.currentColor * cfg.arcGlow; c.a = 0.6f;
            mat.color = c;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// The switch lamp: lit material with emission (GateSwitch colours it red, green or dark).
        static Material LampMaterial(SafeZonePowerConfig cfg)
        {
            string matPath = $"{ArtDir}/Materials/PF_SwitchLamp.mat";
            System.IO.Directory.CreateDirectory($"{ArtDir}/Materials");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "PF_SwitchLamp" };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetColor("_BaseColor", cfg.lampLive * 0.5f);
            mat.SetFloat("_Smoothness", 0.9f);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            mat.SetColor("_EmissionColor", cfg.lampLive * cfg.lampGlow);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
