using System.Collections.Generic;
using static OpwnWorld.Sim.GameCalendar;

namespace OpwnWorld.Sim
{
    public sealed class FamilyStory
    {
        public long day;
        public string author, witness, place, text;
    }
    public sealed class LegacyState
    {
        public List<FamilyStory> stories=new List<FamilyStory>();
        public string chosen="", tradition="", bicycle="", helper="", song="";
        public int wear, visits, group;
        public bool sharedWeekends, pausePlanning;
        public long lastGroup=-1, lastCare=-1;
        public long reunion=-1, lastVisit=-1, checkup=-1, anniversary=-1;
    }

    public sealed class LegacySystem
    {
        readonly Simulation sim;
        public LegacySystem(Simulation sim) { this.sim=sim; }
        LegacyState S => sim.state.legacy;
        CharacterState P => sim.Player;
        public void Record(string text,string witness="",string place="")
        {
            S.stories.Add(new FamilyStory{day=sim.Today,author=P.id,witness=witness,place=place,text=text});
            if(S.stories.Count>80) S.stories.RemoveAt(0);
        }
        public void PassTo(CharacterState heir)
        {
            var city=sim.state.development;
            if(city.builder==P.id) city.builder=heir.id;
            foreach(var l in city.lots) if(l.owner==P.id) l.owner=heir.id;
            if(S.bicycle==P.id) S.bicycle=heir.id;
            int left=12;
            foreach(var c in sim.state.characters)
                if(c.alive && c!=heir && c.mind!=null && c.mind.memories.Count>0)
                {
                    var m=c.mind.memories[c.mind.memories.Count-1];
                    Record(m.text,c.id);
                    S.stories[S.stories.Count-1].day=m.day;
                    if(--left==0) break;
                }
            Record("Deixou sua história para "+heir.FullName,heir.id);
            S.chosen=S.tradition=S.helper="";
            S.visits=S.group=0;
            S.sharedWeekends=S.pausePlanning=false;
            S.checkup=S.reunion=-1;
            S.anniversary=sim.Today+DaysPerYear;
        }
        public void Day(long day)
        {
            if(day==S.anniversary)
            {
                sim.phone.AddNews("Dia de lembrar","Releia as histórias da família em Laços e legado.");
                S.anniversary+=DaysPerYear;
            }
            if(day==S.checkup) sim.Notify("Dia de acompanhamento de saúde.");
            var friend=sim.GetCharacter(S.tradition);
            if(day==S.reunion && friend!=null && friend.alive)
                sim.phone.AddNews("Hora do reencontro",friend.FullName+" espera repetir o passeio.");
        }

        // A visit changes the schedule, not custody, support payments or the child's legal address.
        public string VisitHome(CharacterState c,long day)
        {
            if(!S.sharedWeekends || !IsWeekend(day)) return null;
            foreach(var a in sim.state.kin.support)
            {
                if(a.kidId!=c.id || c.AgeYears(day)>=18) continue;
                var host=a.playerPays?P:sim.GetCharacter(a.otherId);
                if(host!=null && host.alive && sim.world.DistrictOf(host.homePlaceId)!=null)
                    return host.homePlaceId;
            }
            return null;
        }

        UiPage Network()
        {
            var p=new UiPage{title="Rede de apoio",rebuild=Network};
            if(sim.PlayerAge>=18)
                p.Button(S.pausePlanning?"Retomar planos de ter filhos":"Pausar tentativas de gravidez",
                    "Decisão pessoal e reversível. Mantém os cuidados em andamento.",()=>{S.pausePlanning=!S.pausePlanning;return null;});
            if(sim.state.kin.support.Count>0)
                p.Button(S.sharedWeekends?"Voltar à rotina de guarda":"Alternar casa nos fins de semana",
                    "Visitas ao outro responsável sem mudar a pensão.",()=>{S.sharedWeekends=!S.sharedWeekends;return null;});
            var helper=sim.GetCharacter(S.helper);
            foreach(var child in sim.family.Children())
            {
                if(!child.alive || child.AgeYears(sim.Today)>=18) continue;
                p.Header("Cuidados de "+child.firstName);
                void Care(bool share)
                {
                    int minutes=share?20:90;
                    p.Button(share?"Dividir com "+helper?.firstName:"Buscar e cuidar pessoalmente",minutes+" min · "+(share?"transporte "+Money(6):"energia −8"),()=>{
                        if(S.lastCare==sim.Today || sim.crime.Inside) return null;
                        if(share)
                        {
                            if(helper==null || !helper.alive || helper.needs.energy<15 ||
                                !sim.economy.Transfer(P.accountId,helper.accountId,6,"Transporte de apoio")) return null;
                            helper.needs.Add("energy",-10);
                        }
                        else P.needs.Add("energy",-8);
                        S.lastCare=sim.Today;
                        child.needs.Add("happiness",5);
                        sim.relationships.Nudge(child,share?1:3);
                        Record("Organizou a rotina de "+child.firstName,share?helper.id:child.id);
                        sim.time.Advance(minutes);return null;
                    },S.lastCare!=sim.Today && !sim.crime.Inside && (!share || helper.needs.energy>=15 && sim.PlayerMoney>=6));
                }
                Care(false);
                if(helper!=null && helper.alive && helper!=child) Care(true);
            }
            p.Header("Encontros semanais");
            for(int n=1;n<=2;n++)
            {
                int group=n;
                string name=n==1?"Associação de moradores":"Coletivo musical";
                bool member=S.group==group;
                p.Button((member?"Sair · ":"Participar · ")+name,n==1?"Sábado":"Domingo",()=>{S.group=member?0:group;return null;});
                if(member) p.Button("Ir ao encontro","90 min · "+(n==1?"comunicação":"música"),()=>{
                    if(group==1) P.attr.Add("communication",1); else P.AddSkill("musica",.3f);
                    S.lastGroup=sim.Today;
                    Record(name+(group==2 && S.song!=""?" · Canção de "+S.song:""));
                    sim.time.Advance(90);return null;
                },!sim.crime.Inside && Weekday(sim.Today)==4+group && S.lastGroup!=sim.Today);
            }
            return p;
        }

