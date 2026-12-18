using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public sealed class DevelopmentState
    {
        public List<CityLot> lots = new List<CityLot>();
        public long lastDay = -1, nextExpansion = -1;
        public string builder = "";
        public int revision, publicWorks;
    }

    public sealed class CityLot
    {
        public int site, floors=1, design, color, plan, progress;
        public string owner="", contractor="", tenant="", worker="";
        public bool accessible;
        public string lender="";
        public double debt;
        public double budget, paid, rent, receipts;
        public List<string> furniture = new List<string>();
        public string Id => "urban_"+site;
        public int Duration => 2+floors;
        public bool Ready => progress>=Duration;
        public bool Started => budget>0;
        public string Stage => Ready ? "Entregue" : !Started ? "Terreno" :
            progress==0 ? "Fundação" : progress<=floors ? "Estrutura" : "Acabamento";
    }

    // Surveyed 8 x 7 lots. Stable indices are part of the save format.
    public sealed partial class Development : IInteractionProvider
    {
        public static readonly int[] X={339,105,308,354,124,344,604,375,612,311,361};
        public static readonly int[] Z={516,200,86,247,264,62,226,62,95,550,550};
        public static readonly string[] Names={"Riverside","Maple Grove Sul","Oldtown Oeste","Centro","Maple Grove Norte",
            "Oldtown Central","Golden Hills","Oldtown Leste","Hillcrest","Northfield Oeste","Northfield Leste"};
        public static readonly string[] Uses={"Residencial","Escritório","Galeria"};
        public static readonly string[] Walls={"#E6CEAB","#9B493C","#67908F","#374A60","#F0EEE3"};
        public static readonly string[] Finishes={"Areia","Terracota","Sálvia","Ardósia","Marfim"};
        public static readonly string[] Items={"sofa","desk","bookshelf","bed","fridge","table","shower","plant","tv","counter","shelf","chair"};
        public static readonly string[] Labels={"Sofá","Escrivaninha","Estante","Cama","Geladeira","Mesa","Chuveiro","Planta","Televisão","Balcão","Gôndola","Cadeira"};
        static readonly int[] Prices={230,145,125,215,255,132,170,32,190,210,120,48};
        readonly Simulation sim;
        public Development(Simulation sim) { this.sim=sim; }
        public DevelopmentState State => sim.state.development;
        public CityLot At(int site) => State.lots.Find(x=>x.site==site);
        public bool Own(CityLot lot) => lot!=null && lot.owner==sim.Player.id;
        bool Adult => sim.PlayerAge>=18 && sim.Player.alive && !sim.state.meta.gameOver && !sim.crime.Inside;
        public double Land(int i) => sim.economy.Price(850+180*i+(i==3||i==6?1800:0));
        public double Quote(CityLot l) => sim.economy.Price(850+l.floors*(940+l.design*140)+l.plan*145);
        public double Fee => sim.economy.Price(320);
        bool Spend(double cost,string memo) => sim.economy.Transfer(sim.Player.accountId,sim.economy.Treasury.id,cost,memo);
        static ActionResult Fail(string message) => ActionResult.Fail(message);
        public ActionResult Register()
        {
            if(!Adult || State.builder!="" || !Spend(Fee,"Registro da construtora")) return Fail("É preciso ter 18 anos e saldo para o registro.");
            State.builder=sim.Player.id;
            return ActionResult.Ok("Construtora registrada. Escolha um terreno.");
        }

        public ActionResult Buy(int i)
        {
            if(!Adult || i<0 || i>=X.Length || At(i)!=null || !Spend(Land(i),"Compra de terreno"))
                return Fail("Verifique a idade, a disponibilidade do lote e o saldo.");
            State.lots.Add(new CityLot{site=i,owner=sim.Player.id});
            Refresh();
            return ActionResult.Ok("Terreno adquirido em "+Names[i]+".");
        }

        public ActionResult Edit(int i,int floors,int design,int color,int plan)
        {
            var l=At(i);
            if(!Adult || !Own(l) || l.Started || floors<1 || floors>6 || design<0 || design>=Uses.Length ||
               color<0 || color>=Walls.Length || plan<0 || plan>1) return Fail("Projeto indisponível.");
            l.floors=floors; l.design=design; l.color=color; l.plan=plan;
            return ActionResult.Ok("Projeto atualizado.");
        }

        public ActionResult Start(int i)
        {
            var l=At(i);
            if(!Adult || !Own(l) || l.Started || State.builder!=sim.Player.id) return Fail("Registre a construtora e escolha um lote próprio.");
            if(!Fund(l,sim.Player.accountId)) return Fail("Saldo insuficiente para reservar o orçamento da obra.");
            Refresh();
            return ActionResult.Ok("Orçamento reservado. Entrega em "+l.Duration+" dias.");
        }

        bool Fund(CityLot l,string account)
        {
            double cost=Quote(l);
            var payer=sim.GetAccount(account);
            if(payer==null || payer.balance<cost) return false;
            var escrow=sim.economy.CreateAccount("construction",l.Id,"Obra em "+Names[l.site],0);
            if(!sim.economy.Transfer(account,escrow.id,cost,"Orçamento de construção")) return false;
            l.contractor=escrow.id;
            l.budget=cost;
            return true;
        }

        bool PublicFund(CityLot l)
        {
            if(Fund(l,sim.economy.Treasury.id)) return true;
            // A local firm can advance capital against future rents.
            double minimum=Quote(l)*1.5;
            AccountState bank=null;
            foreach(var b in sim.state.businesses)
            {
                var a=sim.GetAccount(b.accountId);
                if(a!=null && a.balance>minimum) { minimum=a.balance; bank=a; }
            }
            if(bank==null || !Fund(l,bank.id)) return false;
            l.lender=bank.id;
            l.debt=MathUtil.Round2(l.budget*1.05);
            return true;
        }

        BusinessState Supplier(CityLot l)
        {
            var list=sim.state.businesses;
            for(int n=0;n<list.Count;n++)
            {
                var b=list[(l.site*13+l.progress+n)%list.Count];
                if(b.employeeIds.Count>0 && b.accountId!=l.contractor && sim.GetAccount(b.accountId)!=null) return b;
            }
            return null;
        }

        bool BuildDay(CityLot l)
        {
            var supplier=Supplier(l);
            if(supplier==null) return false;
            var reserve=sim.GetAccount(l.contractor);
            if(reserve==null || reserve.balance<=0) return false;
            double step=l.progress==l.Duration-1?reserve.balance:MathUtil.Round2(l.budget/l.Duration);
            var worker=sim.GetCharacter(supplier.employeeIds[l.progress%supplier.employeeIds.Count]);
            double wage=worker!=null && worker.alive ? MathUtil.Round2(step*.32):0;
            if(wage>0 && sim.economy.Transfer(reserve.id,worker.accountId,wage,"Turno na obra")) l.worker=worker.id;
            else wage=0;
            sim.economy.Transfer(reserve.id,supplier.accountId,step-wage,"Materiais e serviços");
            l.paid=MathUtil.Round2(l.paid+step);
            l.progress++;
            if(l.Ready)
            {
                if(l.owner=="city")
                    l.furniture.AddRange(l.design==0?new[]{"bed","table","sofa","fridge"}:new[]{"desk","bookshelf","chair","plant"});
                sim.Log(LogKind.Life,Uses[l.design]+" em "+Names[l.site]+" abriu as portas.",true);
                if(Own(l)) sim.legacy.Record("Entregou o prédio de "+Names[l.site],l.worker,l.Id);
            }
            return true;
        }

        public ActionResult Furnish(int i,int index)
        {
            var l=At(i);
            if(!Adult || !Own(l) || !l.Ready || index<0 || index>=Items.Length || l.furniture.Count>=6) return Fail("Móvel indisponível.");
            var vendor=Supplier(l);
            if(vendor==null || !sim.economy.Transfer(sim.Player.accountId,vendor.accountId,sim.economy.Price(Prices[index]),"Mobiliário"))
                return Fail("Sem saldo ou fornecedor.");
            l.furniture.Add(Items[index]);
            Refresh();
            return ActionResult.Ok("Móvel entregue no térreo.");
        }

        public ActionResult ImproveAccess(int i)
        {
            var l=At(i);
            if(l==null || !l.Ready || l.accessible || !Adult ||
                !(Own(l) || l.owner=="city" && sim.state.legacy.group==1)) return Fail("Projeto indisponível.");
            var supplier=Supplier(l);
            if(supplier==null || !sim.economy.Transfer(sim.Player.accountId,supplier.accountId,sim.economy.Price(125),"Acesso ampliado"))
                return Fail("Sem saldo ou fornecedor.");
            l.accessible=true;
            Refresh();
            sim.legacy.Record("Ampliou a entrada em "+Names[i],"",l.Id);
            return ActionResult.Ok("Entrada ampliada para três metros.");
        }

        public ActionResult Move(int i,int slot)
        {
            var l=At(i);
            if(!Adult || !Own(l) || !l.Ready || slot<0 || slot>=l.furniture.Count || l.furniture.Count<2)
                return Fail("Móvel indisponível.");
            int next=(slot+1)%l.furniture.Count;
            var old=l.furniture[slot];
            l.furniture[slot]=l.furniture[next];
            l.furniture[next]=old;
            Refresh();
            return ActionResult.Ok("Posições trocadas.");
        }

        // Lease whole buildings to employers for staff housing, offices or retail.
        // Tenants must be solvent and cannot lease two buildings at once.
        void Lease(CityLot l)
        {
            if(l.furniture.Count<2) return;
            double rent=sim.economy.Price((85+45*l.floors+12*l.furniture.Count)*(1+.1*l.design));
            var to=l.owner=="city"?sim.economy.Treasury:sim.GetAccount(sim.GetCharacter(l.owner)?.accountId);
            if(to==null) return;
            foreach(var b in sim.state.businesses)
            {
                if(l.tenant!="" && l.tenant!=b.id || b.ownerId==l.owner || b.employeeIds.Count==0 ||
                    State.lots.Exists(p=>p!=l && p.tenant==b.id)) continue;
                var a=sim.GetAccount(b.accountId);
                if(a==null || a.id==l.lender || a.balance<rent*4 || !sim.economy.Transfer(a.id,to.id,rent,"Locação em "+Names[l.site])) continue;
                l.tenant=b.id; l.rent=rent; l.receipts=MathUtil.Round2(l.receipts+rent);
                double payment=Math.Min(l.debt,MathUtil.Round2(.8*rent));
                if(payment>0 && sim.economy.Transfer(to.id,l.lender,payment,"Financiamento urbano"))
                    l.debt=MathUtil.Round2(l.debt-payment);
                b.weekCosts+=rent;
                return;
            }
            l.tenant=""; l.rent=0;
        }

        // Occupancy is bounded by the building size. Employment and legal home stay unchanged.
        public CityLot Assignment(CharacterState c)
        {
            if(c.job==null || c==sim.Player || State.lots.Count==0) return null;
            foreach(var l in State.lots)
            {
                if(l.tenant=="" || l.tenant!=c.job.businessId || !l.Ready) continue;
                var business=sim.GetBusiness(l.tenant);
                int index=business?.employeeIds.IndexOf(c.id)??-1;
                if(index>=0 && index<l.floors*2) return l;
            }
            return null;
        }

        public void Day(long day)
        {
            if(day<=State.lastDay || sim.state.meta.gameOver) return;
            State.lastDay=day;
            bool changed=false;
            foreach(var l in State.lots)
            {
                if(l.Started && !l.Ready) changed|=BuildDay(l);
                else if(l.Ready && day%GameCalendar.DaysPerSeason==0) Lease(l);
            }
            if(State.nextExpansion<0) State.nextExpansion=day+GameCalendar.DaysPerSeason-1;
            if(day>=State.nextExpansion)
            {
                State.nextExpansion=day+GameCalendar.DaysPerSeason;
                int occupied=State.lots.FindAll(l=>l.tenant!="").Count;
                int demand=Math.Min(7,1+sim.state.households.Count/45+occupied);
                if(State.publicWorks<demand && !State.lots.Exists(l=>l.owner=="city" && !l.Ready))
                {
                    for(int j=0;j<X.Length;j++)
                    {
                        int i=(j*3+1)%X.Length;
                        if(At(i)!=null || i==0 || i==3) continue;
                        var l=new CityLot{site=i,owner="city",design=j%3,color=j%Walls.Length,floors=1+j%4,plan=j%2};
                        if(!PublicFund(l)) break;
                        State.lots.Add(l); State.publicWorks++; changed=true;
                        sim.phone.AddNews("Nova obra em "+Names[i],Uses[l.design]+" com "+l.floors+" piso(s). Acompanhe em Notícias.");
                        break;
                    }
                }
            }
            if(changed) Refresh();
        }

        void Refresh()
        {
            State.revision++;
            sim.world.ApplyDevelopment(State);
        }

        public void Collect(InteractionTarget target,List<InteractionOption> into)
        {
            var l=State.lots.Find(x=>x.Id==target.placeId);
            if(l!=null && target.kind!=TargetKind.Npc)
                into.Add(new InteractionOption{ id="urban_project",label="Prédio de "+Names[l.site],page=()=>Project(l.site) });
        }
    }
}
