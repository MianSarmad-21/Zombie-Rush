using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using ZombieRush.Core;
using ZombieRush.Cosmetics;
using ZombieRush.Data;

namespace ZombieRush.EditorTools
{
    /// Zombie Rush > Battle Pass: builds Season 1 (Toxic Outbreak) from the Blender output and gives test buttons.
    /// Build: badge + banner pictures (Blender/Season1, season1_badges.py) become sprites in Assets/UI/Icons/Season1;
    /// turret and grenade skins (Blender/Skins/Turret|Grenade, gun_skins.py) become materials in Assets/Skins/<Kind>;
    /// every badge, banner and skin gets a CosmeticItem in the CosmeticCatalog; the season asset gets its 50 tiers
    /// from TIERS below. Rerunning updates everything in place (ids never change). The gun skins themselves are made
    /// by SkinSetupTools (marker `skins`) from Blender/Skins/<Gun>/<Skin>/skin.json.
    public static class Season1Tools
    {
        const string IconDir = "Assets/UI/Icons/Season1";
        const string ItemDir = "Assets/Resources/ZombieRush/Cosmetics/Items";
        const string CatalogPath = "Assets/Resources/ZombieRush/Cosmetics/CosmeticCatalog.asset";
        const string SeasonPath = "Assets/Resources/ZombieRush/BattlePass/CurrentSeason.asset";
        const string MonetizationPath = "Assets/Resources/ZombieRush/Economy/MonetizationConfig.asset";

        // id, name, rarity, picture file (Blender/Season1/...)
        static readonly (string id, string name, SkinRarity r)[] Badges =
        {
            ("badge.gasmask", "Gas Mask", SkinRarity.Common), ("badge.toxicdrop", "Toxic Drop", SkinRarity.Common),
            ("badge.biohazard", "Biohazard", SkinRarity.Rare), ("badge.risen", "Risen", SkinRarity.Rare),
            ("badge.braineater", "Brain Eater", SkinRarity.Epic), ("badge.shambler", "Grasp", SkinRarity.Epic),
            ("badge.skullcrack", "Skull Cracker", SkinRarity.Legendary), ("badge.patientzero", "Patient Zero", SkinRarity.Legendary),
        };
        static readonly (string id, string name, SkinRarity r)[] Banners =
        {
            ("banner.quarantine", "Quarantine Zone", SkinRarity.Rare), ("banner.toxicwaste", "Toxic Waste", SkinRarity.Rare),
            ("banner.hazmat", "Hazmat Squad", SkinRarity.Rare), ("banner.breach", "Containment Breach", SkinRarity.Epic),
            ("banner.horde", "The Horde Rises", SkinRarity.Epic), ("banner.patientzero", "Patient Zero", SkinRarity.Legendary),
        };
        // kind, folder, skin, id, name, rarity, the game material it replaces
        static readonly (CosmeticKind kind, string folder, string skin, string id, string name, SkinRarity r, string mat)[] Skins =
        {
            (CosmeticKind.TurretSkin, "Turret", "Hazmat", "turret.hazmat", "Hazmat Turret", SkinRarity.Rare, "Assets/Weapons/Materials/Turrets_URP.mat"),
            (CosmeticKind.TurretSkin, "Turret", "ToxicGlow", "turret.toxicglow", "Toxic Turret", SkinRarity.Epic, "Assets/Weapons/Materials/Turrets_URP.mat"),
            (CosmeticKind.GrenadeSkin, "Grenade", "Hazmat", "grenade.hazmat", "Hazmat Frag", SkinRarity.Rare, "Assets/Models/2026-11-18_Grenade/Grenade.mat"),
            (CosmeticKind.GrenadeSkin, "Grenade", "ToxicGlow", "grenade.toxicglow", "Toxic Frag", SkinRarity.Epic, "Assets/Models/2026-11-18_Grenade/Grenade.mat"),
        };

