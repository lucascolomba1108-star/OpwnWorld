using System.Collections;
using OpwnWorld.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace OpwnWorld.Game
{
    // Decisions belong to the simulation. Only the resulting presentation can be skipped.
    internal sealed class MatchScreen
    {
        readonly GameController game;
        readonly FixtureState fixture;
        RectTransform root, view;
        GameObject stadium;
        RenderTexture target;
        Camera camera;
        MatchField field;
        Text score, status;
        bool wide, paused, skip, close;
        int speed=1;

        public static MatchScreen Resume(GameController game)
        {
            var f=MatchRoute.Pending(game.Sim);
            return f==null ? null : new MatchScreen(game,f);
        }

        public static MatchScreen For(GameController game,string id)
        {
            var f=MatchRoute.Find(game.Sim,id);
            return f==null ? null : new MatchScreen(game,f);
        }

        MatchScreen(GameController owner,FixtureState f) { game=owner; fixture=f; }

        void Open()
        {
            var sim=game.Sim;
            root=Ui.Stretch(Ui.Rect("Transmissão",game.UI.Safe));
            Ui.Stretch(Ui.Panel(root,Theme.Panel,0).rectTransform);
            string names=sim.sports.TeamName(fixture.home)+"  ×  "+sim.sports.TeamName(fixture.away);
            var title=Ui.Label(root,names,Theme.FontBody,Theme.Ink,TextAnchor.MiddleCenter,true);
            Ui.AnchorTop(title.rectTransform,96);
            score=Ui.Label(root,"",Theme.FontHeading,Theme.Ink,TextAnchor.MiddleCenter,true);
            Ui.AnchorTop(score.rectTransform,90,0,0,94);
            view=Ui.Stretch(Ui.Rect("Campo",root),0,204,0,190);
            status=Ui.Label(root,"",Theme.FontBody,Theme.InkSoft,TextAnchor.MiddleCenter);
            Ui.AnchorBottom(status.rectTransform,86,0,0,114);
            stadium=new GameObject("Estádio");
            stadium.transform.position=new Vector3(0,2500,0);
            field=new MatchField(stadium.transform,sim,fixture,sim.state.sports.me.match!=null);
            if(field.HasClients) title.text+=" · Clientes em azul";
            camera=Prims.Empty(stadium.transform,"Câmera",Vector3.zero).AddComponent<Camera>();
            camera.orthographic=true;
            camera.farClipPlane=115;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=MaterialCache.Hex("#16304B");
            camera.transform.localRotation=Quaternion.Euler(47,0,0);
            target=new RenderTexture(896,896,16);
            camera.targetTexture=target;
            view.gameObject.AddComponent<RawImage>().texture=target;
            MenuMotion.Show(root);
        }

        void ShowFrame(int i,float t)
        {
            var ball=field.Frame(i,t);
            var r=field.reel;
            float aspect=Mathf.Max(.25f,view.rect.width/Mathf.Max(1,view.rect.height));
            camera.aspect=aspect;
            camera.orthographicSize=wide ? Mathf.Max((r.half+2)/aspect,r.width+3) :
                Mathf.Max(5,Mathf.Min(11,(r.volley?5:8)/aspect));
            Vector3 focus=wide?Vector3.zero:new Vector3(ball.x*.88f,1,ball.z*.78f);
            camera.transform.localPosition=focus-camera.transform.forward*54;
        }

        public IEnumerator Present(ActionResult result)
        {
            var sim=game.Sim;
            var me=sim.state.sports.me;
            int units=me.units;
            string team=me.match!=null ? me.teamId : "";
            Open();
            float time=0;
            string response="";
            while(MatchRoute.Pending(sim)==fixture)
            {
                var question=sim.events.GetPending();
                if (question==null || !question.choices.Exists(c=>c.enabled)) yield break;
                score.text=sim.state.sports.coaching.match!=null ? "Decisão do treinador" : "Sua decisão";
                float height=root.rect.height*.55f;
                Ui.Stretch(view,0,height,0,190);
                var card=Ui.AnchorBottom(Ui.Rect("Decisão",root),height);
                var list=Ui.ScrollList(card);
                if(response!="") Ui.Label(list,response,Theme.FontBody,Theme.InkSoft);
                Ui.Label(list,question.title,Theme.FontHeading,Theme.Ink,TextAnchor.MiddleLeft,true);
                Ui.Label(list,question.text,Theme.FontBody,Theme.Ink);
                RectTransform cursor=null;
                float timing=0;
                if(me.match!=null && me.match.timedMoments<=me.match.asked)
                {
                    Ui.Label(list,"Opcional · aperte o botão quando a barra branca passar pelo centro verde.",Theme.FontSmall,Theme.InkSoft);
                    var track=Ui.Panel(list,Theme.Ink,10,"Tempo");
                    Ui.Size(track,-1,40);
                    var zone=Ui.Stretch(Ui.Panel(track.transform,Theme.Good,0).rectTransform);
                    zone.anchorMin=new Vector2(.38f,0);
                    zone.anchorMax=new Vector2(.62f,1);
                    cursor=Ui.Place(Ui.Panel(track.transform,Theme.White,4).rectTransform,
                        new Vector2(0,.5f),Vector2.zero,new Vector2(12,40));
                    var hit=Ui.Button(list,"Marcar o tempo do lance",()=>{
                        if(cursor==null) return;
                        score.text=sim.sports.TimePlay(timing).message;
                        cursor=null;
                    },false);
                    hit.onClick.AddListener(()=>hit.interactable=false);
                }
                int selected=-1;
                for(int k=0;k<question.choices.Count;k++)
                {
                    var choice=question.choices[k];
                    int index=k;
                    Ui.Button(list,choice.label,()=>selected=index,k==0).interactable=choice.enabled;
                }
                while(selected<0)
                {
                    if(cursor!=null)
                    {
                        timing=Mathf.PingPong(time*field.reel.duration*.82f,1f);
                        cursor.anchorMin=cursor.anchorMax=cursor.pivot=new Vector2(timing,.5f);
                    }
                    time+=Time.unscaledDeltaTime/field.reel.duration;
                    ShowFrame((int)time%2,time%1);
                    yield return null;
                }
                card.gameObject.SetActive(false);
                Object.Destroy(card.gameObject);
                game.UI.Quietly(()=>response=sim.events.Resolve(selected) ?? "");
                if(fixture.played && response!="") result.message=response;
            }
            if(!fixture.played) yield break;
            Ui.Stretch(view,0,204,0,190);
            var reel=field.reel=new MatchReel(fixture);
            if(team==fixture.home || team==fixture.away)
                reel.AssignPlayer(team==fixture.home?0:1,Mathf.Max(0,me.units-units));
            var row=Ui.AnchorBottom(Ui.HStack(root,8,12),110);
            Text pauseLabel=null, speedLabel=null;
            pauseLabel=Ui.Button(row,"Pausar",()=>{paused=!paused;pauseLabel.text=paused?"Seguir":"Pausar";},false).GetComponentInChildren<Text>();
            speedLabel=Ui.Button(row,"1×",()=>{speed=speed==1?4:speed==4?12:1;speedLabel.text=speed+"×";},false).GetComponentInChildren<Text>();
            Ui.Button(row,"Câmera",()=>wide=!wide,false);
            Ui.Button(row,"Pular",()=>skip=true,false);
            bool replay;
            do
            {
                replay=false;
                paused=skip=false;
                int tick=-1, sounded=-1, lastPlay=-1;
                float previous=-1,shown=0;
                for(time=0;time<reel.plays.Count && !skip;)
                {
                    int i=(int)time;
                    float raw=time-i;
                    if(lastPlay!=i) { lastPlay=i; previous=-1; }
                    if(raw!=previous) shown=reel.ContactFrame(previous,raw);
                    previous=raw;
                    float t=shown;
                    ShowFrame(i,t);
                    if((int)(time*50)!=tick)
                    {
                        tick=(int)(time*50);
                        score.text=reel.Score(i,t);
                        status.text=t>=.84f ? reel.plays[i].label : "Lance "+(i+1)+" de "+reel.plays.Count;
                    }
                    if(!paused && t>=.64f && sounded!=i)
                    {
                        sounded=i;
                        Atmosphere.Active?.ActionSound(reel.basket?CharacterPose.Bounce:reel.volley?CharacterPose.Volley:CharacterPose.Kick);
                    }
                    field.Rate(paused?0:speed);
                    if(!paused) time+=Time.unscaledDeltaTime*speed/reel.duration;
                    yield return null;
                }
                field.Rate(1);
                int last=reel.plays.Count-1;
                ShowFrame(last,1);
                score.text=reel.Score(last,1);
                status.text=fixture.winner==""?"Fim de jogo  ·  Empate":"Vitória de "+sim.sports.TeamName(fixture.winner);
                row.gameObject.SetActive(false);
                var finish=Ui.AnchorBottom(Ui.HStack(root,8,12),110);
                Ui.Button(finish,"Rever",()=>replay=true,false);
                Ui.Button(finish,"Continuar",()=>close=true);
                while(!close && !replay) yield return null;
                Object.Destroy(finish.gameObject);
                row.gameObject.SetActive(true);
                pauseLabel.text="Pausar";
            } while(replay);
        }

        public void End()
        {
            if(camera!=null) { camera.enabled=false; camera.targetTexture=null; }
            if(target!=null) { target.Release(); Object.Destroy(target); }
            if(stadium!=null) Object.Destroy(stadium);
            if(root!=null) Object.Destroy(root.gameObject);
        }
    }
}
