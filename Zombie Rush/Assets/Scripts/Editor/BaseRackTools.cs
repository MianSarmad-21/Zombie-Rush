using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Data;
using ZombieRush.World;

namespace ZombieRush.EditorTools
{
    /// Builds the safe-base wall racks (re-runnable; replaces PlayerBase/WallRacks):
    ///   - removes the old table guns (the double-barrel and the old rifle on the benches);
    ///   - an AK rack on the wall between benches 1 and 2, a pump-shotgun rack between benches 3 and 4
    ///     (Blender/build_gun_racks.py: ZR_GunRack), four guns each, one BasePickup per gun (takeOnce, the same
    ///     network ids 0-7 the table guns had), the guns as they look in the player's hands;
    ///   - on each rack a name plate and, while the gun is not open yet this match (UnlockConfig), the locking bar
    ///     with a padlock (ZR_RackLock) and an "unlocks at wave N" sign;
    ///   - a grenade shelf (ZR_GrenadeShelf) beside the AK rack: three grenades, takeable once per wave break.
    static class BaseRackTools
    {
        const string Models = "Assets/Models/2026-11-15_BaseProps/";
        const float RackBottom = 0.45f;          // rack bottom above the floor, metres
        const float GunOut = 0.085f;             // gun's middle out from the rack's back
        const float GunLift = 0.035f;            // gun's middle above its hook arms
        const float ShelfHeight = 1.15f;         // grenade shelf top above the floor
        const float ShelfSide = 1.25f;           // grenade shelf this far beside the AK rack's middle
        const float PickupRadius = 1.0f;         // reach to take a gun off the rack
        const float ShotgunLength = 1.0f;        // the pump's length on the rack, metres
        static readonly float[] Rows = { 0.22f, 0.50f, 0.78f, 1.06f };   // ZR_GunRack's hook rows
        static readonly Color PlateText = new Color(0.94f, 0.78f, 0.37f);
        static readonly Color LockText = new Color(1f, 0.42f, 0.35f);

        [MenuItem("Zombie Rush/Level/Base Wall Racks (new guns, wave locks)", priority = 16)]
        static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play first."); return; }
            Debug.Log(Run());
        }

        public static string Run()
        {
            var log = new System.Text.StringBuilder();
            var baseRoot = GameObject.Find("PlayerBase");
            var furniture = baseRoot != null ? baseRoot.transform.Find("BaseFurniture") : null;
            if (furniture == null) return "FAILED: no PlayerBase/BaseFurniture.";
            var rifle = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Data/Weapon_Rifle.asset");
            var shotgun = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Data/Weapon_Shotgun.asset");

            // 1. the old table guns go
            foreach (var p in furniture.GetComponentsInChildren<BasePickup>(true).Where(p => p.kind == PickupKind.Weapon).ToList())
            {
                log.AppendLine("removed " + p.transform.parent.name + "/" + p.name);
                Undo.DestroyObjectImmediate(p.gameObject);
            }
            var old = baseRoot.transform.Find("WallRacks");
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            var root = new GameObject("WallRacks").transform;
            Undo.RegisterCreatedObjectUndo(root.gameObject, "wall racks");
            root.SetParent(baseRoot.transform, false);

            // 2. the racks, on the wall in the gap between each pair of benches
            var rifleRack = Rack(root, rifle, Gap(furniture, "Bench_1", "Bench_2"), 0, RifleModel(), log);
            Rack(root, shotgun, Gap(furniture, "Bench_3", "Bench_4"), 4, ShotgunModel(), log);

            // 3. grenades beside the AK rack
            if (rifleRack != null) GrenadeShelf(root, rifleRack, log);

            EditorSceneManager.MarkSceneDirty(baseRoot.scene);
            return "Base wall racks built:\n" + log;
        }

