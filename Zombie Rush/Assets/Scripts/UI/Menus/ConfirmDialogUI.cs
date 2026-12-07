using System;
using UnityEngine;
using UnityEngine.UI;

namespace ZombieRush.UI
{
    /// A yes / no question over the menu (hand-built: a dimmer with a small panel, a message and two buttons).
    /// Used before leaving the game from the lobby.
    public class ConfirmDialogUI : MonoBehaviour
    {
        public GameObject root;
        public Text message;
        public Button yesButton;
        public Button noButton;

        Action onYes;
        bool wired;

        public bool IsOpen => root != null && root.activeSelf;

        // the dialog sits on its own root, which starts hidden: the buttons are wired on first use, not in Awake
        void Wire()
        {
            if (wired) return;
            wired = true;
            if (yesButton != null) yesButton.onClick.AddListener(() => { var cb = onYes; Close(); cb?.Invoke(); });
            if (noButton != null) noButton.onClick.AddListener(Close);
        }

        /// Shows `text` (or the hand-built message when null); `yes` runs if the player confirms.
        public void Ask(string text, Action yes)
        {
            Wire();
            onYes = yes;
            if (message != null && !string.IsNullOrEmpty(text)) message.text = text;
            if (root != null) root.SetActive(true);
        }

        public void Close()
        {
            onYes = null;
            if (root != null) root.SetActive(false);
        }
    }
}
