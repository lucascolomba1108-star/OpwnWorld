using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace OpwnWorld.Game
{
    internal sealed class DairyScreen : FarmScreen
    {
        DairyStall stall;
        public bool Complete { get; private set; }
        protected override void ReleaseView()=>stall?.Release();

        public IEnumerator Play(GameController game)
        {
            root=Ui.Stretch(Ui.Rect("Ordenha",game.UI.Safe));
            Ui.Stretch(Ui.Panel(root,Theme.Panel,0).rectTransform);
            var status=Ui.Label(root,"",Theme.FontHeading,Theme.Ink,TextAnchor.MiddleCenter,true);
            Ui.AnchorTop(status.rectTransform,90,16,16);
            var hint=Ui.Label(root,"Ligue a ordenhadeira. Se sair antes de completar 20 L, o leite será descartado.",
                Theme.FontSmall,Theme.InkSoft,TextAnchor.MiddleCenter);
            Ui.AnchorTop(hint.rectTransform,94,16,16,85);
            var viewport=Ui.Stretch(Ui.Rect("Curral",root),0,182,0,148);
            var controls=Ui.AnchorBottom(Ui.HStack(root,8,12),128);
            bool quit=false,running=false,close=false;
            var start=Ui.Button(controls,"Iniciar",()=>running=!running).GetComponentInChildren<Text>();
            var zoom=Ui.Button(controls,"Medidor",()=>close=!close,false).GetComponentInChildren<Text>();
            Ui.Button(controls,"Sair",()=>quit=true,false);
            SetupCamera(viewport);
            stall=new DairyStall(stage.transform);
            camera.transform.localRotation=Quaternion.Euler(16,110,0);
            MenuMotion.Show(root);
            float fraction=0,blend=0;
            int shown=-1;
            while(!quit)
            {
                float dt=Mathf.Min(.12f,Time.unscaledDeltaTime);
                if(running) fraction=Mathf.MoveTowards(fraction,1,dt/6);
                if(Atmosphere.Active!=null) Atmosphere.Active.FarmMotor(running,true);
                start.text=running?"Pausar":fraction>0?"Continuar":"Iniciar";
                zoom.text=close?"Curral":"Medidor";
                blend=Mathf.MoveTowards(blend,close?1:0,dt*2.8f);
                float t=Mathf.SmoothStep(0,1,blend);
                camera.aspect=Mathf.Max(.2f,viewport.rect.width/Mathf.Max(1,viewport.rect.height));
                camera.orthographicSize=Mathf.Lerp(Mathf.Max(1.52f,1.94f/camera.aspect),Mathf.Max(.79f,.76f/camera.aspect),t);
                var focus=Vector3.Lerp(new Vector3(-.12f,.94f,.16f),new Vector3(-.91f,.55f,-1.08f),t);
                camera.transform.localPosition=focus-camera.transform.forward*50;
                stall.Frame(Time.unscaledTime,fraction,running);
                int litres=Mathf.FloorToInt(fraction*20);
                if(shown!=litres)
                {
                    status.text="Ordenha   "+litres+" / 20 L";
                    shown=litres;
                }
                if(fraction>=1)
                {
                    Complete=true;
                    controls.gameObject.SetActive(false);
                    hint.text="Ordenha concluída";
                    yield return new WaitForSecondsRealtime(.45f);
                    yield break;
                }
                yield return null;
            }
        }
    }
}
