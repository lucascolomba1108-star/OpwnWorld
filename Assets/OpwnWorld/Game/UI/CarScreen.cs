using System.Collections;
using OpwnWorld.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace OpwnWorld.Game
{
    internal sealed class CarScreen : FarmScreen
    {
        RectTransform viewport;
        Text status, hint;
        Transform model;
        public bool Arrived { get; private set; }
        public string Reason { get; private set; } = "Direção cancelada.";

        void Open(GameController game,string title)
        {
            root=Ui.Stretch(Ui.Rect(title,game.UI.Safe));
            Ui.Stretch(Ui.Panel(root,Theme.Panel,0).rectTransform);
            Ui.AnchorTop(Ui.Label(root,title,Theme.FontBody,Theme.Ink,TextAnchor.MiddleCenter,true).rectTransform,84);
            status=Ui.Label(root,"",Theme.FontSmall,Theme.InkSoft,TextAnchor.MiddleCenter);
            Ui.AnchorTop(status.rectTransform,78,12,12,82);
            viewport=Ui.Stretch(Ui.Rect("Veículo",root),0,330,0,168);
            hint=Ui.Label(root,"",Theme.FontSmall,Theme.Ink,TextAnchor.MiddleCenter);
            Ui.AnchorBottom(hint.rectTransform,90,12,12,236);
            SetupCamera(viewport);
            MenuMotion.Show(root);
        }

        void Frame(bool driving)
        {
            camera.aspect=Mathf.Max(.2f,viewport.rect.width/Mathf.Max(1,viewport.rect.height));
            camera.orthographicSize=driving ? Mathf.Max(10,5.6f/camera.aspect) : Mathf.Max(2,2.5f/camera.aspect);
            camera.transform.localRotation=Quaternion.Euler(driving?52:21,0,0);
            camera.transform.localPosition=(driving ? Vector3.forward*7 : Vector3.up*.69f)-camera.transform.forward*22;
        }

        void Display(VehicleState car)
        {
            if(model!=null) Object.Destroy(model.gameObject);
            model=Prims.Empty(stage.transform,"Carro",Vector3.zero).transform;
            PropBuilder.OwnedCar(model,car);
        }

        public IEnumerator Shop(GameController game,VehicleState car,string shop)
        {
            var sim=game.Sim;
            var cars=sim.vehicles;
            Open(game,sim.content.PlaceName(shop)+" · "+cars.Def(car).name);
            CarView.Workshop(stage.transform);
            var preview=new VehicleState { defId=car.defId, paint=car.paint, rims=car.rims, dented=car.dented };
            string[] colors={"Fábrica","Coral","Azul","Amarelo","Pérola","Verde","Laranja","Prata","Grafite"};
            string[] rims={"Prata","Preto","Bronze"};
            bool quit=false, refresh=true, spin=true;
            float yaw=140;
            var choices=Ui.AnchorBottom(Ui.HStack(root,8,12),114,0,0,116);
            var color=Ui.Button(choices,"Cor",()=>{preview.paint=(preview.paint+1)%colors.Length;refresh=true;},false);
            var wheel=Ui.Button(choices,"Rodas",()=>{preview.rims=(preview.rims+1)%rims.Length;refresh=true;},false);
            var rotate=Ui.Button(choices,"Pausar giro",()=>spin=!spin,false).GetComponentInChildren<Text>();
            var controls=Ui.AnchorBottom(Ui.HStack(root,8,12),114);
            Ui.Button(controls,"Sair",()=>quit=true,false);
            var repair=Ui.Button(controls,"Reparar",()=>{
                hint.text=cars.Service(car,shop).message;
                preview.dented=car.dented;
                refresh=true;
            },false);
            var apply=Ui.Button(controls,"Aplicar",()=>{
                hint.text=cars.Customize(car,preview.paint,preview.rims,shop).message;
                refresh=true;
            });
            hint.text=car.claim>0 ? "Seguro descontado · "+GameCalendar.Money(car.claim) :
                "Experimente a pintura e as rodas antes de aplicar.";
            while(!quit && !Input.GetKeyDown(KeyCode.Escape))
            {
                if(refresh)
                {
                    refresh=false;
                    Display(preview);
                    double cost=cars.StyleCost(car,preview.paint,preview.rims), service=cars.ServiceCost(car);
                    status.text=(car.broken?"Quebrado":"Estado "+(int)car.condition+"%")+"   ·   Saldo "+GameCalendar.Money(sim.PlayerMoney);
                    apply.interactable=cost>0;
                    repair.interactable=service>0;
                    repair.GetComponentInChildren<Text>().text=service>0?"Reparar\n"+GameCalendar.Money(service):"Revisado";
                    apply.GetComponentInChildren<Text>().text=cost>0?"Aplicar\n"+GameCalendar.Money(cost):"Aplicar";
                    color.GetComponentInChildren<Text>().text="Cor\n"+colors[preview.paint];
                    wheel.GetComponentInChildren<Text>().text="Rodas\n"+rims[preview.rims];
                }
                rotate.text=spin?"Pausar giro":"Girar";
                if(spin) yaw+=Time.unscaledDeltaTime*26;
                model.localRotation=Quaternion.Euler(0,yaw,0);
                Frame(false);
                yield return null;
            }
        }

        public IEnumerator Drive(GameController game,VehicleState car)
        {
            var cars=game.Sim.vehicles;
            Open(game,cars.Def(car).name);
            var road=Prims.Empty(stage.transform,"Via",Vector3.zero).transform;
            CarView.Road(road);
            Display(car);
            var run=new RoadRun(car.trips);
            var traffic=new Transform[RoadRun.Count];
            for(int i=0;i<traffic.Length;i++)
            {
                traffic[i]=Prims.Empty(stage.transform,"Trânsito",Vector3.zero).transform;
                PropBuilder.BuildVehicle(traffic[i],i%5,(i+.5f)/traffic.Length,2);
            }
            bool running=false,quit=false,belted=true;
            ImpactView fx=null;
            var menu=Ui.AnchorBottom(Ui.HStack(root,8,12),114,0,0,116);
            var exit=Ui.Button(menu,"Sair",()=>quit=true,false).GetComponentInChildren<Text>();
            var belt=Ui.Button(menu,"Com cinto",()=>belted=!belted,false);
            var play=Ui.Button(menu,"Iniciar",()=>running=!running);
            var label=play.GetComponentInChildren<Text>();
            var controls=Ui.AnchorBottom(Ui.HStack(root,8,12),114);
            Ui.Button(controls,"Esquerda",()=>run.Steer(-1),false);
            var brake=Ui.Button(controls,"Frear",()=>run.Brake=!run.Brake).GetComponentInChildren<Text>();
            Ui.Button(controls,"Direita",()=>run.Steer(1),false);
            int stamp=game.Interruptions;
            while(!quit && !Input.GetKeyDown(KeyCode.Escape))
            {
                if(stamp!=game.Interruptions || !Application.isFocused)
                {
                    stamp=game.Interruptions;
                    running=false;
                }
                if(running)
                {
                    run.Step(Mathf.Min(.08f,Time.unscaledDeltaTime));
                    if(run.Crashed)
                    {
                        running=false;
                        Reason=cars.Crash(car,run.Impact,belted).message;
                        Display(car);
                        fx=new ImpactView(model,game.Sim.state.emergency,run.Impact);
                        exit.text="Socorro";
                        play.interactable=false;
                        controls.gameObject.SetActive(false);
                        hint.text="Reparo · "+GameCalendar.Money(cars.ServiceCost(car))+"   Seguro · "+GameCalendar.Money(car.claim);
                        status.text=Reason;
                    }
                    if(run.Arrived) { Arrived=true; yield break; }
                }
                if(!run.Crashed)
                {
                    hint.text=running?"Desvie dos veículos à frente.":"Use os botões para mudar de faixa e controlar a velocidade.";
                    status.text=(int)(run.Speed*3.6f)+" km/h   ·   "+Mathf.CeilToInt(RoadRun.Finish-run.Z)+" m   ·   Estado "+(int)car.condition+"%";
                }
                label.text=run.Crashed?"Colisão":running?"Pausar":run.Z>0?"Retomar":"Iniciar";
                brake.text=run.Brake?"Acelerar":"Frear";
                road.localPosition=Vector3.back*(run.Z%12);
                model.localPosition=Vector3.right*run.X;
                model.localRotation=Quaternion.Euler(0,run.Crashed?0:Mathf.Clamp((run.Target*RoadRun.Lane-run.X)*8,-11,11),0);
                for(int i=0;i<traffic.Length;i++)
                    traffic[i].localPosition=new Vector3(run.CarX(i),0,run.CarZ(i)-run.Z);
                belt.interactable=!running && run.Z==0;
                belt.GetComponentInChildren<Text>().text=belted?"Com cinto":"Sem cinto";
                Frame(true);
                if(fx!=null)
                {
                    camera.orthographicSize=Mathf.Max(4,3.3f/camera.aspect);
                    camera.transform.localRotation=Quaternion.Euler(32,62,0);
                    camera.transform.localPosition=model.localPosition+Vector3.up*.85f+Vector3.forward*1.8f-camera.transform.forward*22;
                    fx.Draw(camera);
                }
                yield return null;
            }
        }

        protected override void ReleaseView() { }
    }
}
