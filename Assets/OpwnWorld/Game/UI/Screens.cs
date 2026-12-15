using System;
using System.Collections;
using System.Collections.Generic;
using OpwnWorld.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace OpwnWorld.Game
{
    /// <summary>The smartphone home screen: a grid of apps unlocked by age, items and life situation.</summary>
    public class PhoneScreen
    {
        const int Columns = 3;
        GameController game;
        GameUI ui;
        ScreenFrame frame;
        RectTransform list;

        public bool IsOpen => frame.IsOpen;

        public static PhoneScreen Create(RectTransform safe, GameController game, GameUI ui)
        {
            var s = new PhoneScreen { game = game, ui = ui };
            s.frame = ScreenFrame.Create(safe, "Phone", "Celular", s.Hide);
            s.list = Ui.ScrollList(s.frame.body, 28f, Theme.Pad, Theme.Pad);
            return s;
        }

        public void Hide() => frame.Hide();

        public void Show()
        {
            frame.Show();
            Render();
        }

        void Render()
        {
            var sim = game.Sim;
            frame.SetSubtitle(GameCalendar.FormatDate(sim.Now) + "  ·  " + GameCalendar.FormatTime(sim.Now));
            Ui.Clear(list);
            var apps = sim.phone.GetApps();
            RectTransform row = null;
            for (int i = 0; i < apps.Count; i++)
            {
                if (i % Columns == 0) row = Ui.HStack(list, 20f, 0, 0, TextAnchor.UpperCenter);
                Tile(row, apps[i]);
            }
            // Pad the last row so tiles keep the same width.
            for (int i = apps.Count; i % Columns != 0; i++) Ui.Size(Ui.Rect("Empty", row), -1f, 10f, 1f);
        }

        void Tile(RectTransform row, PhoneAppView app)
        {
            var cell = Ui.VStack(row, 10f, 0, 8, TextAnchor.UpperCenter);
            Ui.Size(cell, -1f, -1f, 1f).preferredWidth = 0f;   // equal columns whatever the label length
            var hit = cell.gameObject.AddComponent<Image>();
            hit.color = Theme.Clear;
            var button = cell.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            string id = app.def.id;
            bool unlocked = app.unlocked;
            string reason = app.lockReason;
            button.onClick.AddListener(() =>
            {
                if (!unlocked) { ui.Toast(app.def.name + ": " + reason); return; }
                ui.OpenPage(game.Sim.phone.Open(id));
            });

            var holder = Ui.HStack(cell, 0f, 0, 0, TextAnchor.MiddleCenter);
            Ui.Size(holder, -1f, 172f);
            Color color = unlocked ? Theme.Hex(app.def.color) : Theme.Line;
            var icon = Ui.Panel(holder, color, Theme.RadiusLarge, "Icon");
            icon.raycastTarget = false;
            Ui.Size(icon, 172f, 172f, 0f);
            if (unlocked)
            {
                var glyph = Ui.Label(icon.transform, app.def.glyph, 76, Theme.White, TextAnchor.MiddleCenter, true);
                Ui.Stretch(glyph.rectTransform);
                if (app.badge > 0)
                {
                    var dot = Ui.Rect("Badge", icon.transform);
                    var dotImage = dot.gameObject.AddComponent<Image>();
                    dotImage.sprite = Sprites.Circle;
                    dotImage.color = Theme.Danger;
                    dotImage.raycastTarget = false;
                    Ui.Place(dot, new Vector2(1f, 1f), new Vector2(8f, 8f), new Vector2(48f, 48f));
                    var count = Ui.Label(dot, app.badge > 9 ? "9+" : app.badge.ToString(), Theme.FontTiny, Theme.White, TextAnchor.MiddleCenter, true);
                    Ui.Stretch(count.rectTransform);
                }
            }
            else
            {
                var lockIcon = Ui.Icon(icon.transform, IconId.Lock, 64f, Theme.InkMuted);
                Ui.Place(lockIcon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f));
            }
            Ui.Label(cell, app.def.name, Theme.FontSmall, unlocked ? Theme.Ink : Theme.InkMuted, TextAnchor.MiddleCenter);
            if (!unlocked) Ui.Label(cell, reason, Theme.FontTiny, Theme.InkMuted, TextAnchor.MiddleCenter);
        }
    }

    /// <summary>
    /// Weekly routine editor: seven days by four periods. The routine is what the character does on their own while
    /// time is advanced; school, classes and work shifts are fixed commitments and take priority.
    /// </summary>
    public class AgendaScreen
    {
        static readonly DayPeriod[] Periods = { DayPeriod.Morning, DayPeriod.Afternoon, DayPeriod.Evening, DayPeriod.Night };
        GameController game;
        GameUI ui;
        ScreenFrame frame;
        RectTransform list;

        public bool IsOpen => frame.IsOpen;

        public static AgendaScreen Create(RectTransform safe, GameController game, GameUI ui)
        {
            var s = new AgendaScreen { game = game, ui = ui };
            s.frame = ScreenFrame.Create(safe, "Agenda", "Agenda", s.Hide);
            s.list = Ui.ScrollList(s.frame.body, 14f, Theme.PadSmall, Theme.Pad);
            return s;
        }

        public void Hide()
        {
            if (frame.IsOpen) ui.Sheet.Hide();
            frame.Hide();
        }

        public void Show()
        {
            frame.SetSubtitle("Sua rotina da semana");
            frame.Show();
            Render();
        }

        /// <summary>The next calendar day that falls on the given weekday (today included).</summary>
        long DayFor(int weekday)
        {
            long today = game.Sim.Today;
            return today + ((weekday - GameCalendar.Weekday(today) + 7) % 7);
        }

        void Render()
        {
            var sim = game.Sim;
            Ui.Clear(list);
            Ui.Label(list, "É isto que você faz sozinho quando avança o tempo. Toque num horário para trocar a atividade. " +
                           "Aulas e turnos de trabalho são fixos.", Theme.FontSmall, Theme.InkSoft);

            var head = Ui.HStack(list, 10f);
            Ui.Size(Ui.Spacer(head, 96f, 10f), 96f);
            foreach (var period in Periods)
            {
                var h = Ui.Label(head, GameCalendar.PeriodName(period), Theme.FontTiny, Theme.InkMuted, TextAnchor.MiddleCenter, true);
                Ui.Size(h, -1f, 40f, 1f).preferredWidth = 0f;   // same basis as the slots below
            }

            int todayWeekday = GameCalendar.Weekday(sim.Today);
            for (int d = 0; d < 7; d++)
            {
                var row = Ui.HStack(list, 10f);
                var dayLabel = Ui.Label(row, GameCalendar.WeekdayName(d), Theme.FontSmall, d == todayWeekday ? Theme.Accent : Theme.Ink, TextAnchor.MiddleCenter, true);
                Ui.Size(dayLabel, 96f, 112f);
                long day = DayFor(d);
                foreach (var period in Periods) Cell(row, d, day, period);
            }

            Ui.Spacer(list, 0f, 12f);
            Ui.Button(list, "Restaurar rotina sugerida", () => { sim.routine.ApplyDefaults(); Render(); }, false, 96f);
        }

        void Cell(RectTransform row, int weekday, long day, DayPeriod period)
        {
            var sim = game.Sim;
            var obligation = sim.routine.GetObligation(day, period);
            bool locked = obligation != null;
            var card = Ui.Panel(row, locked ? Theme.AccentSoft : Theme.White, Theme.RadiusSmall, "Slot");
            Ui.Size(card, -1f, 112f, 1f).preferredWidth = 0f;
            if (!locked) Ui.Outline(card.transform, Theme.Line, Theme.RadiusSmall);
            var label = Ui.Label(card.transform, sim.routine.Describe(day, period), Theme.FontTiny, Theme.Ink, TextAnchor.MiddleCenter);
            Ui.Stretch(label.rectTransform, 8f, 4f, 8f, 4f);
            label.verticalOverflow = VerticalWrapMode.Truncate;

            var button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = card;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            string fixedLabel = locked ? obligation.label : "";
            button.onClick.AddListener(() =>
            {
                if (locked) ui.Toast("Compromisso fixo: " + fixedLabel + ".");
                else PickActivity(weekday, period);
            });
        }

        void PickActivity(int weekday, DayPeriod period)
        {
            var sim = game.Sim;
            var rows = new List<SheetRow>();
            string current = sim.routine.GetSlot(weekday, period);
            foreach (var a in sim.routine.Options())
            {
                var activity = a;
                string detail = a.id == current ? "Atual" : "";
                if (a.requiresItem != "" && !sim.Player.HasItem(a.requiresItem))
                {
                    string item = sim.content.items.TryGetValue(a.requiresItem, out var it) ? it.name : a.requiresItem;
                    rows.Add(new SheetRow(a.name, "Precisa de: " + item, null, false));
                    continue;
                }
                rows.Add(new SheetRow(a.name, detail, () => PickScope(weekday, period, activity), true, a.id == current ? IconId.Check : (IconId?)null));
            }
            ui.Sheet.Show(GameCalendar.WeekdayLongName(weekday) + " · " + GameCalendar.PeriodName(period), "Escolha a atividade", rows);
        }

        void PickScope(int weekday, DayPeriod period, ActivityDef activity)
        {
            var rows = new List<SheetRow>
            {
                new SheetRow("Só " + GameCalendar.WeekdayLongName(weekday).ToLowerInvariant(), "", () => Apply(activity, period, weekday, weekday)),
                new SheetRow("Segunda a sexta", "", () => Apply(activity, period, 0, 4)),
                new SheetRow("Fim de semana", "", () => Apply(activity, period, 5, 6)),
                new SheetRow("Todos os dias", "", () => Apply(activity, period, 0, 6)),
            };
            ui.Sheet.Show(activity.name, GameCalendar.PeriodName(period) + ": aplicar a...", rows, () => PickActivity(weekday, period));
        }

        void Apply(ActivityDef activity, DayPeriod period, int fromDay, int toDay)
        {
            for (int d = fromDay; d <= toDay; d++) game.Sim.routine.SetSlot(d, period, activity.id);
            ui.Sheet.Hide();
            Render();
        }
    }

    /// <summary>
    /// Schematic top-down map of the city, one district at a time. Tapping a place of the district the player is in
    /// sends the character there on foot; a place of another district offers the bus trip.
    /// </summary>
    public class MapScreen
    {
        const float MapWidth = 1008f;
        GameController game;
        GameUI ui;
        ScreenFrame frame;
        RectTransform list;
        string shownDistrict = "";

        public bool IsOpen => frame.IsOpen;

        public static MapScreen Create(RectTransform safe, GameController game, GameUI ui)
        {
            var s = new MapScreen { game = game, ui = ui };
            s.frame = ScreenFrame.Create(safe, "Map", "Mapa", s.Hide);
            s.list = Ui.ScrollList(s.frame.body, Theme.Gap, Theme.Pad, Theme.Pad);
            return s;
        }

        public void Hide()
        {
            if (frame.IsOpen) ui.Sheet.Hide();
            frame.Hide();
        }

        public void Show()
        {
            shownDistrict = game.Sim.world.DistrictId;
            frame.Show();
            Render();
        }

        static Color ZoneColor(string kind)
        {
            switch (kind)
            {
                case "road": return Theme.Hex("#B8C0C8");
                case "crosswalk": return Theme.Hex("#D5DAE0");
                case "sidewalk": return Theme.Hex("#E4E0DA");
                case "plaza": return Theme.Hex("#EAD9B8");
                case "parking": return Theme.Hex("#C9CED4");
                case "dirt": return Theme.Hex("#D8C3A0");
                case "yard": return Theme.Hex("#A9D39B");
                case "lawn": return Theme.Hex("#9ED08C");
                case "path": return Theme.Hex("#E2D3B3");
                case "court": return Theme.Hex("#5E9C84");
                case "water": return Theme.Hex("#8CC7D8");
                case "pool": return Theme.Hex("#7FD3E8");
                default: return Theme.Hex("#BFE0B0");
            }
        }

        static RectTransform Box(RectTransform parent, string name, float x, float z, float w, float d, float scale, Color color, int radius = 0)
        {
            var img = Ui.Panel(parent, color, radius, name);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = new Vector2(x * scale, z * scale);
            rt.sizeDelta = new Vector2(w * scale, d * scale);
            img.raycastTarget = false;
            return rt;
        }

        void Render()
        {
            var sim = game.Sim;
            string current = sim.world.DistrictId;
            var layout = sim.world.District(shownDistrict) ?? sim.world.layout;
            shownDistrict = layout.id;
            bool here = layout.id == current;
            frame.SetSubtitle("Você está em: " + sim.travel.DistrictName(current));
            Ui.Clear(list);

            // One tab per district: the map can be looked at without travelling.
            if (sim.world.Districts.Count > 1)
            {
                var tabs = Ui.HStack(list, 12f);
                foreach (var d in sim.world.Districts)
                {
                    string id = d.id;
                    var tab = Ui.Button(tabs, d.name, () => { shownDistrict = id; Render(); }, id == shownDistrict, 88f);
                    tab.GetComponent<LayoutElement>().preferredWidth = 0f;   // equal widths whatever the name
                }
            }
            Ui.Label(list, here ? "Toque num lugar para ir até lá a pé." : "Este bairro fica a uma viagem de ônibus. Toque num lugar para ver como chegar.",
                     Theme.FontSmall, Theme.InkSoft);

            float scale = MapWidth / layout.width;
            var map = Ui.Panel(list, Theme.Hex("#BFE0B0"), Theme.Radius, "Map");
            map.raycastTarget = false;
            Ui.Size(map, -1f, layout.depth * scale);
            var area = Ui.Rect("Area", map.transform);
            area.anchorMin = area.anchorMax = new Vector2(0f, 0f);
            area.pivot = Vector2.zero;
            area.anchoredPosition = Vector2.zero;
            area.sizeDelta = new Vector2(MapWidth, layout.depth * scale);
            map.gameObject.AddComponent<RectMask2D>();

            foreach (var z in layout.zones) Box(area, z.kind, z.x, z.z, z.w, z.d, scale, ZoneColor(z.kind));
            foreach (var a in layout.areas)
            {
                var rt = Box(area, a.placeId, a.x, a.z, a.w, a.d, scale, Theme.WithAlpha(Theme.Accent, 0.12f), Theme.RadiusSmall);
                MakeTappable(rt, a.placeId);
                PlaceName(rt, a.placeId, Theme.Ink, scale);
            }
            foreach (var b in layout.buildings)
            {
                var rt = Box(area, b.placeId, b.x, b.z, b.w, b.d, scale, Theme.Hex(b.roof), Theme.RadiusSmall);
                MakeTappable(rt, b.placeId);
                PlaceName(rt, b.placeId, Theme.White, scale);
            }

            if (here && game.Player != null)
            {
                var pos = game.Player.transform.position;
                var halo = Box(area, "PlayerHalo", pos.x - 1.6f, pos.z - 1.6f, 3.2f, 3.2f, scale, Theme.WithAlpha(Theme.Danger, 0.25f));
                halo.GetComponent<Image>().sprite = Sprites.Circle;
                var dot = Box(area, "Player", pos.x - 0.8f, pos.z - 0.8f, 1.6f, 1.6f, scale, Theme.Danger);
                dot.GetComponent<Image>().sprite = Sprites.Circle;
            }

            Ui.Label(list, here ? "Neste bairro" : "Lugares: " + layout.name, Theme.FontHeading, Theme.Ink, TextAnchor.MiddleLeft, true);
            string at = game.Player != null ? game.Player.CurrentPlaceId : "";
            foreach (var place in sim.content.placeList)
            {
                if (sim.world.DistrictOf(place.id) != layout.id) continue;
                string id = place.id;
                bool open = sim.interactions.IsOpen(id);
                string detail = id == at ? "Você está aqui" : id == sim.housing.PlayerHome ? "Sua casa" : open ? "" : "Fechado agora";
                Ui.ListButton(list, place.name, detail, true, () => Go(id), id == sim.housing.PlayerHome ? IconId.Home : (IconId?)null);
            }

            // Destinations that are on no map: reached from the bus stop, as a round trip.
            var away = new List<string>();
            foreach (var place in sim.content.placeList)
                if (place.offMap && place.type != "residential" && sim.BusinessAt(place.id) != null) away.Add(place.name);
            Ui.Label(list, "De ônibus", Theme.FontHeading, Theme.Ink, TextAnchor.MiddleLeft, true);
            string fare = GameCalendar.Money(sim.travel.Fare);
            Ui.Label(list, "O ônibus liga os bairros: " + fare + " por viagem, " + TravelSystem.BusMinutes + " min, e você desce no ponto de ônibus do outro bairro."
                           + (away.Count > 0 ? " Do ponto também se chega a: " + string.Join(", ", away.ToArray()) + "." : ""),
                     Theme.FontSmall, Theme.InkSoft);
            string stop = sim.world.layout.busStop;
            if (sim.world.IsOnMap(stop)) Ui.ListButton(list, "Ir ao ponto de ônibus", sim.travel.DistrictName(current), true, () => Go(stop));
        }

        void PlaceName(RectTransform box, string placeId, Color color, float scale)
        {
            string name = game.Sim.content.places.TryGetValue(placeId, out var def) ? def.name : placeId;
            // Larger districts are drawn at a smaller scale: shrink the labels with them so names still fit their boxes.
            int size = Mathf.Clamp(Mathf.RoundToInt(scale * 1.1f), 12, 20);
            var label = Ui.Label(box, name, size, color, TextAnchor.MiddleCenter, true);
            Ui.Stretch(label.rectTransform, 2f, 2f, 2f, 2f);
            label.verticalOverflow = VerticalWrapMode.Truncate;
        }

        void MakeTappable(RectTransform rt, string placeId)
        {
            var img = rt.GetComponent<Image>();
            img.raycastTarget = true;
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => Go(placeId));
        }

        void Go(string placeId)
        {
            var sim = game.Sim;
            string district = sim.world.DistrictOf(placeId);
            if (district == null || district == sim.world.DistrictId)
            {
                Hide();
                game.Interaction.GoToPlace(placeId);
                return;
            }
            // Another district: explain the trip and let the player confirm it.
            double fare = sim.travel.Fare;
            bool can = sim.PlayerMoney >= fare;
            string name = sim.content.PlaceName(placeId), districtName = sim.travel.DistrictName(district);
            var rows = new List<SheetRow>();
            var own = sim.vehicles.Def(sim.travel.Vehicle);
            if (own != null)
                rows.Add(new SheetRow("Ir " + sim.travel.ModeLabel, own.name + " · " + own.tripMinutes + " min · direto até " + name,
                                      () => { Hide(); game.Interaction.GoByVehicle(placeId); }, true, IconId.Forward));
            rows.AddRange(new[]
            {
                new SheetRow("Ir de ônibus", can ? "Caminhar até o ponto, viajar (" + GameCalendar.Money(fare) + " · " + TravelSystem.BusMinutes + " min) e seguir a pé até " + name
                                                 : "Você não tem dinheiro para a passagem (" + GameCalendar.Money(fare) + ")",
                             () => { Hide(); game.Interaction.GoByBus(placeId); }, can, IconId.Forward),
                new SheetRow("Ficar por aqui", "", () => ui.Sheet.Hide())
            });
            ui.Sheet.Show(name, "Fica em outro bairro: " + districtName, rows);
        }
    }

    /// <summary>
    /// "Advance life": pick how far to go, watch the calendar run, then read what happened.
    /// The simulation is stepped in slices across frames, so a whole year never freezes the screen, and it stops by
    /// itself when something needs a decision.
    /// </summary>
    public class SkipScreen
    {
        static readonly SkipKind[] Kinds =
        {
            SkipKind.RestOfDay, SkipKind.NextDay, SkipKind.Week,
            SkipKind.Year, SkipKind.UntilBirthday, SkipKind.UntilEvent
        };

        GameController game;
        GameUI ui;
        ScreenFrame frame;
        RectTransform list;
        bool running, showingSummary;

        public bool IsOpen => frame.IsOpen;

        public static SkipScreen Create(RectTransform safe, GameController game, GameUI ui)
        {
            var s = new SkipScreen { game = game, ui = ui };
            s.frame = ScreenFrame.Create(safe, "Skip", "Avançar o tempo", s.Close);
            s.list = Ui.ScrollList(s.frame.body, Theme.Gap, Theme.Pad, Theme.Pad);
            return s;
        }

        public void Hide()
        {
            if (running) return;
            frame.Hide();
            showingSummary = false;
        }

        void Close()
        {
            if (running) return;
            bool finished = showingSummary;
            frame.Hide();
            showingSummary = false;
            if (finished) game.AfterSkip();
        }

        public void Show()
        {
            if (running) return;
            showingSummary = false;
            frame.title.text = "Avançar o tempo";
            frame.SetSubtitle("Você segue a rotina da agenda sozinho");
            frame.Show();
            RenderMenu();
        }

        void RenderMenu()
        {
            var sim = game.Sim;
            Ui.Clear(list);
            Ui.Label(list, "Agora: " + GameCalendar.FormatDate(sim.Now) + ", " + GameCalendar.FormatTime(sim.Now), Theme.FontBody, Theme.Ink, TextAnchor.MiddleLeft, true);
            Ui.Label(list, "Salários, contas, estudos, saúde e relações são calculados para todo o período. " +
                           "Se algo exigir uma decisão sua, o tempo para.", Theme.FontSmall, Theme.InkSoft);
            foreach (var k in Kinds)
            {
                var kind = k;
                Ui.ListButton(list, LifeSkipper.Label(kind), Detail(kind), true, () => game.StartCoroutine(Run(kind)), IconId.Forward);
            }
        }

        static string Detail(SkipKind kind)
        {
            switch (kind)
            {
                case SkipKind.RestOfDay: return "Até as 22h de hoje";
                case SkipKind.NextDay: return "Até as 6h de amanhã";
                case SkipKind.Week: return "Até a segunda-feira que abre a próxima estação";
                case SkipKind.Year: return GameCalendar.DaysPerYear + " dias, quatro estações";
                case SkipKind.UntilEvent: return "No máximo um ano";
                default: return "";
            }
        }

        IEnumerator Run(SkipKind kind)
        {
            if (running) yield break;
            running = true;
            game.SetBusy(true);
            var sim = game.Sim;

            Ui.Clear(list);
            frame.SetSubtitle(LifeSkipper.Label(kind));
            Ui.Spacer(list, 0f, 120f);
            var dateLabel = Ui.Label(list, GameCalendar.FormatDate(sim.Now), Theme.FontTitle, Theme.Ink, TextAnchor.MiddleCenter, true);
            var ageLabel = Ui.Label(list, sim.PlayerAge + " anos", Theme.FontBody, Theme.InkSoft, TextAnchor.MiddleCenter);
            Ui.Spacer(list, 0f, 24f);
            var bar = Ui.Bar(list, 0f, Theme.Accent, 18f);
            Ui.Spacer(list, 0f, 24f);
            var lastLabel = Ui.Label(list, "", Theme.FontSmall, Theme.InkSoft, TextAnchor.MiddleCenter);

            sim.skipper.Begin(kind);
            // Long skips take bigger bites per frame so a year resolves in a couple of seconds.
            int slice = kind == SkipKind.Year || kind == SkipKind.UntilBirthday || kind == SkipKind.UntilEvent ? 2 : 1;
            bool done = false;
            int guard = 0;
            while (!done && guard++ < 2000)
            {
                try { done = sim.skipper.Step(slice); }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    sim.skipper.Abort();
                    done = true;
                }
                dateLabel.text = GameCalendar.FormatDate(sim.Now);
                ageLabel.text = sim.PlayerAge + " anos";
                bar.Value = sim.skipper.Progress;
                var summary = sim.skipper.Summary;
                if (summary != null && summary.highlights.Count > 0) lastLabel.text = summary.highlights[summary.highlights.Count - 1];
                yield return null;
            }

            running = false;
            game.SetBusy(false);
            showingSummary = true;
            RenderSummary(sim.skipper.Summary);
            ui.RefreshHud();
        }

        void RenderSummary(SkipSummary s)
        {
            var sim = game.Sim;
            Ui.Clear(list);
            frame.title.text = "Resumo";
            if (s == null) { Ui.Button(list, "Continuar", Close); return; }
            int days = s.Days;
            string span = days <= 0 ? GameCalendar.FormatDuration((int)(s.endMinute - s.startMinute)) : days == 1 ? "1 dia" : days + " dias";
            frame.SetSubtitle(span + "  ·  até " + GameCalendar.FormatDate(s.endMinute));

            if (s.interrupted || sim.events.HasPending)
            {
                var note = Ui.Panel(list, Theme.AccentSoft, Theme.Radius, "Note");
                // The panel itself is the layout group, so it grows with the text instead of clipping it.
                var noteGroup = note.gameObject.AddComponent<VerticalLayoutGroup>();
                noteGroup.padding = new RectOffset(Theme.PadSmall, Theme.PadSmall, Theme.PadSmall, Theme.PadSmall);
                noteGroup.childAlignment = TextAnchor.MiddleLeft;
                noteGroup.childControlWidth = true;
                noteGroup.childControlHeight = true;
                noteGroup.childForceExpandWidth = true;
                noteGroup.childForceExpandHeight = false;
                Ui.Size(note).minHeight = 92f;
                string reason = !string.IsNullOrEmpty(s.interruptReason) ? s.interruptReason : "Algo precisa da sua decisão.";
                Ui.Label(note.transform, "O tempo parou: " + reason, Theme.FontSmall, Theme.Ink, TextAnchor.MiddleLeft, true);
            }

            if (s.endAge != s.startAge) Row("Idade", s.startAge + " → " + s.endAge + " anos");
            Row("Dinheiro", GameCalendar.Money(s.startMoney) + " → " + GameCalendar.Money(s.endMoney));
            if (s.income > 0.5 || s.expense > 0.5)
                Row("Entrou / saiu", "+" + GameCalendar.Money(s.income) + "  /  −" + GameCalendar.Money(s.expense));

            if (s.changes.Count > 0)
            {
                Ui.Label(list, "O que mudou", Theme.FontHeading, Theme.Ink, TextAnchor.MiddleLeft, true);
                foreach (var c in s.changes) Ui.Label(list, "•  " + c, Theme.FontSmall, Theme.InkSoft);
            }
            if (s.highlights.Count > 0)
            {
                Ui.Label(list, "Aconteceu", Theme.FontHeading, Theme.Ink, TextAnchor.MiddleLeft, true);
                int from = Mathf.Max(0, s.highlights.Count - 40);
                if (from > 0) Ui.Label(list, "(" + from + " acontecimentos anteriores estão no histórico do personagem)", Theme.FontTiny, Theme.InkMuted);
                for (int i = from; i < s.highlights.Count; i++) Ui.Label(list, s.highlights[i], Theme.FontSmall, Theme.InkSoft);
            }
            if (s.changes.Count == 0 && s.highlights.Count == 0)
                Ui.Label(list, "Dias tranquilos: nada fora do comum.", Theme.FontSmall, Theme.InkSoft);

            Ui.Spacer(list, 0f, 12f);
            Ui.Button(list, "Continuar", Close, true, 116f);
        }

        void Row(string title, string value)
        {
            var row = Ui.HStack(list, Theme.Gap);
            var name = Ui.Label(row, title, Theme.FontBody, Theme.InkSoft);
            Ui.Size(name, 300f);
            var val = Ui.Label(row, value, Theme.FontBody, Theme.Ink, TextAnchor.MiddleRight, true);
            Ui.Size(val, -1f, -1f, 1f);
        }
    }
}