        /// The wall spot between two benches: (point on the wall at floor height, the wall's normal into the room).
        static (Vector3 point, Vector3 normal)? Gap(Transform furniture, string a, string b)
        {
            var ta = furniture.Find(a); var tb = furniture.Find(b);
            if (ta == null || tb == null) return null;
            Vector3 mid = (ta.position + tb.position) * 0.5f;
            Vector3 into = Vector3.ProjectOnPlane(ta.forward, Vector3.up).normalized;   // benches face into the room
            Vector3 from = mid + into * 2f + Vector3.up * 1.2f;
            foreach (var h in Physics.RaycastAll(from, -into, 6f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                if (h.collider.GetComponentInParent<BasePickup>() != null) continue;
                Vector3 n = Vector3.ProjectOnPlane(h.normal, Vector3.up).normalized;
                return (new Vector3(h.point.x, ta.position.y, h.point.z), n);
            }
            return null;
        }

        static Transform Rack(Transform root, WeaponData gun, (Vector3 point, Vector3 normal)? spot, int firstId, GameObject model, System.Text.StringBuilder log)
        {
            if (gun == null || spot == null || model == null)
            {
                log.AppendLine("skipped a rack for " + (gun ? gun.name : "?"));
                if (model != null) Object.DestroyImmediate(model);
                return null;
            }
            var rack = Place(Models + "ZR_GunRack.fbx", root, "Rack_" + gun.weaponName);
            rack.position = spot.Value.point + Vector3.up * RackBottom;
            rack.rotation = Quaternion.LookRotation(spot.Value.normal, Vector3.up);

            var lockGo = Place(Models + "ZR_RackLock.fbx", rack, "Lock");
            lockGo.localPosition = Vector3.zero; lockGo.localRotation = Quaternion.identity;
            var lockLabel = Label(lockGo, "LockSign", "UNLOCKS AT WAVE 0", LockText, new Vector3(0f, 0.62f, 0.2f), new Vector2(0.9f, 0.13f), true);
            Label(rack, "NamePlate", gun.weaponName.ToUpperInvariant(), PlateText, new Vector3(0f, 1.36f, 0.02f), new Vector2(1.1f, 0.16f), true);

            for (int i = 0; i < Rows.Length; i++)
            {
                var go = new GameObject("Rack_" + gun.weaponName + "_" + (i + 1));
                Undo.RegisterCreatedObjectUndo(go, "rack gun");
                go.transform.SetParent(rack, false);
                go.transform.localPosition = new Vector3(0f, Rows[i] + GunLift, GunOut);
                go.transform.localRotation = Quaternion.identity;
                var col = go.AddComponent<SphereCollider>();
                col.isTrigger = true; col.radius = PickupRadius; col.center = Vector3.zero;
                var display = Object.Instantiate(model, go.transform, false);
                display.name = "Display";
                // the gun lies across the hooks: barrel along the rack, its side to the room
                display.transform.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
                var p = go.AddComponent<BasePickup>();
                p.kind = PickupKind.Weapon; p.weapon = gun; p.label = gun.weaponName.ToUpperInvariant();
                p.takeOnce = true; p.regrabDelay = 3f; p.rechargeTime = 0f; p.id = firstId + i;
                p.display = display; p.lockedVisual = lockGo.gameObject; p.lockedLabel = lockLabel;
            }
            Object.DestroyImmediate(model);
            log.AppendLine($"rack {gun.weaponName} at {rack.position:F2} facing {spot.Value.normal:F2}, ids {firstId}-{firstId + Rows.Length - 1}");
            return rack;
        }

        static void GrenadeShelf(Transform root, Transform rack, System.Text.StringBuilder log)
        {
            var shelf = Place(Models + "ZR_GrenadeShelf.fbx", root, "GrenadeShelf");
            Vector3 floor = rack.position - Vector3.up * RackBottom;
            shelf.position = floor + rack.right * ShelfSide + Vector3.up * ShelfHeight;
            shelf.rotation = rack.rotation;
            var cfg = GrenadeConfig.Get();
            var go = new GameObject("Pickup_Grenades");
            Undo.RegisterCreatedObjectUndo(go, "grenades");
            go.transform.SetParent(shelf, false);
            go.transform.localPosition = new Vector3(0f, 0.13f, 0.16f);
            var col = go.AddComponent<SphereCollider>();
            col.isTrigger = true; col.radius = PickupRadius; col.center = Vector3.zero;
            var display = new GameObject("Display").transform;
            display.SetParent(go.transform, false);
            var src = cfg != null && cfg.pickupPrefab != null ? cfg.pickupPrefab.transform.Find("Display/Model") : null;
            if (src != null)
                for (int i = 0; i < 3; i++)
                {
                    var g = Object.Instantiate(src.gameObject, display, false);
                    g.name = "Grenade_" + (i + 1);
                    g.transform.localScale = Vector3.one * 1.4f;
                    g.transform.localPosition = new Vector3((i - 1) * 0.12f, -0.02f, 0f);
                    g.transform.localRotation = Quaternion.Euler(0f, 25f * i, i == 1 ? 0f : 12f);
                    foreach (var l in g.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l.gameObject);
                }
            var sign = Label(shelf, "LockSign", "UNLOCKS AT WAVE 0", LockText, new Vector3(0f, 0.32f, 0.18f), new Vector2(0.6f, 0.09f), true);
            Label(shelf, "NamePlate", "GRENADES", PlateText, new Vector3(0f, -0.07f, 0.02f), new Vector2(0.55f, 0.08f), false);
            var p = go.AddComponent<BasePickup>();
            p.kind = PickupKind.Grenade; p.amount = cfg != null ? cfg.maxCarry : 3; p.label = "GRENADES";
            p.oncePerWave = true; p.rechargeTime = 0f; p.id = -1;
            p.display = display.gameObject; p.lockedVisual = sign.transform.parent.gameObject; p.lockedLabel = sign;
            log.AppendLine($"grenade shelf at {shelf.position:F2}");
        }

        static Transform Place(string path, Transform parent, string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            Undo.RegisterCreatedObjectUndo(go, name);
            go.name = name;
            return go.transform;
        }

        /// A world-space sign: dark plate and bold text, facing the room. Returns the Text (its canvas is the parent).
        static Text Label(Transform parent, string name, string text, Color color, Vector3 local, Vector2 size, bool plate)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            Undo.RegisterCreatedObjectUndo(go, name);
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            const float px = 400f;   // canvas units per metre
            rt.sizeDelta = size * px; rt.localScale = Vector3.one / px;
            rt.localPosition = local;
            rt.localRotation = Quaternion.Euler(0f, 180f, 0f);   // UI faces -Z: turn it to face the room (+Z)
            if (plate)
            {
                var bg = new GameObject("Plate", typeof(RectTransform), typeof(Image));
                bg.transform.SetParent(go.transform, false);
                var br = (RectTransform)bg.transform; br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one; br.sizeDelta = Vector2.zero;
                var img = bg.GetComponent<Image>();
                img.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Rush/Sprites/rn_pill_bg.png");
                img.color = new Color(0.05f, 0.05f, 0.06f, 0.9f);
                img.raycastTarget = false;
            }
            var t = new GameObject("Text", typeof(RectTransform), typeof(Text));
            t.transform.SetParent(go.transform, false);
            var tr = (RectTransform)t.transform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.sizeDelta = Vector2.zero;
            var tx = t.GetComponent<Text>();
            tx.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/UI/Fonts/BarlowCondensed-Bold.ttf");
            tx.text = text; tx.color = color; tx.alignment = TextAnchor.MiddleCenter; tx.raycastTarget = false;
            tx.resizeTextForBestFit = true; tx.resizeTextMinSize = 10; tx.resizeTextMaxSize = 200; tx.fontSize = 120;
            return tx;
        }

