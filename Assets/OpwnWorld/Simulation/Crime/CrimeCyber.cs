using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>What the computer needs from the crime system: an intrusion that is decided by a puzzle instead of a roll, and the anonymous market.</summary>
    public partial class CrimeSystem
    {
        public const float TraceStep = 1.2f;          // what every wrong attempt at a lock leaves behind
        public const float MarketTrace = 4f;          // what a purchase leaves when the player is not anonymous

        public bool IsOwnHome(string placeId) => placeId != null && placeId == sim.housing.PlayerHome;

        /// <summary>A machine to work on: the player's own, at home, or a rented hour in a cyber café.</summary>
        public bool HasMachine(string placeId)
        {
            string type = TypeId(placeId);
            return type == "internet_cafe" || (IsOwnHome(placeId) && P.HasItem("computador"));
        }

        public List<CrimeDef> CyberCrimes()
        {
            var list = new List<CrimeDef>();
            foreach (var c in Cfg.crimes) if (c.kind == "cyber") list.Add(c);
            return list;
        }

        /// <summary>Sits down to break in: the hour is spent (and paid, in a café) whatever comes of it.</summary>
        public ActionResult BeginHack(CrimeDef c, string placeId)
        {
            if (c == null || c.kind != "cyber") return ActionResult.Fail("Isso não se faz num computador");
            if (!CanCommit(c, placeId, out string why)) return ActionResult.Fail(why);
            bool cafe = TypeId(placeId) == "internet_cafe";
            if (cafe) sim.economy.PlayerPay(sim.economy.Price(CafeFee), placeId, "Hora de computador");
            sim.time.Advance(c.minutes);
            if (c.cooldownHours > 0) S.cooldown[c.id] = sim.Now + c.cooldownHours * 60L;
            S.crimes++;
            S.lastCrimeDay = sim.Today;
            return ActionResult.Ok("");
        }

        /// <summary>A wrong attempt at the lock: a little more of a trail.</summary>
        public void HackSlip(string placeId) => AddTrace(TraceStep * TraceFactor(TypeId(placeId) == "internet_cafe"));

        /// <summary>The lock gave way (or held). When it held, <paramref name="investigate"/> says whether the failure opens a case.</summary>
        public ActionResult EndHack(CrimeDef c, string placeId, bool success, bool investigate) =>
            Finish(c, placeId, success, P.Skill(c.skill), Presence(SectorOfPlace(placeId)), TypeId(placeId) == "internet_cafe", investigate);

        /// <summary>A job done for somebody on the anonymous market: paid in money that cannot be explained, and a crime like any other.</summary>
        public ActionResult EndContract(string title, int severity, double pay, string placeId, bool success, bool investigate)
        {
            bool cafe = TypeId(placeId) == "internet_cafe";
            S.crimes++;
            S.lastCrimeDay = sim.Today;
            if (success)
            {
                double got = sim.economy.TransferUpTo(World, Stash.id, pay, "Serviço: " + title);
                P.AddSkill("programacao", 2.2f);
                AddTrace(6f * severity * TraceFactor(cafe));
                AddHeat(1.5f * severity);
                OpenCase("servico_digital", "Invasão por encomenda", true, severity, 5f * severity * sim.Rng.Range(0.3f, 1f) * TraceFactor(cafe));
                AddRep(0.4f * severity);
                string ok = title + ": feito. " + GameCalendar.Money(got) + " em dinheiro que não dá para explicar.";
                sim.Log(LogKind.Life, ok);
                return ActionResult.Ok(ok);
            }
            P.AddSkill("programacao", 1f);
            P.needs.Add("stress", 8);
            AddTrace(9f * severity * TraceFactor(cafe));
            if (investigate) { AddHeat(3f * severity); OpenCase("servico_digital", "Invasão por encomenda", true, severity, 14f + 6f * severity); }
            AddRep(-0.3f);
            return ActionResult.Ok(title + ": não deu. O cliente procurou outro.");
        }

        /// <summary>The system struck back: money leaves the player's own account.</summary>
        public double CounterStrike(int severity)
        {
            double amount = Math.Floor(Math.Min(sim.PlayerMoney * 0.12, sim.economy.Price(80 * severity)));
            if (amount < 1) return 0;
            sim.economy.Transfer(P.accountId, World, amount, "Conta invadida em resposta");
            return amount;
        }

        /// <summary>Pays for something that leaves no receipt: dirty money first, then the player's own.</summary>
        public bool PayShadow(double amount, string memo) => Pay(amount, World, memo);

        public bool CanAffordShadow(double amount) => Dirty + sim.PlayerMoney >= amount;

        /// <summary>Buying on the anonymous market without covering one's steps leaves a trail.</summary>
        public void MarketVisit() { if (!Anonymous) { AddTrace(MarketTrace); AddHeat(1f); } }

        /// <summary>Stolen or smuggled goods that now wait for a buyer.</summary>
        public void AddGoods(double value) => S.goods = MathUtil.Round2(S.goods + value);

        /// <summary>Odds that picking up a parcel of the anonymous market is being watched.</summary>
        public float ParcelRisk(string placeId) => MathUtil.Clamp(Presence(SectorOfPlace(placeId)) * 0.22f + S.heat / 400f - (Anonymous ? 0.05f : 0f), 0.02f, 0.6f);

        /// <summary>The parcel was being watched: a case, and an arrest when what was inside is serious.</summary>
        public void ParcelCaught(string what, int severity)
        {
            var k = OpenCase("contrabando", "Contrabando", false, severity, 55f);
            AddHeat(12f);
            if (severity >= 3) { k.evidence = Math.Max(k.evidence, 80f); Arrest("Você foi pego retirando uma encomenda: " + what.ToLowerInvariant() + "."); }
            else sim.Log(LogKind.Life, "A encomenda estava sendo vigiada: você largou tudo e correu.", true);
        }

        public List<string> PickupPlaces(string town)
        {
            var list = new List<string>();
            foreach (var p in sim.content.placeList)
                if (!p.offMap && Cfg.pickups.Contains(p.type) && sim.world.DistrictOf(p.id) == town) list.Add(p.id);
            return list;
        }
    }
}
