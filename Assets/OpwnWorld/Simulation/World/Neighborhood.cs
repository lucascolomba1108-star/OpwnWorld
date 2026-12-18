using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public class NeighborhoodState
    {
        public string campus="", invitation="", project="";
        public long until, nextTerm, lastProject=-1, deadline=-1;
        public int fieldDays, completed;
        public bool subscribed;
    }

    public sealed class Neighborhood
    {
        public const string ReturnEvent="y_f_intercambio_volta";
        readonly Simulation sim;
        public Neighborhood(Simulation owner) { sim=owner; }
        NeighborhoodState State => sim.state.meta.neighborhood;
        public event Action<string> Painted;
        public string Campus => State.campus;
        public string Lodging => Campus!="" ? Campus : sim.housing.PlayerHome;
        bool Available => sim.Player.alive && !sim.state.meta.gameOver && !sim.crime.Inside;
        bool CanStudy => Available && sim.PlayerAge>=12 && sim.PlayerAge<18 &&
            sim.Player.education.InBasicSchool && Campus=="" && sim.Today>=State.nextTerm;
        // A scholarship awarded inside a decision must not recursively advance the clock.
        public string AwardTrip()
        {
            if(CanStudy)
                foreach(var d in sim.content.world.districts)
                {
                    if(d.id==sim.travel.District || d.id==sim.world.DistrictOf(sim.housing.PlayerHome)) continue;
                    string hotel=sim.travel.PlaceOfType(d.id,"hotel");
                    if(hotel==null) continue;
                    return Arrive(d.id,hotel).message;
                }
            return Campus!=""?"Você pode continuar seu projeto na Agenda.":"Consulte as próximas datas na Agenda.";
        }

        public ActionResult Depart(string district)
        {
            string target=sim.travel.PlaceOfType(district,"hotel");
            if(!CanStudy || target==null || district==sim.travel.District ||
               district==sim.world.DistrictOf(sim.housing.PlayerHome))
                return ActionResult.Fail("Intercâmbio indisponível.");
            sim.time.Advance(TravelSystem.CoachMinutes,sim.content.activities["rest"]);
            if(!CanStudy) return ActionResult.Fail("A viagem foi interrompida.");
            return Arrive(district,target);
        }

        ActionResult Arrive(string district,string target)
        {
            State.campus=target;
            State.until=sim.Today+GameCalendar.DaysPerSeason;
            State.nextTerm=sim.Today+GameCalendar.DaysPerYear;
            State.fieldDays=0;
            sim.travel.Relocate(target);
            sim.Log(LogKind.Education,"Intercâmbio em "+sim.travel.DistrictName(district)+". Aulas na hospedagem e pesquisa pela cidade.",true);
            return ActionResult.Ok("Você chegou a "+sim.travel.DistrictName(district)+". Abra Agenda e Vida no bairro. Faça três pesquisas em dias diferentes.");
        }

        public ActionResult Return()
        {
            if(Campus=="" || !Available) return ActionResult.Fail("Não há viagem disponível.");
            bool passed=State.fieldDays>=3;
            State.campus="";
            if(passed)
            {
                State.completed++;
                sim.Player.attr.Add("communication",2);
                sim.Player.attr.Add("discipline",1);
            }
            sim.travel.Relocate(sim.housing.PlayerHome);
            if(sim.events.HasMark("y_intercambio") && !sim.state.events.seen.ContainsKey(ReturnEvent))
                sim.events.Schedule(ReturnEvent,null,1);
            string text=passed?"Projeto apresentado. Você ganhou comunicação e disciplina.":"Você voltou para casa sem concluir o projeto.";
            sim.Log(LogKind.Education,text,true);
            return ActionResult.Ok(text);
        }

        public void DayStart(long day)
        {
            if(Campus!="" && day>=State.until)
            {
                if(!Available) State.campus="";
                else Return();
            }
            if(State.invitation!="" && (day>State.deadline || sim.GetCharacter(State.invitation)?.alive!=true))
            {
                State.invitation="";
                if(State.subscribed && Available) sim.Log(LogKind.Social,"O convite do bairro não está mais disponível.");
            }
            if(!State.subscribed || !Available || State.invitation!="" || day%3!=1) return;
            var ties=sim.Player.relationships;
            for(int i=0;i<ties.Count;i++)
            {
                var tie=ties[(int)((day/3+i)%ties.Count)];
                var npc=sim.GetCharacter(tie.otherId);
                if(npc==null || !npc.alive || npc==sim.Player || tie.affinity<20) continue;
                State.invitation=npc.id;
                State.deadline=day+1;
                State.project=RelationshipSystem.IsFamily(tie.kind)?"family":
                    npc.attr.creativity>=npc.attr.discipline?"music":"garden";
                sim.phone.AddMessage(npc,"Vamos participar de "+Title(State.project)+"? Veja a Agenda até amanhã.");
                break;
            }
        }

        static string Title(string key)
        {
            switch(key)
            {
                case "garden": return "Horta comunitária";
                case "music": return "Roda de música";
                case "family": return "Histórias da família";
                case "club": return "Clube de leitura";
                case "photo": return "Jornal da escola";
                case "research": return "Pesquisa de campo";
                default: return "";
            }
        }

        public ActionResult Project(string key)
        {
            if(!Available || State.lastProject==sim.Today || sim.Player.needs.energy<12 || Title(key)=="")
                return ActionResult.Fail("Descanse antes de iniciar outro projeto.");
            bool invited=key=="family" || key=="garden" || key=="music";
            var guest=invited && !string.IsNullOrEmpty(State.invitation)?sim.GetCharacter(State.invitation):null;
            if(invited && (State.project!=key || guest==null || !guest.alive || sim.Today>State.deadline))
                return ActionResult.Fail("Convite encerrado.");
            if((key=="club" && sim.PlayerAge>=18) || (key=="photo" && (sim.PlayerAge<12 || sim.PlayerAge>=18)))
                return ActionResult.Fail("Atividade escolar indisponível.");
            if(key=="research" && (Campus=="" || sim.travel.District!=sim.world.DistrictOf(Campus)))
                return ActionResult.Fail("Visite a cidade do intercâmbio.");
            State.lastProject=sim.Today;
            var p=sim.Player;
            if(invited)
            {
                State.invitation="";
                sim.relationships.Converse(guest,5,Title(key));
                p.needs.Add("happiness",5);
                if(key=="family") sim.relationships.FamilyReaction(1);
                if(key=="garden" && sim.HouseholdOf(p)!=null) sim.HouseholdOf(p).foodStock+=2;
                if(key=="music") p.AddSkill("musica",.15f);
            }
            else
            {
                if(key=="research") State.fieldDays++;
                if(key=="photo") sim.youth.AddPopularity(1);
                if(key=="club") p.attr.Add("discipline",.12f);
                p.education.knowledge+=.6f;
                p.attr.Add(key=="club"?"intelligence":"creativity",.25f);
            }
            p.needs.Add("energy",-8);
            sim.Log(LogKind.Social,Title(key)+(guest==null?"":" com "+guest.FullName));
            sim.time.Advance(60);
            return ActionResult.Ok(Title(key)+" concluído.");
        }

        public ActionResult Paint(string place,int index)
        {
            if(string.IsNullOrEmpty(place)) return ActionResult.Fail("Imóvel indisponível.");
            var business=sim.BusinessAt(place);
            if(!Available || index<0 || index>=4 ||
               (place!=sim.housing.PlayerHome && business?.ownerId!=sim.Player.id))
                return ActionResult.Fail("Imóvel indisponível.");
            if(sim.state.paint.TryGetValue(place,out int previous) && previous==index)
                return ActionResult.Fail("Essa já é a cor atual.");
            double cost=sim.economy.Price(12);
            if(!sim.economy.Transfer(sim.Player.accountId,sim.state.economy.worldAccountId,cost,"Pintura"))
                return ActionResult.Fail("Saldo insuficiente.");
            sim.state.paint[place]=index;
            Painted?.Invoke(place);
            return ActionResult.Ok("Pintura atualizada.");
        }

        public UiPage Page()
        {
            var page=new UiPage{title="Vida no bairro",rebuild=Page};
            page.Button("Cidade em obras","Terrenos, construtora e aluguéis",sim.development.Page);
            page.Button("Laços e legado","Encontros, cuidados e sucessão",sim.legacy.Page);
            page.Header("Projetos · 1 hora por dia");
            void Offer(string key)
            {
                bool can=Available && State.lastProject!=sim.Today && sim.Player.needs.energy>=12;
                page.WorldButton(sim,"local_"+key,Title(key),can?"Energia −8": "Descanse ou volte amanhã",()=>Project(key),can);
            }
            if(sim.PlayerAge<18) Offer("club");
            if(sim.PlayerAge>=12 && sim.PlayerAge<18) Offer("photo");
            page.Button(State.subscribed?"Pausar convites":"Receber convites","Parentes e conhecidos sugerem atividades.",()=>{
                State.subscribed=!State.subscribed;
                return null;
            });
            if(State.invitation!="")
            {
                string key=State.project;
                page.Text(sim.GetCharacter(State.invitation)?.FullName+" convidou você até "+GameCalendar.FormatDay(State.deadline)+".");
                Offer(key);
            }
            if(Campus!="")
            {
                page.Header("Intercâmbio");
                page.Text(sim.content.PlaceName(Campus)+" · até "+GameCalendar.FormatDay(State.until)+" · "+State.fieldDays+"/3 pesquisas");
                Offer("research");
                page.WorldButton(sim,"local_return","Voltar para casa","Encerra o intercâmbio",Return);
            }
            else if(CanStudy)
            {
                page.Header("Intercâmbio com bolsa · 7 dias");
                foreach(var d in sim.content.world.districts)
                {
                    string id=d.id;
                    if(id==sim.travel.District || id==sim.world.DistrictOf(sim.housing.PlayerHome) || sim.travel.PlaceOfType(id,"hotel")==null) continue;
                    page.WorldButton(sim,"local_trip","Viajar para "+sim.travel.DistrictName(id),"Aulas na hospedagem. Conclua três pesquisas.",()=>Depart(id));
                }
            }
            page.Header("Orçamento da semana");
            double income=sim.bank.WeeklyIncome(), bills=sim.bank.InstallmentsTotal();
            double index=Math.Max(.001,sim.state.economy.priceIndex);
            page.Text("Renda pessoal estimada "+GameCalendar.Money(income)+" · parcelas "+GameCalendar.Money(bills));
            var household=sim.HouseholdOf(sim.Player);
            if(household!=null)
                {
                    page.Text("Aluguel da família "+GameCalendar.Money(sim.economy.RentOf(household))+" · contas atrasadas "+GameCalendar.Money(household.debt));
                    if (household.debt > 0)
                        page.Text("Em atraso · aluguel "+GameCalendar.Money(household.rentArrears)+" · condomínio "+GameCalendar.Money(household.condoArrears)+" · demais contas "+GameCalendar.Money(household.debt-household.rentArrears-household.condoArrears));
                }
            page.Text("Saldo pessoal em preços do início da partida "+GameCalendar.Money(sim.PlayerMoney/index));
            page.Header("Pintura de interiores");
            void Decorate(string id,string label)
            {
                page.Button(label,"Escolher cores",()=>{
                    var colors=new UiPage{title=label};
                    string[] names={"Areia","Sálvia","Céu","Terracota"};
                    for(int i=0;i<names.Length;i++)
                    {
                        int n=i;
                        colors.WorldButton(sim,"local_paint",names[n],GameCalendar.Money(sim.economy.Price(12)),()=>Paint(id,n));
                    }
                    return colors;
                });
            }
            Decorate(sim.housing.PlayerHome,"Minha casa");
            foreach(var b in sim.state.businesses) if(b.ownerId==sim.Player.id) Decorate(b.placeId,b.name);
            return page;
        }
    }
}
