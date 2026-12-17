using System.Collections;
using OpwnWorld.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace OpwnWorld.Game
{
    internal sealed class TractorScreen
    {
        readonly FieldRun run=new FieldRun();
        RectTransform root;
        GameObject stage;
        Camera camera;
        RenderTexture texture;
        TillageView view;
        public bool Complete=>run.Complete;

        public IEnumerator Play(GameController game)
        {
            root=Ui.Stretch(Ui.Rect("Preparo da terra",game.UI.Safe));
            Ui.Stretch(Ui.Panel(root,Theme.Panel,0).rectTransform);
            var status=Ui.Label(root,"",Theme.FontHeading,Theme.Ink,TextAnchor.MiddleCenter,true);
            Ui.AnchorTop(status.rectTransform,90,16,226);
            bool wide=false;
            var toggle=Ui.Button(root,"Visão geral",()=>wide=!wide,false,88);
            Ui.Place((RectTransform)toggle.transform,Vector2.one,new Vector2(-14,-6),new Vector2(218,82));
            var mode=toggle.GetComponentInChildren<Text>();
            toggle.onClick.AddListener(()=>mode.text=wide?"Seguir":"Visão geral");
            var hint=Ui.Label(root,"Mude de faixa nas pontas. O trator inverte a marcha sozinho.",Theme.FontSmall,Theme.InkSoft,TextAnchor.MiddleCenter);
            Ui.AnchorTop(hint.rectTransform,94,16,16,85);
            var viewport=Ui.Stretch(Ui.Rect("Talhão",root),0,182,0,148);
            var controls=Ui.AnchorBottom(Ui.HStack(root,8,12),128);
            bool quit=false, running=false;
            Ui.Button(controls,"Esquerda",()=>run.Steer(-1));
            var start=Ui.Button(controls,"Iniciar",()=>running=!running,false).GetComponentInChildren<Text>();
            Ui.Button(controls,"Direita",()=>run.Steer(1));
            Ui.Button(controls,"Sair",()=>quit=true,false);
            stage=new GameObject("Talhão");
            stage.transform.position=Vector3.up*2300;
            var field=stage.transform;
            camera=Prims.Empty(field,"Câmera",Vector3.zero).AddComponent<Camera>();
            camera.orthographic=true;
            camera.farClipPlane=100;
            camera.transform.localRotation=Quaternion.Euler(27,-18,0);
            camera.transform.localPosition=-camera.transform.forward*50;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=MaterialCache.Hex("#889B54");
            Canvas.ForceUpdateCanvases();
            float ratio=Mathf.Clamp(viewport.rect.width/Mathf.Max(1,viewport.rect.height),.25f,3);
            int edge=GraphicsQuality.PropDetail==2?720:GraphicsQuality.PropDetail==1?1080:1440;
            texture=new RenderTexture(Mathf.RoundToInt(edge*Mathf.Min(1,ratio)),Mathf.RoundToInt(edge/Mathf.Max(1,ratio)),16);
            camera.targetTexture=texture;
            viewport.gameObject.AddComponent<RawImage>().texture=texture;
            view=new TillageView(field,game.Sim.Player.appearance,game.Sim.Player.gender,game.Sim.PlayerAge);
            MenuMotion.Show(root);
            int drawn=-1;
            float overview=0;
            var focus=new Vector3(-4.5f,1,-5.5f);
            while(!quit)
            {
                if(running) run.Step(Time.unscaledDeltaTime);
                start.text=running?"Pausar":run.Count>0?"Continuar":"Iniciar";
                camera.aspect=Mathf.Max(.2f,viewport.rect.width/Mathf.Max(1,viewport.rect.height));
                float dt=Mathf.Min(.12f,Time.unscaledDeltaTime);
                overview=Mathf.MoveTowards(overview,wide?1:0,dt*2.8f);
                float blend=Mathf.SmoothStep(0,1,overview);
                float close=Mathf.Clamp(4.6f/camera.aspect,4.9f,9.4f);
                camera.orthographicSize=Mathf.Lerp(close,Mathf.Max(11.8f,8.1f/camera.aspect),blend);
                Vector3 aim=new Vector3(run.Lane*3-4.5f,1,run.Distance-6.6f);
                focus=Vector3.Lerp(focus,aim,1-Mathf.Exp(-dt*7));
                camera.transform.localRotation=Quaternion.Euler(27+19*blend,-18*(1-blend),0);
                camera.transform.localPosition=Vector3.Lerp(focus,new Vector3(0,1,1.6f),blend)-camera.transform.forward*50;
                view.Draw(run);
                if(drawn!=run.Count)
                {
                    drawn=run.Count;
                    status.text="Preparo do solo   "+drawn+" / "+(FieldRun.Rows*FieldRun.Lanes);
                }
                if(Complete) { yield return new WaitForSecondsRealtime(.45f); yield break; }
                yield return null;
            }
        }
        public void End()
        {
            if(camera!=null) { camera.enabled=false; camera.targetTexture=null; }
            if(texture!=null) { texture.Release(); Object.Destroy(texture); }
            if(stage!=null) Object.Destroy(stage);
            view?.Release();
            if(root!=null) Object.Destroy(root.gameObject);
        }
    }
}
