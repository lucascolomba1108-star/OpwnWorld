using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;
using OpwnWorld.Sim;
using static OpwnWorld.Sim.GameCalendar;

public static partial class Bridge
{
    static ContentDatabase Content() => ContentDatabase.Load(n => {
        using var reader = new StreamReader(typeof(Bridge).Assembly.GetManifestResourceStream(n));
        return reader.ReadToEnd();
    });
    static Simulation sim;
    static readonly List<UiPage> stack=new();
    static string note="";
    static string Here => sim.state.meta.locationPlaceId;
    static UiPage Current => stack[^1];
    static bool talking;
    static UiPage mapPage;
    static int selected=-1;
    static bool IsProject(UiPage p) => (p.subtitle??"").StartsWith("Lote ",StringComparison.Ordinal);
    [JSExport]
    public static string Stories() => JsonSerializer.Serialize(sim.state.legacy.stories.TakeLast(6).Select(m=>
        FormatDay(m.day)+" · "+m.text));

    [JSExport]
    public static string Map()
    {
        var w=sim.world.layout;
        var meta=sim.state.meta;
        return JsonSerializer.Serialize(new{
            w.width,w.depth,meta.posX,meta.posZ,
            zones=w.zones.Select(z=>new{z.x,z.z,z.w,z.d,z.kind}),
            buildings=w.buildings.Select(b=>new{b.x,b.z,b.w,b.d,name=Name(b.placeId),type=sim.content.TypeOf(b.placeId)?.id}),
            sites=w.id=="cidade"?Enumerable.Range(0,Development.X.Length).Select(i=>new{
                x=Development.X[i],z=Development.Z[i],name=Development.Names[i],stage=sim.development.At(i)?.Stage
            }):null
        });
    }
    static string Name(string id)
    {
        var lot=sim.state.development.lots.Find(l=>l.Id==id);
        if(lot!=null) return Development.Names[lot.site];
        var name=sim.content.PlaceName(id);
        return string.IsNullOrEmpty(name)?id:name;
    }

    [JSExport]
    public static string Start(string save)
    {
        var db=Content();
        bool demo=save=="builder";
        sim=demo || save=="" ? Simulation.NewGame(db,new NewGameOptions{seed=2026,firstName="Alex"})
            : Simulation.FromState(db,SaveSerializer.FromJson(save));
        if(demo)
        {
            sim.Player.birthDay=sim.Today-26L*DaysPerYear;
            sim.economy.Transfer(sim.economy.World.id,sim.Player.accountId,25000,"Capital de teste");
        }
        if(string.IsNullOrEmpty(Here)) sim.travel.Relocate(sim.housing.PlayerHome);
        sim.OnNotify+=Notify;
        talking=false; selected=-1; mapPage=null; note=""; stack.Clear();
        return Act(demo?"city":"here");
    }
    static void Notify(string message) => note=message;
    [JSExport] public static string Save() => SaveSerializer.ToJson(sim);

    static UiPage Apps()
    {
        var p=new UiPage{title="Celular",rebuild=Apps};
        foreach(var a in sim.phone.GetApps())
            p.Button(a.def.name,a.unlocked?(a.badge>0?a.badge+" novas":""):a.lockReason,()=>sim.phone.Open(a.def.id),a.unlocked && !a.def.soon);
        return p;
    }

    static UiPage Explore()
    {
        var p=mapPage=new UiPage{title=sim.world.layout.name,rebuild=Explore};
        void Go(string id)
        {
            p.Button(Name(id),"Ir até lá",()=>{
                if(!sim.travel.Commute(id,sim.Now+MinutesPerDay,true)) {note="Viagem indisponível.";return null;}
                return Local();
            },!sim.crime.Inside);
        }
        if(!string.IsNullOrEmpty(sim.housing.PlayerHome)) Go(sim.housing.PlayerHome);
        foreach(var d in sim.world.Districts)
            if(d.id!=sim.world.DistrictId)
                p.Button("Viajar para "+d.name,"Ônibus",()=>{note=sim.travel.Ride(d.id).message;return Local();},!sim.crime.Inside);
        p.Header("Destinos");
        foreach(var id in sim.world.layout.buildings.Select(b=>b.placeId).Concat(sim.world.layout.areas.Select(a=>a.placeId))
            .Where(id=>id!=sim.housing.PlayerHome && sim.content.TypeOf(id)?.id!="home" && !string.IsNullOrEmpty(Name(id))).Distinct().OrderBy(Name))
            Go(id);
        return p;
    }

    static UiPage Conversation(DialogueView v)
    {
        talking=!v.ended;
        var p=new UiPage{title=v.speaker,subtitle=v.subtitle};
        foreach(var line in v.lines) p.Text(line);
        for(int j=0;j<v.replies.Count;j++)
        {
            int k=j;var r=v.replies[j];
            p.Button(r.text,r.detail,()=>Conversation(sim.dialogue.Choose(k)),r.enabled);
        }
        if(v.ended) {p.Text(v.summary);p.Button("Voltar ao local","",Local);}
        return p;
    }

    static UiPage Options(string title,Func<List<InteractionOption>> source)
    {
        var p=new UiPage{title=title,rebuild=()=>Options(title,source)};
        foreach(var o in source())
            p.Button(o.label,o.detail,()=>{
                if(!string.IsNullOrEmpty(o.dialogueNpcId)) return Conversation(sim.dialogue.Start(sim.GetCharacter(o.dialogueNpcId),Here));
                if(o.children!=null) return Options(o.label,o.children);
                if(o.page!=null) return o.page();
                if(o.execute!=null) note=o.execute().message;
                return null;
            },o.enabled);
        return p;
    }

