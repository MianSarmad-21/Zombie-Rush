using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ZombieRush.Data;

namespace ZombieRush.EditorTools
{
    /// Swaps heavy building mesh colliders in the open scene for the building's own simpler LOD model
    /// (settings in PerformanceConfig). Same shape, a fraction of the triangles: faster physics queries,
    /// less memory, and fewer window-frame snags for zombies. Undo-able; safe to run again.
    public static class ColliderSimplifier
    {
        [MenuItem("Zombie Rush/Level/Simplify Building Colliders")]
        public static void RunMenu() => Debug.Log(Run());

        public static string Run()
        {
            var cfg = PerformanceConfig.Current;
            var terrain = Terrain.activeTerrain;
            int swapped = 0, skipped = 0, convexed = 0;
            long before = 0, after = 0;

            foreach (var mc in Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include))
            {
                if (mc.sharedMesh == null || mc.convex) continue;
                long tris = Triangles(mc.sharedMesh);
                if (tris < cfg.colliderMinTriangles) continue;

                var group = mc.GetComponentInParent<LODGroup>();
                var simple = group != null ? SimplerMesh(group, mc.transform, cfg.colliderLod) : null;
                long simpleTris = simple != null ? Triangles(simple) : tris;
                if (simple == null || simple == mc.sharedMesh || simpleTris > tris * cfg.colliderMaxShare)
                {
                    if (HighUp(mc, terrain, cfg.colliderConvexAboveGround))
                    {
                        Undo.RecordObject(mc, "Convex rooftop collider");
                        mc.convex = true;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(mc);
                        convexed++;
                    }
                    else skipped++;
                    continue;
                }

                Undo.RecordObject(mc, "Simplify building collider");
                mc.sharedMesh = simple;
                PrefabUtility.RecordPrefabInstancePropertyModifications(mc);
                before += tris;
                after += simpleTris;
                swapped++;
            }

            if (swapped + convexed > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return $"Simplify Building Colliders: {swapped} swapped ({before:N0} -> {after:N0} triangles), {convexed} high-up colliders made convex, " +
                   $"{skipped} heavy colliders left (no simpler model, at ground level).";
        }

        static bool HighUp(Collider c, Terrain terrain, float minHeight)
        {
            if (minHeight <= 0f || terrain == null) return false;
            var b = c.bounds;
            float ground = terrain.SampleHeight(b.center) + terrain.transform.position.y;
            return b.min.y - ground >= minHeight;
        }

        /// The mesh of LOD `lod` (or the last LOD if there are fewer) whose renderer sits exactly where the collider does.
        static Mesh SimplerMesh(LODGroup group, Transform colliderTransform, int lod)
        {
            var lods = group.GetLODs();
            if (lods.Length < 2) return null;
            var level = lods[Mathf.Clamp(lod, 1, lods.Length - 1)];
            foreach (var r in level.renderers)
            {
                if (r == null) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                if (SamePlace(r.transform, colliderTransform)) return mf.sharedMesh;
            }
            return null;
        }

        static bool SamePlace(Transform a, Transform b)
        {
            Matrix4x4 m = a.localToWorldMatrix, n = b.localToWorldMatrix;
            for (int i = 0; i < 16; i++) if (Mathf.Abs(m[i] - n[i]) > 1e-3f) return false;
            return true;
        }

        static long Triangles(Mesh mesh)
        {
            long t = 0;
            for (int i = 0; i < mesh.subMeshCount; i++) t += mesh.GetIndexCount(i) / 3;
            return t;
        }
    }
}
