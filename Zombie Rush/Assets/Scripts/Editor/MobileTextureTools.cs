using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ZombieRush.EditorTools
{
    /// Phone texture sizes: every 3D texture without its own Android setting gets the project's phone rule (the one the
    /// zombies, guns and buildings already use). UI sprites left uncompressed get UiFormat (near lossless, a quarter
    /// of the size) at their own size; HDR images get HdrFormat up to HdrMax.
    ///   seen up close (player body, helicopter, FP arms): colour up to CloseColorMax, other maps up to MapMax
    ///   everything else: up to MapMax; metal/mask/occlusion maps up to SmallMapMax at the coarser SmallMapFormat
    ///   small parts (bullets, shells: a few pixels on screen, even up close): up to TinyMax
    /// Never makes a texture bigger than its source. Menu: Zombie Rush/Build/Phone Texture Overrides.
    static class MobileTextureTools
    {
        const int CloseColorMax = 2048, MapMax = 1024, SmallMapMax = 512, TinyMax = 512;
        const TextureImporterFormat Format = TextureImporterFormat.ASTC_6x6, SmallMapFormat = TextureImporterFormat.ASTC_8x8;
        const TextureImporterFormat UiFormat = TextureImporterFormat.ASTC_4x4, HdrFormat = TextureImporterFormat.ASTC_HDR_6x6;
        const int HdrMax = 2048;
        static readonly string[] CloseUp = { "HavenSurvivor", "Helicopter", "FPArms" };
        static readonly string[] SmallMapWords = { "MetalSmooth", "Metallic", "Mask", "Occlusion", "Roughness" };
        static readonly string[] TinyWords = { "_Bullet_", "_Shell_", "_Shell2_" };
        static readonly string[] SkipWords = { "/_Archive/", "/Editor/", "_orig.", "_v1." };
        static readonly string[] HdrExtensions = { ".exr", ".hdr" };
        /// Lettering that must stay sharp: keeps its full size (still compressed).
        static readonly string[] KeepFull = { "QuarantineText" };

        [MenuItem("Zombie Rush/Build/Phone Texture Overrides", priority = 59)]
        static void Menu() => Debug.Log("Zombie Rush: " + Apply());

        internal static string Apply()
        {
            var sb = new StringBuilder();
            int n = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (SkipWords.Any(path.Contains)) continue;
                    if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                    var ap = ti.GetPlatformTextureSettings("Android");
                    if (ap.overridden) continue;
                    if (ti.textureType == TextureImporterType.Sprite || ti.textureType == TextureImporterType.GUI)
                    {
                        if (ti.textureCompression != TextureImporterCompression.Uncompressed) continue;
                        ap.overridden = true; ap.maxTextureSize = ti.maxTextureSize; ap.format = UiFormat;
                        ti.SetPlatformTextureSettings(ap); ti.SaveAndReimport();
                        sb.AppendLine($"  {path}: UI {ap.format}"); n++;
                        continue;
                    }
                    if (HdrExtensions.Any(e => path.EndsWith(e, System.StringComparison.OrdinalIgnoreCase)))
                    {
                        ap.overridden = true; ap.maxTextureSize = Mathf.Min(HdrMax, ti.maxTextureSize); ap.format = HdrFormat;
                        ti.SetPlatformTextureSettings(ap); ti.SaveAndReimport();
                        sb.AppendLine($"  {path}: HDR {ap.maxTextureSize} {ap.format}"); n++;
                        continue;
                    }
                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                    int src = tex != null ? Mathf.Max(tex.width, tex.height) : MapMax;
                    bool close = CloseUp.Any(path.Contains);
                    bool small = SmallMapWords.Any(w => System.IO.Path.GetFileName(path).Contains(w));
                    bool color = ti.textureType == TextureImporterType.Default && ti.sRGBTexture && !small;
                    int max = close ? (color ? CloseColorMax : MapMax) : small ? SmallMapMax : MapMax;
                    if (TinyWords.Any(w => System.IO.Path.GetFileName(path).Contains(w))) max = TinyMax;
                    if (KeepFull.Any(path.Contains)) max = CloseColorMax;
                    max = Mathf.Min(max, Mathf.Max(32, Mathf.NextPowerOfTwo(src)));
                    ap.overridden = true;
                    ap.maxTextureSize = max;
                    ap.format = small && !close ? SmallMapFormat : Format;
                    ti.SetPlatformTextureSettings(ap);
                    ti.SaveAndReimport();
                    sb.AppendLine($"  {path}: {src} -> {max} {ap.format}");
                    n++;
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            return $"phone texture overrides on {n} textures:\n" + sb;
        }
    }
}
