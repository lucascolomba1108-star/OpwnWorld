using System;
using OpwnWorld.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace OpwnWorld.Game
{
    /// <summary>
    /// The always-visible interface, kept deliberately small so the 3D scene owns the screen:
    /// one slim bar at the top (age, date and time, balance), four tiny need gauges that expand on tap,
    /// and five shortcuts at the bottom.
    /// </summary>
    public class HudView : MonoBehaviour
    {
        const float Margin = 24f, TopHeight = 96f, NeedsHeight = 56f, BottomHeight = 148f;

        static readonly string[] GaugeKeys = { "health", "energy", "satiety", "happiness" };
        static readonly IconId[] GaugeIcons = { IconId.Heart, IconId.Bolt, IconId.Food, IconId.Smile };

        GameController game;
        Text ageLabel, dateLabel, moneyLabel;
        readonly UiBar[] gauges = new UiBar[4];
        readonly Image[] gaugeIcons = new Image[4];
        RectTransform details;
        readonly UiBar[] detailBars = new UiBar[6];
        readonly Text[] detailValues = new Text[6];
        Text placeLabel;
        GameObject phoneBadge;
        bool expanded;

        public static HudView Create(RectTransform safe, GameController game, GameUI ui)
        {
            var root = Ui.Stretch(Ui.Rect("HUD", safe));
            var hud = root.gameObject.AddComponent<HudView>();
            hud.game = game;
            hud.Build(root, ui);
            return hud;
        }

        void Build(RectTransform root, GameUI ui)
        {
            // ---- top bar: age | date and time | money
            var top = Ui.Panel(root, Theme.WithAlpha(Theme.Panel, 0.94f), Theme.RadiusLarge, "TopBar");
            Ui.AnchorTop(top.rectTransform, TopHeight, Margin, Margin, 12f);
            ageLabel = Ui.Label(top.transform, "", Theme.FontSmall, Theme.Ink, TextAnchor.MiddleLeft, true);
            Ui.Stretch(ageLabel.rectTransform, Theme.Pad, 0f, Theme.Pad, 0f);
            dateLabel = Ui.Label(top.transform, "", Theme.FontSmall, Theme.InkSoft, TextAnchor.MiddleCenter);
            Ui.Stretch(dateLabel.rectTransform, Theme.Pad, 0f, Theme.Pad, 0f);
            moneyLabel = Ui.Label(top.transform, "", Theme.FontSmall, Theme.Ink, TextAnchor.MiddleRight, true);
            Ui.Stretch(moneyLabel.rectTransform, Theme.Pad, 0f, Theme.Pad, 0f);

            // ---- need gauges (tap to expand)
            var needs = Ui.Panel(root, Theme.WithAlpha(Theme.Panel, 0.9f), Theme.Radius, "Needs");
            Ui.AnchorTop(needs.rectTransform, NeedsHeight, Margin + 120f, Margin + 120f, 12f + TopHeight + 8f);
            var needsButton = needs.gameObject.AddComponent<Button>();
            needsButton.targetGraphic = needs;
            needsButton.transition = Selectable.Transition.None;
            needsButton.navigation = new Navigation { mode = Navigation.Mode.None };
            needsButton.onClick.AddListener(ToggleDetails);
            var strip = Ui.HStack(needs.transform, 14f, 26, 0);
            Ui.Stretch(strip);
            for (int i = 0; i < 4; i++)
            {
                gaugeIcons[i] = Ui.Icon(strip, GaugeIcons[i], 30f, Theme.InkSoft);
                gauges[i] = Ui.Bar(strip, 1f, Theme.Good, 10f);
                Ui.Size(gauges[i], -1f, 10f, 1f);
            }

            // ---- expanded details
            var panel = Ui.Panel(root, Theme.WithAlpha(Theme.Panel, 0.97f), Theme.Radius, "NeedDetails");
            details = panel.rectTransform;
            float detailsHeight = 6 * 58f + 2 * Theme.PadSmall + 58f;
            Ui.AnchorTop(details, detailsHeight, Margin, Margin, 12f + TopHeight + 8f + NeedsHeight + 8f);
            var close = panel.gameObject.AddComponent<Button>();
            close.targetGraphic = panel;
            close.transition = Selectable.Transition.None;
            close.navigation = new Navigation { mode = Navigation.Mode.None };
            close.onClick.AddListener(ToggleDetails);
            var list = Ui.VStack(details, 6f, Theme.Pad, Theme.PadSmall);
            Ui.Stretch(list);
            placeLabel = Ui.Label(list, "", Theme.FontSmall, Theme.InkSoft);
            Ui.Size(placeLabel, -1f, 52f);
            for (int i = 0; i < 6; i++)
            {
                var row = Ui.HStack(list, 16f);
                Ui.Size(row, -1f, 52f);
                var name = Ui.Label(row, Needs.Label(Needs.Keys[i]), Theme.FontSmall, Theme.Ink);
                Ui.Size(name, 260f);
                detailBars[i] = Ui.Bar(row, 1f, Theme.Good, 12f);
                Ui.Size(detailBars[i], -1f, 12f, 1f);
                detailValues[i] = Ui.Label(row, "", Theme.FontSmall, Theme.InkSoft, TextAnchor.MiddleRight);
                Ui.Size(detailValues[i], 170f);
            }
            details.gameObject.SetActive(false);

            // ---- bottom shortcuts
            var bottom = Ui.Panel(root, Theme.WithAlpha(Theme.Panel, 0.96f), Theme.RadiusLarge, "Shortcuts");
            Ui.AnchorBottom(bottom.rectTransform, BottomHeight, Margin, Margin, 12f);
            var bar = Ui.HStack(bottom.transform, 0f, 12, 0);
            Ui.Stretch(bar);
            Shortcut(bar, IconId.Person, "Personagem", ui.OpenCharacter);
            var phone = Shortcut(bar, IconId.Phone, "Celular", ui.OpenPhone);
            Shortcut(bar, IconId.Map, "Mapa", ui.OpenMap);
            Shortcut(bar, IconId.Agenda, "Agenda", ui.OpenAgenda);
            Shortcut(bar, IconId.Forward, "Avançar", ui.OpenSkip, true);

            var dot = Ui.Rect("Badge", phone);
            var dotImage = dot.gameObject.AddComponent<Image>();
            dotImage.sprite = Sprites.Circle;
            dotImage.color = Theme.Danger;
            dotImage.raycastTarget = false;
            Ui.Place(dot, new Vector2(0.5f, 1f), new Vector2(34f, -22f), new Vector2(22f, 22f));
            phoneBadge = dot.gameObject;
            phoneBadge.SetActive(false);
        }

        RectTransform Shortcut(RectTransform bar, IconId icon, string label, Action onClick, bool accent = false)
        {
            var cell = Ui.Rect(label, bar);
            var hit = cell.gameObject.AddComponent<Image>();
            hit.color = Theme.Clear;
            var button = cell.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => onClick());
            Ui.Size(cell, -1f, BottomHeight, 1f);

            if (accent)
            {
                var disc = Ui.Rect("Disc", cell);
                var discImage = disc.gameObject.AddComponent<Image>();
                discImage.sprite = Sprites.Circle;
                discImage.color = Theme.Accent;
                discImage.raycastTarget = false;
                Ui.Place(disc, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(80f, 80f));
                disc.pivot = new Vector2(0.5f, 1f);
            }
            var image = Ui.Icon(cell, icon, 52f, accent ? Theme.White : Theme.Ink);
            Ui.Place(image.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(52f, 52f));
            image.rectTransform.pivot = new Vector2(0.5f, 1f);
            var text = Ui.Label(cell, label, Theme.FontTiny, Theme.InkSoft, TextAnchor.MiddleCenter);
            Ui.AnchorBottom(text.rectTransform, 40f, 0f, 0f, 10f);
            return cell;
        }

        void ToggleDetails()
        {
            expanded = !expanded;
            details.gameObject.SetActive(expanded);
            if (expanded) Refresh();
        }

        public void Refresh()
        {
            var sim = game.Sim;
            if (sim == null) return;
            var p = sim.Player;
            ageLabel.text = sim.PlayerAge + " anos";
            dateLabel.text = GameCalendar.FormatDate(sim.Now) + "  ·  " + GameCalendar.FormatTime(sim.Now);
            double money = sim.PlayerMoney;
            moneyLabel.text = money >= 100000 ? GameCalendar.MoneyShort(money) : GameCalendar.Money(money);

            for (int i = 0; i < 4; i++)
            {
                float v = p.needs.Get(GaugeKeys[i]) / 100f;
                gauges[i].Value = v;
                gauges[i].Color = Theme.Level(v);
                gaugeIcons[i].color = v < 0.25f ? Theme.Danger : Theme.InkSoft;
            }

            bool unread = false;
            foreach (var m in sim.state.phone.messages) if (!m.read) { unread = true; break; }
            phoneBadge.SetActive(unread);

            if (!expanded) return;
            string place = game.Player != null && sim.content.places.TryGetValue(game.Player.CurrentPlaceId ?? "", out var def) ? def.name : "Na rua";
            placeLabel.text = place + "  ·  " + GameCalendar.PeriodName(GameCalendar.PeriodOf(GameCalendar.MinuteOfDay(sim.Now)));
            for (int i = 0; i < 6; i++)
            {
                string key = Needs.Keys[i];
                float raw = p.needs.Get(key);
                float good = key == "stress" ? 1f - raw / 100f : raw / 100f;
                detailBars[i].Value = raw / 100f;
                detailBars[i].Color = Theme.Level(good);
                detailValues[i].text = NeedsSystem.Describe(key, raw);
            }
        }
    }
}
