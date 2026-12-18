using System;
using System.Collections.Generic;
using static OpwnWorld.Sim.GameCalendar;

namespace OpwnWorld.Sim
{
    public sealed class CropSpec
    {
        public readonly string id,name;
        public readonly int season,days,regrow,kg,life;
        public readonly double price;
        CropSpec(string id,string name,int season,int days,int regrow,int kg,int life,double price)
        {
            this.id=id;this.name=name;this.season=season;this.days=days;this.regrow=regrow;
            this.kg=kg;this.life=life;this.price=price;
        }
        public static readonly CropSpec[] All={
            new CropSpec("wheat","Trigo",4,4,0,155,0,1.46),
            new CropSpec("beans","Vagem",1,3,0,85,0,3.4),
            new CropSpec("coffee","Café",1,7,5,53,0,8.75),
            new CropSpec("cane","Cana",2,5,4,270,5,1.11),
            new CropSpec("greens","Hortaliças",3,2,0,67,2,3.4),
            new CropSpec("orange","Laranja",1,6,4,84,4,3.45),
            new CropSpec("banana","Banana",2,5,3,78,3,3.62),
            new CropSpec("grape","Uva",4,6,4,49,3,6.8)
        };
        public static CropSpec Get(string key)=>Array.Find(All,c=>c.id==key);
    }

    public class FieldBatch
    {
        public string item;
        public int kg,quality,humidity;
        public long harvested,expires;
    }

    public class NorthField
    {
        public int index;
        public long leaseEnd=-1,ready,watered=-1;
        public bool Owned=>leaseEnd<0;
        public string crop="";
        public int quality=75,parts;
        public bool fertilized,prepared,pruned;
        public int Portion(CropSpec spec)=>spec.kg*quality/100/2;
        public string Name=>index==0?"Talhão oeste":"Talhão leste";
        public void Clear()
        {
            crop=""; quality=75; parts=0; ready=0; watered=-1;
            fertilized=prepared=pruned=false;
        }
    }

    public partial class FarmPlot
    {
        public List<NorthField> fields=new List<NorthField>();
        public List<FieldBatch> batches=new List<FieldBatch>();
        public Dictionary<string,int> seedBags=new Dictionary<string,int>();
        public int spoiledKg;
        public int Stored(string item=null)
        {
            int result=0;
            foreach(var batch in batches) if(item==null || batch.item==item) result+=batch.kg;
            return result;
        }
        public int Used=>eggs.Count+wool+20*meals+corn+soy+Stored()+juice+flour+Milk+Cheese+mango;
        public void SettleNorth(Simulation sim,long yesterday)
        {
            foreach(var field in fields)
            {
                if(!field.Owned && field.leaseEnd<=sim.Today)
                {
                    sim.Notify(field.Name+" · arrendamento encerrado. Estoque preservado.");
                    continue;
                }
                if(!field.Owned && field.leaseEnd==sim.Today+1) sim.Notify(field.Name+" · último dia de arrendamento.");
                if(field.crop=="") continue;
                if(field.ready>=sim.Today && field.watered!=yesterday)
                {
                    if(FarmLogistics.Rain(yesterday)) field.quality=Math.Min(100,field.quality+4);
                    else if(FarmLogistics.Drought(yesterday)) field.quality=Math.Max(45,field.quality-6);
                }
                if(field.ready==sim.Today) sim.Notify(field.Name+" · "+CropSpec.Get(field.crop).name+" disponível.");
            }
            fields.RemoveAll(q=>!q.Owned && q.leaseEnd<=sim.Today);
            foreach(var lot in batches)
            {
                if(lot.expires<0 || lot.expires>sim.Today) continue;
                MoveCost(lot.item,null,lot.kg,Stored(lot.item));
                spoiledKg+=lot.kg;
                sim.Notify(CropSpec.Get(lot.item).name+" · perda de "+lot.kg+" kg por validade.");
                lot.kg=0;
            }
            batches.RemoveAll(q=>q.kg<=0);
        }
    }

