using OpwnWorld.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace OpwnWorld.Game
{
    // Detached figures let a decision animate without interrupting an NPC's route or moving the player.
    internal sealed class EventStage
    {
        readonly GameObject studio;
        readonly RenderTexture texture;
        readonly Camera camera;
        readonly CharacterModel lead,partner;
        readonly Simulation sim;
        readonly bool concert;

        public EventStage(Simulation simulation,RectTransform parent)
        {
            sim=simulation;
            var pending=sim.state.events.pending;
            var def=sim.content.events[pending.eventId];
            studio=new GameObject("Decisão");
            studio.transform.position=Vector3.up*2800;
            var other=string.IsNullOrEmpty(pending.npcId)?null:sim.GetCharacter(pending.npcId);
            concert=def.context=="show";
            bool pair=!concert && other!=null && other!=sim.Player;
            lead=Actor(sim.Player,pair?-.62f:0);
            if(pair) partner=Actor(other,.62f);
            var pose=ActionCatalog.EventPose(def.context,sim.Player.job?.professionId,def.id);
            if(def.context=="work" && ActionCatalog.Routines.TryGetValue(sim.Player.job?.professionId ?? "",out var shift))
                lead.SetOutfit(shift.uniform);
            else if(def.context=="interview" || def.context=="debate" || def.context=="manager")
                lead.SetOutfit(OutfitKind.Work);
            if(concert)
            {
                pose=Concert.Lead(sim);
                Concert.Build(studio.transform,sim,pose);
            }
            if(pair)
            {
                lead.Companion=partner;
                partner.Companion=lead;
            }
            lead.SetPose(pose);
            partner?.SetPose(def.context=="interview"?CharacterPose.Write:
                pose==CharacterPose.SadSlump?CharacterPose.Comfort:
                pose==CharacterPose.Clap || pose==CharacterPose.Wave?pose:
                pose==CharacterPose.Talk?CharacterPose.Look:CharacterPose.Talk);
            var bg=MaterialCache.Hex("#BDDAD8");
            if(!concert) Prims.Cube(studio.transform,"Piso",new Vector3(0,-.11f,0),new Vector3(11,.2f,8),bg);
            if(def.context=="debate" || def.context=="interview")
            {
                Prims.Cube(studio.transform,"Mesa",new Vector3(0,.79f,-.46f),new Vector3(2.62f,.09f,.52f),MaterialCache.Hex("#315475"));
                Prims.Cube(studio.transform,"Painel",new Vector3(0,.39f,-.42f),new Vector3(2.48f,.78f,.12f),MaterialCache.Hex("#213551"));
            }
            camera=Prims.Empty(studio.transform,"Câmera",new Vector3(0,concert?2.62f:1.6f,-5)).AddComponent<Camera>();
            camera.transform.LookAt(studio.transform.position+Vector3.up*(lead.Height*.52f));
            camera.orthographic=true;
            camera.orthographicSize=concert?1.34f:Mathf.Max(1.12f,lead.Height*.6f);
            camera.farClipPlane=10;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=bg;
            texture=new RenderTexture(600,200,16);
            camera.targetTexture=texture;
            var light=Prims.Empty(studio.transform,"Luz",new Vector3(.9f,2,-1.6f)).AddComponent<Light>();
            light.type=LightType.Point;
            light.range=5;
            light.intensity=1.7f;
            Attach(parent);
            if(concert) Atmosphere.Active?.SetConcert(true);
        }

        CharacterModel Actor(CharacterState c,float x)
        {
            var a=CharacterModel.Create(studio.transform,c.appearance,c.gender,c.AgeYears(sim.Today));
            a.SetDetail(1);
            a.PresentationClock=true;
            a.transform.localPosition=Vector3.right*x;
            a.Face(new Vector3(-x*1.55f,0,-1));
            a.SetMood(c.needs.happiness/100f);
            return a;
        }

        void Attach(RectTransform parent)
        {
            var view=Ui.Rect("Cena",parent).gameObject.AddComponent<RawImage>();
            view.texture=texture;
            view.raycastTarget=false;
            Ui.Size(view,-1,300);
        }

        public void Reply(RectTransform parent)
        {
            Attach(parent);
            lead.SetMood(sim.Player.needs.happiness/100f);
            lead.SetPose(sim.Player.needs.happiness<30 ? CharacterPose.SadSlump : CharacterPose.Talk);
            partner?.SetPose(CharacterPose.Look);
        }

        public void End()
        {
            if(concert) Atmosphere.Active?.SetConcert(false);
            camera.enabled=false;
            camera.targetTexture=null;
            texture.Release();
            Object.Destroy(texture);
            Object.Destroy(studio);
        }
    }
}