        // ---------------------------------------------------------------- the guns as the player holds them

        /// The AK as it looks in the hands: the rifle's own model (with its red dot), in the gun's frame
        /// (barrel along +Z, up +Y), scripts, lights, particles and colliders stripped, on the default layer.
        static GameObject RifleModel()
        {
            var weapons = Object.FindAnyObjectByType<ZombieRush.Player.PlayerWeaponController>(FindObjectsInactive.Include);
            var w = weapons != null ? weapons.weapons.FirstOrDefault(x => x != null && x.data != null && x.data.name == "Weapon_Rifle") : null;
            var vm = w != null ? w.GetComponent<ZombieRush.Weapons.WeaponViewModel>() : null;
            if (vm == null || vm.model == null) return null;
            var holder = new GameObject("RifleModel");
            var copy = Object.Instantiate(vm.model.gameObject, holder.transform, false);
            copy.transform.localPosition = vm.model.localPosition; copy.transform.localRotation = vm.model.localRotation; copy.transform.localScale = vm.model.localScale;
            Strip(copy);
            Centre(holder.transform);
            return holder;
        }

        /// The pump as it looks in the hands: the hand pack's Remington mesh (FP_Shotgun.fbx, Gun_Remington) as a
        /// plain mesh, barrel along +Z, top up, ShotgunLength long.
        static GameObject ShotgunModel()
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/2026-11-10_FPArms/FP_Shotgun.fbx");
            var sk = fbx != null ? fbx.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == "Gun_Remington") : null;
            if (sk == null || sk.sharedMesh == null) return null;
            var mesh = sk.sharedMesh;
            var v = mesh.vertices;
            Vector3 size = mesh.bounds.size;
            int along = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            int across = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
            int up = 3 - along - across;
            float lo = mesh.bounds.min[along], hi = mesh.bounds.max[along], len = hi - lo;
            // the muzzle end is the thin one; the top is the side the barrel line sits on (the stock drops below it)
            float ExtentAt(bool high) { var s = v.Where(p => high ? p[along] > hi - len * 0.08f : p[along] < lo + len * 0.08f).Select(p => p[up]).ToArray(); return s.Length == 0 ? 0f : s.Max() - s.Min(); }
            float MeanUpAt(bool high) { var s = v.Where(p => high ? p[along] > hi - len * 0.08f : p[along] < lo + len * 0.08f).Select(p => p[up]).ToArray(); return s.Length == 0 ? 0f : s.Average(); }
            bool muzzleHigh = ExtentAt(true) < ExtentAt(false);
            float upSign = Mathf.Sign(MeanUpAt(muzzleHigh) - MeanUpAt(!muzzleHigh));
            Vector3 fwd = Vector3.zero; fwd[along] = muzzleHigh ? 1f : -1f;
            Vector3 top = Vector3.zero; top[up] = upSign == 0f ? 1f : upSign;
            var holder = new GameObject("ShotgunModel");
            var m = new GameObject("Remington", typeof(MeshFilter), typeof(MeshRenderer));
            m.transform.SetParent(holder.transform, false);
            m.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = m.GetComponent<MeshRenderer>();
            mr.sharedMaterials = sk.sharedMaterials;
            m.transform.localRotation = Quaternion.Inverse(Quaternion.LookRotation(fwd, top));
            m.transform.localScale = Vector3.one * (ShotgunLength / Mathf.Max(1e-4f, len));
            Centre(holder.transform);
            return holder;
        }

        static void Strip(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Component>(true).Reverse())
            {
                if (c == null || c is Transform || c is MeshFilter || c is MeshRenderer) continue;
                if (c is SkinnedMeshRenderer) continue;
                Object.DestroyImmediate(c);
            }
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { r.enabled = true; r.forceRenderingOff = false; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
        }

        /// Moves the holder's children so the meshes' middle sits on the holder's origin.
        static void Centre(Transform holder)
        {
            var rs = holder.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            Vector3 off = holder.InverseTransformPoint(b.center);
            foreach (Transform c in holder) c.localPosition -= off;
        }
    }
}
