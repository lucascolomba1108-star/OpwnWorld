using System;
using static OpwnWorld.Sim.GameCalendar;

namespace OpwnWorld.Sim
{
    public sealed partial class Development
    {
        UiPage Run(ActionResult result) { sim.Notify(result.message); return null; }

        public UiPage Page()
        {
            var p=new UiPage{title="Cidade em obras",subtitle=Money(sim.PlayerMoney)+" disponíveis",rebuild=Page};
            if(State.builder=="")
                p.Button("Abrir construtora · "+Money(Fee),"A partir de 18 anos. O registro permite iniciar obras em terrenos próprios.",()=>Run(Register()),Adult);
            else p.Text("Construtora ativa · Obras municipais em andamento ou entregues · "+State.publicWorks);
            p.Header("Terrenos · 56 m²");
            for(int index=0;index<X.Length;index++)
            {
                int i=index;
                var l=At(i);
                p.Button(Names[i],l==null?"Livre · "+Money(Land(i)):
                    (Own(l)?"Seu · ":"Municipal · ")+l.Stage+" · "+Uses[l.design]+" · "+l.floors+" piso(s)",()=>Project(i));
            }
            return p;
        }

        public UiPage Project(int i)
        {
            var l=At(i);
            var p=new UiPage{title=Names[i],subtitle="Lote "+(i+1)+" · "+Money(sim.PlayerMoney),rebuild=()=>Project(i)};
            if(l==null)
                return p.Button("Comprar terreno · "+Money(Land(i)),"8 × 7 m · Até seis pisos. Disponível para maiores de 18.",()=>Run(Buy(i)),Adult);
            p.Button("Visitar "+Names[i],l.Stage+" · "+Uses[l.design]+" · "+l.floors+" piso(s)",()=>{
                if(!sim.travel.Commute(l.Id,sim.Now+MinutesPerDay,true)) sim.Notify("Não foi possível chegar ao lote.");
                return null;
            },!sim.crime.Inside);
            if(!l.Started && Own(l))
            {
                p.Header("Projeto · "+Money(Quote(l))+" · "+l.Duration+" dias");
                p.Button("Uso · "+Uses[l.design],"Alternar entre residência, escritório e galeria",()=>Run(Edit(i,l.floors,(l.design+1)%3,l.color,l.plan)));
                p.Button("Pisos · "+l.floors,"Alternar de 1 a 6 · térreo mobiliável",()=>Run(Edit(i,l.floors%6+1,l.design,l.color,l.plan)));
                p.Button("Fachada · "+Finishes[l.color],"Trocar revestimento",()=>Run(Edit(i,l.floors,l.design,(l.color+1)%Walls.Length,l.plan)));
                p.Button("Planta · "+(l.plan==0?"Aberta":"Dividida"),"Alternar distribuição interna",()=>Run(Edit(i,l.floors,l.design,l.color,1-l.plan)));
                if(State.builder=="") p.Button("Abrir construtora · "+Money(Fee),"Registrar para iniciar a obra",()=>Run(Register()),Adult);
                else p.Button("Iniciar obra · "+Money(Quote(l)),"Reserva o valor integral e fixa o projeto.",()=>Run(Start(i)),Adult);
                return p;
            }
            p.Row("Execução",l.progress+" / "+l.Duration+" dias",Money(l.paid)+" de "+Money(l.budget)+" pagos");
            if(!l.Ready) return p;
            p.Row("Aluguel por estação",Money(l.rent),l.tenant==""?"Empresas com caixa podem alugar a partir de dois móveis.":"Receita acumulada · "+Money(l.receipts));
            if(l.tenant!="") p.Row("Locatário",sim.GetBusiness(l.tenant)?.name??"","Até "+(l.floors*2)+" funcionários no local");
            if(l.debt>0) p.Row("Saldo financiado",Money(l.debt),"80% do aluguel amortiza a dívida municipal.");
            p.Header("Térreo · "+l.furniture.Count+" / 6");
            if(l.accessible) p.Text("Entrada ampliada · 3 m");
            else if(Own(l) || sim.state.legacy.group==1)
                p.Button("Ampliar entrada · "+Money(sim.economy.Price(125)),"Abre mais uma passagem no térreo.",()=>Run(ImproveAccess(i)),Adult);
            for(int n=0;n<l.furniture.Count;n++)
            {
                int k=n;
                string name=(k+1)+" · "+Labels[Array.IndexOf(Items,l.furniture[k])];
                if(Own(l) && l.furniture.Count>1) p.Button(name,"Trocar com a posição "+(1+(k+1)%l.furniture.Count),()=>Run(Move(i,k)),Adult);
                else p.Text(name);
            }
            if(Own(l) && l.furniture.Count<6)
                for(int n=0;n<Items.Length;n++)
                {
                    int k=n;
                    p.Button("Instalar "+Labels[k],Money(sim.economy.Price(Prices[k])),()=>Run(Furnish(i,k)),Adult);
                }
            return p;
        }
    }
}
