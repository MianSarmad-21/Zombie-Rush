using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ZombieRush.EditorTools
{
    /// Furnishes the safe-base hall (re-runnable; replaces PlayerBase/HallInterior). The hall's own frame: X across
    /// it towards the AK rack's wall, Z along it; the walls are found by rays from the start point, so the layout
    /// follows the hall. Models from Blender/build_base_interior.py (lockers, cots, field table, radio, chairs,
    /// map board, med cabinet) plus the city props (generator, barrels, crates, sandbags, ammo boxes).
    ///   - sleeping quarters: four cots along the far part of the shotgun wall, locker banks either side of the far door;
    ///   - medical corner past the workbench on the AK wall: med cabinet over a stretcher cot, supply crates;
    ///   - command post past the AK wall's benches: field table, radio, two chairs, the map board on the wall;
    ///   - near corners: generator and fuel barrels, crate stacks and sandbags by the near door.
    /// The middle stays open. Every new prop gets a box collider and is occludee/batching static.
    static class BaseInteriorTools
    {
        const string M = "Assets/Models/2026-11-15_BaseProps/";
        const string P = "Assets/Prefabs/CityProps/";
        const float DoorClear = 2.2f;   // half the space kept free in front of each end door
        const float SideRay = 6f;       // wall-finding rays this far either side of the start

        static Vector3 origin, ax, az;   // hall frame
        static float xA, xB, zC, zD;     // wall distances along +X, -X, +Z, -Z
        static float doorC, doorD;       // where the far / near end doors are across the hall (X)
        static Transform root;

        [MenuItem("Zombie Rush/Level/Base Hall Interior (furnish the hall)", priority = 17)]
        static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play first."); return; }
            Debug.Log(Run());
        }

        public static string Run()
        {
            var baseRoot = GameObject.Find("PlayerBase");
            var rack = GameObject.Find("PlayerBase/WallRacks/Rack_Rifle");
            var sb = Object.FindAnyObjectByType<ZombieRush.World.SafeBase>();
            if (baseRoot == null || rack == null || sb == null) return "FAILED: needs PlayerBase, its wall racks (run Base Wall Racks first) and the SafeBase.";
            if (!sb.TryGetStart(out var start, out _)) return "FAILED: no start point.";
            var old = baseRoot.transform.Find("HallInterior");   // gone before measuring: its props would block the rays
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            ax = -Vector3.ProjectOnPlane(rack.transform.forward, Vector3.up).normalized;   // the rack faces into the hall
            az = Vector3.Cross(ax, Vector3.up).normalized;
            origin = start;
            // each wall by rays clear of the end doors and the pillars; then where each end door is
            xA = Wall(ax, az); xB = Wall(-ax, az); zC = Wall(az, ax); zD = Wall(-az, ax);
            doorC = Door(az, ax, zC); doorD = Door(-az, ax, zD);
            if (xA <= 0f || xB <= 0f || zC <= 0f || zD <= 0f) return $"FAILED: walls not found ({xA:0.0}, {xB:0.0}, {zC:0.0}, {zD:0.0}).";

            root = new GameObject("HallInterior").transform;
            Undo.RegisterCreatedObjectUndo(root.gameObject, "hall interior");
            root.SetParent(baseRoot.transform, false);

            // sleeping quarters (far end of the shotgun wall, past its benches): cots with their heads to the wall
            for (int i = 0; i < 4; i++) Put(M + "ZR_ArmyCot.fbx", -xB + 1.05f, zC - 2.0f - i * 1.4f, 180f, "Cot");
            // locker banks against the far wall, either side of its door, facing into the hall
            foreach (float x in new[] { -DoorClear - 0.7f, -DoorClear - 1.95f, DoorClear + 0.7f, DoorClear + 1.95f })
                Put(M + "ZR_LockerBank.fbx", doorC + x, zC - 0.3f, 180f, "Lockers");
            Put(P + "ZR_AmmoBoxes.prefab", doorC - DoorClear - 3.0f, zC - 0.5f, 170f, "AmmoBoxes", false);

            // medical corner (far end of the AK wall, past the workbench)
            Wall(M + "ZR_MedCabinet.fbx", true, zC - 1.5f, 1.25f, "MedCabinet");
            Put(M + "ZR_ArmyCot.fbx", xA - 0.45f, zC - 1.6f, 90f, "Stretcher");
            Put("Assets/Models/2026-11-28_Loot/ZR_SupplyCrate.fbx", xA - 1.5f, zC - 0.45f, 0f, "SupplyCrate");
            Put("Assets/Models/2026-11-28_Loot/ZR_SupplyCrate.fbx", xA - 2.3f, zC - 0.45f, 10f, "SupplyCrate");

            // command post (near end of the AK wall, past its benches)
            Put(M + "ZR_FieldTable.fbx", xA - 1.1f, -zD + 2.4f, 90f, "FieldTable");
            var radio = Put(M + "ZR_FieldRadio.fbx", xA - 1.0f, -zD + 2.7f, 100f, "FieldRadio", true, false);
            if (radio != null) radio.position += Vector3.up * 0.76f;
            Put(M + "ZR_FoldChair.fbx", xA - 1.85f, -zD + 2.0f, 90f, "Chair");
            Put(M + "ZR_FoldChair.fbx", xA - 1.9f, -zD + 2.9f, 75f, "Chair");
            Wall(M + "ZR_MapBoard.fbx", true, -zD + 2.4f, 1.15f, "MapBoard");
            Put(P + "ZR_Barrel_Blue.prefab", xA - 0.5f, -zD + 0.5f, 0f, "Barrel", false);

            // near corners: generator and fuel on the shotgun-wall side, crates and sandbags by the near door
            Put(P + "ZR_Generator.prefab", -xB + 1.1f, -zD + 1.3f, 90f, "Generator", false);
            Put(P + "ZR_Barrel_Rust.prefab", -xB + 0.55f, -zD + 2.9f, 20f, "Barrel");
            Put(P + "ZR_Barrel_Rust.prefab", -xB + 1.2f, -zD + 3.1f, 70f, "Barrel");
            Put(P + "ZR_Barrel_Blue.prefab", -xB + 0.6f, -zD + 3.6f, 0f, "Barrel");
            Put("Assets/Prefabs/Base/CrateStack.prefab", doorD - DoorClear - 1.3f, -zD + 0.9f, 10f, "CrateStack", false);
            Put("Assets/Prefabs/Base/CrateStack.prefab", doorD + DoorClear + 1.3f, -zD + 0.9f, -15f, "CrateStack", false);
            Put(P + "ZR_Sandbags.prefab", doorD - DoorClear, -zD + 1.5f, 0f, "Sandbags", false);
            Put(P + "ZR_Sandbags.prefab", doorD + DoorClear, -zD + 1.5f, 0f, "Sandbags", false);

            EditorSceneManager.MarkSceneDirty(baseRoot.scene);
            return $"Hall interior placed: {root.childCount} props. Hall walls +X {xA:0.0} -X {xB:0.0} +Z {zC:0.0} -Z {zD:0.0} m from the start, doors at X {doorC:0.0} / {doorD:0.0}.";
        }

        /// Distance from the start to the wall along `dir`, at chest height: the nearest of two rays SideRay either
        /// side of the start along `side` (clear of the end doors and the pillars beside them); 0 if none hits.
        static float Wall(Vector3 dir, Vector3 side)
        {
            float best = 0f;
            foreach (float off in new[] { -SideRay, SideRay })
            {
                float d = Hit(origin + Vector3.up * 1.2f + side * off, dir);
                if (d > 0f && (best == 0f || d < best)) best = d;
            }
            return best;
        }

        /// Where the door in the wall `wall` metres along `dir` is, across the hall (along `side`): the middle of the
        /// rays that pass through it.
        static float Door(Vector3 dir, Vector3 side, float wall)
        {
            float sum = 0f; int n = 0;
            for (float off = -SideRay; off <= SideRay; off += 0.5f)
            {
                float d = Hit(origin + Vector3.up * 1.2f + side * off, dir);
                if (d == 0f || d > wall + 1f) { sum += off; n++; }
            }
            return n > 0 ? sum / n : 0f;
        }

        static float Hit(Vector3 from, Vector3 dir)
        {
            foreach (var h in Physics.RaycastAll(from, dir, 60f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                if (h.collider.GetComponentInParent<CharacterController>() != null) continue;
                if (h.collider.GetComponentInParent<ZombieRush.World.BasePickup>() != null) continue;
                return h.distance;
            }
            return 0f;
        }

        /// A prop on the floor at hall (x, z), turned `yaw` degrees from facing +Z. Back-to-wall props are given
        /// by their middle. `collide` adds a box collider (prefabs bring their own). `toFloor` drops it onto the floor.
        static Transform Put(string path, float x, float z, float yaw, string name, bool collide = true, bool toFloor = true)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) { Debug.LogWarning("missing " + path); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, root);
            Undo.RegisterCreatedObjectUndo(go, name);
            go.name = name;
            Vector3 at = origin + ax * x + az * z;
            if (toFloor && Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore)) at.y = hit.point.y;
            else at.y = origin.y;
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(az, Vector3.up) * Quaternion.Euler(0f, yaw, 0f));
            Finish(go, collide);
            return go.transform;
        }

        /// A wall prop (back at its origin) on the AK wall (+X) or the shotgun wall, `z` along the hall, `height` up.
        static Transform Wall(string path, bool akWall, float z, float height, string name)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) { Debug.LogWarning("missing " + path); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, root);
            Undo.RegisterCreatedObjectUndo(go, name);
            go.name = name;
            Vector3 side = akWall ? ax : -ax;
            float d = akWall ? xA : xB;
            Vector3 probe = origin + az * z + Vector3.up * 1.2f;
            if (Physics.Raycast(probe, side, out var h, d + 3f, ~0, QueryTriggerInteraction.Ignore)) d = h.distance;
            Vector3 at = probe + side * (d - 0.005f);
            at.y = origin.y + height;
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-side, Vector3.up));
            Finish(go, true);
            return go.transform;
        }

        static void Finish(GameObject go, bool collide)
        {
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic);
            if (!collide || go.GetComponentInChildren<Collider>() != null) return;
            // the meshes' bounds in the prop's own frame
            bool any = false;
            Bounds b = default;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                Matrix4x4 m = go.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 pt = m.MultiplyPoint3x4(c);
                    if (!any) { b = new Bounds(pt, Vector3.zero); any = true; } else b.Encapsulate(pt);
                }
            }
            if (!any) return;
            var col = go.AddComponent<BoxCollider>();
            col.center = b.center;
            col.size = b.size;
        }
    }
}
