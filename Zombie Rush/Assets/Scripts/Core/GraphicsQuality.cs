using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using ZombieRush.Data;

namespace ZombieRush.Core
{
    /// The player's graphics options: a preset (Low, Medium, High, Ultra on PC) or their own mix of resolution,
    /// shadows, smooth edges, glow, soft shading and view distance. Saved in PlayerPrefs; the first launch picks a
    /// preset from the device's memory. Applied to a runtime copy of the active URP asset (the project's assets are
    /// never changed), to the main camera (far distance, the SSAO renderer) and to the scene's post volumes (bloom).
    /// Values come from Resources/ZombieRush/GraphicsConfig.
    public static class GraphicsQuality
    {
        const string KeyPreset = "zr.gfx.preset";     // preset index, -1 = custom; missing = not chosen yet
        const string KeyCustom = "zr.gfx.custom";     // the custom mix as JSON

        public static event Action Changed;

        static bool loaded, hooked;
        static int preset;
        static GraphicsConfig.Choice choice;
        static UniversalRenderPipelineAsset runtimeAsset;
        static int clonedLevel = -1;
        static readonly Dictionary<int, RenderPipelineAsset> originals = new Dictionary<int, RenderPipelineAsset>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { loaded = false; hooked = false; runtimeAsset = null; clonedLevel = -1; originals.Clear(); }

        static GraphicsConfig Config => GraphicsConfig.Load();

        /// The preset in use, or -1 for the player's own mix.
        public static int Preset { get { EnsureLoaded(); return preset; } }
        public static GraphicsConfig.Choice Current { get { EnsureLoaded(); return choice; } }

        public static string[] PresetNames
        {
            get { var c = Config; return c != null ? c.Current.presetNames : new string[0]; }
        }

        public static void SetPreset(int index)
        {
            EnsureLoaded();
            var p = Config?.Current;
            if (p == null || p.presets.Length == 0) return;
            preset = Mathf.Clamp(index, 0, p.presets.Length - 1);
            choice = p.presets[preset];
            Save(); Apply();
        }

        /// The player changed one option: their own mix (or a preset again, if it matches one).
        public static void SetChoice(GraphicsConfig.Choice c)
        {
            EnsureLoaded();
            choice = c;
            preset = Matching(c);
            Save(); Apply();
        }

        static int Matching(GraphicsConfig.Choice c)
        {
            var p = Config?.Current;
            if (p == null) return -1;
            for (int i = 0; i < p.presets.Length; i++) if (p.presets[i].Equals(c)) return i;
            return -1;
        }

        static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            var p = Config?.Current;
            if (p == null || p.presets.Length == 0) { preset = -1; return; }
            if (!PlayerPrefs.HasKey(KeyPreset))
            {
                preset = AutoPreset(p);
                choice = p.presets[preset];
                Save();
                return;
            }
            preset = PlayerPrefs.GetInt(KeyPreset, 0);
            if (preset >= 0 && preset < p.presets.Length) choice = p.presets[preset];
            else
            {
                preset = -1;
                string json = PlayerPrefs.GetString(KeyCustom, "");
                choice = string.IsNullOrEmpty(json) ? p.presets[Mathf.Min(1, p.presets.Length - 1)] : JsonUtility.FromJson<GraphicsConfig.Choice>(json);
            }
        }

        /// First launch: phones by memory (Low, Medium, High); PC starts on High (the third preset).
        static int AutoPreset(GraphicsConfig.Platform p)
        {
            int last = p.presets.Length - 1;
            if (!Application.isMobilePlatform) return Mathf.Min(2, last);
            int mb = SystemInfo.systemMemorySize;
            int i = mb >= p.autoMemoryMB.y ? 2 : mb >= p.autoMemoryMB.x ? 1 : 0;
            return Mathf.Min(i, last);
        }

        static void Save()
        {
            PlayerPrefs.SetInt(KeyPreset, preset);
            PlayerPrefs.SetString(KeyCustom, JsonUtility.ToJson(choice));
        }

