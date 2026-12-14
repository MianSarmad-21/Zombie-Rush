using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using ZombieRush.Data;
using ZombieRush.UI;

namespace ZombieRush.EditorTools
{
    /// Sets up the graphics options once (Zombie Rush > UI > Build Graphics Options):
    ///  - Resources/ZombieRush/GraphicsConfig.asset with the phone and PC presets (made only if missing)
    ///  - a copy of PC_Renderer without SSAO, added to PC_RPAsset's renderer list (soft shading OFF uses it)
    ///  - the Options screen (OptionsCanvas/OptionsMenu): the left column becomes GRAPHICS only (PRESET, FRAME RATE,
    ///    RESOLUTION, SHADOWS, SMOOTH EDGES, GLOW EFFECTS, SOFT SHADING, VIEW DISTANCE), CONTROLS moves under AUDIO on
    ///    the right with VIBRATION, and rows get a little slimmer so both columns fit without scrolling.
    /// New rows are copies of the FRAME RATE row. Running it again only adds what is missing. Saves the scene.
    static class OptionsGraphicsTools
    {
        const string ConfigPath = "Assets/Resources/ZombieRush/GraphicsConfig.asset";
        const float RowHeight = 58f, Spacing = 8f;
        static readonly (string row, string label, string field)[] NewRows =
        {
            ("Row_RESOLUTION", "RESOLUTION", "resolution"), ("Row_SHADOWS", "SHADOWS", "shadows"),
            ("Row_SMOOTH EDGES", "SMOOTH EDGES", "smoothEdges"), ("Row_GLOW", "GLOW EFFECTS", "glow"),
            ("Row_SOFT SHADING", "SOFT SHADING", "softShading"), ("Row_VIEW DISTANCE", "VIEW DISTANCE", "viewDistance"),
        };

        [MenuItem("Zombie Rush/UI/Build Graphics Options")]
        static void Menu() => Debug.Log(Build());

        public static string Build()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(Config());
            sb.AppendLine(NoAoRenderer());
            sb.AppendLine(Screen());
            return sb.ToString();
        }

        static string Config()
        {
            if (AssetDatabase.LoadAssetAtPath<GraphicsConfig>(ConfigPath) != null) return "GraphicsConfig: kept.";
            var c = ScriptableObject.CreateInstance<GraphicsConfig>();
            GraphicsConfig.Choice C(int res, int sh, bool aa, bool glow, bool ao, int view) =>
                new GraphicsConfig.Choice { resolution = res, shadows = sh, smoothEdges = aa, glow = glow, softShading = ao, viewDistance = view };
            c.mobile = new GraphicsConfig.Platform
            {
                presetNames = new[] { "LOW", "MEDIUM", "HIGH" },
                presets = new[] { C(0, 0, false, false, false, 0), C(1, 1, false, true, false, 0), C(2, 2, true, true, false, 1) },
                resolutionSteps = new[] { 0.7f, 0.8f, 0.9f, 1f },
                shadowDistance = new Vector2(20f, 35f), shadowCascades = new Vector2Int(1, 1), shadowResolution = new Vector2Int(1024, 2048),
                msaaSamples = 2, extraLightsPerShadowStep = new[] { 2, 4, 8 }, softShadingAllowed = false,
                farClip = new Vector2(220f, 400f), lodBias = new Vector2(0.7f, 1.5f), autoMemoryMB = new Vector2Int(3000, 6000),
            };
            c.pc = new GraphicsConfig.Platform
            {
                presetNames = new[] { "LOW", "MEDIUM", "HIGH", "ULTRA" },
                // ULTRA renders above screen size (125%) for the sharpest image
                presets = new[] { C(1, 1, false, true, false, 0), C(3, 1, true, true, false, 1), C(3, 2, true, true, true, 1), C(4, 2, true, true, true, 1) },
                resolutionSteps = new[] { 0.7f, 0.8f, 0.9f, 1f, 1.25f },
                shadowDistance = new Vector2(30f, 60f), shadowCascades = new Vector2Int(2, 4), shadowResolution = new Vector2Int(2048, 4096),
                msaaSamples = 4, extraLightsPerShadowStep = new[] { 4, 8, 8 }, softShadingAllowed = true,
                farClip = new Vector2(250f, 400f), lodBias = new Vector2(1f, 2f), autoMemoryMB = new Vector2Int(0, 0),
            };
            AssetDatabase.CreateAsset(c, ConfigPath);
            return "GraphicsConfig: made.";
        }

