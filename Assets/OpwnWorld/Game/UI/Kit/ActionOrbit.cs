using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OpwnWorld.Game
{
    /// <summary>World actions in a ring around the tapped object. All sizes are in safe-area canvas units.</summary>
    public sealed class ActionOrbit : MonoBehaviour
    {
        static readonly Vector2 Middle = new Vector2(.5f,.5f);
        const float Travel=.33f, Stagger=.024f;
        static Sprite glass, navigationGlass;
        readonly List<RectTransform> bubbles = new List<RectTransform>(6);
        readonly List<SheetRow> rows = new List<SheetRow>();
        RectTransform root, ring, header, home;
        Text heading, description;
        CanvasGroup group, hud;
        Camera cam;
        Func<Vector3> anchor;
        Action back;
        string title, subtitle;
        float elapsed;
        int page, focused=-1;
        bool open;
        int PageCount => (rows.Count+4)/5;

        public bool IsOpen => open;
        public event Action Hidden;

        public static ActionOrbit Create(Transform parent,CanvasGroup hud)
        {
            var rt=Ui.Stretch(Ui.Rect("World actions",parent));
            var menu=rt.gameObject.AddComponent<ActionOrbit>();
            menu.root=rt;
            menu.hud=hud;
            menu.group=rt.gameObject.AddComponent<CanvasGroup>();
            Ui.Backdrop(rt,menu.Hide,new Color(.015f,.052f,.085f,.17f));
            menu.ring=Ui.Rect("Ring",rt);
            Ui.Place(menu.ring,Middle,Vector2.zero,Vector2.zero);
            menu.header=Ui.Panel(rt,new Color(.025f,.10f,.14f,.64f),48,"Action info").rectTransform;
            menu.header.GetComponent<Image>().raycastTarget=false;
            menu.heading=Label(menu.header,36,true,Color.white,22,740,46);
            menu.description=Label(menu.header,28,false,new Color(.79f,.98f,.95f),-21,740,42);
            Ui.Place(menu.header,Middle,Vector2.zero,new Vector2(796,110));
            rt.gameObject.SetActive(false);
            return menu;
        }

        static Text Label(Transform parent,int size,bool bold,Color color,float y,float w,float h)
        {
            // Rasterize above the final size so scaling the ring on a short
            // landscape canvas never magnifies a low-resolution font atlas.
            const int density=2;
            size*=density;
            var t=Ui.Label(parent,"",size,color,TextAnchor.MiddleCenter,bold);
            t.rectTransform.localScale=Vector3.one/density;
            Ui.Place(t.rectTransform,Middle,new Vector2(0,y),new Vector2(w*density,h*density));
            t.resizeTextForBestFit=true;
            t.resizeTextMinSize=17*density;
            t.resizeTextMaxSize=size;
            t.verticalOverflow=VerticalWrapMode.Truncate;
            return t;
        }

        public void Attach(Camera camera,Func<Vector3> position)
        {
            cam=camera;
            anchor=position;
        }

        public void Show(string name,string note,List<SheetRow> entries,Action previous=null)
        {
            rows.Clear();
            foreach(var entry in entries)
                if(entry!=null && entry.enabled && entry.onClick!=null) rows.Add(entry);
            if(rows.Count==0)
            {
                if(previous!=null) previous();
                else Hide();
                return;
            }
            title=name;
            subtitle=note;
            back=previous;
            page=0;
            open=true;
            root.SetAsLastSibling();
            gameObject.SetActive(true);
            BuildPage();
        }

        public void Back()
        {
            if(page>0) { page--; BuildPage(); }
            else if(back!=null) back();
            else Hide();
        }

        public void Hide()
        {
            if(!open) return;
            open=false;
            hud.alpha=1f;
            group.blocksRaycasts=false;
            group.interactable=false;
            elapsed=Mathf.Min(elapsed,Travel+Stagger*(bubbles.Count-1));
            Hidden?.Invoke();
        }

        void BuildPage()
        {
            Ui.Clear(ring);
            bubbles.Clear();
            elapsed=0;
            group.alpha=0;
            group.interactable=false;
            group.blocksRaycasts=true;
            int start=rows.Count>6 ? page*5 : 0;
            int count=Mathf.Min(rows.Count-start,rows.Count>6?5:6);
            for(int i=0;i<count;i++)
            {
                int index=start+i;
                var row=rows[index];
                bubbles.Add(Bubble(row.label,row.icon??Symbol(row.label),row.onClick,index,false));
            }
            if(rows.Count>6)
            {
                int pages=PageCount;
                bubbles.Add(Bubble("Mais  "+(page+1)+"/"+pages,IconId.Chevron,
                    ()=>ChangePage(1),-1,true));
            }
            bool goBack=page>0 || back!=null;
            home=Bubble("",goBack?IconId.Back:IconId.Close,Back,-1,true);
            home.name=goBack?"Voltar":"Fechar";
            Focus(-1);
            Layout();
        }

        void ChangePage(int step)
        {
            if(!open || rows.Count<=6 || !group.interactable) return;
            page=(page+step+PageCount)%PageCount;
            BuildPage();
        }

        void Focus(int index)
        {
            focused=index;
            heading.text=index<0 ? title : rows[index].label;
            description.text=index<0 ? subtitle : rows[index].detail;
            if(string.IsNullOrWhiteSpace(description.text)) description.text=index<0 ? "Escolha uma ação" : title;
        }

        RectTransform Bubble(string text,IconId icon,Action click,int index,bool dark)
        {
            var rt=Ui.Place(Ui.Rect("Bubble "+text,ring),Middle,Vector2.zero,Vector2.one*216);
            var surface=Ui.Stretch(Ui.Rect("Lens",rt)).gameObject.AddComponent<Image>();
            surface.sprite=Lens(dark);
            surface.alphaHitTestMinimumThreshold=.1f;
            surface.color=Color.white;
            var b=rt.gameObject.AddComponent<Button>();
            b.targetGraphic=surface;
            b.navigation=new Navigation { mode=Navigation.Mode.None };
            var colors=b.colors;
            colors.highlightedColor=new Color(.85f,1,.96f);
            colors.pressedColor=new Color(.55f,.93f,.86f);
            colors.fadeDuration=.08f;
            b.colors=colors;
            b.onClick.AddListener(()=>{ if(open && group.interactable) click(); });
            if(index>=0 || rows.Count>6)
            {
                var trigger=rt.gameObject.AddComponent<EventTrigger>();
                void Listen(EventTriggerType type,Action callback)
                {
                    var e=new EventTrigger.Entry { eventID=type };
                    e.callback.AddListener(_=>callback());
                    trigger.triggers.Add(e);
                }
                if(rows.Count>6)
                {
                    var swipe=new EventTrigger.Entry {eventID=EventTriggerType.Drag};
                    swipe.callback.AddListener(data=>
                    {
                        var drag=(PointerEventData)data;
                        float dx=drag.position.x-drag.pressPosition.x;
                        if(!drag.eligibleForClick || Mathf.Abs(dx)<Mathf.Min(Screen.width,Screen.height)*.09f) return;
                        drag.eligibleForClick=false;
                        ChangePage(dx<0?1:-1);
                    });
                    trigger.triggers.Add(swipe);
                }
                Listen(EventTriggerType.PointerEnter,()=>Focus(index));
                Listen(EventTriggerType.PointerExit,()=>{ if(focused==index) Focus(-1); });
            }
            bool small=text.Length==0;
            var glyph=Ui.Icon(rt,icon,56,dark?Color.white:new Color(.8f,1f,.97f));
            Ui.Place(glyph.rectTransform,Middle,new Vector2(0,small?0:45),Vector2.one*(small?78:60));
            Contrast(glyph,1.8f);
            if(!small)
            {
                var label=Label(rt,35,true,Color.white,-27,185,92);
                Contrast(label,3.5f);
                label.text=text.Length>35 ? text.Substring(0,33).TrimEnd()+"…" : text;
            }
            return rt;
        }

        static void Contrast(Graphic g,float width)
        {
            var edge=g.gameObject.AddComponent<Outline>();
            edge.effectColor=new Color(0,.045f,.08f,.64f);
            edge.effectDistance=new Vector2(width,-width);
        }

        void LateUpdate()
        {
            if(open && rows.Count>6 && Input.mouseScrollDelta.y!=0)
                ChangePage(Input.mouseScrollDelta.y<0?1:-1);
            // A slow frame while creating the buttons must not skip their launch.
            elapsed+=open ? Mathf.Min(Time.unscaledDeltaTime,.065f) : -2.1f*Time.unscaledDeltaTime;
            if(!open && elapsed<=0)
            {
                gameObject.SetActive(false);
                anchor=null;
                back=null;
                rows.Clear();
                Ui.Clear(ring);
                bubbles.Clear();
                return;
            }
            if(open && elapsed>.21f) group.interactable=true;
            Layout();
        }

        void Layout()
        {
            var area=root.rect;
            if(area.width<1 || area.height<1) return;
            Vector2 origin=Vector2.zero;
            if(cam!=null && anchor!=null)
            {
                var screen=cam.WorldToScreenPoint(anchor());
                if(screen.z>0) RectTransformUtility.ScreenPointToLocalPointInRectangle(root,screen,null,out origin);
            }
            float d=Mathf.Min(area.width/5.05f,area.height/6.32f);
            float scale=d/216;
            float radius=1.31f*d;
            float pad=radius+.58f*d;
            var center=new Vector2(Mathf.Clamp(origin.x,area.xMin+2.24f*d,area.xMax-2.24f*d),
                Mathf.Clamp(origin.y,area.yMin+pad+.2f*d,area.yMax-pad-.73f*d));
            ring.anchoredPosition=center;
            header.anchoredPosition=center+Vector2.up*(pad+.29f*d);
            header.localScale=Vector3.one*(scale*1.16f);
            group.alpha=Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed/.105f));
            if(open) hud.alpha=Mathf.Min(hud.alpha,1-group.alpha);
            for(int i=0;i<bubbles.Count;i++)
            {
                float angle=Mathf.PI*.5f-i*(2*Mathf.PI/bubbles.Count);
                float u=Mathf.Clamp01((elapsed-i*Stagger)/Travel);
                // Start at the projected object even if the final ring must move
                // inward at a screen edge. Ease out, then settle past the rim.
                float t=u*u*(3-2*u);
                float k=1-t;
                float travel=1-k*k*(2.15f*k-1.15f);
                float arc=4*t*(1-t);
                var direction=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                var tangent=new Vector2(-direction.y,direction.x);
                var bubble=bubbles[i];
                bubble.anchoredPosition=Vector2.LerpUnclamped(origin-center,direction*radius,travel)
                    +tangent*(arc*d*.18f);
                float lift=focused>=0 && i==focused-page*5 ? 1.06f:1;
                float stretch=.15f*arc*Mathf.Cos(2*angle);
                bubble.localScale=new Vector3(1+stretch,1-stretch,1)*(scale*travel*lift);
                // Rotate the highlights independently of the icon and type.
                bubble.GetChild(0).localRotation=Quaternion.Euler(0,0,-62*k+angle*2+(lift-1)*180);
            }
            home.anchoredPosition=Vector2.down*(.39f*d);
            home.localScale=Vector3.one*(scale*.56f*group.alpha);
        }

        // A single shared, readable texture supplies the curved edge, specular
        // streaks, transmitted tint and circular hit mask without a camera copy.
        static Sprite Lens(bool dark)
        {
            var cached=dark ? navigationGlass : glass;
            if(cached!=null) return cached;
            const int n=256;
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)
            for(int x=0;x<n;x++)
            {
                float a=(x+.5f)*2/n-1,b=(y+.5f)*2/n-1;
                float r=Mathf.Sqrt(a*a+b*b);
                if(r>=1) continue;
                float light=Mathf.Clamp01(.5f+.42f*b-.28f*a);
                float rim=Mathf.Pow(r,10);
                float bevel=Mathf.Exp(-Mathf.Pow((r-.96f)*38,2));
                float glint=Mathf.Exp(-Mathf.Pow((r-.865f)*24,2))*Mathf.Pow(light,9);
                float caustic=Mathf.Exp(-Mathf.Pow((r-.82f)*12,2))*Mathf.Pow(1-light,5);
                float reflection=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.44f,.62f,b-.26f*a+.36f*a*a));
                float spec=bevel*(.28f+.72f*Mathf.Pow(Mathf.Abs(2*light-1),2))+glint;
                var c=dark ? new Color(.01f,.12f,.18f) : new Color(.025f,.145f,.19f);
                c=Color.Lerp(c,new Color(.59f,.96f,1),caustic+.22f*rim);
                c=Color.Lerp(c,Color.white,Mathf.Clamp01(spec*1.45f+.46f*reflection));
                c.a=Mathf.Clamp01((dark?.54f:.34f)+.09f*rim+.1f*reflection+.58f*spec+.15f*caustic)
                    *Mathf.Clamp01((1-r)*95);
                pixels[y*n+x]=c;
            }
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,false){name="Action glass",wrapMode=TextureWrapMode.Clamp};
            tex.SetPixels32(pixels);
            tex.Apply(false,false);
            var sprite=Sprite.Create(tex,new Rect(0,0,n,n),Middle,100,0,SpriteMeshType.FullRect);
            if(dark) navigationGlass=sprite; else glass=sprite;
            return sprite;
        }

        static IconId Symbol(string label)
        {
            string s=label.ToLowerInvariant();
            if(s.Contains("desenh") || s.Contains("arte") || s.Contains("fotograf")) return IconId.Gallery;
            if(s.Contains("dinheiro") || s.Contains("pagar") || s.Contains("vender")) return IconId.Coin;
            if(s.Contains("horta") || s.Contains("jardim") || s.Contains("colher")) return IconId.Bag;
            if(s.Contains("assistir aula")) return IconId.Hall;
            if(s.Contains("estudar") && !s.Contains("biblioteca")) return IconId.News;
            if(s.Contains("aula") || s.Contains("estud") || s.Contains("livro") || s.Contains("ler ")) return IconId.Book;
            if(s.Contains("trabal") || s.Contains("emprego") || s.Contains("negócio")) return IconId.Briefcase;
            if(s.Contains("convers") || s.Contains("falar") || s.Contains("pedir")) return IconId.Chat;
            if(s.Contains("comer") || s.Contains("refei") || s.Contains("cozinh")) return IconId.Food;
            if(s.Contains("compr") || s.Contains("loja")) return IconId.Shop;
            if(s.Contains("banho") || s.Contains("água")) return IconId.Drop;
            if(s.Contains("ajud") || s.Contains("abraç") || s.Contains("beij")) return IconId.Heart;
            if(s.Contains("dorm") || s.Contains("descans")) return IconId.Clock;
            if(s.Contains("música") || s.Contains("tocar")) return IconId.Music;
            if(s.Contains("jogar") || s.Contains("brinc") || s.Contains("trein")) return IconId.Ball;
            if(s.Contains("carro") || s.Contains("viajar")) return IconId.Car;
            if(s.Contains("vend") || s.Contains("pagar")) return IconId.Coin;
            if(s.Contains("casa") || s.Contains("móvel")) return IconId.Home;
            if(s.Contains("pessoas") || s.Contains("família")) return IconId.Family;
            return IconId.Forward;
        }
    }
}