        /// Applies the options now (called by GameSettings after the quality level is set, and on every change).
        public static void Apply()
        {
            EnsureLoaded();
            var cfg = Config;
            if (cfg == null) return;
            var p = cfg.Current;
            Hook();

            var asset = RuntimeAsset();
            if (asset != null)
            {
                asset.renderScale = p.resolutionSteps.Length > 0 ? p.resolutionSteps[Mathf.Clamp(choice.resolution, 0, p.resolutionSteps.Length - 1)] : 1f;
                if (choice.shadows <= 0) asset.shadowDistance = 0f;
                else
                {
                    bool high = choice.shadows >= 2;
                    asset.shadowDistance = high ? p.shadowDistance.y : p.shadowDistance.x;
                    asset.shadowCascadeCount = high ? p.shadowCascades.y : p.shadowCascades.x;
                    asset.mainLightShadowmapResolution = high ? p.shadowResolution.y : p.shadowResolution.x;
                }
                asset.msaaSampleCount = choice.smoothEdges ? p.msaaSamples : 1;
                if (p.extraLightsPerShadowStep.Length > 0)
                    asset.maxAdditionalLightsCount = p.extraLightsPerShadowStep[Mathf.Clamp(choice.shadows, 0, p.extraLightsPerShadowStep.Length - 1)];
            }
            QualitySettings.lodBias = choice.viewDistance > 0 ? p.lodBias.y : p.lodBias.x;
            ApplyVolumes();
            Changed?.Invoke();
        }

        /// A copy of the active quality level's URP asset, put in that level's place for this run.
        static UniversalRenderPipelineAsset RuntimeAsset()
        {
            int level = QualitySettings.GetQualityLevel();
            if (runtimeAsset != null && clonedLevel == level && QualitySettings.renderPipeline == runtimeAsset) return runtimeAsset;
            var src = QualitySettings.renderPipeline as UniversalRenderPipelineAsset ?? GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (src == null) return null;
            if (!originals.ContainsKey(level)) originals[level] = QualitySettings.renderPipeline;
            runtimeAsset = UnityEngine.Object.Instantiate(src);
            runtimeAsset.name = src.name + " (options)";
            clonedLevel = level;
            QualitySettings.renderPipeline = runtimeAsset;
            return runtimeAsset;
        }

        static void Hook()
        {
            if (hooked) return;
            hooked = true;
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            SceneManager.sceneLoaded += (s, m) => ApplyVolumes();
            Application.quitting += RestoreOriginals;
        }

        /// The main camera's far distance and, on PC, the renderer with or without SSAO (cameras spawned later too).
        static void OnBeginCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == null || cam.cameraType != CameraType.Game || !cam.CompareTag("MainCamera")) return;
            var cfg = Config;
            if (cfg == null) return;
            var p = cfg.Current;
            float far = choice.viewDistance > 0 ? p.farClip.y : p.farClip.x;
            if (!Mathf.Approximately(cam.farClipPlane, far)) cam.farClipPlane = far;
            if (!p.softShadingAllowed) return;
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null && data.renderType == CameraRenderType.Base)
                data.SetRenderer(choice.softShading ? -1 : cfg.noShadingRendererIndex);
        }

        /// Bloom on or off in the scene's post volumes (their runtime copies, never the profile assets).
        static void ApplyVolumes()
        {
            if (!Application.isPlaying) return;
            foreach (var v in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsInactive.Exclude))
            {
                if (v == null || v.sharedProfile == null) continue;
                if (v.profile.TryGet<Bloom>(out var bloom)) bloom.active = choice.glow;
            }
        }

        /// In the editor the quality levels must get their own assets back when Play stops.
        static void RestoreOriginals()
        {
            if (originals.Count == 0) return;
            int current = QualitySettings.GetQualityLevel();
            foreach (var kv in originals)
            {
                QualitySettings.SetQualityLevel(kv.Key, false);
                QualitySettings.renderPipeline = kv.Value;
            }
            QualitySettings.SetQualityLevel(current, false);
            originals.Clear(); runtimeAsset = null; clonedLevel = -1;
        }
    }
}
