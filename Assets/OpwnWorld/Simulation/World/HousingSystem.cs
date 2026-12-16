using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>Where the player lives: the family home as a dependent, or a rented place of their own.</summary>
    public class HousingSystem
    {
        readonly Simulation sim;
        public HousingSystem(Simulation sim) { this.sim = sim; }

        public string PlayerHome => sim.HouseholdOf(sim.Player)?.homePlaceId ?? "";

        public List<PlaceDef> Rentables()
        {
            var list = new List<PlaceDef>();
            foreach (var p in sim.content.placeList) if (p.rentable) list.Add(p);
            return list;
        }

        public bool IsVacant(PlaceDef place)
        {
            foreach (var h in sim.state.households)
                if (h.homePlaceId == place.id && h.memberIds.Count > 0) return false;
            return true;
        }

        public bool CanRent(PlaceDef place, out string reason)
        {
            reason = "";
            if (PlayerHome == place.id) { reason = "Você já mora aqui"; return false; }
            if (sim.PlayerAge < 18) { reason = "Apenas maiores de 18 anos"; return false; }
            if (sim.bank.Owns(place.id)) { reason = "Este imóvel é seu: mude-se sem pagar aluguel"; return false; }
            if (!IsVacant(place)) { reason = "Imóvel ocupado"; return false; }
            double deposit = sim.economy.Price(place.rent) * 2;
            if (sim.PlayerMoney < deposit) { reason = "Precisa de " + GameCalendar.Money(deposit) + " (caução + 1º aluguel)"; return false; }
            return true;
        }

        public ActionResult Rent(PlaceDef place)
        {
            if (!CanRent(place, out string reason)) return ActionResult.Fail(reason);
            var p = sim.Player;
            double first = sim.economy.Price(place.rent) * 2;
            if (!sim.economy.PlayerPay(first, "imobiliaria", "Caução e aluguel: " + place.name)) return ActionResult.Fail("Dinheiro insuficiente.");
            Settle(place, place.rent);
            p.needs.Add("happiness", 10);
            sim.Log(LogKind.Life, "Você se mudou para " + place.name + " e agora paga as próprias contas (aluguel de " + GameCalendar.Money(sim.economy.Price(place.rent)) + ").", true);
            return ActionResult.Ok("Mudança feita! Bem-vindo ao seu novo lar.");
        }

        /// <summary>
        /// The player's household takes a home (rented, or their own with rent 0): a dependent leaves the family and
        /// starts a household; whoever already heads one moves it whole.
        /// </summary>
        public void Settle(PlaceDef place, double rent)
        {
            var p = sim.Player;
            var old = sim.HouseholdOf(p);
            bool wasDependent = sim.PlayerIsDependent;
            if (old != null && wasDependent) old.memberIds.Remove(p.id);
            HouseholdState h;
            if (old != null && !wasDependent)
            {
                h = old;   // already head of a household: the whole household moves
            }
            else
            {
                h = new HouseholdState { id = sim.NewId("hh"), name = "Casa de " + p.firstName, accountId = p.accountId, foodStock = 6 };
                h.memberIds.Add(p.id);
                sim.Register(h);
                p.householdId = h.id;
            }
            h.homePlaceId = place.id;
            h.rent = rent;
            sim.economy.WriteRent(h);   // a new contract is written at today's index
            h.upgrades.Clear();
            p.homePlaceId = place.id;
            sim.family.OnPlayerMoved(old);
            sim.furniture.OnPlayerMoved();
        }

        /// <summary>Dependent adults can chip in at home: money goes to the family account.</summary>
        public ActionResult Contribute(double amount)
        {
            var p = sim.Player;
            var h = sim.HouseholdOf(p);
            if (h == null || !sim.PlayerIsDependent) return ActionResult.Fail("Você já paga as próprias contas.");
            amount = sim.economy.Price(amount);
            if (!sim.economy.Transfer(p.accountId, h.accountId, amount, "Ajuda em casa")) return ActionResult.Fail("Dinheiro insuficiente.");
            sim.relationships.FamilyReaction((float)Math.Min(8, 1.5 + amount / sim.economy.Price(15)));
            p.attr.Add("reputation", 0.3f);
            sim.Log(LogKind.Money, "Você ajudou nas contas de casa com " + GameCalendar.Money(amount) + ".");
            return ActionResult.Ok("Sua família agradece: " + GameCalendar.Money(amount) + " para as contas de casa.");
        }
    }
}
