using System;
using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Data;

namespace ZombieRush.UI
{
    /// CREDITS from the main menu: a hand-built window (LobbyCanvas/Menu/Credits) whose list clones `entryTemplate`
    /// (kept inside the list's content) once per line of the CreditsConfig. The list rolls up like film credits: it
    /// starts just below the window, rises until it has passed out of the top, and comes round again. The player can
    /// still drag it; the roll carries on from there after a short pause (CreditsConfig rolling fields).
    public class CreditsUI : MonoBehaviour
    {
        [Tooltip("The whole window (dimmer and panel).")]
        public GameObject root;
        public CreditsConfig config;
        [Tooltip("The list's content: entries are added here.")]
        public Transform list;
        [Tooltip("One entry (Heading, Body, License texts), inside the list, kept hidden.")]
        public GameObject entryTemplate;
        public ScrollRect scroll;
        public Button backButton;

        Action onClosed;
        bool built;
        float openedAt, lastDragAt = float.NegativeInfinity;
        ScrollRect.MovementType savedMovement;
        bool rolling;

        public bool IsOpen => root != null && root.activeSelf;

        void Awake()
        {
            if (entryTemplate != null) entryTemplate.SetActive(false);
            if (backButton != null) backButton.onClick.AddListener(Close);
        }

        public void Open(Action closed = null)
        {
            onClosed = closed;
            Build();
            if (root != null) root.SetActive(true);
            openedAt = Time.unscaledTime;
            lastDragAt = float.NegativeInfinity;
            rolling = scroll != null && scroll.content != null && scroll.viewport != null && config != null;
            if (rolling)
            {
                // free movement while rolling: the list sits below and above the window, where a clamped scroll won't go
                savedMovement = scroll.movementType;
                scroll.movementType = ScrollRect.MovementType.Unrestricted;
                scroll.velocity = Vector2.zero;
                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
                SetRoll(-ViewHeight);   // first line right at the window's bottom edge (the loop gap is for later rounds)
            }
            else if (scroll != null) scroll.verticalNormalizedPosition = 1f;   // always from the top
        }

        public void Close()
        {
            if (rolling && scroll != null) scroll.movementType = savedMovement;
            rolling = false;
            if (root != null) root.SetActive(false);
            var c = onClosed; onClosed = null;
            c?.Invoke();
        }

        // the content's y: its top at the window's bottom edge (Bottom) up to its bottom past the window's top (Top)
        float ViewHeight => scroll.viewport.rect.height;
        float Bottom => -ViewHeight * (1f + config.rollLoopGap);
        float Top => scroll.content.rect.height;

        void SetRoll(float y)
        {
            var p = scroll.content.anchoredPosition;
            p.y = y;
            scroll.content.anchoredPosition = p;
        }

        void LateUpdate()
        {
            if (!rolling || !IsOpen) return;
            float now = Time.unscaledTime;
            // the player is dragging or flicking the list: let it go, then carry on rolling from where it is
            if (Mathf.Abs(scroll.velocity.y) > 1f || Input.GetMouseButton(0) && RectTransformUtility.RectangleContainsScreenPoint(scroll.viewport, Input.mousePosition, null))
                lastDragAt = now;
            if (now - openedAt < config.rollStartDelay || now - lastDragAt < config.rollResumeAfterDrag) return;
            scroll.velocity = Vector2.zero;
            float y = scroll.content.anchoredPosition.y + config.rollSpeed * ViewHeight * Time.unscaledDeltaTime;
            if (y > Top) y = Bottom;          // all gone out of the top: round again from below
            else if (y < Bottom) y = Bottom;  // dragged far down: start from below
            SetRoll(y);
        }

        void Build()
        {
            if (built || config == null || entryTemplate == null || list == null) return;
            built = true;
            Add(config.madeBy, "", "");
            foreach (var e in config.entries) Add(e.heading, e.body, e.license);
        }

        void Add(string heading, string body, string license)
        {
            var go = Instantiate(entryTemplate, list);
            go.name = "Entry";
            Set(go.transform, "Heading", heading);
            Set(go.transform, "Body", body);
            Set(go.transform, "License", license);
            go.SetActive(true);
        }

        static void Set(Transform entry, string part, string text)
        {
            var t = entry.Find(part);
            if (t == null) return;
            t.gameObject.SetActive(!string.IsNullOrEmpty(text));
            if (t.TryGetComponent(out Text label)) label.text = text;
        }
    }
}
