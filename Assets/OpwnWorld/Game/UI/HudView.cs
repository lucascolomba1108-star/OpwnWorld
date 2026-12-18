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
        const float Margin = 24f, TopHeight = 114f, NeedsHeight = 86f, BottomHeight = 148f;

        static readonly string[] GaugeKeys = { "health", "energy", "satiety", "happiness" };
        static readonly IconId[] GaugeIcons = { IconId.Heart, IconId.Bolt, IconId.Food, IconId.Smile };

        static readonly Color Navy = Theme.Hex("#102D38"), Mint = Theme.Hex("#8CF1CD"), Gold = Theme.Hex("#FFD477");
        static readonly Color Coral = Theme.Hex("#FF9488");
        readonly Text[] readings = new Text[4];
        readonly int[] lastReadings = { -1, -1, -1, -1 };
        RectTransform pad, thumb;
        readonly Button[] rates = new Button[4];
        static readonly int[] Speeds = { 0, 1, 2, 4 };
        int shownRate = -1;
        Image context;
        Text contextTitle;
        string lastPlace, lastName;
        int lastMetres;
        bool lastMoving;
        GameController game;
        Text ageLabel, dateLabel, moneyLabel;
        readonly UiBar[] gauges = new UiBar[4];
        readonly Image[] gaugeIcons = new Image[4];
        RectTransform details;
        readonly UiBar[] detailBars = new UiBar[6];
        readonly Text[] detailValues = new Text[6];
        Text placeLabel;
        GameObject phoneBadge;
        Text badgeCount;
        int shownUnread=-1;
        bool expanded;

        public static HudView Create(RectTransform safe, GameController game, GameUI ui)
        {
            var root = Ui.Stretch(Ui.Rect("HUD", safe));
            var hud = root.gameObject.AddComponent<HudView>();
            hud.game = game;
            hud.Build(root, ui);
            return hud;
        }

        static void Column(Text label, float from, float to)
        {
            var rect = label.rectTransform;
            rect.anchorMin = new Vector2(from, 0);
            rect.anchorMax = new Vector2(to, 1);
            rect.offsetMin = new Vector2(from == 0f ? Theme.PadSmall : 6f, 0f);
            rect.offsetMax = new Vector2(to == 1f ? -Theme.PadSmall : -6f, 0f);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Theme.FontTiny - 2;
            label.resizeTextMaxSize = Theme.FontBody;
            label.verticalOverflow = VerticalWrapMode.Truncate;
        }

        void Build(RectTransform root, GameUI ui)
        {
            // ---- top bar: age | date and time | money
            var top = Ui.Panel(root, Theme.WithAlpha(Navy, .96f), Theme.RadiusLarge, "TopBar");
            Ui.AnchorTop(top.rectTransform, TopHeight, Margin, Margin, 12f);
            ageLabel = Ui.Label(top.transform, "", Theme.FontSmall, Mint, TextAnchor.MiddleLeft, true);
            Column(ageLabel, 0f, .26f);
            dateLabel = Ui.Label(top.transform, "", Theme.FontSmall, Theme.White, TextAnchor.MiddleCenter);
            Column(dateLabel, .26f, .74f);
            moneyLabel = Ui.Label(top.transform, "", Theme.FontSmall, Gold, TextAnchor.MiddleRight, true);
            Column(moneyLabel, .74f, 1f);

            // ---- need gauges (tap to expand)
            var needs = Ui.Panel(root, Theme.WithAlpha(Navy, .92f), Theme.Radius, "Needs");
            Ui.AnchorTop(needs.rectTransform, NeedsHeight, Margin + 56f, Margin + 56f, 12f + TopHeight + 8f);
            var needsButton = needs.gameObject.AddComponent<Button>();
            needsButton.targetGraphic = needs;
            needsButton.transition = Selectable.Transition.None;
            needsButton.navigation = new Navigation { mode = Navigation.Mode.None };
            needsButton.onClick.AddListener(ToggleDetails);
            var strip = Ui.HStack(needs.transform, 10f, 24, 0);
            Ui.Stretch(strip);
            for (int i = 0; i < 4; i++)
            {
                gaugeIcons[i] = Ui.Icon(strip, GaugeIcons[i], 36f, Theme.InkSoft);
                gauges[i] = Ui.Bar(strip, 1f, Theme.Good, 10f);
                gauges[i].track.color = Theme.Hex("#38505B");
                Ui.Size(gauges[i], -1f, 16f, 1f);
                readings[i] = Ui.Label(strip, "", Theme.FontSmall, Theme.White, TextAnchor.MiddleCenter, true);
                Ui.Size(readings[i], 56f, 42f);
            }

            var view = Ui.Panel(root, Navy, Theme.RadiusLarge, "Camera");
            Ui.Place(view.rectTransform, Vector2.zero, new Vector2(Margin, BottomHeight + 38f), new Vector2(188, 116));
            AddButton(view, () => game.Rig.CycleView());
            Ui.Stretch(Ui.Label(view.transform, "Zoom", Theme.FontBody, Mint, TextAnchor.MiddleCenter, true).rectTransform);
            context = Ui.Panel(root, Gold, Theme.RadiusLarge, "Local");
            Ui.AnchorBottom(context.rectTransform, 116, Margin + 210, Margin, BottomHeight + 38f);
            AddButton(context, game.Interaction.ActHere);
            contextTitle = Ui.Label(context.transform, "", Theme.FontBody, Navy, TextAnchor.MiddleCenter, true);
            Column(contextTitle, 0, 1);
            context.gameObject.SetActive(false);

            pad = Circle(root, 246, Theme.WithAlpha(Navy, .5f));
            thumb = Circle(pad, 96, Mint);
            pad.gameObject.SetActive(false);

            var speedPanel = Ui.Panel(root, Theme.WithAlpha(Navy, .95f), Theme.RadiusLarge, "Playback");
            Ui.Place(speedPanel.rectTransform, new Vector2(.5f,1), new Vector2(0, -238), new Vector2(832, 104));
            var controls = Ui.HStack(speedPanel.transform, 6, 6, 4);
            Ui.Stretch(controls);
            for (int i = 0; i < Speeds.Length; i++)
            {
                int rate = Speeds[i];
                rates[i] = Ui.Button(controls, rate == 0 ? "Pausa" : rate + "x", () => game.SetPlayback(rate), false, 96);
                rates[i].GetComponent<LayoutElement>().preferredWidth = 0;
            }
            var reset = Ui.Button(controls, "Vista", () => game.Rig.ResetOrbit(), false, 96);
            reset.GetComponent<LayoutElement>().preferredWidth = 0;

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
            var bottom = Ui.Panel(root, Theme.WithAlpha(Navy, .97f), Theme.RadiusLarge, "Shortcuts");
            Ui.AnchorBottom(bottom.rectTransform, BottomHeight, Margin, Margin, 12f);
            var bar = Ui.HStack(bottom.transform, 0f, 12, 0);
            Ui.Stretch(bar);
            Shortcut(bar, IconId.Person, "Perfil", ui.OpenCharacter);
            var phone = Shortcut(bar, IconId.Phone, "Celular", ui.OpenPhone);
            Shortcut(bar, IconId.Map, "Mapa", ui.OpenMap, true);
            Shortcut(bar, IconId.Agenda, "Agenda", ui.OpenAgenda);
            Shortcut(bar, IconId.Forward, "Avançar", ui.OpenSkip);

            var dot = Ui.Rect("Badge", phone);
            var dotImage = dot.gameObject.AddComponent<Image>();
            dotImage.sprite = Sprites.Circle;
            dotImage.color = Theme.Danger;
            dotImage.raycastTarget = false;
            Ui.Place(dot, new Vector2(0.5f, 1f), new Vector2(34f, -22f), new Vector2(42f, 42f));
            badgeCount=Ui.Label(dot,"",24,Theme.White,TextAnchor.MiddleCenter,true);
            Ui.Stretch(badgeCount.rectTransform);
            badgeCount.raycastTarget=false;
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
                discImage.color = Mint;
                discImage.raycastTarget = false;
                Ui.Place(disc, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(80f, 80f));
                disc.pivot = new Vector2(0.5f, 1f);
            }
            var image = Ui.Icon(cell, icon, 52f, accent ? Navy : Theme.White);
            Ui.Place(image.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(52f, 52f));
            image.rectTransform.pivot = new Vector2(0.5f, 1f);
            var text = Ui.Label(cell, label, Theme.FontSmall, accent ? Mint : Theme.White, TextAnchor.MiddleCenter);
            Ui.AnchorBottom(text.rectTransform, 40f, 0f, 0f, 10f);
            return cell;
        }

        static void AddButton(Image surface, Action click)
        {
            var button = surface.gameObject.AddComponent<Button>();
            button.targetGraphic = surface;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => click());
        }

        static RectTransform Circle(RectTransform parent, float size, Color color)
        {
            var rt = Ui.Place(Ui.Rect("Stick", parent), Vector2.one * .5f, Vector2.zero, Vector2.one * size);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = Sprites.Circle;
            image.color = color;
            image.raycastTarget = false;
            return rt;
        }

        public void Stick(bool show, Vector2 screen, Vector2 axis)
        {
            pad.gameObject.SetActive(show);
            if (!show) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screen, null, out var local);
            pad.anchoredPosition = local;
            thumb.anchoredPosition = axis * 76f;
        }

        void LateUpdate()
        {
            if (game.Player == null || game.Sim == null) return;
            if (shownRate != game.Playback)
            {
                shownRate = game.Playback;
                for (int i = 0; i < rates.Length; i++)
                    rates[i].targetGraphic.color = shownRate == Speeds[i] ? Mint : Theme.Panel;
            }
            var id = game.Player.CurrentPlaceId ?? "";
            bool moving = game.Player.IsMoving;
            int metres=game.Player.MetresLeft;
            if (lastPlace == id && lastMoving == moving && metres==lastMetres) return;
            lastMetres=metres;
            lastPlace = id;
            lastMoving = moving;
            if (moving) contextTitle.text = metres>0 ? metres+" m restantes   ·   Parar" : "Parar caminhada";
            else if (game.Sim.content.places.TryGetValue(id, out var place)) contextTitle.text = place.name + "  ›";
            else { context.gameObject.SetActive(false); return; }
            context.gameObject.SetActive(true);
        }

        void ToggleDetails()
        {
            expanded = !expanded;
            if(expanded) MenuMotion.Show(details); else MenuMotion.Hide(details);
            if (expanded) Refresh();
        }

        long lastClock = long.MinValue;
        int lastAge = -1;
        double lastMoney = double.NaN;

        public void Refresh()
        {
            var sim = game.Sim;
            if (sim == null) return;
            var p = sim.Player;
            if (lastAge != sim.PlayerAge || lastName != p.firstName)
            {
                lastAge = sim.PlayerAge;
                lastName = p.firstName;
                ageLabel.text = lastName + "\n" + lastAge + " anos";
            }
            if (lastClock != sim.Now)
            {
                lastClock = sim.Now;
                dateLabel.text = GameCalendar.FormatDay(sim.Today) + "\n" +
                    GameCalendar.WeekdayName(GameCalendar.Weekday(sim.Today))+" · "+GameCalendar.FormatTime(lastClock);
            }
            double money = sim.PlayerMoney;
            if (money != lastMoney)
            {
                lastMoney = money;
                moneyLabel.text = GameCalendar.MoneyShort(money);
            }

            for (int i = 0; i < 4; i++)
            {
                float v = p.needs.Get(GaugeKeys[i]) / 100f;
                gauges[i].Value = v;
                // Light foregrounds for the dark HUD. Keep the panel palette for details.
                Color tone = v > .5f ? Mint : v > .25f ? Gold : Coral;
                gauges[i].Color = gaugeIcons[i].color = tone;
                int points = Mathf.RoundToInt(Mathf.Clamp01(v)*100);
                if (lastReadings[i] == points) continue;
                readings[i].text = points.ToString();
                lastReadings[i] = points;
            }

            int unread=sim.phone.chat.Unread+sim.phone.notices.Unread+sim.initiative.PendingCount;
            foreach(var m in sim.state.phone.messages) if(!m.read && m.fromId=="") unread++;
            if(shownUnread!=unread)
            {
                shownUnread=unread;
                badgeCount.text=unread>9?"9+":unread.ToString();
                phoneBadge.SetActive(unread>0);
            }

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
