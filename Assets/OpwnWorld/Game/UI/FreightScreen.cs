using System.Collections;
using OpwnWorld.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace OpwnWorld.Game
{
    internal sealed class FreightScreen : FarmScreen
    {
        FreightView view;
        public bool Complete { get; private set; }

        public IEnumerator Play(GameController game,FarmShipment route)
        {
            root=Ui.Stretch(Ui.Rect("Frete",game.UI.Safe));
            Ui.Stretch(Ui.Panel(root,Theme.Panel,0).rectTransform);
            var title=Ui.Label(root,route.label,Theme.FontBody,Theme.Ink,TextAnchor.MiddleCenter,true);
            Ui.AnchorTop(title.rectTransform,100,14,14);
            var status=Ui.Label(root,"",Theme.FontSmall,Theme.InkSoft,TextAnchor.MiddleCenter);
            Ui.AnchorTop(status.rectTransform,84,12,12,96);
            var viewport=Ui.Stretch(Ui.Rect("Viagem",root),0,234,0,188);
            var eta=Ui.Label(root,"Confirmar avança até "+FarmLogistics.Eta(route.due),Theme.FontSmall,Theme.InkSoft,TextAnchor.MiddleCenter);
            Ui.AnchorBottom(eta.rectTransform,90,10,10,132);
            bool quit=false,running=true;
            var controls=Ui.AnchorBottom(Ui.HStack(root,8,12),126);
            Ui.Button(controls,"Voltar",()=>quit=true,false);
            float t=0;
            var pause=Ui.Button(controls,"Pausar",()=>{if(t>=1)t=0;running=!running;},false).GetComponentInChildren<Text>();
            Ui.Button(controls,"Confirmar",()=>Complete=true);
            SetupCamera(viewport);
            view=new FreightView(stage.transform,route.capital,System.Math.Min(500,route.kg));
            MenuMotion.Show(root);
            int stamp=game.Interruptions;
            while(!quit && !Complete)
            {
                if(Input.GetKeyDown(KeyCode.Escape)) yield break;
                if(stamp!=game.Interruptions || !Application.isFocused)
                {
                    stamp=game.Interruptions;
                    running=false;
                }
                if(running) t=Mathf.Min(1,t+Mathf.Min(.08f,Time.unscaledDeltaTime)/14f);
                if(t>=1) running=false;
                if(Atmosphere.Active!=null) Atmosphere.Active.FarmMotor(running && (t<.16f || t>.33f && t<.8f || t>.96f),false);
                if(t>=1) { t=1; pause.text="Rever"; }
                else pause.text=running?"Pausar":"Retomar";
                string phase=t<.16f?"Coleta":t<.33f?"Carregamento":t<.8f?"Estrada":t<.96f?"Descarga":"Destino";
                status.text=phase+" · "+route.kg+" kg · "+route.trucks+" veículo(s)";
                camera.aspect=Mathf.Max(.2f,viewport.rect.width/Mathf.Max(1,viewport.rect.height));
                camera.orthographicSize=Mathf.Max(4.7f,4.85f/camera.aspect);
                camera.transform.localRotation=Quaternion.Euler(29,141,0);
                camera.transform.localPosition=view.Draw(t)-camera.transform.forward*50;
                yield return null;
            }
        }

        protected override void ReleaseView()=>view?.Release();
    }
}
