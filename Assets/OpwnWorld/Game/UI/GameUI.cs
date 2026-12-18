using System;
using System.Collections;
using System.Collections.Generic;
using OpwnWorld.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Owns the interface: the minimal HUD, the contextual action ring and the full-screen panels opened from the
    /// five shortcuts. It only reads simulation state and forwards the player's choices; it holds no game rules.
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        GameController game;
        AppearanceEditor editor;
        RectTransform safe;
        HudView hud;
        BottomSheet sheet;
        ActionOrbit orbit;
        PageView pages;
        ActionOverlay action;
        EventDialog eventDialog;
        DialogueOverlay dialogue;
        StartScreen start;
        GameOverScreen gameOver;
        PhoneScreen phone;
        AgendaScreen agenda;
        MapScreen map;
        SkipScreen skip;
        DecorOverlay decor;
        bool pickingOption, muteToasts;
        bool characterPageOpen;

        Simulation Sim => game.Sim;

        public RectTransform Safe => safe;
        public BottomSheet Sheet => sheet;
        public PageView Pages => pages;

        /// <summary>True while anything that should pause the exploration clock and block world taps is on screen.</summary>
        public bool ModalOpen =>
            editor.IsOpen || orbit.IsOpen || sheet.IsOpen || pages.IsOpen || eventDialog.IsOpen || dialogue.IsOpen || start.IsOpen || gameOver.IsOpen
            || phone.IsOpen || agenda.IsOpen || map.IsOpen || skip.IsOpen;

        public static GameUI Create(GameController game)
        {
            var canvas = Ui.CreateCanvas("UI", 100);
            canvas.transform.SetParent(game.transform, false);
            var ui = canvas.gameObject.AddComponent<GameUI>();
            ui.game = game;
            ui.Build(canvas);
            return ui;
        }

        void Update()
        {
            if(!Input.GetKeyDown(KeyCode.Escape) || game.Busy || pickingOption ||
                eventDialog.IsOpen || dialogue.IsOpen || start.IsOpen || gameOver.IsOpen) return;
            if(editor.IsOpen) { editor.Close(); return; }
            if(orbit.IsOpen) orbit.Back();
            else if(sheet.IsOpen) sheet.Hide();
            else if(pages.IsOpen) pages.Back();
            else if(map.IsOpen) map.Hide();
            else if(agenda.IsOpen) agenda.Hide();
            else if(phone.IsOpen) phone.Hide();
        }

        void Build(Canvas canvas)
        {
            safe = Ui.SafeRoot(canvas);
            editor = new AppearanceEditor(safe, game);
            hud = HudView.Create(safe, game, this);
            orbit=ActionOrbit.Create(safe,hud.gameObject.AddComponent<CanvasGroup>());
            orbit.Hidden += () => { if (!pickingOption && game.Npcs!=null && !game.Busy) game.Npcs.Engage(null); };
            sheet = BottomSheet.Create(safe);
            sheet.Hidden += () => { if (!pickingOption && game.Npcs != null && !game.Busy) game.Npcs.Engage(null); };
            phone = PhoneScreen.Create(safe, game, this);
            agenda = AgendaScreen.Create(safe, game, this);
            map = MapScreen.Create(safe, game, this);
            skip = SkipScreen.Create(safe, game, this);
            pages = PageView.Create(safe);
            pages.footerBuilder = BuildPageFooter;
            pages.runWorld = option =>
            {
                if(game.Busy || !option.enabled) return;
                CloseForWorld();
                game.RunAction(option);
            };
            pages.Closed += () => { characterPageOpen = false; if (phone.IsOpen) phone.Render(); RefreshHud(); };
            dialogue = DialogueOverlay.Create(safe, game, this);
            decor = DecorOverlay.Create(safe, game.Decor);
            action = ActionOverlay.Create(safe);
            eventDialog = EventDialog.Create(safe, game, this);
            gameOver = GameOverScreen.Create(safe, game, this);
            start = StartScreen.Create(safe, game, this);
            hud.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ session

        public void ShowStart(string saveSummary)
        {
            CloseAll();
            hud.gameObject.SetActive(false);
            start.Show(saveSummary);
        }

        public void OnSessionStarted()
        {
            CloseAll();
            Game.Toast.ClearAll();
            hud.gameObject.SetActive(true);
        }

        void CloseAll()
        {
            editor.Close();
            HideInteraction();
            if (pages.IsOpen) pages.Close();
            eventDialog.Hide();
            dialogue.Hide();
            gameOver.Hide();
            phone.Hide();
            agenda.Hide();
            map.Hide();
            skip.Hide();
            start.Hide();
            action.Hide();
        }

        /// <summary>Closes every panel so the 3D world is in front (used when a mode of the world takes over).</summary>
        public void CloseForWorld()
        {
            editor.Close();
            HideInteraction();
            if (pages.IsOpen) pages.Close();
            phone.Hide();
            agenda.Hide();
            map.Hide();
            skip.Hide();
        }

        /// <summary>The furniture mode replaces the HUD with its own bar while it is on.</summary>
        public void ShowDecor()
        {
            hud.gameObject.SetActive(false);
            decor.Show();
        }

        public void HideDecor()
        {
            decor.Hide();
            if (Sim != null && !Sim.state.meta.gameOver && !start.IsOpen) { hud.gameObject.SetActive(true); RefreshHud(); }
        }

        public void RefreshDecor() { if (decor.IsOpen) decor.Refresh(); }

        public void Stick(bool show, Vector2 point, Vector2 axis) => hud.Stick(show, point, axis);

        public void RefreshHud()
        {
            if (Sim != null && hud.gameObject.activeSelf) hud.Refresh();
        }

        public void Toast(string text)
        {
            if (muteToasts || string.IsNullOrEmpty(text)) return;
            Game.Toast.Show(text, Mathf.Clamp(1.8f + text.Length * 0.035f, 2.2f, 5f));
        }

        /// <summary>Runs code whose log lines are already shown some other way (dialog, summary screen).</summary>
        public void Quietly(Action body)
        {
            bool old = muteToasts;
            muteToasts = true;
            try { body(); } finally { muteToasts = old; }
        }

        // ------------------------------------------------------------------ contextual interaction

        public void ShowContext(Vector3 point,string title,List<SheetRow> rows)
        {
            orbit.Attach(game.Rig.Cam,()=>point);
            orbit.Show(title,"",rows);
        }

        void Anchor(InteractionTarget target)
        {
            var camera=game.Rig.Cam;
            if(target?.kind==TargetKind.Object && target.objectX>=0)
            {
                float x=target.objectX+.5f,z=target.objectZ+.5f;
                foreach(var obj in Sim.world.ObjectsIn(target.placeId))
                    if(obj.x==target.objectX && obj.z==target.objectZ && obj.type==target.objectType)
                    { x=obj.CenterX; z=obj.CenterZ; break; }
                var point=new Vector3(x,(PathMover.Ground?.Invoke(x,z)??0)+.65f,z);
                orbit.Attach(camera,()=>point);
            }
            else
            {
                var actor=target?.kind==TargetKind.Npc ? game.Npcs.AvatarOf(target.npcId) : null;
                orbit.Attach(camera,()=> (actor!=null ? actor.position : game.Player.transform.position)+Vector3.up*.85f);
            }
        }

        public void ShowInteraction(InteractionTarget target,List<InteractionOption> options,InteractionTarget source=null)
        {
            Anchor(source ?? target);
            ShowOptions(Sim.interactions.Title(target),Sim.interactions.Subtitle(target),options,null,target);
        }

        static bool CanQueue(InteractionOption option) =>
            option.enabled && option.execute!=null && option.id.StartsWith("act:");

        static bool HasActivity(InteractionOption option) => CanQueue(option) ||
            (option.enabled && option.id.StartsWith("cat:") && option.children?.Invoke()?.Exists(CanQueue)==true);

        List<InteractionOption> Activities(InteractionTarget target)
        {
            var list = new List<InteractionOption>();
            foreach (var o in Sim.interactions.GetOptions(target))
            {
                if (CanQueue(o)) list.Add(o);
                else if (o.id.StartsWith("cat:") && o.enabled && o.children != null)
                    foreach (var child in o.children() ?? new List<InteractionOption>())
                        if (CanQueue(child)) list.Add(child);
            }
            return list;
        }

        void Plan(InteractionTarget target, List<InteractionOption> plan, Action back)
        {
            var rows = new List<SheetRow>();
            if (plan.Count > 0)
            {
                rows.Add(new SheetRow("Começar sequência", "Você pode cancelar as próximas atividades", () =>
                {
                    HideInteraction();
                    RunNext(target, plan, Sim.world.DistrictId, game.Player.CurrentPlaceId);
                }, true, IconId.Forward));
                for (int i = 0; i < plan.Count; i++)
                {
                    int at = i;
                    rows.Add(new SheetRow((i+1) + ". " + plan[i].label, "Remover", () =>
                    { plan.RemoveAt(at); Plan(target, plan, back); }, true, IconId.Close));
                }
            }
            if (plan.Count < 6)
                foreach (var choice in Activities(target))
                    rows.Add(new SheetRow("+ " + choice.label, choice.detail, () =>
                    { plan.Add(choice); Plan(target, plan, back); }, choice.enabled));
            orbit.Show("Sequência  ·  " + plan.Count + "/6", Sim.interactions.Title(target), rows, back);
        }

        void RunNext(InteractionTarget target, List<InteractionOption> plan, string district, string place)
        {
            if (plan.Count == 0) return;
            if (game.InputBlocked || Sim.events.HasPending || Sim.world.DistrictId != district ||
                game.Player.CurrentPlaceId != place || Sim.Player.needs.energy <= 1.5f)
            { Toast("Sequência interrompida."); return; }
            // Re-resolve against live state after every step. Never replay the original callback.
            var next = Activities(target).Find(o => o.id == plan[0].id);
            if (next == null || !next.enabled || next.execute == null)
            { Toast("Atividade indisponível agora: " + plan[0].label); return; }
            plan.RemoveAt(0);
            game.RunAction(next, target, result =>
            {
                if (result.success) RunNext(target, plan, district, place);
                else plan.Clear();
            });
            if (plan.Count > 0) action.AllowCancel(plan.Count, plan.Clear);
        }

        void ShowOptions(string title, string subtitle, List<InteractionOption> options, Action back, InteractionTarget source)
        {
            var rows = new List<SheetRow>();
            options=options.FindAll(o=>o!=null && o.Available);
            if(options.Exists(o=>o.id.StartsWith("farm_")) && !options.Exists(o=>o.id=="farm_join"))
            {
                string section=source?.objectType=="farm_plot"?source.objectOwner:"";
                FarmSections(title,subtitle,options,back,source,section);
                return;
            }
            foreach (var o in options)
            {
                var option = o;
                rows.Add(new SheetRow(o.label, o.detail, () => Pick(option, title, subtitle, options, back, source), o.enabled));
            }
            if(back==null && options.Exists(HasActivity))
                rows.Add(new SheetRow("Sequência","Combine até seis atividades",()=>
                    Plan(source,new List<InteractionOption>(),()=>ShowInteraction(source,options)),true,IconId.Agenda));
            if(rows.Count==0)
            {
                if(back!=null) back();
                else { HideInteraction(); game.Npcs?.Engage(null); Toast("Nada disponível aqui agora."); }
                return;
            }
            orbit.Show(title, subtitle, rows, back);
        }

        void FarmSections(string title,string subtitle,List<InteractionOption> options,Action back,InteractionTarget source,string selected)
        {
            var rows=new List<SheetRow>();
            options=options.FindAll(o=>o!=null && o.Available);
            Anchor(source);
            void Home()=>FarmSections(title,subtitle,options,back,source,"");
            if(selected!="" && options.Exists(o=>o.section==selected))
            {
                foreach(var entry in options)
                    if(entry.section==selected)
                        rows.Add(new SheetRow(entry.label,entry.detail,()=>Pick(entry,selected,title,options,Home,source),entry.enabled));
                orbit.Show(selected,title,rows,Home);
                return;
            }

            foreach(string section in new[]{"Lavoura","Máquinas","Equipe","Talhão oeste","Talhão leste","Pomar","Aves e ovelhas","Criação","Leiteria","Armazém e produção","Feira do sábado","Mercado e fretes"})
            {
                var first=options.Find(o=>o.section==section);
                if(first==null) continue;
                string note=first.label;
                if(section=="Mercado e fretes")
                {
                    int sales=options.FindAll(o=>o.id.StartsWith("farm_sell_")).Count;
                    note=sales==0?"Cotações e entregas":sales+" opções de despacho";
                }
                rows.Add(new SheetRow(section,note,()=>FarmSections(title,subtitle,options,back,source,section)));
            }
            orbit.Show(title,subtitle,rows,back);
        }

        void Pick(InteractionOption option, string title, string subtitle, List<InteractionOption> siblings, Action back, InteractionTarget source)
        {
            if (!option.enabled) return;
            if (option.children != null)
            {
                var childSource = option.id.StartsWith("npc:")
                    ? InteractionTarget.Npc(option.id.Substring(4), source?.placeId ?? "") : source;
                var kids = option.children() ?? new List<InteractionOption>();
                ShowOptions(option.label, title, kids, () => ShowOptions(title, subtitle, siblings, back, source), childSource);
                return;
            }
            if (option.execute == null && option.page == null) return;
            pickingOption = true;
            HideInteraction();
            pickingOption = false;
            // An option with a screen of its own (the computer at home) opens it like a page of the phone.
            if (option.page != null) { var screen = option.page(); if (screen != null) { OpenPage(screen); return; } }
            if (option.execute == null) return;
            if (option.instant)
            {
                var done = option.execute();
                if (done != null && !string.IsNullOrEmpty(done.message)) Toast(done.message);
                return;
            }
            // A conversation opens its own overlay; when it cannot (nothing to say, far away) the option runs as a quick action.
            if (option.dialogueNpcId != "" && dialogue.Open(option.dialogueNpcId)) return;
            if(option.id.StartsWith("farm_") && source!=null)
            {
                game.RunAction(option,source,result=>{
                    if(game.InputBlocked || Sim.events.HasPending) return;
                    var live=Sim.interactions.GetOptions(source);
                    var farm=live.Find(o=>o.id=="farm");
                    if(farm?.children==null) return;
                    var fresh=farm.children();
                    if(!fresh.Exists(o=>o.id.StartsWith("farm_"))) return;
                    FarmSections(farm.label,Sim.interactions.Title(source),fresh,()=>ShowInteraction(source,live),source,
                        option.id=="farm_join"?"Lavoura":option.section);
                });
                return;
            }
            game.RunAction(option, source);
        }

        public void HideInteraction() { orbit.Hide(); sheet.Hide(); }

        // ------------------------------------------------------------------ actions

        public void ShowActionProgress(string verb, long clock) => action.Show(verb, clock);
        public IEnumerator PlayClockJump(long before, long after, ActionResult result) => action.Play(before, after, result);
        public void HideActionProgress() => action.Hide();

        // ------------------------------------------------------------------ events and endings

        public void ShowEventIfPending()
        {
            if (Sim == null || eventDialog.IsOpen || dialogue.IsOpen || start.IsOpen || skip.IsOpen || !Sim.events.HasPending) return;
            var view = Sim.events.GetPending();
            if (view == null) return;
            HideInteraction();
            eventDialog.Show(view);
        }

        public void ShowGameOver()
        {
            if (gameOver.IsOpen) return;
            CloseAll();
            hud.gameObject.SetActive(false);
            gameOver.Show();
        }

        // ------------------------------------------------------------------ the five shortcuts

        public void OpenCharacter()
        {
            if (Sim == null || game.Busy) return;
            HideInteraction();
            var page = CharacterPages.Build(Sim);
            if (page.rebuild == null) page.rebuild = () => CharacterPages.Build(Sim);
            characterPageOpen = true;
            pages.transform.SetParent(phone.IsOpen ? phone.AppHost : safe, false);
            Ui.Stretch((RectTransform)pages.transform);
            pages.Open(page);
        }

        public void OpenPhone() { if (Sim != null && !game.Busy) { HideInteraction(); phone.Show(); } }
        public void OpenMap() { if (Sim != null && !game.Busy) { HideInteraction(); map.Show(); } }
        public void OpenAgenda() { if (Sim != null && !game.Busy) { HideInteraction(); agenda.Show(); } }
        public void OpenSkip() { if (Sim != null && !game.Busy) { HideInteraction(); skip.Show(); } }

        /// <summary>Opens a data page (phone app, sub-menu) on top of whatever is showing.</summary>
        public void OpenPage(UiPage page) => OpenPage(page,0,null);

        public void OpenPage(UiPage page,float offset,Action<float> remember)
        {
            if (page == null) return;
            characterPageOpen = false;
            pages.transform.SetParent(phone.IsOpen ? phone.AppHost : safe, false);
            Ui.Stretch((RectTransform)pages.transform);
            pages.Open(page,offset,remember);
        }

        void BuildPageFooter(RectTransform footer)
        {
            if (!characterPageOpen || pages.Depth != 1) return;
            var atmosphere = Atmosphere.Active;
            var controls = Ui.HStack(footer, Theme.Gap);
            Text quality=null;
            string GraphicsLabel()=>QualityManager.Chosen?GraphicsQuality.Label(GraphicsQuality.Tier):"Auto";
            quality=Ui.Button(controls,GraphicsLabel(),()=>{
                if(QualityManager.Instance==null) return;
                QualityTier? next=!QualityManager.Chosen?QualityTier.Low:
                    GraphicsQuality.Tier==QualityTier.High?(QualityTier?)null:GraphicsQuality.Tier+1;
                QualityManager.Instance.Choose(next);
                quality.text=GraphicsLabel();
                Toast("Gráficos • "+GraphicsQuality.Label(GraphicsQuality.Tier)+(QualityManager.Chosen?"":" (automático)"));
            },false,86).GetComponentInChildren<Text>();
            Text tips=null;
            string Label()=>Sim.state.meta.tipsOff?"Sem dicas":"Dicas";
            tips=Ui.Button(controls,Label(),()=>{
                Sim.state.meta.tipsOff=!Sim.state.meta.tipsOff;
                tips.text=Label();
            },false,86).GetComponentInChildren<Text>();
            Text weather = null, sound = null;
            weather = Ui.Button(controls, atmosphere.WeatherLabel, () =>
            {
                atmosphere.Cycle();
                weather.text = atmosphere.WeatherLabel;
            }, false, 86).GetComponentInChildren<Text>();
            sound = Ui.Button(controls, atmosphere.SoundLabel, () =>
            {
                atmosphere.Toggle();
                sound.text = atmosphere.SoundLabel;
            }, false, 86).GetComponentInChildren<Text>();
            var row = Ui.HStack(footer, Theme.Gap);
            Ui.Button(row, "Aparência", () => { CloseForWorld(); editor.Open(); }, true, 96f);
            Ui.Button(row, "Salvar jogo", () => { if(game.Save()) Toast("Jogo salvo."); }, true, 96f);
            Ui.Button(row, "Menu inicial", () =>
            {
                if(!game.Save()) return;
                ShowStart(SaveSerializer.ReadSummary(game.Storage,game.ActiveSlot));
            }, false, 96f);
        }
    }

    /// <summary>Shared chrome for the full-screen panels: opaque background, title, close button and a body area.</summary>
    public class ScreenFrame
    {
        public RectTransform root, body;
        public Text title, subtitle;

        public static ScreenFrame Create(Transform parent, string name, string titleText, Action onClose)
        {
            var f = new ScreenFrame();
            f.root = Ui.Host(name, parent, out var safe, out float bleed);
            var bg = Ui.Panel(safe, Theme.Panel, 0, "Background");
            Ui.Stretch(bg.rectTransform, -bleed, -bleed, -bleed, -bleed);

            var header = Ui.AnchorTop(Ui.Rect("Header", safe), Theme.HeaderHeight);
            var texts = Ui.VStack(header, 2f, 0, 0, TextAnchor.MiddleLeft);
            Ui.Stretch(texts, Theme.Pad, 0f, 14f + Theme.IconButtonSize + 8f, 0f);
            f.title = Ui.Label(texts, titleText, Theme.FontTitle, Theme.Ink, TextAnchor.MiddleLeft, true);
            Ui.Size(f.title, -1f, 58f);
            f.subtitle = Ui.Label(texts, "", Theme.FontSmall, Theme.InkSoft);
            Ui.Size(f.subtitle, -1f, 36f);
            f.subtitle.gameObject.SetActive(false);
            if (onClose != null)
            {
                var close = Ui.IconButton(header, IconId.Close, onClose, Theme.IconButtonSize, Theme.InkSoft);
                Ui.Place((RectTransform)close.transform, new Vector2(1f, 0.5f), new Vector2(-14f, 0f),
                         new Vector2(Theme.IconButtonSize, Theme.IconButtonSize));
            }
            var line = Ui.Line(header);
            var le = line.GetComponent<LayoutElement>();
            if (le != null) le.ignoreLayout = true;
            Ui.AnchorBottom(line.rectTransform, 2f);

            f.body = Ui.Stretch(Ui.Rect("Body", safe), 0f, 0f, 0f, Theme.HeaderHeight);
            f.root.gameObject.SetActive(false);
            return f;
        }

        public bool IsOpen { get; private set; }

        public void SetSubtitle(string text)
        {
            subtitle.text = text ?? "";
            subtitle.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        public void Show()
        {
            IsOpen = true;
            MenuMotion.Show(root);
            root.SetAsLastSibling();
        }

        public void Hide() { IsOpen = false; MenuMotion.Hide(root); }
    }
}
