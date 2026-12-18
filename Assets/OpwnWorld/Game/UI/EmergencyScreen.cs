using System.Collections;
using OpwnWorld.Sim;
using UnityEngine;
using UnityEngine.UI;
using V = UnityEngine.Vector3;

namespace OpwnWorld.Game
{
    internal sealed class EmergencyScreen : FarmScreen
    {
        Transform scene;
        Text title, message, next;
        RectTransform window;
        bool advance;
        Simulation sim;
        Emergency episode;
        protected override void ReleaseView() {}

        public IEnumerator Play(GameController game,CharacterState visit)
        {
            sim=game.Sim;
            episode=sim.state.emergency;
            root=Ui.Stretch(Ui.Rect("Atendimento",game.UI.Safe));
            Ui.Stretch(Ui.Panel(root,Theme.Panel,0).rectTransform);
            title=Ui.Label(root,"",Theme.FontHeading,Theme.Ink,TextAnchor.MiddleCenter,true);
            Ui.AnchorTop(title.rectTransform,122,18,18);
            message=Ui.Label(root,"",Theme.FontSmall,Theme.InkSoft,TextAnchor.MiddleCenter);
            Ui.AnchorBottom(message.rectTransform,178,24,24,130);
            window=Ui.Stretch(Ui.Rect("Cena",root),0,319,0,126);
            var buttons=Ui.AnchorBottom(Ui.HStack(root,10,18),126);
            next=Ui.Button(buttons,"Continuar",()=>advance=true).GetComponentInChildren<Text>();
            SetupCamera(window);
            MenuMotion.Show(root);
            if(visit!=null) { yield return Memorial(visit,false,true); yield break; }
            if(episode.pending)
            {
                if(episode.source!="tiroteio") yield return Rescue();
                if(episode.hours>0 || episode.funeral) yield return Ward();
            }
            if(episode.funeral)
            {
                yield return Memorial(sim.Player,true,false);
                yield return Memorial(sim.Player,false,false);
            }
        }

        void Card(string heading,string detail,string label)
        {
            if(scene!=null) { scene.gameObject.SetActive(false); Object.Destroy(scene.gameObject); }
            scene=Prims.Empty(stage.transform,heading,V.zero).transform;
            title.text=heading;
            message.text=detail;
            next.text=label;
            advance=false;
        }

        void Frame(V focus,float zoom,float yaw,float pitch)
        {
            camera.aspect=Mathf.Max(.2f,window.rect.width/Mathf.Max(1,window.rect.height));
            camera.orthographicSize=Mathf.Max(zoom,zoom*1.15f/camera.aspect);
            camera.transform.localRotation=Quaternion.Euler(pitch,yaw,0);
            camera.transform.localPosition=focus-camera.transform.forward*22;
        }

        bool Waiting => !advance && !Input.GetKeyDown(KeyCode.Escape);
        float Delta => Application.isFocused ? Mathf.Min(.06f,Time.unscaledDeltaTime) : 0;

        IEnumerator Rescue()
        {
            var car=sim.vehicles.Find(episode.vehicleId);
            bool tow=car!=null && car.broken;
            string response="SAMU e polícia no local."+(episode.fire?" Bombeiros acionados.":"")+
                (tow?" Veículo removido pelo guincho.":"");
            Card("Atendimento de emergência",response+" "+episode.report,"Continuar");
            Atmosphere.Active?.AccidentSound(true);
            CarView.Road(scene);
            var ambulance=EmergencyView.Vehicle(scene,0);
            var patrol=EmergencyView.Vehicle(scene,1);
            Light Beacon(Transform parent)
            {
                var beacon=Prims.Empty(parent,"Luz de emergência",new V(0,1.86f,.2f)).AddComponent<Light>();
                beacon.type=LightType.Point;
                beacon.range=4;
                beacon.shadows=LightShadows.None;
                return beacon;
            }
            var red=Beacon(ambulance);
            var blue=Beacon(patrol);
            red.color=MaterialCache.Hex("#FF331E");
            blue.color=MaterialCache.Hex("#448BFF");
            var engine=episode.fire?EmergencyView.Vehicle(scene,2):null;
            var wreck=car!=null?Prims.Empty(scene,"Veículo",new V(3.28f,0,0)).transform:null;
            if(wreck!=null) PropBuilder.OwnedCar(wreck,car);
            var smoke=engine!=null && wreck!=null ? Prims.Sphere(wreck,"Fumaça",V.zero,V.one,MaterialCache.Hex("#6A6A6C")).transform : null;
            var jet=smoke!=null ? Prims.Empty(scene,"Espuma",V.zero).transform : null;
            if(jet!=null)
                for(int j=0;j<20;j++)
                {
                    float a=j/19f;
                    Prims.Sphere(jet,"Jato",new V(-2.45f+5.5f*a,1.8f+1.3f*Mathf.Sin(a*Mathf.PI)-a,4-2.55f*a),
                        V.one*(.32f+a*.12f),MaterialCache.Hex("#D4F2F3"));
                }
            var truck=tow?EmergencyView.Vehicle(scene,3):null;
            EmergencyView.Person(scene,null,sim.Today,new V(-.61f,0,-.17f),90,CharacterPose.Examine,OutfitKind.Scrubs,true);
            EmergencyView.Person(scene,sim.Player,sim.Today,V.zero,0,CharacterPose.Sleep);
            EmergencyView.Person(scene,null,sim.Today,new V(1.35f,0,1.7f),175,CharacterPose.Direct,OutfitKind.Work);
            float t=0;
            while(Waiting)
            {
                t+=Delta;
                red.intensity=Mathf.Max(0,Mathf.Sin(t*13))*3.2f;
                blue.intensity=Mathf.Max(0,-Mathf.Sin(t*13))*3.2f;
                ambulance.localPosition=new V(-3.3f,0,Mathf.SmoothStep(-8,0,t/1.65f));
                patrol.localPosition=new V(0,0,Mathf.SmoothStep(11,4.4f,t/2));
                if(smoke!=null)
                {
                    smoke.localPosition=new V(-.3f,1.32f+.3f*Mathf.Sin(t*6),1.47f);
                    smoke.localScale=new V(.65f,1.36f,.64f)*Mathf.Clamp01(3.2f-t);
                    jet.gameObject.SetActive(t>=2 && t<3.5f);
                }
                if(engine!=null) engine.localPosition=new V(-3.3f,0,Mathf.SmoothStep(14,5,t/2));
                if(truck!=null)
                {
                    float load=t-(episode.fire?3.6f:2);
                    float departure=Mathf.SmoothStep(0,10,(load-2)/3);
                    truck.localPosition=new V(3.28f,0,Mathf.SmoothStep(14,7.32f,t/2)+departure);
                    float lift=Mathf.SmoothStep(0,1,load/2);
                    wreck.localPosition=new V(3.28f,lift*1.14f,4.46f*lift+departure);
                    wreck.localRotation=Quaternion.Euler(-14*Mathf.Sin(lift*Mathf.PI),0,0);
                }

                float pan=tow?Mathf.SmoothStep(0,1,(t-2)/3):0;
                Frame(new V(1.45f*pan,.6f,1+2.2f*pan),Mathf.SmoothStep(6.55f,tow?5.2f:3.9f,t/5),-19,37);
                yield return null;
            }
        }

