using UnityEditor;
using UnityEngine;
using ZombieRush.Data;

namespace ZombieRush.EditorTools
{
    /// Caps Android texture sizes (PerformanceConfig: androidTextureMax, androidPropTextureMax, folder lists).
    /// Only lowers a texture's Android max size, never raises it, and keeps its Android format if it already
    /// has one. PC import settings are untouched. Safe to run again.
    public static class AndroidTextureCap
    {
        const string Platform = "Android";

        [MenuItem("Zombie Rush/Build/Cap Android Textures")]
        public static void RunMenu() => Debug.Log(Run());

        public static string Run()
        {
            var cfg = PerformanceConfig.Current;
            int capped = 0, props = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (ContainsAny(path, cfg.textureSkipFolders)) continue;
                    if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;

                    bool prop = ContainsAny(path, cfg.propTextureFolders);
                    int cap = prop ? cfg.androidPropTextureMax : cfg.androidTextureMax;
                    var android = importer.GetPlatformTextureSettings(Platform);
                    int current = android.overridden ? android.maxTextureSize : importer.maxTextureSize;
                    if (current <= cap) continue;

                    if (!android.overridden)
                    {
                        android.overridden = true;
                        android.format = TextureImporterFormat.Automatic;
                        android.textureCompression = importer.textureCompression;
                    }
                    android.maxTextureSize = cap;
                    importer.SetPlatformTextureSettings(android);
                    importer.SaveAndReimport();
                    capped++;
                    if (prop) props++;
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            return $"Cap Android Textures: {capped} textures lowered ({props} of them props at {cfg.androidPropTextureMax}, the rest at {cfg.androidTextureMax}).";
        }

        static bool ContainsAny(string path, string[] parts)
        {
            if (parts == null) return false;
            foreach (var p in parts) if (!string.IsNullOrEmpty(p) && path.Contains(p)) return true;
            return false;
        }
    }
}
