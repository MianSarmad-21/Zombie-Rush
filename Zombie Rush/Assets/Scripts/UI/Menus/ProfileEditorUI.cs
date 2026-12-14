using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;
using ZombieRush.Data;

namespace ZombieRush.UI
{
    /// EDIT PROFILE: type a name and pick a portrait. The portrait list clones `avatarTemplate`
    /// (kept inactive inside `avatarList`) once per portrait in ProgressConfig.
    public class ProfileEditorUI : MonoBehaviour
    {
        public GameObject root;
        public InputField nameField;
        public RectTransform avatarList;
        [Tooltip("One portrait choice: a Button with child Images 'Portrait' and 'Selected'. Kept inactive in the list.")]
        public Button avatarTemplate;
        public Button saveButton;
        public Button cancelButton;
        [Tooltip("Window title: editTitle normally, welcomeTitle for a new player.")]
        public Text titleText;
        public string editTitle = "EDIT PROFILE";
        public string welcomeTitle = "CREATE YOUR SURVIVOR";

        [Header("Layout")]
        [Tooltip("The window's panel (height set by its anchors, width by its AspectRatioFitter).")]
        public RectTransform panel;
        [Tooltip("The backdrop behind the panel (cleared when the window opens beside the profile window).")]
        public Image dimmer;
        [Tooltip("Portrait grid: its cells are resized so the set column count fills the list's width.")]
        public GridLayoutGroup avatarGrid;
        [Tooltip("The list's viewport, whose width the grid fills.")]
        public RectTransform avatarViewport;

        readonly List<Button> items = new List<Button>();
        int picked;
        bool welcome;
        Action closed;
        RectTransform beside;
        Vector2 panelMin, panelMax, besideMin, besideMax;
        Color dimColor;
        bool homeSaved;

        public bool IsOpen => root != null && root.activeSelf;

        void Awake()
        {
            if (saveButton != null) saveButton.onClick.AddListener(Save);
            if (cancelButton != null) cancelButton.onClick.AddListener(Close);
            if (nameField != null)
            {
                nameField.characterLimit = ProgressConfig.Current.maxNameLength;
                nameField.onValueChanged.AddListener(t => { string u = t.ToUpperInvariant(); if (u != t) nameField.text = u; });
            }
            if (avatarTemplate != null) avatarTemplate.gameObject.SetActive(false);
            // the window is saved hidden in the scene; Awake runs on its first Open, so it must not hide it here
        }

        /// welcome: a new player's first visit. No cancel, and a name is needed to continue.
        public void Open(Action onClosed = null, bool welcome = false)
        {
            closed = onClosed;
            this.welcome = welcome;
            if (titleText != null) titleText.text = welcome ? welcomeTitle : editTitle;
            if (cancelButton != null) cancelButton.gameObject.SetActive(!welcome);
            BuildList();
            picked = PlayerProfile.Avatar;
            if (nameField != null) nameField.text = welcome ? "" : PlayerProfile.Name;
            Mark();
            if (root != null) root.SetActive(true);
            FitGrid();
        }

        /// Opens smaller, to the right of `other` (the profile window's panel); the two slide so the pair sits centred.
        public void OpenBeside(RectTransform other, Action onClosed = null)
        {
            Open(onClosed);
            if (other == null || panel == null) return;
            SaveHome();
            beside = other;
            besideMin = other.anchorMin; besideMax = other.anchorMax;

            var cfg = ProgressConfig.Current;
            var canvas = panel.GetComponentInParent<Canvas>().rootCanvas.GetComponent<RectTransform>();
            Vector2 screen = canvas.rect.size;
            var fitter = panel.GetComponent<AspectRatioFitter>();
            float ratio = fitter != null ? fitter.aspectRatio : panel.rect.width / Mathf.Max(1f, panel.rect.height);

            float height = cfg.editorBesideMatchHeight ? besideMax.y - besideMin.y : cfg.editorBesideHeight;
            float editorW = height * screen.y * ratio;
            float otherW = other.rect.width;
            float gap = cfg.editorBesideGap * screen.x;
            float room = cfg.editorBesideMaxWidth * screen.x - otherW - gap;
            if (editorW > room && room > 0f) { height *= room / editorW; editorW = room; }
            float total = otherW + gap + editorW;

            float midY = (besideMin.y + besideMax.y) * 0.5f;
            float editorX = 0.5f + (total * 0.5f - editorW * 0.5f) / screen.x;
            float otherX = 0.5f + (otherW * 0.5f - total * 0.5f) / screen.x;
            panel.anchorMin = new Vector2(editorX, midY - height * 0.5f);
            panel.anchorMax = new Vector2(editorX, midY + height * 0.5f);
            other.anchorMin = new Vector2(otherX, besideMin.y);
            other.anchorMax = new Vector2(otherX, besideMax.y);
            if (dimmer != null) { var c = dimColor; c.a = cfg.editorBesideDim; dimmer.color = c; }
            FitGrid();
        }