    static UiPage Local()
    {
        var p=Options(Name(Here),()=>sim.interactions.GetOptions(InteractionTarget.Place(Here)));
        p.rebuild=Local;
        p.Button("Vida no bairro","Projetos e atividades",sim.neighborhood.Page);
        p.Header("Pessoas e objetos");
        foreach(var npc in sim.state.characters.Where(c=>c!=sim.Player && c.alive && sim.npcs.PlaceAt(c,sim.Now)==Here))
        {
            var t=InteractionTarget.Npc(npc.id,Here);
            p.Button(npc.FullName,sim.interactions.Subtitle(t),()=>Options(npc.FullName,()=>sim.interactions.GetOptions(t)));
        }
        foreach(var obj in sim.world.ObjectsIn(Here))
        {
            var t=InteractionTarget.Object(Here,obj.type,obj.owner,obj.x,obj.z);
            string title=sim.interactions.Title(t);
            p.Button(title==""?obj.type:title,"",()=>Options(title,()=>sim.interactions.GetOptions(t)));
        }
        return p;
    }

    static void Root(UiPage p) { stack.Clear();stack.Add(p); }
    static void Refresh() {if(Current.rebuild!=null) stack[^1]=Current.rebuild();}
    [JSExport]
    public static string Act(string cmd)
    {
        note="";
        bool decision=sim.events.HasPending || sim.state.meta.gameOver;
        if(talking && !int.TryParse(cmd,out _)) {sim.dialogue.Leave();talking=false;Root(Local());}
        if(int.TryParse(cmd,out int n) && stack.Count>0 && n>=0 && n<Current.items.Count)
        {
            var i=Current.items[n];
            bool wasTalking=talking;
            if(i.enabled && i.onTap!=null)
            {
                var next=i.onTap();
                if(next==null) Refresh();
                else if(wasTalking || next==Current) stack[^1]=next;
                else stack.Add(next);
            }
        }
        else if(!decision)
        {
            switch(cmd)
            {
                case "city": Root(sim.development.Page());break;
                case "selected":
                    Root(sim.development.Page());
                    if(selected>=0) stack.Add(sim.development.Project(selected));
                    break;
                case "family": Root(sim.legacy.Page());break;
                case "apps": Root(Apps());break;
                case "map": Root(Explore());break;
                case "back": if(stack.Count>1) stack.RemoveAt(stack.Count-1); Refresh();break;
                case "day": case "hour":
                    sim.routine.RunUntil(cmd=="day"?(sim.Today+1)*MinutesPerDay+360:sim.Now+60);
                    Root(Local());break;
                default:
                    if(cmd.StartsWith("lot-") && int.TryParse(cmd.Substring(4),out var i) && i>=0 && i<Development.X.Length)
                    { Root(sim.development.Page());stack.Add(sim.development.Project(i)); }
                    else Root(Local());
                    break;
            }
        }
        if(sim.state.meta.gameOver)
        {
            var p=new UiPage{title="Fim de uma vida",subtitle=sim.state.meta.causeOfDeath};
            foreach(var s in sim.kin.Successors())
                p.Button(s.who.FullName,s.relation,()=>{
                    sim=sim.kin.ContinueAs(s.who.id);sim.OnNotify+=Notify;return Local();
                },s.possible);
            Root(p);
        }
        else if(sim.events.HasPending)
        {
            var e=sim.events.GetPending();
            var p=new UiPage{title=e.title,subtitle=e.text};
            for(int j=0;j<e.choices.Count;j++)
            {
                int k=j;
                p.Button(e.choices[j].label,"",()=>{note=sim.events.Resolve(k);return Local();},e.choices[j].enabled);
            }
            Root(p);
        }
        else if(decision) Root(Local());
        var page=Current;
        var needs=sim.Player.needs;
        int site=IsProject(page)?Array.IndexOf(Development.Names,page.title):-1;
        if(site>=0) selected=site;
        if(page.title=="Cidade em obras" && selected>=0) site=selected;
        var lot=site<0?sim.state.development.lots.Find(l=>l.Id==Here):sim.development.At(site);
        if(site<0 && lot!=null) site=lot.site;
        var b=sim.world.Building(Here);
        return JsonSerializer.Serialize(new{
            name=sim.Player.FullName,age=sim.PlayerAge,money=Money(sim.PlayerMoney),date=FormatDay(sim.Today),time=FormatTime(sim.Now),
            health=(int)needs.health,energy=(int)needs.energy,food=(int)needs.satiety,happy=(int)needs.happiness,
            here=Name(Here),page.title,page.subtitle,note,back=stack.Count>1 && !sim.events.HasPending && !sim.state.meta.gameOver,
            items=page.items.Select(i=>new{i.title,i.detail,i.value,i.enabled,kind=i.kind.ToString(),tap=i.onTap!=null}),
            selected=selected>=0 && page.title=="Cidade em obras",map=page==mapPage,site,scene=site<0?Name(Here):Development.Names[site],lots=sim.state.development.lots.Count,
            stage=site<0?"":lot?.Stage??"Disponível",floors=site<0?b?.floors??0:lot?.floors??0,
            wide=lot?.accessible??false,progress=lot?.progress??0,design=lot?.design??(b?.style=="office"?1:0),plan=lot?.plan??0,
            color=lot==null?b?.wall??"#dfbd8c":Development.Walls[lot.color],
            furniture=site<0?b?.objects.Select(o=>o.type).Take(6).ToArray():lot?.furniture.ToArray()
        });
    }
}
