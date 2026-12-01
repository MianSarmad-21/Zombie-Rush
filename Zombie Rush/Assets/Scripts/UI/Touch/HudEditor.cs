using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ZombieRush.UI
{
    /// Phone HUD editor (Pause > CUSTOMIZE HUD, touch controls only): drag any on-screen button or the move
    /// stick to a new spot; tap one to select it and use - / + to make it smaller or bigger (limited to
    /// TouchControlsUI.MinSize..MaxSize of its normal size). With nothing selected, - / + change every
    /// button at once. RESET puts everything back; DONE saves.
    /// Hand-built: HudEditorCanvas in the scene (kept off), a full-screen catcher with this script, a toolbar
    /// with the buttons, and a Frame template inside Frames, cloned once per control to outline it.
    public class HudEditor : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        static HudEditor instance;
        public static bool IsOpen => instance != null;

        [Tooltip("The editor's canvas object: switched on while editing.")]
        public GameObject root;
        public Button minusButton, plusButton, resetButton, doneButton;
        [Tooltip("Shows what - / + will change.")]
        public Text sizeLabel;
        [Tooltip("Holds the outline frames, one per control.")]
        public RectTransform frames;
        [Tooltip("One outline, kept off inside Frames and cloned per control.")]
        public Image frameTemplate;
        [Tooltip("How much one press of - / + changes a button's size.")]
        public float step = 0.1f;
        [Tooltip("Size label with nothing selected.")]
        public string allButtonsText = "ALL BUTTONS";
        [Tooltip("Size label for a selected control: {0} its name, {1} its size in percent.")]
        public string sizeFormat = "{0}  {1}%";
        [Tooltip("Name shown for the move stick.")]
        public string stickName = "MOVE STICK";
        [Tooltip("Opacity of the outline round a control that is not selected.")]
        [Range(0f, 1f)] public float idleFrameAlpha = 0.55f;

        System.Action onClose;
        TouchControlsUI tc;
        TouchControlsUI.Ctl selected, dragging;
        Vector2 grabLocal, grabPos;
        readonly List<Image> outlines = new List<Image>();
        bool wired;

        public static void Open(System.Action onClose)
        {
            if (instance != null) return;
            var tc = TouchControlsUI.Instance;
            var ed = FindAnyObjectByType<HudEditor>(FindObjectsInactive.Include);
            if (tc == null || tc.Controls.Count == 0 || ed == null) { PickupToast.Show("HUD EDITING NEEDS THE TOUCH CONTROLS", Color.white); onClose?.Invoke(); return; }
            TouchControlsUI.Editing = true;
            instance = ed;
            ed.tc = tc;
            ed.onClose = onClose;
            ed.selected = ed.dragging = null;
            ed.Wire();
            ed.root.SetActive(true);
        }

        void Close(bool save)
        {
            if (save) tc.Save();
            TouchControlsUI.Editing = false;
            instance = null;
            root.SetActive(false);
            onClose?.Invoke();
        }

        void Wire()
        {
            if (wired) return;
            wired = true;
            frameTemplate.gameObject.SetActive(false);
            minusButton.onClick.AddListener(() => Resize(-step));
            plusButton.onClick.AddListener(() => Resize(+step));
            resetButton.onClick.AddListener(() => { tc.ResetAll(); selected = null; });
            doneButton.onClick.AddListener(() => Close(true));
        }

        // ---------------------------------------------------------------- editing

        static Camera CamOf(RectTransform rt)
        {
            var c = rt.GetComponentInParent<Canvas>();
            if (c == null) return null;
            c = c.rootCanvas;
            return c.renderMode == RenderMode.ScreenSpaceOverlay ? null : c.worldCamera;
        }

        public void OnPointerDown(PointerEventData e)
        {
            dragging = null;
            for (int i = tc.Controls.Count - 1; i >= 0; i--)
            {
                var c = tc.Controls[i];
                if (!c.rt.gameObject.activeInHierarchy) continue;
                if (!RectTransformUtility.RectangleContainsScreenPoint(c.rt, e.position, CamOf(c.rt))) continue;
                dragging = selected = c;
                RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)c.rt.parent, e.position, CamOf(c.rt), out grabLocal);
                grabPos = c.pos;
                return;
            }
            selected = null;   // tapped empty space: - / + work on every button
        }

        public void OnDrag(PointerEventData e)
        {
            if (dragging == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)dragging.rt.parent, e.position, CamOf(dragging.rt), out var now)) return;
            dragging.pos = grabPos + (now - grabLocal);
            TouchControlsUI.Place(dragging);
            KeepOnScreen(dragging);
        }

        public void OnPointerUp(PointerEventData e) => dragging = null;

        void Resize(float delta)
        {
            var list = selected != null ? new List<TouchControlsUI.Ctl> { selected } : tc.Controls;
            foreach (var c in list)
            {
                c.size = Mathf.Clamp(Mathf.Round((c.size + delta) * 20f) / 20f, TouchControlsUI.MinSize, TouchControlsUI.MaxSize);
                TouchControlsUI.Place(c);
                KeepOnScreen(c);
            }
        }

        /// Nudges a control back so all of it stays on the screen.
        static void KeepOnScreen(TouchControlsUI.Ctl c)
        {
            var r = ScreenRect(c.rt);
            Vector2 shift = Vector2.zero;
            if (r.xMin < 0f) shift.x = -r.xMin; else if (r.xMax > Screen.width) shift.x = Screen.width - r.xMax;
            if (r.yMin < 0f) shift.y = -r.yMin; else if (r.yMax > Screen.height) shift.y = Screen.height - r.yMax;
            if (shift == Vector2.zero) return;
            float k = c.rt.parent != null ? c.rt.parent.lossyScale.x : 1f;   // screen pixels per local unit (overlay canvas)
            c.pos += shift / Mathf.Max(1e-4f, k);
            TouchControlsUI.Place(c);
        }

        static Rect ScreenRect(RectTransform rt)
        {
            var w = new Vector3[4]; rt.GetWorldCorners(w);
            var cam = CamOf(rt);
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, w[0]), b = RectTransformUtility.WorldToScreenPoint(cam, w[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        void LateUpdate()
        {
            if (tc == null) return;
            while (outlines.Count < tc.Controls.Count)
            {
                var o = Instantiate(frameTemplate, frames);
                o.name = "Frame";
                o.gameObject.SetActive(true);
                outlines.Add(o);
            }
            // each outline covers its control, placed by anchors (screen share), so it fits any screen
            Vector2 screen = new Vector2(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
            for (int i = 0; i < outlines.Count; i++)
            {
                var o = outlines[i];
                bool on = i < tc.Controls.Count && tc.Controls[i].rt.gameObject.activeInHierarchy;
                if (o.gameObject.activeSelf != on) o.gameObject.SetActive(on);
                if (!on) continue;
                var c = tc.Controls[i];
                var r = ScreenRect(c.rt);
                var rt = o.rectTransform;
                rt.anchorMin = new Vector2(r.xMin / screen.x, r.yMin / screen.y);
                rt.anchorMax = new Vector2(r.xMax / screen.x, r.yMax / screen.y);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                var col = c == selected ? UITheme.Gold : UITheme.Bone;
                if (c != selected) col.a = idleFrameAlpha;
                o.color = col;
            }
            if (sizeLabel != null)
                sizeLabel.text = selected != null ? string.Format(sizeFormat, Nice(selected.key), Mathf.RoundToInt(selected.size * 100f)) : allButtonsText;
        }

        string Nice(string key) => key == "MoveStick" ? stickName : key.ToUpperInvariant();

        void OnDisable() { if (instance == this) { instance = null; TouchControlsUI.Editing = false; } }
    }
}
