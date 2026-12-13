using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;
using ZombieRush.Cosmetics;

namespace ZombieRush.EditorTools
{
    /// Skin download packs (Addressables, hosted on Unity Cloud Content Delivery).
    /// Zombie Rush > Build > Skin Packs > Set Up Packs:
    ///   - every GunSkinLook under Assets/Skins/<Weapon>/<Skin>/ becomes an Addressables entry, address = the skin id
    ///     (<weapon>.<skin>), in the remote group "SkinPack_<Skin>" with label GunSkinCatalog.labelPrefix + <skin>;
    ///   - GunSkin.pack is filled and GunSkinCatalog.packs lists one pack per theme (name from the skins' display name);
    ///   - remote groups build to Remote.BuildPath and load from Remote.LoadPath (the CCD bucket), and the catalog is
    ///     built remote too, so new packs can be added without a new install.
    /// Zombie Rush > Build > Skin Packs > Build Packs: builds the packs to ServerData/<BuildTarget>/ (and the pack list the
    /// install carries). Upload every file there to the GitHub release named after the platform (GunSkinCatalog.packHostUrl):
    ///   gh release upload <BuildTarget> ServerData/<BuildTarget>/* --repo MianSarmad-21/zombie-rush-skins --clobber
    /// Players download them inside the game (SKINS > DOWNLOAD); the host is only storage.
    /// The packs are not rebuilt by a player build: build and upload them first, then build the APK.
    public static class SkinPackTools
    {
        const string SkinRoot = "Assets/Skins";
        const string GroupPrefix = "SkinPack_";

        [MenuItem("Zombie Rush/Build/Skin Packs/Set Up Packs", priority = 70)]
        static void Menu() => Debug.Log("Zombie Rush: " + SetUp());

        /// Creates or updates a skin's look asset (its replacement materials) and puts it in the skin's pack.
        public static GunSkinLook SaveLook(GunSkin skin, string path, Material[] materials)
        {
            var look = AssetDatabase.LoadAssetAtPath<GunSkinLook>(path);
            if (look == null) { look = ScriptableObject.CreateInstance<GunSkinLook>(); AssetDatabase.CreateAsset(look, path); }
            look.materials = materials;
            EditorUtility.SetDirty(look);
            AssetDatabase.SaveAssetIfDirty(look);
            AddToPack(Settings(), look, skin.id, skin.pack);
            return look;
        }

        public static string SetUp()
        {
            var sb = new StringBuilder("skin packs:\n");
            var settings = Settings();
            settings.BuildRemoteCatalog = true;
            settings.RemoteCatalogBuildPath.SetVariableByName(settings, AddressableAssetSettings.kRemoteBuildPath);
            settings.RemoteCatalogLoadPath.SetVariableByName(settings, AddressableAssetSettings.kRemoteLoadPath);
            settings.BuildAddressablesWithPlayerBuild = AddressableAssetSettings.PlayerBuildOption.DoNotBuildWithPlayer;

            var cat = AssetDatabase.LoadAssetAtPath<GunSkinCatalog>("Assets/Resources/" + GunSkinCatalog.ResourcePath + ".asset");
            if (cat == null) return sb.Append("  no GunSkinCatalog").ToString();
            settings.OverridePlayerVersion = cat.packListVersion;
            settings.profileSettings.SetValue(settings.activeProfileId, AddressableAssetSettings.kRemoteLoadPath, cat.packHostUrl);
            var packs = new List<GunSkinCatalog.SkinPack>();
            foreach (var guid in AssetDatabase.FindAssets("t:GunSkinLook", new[] { SkinRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string id = IdOf(path);
                var skin = cat.Find(id);
                if (skin == null) { sb.AppendLine($"  {path}: no skin {id} in the catalog"); continue; }
                if (string.IsNullOrEmpty(skin.pack)) { skin.pack = id.Substring(id.IndexOf('.') + 1); EditorUtility.SetDirty(skin); }
                if (cat.Pack(skin.pack) == null && packs.All(p => p.id != skin.pack))
                    packs.Add(new GunSkinCatalog.SkinPack { id = skin.pack, displayName = skin.displayName });
                AddToPack(settings, AssetDatabase.LoadAssetAtPath<GunSkinLook>(path), id, skin.pack);
                sb.AppendLine($"  {id} -> {GroupPrefix}{skin.pack}");
            }
            if (packs.Count > 0) { cat.packs = cat.packs.Concat(packs).ToArray(); EditorUtility.SetDirty(cat); }
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            sb.Append($"  packs: {string.Join(", ", cat.packs.Select(p => p.id))}; remote load path: {settings.profileSettings.GetValueByName(settings.activeProfileId, AddressableAssetSettings.kRemoteLoadPath)}");
            return sb.ToString();
        }

        [MenuItem("Zombie Rush/Build/Skin Packs/Build Packs", priority = 71)]
        static void BuildMenu() => Debug.Log("Zombie Rush: " + Build());

        public static string Build()
        {
            SetUp();
            AddressableAssetSettings.BuildPlayerContent(out var result);
            if (!string.IsNullOrEmpty(result.Error)) return "skin packs build failed: " + result.Error;
            string dir = Path.Combine("ServerData", EditorUserBuildSettings.activeBuildTarget.ToString());
            var files = Directory.Exists(dir) ? Directory.GetFiles(dir) : new string[0];
            long bytes = files.Sum(f => new FileInfo(f).Length);
            return $"skin packs built: {files.Length} files, {bytes / 1048576f:0.0} MB in {dir}\n  " +
                   string.Join("\n  ", files.Select(f => $"{Path.GetFileName(f)} {new FileInfo(f).Length / 1048576f:0.0} MB"));
        }

        /// Assets/Skins/Rifle/DesertCamo/Look_x.asset -> rifle.desertcamo
        static string IdOf(string lookPath)
        {
            var parts = lookPath.Split('/');
            return (parts[parts.Length - 3] + "." + parts[parts.Length - 2]).ToLowerInvariant();
        }

        static void AddToPack(AddressableAssetSettings settings, GunSkinLook look, string address, string packId)
        {
            if (look == null || string.IsNullOrEmpty(packId)) return;
            var cat = GunSkinCatalog.Current;
            string label = cat.LabelOf(packId);
            var group = Group(settings, GroupPrefix + packId);
            var entry = settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(look)), group, false, false);
            entry.address = address;
            settings.AddLabel(label, false);
            entry.SetLabel(label, true, true, false);
        }

        /// A remote group: its bundles go to the CCD bucket, never into the install.
        static AddressableAssetGroup Group(AddressableAssetSettings settings, string name)
        {
            var g = settings.FindGroup(name);
            if (g == null) g = settings.CreateGroup(name, false, false, false, null, typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));
            var b = g.GetSchema<BundledAssetGroupSchema>();
            b.BuildPath.SetVariableByName(settings, AddressableAssetSettings.kRemoteBuildPath);
            b.LoadPath.SetVariableByName(settings, AddressableAssetSettings.kRemoteLoadPath);
            b.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackTogether;
            b.UseAssetBundleCache = true;
            b.UseAssetBundleCrc = true;
            EditorUtility.SetDirty(g);
            return g;
        }

        static AddressableAssetSettings Settings() => AddressableAssetSettingsDefaultObject.GetSettings(true);
    }
}