    partial class FarmInteractions
    {
        delegate void FieldCommand(string key,string title,string detail,string verb,int minutes,double cost,Action apply);
        void North(FarmPlot p,int index,FieldCommand add,Action<string,string> info)
        {
            long day=sim.Today;
            double Price(double amount)=>sim.economy.Price(amount);
            var field=p.fields.Find(x=>x.index==index);
            string prefix="field"+index+"_";
            void Offer(string id,string title,string detail,string verb,int minutes,double cost,Action execute)=>
                add(prefix+id,title,detail,verb,minutes,Price(cost),execute);
            if(field==null)
            {
                Offer("buy","Comprar 560 m²","Posse permanente · revenda com terra livre","Assinando",25,475,
                    ()=>p.fields.Add(new NorthField {index=index}));
                Offer("lease","Arrendar 560 m²","14 dias · plantas não colhidas ficam no terreno","Assinando",20,95,
                    ()=>p.fields.Add(new NorthField {index=index,leaseEnd=day+14}));
                return;
            }
            string account="field"+index;
            info(field.Name+" · 560 m²",field.Owned?"Terra própria":"Devolver em "+FormatDay(field.leaseEnd));
            if(!field.Owned && field.leaseEnd-day<=7)
                Offer("renew","Renovar por 14 dias","Prorroga o contrato atual","Assinando",15,95,()=>field.leaseEnd+=14);
            if(field.crop=="")
            {
                if(field.Owned)
                {
                    double amount=Price(355);
                    Offer("sell","Revender terra vazia","Receber "+Money(amount)+" · encerra o preparo","Assinando",30,0,()=>{
                        sim.economy.Transfer(sim.state.economy.worldAccountId,sim.Player.accountId,amount,"Revenda de terra");
                        p.Entry(day,"Revenda de terra",0,amount);
                        p.costs-=amount;
                        p.MoveCost(account,null);
                        p.fields.Remove(field);
                    });
                }
                if(!field.prepared)
                    Offer("till","Preparar com trator","Aumenta a qualidade inicial em 10 pontos","Arando",40,24,()=>field.prepared=true);
                foreach(var spec in CropSpec.All)
                {
                    if(!field.Owned && day+spec.days>=field.leaseEnd) continue;
                    bool saved=p.seedBags.TryGetValue(spec.id,out int n) && n>0;
                    bool seasonal=SeasonOf(day)==spec.season;
                    string label=saved?"Sementes guardadas":spec.regrow>0?"Mudas":"Sementes";
                    Offer("sow_"+spec.id,"Plantar "+spec.name,label+" · "+spec.days+" d · melhor época "+SeasonName(spec.season)+
                        (spec.regrow>0?" · rebrota a cada "+spec.regrow+" d":""),"Plantando",45,saved?0:spec.regrow>0?88:32,()=>{
                            if(saved) { p.seedBags[spec.id]--; p.MoveCost(spec.id+"Seed",account); }
                            field.crop=spec.id; field.ready=day+spec.days;
                            field.quality=65+(field.prepared?10:0)+(seasonal?10:0);
                        });
                }
                return;
            }
            var crop=CropSpec.Get(field.crop);
            int portion=field.Portion(crop);
            info(crop.name+" · "+field.quality+"% de qualidade",(2-field.parts)*portion+" kg · "+FormatDay(field.ready));
            if(day<field.ready)
            {
                if(!field.fertilized)
                    Offer("fertilize","Adubar","Até +10 pontos de qualidade","Adubando",20,14,()=>{
                        field.quality=Math.Min(100,field.quality+10);field.fertilized=true;
                    });
                if(crop.regrow>0 && !field.pruned)
                    Offer("prune","Podar","Até +8 pontos de qualidade","Podando",25,0,()=>{
                        field.quality=Math.Min(100,field.quality+8);field.pruned=true;
                    });
                if(field.watered!=day && !FarmLogistics.Rain(day))
                    Offer("water","Regar","Até +5 pontos de qualidade · evita estresse hídrico","Regando",20,7,()=>{
                        field.quality=Math.Min(100,field.quality+5);field.watered=day;
                    });
            }
            else if(p.Used+portion>p.Capacity) info("Armazém cheio","Libere espaço para "+portion+" kg.");
            else
                Offer("harvest","Colher faixa "+(field.parts+1)+" / 2",portion+" kg · "+crop.name,"Colhendo",35,0,()=>{
                    p.MoveCost(account,crop.id,1,2-field.parts);
                    p.batches.Add(new FieldBatch{item=crop.id,quality=field.quality,kg=portion,harvested=day,
                        humidity=FarmLogistics.Rain(day)?22:13,expires=crop.life==0?-1:day+crop.life+(p.coldStore?4:0)});
                    if(++field.parts!=2) return;
                    field.Clear();
                    if(crop.regrow>0) {field.crop=crop.id;field.ready=day+crop.regrow;}
                });
            if(crop.regrow>0 && field.parts==0)
                Offer("clear","Retirar plantas","Encerra as safras futuras desta cultura e libera a terra","Removendo",35,0,()=>{
                    field.Clear();p.MoveCost(account,null);
                });
        }
    }
}
