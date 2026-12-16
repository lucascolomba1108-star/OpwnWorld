using System;
using OpwnWorld.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace OpwnWorld.Game
{
    // A detached draft keeps preview changes out of autosaves.
    public sealed class AppearanceEditor
    {
        readonly GameController game;
        readonly ScreenFrame frame;
        readonly RectTransform tabs, list;
        readonly RawImage portrait;
        readonly ScrollRect scroll;
        GameObject studio;
        CharacterModel model;
        Camera camera;
        RenderTexture target;
        Appearance draft;
        int section;
        bool closeUp;
        public bool IsOpen => frame.IsOpen;

        public AppearanceEditor(RectTransform parent, GameController controller)
        {
            game = controller;
            frame = ScreenFrame.Create(parent, "Appearance", "Meu estilo", Close);
            var stage = Ui.Stretch(Ui.Rect("Portrait", frame.body));
            stage.anchorMin = new Vector2(0, .56f);
            Ui.Stretch(Ui.Panel(stage, new Color(.80f,.86f,.85f), 0).rectTransform);
            portrait = Ui.Rect("Model", stage).gameObject.AddComponent<RawImage>();
            Ui.Stretch(portrait.rectTransform);
            portrait.raycastTarget = false;
            var fit = portrait.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = .8f;
            TurnButton(stage, 0, "‹", -45);
            TurnButton(stage, 1, "›", 45);
            var controls = Ui.Stretch(Ui.Rect("Controls", frame.body));
            controls.anchorMax = new Vector2(1, .56f);
            tabs = Ui.AnchorTop(Ui.HStack(controls, 8), 88);
            list = Ui.ScrollList(Ui.Stretch(Ui.Rect("Options", controls), 0, 118, 0, 96), out scroll);
            var footer = Ui.AnchorBottom(Ui.HStack(controls, 12, 18), 112);
            Ui.Button(footer, "Cancelar", Close, false);
            Ui.Button(footer, "Aplicar", Save);
        }

        void TurnButton(RectTransform parent, int side, string label, int degrees)
        {
            var button = Ui.Button(parent, label, () => { if (model != null) model.transform.Rotate(0, degrees, 0); }, false);
            Ui.Place((RectTransform)button.transform, new Vector2(side, .5f), new Vector2(side == 0 ? 24 : -24, 0), new Vector2(104,104));
        }

        public void Open()
        {
            if (IsOpen) return;
            var p = game.Sim.Player;
            draft = p.appearance.Copy();
            draft.identity = CharacterSpec.Hash(draft, p.gender);
            studio = new GameObject("Portrait studio");
            studio.transform.position = Vector3.up * 3000;
            model = CharacterModel.Create(studio.transform, draft, p.gender, game.Sim.PlayerAge);
            model.faceCameraWhenIdle = false;
            model.SetMood(p.needs.happiness / 100f);
            model.transform.localRotation = Quaternion.Euler(0, -45, 0);
            foreach (var c in model.GetComponentsInChildren<Collider>()) c.enabled = false;
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 30;
            camera = new GameObject("Portrait camera").AddComponent<Camera>();
            camera.transform.SetParent(studio.transform, false);
            camera.orthographic = true;
            camera.farClipPlane = 8;
            camera.cullingMask = 1 << 30;
            var key = new GameObject("Portrait light").AddComponent<Light>();
            key.transform.SetParent(studio.transform, false);
            key.transform.localPosition = new Vector3(.9f, 2.1f, -1.6f);
            key.type = LightType.Point;
            key.intensity = 1.6f;
            key.range = 5;
            key.cullingMask = camera.cullingMask;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.80f,.86f,.85f);
            target = new RenderTexture(416,520,16);
            portrait.texture = camera.targetTexture = target;
            frame.SetSubtitle(CharacterSpec.ColdWeather ? "O frio adapta o traje para o inverno." : "Use as setas laterais para girar.");
            frame.Show();
            Select(0);
        }

        void Focus()
        {
            float h = model.Height;
            camera.orthographicSize = h * (closeUp ? .23f : .62f);
            camera.transform.localPosition = new Vector3(0, h * (closeUp ? .87f : .51f), -4);
        }

        void Select(int index)
        {
            section = index;
            closeUp = index < 2;
            Focus();
            Ui.Clear(tabs);
            Ui.Clear(list);
            string[] names = { "Rosto", "Cabelo", "Corpo", "Roupa", "Extras" };
            for (int i = 0; i < names.Length; i++)
            {
                int n = i;
                var button = Ui.Button(tabs, names[i], () => Select(n), n == section, 84);
                button.GetComponentInChildren<Text>().fontSize = 30;
            }
            const string toggle = "Natural|Sem|Com";
            switch (section)
            {
                case 0:
                    Option("Formato", draft.faceShape, v => draft.faceShape = v, "Natural|Redondo|Oval|Quadrado");
                    Option("Olhos", draft.eyes, v => draft.eyes = v, "Natural|Café|Castanho|Mel|Verde|Azul|Cinza");
                    Option("Sardas", draft.freckles, v => draft.freckles = v, toggle);
                    Option("Óculos", draft.eyewear, v => draft.eyewear = v, toggle);
                    break;
                case 1:
                    Option("Corte", draft.hairStyle, v => draft.hairStyle = v,
                        "Original 1|Original 2|Original 3|Careca|Entradas|Raspado|Lateral|Topete|Cacheado|Black power|Tigela|Chanel|Longo|Rabo de cavalo|Coque|Tranças|Maria-chiquinha|Permanente");
                    Option("Cor", draft.hair, v => draft.hair = v, "Escuro|Castanho|Caramelo|Loiro|Ruivo|Preto|Prata");
                    if (game.Sim.PlayerAge >= 18)
                        Option("Barba", draft.beard, v => draft.beard = v, "Natural|Sem|Por fazer|Bigode|Cavanhaque|Cheia");
                    Option("Brincos", draft.earrings, v => draft.earrings = v, toggle);
                    break;
                case 2:
                    Option("Pele", draft.skin, v => draft.skin = v, "Porcelana|Areia|Mel|Canela|Café|Ébano|Cobre");
                    Option("Porte", draft.bodyType, v => draft.bodyType = v, "Natural|Fino|Médio|Largo");
                    Option("Altura", draft.stature, v => draft.stature = v, "Natural|Baixa|Alta");
                    break;
                case 3:
                    Option("Peça", draft.topStyle, v => draft.topStyle = v, "Original|Camiseta|Polo|Camisa|Moletom");
                    Option("Cor", draft.shirt, v => draft.shirt = v, "Coral|Laranja|Amarelo|Verde|Turquesa|Azul|Violeta|Rosa|Grafite|Creme|Musgo");
                    Option("Tecido", draft.fabric, v => draft.fabric = v, "Original|Malha|Listras finas|Listras largas|Degradê|Jeans|Faixa|Acetinado|Liso|Risca fina|Faixa dupla");
                    Option("Parte de baixo", draft.bottomStyle, v => draft.bottomStyle = v, "Original|Calça|Jeans|Bermuda|Saia");
                    Option("Cor inferior", draft.pants, v => draft.pants = v, "Marinho|Cinza|Marrom|Grafite|Azul claro|Caqui");
                    break;
                case 4:
                    Option("Calçado", draft.shoeStyle, v => draft.shoeStyle = v, "Original|Tênis|Social|Sapatilha|Chinelo");
                    Option("Bolsa", draft.bag, v => draft.bag = v, "Original|Sem|Mochila|Bolsa");
                    break;
            }
            scroll.verticalNormalizedPosition = 1;
        }

        void Option(string title, int value, Action<int> set, string choices)
        {
            string[] labels = choices.Split('|');
            value = Mathf.Clamp(value, 0, labels.Length - 1);
            var row = Ui.HStack(list, 10);
            Ui.Size(row, -1, 104);
            Ui.Size(Ui.Label(row, title, 32, Theme.InkSoft), 260, 100);
            Text current = null;
            void Change(int delta)
            {
                value = (value + delta + labels.Length) % labels.Length;
                current.text = labels[value];
                set(value);
                model.SetAppearance(draft);
                Focus();
            }
            void Arrow(string label, int delta)
            {
                var b = Ui.Button(row, label, () => Change(delta), false, 94);
                Ui.Size(b, 100, 94, 0);
            }
            Arrow("‹", -1);
            current = Ui.Label(row, labels[value], 34, Theme.Ink, TextAnchor.MiddleCenter, true);
            Ui.Size(current, 0, 100, 1);
            Arrow("›", 1);
        }

        void Save()
        {
            game.Sim.Player.appearance = draft;
            game.Player.Model.SetAppearance(draft);
            game.Save();
            Close();
        }

        public void Close()
        {
            if (!IsOpen) return;
            frame.Hide();
            camera.targetTexture = null;
            camera.enabled = false;
            portrait.texture = null;
            UnityEngine.Object.Destroy(studio);
            UnityEngine.Object.Destroy(target);
        }
    }
}