        UiPage Homes()
        {
            var p=new UiPage{title="Comparar moradias",rebuild=Homes};
            foreach(var place in sim.housing.Rentables())
            {
                bool available=sim.housing.CanRent(place,out string reason);
                string route=sim.travel.DistrictName(sim.world.DistrictOf(place.id));
                if(sim.world.IsOnMap(place.id))
                {
                    var e=sim.world.Entry(place.id);var m=sim.state.meta;
                    int cells=(int)(System.Math.Abs(e.x-m.posX)+System.Math.Abs(e.z-m.posZ));
                    route+=" · a pé ≈ "+TravelSystem.WalkTime(cells)+" min";
                }
                p.Button(place.name+" · "+Money(sim.economy.Price(place.rent)),route+" · "+(available?"Alugar com caução · "+Money(2*sim.economy.Price(place.rent)):reason),()=>{
                    var result=sim.housing.Rent(place);
                    if(result.success) Record("Mudou-se para "+place.name,"",place.id);
                    sim.Notify(result.message);return null;
                },available && !sim.crime.Inside);
            }
            return p;
        }

        public UiPage Page()
        {
            var p=new UiPage{title="Laços e legado",rebuild=Page};
            p.Button("Histórias da família",S.stories.Count+" lembranças",Stories);
            p.Button("Rede de apoio","Planejamento, cuidados e grupos do bairro",Network);
            p.Button("Comparar moradias","Ver custos e mudar de endereço",Homes);
            p.Button("Família","Casa, filhos e relacionamentos",sim.family.Page);
            if(S.checkup<0 || S.checkup<=sim.Today)
                p.Button("Acompanhamento de saúde","1 h · "+Money(15)+" · retorno em uma estação",()=>{
                    if(!sim.economy.Transfer(P.accountId,sim.economy.Treasury.id,15,"Consulta")) {sim.Notify("Saldo insuficiente.");return null;}
                    S.checkup=sim.Today+DaysPerSeason;
                    P.needs.Add("stress",-5); P.needs.Add("health",S.visits++==0?1:4);
                    sim.time.Advance(60);return null;
                },!sim.crime.Inside);
            else p.Text("Próxima consulta · "+FormatDay(S.checkup));
            if(S.bicycle=="" || S.bicycle==P.id && S.wear>0)
            {
                bool buy=S.bicycle=="";
                double cost=buy?70:5*S.wear;
                p.Button(buy?"Comprar bicicleta usada":"Reparar bicicleta",Money(cost),()=>{
                    if(!sim.economy.Transfer(P.accountId,sim.economy.Treasury.id,cost,"Bicicleta")) {sim.Notify("Saldo insuficiente.");return null;}
                    S.bicycle=P.id; S.wear=buy?2:0;
                    Record(buy?"Comprou a bicicleta da família":"Restaurou a bicicleta");
                    return null;
                },!sim.crime.Inside);
            }
            p.Header("Pessoas próximas · um encontro por dia");
            var seen=new HashSet<string>();
            void Add(CharacterState c)
            {
                if(c==null || c==P || !c.alive || !seen.Add(c.id)) return;
                var tie=P.GetRelationship(c.id);
                p.Button(c.FullName,(c.id==S.chosen?"Sucessor · ":"")+(c.id==S.tradition?"Passeio · ":"")+
                    (tie==null?"Conhecido":RelationshipSystem.KindLabel(tie.kind)+" · "+(int)tie.affinity),()=>Visit(c));
            }
            Add(sim.GetCharacter(S.tradition)); Add(sim.GetCharacter(S.bicycle));
            foreach(var r in P.relationships) Add(sim.GetCharacter(r.otherId));
            foreach(var story in S.stories) Add(sim.GetCharacter(story.witness));
            return p;
        }

