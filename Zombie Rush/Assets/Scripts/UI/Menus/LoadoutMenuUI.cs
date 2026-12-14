using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;
using ZombieRush.Data;

namespace ZombieRush.UI
{
    /// LOADOUT: the four boosters as big cards (cloned from `cardTemplate`, kept inside the list). Tap one to take it,
    /// tap again to leave it; two at a time (a third pushes out the oldest). Equipped cards glow and say EQUIPPED.
    public class LoadoutMenuUI : MonoBehaviour
    {
        public MenuWindowUI window;
        public Transform list;
        [Tooltip("One card (Icon, Name, Desc, Equipped, Glow, Button), kept hidden inside the list.")]
        public GameObject cardTemplate;
        public Text counter;

        [Header("Details (large frame)")]
        public Image detailIcon;
        public Text detailName, detailDesc, detailStats, detailState;
        public Button detailButton;
        public Text detailButtonLabel;

        string shown;

        readonly List<(string id, GameObject card)> cards = new List<(string, GameObject)>();

        public bool IsOpen => window != null && window.IsOpen;

        void OnEnable() => Boosters.LoadoutChanged += Refresh;
        void OnDisable() => Boosters.LoadoutChanged -= Refresh;

        void Awake()
        {
            if (cardTemplate != null) cardTemplate.SetActive(false);
            if (detailButton != null) detailButton.onClick.AddListener(() => { if (shown != null) { if (Boosters.ToggleEquip(shown)) MenuSounds.Item(); else MenuSounds.Denied(); Refresh(); } });
        }

        public void Open(Action closed = null) { Build(); Refresh(); window.Open(closed); MenuSounds.Open(); }
        public void Close() => window.Close();

        void Build()
        {
            if (cards.Count > 0 || list == null || cardTemplate == null) return;
            foreach (var b in BoosterConfig.Current.boosters)
            {
                var go = Instantiate(cardTemplate, list); go.name = "Booster_" + b.id; go.SetActive(true);
                Set<Image>(go, "Icon", i => { i.sprite = b.icon; i.preserveAspect = true; });
                Set<Text>(go, "Name", t => t.text = b.displayName);
                Set<Text>(go, "Desc", t => t.text = b.description);
                var id = b.id;
                // one tap: show it in the large frame and take it (a second tap on a taken one just shows it)
                Set<Button>(go, "Button", btn => btn.onClick.AddListener(() =>
                {
                    shown = id;
                    if (Boosters.IsEquipped(id)) MenuSounds.Tap();
                    else if (Boosters.ToggleEquip(id)) MenuSounds.Item(); else MenuSounds.Denied();
                    Refresh();
                }));
                cards.Add((id, go));
            }
        }

        void Refresh()
        {
            int on = 0;
            foreach (var (id, card) in cards)
            {
                bool eq = Boosters.IsEquipped(id); if (eq) on++;
                var e = card.transform.Find("Equipped"); if (e != null) e.gameObject.SetActive(eq);
                var g = card.transform.Find("Glow"); if (g != null) g.gameObject.SetActive(eq);
                int have = Boosters.Count(id);
                Set<Text>(card, "Count", t => { t.text = "x" + have; t.color = have > 0 ? Color.white : new Color(1f, 0.35f, 0.3f); });
                var icon = card.transform.Find("Icon"); if (icon != null) icon.GetComponent<Image>().color = have > 0 || eq ? Color.white : new Color(1f, 1f, 1f, 0.35f);
            }
            if (counter != null) counter.text = $"{on} / {BoosterConfig.Current.slots} CHOSEN";
            var cfg = BoosterConfig.Current;
            if (shown == null) shown = Boosters.Equipped(0);
            var b = cfg.Find(shown) ?? (cfg.boosters.Length > 0 ? cfg.boosters[0] : null);
            if (b == null) return;
            shown = b.id;
            bool eqp = Boosters.IsEquipped(b.id);
            if (detailIcon != null) { detailIcon.sprite = b.icon; detailIcon.preserveAspect = true; }
            if (detailName != null) detailName.text = b.displayName;
            if (detailDesc != null) detailDesc.text = b.description;
            int count = Boosters.Count(b.id);
            if (detailStats != null) detailStats.text = $"YOU HAVE {count} · ONE IS USED EACH MATCH\nCHARGES WITH {b.scrapToCharge} SCRAP, LASTS {b.activeSeconds:0} SECONDS";
            if (detailState != null)
            {
                detailState.text = eqp ? "EQUIPPED" : count > 0 ? "NOT EQUIPPED" : "NONE LEFT · EARN MORE IN THE BATTLE PASS";
                detailState.color = eqp ? new Color(0.55f, 1f, 0.12f) : count > 0 ? new Color(1f, 1f, 1f, 0.6f) : new Color(1f, 0.4f, 0.3f);
            }
            if (detailButtonLabel != null) detailButtonLabel.text = eqp ? "REMOVE" : "EQUIP";
            if (detailButton != null) detailButton.interactable = eqp || count > 0;
        }

        static void Set<T>(GameObject root, string name, Action<T> a) where T : Component
        {
            foreach (var t in root.GetComponentsInChildren<T>(true)) if (t.name == name) { a(t); return; }
        }
    }
}