        static string NoAoRenderer()
        {
            var pcGuid = AssetDatabase.FindAssets("PC_RPAsset t:UniversalRenderPipelineAsset").FirstOrDefault();
            var rdGuid = AssetDatabase.FindAssets("PC_Renderer t:UniversalRendererData").FirstOrDefault(g => System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)) == "PC_Renderer");
            if (pcGuid == null || rdGuid == null) return "No-AO renderer: PC_RPAsset or PC_Renderer not found.";
            var pc = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(pcGuid));
            string src = AssetDatabase.GUIDToAssetPath(rdGuid);
            string dst = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(src), "PC_Renderer_NoAO.asset").Replace('\\', '/');
            if (AssetDatabase.LoadAssetAtPath<UniversalRendererData>(dst) == null) AssetDatabase.CopyAsset(src, dst);
            var noAo = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(dst);
            foreach (var f in noAo.rendererFeatures.Where(f => f != null && f.GetType().Name.Contains("AmbientOcclusion"))) { f.SetActive(false); EditorUtility.SetDirty(f); }
            EditorUtility.SetDirty(noAo);
            var so = new SerializedObject(pc);
            var list = so.FindProperty("m_RendererDataList");
            int at = -1;
            for (int i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).objectReferenceValue == noAo) at = i;
            if (at < 0) { at = list.arraySize; list.arraySize++; list.GetArrayElementAtIndex(at).objectReferenceValue = noAo; so.ApplyModifiedPropertiesWithoutUndo(); }
            var cfg = AssetDatabase.LoadAssetAtPath<GraphicsConfig>(ConfigPath);
            if (cfg != null && cfg.noShadingRendererIndex != at) { cfg.noShadingRendererIndex = at; EditorUtility.SetDirty(cfg); }
            AssetDatabase.SaveAssets();
            return $"No-AO renderer: {dst} at index {at} of PC_RPAsset.";
        }

        static string Screen()
        {
            var ui = Object.FindAnyObjectByType<OptionsMenuUI>(FindObjectsInactive.Include);
            if (ui == null) return "Options screen: none in the open scene.";
            var left = ui.transform.Find("Panel/Left"); var right = ui.transform.Find("Panel/Right");
            if (left == null || right == null) return "Options screen: Panel/Left or Panel/Right missing.";
            Undo.RegisterFullObjectHierarchyUndo(ui.gameObject, "Graphics options");

            // PRESET row (the old QUALITY row)
            var preset = left.Find("Row_QUALITY") ?? left.Find("Row_PRESET");
            if (preset != null) { preset.name = "Row_PRESET"; SetLabel(preset, "PRESET"); }
            var template = left.Find("Row_FRAME RATE");
            if (template == null) return "Options screen: FRAME RATE row missing (the template).";

            int sibling = template.GetSiblingIndex();
            foreach (var (rowName, label, field) in NewRows)
            {
                var row = left.Find(rowName);
                if (row == null)
                {
                    row = Object.Instantiate(template.gameObject, left).transform;
                    row.name = rowName;
                }
                row.SetSiblingIndex(++sibling);
                SetLabel(row, label);
                var cycler = row.GetComponentInChildren<OptionCycler>(true);
                cycler.name = label.Replace(" ", "");
                typeof(OptionsMenuUI).GetField(field).SetValue(ui, cycler);
                if (field == "softShading") ui.softShadingRow = row.gameObject;
            }

            // CONTROLS under AUDIO on the right, VIBRATION with them; the FEEDBACK heading is no longer needed
            foreach (var n in new[] { "Section_CONTROLS", "Row_LOOK SPEED", "Row_INVERT LOOK", "Row_CONTROLS" })
            {
                var t = left.Find(n) ?? right.Find(n);
                if (t != null) { t.SetParent(right, false); t.SetAsLastSibling(); }
            }
            var vib = right.Find("Row_VIBRATION"); if (vib != null) vib.SetAsLastSibling();
            var feedback = right.Find("Section_FEEDBACK"); if (feedback != null) feedback.gameObject.SetActive(false);

            // slimmer rows, tighter spacing: both columns fit
            foreach (var col in new[] { left, right })
            {
                var vlg = col.GetComponent<VerticalLayoutGroup>(); if (vlg != null) vlg.spacing = Spacing;
                foreach (Transform t in col)
                    if (t.name.StartsWith("Row_")) { var rt = (RectTransform)t; rt.sizeDelta = new Vector2(rt.sizeDelta.x, RowHeight); }
            }

            EditorUtility.SetDirty(ui);
            EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);
            EditorSceneManager.SaveScene(ui.gameObject.scene);
            return $"Options screen: left {left.childCount} items, right {right.Cast<Transform>().Count(t => t.gameObject.activeSelf)} shown; scene saved.";
        }

        static void SetLabel(Transform row, string text)
        {
            var label = row.Find("Label")?.GetComponent<Text>();
            if (label == null) return;
            label.text = text;
            var rt = label.rectTransform; rt.sizeDelta = new Vector2(Mathf.Max(rt.sizeDelta.x, 320f), rt.sizeDelta.y);
        }
    }
}