        public void Close()
        {
            if (root != null) root.SetActive(false);
            RestoreHome();
            var c = closed; closed = null; c?.Invoke();
        }

        void SaveHome()
        {
            if (homeSaved || panel == null) return;
            homeSaved = true;
            panelMin = panel.anchorMin; panelMax = panel.anchorMax;
            if (dimmer != null) dimColor = dimmer.color;
        }

        /// Back to the centred layout (the welcome window uses it) and the profile window back where it was.
        void RestoreHome()
        {
            if (!homeSaved) return;
            panel.anchorMin = panelMin; panel.anchorMax = panelMax;
            if (dimmer != null) dimmer.color = dimColor;
            if (beside != null) { beside.anchorMin = besideMin; beside.anchorMax = besideMax; beside = null; }
        }

        /// Square cells sized so the grid's column count fills the viewport width, at any window size.
        void FitGrid()
        {
            if (avatarGrid == null || avatarViewport == null) return;
            Canvas.ForceUpdateCanvases();
            int cols = Mathf.Max(1, avatarGrid.constraintCount);
            float inner = avatarViewport.rect.width - avatarGrid.padding.horizontal - avatarGrid.spacing.x * (cols - 1);
            float cell = Mathf.Floor(inner / cols);
            if (cell > 0f) avatarGrid.cellSize = new Vector2(cell, cell);
        }

        void Save()
        {
            if (welcome && nameField != null && string.IsNullOrWhiteSpace(nameField.text)) { nameField.ActivateInputField(); return; }
            if (nameField != null) PlayerProfile.Name = nameField.text;
            PlayerProfile.Avatar = picked;
            Close();
        }

        void BuildList()
        {
            if (avatarTemplate == null || avatarList == null || items.Count > 0) return;
            var avatars = ProgressConfig.Current.avatars;
            AvatarShop.Owned += bought =>                               // bought in the STORE: no longer dimmed
            {
                if (bought < 0 || bought >= items.Count || items[bought] == null) return;
                var p = items[bought].transform.Find("Portrait"); if (p != null) p.GetComponent<Image>().color = Color.white;
            };
            for (int i = 0; i < avatars.Length; i++)
            {
                var b = Instantiate(avatarTemplate, avatarList);
                b.name = "Avatar" + i;
                b.gameObject.SetActive(true);
                var portrait = b.transform.Find("Portrait");
                if (portrait != null) portrait.GetComponent<Image>().sprite = avatars[i];
                int index = i;
                bool owned = AvatarShop.IsOwned(i);
                if (portrait != null && !owned) portrait.GetComponent<Image>().color = new Color(0.4f, 0.4f, 0.4f, 1f);   // locked: dimmed
                b.onClick.AddListener(() =>
                {
                    if (AvatarShop.IsOwned(index)) { picked = index; Mark(); }
                    else AvatarShop.OpenStoreAt?.Invoke(index);                    // for sale in the STORE
                });
                items.Add(b);
            }
        }

        void Mark()
        {
            for (int i = 0; i < items.Count; i++)
            {
                var sel = items[i].transform.Find("Selected");
                if (sel != null) sel.gameObject.SetActive(i == picked);
            }
        }
    }
}