        // the 50 tiers: free | premium. "c:N" coins, "x:N" N matches of double XP, else an item id
        // the 50 tiers: free | premium. "c:N" coins, "x:N" N matches of double XP, "" nothing (a breather), else an item id.
        // One set of each kind per season: the Patient Zero gun skins, one badge, one banner, one turret and one grenade skin.
        // "b:<booster>:N" N boosters of that kind (consumable LOADOUT boosters).
        static readonly string[,] TIERS =
        {
            { "", "c:500" }, { "b:damage:2", "" }, { "c:300", "" }, { "", "c:600" },
            { "", "pistol.patientzero" }, { "x:2", "" }, { "", "x:3" }, { "b:health:2", "" },
            { "c:400", "" }, { "", "grenade.toxicglow" }, { "", "" }, { "c:400", "c:800" },
            { "b:ammo:2", "" }, { "", "" }, { "c:500", "c:900" }, { "", "b:scrap:3" },
            { "", "x:3" }, { "c:500", "" }, { "b:scrap:2", "" }, { "", "turret.toxicglow" },
            { "x:2", "" }, { "", "c:1000" }, { "", "" }, { "c:600", "" },
            { "", "shotgun.patientzero" }, { "b:damage:2", "" }, { "c:600", "c:1100" }, { "", "" },
            { "", "b:health:3" }, { "c:700", "banner.store.patientzero" }, { "", "" }, { "", "x:3" },
            { "x:3", "" }, { "b:ammo:2", "b:damage:3" }, { "", "c:1200" }, { "c:800", "" },
            { "", "" }, { "", "c:1300" }, { "c:800", "" }, { "", "c:1400" },
            { "b:health:2", "" }, { "c:900", "" }, { "", "x:4" }, { "", "" },
            { "x:3", "c:1500" }, { "", "b:ammo:4" }, { "", "c:1600" }, { "c:1000", "" },
            { "b:scrap:3", "" }, { "c:1500", "rifle.patientzero" },
        };

        [MenuItem("Zombie Rush/Battle Pass/Build Season 1")]
        public static void Build()
        {
            EnsureFolder(IconDir + "/Badges"); EnsureFolder(IconDir + "/Banners"); EnsureFolder(ItemDir);
            EnsureFolder("Assets/Resources/ZombieRush/BattlePass"); EnsureFolder("Assets/Resources/ZombieRush/Cosmetics");
            if (AssetDatabase.LoadAssetAtPath<MonetizationConfig>(MonetizationPath) == null)
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<MonetizationConfig>(), MonetizationPath);

