using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using ZombieRush.Cosmetics;

namespace ZombieRush.EditorTools
{
    /// Brings the Blender gun skins into the game.
    /// Zombie Rush > Weapons > Install Gun Skins (marker: Temp/ZR_RunMapCleanup with "skins"; report in Temp/ZR_MapCleanup.log).
    ///
    /// Reads Blender/Skins/<Gun>/<Skin>/ (Blender/gun_skins.py + gun_skin_showcase.py --icons): skin.json, the textures
    /// <Weapon>_<Skin>_<Part>_Albedo / _MetalSmooth / _Emission.png and Icon.png. For each skin:
    ///   - textures copied to Assets/Skins/<Weapon>/<Skin>/, the icon to Assets/UI/Icons/Skins/skin_<weapon>_<skin>.png (sprite);
    ///   - one material per part, a copy of the game material skin.json names for it (the pistol's FP_Pistol_Own/FP2_Gun<Part>.mat,
    ///     the rifle's Rifle.mat: the material both views use) with the skin's colour, metal/smooth and glow maps;
    ///   - the skin asset Assets/Resources/ZombieRush/Skins/Skin_<Weapon>_<Skin>.asset: made from skin.json the first
    ///     time only (after that its name, rarity and prices are tuned on the asset); its look (swaps, icon) always updated;
    ///   - listed in Assets/Resources/ZombieRush/Skins/GunSkinCatalog.asset.
    public static class SkinSetupTools
    {
        const string SourceRoot = "Blender/Skins";
        const string SkinRoot = "Assets/Skins";
        const string IconRoot = "Assets/UI/Icons/Skins";
        const string DataRoot = "Assets/Resources/ZombieRush/Skins";
        const string OwnRoot = "Assets/Models/2026-11-10_FPArms";
        static readonly string[] Parts = { "Frame", "Slide" };

        [System.Serializable] class Info { public string name, rarity, weapon, skin; public int coins, gems, level; public float emission; public FxInfo fx; public PartInfo[] parts; }
        /// A texture part of the gun and the game material the skin replaces for it.
        [System.Serializable] class PartInfo { public string name, material; }
        /// skin.json "fx": GunSkin.fx by field name (enums by name, colours as [r, g, b, a]).
        [System.Serializable] class FxInfo
        {
            public string glow, particles, kill;
            public float glowMin, glowMax, glowSpeed, particleRate, particleSize, particleLife, particleSpeed, muzzleSize, killTime, killLight;
            public int muzzleCount;
            public float[] particleColor, muzzleColor, tracerColor, killColor, killTint;
        }

        [MenuItem("Zombie Rush/Weapons/Install Gun Skins")]
        static void Menu() => Debug.Log("Zombie Rush: " + Run());

        public static string Run()
        {
            var sb = new StringBuilder("Gun skins:\n");
            if (!Directory.Exists(SourceRoot)) return sb.Append($"  {SourceRoot} not found (run Blender/gun_skins.py).").ToString();
            Directory.CreateDirectory(DataRoot);
            Directory.CreateDirectory(IconRoot);
            var made = new List<GunSkin>();
            // Blender/Skins/<Gun>/<Skin>/skin.json (the masks folder has none)
            foreach (var json in Directory.GetFiles(SourceRoot, "skin.json", SearchOption.AllDirectories).OrderBy(d => d))
            {
                string dir = Path.GetDirectoryName(json);
                var info = JsonUtility.FromJson<Info>(File.ReadAllText(json));
                if (info == null || string.IsNullOrEmpty(info.skin) || string.IsNullOrEmpty(info.weapon)) { sb.AppendLine($"  {dir}: bad skin.json"); continue; }
                var skin = Install(dir, info, sb);
                if (skin != null) made.Add(skin);
            }
            var cat = Catalog();
            var list = cat.skins.Where(s => s != null).ToList();
            foreach (var s in made)
                if (!list.Contains(s)) list.Add(s);
            cat.skins = list.ToArray();
            EditorUtility.SetDirty(cat);
            AssetDatabase.SaveAssets();
            sb.Append($"  catalog: {cat.skins.Length} skins ({string.Join(", ", cat.skins.Select(s => s.id))}).");
            return sb.ToString();
        }