        IEnumerator Ward()
        {
            Card(episode.funeral?"Sala de emergência":episode.surgery?"Centro cirúrgico":"Observação",
                episode.report,episode.funeral?"Despedida":"Receber alta");
            EmergencyView.Ward(scene);
            var patient=EmergencyView.Person(scene,sim.Player,sim.Today,new V(0,.8f,0),0,CharacterPose.Sleep,OutfitKind.Sleepwear);
            var doctor=EmergencyView.Person(scene,null,sim.Today,new V(-.69f,0,-.16f),90,CharacterPose.Examine,OutfitKind.Scrubs);
            var trace=new Transform[24];
            for(int i=0;i<trace.Length;i++)
                trace[i]=Prims.Cube(scene,"Pulso",V.zero,new V(.031f,.025f,.014f),MaterialCache.Hex("#73EBBC")).transform;
            float t=0;
            while(Waiting)
            {
                t+=Delta;
                bool flat=episode.funeral && t>2.7f;
                if(flat && doctor.Pose!=CharacterPose.SadSlump)
                {
                    doctor.SetPose(CharacterPose.SadSlump);
                    patient.AnimationRate=0;
                }
                for(int i=0;i<trace.Length;i++)
                {
                    float x=Mathf.Repeat(i/24f-t*1.1f,1)-.5f;
                    float pulse=flat?0:.17f*Mathf.Exp(-270*x*x)*Mathf.Cos(45*x);
                    trace[i].localPosition=new V(1.04f+i*.029f,1.5f+pulse,.778f);
                }
                Frame(new V(0,1,0),2.05f,-18+Mathf.Min(1,t/5)*12,31);
                yield return null;
            }
        }

        IEnumerator Memorial(CharacterState who,bool wake,bool visit)
        {
            Card(wake?"Velório":"Cemitério da família",who.FullName+"   ·   "+GameCalendar.YearOf(who.birthDay)+" – "+
                GameCalendar.YearOf(who.deathDay),visit?"Voltar":wake?"Sepultamento":"Recordar a vida");
            var coffin=EmergencyView.Memorial(scene,wake,who.FullName,
                GameCalendar.YearOf(who.birthDay)+" – "+GameCalendar.YearOf(who.deathDay));
            var cover=wake?null:EmergencyView.GraveCover(scene);
            if(visit) EmergencyView.Person(scene,sim.Player,sim.Today,new V(-1.2f,0,0),90,CharacterPose.SadSlump);
            else
            {
                int n=0;
                foreach(var person in sim.state.characters)
                {
                    if(!person.alive || person.mourningFor!=who.id) continue;
                    int side=n%2==0?-1:1;
                    EmergencyView.Person(scene,person,sim.Today,new V(side*1.48f,0,(n/2-1)*.9f),-side*90,CharacterPose.SadSlump);
                    if(++n==6) break;
                }
            }
            float t=0;
            while(Waiting)
            {
                t+=Delta;
                if(cover!=null) cover.localPosition=V.up*(visit?0:Mathf.SmoothStep(-.65f,0,(t-3.6f)/1.2f));
                coffin.localPosition=V.up*(visit?-1:wake?.46f:Mathf.SmoothStep(.48f,-.85f,t/4));
                Frame(new V(0,.72f,0),wake?2.55f:Mathf.SmoothStep(3.6f,2.8f,t/5),-13+Mathf.Min(t,8)*2,33);
                yield return null;
            }
        }
    }
}
