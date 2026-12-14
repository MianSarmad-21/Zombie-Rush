using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace ZombieRush.EditorTools
{
    /// The game's main-action button look (it replaced the orange rp_button_hot plate, which is not used anywhere any
    /// more): the dark metal plate rp_button with a thin coloured outline (rn_button_line) and the label and icon in
    /// that colour, gold by default. Apply(...) styles one button (builders call it); the menu restyles every orange
    /// button left in the open scene.
    public static class ButtonStyleTools
    {
        public static readonly Color Gold = new Color(0.94f, 0.78f, 0.37f, 1f);
        const string Plate = "Assets/UI/Rush/Menu/rp_button.png";
        const string LineSprite = "Assets/UI/Rush/Menu/rn_button_line.png";
        const float LineAlpha = 0.85f, PixelsPerUnit = 1.6f;

        [MenuItem("Zombie Rush/UI/Restyle Orange Buttons")]
        static void Menu() => Debug.Log(RestyleScene());

        /// Every image still on the orange plate in the open scene gets the new look. Saves the scene.
        public static string RestyleScene()
        {
            int n = 0;
            foreach (var im in Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (im.sprite != null && im.sprite.name == "rp_button_hot") { Apply(im, Gold); n++; }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return $"Restyled {n} orange buttons; scene saved.";
        }

        /// Styles the button that holds `plate` (its background image).
        public static void Apply(Image plate, Color accent)
        {
            if (plate == null) return;
            Undo.RecordObject(plate, "Button style");
            plate.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Plate);
            plate.type = Image.Type.Sliced; plate.pixelsPerUnitMultiplier = PixelsPerUnit; plate.color = Color.white;

            // the outline: right after a childless plate (Content/Paint), or as the plate's first child
            Transform host = plate.transform.childCount == 0 ? plate.transform.parent : plate.transform;
            var line = host.Find("Line")?.GetComponent<Image>();
            if (line == null)
            {
                var go = new GameObject("Line", typeof(RectTransform), typeof(Image)) { layer = plate.gameObject.layer };
                Undo.RegisterCreatedObjectUndo(go, "Button style");
                go.transform.SetParent(host, false);
                if (host == plate.transform) go.transform.SetAsFirstSibling(); else go.transform.SetSiblingIndex(plate.transform.GetSiblingIndex() + 1);
                line = go.GetComponent<Image>();
            }
            var rt = line.rectTransform;
            rt.anchorMin = new Vector2(0.012f, 0.07f); rt.anchorMax = new Vector2(0.988f, 0.93f); rt.offsetMin = rt.offsetMax = Vector2.zero;
            line.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(LineSprite);
            line.type = Image.Type.Sliced; line.pixelsPerUnitMultiplier = PixelsPerUnit; line.raycastTarget = false;
            line.color = new Color(accent.r, accent.g, accent.b, LineAlpha);

            var root = plate.GetComponentInParent<Button>(true);
            var scope = root != null ? root.transform : host;
            foreach (var t in scope.GetComponentsInChildren<Text>(true)) { Undo.RecordObject(t, "Button style"); t.color = accent; }
            foreach (var i in scope.GetComponentsInChildren<Image>(true))
                if (i.name == "Icon") { Undo.RecordObject(i, "Button style"); i.color = accent; }
            EditorUtility.SetDirty(plate);
        }
    }
}