        static GunSkin Install(string dir, Info info, StringBuilder sb)
        {
            string weapon = char.ToUpperInvariant(info.weapon[0]) + info.weapon.Substring(1).ToLowerInvariant();   // pistol -> Pistol
            string outDir = $"{SkinRoot}/{weapon}/{info.skin}";
            Directory.CreateDirectory(outDir);
            string ownDir = $"{OwnRoot}/FP_{weapon}_Own";
            // the parts skin.json lists; an older file without them is the pistol's Frame and Slide
            var parts = info.parts != null && info.parts.Length > 0 ? info.parts
                : Parts.Select(p => new PartInfo { name = p, material = $"{ownDir}/FP2_Gun{p}.mat" }).ToArray();
            var swaps = new List<GunSkin.MaterialSwap>();
            var lookMats = new List<Material>();
            foreach (var pi in parts)
            {
                string part = pi.name;
                var orig = AssetDatabase.LoadAssetAtPath<Material>(pi.material);
                if (orig == null) { sb.AppendLine($"  {info.skin}: no {pi.material} (run the guns setup first)"); continue; }
                string baseName = $"{weapon}_{info.skin}_{part}";
                var albedo = CopyTex(dir, outDir, baseName + "_Albedo.png", true);
                var ms = CopyTex(dir, outDir, baseName + "_MetalSmooth.png", false);
                var glow = CopyTex(dir, outDir, baseName + "_Emission.png", true);
                if (albedo == null) { sb.AppendLine($"  {info.skin}: missing {baseName}_Albedo.png"); continue; }

                string matPath = $"{outDir}/{baseName}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (m == null) { m = new Material(orig); AssetDatabase.CreateAsset(m, matPath); }
                else m.CopyPropertiesFromMaterial(orig);
                m.shader = orig.shader;
                m.SetTexture("_BaseMap", albedo);
                m.SetColor("_BaseColor", Color.white);
                if (ms != null) { m.SetTexture("_MetallicGlossMap", ms); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1f); }
                if (glow != null && info.emission > 0f)
                {
                    m.SetTexture("_EmissionMap", glow);
                    m.SetColor("_EmissionColor", Color.white * info.emission);
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
                else
                {
                    m.SetTexture("_EmissionMap", null);
                    m.SetColor("_EmissionColor", Color.black);
                    m.DisableKeyword("_EMISSION");
                }
                EditorUtility.SetDirty(m);
                swaps.Add(new GunSkin.MaterialSwap { from = orig });
                lookMats.Add(m);
            }

            // the shop icon
            Sprite icon = null;
            string iconSrc = Path.Combine(dir, "Icon.png");
            if (File.Exists(iconSrc))
            {
                string iconPath = $"{IconRoot}/skin_{info.weapon.ToLowerInvariant()}_{info.skin.ToLowerInvariant()}.png";
                File.Copy(iconSrc, iconPath, true);
                AssetDatabase.ImportAsset(iconPath, ImportAssetOptions.ForceUpdate);
                var ti = (TextureImporter)AssetImporter.GetAtPath(iconPath);
                if (ti.textureType != TextureImporterType.Sprite || ti.alphaIsTransparency == false || ti.mipmapEnabled)
                {
                    ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single;
                    ti.alphaIsTransparency = true; ti.mipmapEnabled = false;
                    ti.SaveAndReimport();
                }
                icon = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
            }

            string assetPath = $"{DataRoot}/Skin_{weapon}_{info.skin}.asset";
            var skin = AssetDatabase.LoadAssetAtPath<GunSkin>(assetPath);
            bool isNew = skin == null;
            if (isNew)
            {
                skin = ScriptableObject.CreateInstance<GunSkin>();
                skin.id = $"{info.weapon.ToLowerInvariant()}.{info.skin.ToLowerInvariant()}";
                skin.displayName = info.name;
                skin.weaponKey = info.weapon.ToLowerInvariant();
                skin.rarity = System.Enum.TryParse(info.rarity, true, out SkinRarity r) ? r : SkinRarity.Common;
                skin.coinPrice = info.coins; skin.gemPrice = info.gems; skin.unlockLevel = info.level;
                AssetDatabase.CreateAsset(skin, assetPath);
            }
            skin.swaps = swaps.ToArray();
            if (icon != null) skin.icon = icon;
            // the look (the materials) goes in the theme's download pack, not the install
            if (string.IsNullOrEmpty(skin.pack)) skin.pack = info.skin.ToLowerInvariant();
            SkinPackTools.SaveLook(skin, $"{outDir}/Look_{weapon}_{info.skin}.asset", lookMats.ToArray());
            // legendary effects: filled in while the asset's are still off (after that they are tuned on the asset)
            bool fxNew = false;
            if (info.fx != null && !string.IsNullOrEmpty(info.fx.glow + info.fx.particles + info.fx.kill) && (skin.fx == null || !skin.fx.enabled))
            {
                skin.fx = Fx(info.fx);
                fxNew = true;
            }
            EditorUtility.SetDirty(skin);
            sb.AppendLine($"  {skin.id} ({skin.displayName}, {skin.rarity}){(isNew ? " new" : "")}: {swaps.Count} materials, " +
                          $"{(icon != null ? "icon" : "NO ICON")}{(info.emission > 0f ? $", glow {info.emission}" : "")}" +
                          $"{(skin.HasFx ? $", effects {skin.fx.glow}/{skin.fx.particles}/{skin.fx.kill}{(fxNew ? " (set)" : "")}" : "")}.");
            return skin;
        }

