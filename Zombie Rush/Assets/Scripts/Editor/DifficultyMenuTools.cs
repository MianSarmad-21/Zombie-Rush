using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Data;
using ZombieRush.Net;
using ZombieRush.UI;

namespace ZombieRush.EditorTools
{
    /// Turns the lobby's CHOOSE YOUR MODE panel into CHOOSE DIFFICULTY (Zombie Rush > UI > Build Difficulty Menu):
    /// three cards EASY / MEDIUM / HARD (copies of the old SOLO card, which becomes MEDIUM), each with its skull icon
    /// and accent colour from Resources/ZombieRush/DifficultyConfig (made here if missing); the SQUAD card is hidden
    /// (multiplayer returns once the third-person animations are ready). Also hides the third-person-only shoulder
    /// swap button behind ThirdPersonOnlyUI. Running it again only fixes up what is there. Saves the scene.
    static class DifficultyMenuTools
    {
        const string ConfigPath = "Assets/Resources/ZombieRush/DifficultyConfig.asset";
        const string Icons = "Assets/UI/Rush/Icons";
        static readonly (string name, float x0, float x1, string icon)[] Cards =
        {
            ("Easy", 0.04f, 0.33f, "ri_diff_easy"), ("Medium", 0.355f, 0.645f, "ri_diff_medium"), ("Hard", 0.67f, 0.96f, "ri_diff_hard"),
        };

        [MenuItem("Zombie Rush/UI/Build Difficulty Menu")]
        static void Menu() => Debug.Log(Build());

        public static string Build()
        {
            var cfg = Config();
            var lobby = Object.FindAnyObjectByType<NetLobbyUI>(FindObjectsInactive.Include);
            if (lobby == null || lobby.view == null || lobby.view.modePanel == null) return "No lobby mode panel in the open scene.";
            var view = lobby.view;
            var panel = view.modePanel.transform;
            Undo.RegisterFullObjectHierarchyUndo(panel.gameObject, "Difficulty menu");

            var title = panel.Find("Header/Title")?.GetComponent<Text>();
            if (title != null) title.text = "CHOOSE DIFFICULTY";

            var medium = view.soloButton != null ? view.soloButton.transform : panel.Find("Medium");
            if (medium == null) return "No SOLO/MEDIUM card to start from.";
            medium.name = "Medium";
            Transform Card(string n) => panel.Find(n) ?? Object.Instantiate(medium.gameObject, panel).transform;

            for (int i = 0; i < Cards.Length; i++)
            {
                var (n, x0, x1, icon) = Cards[i];
                var card = n == "Medium" ? medium : Card(n);
                card.name = n;
                var rt = (RectTransform)card;
                rt.anchorMin = new Vector2(x0, rt.anchorMin.y); rt.anchorMax = new Vector2(x1, rt.anchorMax.y);
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                var lv = cfg.levels[i];
                var label = card.Find("Label")?.GetComponent<Text>();
                if (label != null) { label.text = lv.label; label.resizeTextForBestFit = true; label.resizeTextMinSize = 10; label.resizeTextMaxSize = Mathf.Max(label.fontSize, label.resizeTextMaxSize); }
                var desc = card.Find("Desc")?.GetComponent<Text>();
                if (desc != null) { desc.text = lv.description; desc.resizeTextForBestFit = true; desc.resizeTextMinSize = 8; desc.resizeTextMaxSize = Mathf.Max(desc.fontSize, desc.resizeTextMaxSize); }
                var img = card.Find("Icon")?.GetComponent<Image>();
                if (img != null) { img.sprite = Sprite($"{Icons}/{icon}.png"); img.color = lv.accent; img.preserveAspect = true; }
                foreach (var part in new[] { "Glow", "Line" })
                {
                    var g = card.Find(part)?.GetComponent<Image>();
                    if (g != null) g.color = new Color(lv.accent.r, lv.accent.g, lv.accent.b, g.color.a);
                }
                var btn = card.GetComponent<Button>();
                if (n == "Easy") view.easyButton = btn;
                else if (n == "Hard") view.hardButton = btn;
                else view.soloButton = btn;
            }
            if (view.squadButton != null) view.squadButton.gameObject.SetActive(false);

            // the shoulder swap only means something in third person, which is switched off for now
            string shoulder = "";
            var hud = GameObject.Find("HUDCanvas");
            var controls = hud != null ? hud.transform.Find("SafeArea/TouchControls/Controls") : null;
            var sh = controls != null ? controls.Find("Shoulder") : null;
            if (controls != null && sh != null)
            {
                var only = controls.GetComponent<ThirdPersonOnlyUI>() ?? Undo.AddComponent<ThirdPersonOnlyUI>(controls.gameObject);
                if (only.targets == null || !only.targets.Contains(sh.gameObject)) only.targets = (only.targets ?? new GameObject[0]).Append(sh.gameObject).ToArray();
                sh.gameObject.SetActive(false);
                EditorUtility.SetDirty(only);
                shoulder = " Shoulder button hidden (third person only).";
            }

            EditorUtility.SetDirty(lobby);
            EditorSceneManager.MarkSceneDirty(lobby.gameObject.scene);
            EditorSceneManager.SaveScene(lobby.gameObject.scene);
            return "Difficulty menu built: EASY / MEDIUM / HARD, squad card hidden." + shoulder + " Scene saved.";
        }

        static DifficultyConfig Config()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<DifficultyConfig>(ConfigPath);
            if (cfg != null) return cfg;
            cfg = ScriptableObject.CreateInstance<DifficultyConfig>();
            cfg.levels = new[]
            {
                new DifficultyConfig.Level { label = "EASY", description = "Fewer, weaker zombies.\nMore scrap.  Score x0.75",
                    zombieCount = 0.75f, zombieHealth = 0.75f, zombieDamage = 0.6f, spawnInterval = 1.25f, scrap = 1.25f, score = 0.75f, accent = new Color(0.47f, 0.86f, 0.47f) },
                new DifficultyConfig.Level { label = "MEDIUM", description = "The fight as it is\nmeant to be.  Score x1",
                    accent = new Color(0.94f, 0.75f, 0.32f) },
                new DifficultyConfig.Level { label = "HARD", description = "Bigger, tougher hordes.\nLess scrap.  Score x1.5",
                    zombieCount = 1.3f, zombieHealth = 1.35f, zombieDamage = 1.4f, spawnInterval = 0.8f, scrap = 0.85f, score = 1.5f, accent = new Color(0.92f, 0.31f, 0.27f) },
            };
            AssetDatabase.CreateAsset(cfg, ConfigPath);
            AssetDatabase.SaveAssets();
            return cfg;
        }

        static Sprite Sprite(string path)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter ti && ti.textureType != TextureImporterType.Sprite)
            {
                ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.alphaIsTransparency = true; ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
