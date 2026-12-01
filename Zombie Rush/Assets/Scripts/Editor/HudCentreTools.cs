using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ZombieRush.EditorTools
{
    /// Keeps the centre marks (Crosshair, RedDotReticle) on the true screen centre: they hang straight off HUDCanvas,
    /// never inside HUDCanvas/SafeArea. On a phone the safe area dodges the notch on one side only, so its middle is
    /// off the screen's middle, while shots always leave along the camera's forward line (the screen centre).
    /// Marker: Temp/ZR_RunMapCleanup with "hudcentre" (moves them, saves the scene; report in Temp/ZR_MapCleanup.log).
    public static class HudCentreTools
    {
        static readonly string[] Marks = { "Crosshair", "RedDotReticle" };

        [MenuItem("Zombie Rush/UI/Put Crosshair On Screen Centre")]
        static void Menu() => Debug.Log("Zombie Rush: " + Run());

        public static string Run()
        {
            var sb = new StringBuilder();
            var canvas = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include)
                .FirstOrDefault(c => c.isRootCanvas && c.name == "HUDCanvas");
            if (canvas == null) return "FAILED: no HUDCanvas (open MainLevel).";
            var root = canvas.transform;
            var safe = root.Find("SafeArea");

            foreach (var name in Marks)
            {
                var mark = root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name == name);
                if (mark == null) { sb.AppendLine($"{name}: not found under HUDCanvas."); continue; }
                if (mark.parent == root) { sb.AppendLine($"{name}: already on HUDCanvas."); continue; }
                string from = mark.parent.name;
                // keep its anchors, size and offsets: they are fractions of the parent, now the whole screen
                Undo.SetTransformParent(mark, root, false, "Crosshair on screen centre");
                // drawn under the rest of the HUD, as before
                mark.SetSiblingIndex(safe != null ? safe.GetSiblingIndex() : 0);
                sb.AppendLine($"{name}: moved from {from} to HUDCanvas (anchors {mark.anchorMin} - {mark.anchorMax}, pos {mark.anchoredPosition}).");
            }

            var scene = canvas.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            sb.AppendLine(EditorSceneManager.SaveScene(scene) ? $"Saved {scene.path}." : "FAILED to save the scene.");
            return sb.ToString();
        }
    }
}
