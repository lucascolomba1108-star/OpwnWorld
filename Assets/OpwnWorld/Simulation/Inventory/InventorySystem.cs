using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>Buying and owning things: consumables, durable goods and home upgrades, all defined as data.</summary>
    public class InventorySystem
    {
        readonly Simulation sim;
        public InventorySystem(Simulation sim) { this.sim = sim; }

        public List<ItemDef> SoldAt(string placeId)
        {
            var list = new List<ItemDef>();
            var type = sim.content.TypeOf(placeId);
            if (type == null) return list;
            foreach (var item in sim.content.itemList)
                if (type.sells.Contains(item.category)) list.Add(item);
            return list;
        }

        public bool CanBuy(ItemDef item, out string reason)
        {
            reason = "";
            var p = sim.Player;
            if (sim.PlayerAge < item.minAge) { reason = "A partir de " + item.minAge + " anos"; return false; }
            if (item.homeUpgrade)
            {
                var h = sim.HouseholdOf(p);
                if (h != null && h.upgrades.Contains(item.id)) { reason = "Já instalado em casa"; return false; }
            }
            else if (!item.consumable && item.meals == 0 && item.category != "presentes" && p.HasItem(item.id)) { reason = "Você já tem"; return false; }
            double price = sim.economy.Price(item.price);
            if (sim.PlayerMoney < price) { reason = "Faltam " + GameCalendar.Money(price - sim.PlayerMoney); return false; }
            return true;
        }

        public ActionResult Buy(ItemDef item, string placeId)
        {
            if (!CanBuy(item, out string reason)) return ActionResult.Fail(reason);
            var p = sim.Player;
            var snap = Snapshot.Take(sim);
            double price = sim.economy.Price(item.price);
            if (!sim.economy.PlayerPay(price, placeId, item.name)) return ActionResult.Fail("Dinheiro insuficiente.");
            sim.time.Advance(Math.Max(5, item.minutes));
            Receive(item);
            var r = ActionResult.Ok("Comprou " + item.name + ".");
            r.deltas = snap.Diff(sim);
            return r;
        }

        /// <summary>The thing is in the player's hands (bought here or delivered): it goes where it belongs and does what it does.</summary>
        public void Receive(ItemDef item)
        {
            var p = sim.Player;
            var h = sim.HouseholdOf(p);
            if (item.meals > 0 && h != null)
            {
                h.foodStock += item.meals;
                sim.relationships.FamilyReaction(sim.PlayerIsDependent ? 4 : 0);
            }
            else if (item.homeUpgrade && h != null)
            {
                h.upgrades.Add(item.id);
                sim.Log(LogKind.Life, "Melhoria em casa: " + item.name + ".", true);
                sim.relationships.FamilyReaction(sim.PlayerIsDependent ? 6 : 0);
            }
            else if (!item.consumable)
            {
                p.items[item.id] = p.ItemCount(item.id) + 1;
                if (item.price >= 300) sim.Log(LogKind.Life, "Você comprou: " + item.name + ".", true);
            }
            if (item.consumable || !item.homeUpgrade)
            {
                foreach (var kv in item.needs) p.needs.Add(kv.Key, kv.Value);
                foreach (var kv in item.gains)
                {
                    if (Array.IndexOf(Attributes.Keys, kv.Key) >= 0) p.attr.Add(kv.Key, kv.Value);
                    else if (kv.Key != "comfort") p.AddSkill(kv.Key, kv.Value);
                }
            }
        }
    }
}
