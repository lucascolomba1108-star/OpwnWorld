using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public class VehicleDef
    {
        public string id, name;
        public string kind = "car";            // bike | moped | car
        public float price;                    // at price index 1
        public float weeklyCost;               // insurance, tax and upkeep, paid once per season
        public float tripCost;                 // fuel or charging for one trip between districts
        public int tripMinutes = 15;           // one trip between districts
        public int minAge = 18;
        public bool license;                   // needs a driving licence
        public float status;                   // how much it impresses: a little happiness and reputation every week
        public float wear = 0.4f;              // condition lost per trip
        public string tier = "medio";          // popular | medio | luxo: which dealers carry it
    }

    /// <summary>What the car shops of a neighbourhood sell: used and cheap where money is short, the expensive ones where it is not.</summary>
    public class DealerTierDef
    {
        public string sector = "";
        public List<string> tiers = new List<string>();
    }

    public class VehicleFile
    {
        public List<VehicleDef> vehicles = new List<VehicleDef>();
        public List<DealerTierDef> dealers = new List<DealerTierDef>();
    }

    public class VehicleState
    {
        public string id = "", defId = "";
        public float condition = 100;          // 0..100
        public int paint, rims; // zero preserves factory finish in existing saves
        public bool dented, uninsured;
        public double claim;
        public long boughtDay;
        public int trips;
        public bool broken;                    // does not run until repaired
        public int fuelTrips;                  // trips already paid for at the pump
    }

    /// <summary>What the player owns to get around, and the licence to drive it.</summary>
    public class GarageState
    {
        public List<VehicleState> vehicles = new List<VehicleState>();
        public string activeId = "";
        public bool license;
        public int lessons;
        public double lastWeeklyCost;
    }

    /// <summary>
    /// The player's vehicles: buying and selling, the driving licence, fuel, weekly upkeep, wear and repairs.
    /// A vehicle replaces the bus between districts: faster, no walk to the stop, but it costs every week.
    /// </summary>
    public class VehicleSystem : IInteractionProvider
    {
        readonly Simulation sim;
        public VehicleSystem(Simulation sim) { this.sim = sim; }

        public const int LessonsNeeded = 4, LessonMinutes = 60, LicenseAge = 16;
        /// <summary>Price of one driving lesson, at price index 1.</summary>
        public const float LessonPrice = 30;
        public const string Dealer = "concessionaria", Fuel = "posto_combustivel", Garage = "oficina";

        GarageState G => sim.state.garage;
        CharacterState P => sim.Player;

        public VehicleDef Def(VehicleState v) => v != null && sim.content.vehicles.TryGetValue(v.defId, out var d) ? d : null;
        public IList<VehicleState> Owned => G.vehicles;
        public bool HasLicense => G.license;

        public VehicleState Find(string id)
        {
            foreach (var v in G.vehicles) if (v.id == id) return v;
            return null;
        }

        /// <summary>The vehicle the player uses; when none was chosen, the fastest one that runs.</summary>
        public VehicleState Active
        {
            get
            {
                var chosen = Find(G.activeId);
                if (chosen != null && CanUse(chosen, out _)) return chosen;
                VehicleState best = null;
                foreach (var v in G.vehicles)
                    if (CanUse(v, out _) && (best == null || Def(v).tripMinutes < Def(best).tripMinutes)) best = v;
                return best;
            }
        }

        public bool CanUse(VehicleState v, out string reason)
        {
            reason = "";
            var def = Def(v);
            if (def == null) { reason = "Indisponível"; return false; }
            if (v.broken) { reason = "Quebrado: precisa de conserto"; return false; }
            if (def.license && !G.license) { reason = "Exige carteira de motorista"; return false; }
            if (sim.PlayerAge < def.minAge) { reason = "A partir de " + def.minAge + " anos"; return false; }
            return true;
        }

        /// <summary>What a vehicle costs new today: most of them come from abroad, so the exchange rate is in the price.</summary>
        public double ListPrice(VehicleDef def) => Math.Round(sim.economy.Price(def.price) * (def.kind == "bike" ? 1f : sim.macro.Group("imports")));

        public double FuelCost(VehicleDef def) => MathUtil.Round2(sim.economy.Price(def.tripCost) * sim.macro.Group("fuel"));

        /// <summary>Trips one fill-up at the pump pays for.</summary>
        public const int TankTrips = 14;

        /// <summary>The vehicle for a trip right now, or null when the player has none that runs or cannot pay the fuel.</summary>
        public VehicleState ForTrip()
        {
            var v = Active;
            return v != null && (v.fuelTrips > 0 || sim.PlayerMoney >= FuelCost(Def(v))) ? v : null;
        }

        /// <summary>Does the player own what an activity asks for ("" nothing, "any" a vehicle, "motor" one that takes fuel)?</summary>
        public bool Meets(string requirement)
        {
            if (string.IsNullOrEmpty(requirement)) return true;
            foreach (var v in G.vehicles)
            {
                var def = Def(v);
                if (def != null && (requirement != "motor" || def.kind != "bike")) return true;
            }
            return false;
        }

        VehicleState ActiveOrFirst(bool motor)
        {
            var chosen = Find(G.activeId);
            if (chosen != null && (!motor || Def(chosen)?.kind != "bike")) return chosen;
            foreach (var v in G.vehicles) if (!motor || Def(v)?.kind != "bike") return v;
            return null;
        }

        /// <summary>Filling up at the pump (the activity already charged for it): the next trips need no stop for fuel.</summary>
        public void Refuel()
        {
            var v = ActiveOrFirst(true);
            if (v != null) v.fuelTrips = TankTrips;
        }

        /// <summary>Washing, calibrating, a full service: condition back up (a full service also repairs).</summary>
        public void Care(float amount)
        {
            var v = ActiveOrFirst(false);
            if (v == null) return;
            if (v.dented && amount < 100f) return;
            if (amount >= 100f) v.claim = 0;
            v.condition = MathUtil.Clamp100(v.condition + amount);
            if (amount >= 100f) v.broken = v.dented = false;
        }

        /// <summary>
        /// Accounts for one trip between districts: fuel, wear and what the ride does to the rider. Returns false when
        /// the vehicle breaks down on the way (the trip then continues by other means).
        /// </summary>
        public bool UseForTrip(VehicleState v)
        {
            var def = Def(v);
            if (def == null) return false;
            double fuel = FuelCost(def);
            if (v.fuelTrips > 0) v.fuelTrips--;
            else if (fuel > 0 && !sim.economy.PlayerPay(fuel, Fuel, def.kind == "bike" ? "Recarga" : "Combustível")) return false;
            v.trips++;
            v.condition = MathUtil.Clamp100(v.condition - def.wear);
            if (def.kind == "bike" && def.tripCost <= 0) { P.attr.Add("fitness", 0.12f); P.needs.Add("energy", -3); }
            if (v.condition < 40 && sim.Rng.Chance((40f - v.condition) / 120f))
            {
                v.broken = true;
                P.needs.Add("stress", 8);
                sim.Log(LogKind.Life, "Seu veículo (" + def.name + ") quebrou no caminho. Leve à oficina para consertar.", true);
                return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ licence

        public bool CanTakeLesson(out string reason)
        {
            reason = "";
            if (G.license) { reason = "Você já tem a carteira"; return false; }
            if (sim.PlayerAge < LicenseAge) { reason = "A partir de " + LicenseAge + " anos"; return false; }
            if (sim.PlayerMoney < sim.economy.Price(LessonPrice)) { reason = "Precisa de " + GameCalendar.Money(sim.economy.Price(LessonPrice)); return false; }
            return true;
        }

        public ActionResult TakeLesson()
        {
            if (!CanTakeLesson(out string reason)) return ActionResult.Fail(reason);
            if (!sim.economy.Transfer(P.accountId, sim.state.economy.treasuryAccountId, sim.economy.Price(LessonPrice), "Aula de direção")) return ActionResult.Fail("Dinheiro insuficiente.");
            sim.time.Advance(LessonMinutes, sim.activities.Get("study_home"));
            G.lessons++;
            if (G.lessons < LessonsNeeded) return ActionResult.Ok("Aula concluída: " + G.lessons + " de " + LessonsNeeded + ".");
            G.license = true;
            P.needs.Add("happiness", 8);
            sim.Log(LogKind.Life, "Você passou no exame e tirou a carteira de motorista!", true);
            return ActionResult.Ok("Aprovado! Você agora tem carteira de motorista.");
        }

        // ------------------------------------------------------------------ buying, selling, repairs

        public bool CanBuy(VehicleDef def, out string reason)
        {
            reason = "";
            if (sim.PlayerAge < def.minAge) { reason = "A partir de " + def.minAge + " anos"; return false; }
            if (def.license && !G.license) { reason = "Exige carteira de motorista"; return false; }
            foreach (var v in G.vehicles) if (v.defId == def.id) { reason = "Você já tem um"; return false; }
            if (DealerFor(def) == null) { reason = "À venda em " + WhereSold(def); return false; }
            double price = ListPrice(def);
            if (sim.PlayerMoney < price) { reason = "Precisa de " + GameCalendar.MoneyShort(price); return false; }
            return true;
        }

        public ActionResult Buy(VehicleDef def)
        {
            if (!CanBuy(def, out string reason)) return ActionResult.Fail(reason);
            if (!sim.economy.PlayerPay(ListPrice(def), DealerFor(def).id, "Compra: " + def.name)) return ActionResult.Fail("Dinheiro insuficiente.");
            var v = new VehicleState { id = sim.NewId("veh"), defId = def.id, boughtDay = sim.Today };
            G.vehicles.Add(v);
            G.activeId = v.id;
            P.needs.Add("happiness", 6 + def.status);
            sim.Log(LogKind.Life, "Você comprou: " + def.name + ".", true);
            return ActionResult.Ok(def.name + " é seu. Use-o para ir a outros bairros sem depender do ônibus.");
        }

        // ------------------------------------------------------------------ car shops

        public static string TierName(string tier) => tier == "popular" ? "populares e usados" : tier == "luxo" ? "de luxo" : "novos de linha";

        /// <summary>What a car shop sells: it depends on the neighbourhood it stands in.</summary>
        public List<string> TiersAt(PlaceDef place)
        {
            if (place != null && place.type == "car_dealer" && sim.content.dealerTiers.TryGetValue(place.district, out var tiers)) return tiers;
            return new List<string> { "popular", "medio" };
        }

        string PlayerTown { get { string d = sim.state.meta.districtId; return string.IsNullOrEmpty(d) ? sim.content.world.startDistrict : d; } }

        /// <summary>A shop of the town the player is in that sells this model, or null.</summary>
        public PlaceDef DealerFor(VehicleDef def)
        {
            foreach (var place in sim.content.placeList)
                if (place.type == "car_dealer" && !place.offMap && sim.world.DistrictOf(place.id) == PlayerTown && TiersAt(place).Contains(def.tier)) return place;
            return null;
        }

        /// <summary>Where a model can be found, for whoever is in the wrong town.</summary>
        public string WhereSold(VehicleDef def)
        {
            var names = new List<string>();
            foreach (var place in sim.content.placeList)
                if (place.type == "car_dealer" && !place.offMap && TiersAt(place).Contains(def.tier))
                    names.Add(place.name + " (" + sim.travel.DistrictName(sim.world.DistrictOf(place.id)) + ")");
            return names.Count > 0 ? string.Join(", ", names) : "nenhuma loja";
        }

        public void Collect(InteractionTarget target, List<InteractionOption> into)
        {
            if (target.kind != TargetKind.Place || !sim.content.places.TryGetValue(target.placeId ?? "", out var place)) return;
            if (place.type == "garage")
            {
                foreach (var car in Owned)
                {
                    var def = Def(car);
                    if (def?.kind != "car") continue;
                    into.Add(new InteractionOption
                    {
                        id = "auto_shop_" + car.id, label = "Oficina · " + def.name,
                        detail = (car.broken ? "Quebrado" : "Estado " + (int)car.condition + "%") + " · Conserto, pintura e rodas",
                        execute = () => ActionResult.Ok("Oficina encerrada.")
                    });
                }
                return;
            }
            if (place.type != "car_dealer") return;
            var tiers = TiersAt(place);
            var names = new List<string>();
            foreach (var t in tiers) names.Add(TierName(t));
            into.Add(new InteractionOption
            {
                id = "cars", label = "Ver os veículos", detail = "Aqui vendem " + string.Join(" e ", names),
                children = () =>
                {
                    var list = new List<InteractionOption>();
                    foreach (var def in sim.content.vehicleList)
                    {
                        if (!tiers.Contains(def.tier)) continue;
                        var d = def;
                        bool can = CanBuy(d, out string why);
                        list.Add(new InteractionOption
                        {
                            id = "buy_" + d.id, label = d.name + " — " + GameCalendar.MoneyShort(ListPrice(d)),
                            detail = can ? d.tripMinutes + " min entre bairros · " + GameCalendar.Money(sim.economy.Price(d.weeklyCost)) + " por semana" : why,
                            enabled = can, instant = true, execute = () => Buy(d)
                        });
                    }
                    return list;
                }
            });
        }

        /// <summary>What a buyer pays today: it loses value with the years and with bad condition.</summary>
        public double ResaleValue(VehicleState v)
        {
            var def = Def(v);
            if (def == null) return 0;
            float years = (sim.Today - v.boughtDay) / (float)GameCalendar.DaysPerYear;
            float age = Math.Max(0.25f, 0.75f - 0.04f * years);
            return Math.Round(ListPrice(def) * age * (0.5f + 0.5f * v.condition / 100f) * (v.broken ? 0.6f : 1f));
        }

        public ActionResult Sell(VehicleState v)
        {
            var def = Def(v);
            if (def == null || !G.vehicles.Contains(v)) return ActionResult.Fail("Não é possível vender.");
            double value = ResaleValue(v);
            if (!sim.economy.Transfer(sim.state.economy.worldAccountId, P.accountId, value, "Venda: " + def.name)) return ActionResult.Fail("A venda não foi concluída.");
            G.vehicles.Remove(v);
            if (G.activeId == v.id) G.activeId = "";
            sim.Log(LogKind.Life, "Você vendeu " + def.name + " por " + GameCalendar.Money(value) + ".");
            return ActionResult.Ok("Vendido por " + GameCalendar.Money(value) + ".");
        }

        bool OwnsCar(VehicleState v) => Def(v)?.kind == "car" && Owned.Contains(v);
        bool Workshop(string id) => id != null && sim.content.places.TryGetValue(id, out var p) && p.type == "garage";

        public ActionResult Crash(VehicleState v, float impact, bool belted = true)
        {
            if (sim.state.meta.gameOver || sim.state.emergency.pending || !OwnsCar(v) || !CanUse(v, out _) || !(impact > 0 && impact <= 12))
                return ActionResult.Fail("Veículo ou impacto inválido.");
            double before = GrossService(v);
            if (!UseForTrip(v) && !v.broken) return ActionResult.Fail("Sem combustível.");
            v.dented = true;
            v.condition = MathUtil.Clamp100(v.condition - 6 - 4 * impact);
            v.broken |= v.condition <= 20;
            var episode = new Emergency { source = "colisão", vehicleId = v.id, airbag = impact >= 8,
                fire = v.broken && impact >= 10 && sim.Rng.Chance(.25f) };
            if (!v.uninsured)
            {
                episode.coverage = Math.Max(0, Math.Floor((GrossService(v)-before)*.70));
                v.claim += episode.coverage;
            }
            P.needs.Add("stress", 6);
            string message = "Colisão com " + Def(v).name + ". " + (v.broken ? "Precisa de conserto." : "Estado " + (int)v.condition + "%.");
            sim.Log(LogKind.Life, message, true);
            float injury = impact * (belted ? 2.3f : 5f) * (episode.airbag ? .8f : 1f) + (episode.fire ? 12 : 0);
            Emergency.Treat(sim, episode, injury, impact >= 10 && !belted ? .09f : 0);
            return ActionResult.Ok(message);
        }

        public double StyleCost(VehicleState v, int paint, int rims)
        {
            if (!OwnsCar(v) || paint < 0 || paint > 8 || rims < 0 || rims > 2) return -1;
            return Math.Round(sim.economy.Price((paint == v.paint ? 0 : 350) + (rims == v.rims ? 0 : 220)));
        }

        public ActionResult Customize(VehicleState v, int paint, int rims, string shop)
        {
            double cost = StyleCost(v, paint, rims);
            if (cost <= 0 || !Workshop(shop)) return ActionResult.Fail("Escolha uma alteração válida na oficina.");
            if (!sim.economy.PlayerPay(cost, shop, "Personalização de " + Def(v).name))
                return ActionResult.Fail("Saldo insuficiente.");
            v.paint = paint;
            v.rims = rims;
            return ActionResult.Ok("Personalização aplicada.");
        }

        public double ServiceCost(VehicleState v)
        {
            double gross = GrossService(v);
            return gross <= 0 ? 0 : Math.Max(1, gross - v.claim);
        }

        double GrossService(VehicleState v)
        {
            var def = Def(v);
            if (def == null) return 0;
            return Math.Round(sim.economy.Price(def.price * (0.0012f * (100f - v.condition) + (v.broken ? 0.03f : 0f))));
        }

        /// <summary>Service or repair at the garage: back to perfect condition.</summary>
        public ActionResult Service(VehicleState v, string shop = Garage)
        {
            var def = Def(v);
            if (def == null || !Owned.Contains(v) || !Workshop(shop)) return ActionResult.Fail("Indisponível.");
            double cost = ServiceCost(v);
            if (cost <= 0) return ActionResult.Fail("Está em perfeito estado.");
            if (!sim.economy.PlayerPay(cost, shop, (v.broken ? "Conserto: " : "Revisão: ") + def.name)) return ActionResult.Fail("Precisa de " + GameCalendar.Money(cost) + ".");
            v.condition = 100;
            if (v.claim > 0)
            {
                var garage = sim.BusinessAt(shop);
                if (garage != null)
                    garage.weekRevenue += sim.economy.TransferUpTo(sim.state.economy.worldAccountId, garage.accountId, v.claim, "Indenização do seguro");
                v.claim = 0;
            }
            v.dented = false;
            v.broken = false;
            return ActionResult.Ok(def.name + " está em perfeito estado.");
        }

        public void SetActive(VehicleState v) { if (v != null) G.activeId = v.id; }

        // ------------------------------------------------------------------ weekly

        /// <summary>Once a week: insurance, tax and upkeep of every vehicle; whoever cannot pay lets the vehicle run down.</summary>
        public void SeasonTick(long day)
        {
            G.lastWeeklyCost = 0;
            if (!P.alive) return;
            float status = 0;
            foreach (var v in G.vehicles)
            {
                var def = Def(v);
                if (def == null) continue;
                double due = sim.economy.Price(def.weeklyCost);
                if (due > 0)
                {
                    double half = MathUtil.Round2(due / 2);
                    double paid = sim.economy.TransferUpTo(P.accountId, sim.state.economy.treasuryAccountId, half, "Imposto e seguro: " + def.name);
                    var garage = sim.BusinessAt(Garage);
                    double upkeep = sim.economy.TransferUpTo(P.accountId, garage != null ? garage.accountId : sim.state.economy.worldAccountId, due - half, "Manutenção: " + def.name);
                    if (garage != null) garage.weekRevenue += upkeep;
                    G.lastWeeklyCost += paid + upkeep;
                    v.uninsured = paid < half - .005;
                    if (paid + upkeep < due - 0.5)
                    {
                        v.condition = MathUtil.Clamp100(v.condition - 8);
                        sim.Log(LogKind.Money, "Faltou dinheiro para manter " + def.name + ": o estado dele piorou.", true);
                    }
                }
                v.condition = MathUtil.Clamp100(v.condition - 0.6f);
                if (!v.broken) status = Math.Max(status, def.status);
            }
            if (status > 0)
            {
                P.needs.Add("happiness", status * 0.25f);
                P.attr.Add("reputation", status * 0.02f);
            }
        }

        // ------------------------------------------------------------------ phone page

        public UiPage Page()
        {
            var page = new UiPage { title = "Transporte" };
            var active = Active;
            page.Header("Como você se desloca");
            if (active != null)
            {
                var d = Def(active);
                page.Row(d.name, d.tripMinutes + " min entre bairros", active.fuelTrips > 0 ? "Tanque para " + active.fuelTrips + " viagens" : d.tripCost > 0 ? GameCalendar.Money(FuelCost(d)) + " por viagem" : "Sem custo por viagem");
            }
            else page.Row("Ônibus", TravelSystem.BusMinutes + " min entre bairros", GameCalendar.Money(sim.travel.Fare) + " por viagem · a pé: " + TravelSystem.WalkMinutes + " min");

            page.Header("Carteira de motorista");
            if (G.license) page.Row("Habilitação", "Em dia");
            else
            {
                page.Stat("Aulas de direção", G.lessons / (float)LessonsNeeded, G.lessons + " de " + LessonsNeeded);
                bool can = CanTakeLesson(out string why);
                page.Button("Fazer uma aula de direção", can ? GameCalendar.Money(sim.economy.Price(LessonPrice)) + " · 1 h" : why, () => { sim.Notify(TakeLesson().message); return null; }, can);
            }

            page.Header("Sua garagem");
            if (G.vehicles.Exists(v => Def(v)?.kind == "car")) page.Text("Para personalizar seu carro, procure uma oficina no mapa em Transporte.");
            if (G.vehicles.Count == 0) page.Text("Você ainda não tem veículo. Bicicletas não exigem carteira.");
            foreach (var vehicle in new List<VehicleState>(G.vehicles))
            {
                var v = vehicle;
                var d = Def(v);
                if (d == null) continue;
                bool usable = CanUse(v, out string why);
                page.Row(d.name + (v == active ? " (em uso)" : ""), usable ? "Estado " + Math.Round(v.condition) + "%" : why, v.trips + " viagens · " + GameCalendar.Money(sim.economy.Price(d.weeklyCost)) + " por semana");
                page.Stat("  Estado", v.condition / 100f);
                if (d.kind == "car") page.Text(v.uninsured ? "Seguro suspenso por falta de pagamento" :
                    "Seguro ativo · cobre 70% dos danos novos de colisão");
                if (v.claim > 0) page.Text("Crédito na oficina · " + GameCalendar.Money(v.claim));
                if (v != active && usable) page.Button("  Usar " + d.name, d.tripMinutes + " min entre bairros", () => { SetActive(v); return null; });
                double cost = ServiceCost(v);
                if (cost > 0) page.Button(v.broken ? "  Consertar" : "  Fazer revisão", GameCalendar.Money(cost) + " na oficina", () => { sim.Notify(Service(v).message); return null; }, sim.PlayerMoney >= cost);
                page.Button("  Vender", "Vale " + GameCalendar.MoneyShort(ResaleValue(v)), () => { sim.Notify(Sell(v).message); return null; });
            }
            if (G.lastWeeklyCost > 0) page.Row("Custo dos veículos na última semana", GameCalendar.Money(G.lastWeeklyCost));

            page.Header("Comprar");
            foreach (var def in sim.content.vehicleList)
            {
                var d = def;
                bool can = CanBuy(d, out string why);
                page.Button(d.name + " — " + GameCalendar.MoneyShort(ListPrice(d)),
                    can ? d.tripMinutes + " min entre bairros · " + GameCalendar.Money(sim.economy.Price(d.weeklyCost)) + " por semana" + (d.license ? "" : " · sem carteira") + " · " + DealerFor(d).name : why,
                    () => { sim.Notify(Buy(d).message); return null; }, can);
            }
            return page;
        }
    }
}
