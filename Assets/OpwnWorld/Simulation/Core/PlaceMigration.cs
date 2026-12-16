using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Lots of the map that became something else between versions (a second restaurant that is now a jeweller's, a
    /// hotel that is now the seat of the government). A save written before still has the old establishment there: it
    /// is turned into the new one, keeping its account, and whoever worked in a job the new house does not have is let go.
    /// </summary>
    public static class PlaceMigration
    {
        static readonly Dictionary<string, string> Moved = new Dictionary<string, string>
        {
            { "g_chales_laundromat_1", "g_chales_city_hall_1" }, { "g_chales_pizzeria_1", "g_chales_car_dealer_1" },
            { "g_comercial_coworking_2", "g_comercial_parliament_1" }, { "g_comercial_restaurant_2", "g_comercial_jewelry_1" },
            { "g_comercial_tech_2", "g_comercial_central_bank_1" }, { "g_medio_toy_store_1", "g_medio_car_dealer_1" },
            { "g_nobre_hotel_1", "g_nobre_palace_1" }, { "g_nobre_restaurant_2", "g_nobre_jewelry_1" },
            { "g_orla_bar_3", "g_orla_car_dealer_1" }, { "g_orla_hotel_3", "g_orla_city_hall_1" },
            { "g_palmar_salon_1", "g_palmar_jewelry_1" }, { "g_pobre_bar_2", "g_pobre_car_dealer_1" },
            { "g_vilarejo_bookstore_1", "g_vilarejo_city_hall_1" }, { "g_vilarejo_ice_cream_1", "g_vilarejo_car_dealer_1" },
        };

        public static void Apply(Simulation sim)
        {
            bool changed = false;
            var player = sim.Player;
            foreach (var b in sim.state.businesses)
            {
                if (sim.content.places.ContainsKey(b.placeId ?? "") || !Moved.TryGetValue(b.placeId ?? "", out var to)) continue;
                if (!sim.content.places.TryGetValue(to, out var place) || !sim.content.placeTypes.TryGetValue(place.type, out var type)) continue;
                var jobs = new HashSet<string>();
                foreach (var j in type.jobs) jobs.Add(j.profession);
                for (int i = b.employeeIds.Count - 1; i >= 0; i--)
                {
                    var c = sim.GetCharacter(b.employeeIds[i]);
                    if (c?.job == null || c.job.businessId != b.id) { b.employeeIds.RemoveAt(i); continue; }
                    if (jobs.Contains(c.job.professionId)) continue;
                    c.job = null;
                    b.employeeIds.RemoveAt(i);
                    if (c == player) sim.Log(LogKind.Career, b.name + " fechou as portas e você ficou sem o emprego.", true);
                }
                // An owner of what closed keeps what was in the till.
                var owner = sim.GetCharacter(b.ownerId);
                if (owner != null)
                {
                    var acc = sim.GetAccount(b.accountId);
                    if (acc != null && acc.balance > 0) sim.economy.Transfer(acc.id, owner.accountId, acc.balance, "Encerramento: " + b.name);
                    if (owner == player) sim.Log(LogKind.Career, b.name + " deu lugar a " + place.name + ". O que havia no caixa voltou para você.", true);
                }
                if (owner != null || b.ownerId == "gov" != type.publicFunded) b.ownerId = type.publicFunded ? "gov" : "corp";
                b.placeId = to;
                b.name = place.name;
                b.quality = 1f; b.wageFactor = 1f; b.marketing = 0; b.upgradeLevel = 0; b.manualHiring = false;
                b.extraSlots = new Dictionary<string, int>();
                b.rivalId = ""; b.warSeasons = 0; b.pressure = 0; b.matching = false;
                changed = true;
            }
            var meta = sim.state.meta;
            if (meta.locationPlaceId != null && Moved.TryGetValue(meta.locationPlaceId, out var here)) meta.locationPlaceId = here;
            if (changed) sim.Reindex();
        }
    }
}