        UiPage Visit(CharacterState c)
        {
            var p=new UiPage{title=c.FullName,rebuild=()=>Visit(c)};
            int age=c.AgeYears(sim.Today);
            float trust=P.GetRelationship(c.id)?.affinity??0;
            var memory=S.stories.FindLast(m=>m.witness==c.id && m.author!=P.id);
            if(memory!=null) p.Text("Lembro de "+sim.GetCharacter(memory.author)?.FullName+" · "+memory.text);
            if(age>=18 && trust>=60 && sim.PlayerAge>=18 && sim.kin.CanContinueAs(c,out _))
                p.Button("Escolher como sucessor","Poderá continuar sua história e herdar seus imóveis.",()=>{S.chosen=c.id;return null;});
            if(S.tradition==c.id)
                p.Button("Encerrar tradição","Parar os convites de passeio",()=>{S.tradition="";S.reunion=-1;return null;});
            void Meet(string title,string detail,int minutes,System.Action effect,bool enabled=true,bool personal=false)
            {
                p.Button(title,minutes+" min · "+detail,()=>{
                    if(!c.alive || S.lastVisit==sim.Today || sim.crime.Inside) return null;
                    S.lastVisit=sim.Today;
                    effect();
                    sim.relationships.Nudge(c,3);
                    if(!personal) Record(title,c.id,sim.state.meta.locationPlaceId);
                    sim.time.Advance(minutes);
                    return null;
                },enabled && c.alive && !sim.crime.Inside && S.lastVisit!=sim.Today);
            }
            bool bike=S.bicycle==P.id && S.wear<5;
            Meet(S.tradition==c.id?"Reencontro no parque":"Criar tradição de passeio",bike?"De bicicleta":"A pé",bike?30:60,()=>{
                S.tradition=c.id; S.reunion=sim.Today+DaysPerSeason;
                if(bike) S.wear++;
                P.needs.Add("happiness",8);
            },S.tradition!=c.id || sim.Today>=S.reunion);
            if(S.bicycle==P.id) Meet("Presentear com a bicicleta","Mantém o desgaste",15,()=>S.bicycle=c.id);
            else if(S.bicycle==c.id) Meet("Recuperar bicicleta da família","Desgaste "+S.wear+"/5 · confiança 60",30,()=>S.bicycle=P.id,trust>=60);
            if(age<6)
            {
                Meet("Contar história","Linguagem e vínculo",30,()=>c.attr.Add("communication",1));
                Meet("Ajudar a dormir","Descanso da criança",45,()=>c.needs.Add("energy",18));
            }
            if(age>=18 && trust>=45)
            {
                if(sim.PlayerAge>=12 && sim.PlayerAge<18)
                    Meet("Conversar sobre identidade","Em particular · sem registro",45,()=>P.needs.Add("stress",-9),true,true);
                Meet("Aprender com mentor","Comunicação",60,()=>P.attr.Add("communication",1));
                Meet("Dividir cuidados","Recupera energia com apoio de "+c.firstName,30,()=>{
                    S.helper=c.id; c.needs.Add("energy",-10); P.needs.Add("energy",8);
                },c.needs.energy>=20);
            }
            if(age>=60 && trust<40) p.Text(c.firstName+" prefere manter a própria rotina.");
            else Meet("Acompanhar em consulta","Apoio em troca de energia",90,()=>{
                c.needs.Add("health",3); P.needs.Add("energy",-8);
            });
            Meet("Compor em dupla","Música · uma tradição para a família",75,()=>{
                S.song=P.firstName+" e "+c.firstName;
                c.AddSkill("musica",.2f); P.AddSkill("musica",.2f);
            });
            return p;
        }

        UiPage Stories()
        {
            var p=new UiPage{title="Histórias da família",rebuild=Stories};
            if(S.song!="") p.Text("Canção de "+S.song);
            for(int i=S.stories.Count-1;i>=0;i--)
            {
                var m=S.stories[i];
                p.Row(sim.GetCharacter(m.author)?.FullName??"",FormatDay(m.day),m.text+" · "+sim.GetCharacter(m.witness)?.FullName);
            }
            return p;
        }
    }
}
