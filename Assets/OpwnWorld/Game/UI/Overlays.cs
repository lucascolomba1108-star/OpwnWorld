using System;
using System.Collections;
using System.Collections.Generic;
using OpwnWorld.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace OpwnWorld.Game
{
    /// <summary>
    /// The short "doing it" moment of an action: what the character is doing, the clock running forward to the new
    /// time and, at the end, what changed. Real time is never scaled; only the displayed calendar jumps.
    /// </summary>
    public class ActionOverlay : MonoBehaviour
    {
        RectTransform root;
        Text verbLabel, clockLabel, resultLabel;
        RectTransform stack;
        const float CardHeight = 300f, CardMaxHeight = 720f, CardBottom = 200f;
        Image card;
        Button cancel;

        public void AllowCancel(int count, Action clear)
        {
            if (cancel == null)
            {
                cancel = Ui.Button(root, "", () => { }, false, 110);
                Ui.AnchorBottom((RectTransform)cancel.transform, 110, 60, 60, 52);
            }
            cancel.onClick.RemoveAllListeners();
            cancel.onClick.AddListener(() => { clear(); cancel.gameObject.SetActive(false); });
            cancel.gameObject.SetActive(true);
            cancel.GetComponentInChildren<Text>().text = "Cancelar próximas atividades (" + count + ")";
        }

        public static ActionOverlay Create(RectTransform safe)
        {
            var root = Ui.Stretch(Ui.Rect("ActionOverlay", safe));
            var view = root.gameObject.AddComponent<ActionOverlay>();
            view.root = root;

            // Invisible layer: keeps buttons underneath from being pressed while the action plays.
            var block = root.gameObject.AddComponent<Image>();
            block.color = Theme.Clear;

            view.card = Ui.Panel(root, Theme.WithAlpha(Theme.Panel, 0.97f), Theme.RadiusLarge, "Card");
            Ui.AnchorBottom(view.card.rectTransform, CardHeight, 48f, 48f, CardBottom);
            var stack = Ui.VStack(view.card.transform, 8f, Theme.Pad, Theme.Pad, TextAnchor.MiddleCenter);
            Ui.Stretch(stack);
            view.stack = stack;
            view.verbLabel = Ui.Label(stack, "", Theme.FontHeading, Theme.Ink, TextAnchor.MiddleCenter, true);
            view.clockLabel = Ui.Label(stack, "", Theme.FontBody, Theme.Accent, TextAnchor.MiddleCenter, true);
            view.resultLabel = Ui.Label(stack, "", Theme.FontSmall, Theme.InkSoft, TextAnchor.MiddleCenter);
            root.gameObject.SetActive(false);
            return view;
        }

        static string Clock(long minute) => GameCalendar.FormatDate(minute) + "  ·  " + GameCalendar.FormatTime(minute);

        public void Show(string verb, long clock)
        {
            if (cancel != null) cancel.gameObject.SetActive(false);
            MenuMotion.Show(root);
            root.SetAsLastSibling();
            verbLabel.text = string.IsNullOrEmpty(verb) ? "..." : verb + "...";
            verbLabel.color = Theme.Ink;
            clockLabel.text = Clock(clock);
            resultLabel.text = "";
            FitCard();
        }

        /// <summary>The card grows upwards when the result text needs more than the usual height.</summary>
        void FitCard()
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(stack);
            float height = Mathf.Clamp(LayoutUtility.GetPreferredHeight(stack), CardHeight, CardMaxHeight);
            var rt = card.rectTransform;
            rt.offsetMax = new Vector2(rt.offsetMax.x, CardBottom + height);
        }

        public IEnumerator Play(long before, long after, ActionResult result)
        {
            if (!root.gameObject.activeSelf) Show("", before);
            if (after - before > 5)
            {
                float duration = Mathf.Clamp(0.5f + (after - before) / 900f, 0.5f, 1.3f);
                for (float t = 0f; t < duration; t += Time.unscaledDeltaTime * Mathf.Max(1f, Time.timeScale))
                {
                    float k = Mathf.SmoothStep(0f, 1f, t / duration);
                    clockLabel.text = Clock(before + (long)((after - before) * k));
                    yield return null;
                }
            }
            clockLabel.text = Clock(after);

            if (result == null) yield break;
            var lines = new List<string>();
            if (!string.IsNullOrEmpty(result.message)) lines.Add(result.message);
            if (result.deltas != null && result.deltas.Count > 0) lines.Add(string.Join("   ", result.deltas.ToArray()));
            if (lines.Count == 0) yield break;

            verbLabel.text = result.success ? "Pronto" : "Não deu certo";
            verbLabel.color = result.success ? Theme.Good : Theme.Danger;
            resultLabel.text = string.Join("\n", lines.ToArray());
            FitCard();
            float hold = Mathf.Clamp(1.2f + resultLabel.text.Length * 0.02f, 1.4f, 4f);
            for (float t = 0f; t < hold; t += Time.unscaledDeltaTime * Mathf.Max(1f, Time.timeScale))
            {
                // A tap skips the wait once the text has had a moment to register.
                if (t > 0.35f && (Input.GetMouseButtonDown(0) || (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began))) break;
                yield return null;
            }
        }

        public void Hide() => root.gameObject.SetActive(false);
    }

    /// <summary>A life or work event that asks for a decision. Blocks everything else until answered.</summary>
    public class EventDialog : MonoBehaviour
    {
        GameController game;
        GameUI ui;
        RectTransform root, content;

        public bool IsOpen => root.gameObject.activeSelf;

        public static EventDialog Create(RectTransform safe, GameController game, GameUI ui)
        {
            var root = Ui.Stretch(Ui.Rect("EventDialog", safe));
            var view = root.gameObject.AddComponent<EventDialog>();
            view.game = game;
            view.ui = ui;
            view.root = root;
            var dim = Ui.Backdrop(root, null, Theme.Dim);
            Ui.Stretch((RectTransform)dim.transform, -Ui.Bleed, -Ui.Bleed, -Ui.Bleed, -Ui.Bleed);

            var card = Ui.Panel(root, Theme.Panel, Theme.RadiusLarge, "Card");
            var rt = card.rectTransform;
            Ui.Stretch(rt,48,0,48,0);
            rt.anchorMin=new Vector2(0,.08f);
            rt.anchorMax=new Vector2(1,.92f);
            view.content=Ui.ScrollList(rt,out view.scroll);
            root.gameObject.SetActive(false);
            return view;
        }

        EventStage stage;
        ScrollRect scroll;

        void ResetCard()
        {
            Ui.Clear(content);
            scroll.StopMovement();
            content.anchoredPosition=Vector2.zero;
        }

        public void Show(EventView ev)
        {
            MenuMotion.Show(root);
            root.SetAsLastSibling();
            ResetCard();
            stage?.End();
            stage=new EventStage(game.Sim,content);
            Ui.Label(content, ev.title, Theme.FontHeading, Theme.Ink, TextAnchor.MiddleLeft, true);
            Ui.Label(content, ev.text, Theme.FontBody, Theme.InkSoft);
            Ui.Spacer(content, 0f, 8f);
            for (int i = 0; i < ev.choices.Count; i++)
            {
                int index = i;
                var choice = ev.choices[i];
                var b = Ui.Button(content, choice.label, () => Choose(ev.title, index), i == 0 && choice.enabled, 108f);
                if (!choice.enabled)
                {
                    b.interactable = false;
                    var label = b.GetComponentInChildren<Text>();
                    if (label != null) label.color = Theme.InkMuted;
                }
            }
        }

        void Choose(string title, int index)
        {
            string result = "";
            ui.Quietly(() => result = game.Sim.events.Resolve(index));
            if (string.IsNullOrEmpty(result)) { Close(); return; }
            ResetCard();
            stage?.Reply(content);
            Ui.Label(content, title, Theme.FontHeading, Theme.Ink, TextAnchor.MiddleLeft, true);
            Ui.Label(content, result, Theme.FontBody, Theme.InkSoft);
            Ui.Spacer(content, 0f, 8f);
            Ui.Button(content, "Continuar", Close, true, 108f);
        }

        void Close()
        {
            Hide();
            game.AfterTimeChanged(false);
        }

        public void Hide()
        {
            Release();
            root.gameObject.SetActive(false);
        }

        void Release()
        {
            stage?.End();
            stage=null;
        }

        void OnDestroy() => Release();
    }

    /// <summary>First screen: continue the saved life or start a new one.</summary>
    public class StartScreen : MonoBehaviour
    {
        GameController game;
        GameUI ui;
        RectTransform root, content;
        string saveSummary;
        string firstName = "";
        Gender gender = Gender.Male;
        bool confirmOverwrite;
        System.Random random = new System.Random();

        public bool IsOpen => root.gameObject.activeSelf;

        public static StartScreen Create(RectTransform safe, GameController game, GameUI ui)
        {
            var root = Ui.Stretch(Ui.Rect("StartScreen", safe));
            var view = root.gameObject.AddComponent<StartScreen>();
            view.game = game;
            view.ui = ui;
            view.root = root;
            var bg = Ui.Panel(root, Theme.Panel, 0, "Background");
            Ui.Stretch(bg.rectTransform, -Ui.Bleed, -Ui.Bleed, -Ui.Bleed, -Ui.Bleed);
            view.content=Ui.ScrollList(root,Theme.Gap,64,80);
            root.gameObject.SetActive(false);
            return view;
        }

        bool offerRecovery;
        string selected;
        void SelectSlot(string slot)
        {
            selected=slot;
            offerRecovery=false;
            confirmOverwrite=false;
            saveSummary=SaveSerializer.ReadSummary(game.Storage,slot);
            if(string.IsNullOrEmpty(saveSummary) && game.Storage.Exists(slot))
                saveSummary="Arquivo indisponível. Iniciar outra vida substituirá este arquivo.";
            Render();
        }

        public void Show(string summary)
        {
            selected=game.ActiveSlot;
            offerRecovery=false;
            saveSummary=summary ?? SaveSerializer.ReadSummary(game.Storage,selected);
            if(string.IsNullOrEmpty(saveSummary) && game.Storage.Exists(selected))
                saveSummary="Arquivo indisponível. Iniciar outra vida substituirá este arquivo.";
            confirmOverwrite = false;
            if (firstName == "") RollName();
            MenuMotion.Show(root);
            root.SetAsLastSibling();
            Render();
        }

        public void Hide() => root.gameObject.SetActive(false);

        void RollName()
        {
            var pop = game.Content.population;
            var names = gender == Gender.Female ? pop.femaleNames : pop.maleNames;
            if (names == null || names.Count == 0) { firstName = gender == Gender.Female ? "Ana" : "Alex"; return; }
            string pick = firstName;
            for (int i = 0; i < 6 && pick == firstName; i++) pick = names[random.Next(names.Count)];
            firstName = pick;
        }

        void Render()
        {
            Ui.Clear(content);
            Ui.Label(content, "OpwnWorld", 84, Theme.Accent, TextAnchor.MiddleCenter, true);
            Ui.Label(content, "Uma vida inteira para viver.", Theme.FontBody, Theme.InkSoft, TextAnchor.MiddleCenter);
            Ui.Spacer(content, 0f, 40f);

            var slots=Ui.HStack(content,Theme.Gap);
            for(int n=1;n<=3;n++)
            {
                string key="save"+n;
                Ui.Button(slots,"Vida "+n+(game.Storage.Exists(key)?"  •":""),()=>SelectSlot(key),selected==key,96f);
            }
            if (!string.IsNullOrEmpty(saveSummary))
            {
                Ui.Label(content, saveSummary, Theme.FontSmall, Theme.InkSoft, TextAnchor.MiddleCenter);
                Ui.Button(content, "Continuar", () =>
                {
                    // The save stays where it is: starting a new life still asks before overwriting it.
                    if(game.ContinueGame(selected)) return;
                    offerRecovery=game.Storage.HasPrevious(selected);
                    if(offerRecovery) Render();
                    ui.Toast("Não foi possível abrir o jogo salvo.");
                }, true, 116f);
                if(offerRecovery)
                {
                    Ui.Label(content,"Ao recuperar, o próximo salvamento substituirá o arquivo atual.",Theme.FontSmall,Theme.InkSoft);
                    Ui.Button(content,"Recuperar gravação anterior",()=>{
                        if(!game.ContinueGame(selected,true)) ui.Toast("Não foi possível abrir a cópia anterior.");
                    },false,108f);
                }
                Ui.Spacer(content, 0f, 28f);
                Ui.Line(content);
                Ui.Spacer(content, 0f, 12f);
            }

            Ui.Label(content, "Nova vida", Theme.FontHeading, Theme.Ink, TextAnchor.MiddleCenter, true);
            Ui.Label(content, "Você nasce numa família humilde e começa aos 6 anos, no primeiro dia de aula.",
                     Theme.FontSmall, Theme.InkSoft, TextAnchor.MiddleCenter);
            Ui.Spacer(content, 0f, 8f);

            var genderRow = Ui.HStack(content, Theme.Gap);
            Ui.Button(genderRow, "Menino", () => SetGender(Gender.Male), gender == Gender.Male, 96f);
            Ui.Button(genderRow, "Menina", () => SetGender(Gender.Female), gender == Gender.Female, 96f);

            var nameRow = Ui.HStack(content, Theme.Gap);
            var nameBox = Ui.Panel(nameRow, Theme.White, Theme.Radius, "Name");
            Ui.Outline(nameBox.transform, Theme.Line);
            Ui.Size(nameBox, -1f, 96f, 1f);
            var nameLabel = Ui.Label(nameBox.transform, firstName, Theme.FontBody, Theme.Ink, TextAnchor.MiddleCenter, true);
            Ui.Stretch(nameLabel.rectTransform);
            var roll = Ui.Button(nameRow, "Outro nome", () => { RollName(); Render(); }, false, 96f);
            Ui.Size(roll, 330f, 96f, 0f);

            Ui.Spacer(content, 0f, 8f);
            bool hasSave = !string.IsNullOrEmpty(saveSummary);
            string label = hasSave && confirmOverwrite ? "Confirmar: apagar a vida salva" : "Começar";
            Ui.Button(content, label, Begin, !hasSave || confirmOverwrite, 116f);
            if (hasSave)
                Ui.Label(content, "Começar uma nova vida substitui a que está salva.", Theme.FontTiny, Theme.InkMuted, TextAnchor.MiddleCenter);
        }

        void SetGender(Gender g)
        {
            if (gender == g) return;
            gender = g;
            RollName();
            Render();
        }

        void Begin()
        {
            if (!string.IsNullOrEmpty(saveSummary) && !confirmOverwrite)
            {
                confirmOverwrite = true;
                Render();
                return;
            }
            var options = new NewGameOptions { seed = DateTime.Now.Ticks & 0x7FFFFFFF, firstName = firstName, gender = gender };
            firstName = "";
            game.NewGame(options,selected);
        }
    }

    /// <summary>End of a life: a short retrospective and the way back to the start screen.</summary>
    public class GameOverScreen : MonoBehaviour
    {
        GameController game;
        GameUI ui;
        RectTransform root, content;

        public bool IsOpen => root.gameObject.activeSelf;

        public static GameOverScreen Create(RectTransform safe, GameController game, GameUI ui)
        {
            var root = Ui.Stretch(Ui.Rect("GameOver", safe));
            var view = root.gameObject.AddComponent<GameOverScreen>();
            view.game = game;
            view.ui = ui;
            view.root = root;
            var bg = Ui.Panel(root, Theme.Panel, 0, "Background");
            Ui.Stretch(bg.rectTransform, -Ui.Bleed, -Ui.Bleed, -Ui.Bleed, -Ui.Bleed);
            var body = Ui.Stretch(Ui.Rect("Body", root), 0f, 0f, 0f, 0f);
            view.content = Ui.ScrollList(body, Theme.Gap, 64, 120);
            root.gameObject.SetActive(false);
            return view;
        }

        public void Hide() => root.gameObject.SetActive(false);

        public void Show()
        {
            var sim = game.Sim;
            var p = sim.Player;
            MenuMotion.Show(root);
            root.SetAsLastSibling();
            Ui.Clear(content);
            Ui.Label(content, p.FullName, Theme.FontTitle, Theme.Ink, TextAnchor.MiddleCenter, true);
            Ui.Label(content, GameCalendar.YearOf(p.birthDay) + " – " + GameCalendar.YearOf(sim.Today) + "  ·  " + sim.PlayerAge + " anos",
                     Theme.FontBody, Theme.InkSoft, TextAnchor.MiddleCenter);
            if (!string.IsNullOrEmpty(sim.state.meta.causeOfDeath))
                Ui.Label(content, sim.state.meta.causeOfDeath, Theme.FontBody, Theme.InkSoft, TextAnchor.MiddleCenter);
            Ui.Spacer(content, 0f, 16f);
            Ui.Label(content, "Patrimônio deixado: " + GameCalendar.Money(sim.economy.NetWorth(p)), Theme.FontBody, Theme.Ink, TextAnchor.MiddleCenter, true);
            Ui.Label(content, sim.education.Describe(p) + "  ·  " + sim.career.Title(p), Theme.FontSmall, Theme.InkSoft, TextAnchor.MiddleCenter);
            Ui.Spacer(content, 0f, 16f);
            Ui.Label(content, "Momentos de uma vida", Theme.FontHeading, Theme.Ink, TextAnchor.MiddleLeft, true);
            var log = sim.state.log;
            int shown = 0;
            for (int i = log.Count - 1; i >= 0 && shown < 14; i--)
            {
                if (!log[i].important) continue;
                Ui.Label(content, GameCalendar.FormatDay(GameCalendar.DayIndex(log[i].minute)) + " — " + log[i].text, Theme.FontSmall, Theme.InkSoft);
                shown++;
            }
            // The family goes on: a descendant can take the story from here, in the same city.
            var heirs = sim.kin.Successors();
            if (heirs.Count > 0)
            {
                Ui.Spacer(content, 0f, 16f);
                Ui.Label(content, "Continuar a história da família", Theme.FontHeading, Theme.Ink, TextAnchor.MiddleLeft, true);
                foreach (var s in heirs)
                {
                    var heir = s;
                    var b = Ui.Button(content, heir.relation + ": " + heir.who.FullName + "\n" + (heir.possible ? heir.detail : heir.reason),
                                      () => { if (game.ContinueAs(heir.who.id)) Hide(); }, false, 116f);
                    if (!heir.possible)
                    {
                        b.interactable = false;
                        var label = b.GetComponentInChildren<Text>();
                        if (label != null) label.color = Theme.InkMuted;
                    }
                }
            }
            Ui.Spacer(content, 0f, 24f);
            Ui.Button(content, "Viver outra vida", () => ui.ShowStart(null), heirs.Count == 0, 116f);
        }
    }
}
