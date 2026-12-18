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
        GameController game;
        GameUI ui;
        RectTransform root, glass, grid, dock;
        Text clock, smallClock, date, pageNumber;
        int page;
        CharacterState owner;
        readonly Dictionary<string,float> offsets=new Dictionary<string,float>();
        public RectTransform AppHost { get; private set; }
        public bool IsOpen { get; private set; }

        static RectTransform Area(RectTransform parent, string name, float x, float y, float w, float h)
        {
            var rect = Ui.Rect(name, parent);
            rect.anchorMin = new Vector2(x, y);
            rect.anchorMax = new Vector2(x+w, y+h);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        public static PhoneScreen Create(RectTransform safe, GameController game, GameUI ui)
        {
            var phone = new PhoneScreen { game = game, ui = ui };
            phone.Build(safe);
            return phone;
        }

        void Build(RectTransform safe)
        {
            root = Ui.Stretch(Ui.Rect("Celular", safe));
            Ui.Backdrop(root, Hide, new Color(.02f,.04f,.12f,.68f));
            var fit = Ui.Stretch(Ui.Rect("Area",root), 54, 80, 54, 80);
            var frame = Ui.Panel(fit, Theme.Hex("#747887"), 96).rectTransform;
            var ratio = frame.gameObject.AddComponent<AspectRatioFitter>();
            ratio.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            ratio.aspectRatio = .49f;
            var bezel = Ui.Panel(frame, Theme.Hex("#080912"), 94);
            Ui.Stretch(bezel.rectTransform,6,6,6,6);
            for (int i=0;i<3;i++)
            {
                var key = Ui.Panel(frame, Theme.Hex("#424553"),5);
                Ui.Place(key.rectTransform, new Vector2(i==2 ? 1 : 0,.74f-i*.1f),
                    new Vector2(i==2 ? 9 : -9,0),new Vector2(10,i==2 ? 182 : 120));
            }
            glass = Ui.Stretch(Ui.Panel(frame, Theme.Hex("#142744"), 84).rectTransform,26,26,26,26);
            glass.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var art = Ui.Stretch(Ui.Rect("Entardecer",glass)).gameObject.AddComponent<RawImage>();
            art.texture = Resources.Load<Texture2D>("Phone/Entardecer");
            art.raycastTarget = false;
            var island = Ui.Panel(glass, Theme.Hex("#03040A"),40);
            Ui.Stretch(island.rectTransform);
            island.rectTransform.anchorMin = new Vector2(.36f,.944f);
            island.rectTransform.anchorMax = new Vector2(.64f,.982f);
            Ui.Place(Ui.Panel(island.transform,Theme.Hex("#222944"),14).rectTransform,new Vector2(.9f,.5f),Vector2.zero,Vector2.one*24);
            smallClock = Caption(Area(glass,"Hora",.05f,.94f,.23f,.045f),32);
            for(int i=0;i<4;i++)
                Ui.Stretch(Ui.Panel(Area(glass,"Sinal",.763f+i*.013f,.956f,.009f,.004f+i*.004f),Theme.White,2).rectTransform);
            var battery = Ui.Panel(Area(glass,"Bateria",.838f,.954f,.071f,.017f), Theme.White,6);
            Ui.Stretch(battery.rectTransform);
            Ui.Stretch(Ui.Panel(battery.transform,Theme.Ink,3).rectTransform,4,4,4,4);
            Ui.Stretch(Ui.Panel(battery.transform,Theme.White,2).rectTransform,7,7,14,7);
            clock = Caption(Area(glass,"Relógio",0,.802f,1,.116f),156,false);
            date = Caption(Area(glass,"Data",.04f,.754f,.92f,.05f),38);
            grid = Area(glass,"Apps",.03f,.301f,.94f,.429f);
            var swipe=grid.gameObject.AddComponent<PhoneSwipe>();
            swipe.turn=TurnPage;
            var pager = Area(glass,"Páginas",.2f,.208f,.6f,.066f);
            pageNumber = Caption(Area(pager,"Página",.33f,0,.34f,1),36);
            pageNumber.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1,-2);
            for(int i=0;i<2;i++)
            {
                int step = i==0 ? -1 : 1;
                var button = Ui.IconButton(pager,i==0 ? IconId.Back : IconId.Chevron, () => TurnPage(step),100,Theme.White,Theme.WithAlpha(Theme.Ink,.64f));
                Ui.Place((RectTransform)button.transform,new Vector2(i,.5f),Vector2.zero,Vector2.one*105);
            }
            var tray = Area(glass,"Dock",.04f,.061f,.92f,.136f);
            Ui.Stretch(Ui.Panel(tray,Theme.WithAlpha(Theme.White,.22f),76).rectTransform);
            dock = Ui.Stretch(Ui.Rect("Atalhos",tray),8,6,8,6);
            AppHost = Area(glass,"Aplicativo",0,.056f,1,.873f);
            AppHost.gameObject.AddComponent<RectMask2D>();
            var home = Area(glass,"Início",.12f,0,.76f,.056f);
            var gesture = Ui.Backdrop(home,Home,Theme.Clear);
            gesture.gameObject.AddComponent<PhoneSwipe>().goHome = Home;
            Ui.Stretch(Ui.Panel(Area(home,"Barra",.29f,.29f,.42f,.13f),Theme.White,9).rectTransform).GetComponent<Image>().raycastTarget=false;
            root.gameObject.SetActive(false);
        }

        static Text Caption(RectTransform box, int size, bool bold = true)
        {
            var label = Ui.Label(box,"",size,Theme.White,TextAnchor.MiddleCenter,bold);
            Ui.Stretch(label.rectTransform);
            label.resizeTextForBestFit=true;
            label.resizeTextMinSize=22;
            label.resizeTextMaxSize=size;
            return label;
        }

        void Home()
        {
            if (ui.Pages.IsOpen) ui.Pages.Close();
            else Hide();
        }

        public void Hide()
        {
            if (!IsOpen) return;
            IsOpen=false;
            if (game.Player?.Model != null && game.Player.Model.Pose == CharacterPose.Phone && !game.Busy)
                game.Player.Model.SetPose(CharacterPose.Stand);
            if (ui.Pages.IsOpen) ui.Pages.Close();
            MenuMotion.Hide(root);
        }

        public void Show()
        {
            IsOpen=true;
            game.Player.Stop();
            game.Player.Model.SetPose(CharacterPose.Phone);
            if(owner!=game.Sim.Player)
            {
                owner=game.Sim.Player;
                page=0;
                offsets.Clear();
            }
            root.SetAsLastSibling();
            MenuMotion.Show(root);
            Render();
        }

        void TurnPage(int step)
        {
            page+=step;
            RenderApps(step);
        }

        public void Render()=>RenderApps(1);

        void RenderApps(int direction)
        {
            var sim=game.Sim;
            smallClock.text=clock.text=GameCalendar.FormatTime(sim.Now);
            date.text=GameCalendar.FormatDate(sim.Now);
            Ui.Clear(grid);
            Ui.Clear(dock);
            var apps=sim.phone.GetApps();
            int slot=0;
            foreach(var id in new[]{"mensagens","banco","agenda"})
            {
                var app=apps.Find(a=>a.def.id==id);
                if(app==null)continue;
                Tile(Area(dock,id,slot++/3f,0,1f/3,1),app);
                apps.Remove(app);
            }
            int count=Mathf.Max(1,(apps.Count+5)/6);
            page=(page+count)%count;
            pageNumber.text=(page+1)+" / "+count;
            for(int i=0;i<6 && page*6+i<apps.Count;i++)
                Tile(Area(grid,"App",(i%3)/3f,i<3?.5f:0,1f/3,.5f),apps[page*6+i]);
            MenuMotion.Show(grid,direction*96);
        }

        static IconId Symbol(string id)
        {
            switch(id)
            {
                case "agenda": return IconId.Agenda;
                case "educacao": return IconId.Book;
                case "saude": return IconId.Heart;
                case "mensagens": return IconId.Chat;
                case "banco": return IconId.Coin;
                case "empregos": return IconId.Briefcase;
                case "social": return IconId.Smile;
                case "casa": return IconId.Home;
                case "transporte": return IconId.Map;
                case "avisos": return IconId.Clock;
                case "oportunidades": return IconId.Bolt;
                case "relacionamentos": return IconId.Person;
                case "noticias": return IconId.News;
                case "imoveis": return IconId.Tower;
                case "empresas": return IconId.Shop;
                case "familia": return IconId.Family;
                case "investimentos": return IconId.Chart;
                case "marketplace": return IconId.Bag;
                case "entregas": return IconId.Parcel;
                case "corridas": return IconId.Car;
                case "musica": return IconId.Music;
                case "galeria": return IconId.Gallery;
                case "esportes": return IconId.Ball;
                case "carreira_musical": return IconId.Mic;
                case "politica": return IconId.Hall;
                case "sombra": return IconId.Mask;
                default: return IconId.Person;
            }
        }

        void Tile(RectTransform cell,PhoneAppView app)
        {
            Ui.Backdrop(cell,()=>{
                if (!app.unlocked) {ui.Toast(app.def.name+" · "+app.lockReason);return;}
                string id=app.def.id;
                var player=owner;
                offsets.TryGetValue(id,out float offset);
                ui.OpenPage(game.Sim.phone.Open(id),offset,y=>{
                    if(owner==player) offsets[id]=y;
                });
            },Theme.Clear);
            var icon=Ui.Panel(cell,app.unlocked ? Theme.Hex(app.def.color) : Theme.Hex("#484A63"),40);
            Ui.Place(icon.rectTransform,new Vector2(.5f,.93f),Vector2.zero,Vector2.one*144);
            icon.raycastTarget=false;
            var glyph=Ui.Icon(icon.transform,app.unlocked?Symbol(app.def.id):IconId.Lock,80,Theme.White);
            Ui.Place(glyph.rectTransform,Vector2.one*.5f,Vector2.zero,Vector2.one*80);
            var name=Caption(Area(cell,"Nome",0,0,1,.26f),31);
            name.horizontalOverflow=HorizontalWrapMode.Wrap;
            name.text=app.def.name;
            name.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(1,-2);
            if(app.badge<=0)return;
            var dot=Ui.Panel(icon.transform,Theme.Danger,25);
            Ui.Place(dot.rectTransform,Vector2.one,Vector2.one*9,Vector2.one*48);
            dot.raycastTarget=false;
            Caption(dot.rectTransform,26).text=app.badge>9?"9+":app.badge.ToString();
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
            shownSector = "";
            mapPage = -1;
            frame.Show();
            Render();
        }

        /// <summary>Colour of a zone on the map; a town in the snow is white where the others are green.</summary>
        static Color ZoneColor(string kind, bool snow = false)
        {
            switch (kind)
            {
                case "piste": return Theme.Hex("#DCEAF6");
                case "ice": return Theme.Hex("#A9DCEB");
                case "crop": return Theme.Hex("#7DB36A");
                case "wheat": return Theme.Hex("#E6C766");
                case "pasture": return Theme.Hex("#B4DC9A");
                case "track": return Theme.Hex("#D2B98F");
                case "road": return Theme.Hex("#B8C0C8");
                case "crosswalk": return Theme.Hex("#D5DAE0");
                case "sidewalk": return Theme.Hex("#E4E0DA");
                case "plaza": return Theme.Hex("#EAD9B8");
                case "parking": return Theme.Hex("#C9CED4");
                case "runway": return Theme.Hex("#8E96A0");
                case "taxiway": return Theme.Hex("#A9B0B8");
                case "apron": return Theme.Hex("#D2D5D8");
                case "airfield": return Theme.Hex("#A9D39B");
                case "dirt": return snow ? Theme.Hex("#E6EBF0") : Theme.Hex("#D8C3A0");
                case "yard": return snow ? Theme.Hex("#F4F7FA") : Theme.Hex("#A9D39B");
                case "lawn": return snow ? Theme.Hex("#ECF1F6") : Theme.Hex("#9ED08C");
                case "path": return Theme.Hex("#E2D3B3");
                case "court": return Theme.Hex("#5E9C84");
                case "water": return Theme.Hex("#8CC7D8");
                case "pool": return Theme.Hex("#7FD3E8");
                case "sea": return Theme.Hex("#4E9FCB");
                case "shallows": return Theme.Hex("#86D2DC");
                case "sand": return Theme.Hex("#F0E0B4");
                case "deck": return Theme.Hex("#B8906A");
                default: return snow ? Theme.Hex("#F4F7FA") : Theme.Hex("#BFE0B0");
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

        /// <summary>Neighbourhood on screen; "" follows the player.</summary>
        string shownSector = "";
        int mapPage = -1;

        void Render()
        {
            var sim = game.Sim;
            string current = sim.world.DistrictId;
            var layout = sim.world.District(shownDistrict) ?? sim.world.layout;
            shownDistrict = layout.id;
            bool here = layout.id == current;
            Ui.Clear(list);

            // One tab per city: the map can be looked at without travelling.
            if (sim.world.Districts.Count > 1)
            {
                var tabs = Ui.HStack(list, 12f);
                foreach (var d in sim.world.Districts)
                {
                    string id = d.id;
                    var tab = Ui.Button(tabs, d.name, () => { shownDistrict = id; shownSector = ""; mapPage = -1; Render(); }, id == shownDistrict, 88f);
                    tab.GetComponent<LayoutElement>().preferredWidth = 0f;   // equal widths whatever the name
                }
            }

            Ui.ListButton(list,"Encontrar destino",here?"Por categoria, distância e horário":"Por categoria e horário",
                true,ChooseCategory,IconId.Map);

            // A city is too large to draw whole on a phone: the map shows one neighbourhood at a time.
            string mine = here ? sim.travel.Sector : null;
            SectorDef sector = null;
            if (layout.sectors.Count > 0)
            {
                sector = layout.sectors.Find(x => x.id == shownSector) ?? layout.sectors.Find(x => x.id == mine) ?? layout.sectors[0];
                shownSector = sector.id;
                for (int i = 0; i < layout.sectors.Count; i += 3)
                {
                    var tabs = Ui.HStack(list, 8f);
                    for (int k = i; k < Mathf.Min(i + 3, layout.sectors.Count); k++)
                    {
                        string id = layout.sectors[k].id;
                        var tab = Ui.Button(tabs, layout.sectors[k].name + (id == mine ? " •" : ""), () => { shownSector = id; mapPage = -1; Render(); }, id == shownSector, 96f);
                        tab.GetComponent<LayoutElement>().preferredWidth = 0f;
                    }
                }
            }
            frame.SetSubtitle("Você está em: " + (mine != null && sim.world.SectorName(mine) != "" ? sim.world.SectorName(mine) + ", " : "") + sim.travel.DistrictName(current));
            Ui.Label(list, !here ? "Esta cidade fica a uma viagem. Toque num lugar para ver como chegar."
                         : sector == null || sector.id == mine ? "Toque num lugar para ir até lá a pé."
                         : "Dá para ir a pé, de ônibus ou com o seu veículo. Toque num lugar para escolher.", Theme.FontSmall, Theme.InkSoft);

            // Window of the map on screen: the neighbourhood, or the whole layout when it has none.
            float vx = sector != null ? Mathf.Max(0, sector.x) : 0, vz = sector != null ? Mathf.Max(0, sector.z) : 0;
            float vw = sector != null ? Mathf.Min(sector.w, layout.width - vx) : layout.width, vd = sector != null ? Mathf.Min(sector.d, layout.depth - vz) : layout.depth;
            // Never discard the east end of a wide sector. Open the player's slice first.
            int pages = Mathf.Max(1, Mathf.CeilToInt(vw / (vd * 2.2f)));
            if (pages > 1)
            {
                float span = vw / pages;
                if (mapPage < 0)
                    mapPage = here && game.Player != null && (sector == null || sector.id == mine)
                        ? Mathf.Clamp(Mathf.FloorToInt((game.Player.transform.position.x - vx) / span), 0, pages - 1) : 0;
                mapPage = Mathf.Min(mapPage, pages - 1);
                var sections = Ui.HStack(list, 8f);
                for (int i = 0; i < pages; i++)
                {
                    int page = i;
                    string side = i == 0 ? "Oeste" : i == pages - 1 ? "Leste" : "Centro";
                    var button = Ui.Button(sections, side, () => { mapPage = page; Render(); }, mapPage == page, 96f);
                    button.GetComponent<LayoutElement>().preferredWidth = 0f;
                }
                vx += mapPage * span;
                vw = span;
            }
            System.Func<float, float, float, float, bool> inView = (x, z, w, d) => x < vx + vw && vx < x + w && z < vz + vd && vz < z + d;

            float scale = MapWidth / vw;
            bool snow = layout.climate == "snow";
            var map = Ui.Panel(list, ZoneColor("", snow), Theme.Radius, "Map");
            map.raycastTarget = false;
            Ui.Size(map, -1f, vd * scale);
            var area = Ui.Rect("Area", map.transform);
            area.anchorMin = area.anchorMax = new Vector2(0f, 0f);
            area.pivot = Vector2.zero;
            area.anchoredPosition = Vector2.zero;
            area.sizeDelta = new Vector2(MapWidth, vd * scale);
            map.gameObject.AddComponent<RectMask2D>();

            foreach (var z in layout.zones)
                if (z.kind != "crosswalk" && inView(z.x, z.z, z.w, z.d)) Box(area, z.kind, z.x - vx, z.z - vz, z.w, z.d, scale, ZoneColor(z.kind, snow));
            foreach (var a in layout.areas)
            {
                if (!inView(a.x, a.z, a.w, a.d)) continue;
                var rt = Box(area, a.placeId, a.x - vx, a.z - vz, a.w, a.d, scale, Theme.WithAlpha(Theme.Accent, 0.12f), Theme.RadiusSmall);
                MakeTappable(rt, a.placeId);
                PlaceName(rt, a.placeId, Theme.Ink, scale);
            }
            foreach (var b in layout.buildings)
            {
                if (!inView(b.x, b.z, b.w, b.d)) continue;
                var rt = Box(area, b.placeId, b.x - vx, b.z - vz, b.w, b.d, scale, Theme.Hex(b.roof), Theme.RadiusSmall);
                MakeTappable(rt, b.placeId);
                // Homes of other people are not destinations worth a label: the map names shops, services and the player's home.
                bool home = sim.content.places.TryGetValue(b.placeId, out var def) && def.type == "home" && b.placeId != sim.housing.PlayerHome && !def.rentable;
                if (!home) PlaceName(rt, b.placeId, Theme.White, scale);
            }

            if (here && game.Player != null)
            {
                var pos = game.Player.transform.position;
                if (inView(pos.x, pos.z, 0.1f, 0.1f))
                {
                    float r = 14f / scale;
                    var halo = Box(area, "PlayerHalo", pos.x - vx - r, pos.z - vz - r, r * 2f, r * 2f, scale, Theme.WithAlpha(Theme.Danger, 0.25f));
                    halo.GetComponent<Image>().sprite = Sprites.Circle;
                    var dot = Box(area, "Player", pos.x - vx - r * 0.5f, pos.z - vz - r * 0.5f, r, r, scale, Theme.Danger);
                    dot.GetComponent<Image>().sprite = Sprites.Circle;
                }
            }

            Ui.Label(list, sector != null ? sector.name : here ? "Nesta cidade" : "Lugares: " + layout.name, Theme.FontHeading, Theme.Ink, TextAnchor.MiddleLeft, true);
            string at = game.Player != null ? game.Player.CurrentPlaceId : "";
            foreach (var place in sim.content.placeList)
            {
                if (sim.world.DistrictOf(place.id) != layout.id) continue;
                string id = place.id;
                if (sector != null && place.district != sector.id) continue;
                if (place.type == "home" && id != sim.housing.PlayerHome && !place.rentable) continue;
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
            Ui.Label(list, "A cidade inteira pode ser percorrida a pé. O ônibus liga os pontos dos bairros: " + fare + " por viagem, até " + TravelSystem.BusMinutes + " min."
                           + (sim.world.Districts.Count > 1 ? " Para outra cidade: ônibus de viagem na rodoviária ou voo no aeroporto." : "")
                           + (away.Count > 0 ? " Do ponto também se chega a: " + string.Join(", ", away.ToArray()) + "." : ""),
                     Theme.FontSmall, Theme.InkSoft);
            if (here && game.Player != null)
            {
                var pos = game.Player.transform.position;
                string stop = sim.world.NearestStop(pos.x, pos.z);
                if (sim.world.IsOnMap(stop)) Ui.ListButton(list, "Ir ao ponto de ônibus mais perto", sim.content.PlaceName(stop), true, () => Go(stop));
            }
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

        static readonly string[] Groups={"Alimentação","Saúde","Estudo","Esporte e lazer","Transporte","Moradia","Campo","Compras","Serviços e trabalho"};
        static int Category(string type)
        {
            switch(type)
            {
                case "restaurant": case "cafe": case "bar": case "bakery": case "pizzeria":
                case "ice_cream": case "supermarket": case "butcher": case "greengrocer": return 0;
                case "clinic": case "pharmacy": case "hospital": case "health_post": case "vet": return 1;
                case "college": case "school": case "private_school": case "daycare": case "library": return 2;
                case "stadium": case "sports_court": case "gym": case "plaza": case "park": case "cinema":
                case "theater": case "pool_club": case "museum": case "nightclub": case "venue": return 3;
                case "bus_stop": case "bus_terminal": case "airport": case "gas_station": case "garage": return 4;
                case "home": return 5;
                case "farm": case "orchard": return 6;
                case "mall": case "shop": case "clothing_store": case "bookstore": case "hardware":
                case "pet_shop": case "electronics_store": case "convenience": case "jewelry": return 7;
                default: return 8;
            }
        }

        void ChooseCategory()
        {
            var options=new List<SheetRow>();
            var sim=game.Sim;
            var count=new int[Groups.Length];
            foreach(var p in sim.content.placeList)
                if(sim.world.DistrictOf(p.id)==shownDistrict && (p.type!="home" || p.rentable || p.id==sim.housing.PlayerHome))
                    count[Category(p.type)]++;
            for(int i=0;i<Groups.Length;i++)
            {
                int category=i;
                if(count[i]>0) options.Add(new SheetRow(Groups[i],count[i]+" destinos",()=>Destinations(category,false,0)));
            }
            ui.Sheet.Show("Encontrar destino",sim.travel.DistrictName(shownDistrict),options);
        }

        void Destinations(int category,bool openOnly,int offset)
        {
            var sim=game.Sim;
            bool here=shownDistrict==sim.world.DistrictId;
            var matches=new List<(PlaceDef place,int distance)>();
            foreach(var p in sim.content.placeList)
            {
                if(Category(p.type)!=category || sim.world.DistrictOf(p.id)!=shownDistrict) continue;
                if(p.type=="home" && !p.rentable && p.id!=sim.housing.PlayerHome) continue;
                if(openOnly && !sim.interactions.IsOpen(p.id)) continue;
                matches.Add((p,here?sim.travel.CellsTo(p.id):0));
            }
            matches.Sort((a,b)=>a.distance!=b.distance?a.distance.CompareTo(b.distance):string.CompareOrdinal(a.place.name,b.place.name));
            const int size=12;
            var rows=new List<SheetRow>();
            if(category!=5) rows.Add(new SheetRow(openOnly?"Mostrar todos":"Só abertos agora",
                matches.Count+" resultados",()=>Destinations(category,!openOnly,0)));
            if(offset>0) rows.Add(new SheetRow("Anterior","",()=>Destinations(category,openOnly,offset-size)));
            for(int i=offset;i<Mathf.Min(matches.Count,offset+size);i++)
            {
                var entry=matches[i];
                string id=entry.place.id;
                string info=sim.world.SectorName(entry.place.district);
                if(here) info+=" · ~"+entry.distance+" m";
                if(category!=5) info+=sim.interactions.IsOpen(id)?" · aberto":" · fechado";
                rows.Add(new SheetRow(entry.place.name,info,()=>Go(id)));
            }
            if(matches.Count>offset+size) rows.Add(new SheetRow("Mais destinos","",()=>Destinations(category,openOnly,offset+size)));
            ui.Sheet.Show(Groups[category],sim.travel.DistrictName(shownDistrict),rows,ChooseCategory);
        }

        void Go(string placeId)
        {
            var sim = game.Sim;
            string district = sim.world.DistrictOf(placeId);
            bool sameCity = district == sim.world.DistrictId;
            int cells = sameCity ? sim.travel.CellsTo(placeId) : 0;
            if (district == null || sameCity && cells <= TravelSystem.WalkCells)
            {
                Hide();
                game.Interaction.GoToPlace(placeId);
                return;
            }
            // Far away: explain the ways to get there and let the player choose.
            string name = sim.content.PlaceName(placeId);
            var rows = new List<SheetRow>();
            var own = sim.vehicles.Def(sim.travel.Vehicle);
            int ownMinutes = own == null ? 0 : sameCity ? TravelSystem.VehicleTime(cells, own) : TravelSystem.RoadMinutes(own);
            if (own?.kind == "car")
                rows.Add(new SheetRow("Dirigir · " + own.name, "Troque de faixa e freie para evitar colisões até " + name,
                                      () => { Hide(); game.Interaction.GoByVehicle(placeId, true); }, true, IconId.Forward));
            if (own != null)
                rows.Add(new SheetRow(sameCity ? "Ir " + sim.travel.ModeLabel : "Pegar a estrada " + sim.travel.ModeLabel, own.name + " · " + ownMinutes + " min · direto até " + name,
                                      () => { Hide(); game.Interaction.GoByVehicle(placeId); }, true, IconId.Forward));
            if (sameCity)
            {
                double fare = sim.travel.Fare;
                bool can = sim.PlayerMoney >= fare;
                rows.Add(new SheetRow("Ir de ônibus", can ? "Caminhar até o ponto, viajar (" + GameCalendar.Money(fare) + " · " + TravelSystem.BusTime(cells) + " min) e seguir a pé até " + name
                                                          : "Você não tem dinheiro para a passagem (" + GameCalendar.Money(fare) + ")",
                                      () => { Hide(); game.Interaction.GoByBus(placeId); }, can, IconId.Forward));
                rows.Add(new SheetRow("Ir a pé", "De graça · uns " + TravelSystem.WalkTime(cells) + " min de caminhada", () => { Hide(); game.Interaction.GoToPlace(placeId); }, true, IconId.Forward));
            }
            else
            {
                double coach = sim.travel.CoachFare, flight = sim.travel.FlightFare;
                bool canCoach = sim.PlayerMoney >= coach, canFly = sim.PlayerMoney >= flight;
                rows.Add(new SheetRow("Ir de ônibus de viagem", canCoach ? "Da rodoviária · " + GameCalendar.Money(coach) + " · " + TravelSystem.CoachMinutes + " min de estrada"
                                                                         : "Você não tem dinheiro para a passagem (" + GameCalendar.Money(coach) + ")",
                                      () => { Hide(); game.Interaction.GoByBus(placeId); }, canCoach, IconId.Forward));
                if (sim.travel.Airport != null && sim.travel.PlaceOfType(district, "airport") != null)
                    rows.Add(new SheetRow("Ir de avião", canFly ? "Do aeroporto · " + GameCalendar.Money(flight) + " · " + TravelSystem.FlightMinutes + " min"
                                                                : "Você não tem dinheiro para a passagem (" + GameCalendar.Money(flight) + ")",
                                          () => { Hide(); game.Interaction.GoByPlane(placeId); }, canFly, IconId.Forward));
            }
            rows.Add(new SheetRow("Ficar por aqui", "", () => ui.Sheet.Hide()));
            ui.Sheet.Show(name, sameCity ? "Fica em " + sim.world.SectorName(sim.world.SectorOf(placeId) ?? "") : "Fica em outra cidade: " + sim.travel.DistrictName(district), rows);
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