        static SkinFx Fx(FxInfo f)
        {
            T E<T>(string v, T d) where T : struct => System.Enum.TryParse(v, true, out T r) ? r : d;
            Color C(float[] c, Color d) => c != null && c.Length >= 3 ? new Color(c[0], c[1], c[2], c.Length > 3 ? c[3] : 1f) : d;
            var d0 = new SkinFx();
            return new SkinFx
            {
                enabled = true,
                glow = E(f.glow, SkinGlow.None), glowMin = f.glowMin, glowMax = f.glowMax, glowSpeed = f.glowSpeed,
                particles = E(f.particles, SkinParticles.None), particleColor = C(f.particleColor, d0.particleColor),
                particleRate = f.particleRate, particleSize = f.particleSize, particleLife = f.particleLife, particleSpeed = f.particleSpeed,
                muzzleColor = C(f.muzzleColor, Color.clear), muzzleCount = f.muzzleCount, muzzleSize = f.muzzleSize, tracerColor = C(f.tracerColor, Color.clear),
                kill = E(f.kill, SkinKill.None), killColor = C(f.killColor, d0.killColor), killTint = C(f.killTint, d0.killTint),
                killTime = f.killTime, killLight = f.killLight,
            };
        }

        /// Copies one texture into the game and sets it up (colour maps sRGB, data maps linear), or null when there is none.
        static Texture2D CopyTex(string srcDir, string outDir, string file, bool srgb)
        {
            string src = Path.Combine(srcDir, file);
            if (!File.Exists(src)) return null;
            string dst = $"{outDir}/{file}";
            File.Copy(src, dst, true);
            AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(dst);
            if (ti.sRGBTexture != srgb || ti.maxTextureSize != 2048 || ti.textureType != TextureImporterType.Default)
            {
                ti.textureType = TextureImporterType.Default; ti.sRGBTexture = srgb; ti.maxTextureSize = 2048;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
        }

        static GunSkinCatalog Catalog()
        {
            string path = $"{DataRoot}/GunSkinCatalog.asset";
            var cat = AssetDatabase.LoadAssetAtPath<GunSkinCatalog>(path);
            if (cat == null) { cat = ScriptableObject.CreateInstance<GunSkinCatalog>(); AssetDatabase.CreateAsset(cat, path); }
            return cat;
        }
    }
}
