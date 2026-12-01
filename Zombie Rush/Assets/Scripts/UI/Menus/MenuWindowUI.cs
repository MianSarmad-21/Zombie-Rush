using System;
using UnityEngine;
using UnityEngine.UI;

namespace ZombieRush.UI
{
    /// A hand-built menu window over the lobby (a dimmer with a panel): opens, closes on its close button, and tells the
    /// opener when it closed. Used by the profile window (opened from the profile banner).
    public class MenuWindowUI : MonoBehaviour
    {
        [Tooltip("The whole window (dimmer and panel).")]
        public GameObject root;
        [Tooltip("Closes the window.")]
        public Button closeButton;
        [Tooltip("Tapping the dimmer outside the panel closes it too (optional).")]
        public Button dimmerButton;

        Action onClosed;

        public bool IsOpen => root != null && root.activeSelf;

        void Awake()
        {
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (dimmerButton != null) dimmerButton.onClick.AddListener(Close);
        }

        public void Open(Action closed = null)
        {
            onClosed = closed;
            if (root != null) root.SetActive(true);
        }

        public void Close()
        {
            if (root != null) root.SetActive(false);
            var c = onClosed; onClosed = null;
            c?.Invoke();
        }
    }
}