            var catalog = LoadOrCreate<CosmeticCatalog>(CatalogPath);
            var items = new List<CosmeticItem>();
            foreach (var b in new (string id, string name, SkinRarity r)[0])   // badges are gone from the game
            {
                var sprite = ImportSprite("Badges", b.id);
                var it = Item(b.id, b.name, CosmeticKind.Badge, b.r);
                it.icon = sprite; it.art = sprite; items.Add(it);
            }
            foreach (var b in new (string id, string name, SkinRarity r)[0])   // the first six banners are retired; STORE banners below
            {
                var sprite = ImportSprite("Banners", b.id);
                var art = ImportSprite("Banners", b.id + "_art", optional: true);   // no title: fills the profile card
                var it = Item(b.id, b.name, CosmeticKind.Banner, b.r);
                it.icon = sprite; it.art = art != null ? art : sprite; items.Add(it);
            }
            // STORE banners (Tools/UI/make_banners.py): tier = rarity and price
            var tierInfo = new System.Collections.Generic.Dictionary<string, (SkinRarity r, int coins, int gems)>
            { { "common", (SkinRarity.Common, 1000, 0) }, { "rare", (SkinRarity.Rare, 3000, 0) }, { "epic", (SkinRarity.Epic, 0, 250) }, { "legendary", (SkinRarity.Legendary, 0, 600) } };
            foreach (var path in System.IO.Directory.GetFiles(Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Assets/UI/Icons/Season1/StoreBanners"), "*.png"))
            {
                string file = Path.GetFileNameWithoutExtension(path), tier = file.Split('_')[0], nm = file.Substring(tier.Length + 1);
                if (!tierInfo.TryGetValue(tier, out var ti)) continue;
                string asset = "Assets/UI/Icons/Season1/StoreBanners/" + file + ".png";
                var imp = (TextureImporter)AssetImporter.GetAtPath(asset);
                if (imp != null && (imp.textureType != TextureImporterType.Sprite || imp.spriteImportMode != SpriteImportMode.Single))
                { imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single; imp.mipmapEnabled = false; imp.SaveAndReimport(); }
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(asset);
                var it = Item("banner.store." + nm, char.ToUpper(nm[0]) + nm.Substring(1), CosmeticKind.Banner, ti.r);
                it.icon = sp; it.art = sp;
                if (nm == "patientzero") { it.displayName = "Patient Zero"; items.Add(it); continue; }      // Battle Pass only, not sold
                it.coinPrice = ti.coins; it.gemPrice = ti.gems; it.note = "STORE";
                items.Add(it);
            }
            foreach (var s in Skins)
            {
                var it = Item(s.id, s.name, s.kind, s.r);
                var orig = AssetDatabase.LoadAssetAtPath<Material>(s.mat);
                var made = SkinMaterial(s.folder, s.skin, orig);
                it.from = orig != null ? new[] { orig } : new Material[0];
                it.to = made != null ? new[] { made } : new Material[0];
                it.icon = ImportSprite("Skins", s.folder + "_" + s.skin, optional: true);
                items.Add(it);
            }
            catalog.items = items;
            EditorUtility.SetDirty(catalog);

            var season = LoadOrCreate<BattlePassSeason>(SeasonPath);
            season.id = "s1"; season.title = "TOXIC OUTBREAK"; season.subtitle = "SEASON 1";
            season.days = 60; season.premiumGemPrice = 950; season.xpPerTier = 1000;
            season.headerArt = AssetDatabase.LoadAssetAtPath<Sprite>(IconDir + "/Banners/banner.breach.png");
            season.tiers = new PassTier[TIERS.GetLength(0)];
            for (int i = 0; i < season.tiers.Length; i++)
                season.tiers[i] = new PassTier { free = Reward(TIERS[i, 0]), premium = Reward(TIERS[i, 1]) };
            EditorUtility.SetDirty(season);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Zombie Rush] Season 1 built: {items.Count} cosmetics, {season.tiers.Length} tiers.");
        }

        static PassReward Reward(string s)
        {
            if (string.IsNullOrEmpty(s)) return new PassReward { kind = PassRewardKind.None };
            if (s.StartsWith("c:")) return new PassReward { kind = PassRewardKind.Coins, amount = int.Parse(s.Substring(2)) };
            if (s.StartsWith("x:")) return new PassReward { kind = PassRewardKind.XpBoost, amount = int.Parse(s.Substring(2)) };
            if (s.StartsWith("b:")) { var p = s.Split(':'); return new PassReward { kind = PassRewardKind.Booster, id = p[1], amount = int.Parse(p[2]) }; }
            PassRewardKind k = s.StartsWith("badge.") ? PassRewardKind.Badge : s.StartsWith("banner.") ? PassRewardKind.Banner
                : s.StartsWith("turret.") ? PassRewardKind.TurretSkin : s.StartsWith("grenade.") ? PassRewardKind.GrenadeSkin
                : PassRewardKind.GunSkin;
            return new PassReward { kind = k, id = s };
        }

