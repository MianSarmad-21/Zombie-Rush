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

        readonly List<Button> items = new List<Button>();
        int picked;
        bool welcome;
        Action closed;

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
        }

        public void Close()
        {
            if (root != null) root.SetActive(false);
            var c = closed; closed = null; c?.Invoke();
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
            for (int i = 0; i < avatars.Length; i++)
            {
                var b = Instantiate(avatarTemplate, avatarList);
                b.name = "Avatar" + i;
                b.gameObject.SetActive(true);
                var portrait = b.transform.Find("Portrait");
                if (portrait != null) portrait.GetComponent<Image>().sprite = avatars[i];
                int index = i;
                b.onClick.AddListener(() => { picked = index; Mark(); });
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