        static CosmeticItem Item(string id, string name, CosmeticKind kind, SkinRarity r)
        {
            string path = $"{ItemDir}/Cosmetic_{id.Replace('.', '_')}.asset";
            var it = LoadOrCreate<CosmeticItem>(path);
            it.id = id; it.displayName = name; it.kind = kind; it.rarity = r; it.note = "SEASON 1 · TOXIC OUTBREAK"; it.coinPrice = 0; it.gemPrice = 0;
            EditorUtility.SetDirty(it);
            return it;
        }

        static Sprite ImportSprite(string sub, string name, bool optional = false)
        {
            string src = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Blender", "Season1", sub, name + ".png");
            if (!File.Exists(src)) { if (!optional) Debug.LogWarning($"[Zombie Rush] Missing {src}"); return null; }
            string dst = $"{IconDir}/{sub}/{name}.png";
            EnsureFolder($"{IconDir}/{sub}");
            File.Copy(src, Path.Combine(Directory.GetParent(Application.dataPath).FullName, dst), true);
            AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(dst);
            if (ti.textureType != TextureImporterType.Sprite || ti.spriteImportMode != SpriteImportMode.Single || !ti.alphaIsTransparency)
            {
                ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true; ti.mipmapEnabled = false;
                ti.maxTextureSize = sub == "Banners" ? 1024 : 512;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(dst);
        }

        /// A copy of the object's material with the skin's albedo, metal/smoothness and emission maps.
        static Material SkinMaterial(string folder, string skin, Material orig)
        {
            if (orig == null) return null;
            string root = Directory.GetParent(Application.dataPath).FullName;
            string srcDir = Path.Combine(root, "Blender", "Skins", folder, skin);
            if (!Directory.Exists(srcDir)) { Debug.LogWarning($"[Zombie Rush] Missing {srcDir}"); return null; }
            string dstDir = $"Assets/Skins/{folder}/{skin}";
            EnsureFolder(dstDir);
            Texture2D Tex(string part, bool srgb)
            {
                string f = $"{folder}_{skin}_Body_{part}.png", s = Path.Combine(srcDir, f);
                if (!File.Exists(s)) return null;
                File.Copy(s, Path.Combine(root, dstDir, f), true);
                string p = $"{dstDir}/{f}";
                AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
                var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                if (ti.sRGBTexture != srgb) { ti.sRGBTexture = srgb; ti.SaveAndReimport(); }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            string matPath = $"{dstDir}/{folder}_{skin}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { m = new Material(orig); AssetDatabase.CreateAsset(m, matPath); }
            else m.CopyPropertiesFromMaterial(orig);
            var alb = Tex("Albedo", true); var ms = Tex("MetalSmooth", false); var em = Tex("Emission", true);
            if (alb != null) { m.SetTexture("_BaseMap", alb); m.SetColor("_BaseColor", Color.white); }
            if (ms != null)
            {
                m.SetTexture("_MetallicGlossMap", ms); m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Metallic", 1f); m.SetFloat("_Smoothness", 1f); m.SetFloat("_SmoothnessTextureChannel", 0f);
            }
            if (em != null)
            {
                m.SetTexture("_EmissionMap", em); m.SetColor("_EmissionColor", Color.white * 2.5f); m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/'), leaf = Path.GetFileName(path);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        // ---------------------------------------------------------------- test buttons (Play mode or not)
        [MenuItem("Zombie Rush/Battle Pass/Test - Add 1000 Pass XP")] static void AddXp() => BattlePass.AddXp(1000);
        [MenuItem("Zombie Rush/Battle Pass/Test - Add 1000 Gems")] static void AddGems() => Wallet.AddGems(1000);
        [MenuItem("Zombie Rush/Battle Pass/Test - Reset Season")] static void ResetSeason() { BattlePass.ResetSeason(); Cosmetic.RevokeAll(); }
        [MenuItem("Zombie Rush/Battle Pass/Test - Remove Ads Off")] static void AdsBack() => StoreService.Revoke(MonetizationConfig.Current.removeAdsProductId);
    }
}
