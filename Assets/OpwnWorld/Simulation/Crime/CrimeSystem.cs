using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Life outside the law, as game rules: thefts and break-ins, crimes done at a computer, the investigations they open,
    /// ways of covering one's tracks, the gang of the rough neighbourhood with its ranks, smuggling runs, dirty money that
    /// has to be cleaned, arrest, trial and prison. Money only ever moves between accounts: what is stolen leaves a
    /// victim's account, what is seized goes to the treasury.
    /// </summary>
    public partial class CrimeSystem : IInteractionProvider
    {
        readonly Simulation sim;
        public CrimeSystem(Simulation sim) { this.sim = sim; }

        public const float ConvictAt = 50f;        // evidence a case needs to stand in court
        public const int CaseExpiryDays = 42;      // a cold, weak case is shelved
        public const int MaxSentenceDays = 168;    // six short years
        public const float CafeFee = 4;
        string lastOutcome = "";

        CrimeFile Cfg => sim.content.crime;
        CrimeState S => sim.state.crime;
        CharacterState P => sim.Player;

        public CrimeState State => S;
        public bool Enabled => Cfg.crimes.Count > 0;
        public bool Available => Enabled && sim.PlayerAge >= Cfg.minAge;

        // ------------------------------------------------------------------------------------------ accounts

        /// <summary>Money that cannot be explained: kept apart from the bank account until it is cleaned.</summary>
        public AccountState Stash
        {
            get
            {
                var a = sim.GetAccount(S.stashAccountId);
                if (a == null) { a = sim.economy.CreateAccount("stash", P.id, "Dinheiro guardado", 0); S.stashAccountId = a.id; }
                return a;
            }
        }

        public AccountState Gang
        {
            get
            {
                var a = sim.GetAccount(S.gangAccountId);
                if (a == null) { a = sim.economy.CreateAccount("gang", "gang", Cfg.gangName, 0); S.gangAccountId = a.id; }
                return a;
            }
        }

        public double Dirty => sim.GetAccount(S.stashAccountId)?.balance ?? 0;
        string World => sim.state.economy.worldAccountId;
        string Treasury => sim.state.economy.treasuryAccountId;

        /// <summary>Pays with the hidden money first and tops up from the bank account. Nothing moves if both fall short.</summary>
        bool Pay(double amount, string to, string memo)
        {
            amount = MathUtil.Round2(amount);
            if (Dirty + sim.PlayerMoney + 1e-6 < amount) return false;
            double hidden = Math.Min(Dirty, amount);
            if (hidden > 0) sim.economy.Transfer(Stash.id, to, hidden, memo);
            double rest = MathUtil.Round2(amount - hidden);
            if (rest > 0) sim.economy.Transfer(P.accountId, to, rest, memo);
            return true;
        }

        string AccountAt(string placeId) => sim.BusinessAt(placeId)?.accountId ?? World;

        // ------------------------------------------------------------------------------------------ lookups

        string TypeId(string placeId) => sim.content.TypeOf(placeId)?.id ?? "";
        string SectorOfPlace(string placeId) => sim.content.places.TryGetValue(placeId ?? "", out var p) ? p.district : null;
        /// <summary>Police on the street of a neighbourhood: what the place always had, plus or minus what its town council decided.</summary>
        public float Presence(string sector) => MathUtil.Clamp01((sector != null && Cfg.presence.TryGetValue(sector, out var v) ? v : 0.5f) + sim.politics.PoliceOfSector(sector) * 0.15f);
        bool IsNight { get { int h = GameCalendar.MinuteOfDay(sim.Now) / 60; return h >= 22 || h < 5; } }
        public bool Hostile => S.hostileUntilDay >= sim.Today;
        public bool Anonymous => S.anonUntilDay >= sim.Today;
        bool HasLawyer => S.lawyerUntilDay >= sim.Today;

        public CrimeDef Crime(string id) { foreach (var c in Cfg.crimes) if (c.id == id) return c; return null; }

        public string RankName(int rank) => rank >= 0 && rank < Cfg.ranks.Count ? Cfg.ranks[rank].name : "";

        public static string Level(float evidence) =>
            evidence < 25 ? "boato" : evidence < 50 ? "suspeita" : evidence < 75 ? "investigação aberta" : evidence < 100 ? "mandado a caminho" : "mandado expedido";

        public static string HeatLabel(float heat) =>
            heat < 15 ? "ninguém olha para você" : heat < 40 ? "seu rosto é conhecido" : heat < 70 ? "a polícia procura você" : "caçado";

        void AddHeat(float v) => S.heat = MathUtil.Clamp100(S.heat + v);
        void AddTrace(float v) => S.trace = MathUtil.Clamp100(S.trace + v);
        void AddRep(float v) => S.rep = Math.Max(0, S.rep + v);
        float TraceFactor(bool publicMachine) => (publicMachine ? 0.6f : 1f) * (Anonymous ? 0.55f : 1f);

        // ------------------------------------------------------------------------------------------ crimes

        /// <summary>Odds of pulling a crime off here and now.</summary>
        public float Chance(CrimeDef c, string placeId)
        {
            float skill = P.Skill(c.skill);
            float attr = c.attr != "" ? P.attr.Get(c.attr) : 50f;
            float ch = 0.9f - c.difficulty / 100f + skill / 130f + (attr - 50f) / 260f - S.heat / 300f + S.rank * 0.012f;
            if ((c.id == "arrombamento" || c.id == "furto_carro") && P.HasItem("kit_arrombamento")) ch += 0.08f;   // the right tools
            if (c.id == "assalto" && P.HasItem("arma")) ch += 0.12f;   // nobody argues
            if (c.kind == "physical")
            {
                ch -= Presence(SectorOfPlace(placeId)) * 0.18f;
                if (IsNight) ch += 0.05f;
            }
            else ch -= S.trace / 350f;
            return MathUtil.Clamp(ch, 0.06f, 0.95f);
        }

        public bool CanCommit(CrimeDef c, string placeId, out string reason)
        {
            reason = "";
            if (!Available) { reason = "A partir dos " + Cfg.minAge + " anos"; return false; }
            if (S.warrant || S.jailPending || S.serving) { reason = "A polícia já está com você"; return false; }
            if (c.minRank >= 0 && (!S.member || S.rank < c.minRank)) { reason = "Só com o respaldo da facção (" + RankName(c.minRank) + ")"; return false; }
            if (c.night && !IsNight) { reason = "Só de madrugada, das 22h às 5h"; return false; }
            if (!c.night && c.kind == "physical" && !sim.interactions.IsOpen(placeId)) { reason = "Está fechado"; return false; }
            if (S.cooldown.TryGetValue(c.id, out long until) && until > sim.Now) { reason = "Ainda está quente: espere " + GameCalendar.FormatDuration((int)(until - sim.Now)); return false; }
            if (c.requiresItem != "" && !P.HasItem(c.requiresItem)) { reason = "Requer " + (sim.content.items.TryGetValue(c.requiresItem, out var it) ? it.name.ToLowerInvariant() : c.requiresItem); return false; }
            if (c.loot == "vehicle" && S.hotCar > 0) { reason = "Você já esconde um carro: leve ao ferro-velho primeiro"; return false; }
            if (c.kind == "cyber")
            {
                string type = TypeId(placeId);
                if (type == "home" && !P.HasItem("computador")) { reason = "Requer um computador em casa"; return false; }
                if (type == "internet_cafe")
                {
                    if (!sim.interactions.IsOpen(placeId)) { reason = "Está fechado"; return false; }
                    if (sim.PlayerMoney < sim.economy.Price(CafeFee)) { reason = "Falta dinheiro para a hora de computador"; return false; }
                }
            }
            return true;
        }

        /// <summary>Tries a crime. The attempt always takes its time; the result says how it went.</summary>
        public ActionResult Commit(CrimeDef c, string placeId)
        {
            if (!CanCommit(c, placeId, out string why)) return ActionResult.Fail(why);
            bool cafe = c.kind == "cyber" && TypeId(placeId) == "internet_cafe";
            if (cafe) sim.economy.PlayerPay(sim.economy.Price(CafeFee), placeId, "Hora de computador");
            float chance = Chance(c, placeId);
            float presence = Presence(SectorOfPlace(placeId));
            float skill = P.Skill(c.skill);
            sim.time.Advance(c.minutes);
            if (c.cooldownHours > 0) S.cooldown[c.id] = sim.Now + c.cooldownHours * 60L;
            S.crimes++;
            S.lastCrimeDay = sim.Today;

            return Finish(c, placeId, sim.Rng.Chance(chance), skill, presence, cafe, true);
        }

        /// <summary>How a crime that was attempted ends: the loot and the attention it draws, or what a failure leaves behind.</summary>
        ActionResult Finish(CrimeDef c, string placeId, bool success, float skill, float presence, bool cafe, bool investigate)
        {
            bool cyber = c.kind == "cyber";
            if (success)
            {
                P.AddSkill(c.skill, 2.2f);
                P.needs.Add("stress", 4);
                string got = Take(c, placeId, skill);
                AddHeat(c.heat * (1f - skill / 250f));
                if (cyber) AddTrace(c.trace * TraceFactor(cafe));
                OpenCase(c.id, c.name, cyber, c.severity, c.evidence * sim.Rng.Range(0.3f, 1f) * (cyber ? TraceFactor(cafe) : 0.6f + presence * 0.8f));
                AddRep(c.rep);
                if (c.severity >= 4) sim.phone.AddNews("Polícia investiga: " + c.name.ToLowerInvariant(), "O caso aconteceu em " + sim.content.PlaceName(placeId) + ". Ninguém foi preso até agora.");
                sim.Log(LogKind.Life, c.name + ": deu certo. " + got);
                return ActionResult.Ok("Deu certo. " + got);
            }

            P.AddSkill(c.skill, 1f);
            P.needs.Add("stress", 10);
            AddHeat(c.heat * 2f);
            if (cyber) AddTrace(c.trace * 1.6f * TraceFactor(cafe));
            if (!investigate) return ActionResult.Ok("Deu errado: o acesso foi barrado.");   // the failure was paid for in another way
            var k = OpenCase(c.id, c.name, cyber, c.severity, c.evidence * sim.Rng.Range(1.2f, 2f) + 12f);
            if (!cyber && sim.Rng.Chance(0.2f + presence * 0.45f))
            {
                k.evidence = Math.Max(k.evidence, 80f);
                Arrest("Você foi pego em flagrante: " + c.name.ToLowerInvariant() + ".");
                return ActionResult.Ok("Deu errado: você foi pego em flagrante.");
            }
            string bad = cyber ? "Deu errado: o acesso foi barrado e ficou registrado." : "Deu errado: você teve que largar tudo e correr.";
            sim.Log(LogKind.Life, c.name + ": " + bad);
            return ActionResult.Ok(bad);
        }

        /// <summary>Moves the loot: cash leaves the victim's account, goods and cars wait for a buyer.</summary>
        string Take(CrimeDef c, string placeId, float skill)
        {
            double loot = MathUtil.Round2(sim.economy.Price(sim.Rng.Range(c.lootMin, c.lootMax)) * (1f + skill / 200f));
            if (c.loot == "goods") { S.goods = MathUtil.Round2(S.goods + loot); return "Mercadoria que vale " + GameCalendar.Money(loot) + ": falta achar quem compre."; }
            if (c.loot == "vehicle") { S.hotCar = loot; return "Um carro que vale " + GameCalendar.Money(loot) + ": leve ao ferro-velho antes que o encontrem."; }

            string from = World;
            double cap = loot;
            BusinessState biz = null;
            if (c.victim == "business") biz = sim.BusinessAt(placeId);
            else if (c.victim == "bank") biz = PickBusiness(true);
            else if (c.victim == "company") biz = PickBusiness(false);
            else if (c.victim == "household")
            {
                var h = PickHousehold();
                if (h != null) { from = h.accountId; cap = Math.Min(loot, Math.Max(0, sim.GetAccount(h.accountId).balance) * 0.2); }
            }
            if (biz != null)
            {
                from = biz.accountId;
                cap = Math.Min(loot, Math.Max(0, sim.GetAccount(biz.accountId).balance) * (c.victim == "bank" ? 0.05 : 0.25));
            }
            double got = sim.economy.TransferUpTo(from, Stash.id, cap, c.name);
            if (biz != null) biz.weekCosts += got;
            return got > 0 ? GameCalendar.Money(got) + " em dinheiro que não dá para explicar." : "Mas não havia quase nada para levar.";
        }

        BusinessState PickBusiness(bool bank)
        {
            var list = new List<BusinessState>();
            foreach (var b in sim.state.businesses)
            {
                if (b.ownerId != "corp") continue;
                bool isBank = TypeId(b.placeId) == "bank";
                if (isBank == bank && (sim.GetAccount(b.accountId)?.balance ?? 0) > 0) list.Add(b);
            }
            return sim.Rng.Pick(list);
        }

        HouseholdState PickHousehold()
        {
            var list = new List<HouseholdState>();
            foreach (var h in sim.state.households)
                if (h.id != P.householdId && (sim.GetAccount(h.accountId)?.balance ?? 0) > sim.economy.Price(20)) list.Add(h);
            return sim.Rng.Pick(list);
        }

        // ------------------------------------------------------------------------------------------ investigation

        CaseState OpenCase(string crimeId, string title, bool cyber, int severity, float evidence)
        {
            CaseState k = null;
            foreach (var x in S.cases) if (x.crimeId == crimeId) { k = x; break; }
            if (k == null)
            {
                k = new CaseState { id = sim.NewId("case"), crimeId = crimeId, title = title, cyber = cyber, severity = severity, openedDay = sim.Today, counts = 0 };
                S.cases.Add(k);
            }
            k.counts++;
            k.evidence = MathUtil.Clamp100(k.evidence + evidence * (k.counts > 1 ? 0.8f : 1f));
            k.severity = Math.Max(k.severity, severity);
            k.lastDay = sim.Today;
            return k;
        }

        /// <summary>The case with the most evidence, of the given kind (null = any).</summary>
        CaseState WorstCase(bool? cyber = null)
        {
            CaseState worst = null;
            foreach (var k in S.cases)
                if ((cyber == null || k.cyber == cyber.Value) && (worst == null || k.evidence > worst.evidence)) worst = k;
            return worst;
        }

        /// <summary>Once a day: attention fades, the police works on its cases, warrants come out.</summary>
        public void DayStart(long day)
        {
            if (!Enabled || S.serving || sim.Player == null || !sim.Player.alive) return;
            var s = S;
            bool quiet = day - s.lastCrimeDay >= 3;
            if (s.heat > 0) s.heat = MathUtil.Clamp100(s.heat - (quiet ? 4f : 2f));
            if (s.trace > 0) s.trace = MathUtil.Clamp100(s.trace - (Anonymous ? 2f : 1f));

            // A case that is already complete does not cool down overnight: the warrant comes out this morning.
            var ready = WorstCase();
            bool complete = ready != null && ready.evidence >= 100f;

            for (int i = s.cases.Count - 1; i >= 0 && !complete; i--)
            {
                var k = s.cases[i];
                float push = k.cyber ? s.trace / 100f * 9f - 1.2f : s.heat / 100f * 8f - 1.5f;
                k.evidence = MathUtil.Clamp100(k.evidence + push * sim.Rng.Range(0.5f, 1.3f));
                if (k.evidence <= 0 || (day - k.lastDay > CaseExpiryDays && k.evidence < 30))
                {
                    s.cases.RemoveAt(i);
                    sim.Log(LogKind.Life, "A investigação sobre \"" + k.title.ToLowerInvariant() + "\" foi arquivada por falta de provas.");
                }
            }

            if (s.run != null && day > s.run.deadlineDay) FailRun();

            if (Hostile && sim.travel.Sector == Cfg.gangSector)
            {
                P.needs.Add("health", -12);
                P.needs.Add("stress", 12);
                double taken = sim.economy.TransferUpTo(P.accountId, Gang.id, sim.economy.Price(30), "Levado à força");
                sim.Log(LogKind.Life, "Você apareceu em " + sim.world.SectorName(Cfg.gangSector) + " depois de entregar a facção. Apanhou" + (taken > 0 ? " e ficou sem " + GameCalendar.Money(taken) : "") + ".", true);
            }

            if (!s.warrant)
            {
                var worst = WorstCase();
                bool carrying = s.goods > 0 || s.hotCar > 0 || (s.run != null && s.run.carrying);
                if (worst != null && worst.evidence >= 100f)
                {
                    s.warrant = true;
                    s.arrestText = "A polícia bateu à sua porta com um mandado.";
                }
                else if (carrying && s.heat > 45 && sim.Rng.Chance((s.heat - 45f) / 220f))
                {
                    var k = OpenCase("posse", "Posse de mercadoria roubada", false, 2, 0);
                    k.evidence = Math.Max(k.evidence, 75f);
                    s.warrant = true;
                    s.arrestText = "Uma abordagem de rotina encontrou o que você escondia.";
                }
            }
            if (s.warrant) TryArrest();
        }

        // ------------------------------------------------------------------------------------------ arrest and trial

        void Arrest(string text)
        {
            S.warrant = true;
            S.arrestText = text;
            if (!TryArrest()) Resolve("serve");   // caught in the act: there is no waiting for a better day
        }

        /// <summary>Takes the player to the station and puts the decision in front of them. False when it has to wait.</summary>
        bool TryArrest()
        {
            if (sim.events.HasPending || sim.events.DecidedToday(sim.Today)) return false;
            sim.travel.Relocate(Cfg.station);
            sim.Log(LogKind.Life, S.arrestText + " Você foi levado para " + sim.content.PlaceName(Cfg.station) + ".", true);
            if (sim.events.TriggerContext("arrest")) return true;
            return false;
        }

        List<CaseState> Charges(float atLeast = ConvictAt)
        {
            var list = new List<CaseState>();
            foreach (var k in S.cases) if (k.evidence >= atLeast) list.Add(k);
            return list;
        }

        int DaysFor(int severity) => Cfg.sentenceDays.Count == 0 ? 3 * severity : Cfg.sentenceDays[Math.Min(Math.Max(severity, 1), Cfg.sentenceDays.Count) - 1];

        float BaseDays(List<CaseState> charges)
        {
            float days = 0;
            foreach (var k in charges) days += DaysFor(k.severity) * (1f + Math.Min(k.counts - 1, 3) * 0.25f);
            return days;
        }

        int WorstSeverity()
        {
            int worst = 1;
            foreach (var k in Charges()) worst = Math.Max(worst, k.severity);
            return worst;
        }

        public double LawyerFee() => sim.economy.Price(80) * WorstSeverity();
        public double BribeCost() => sim.economy.Price(120) * WorstSeverity();

        /// <summary>The sentence the player is looking at right now, in days.</summary>
        public int ExpectedDays(float mult = 1f)
        {
            float days = BaseDays(Charges()) * (1f + 0.25f * S.record.Count) * mult;
            if (HasLawyer) days *= 0.7f;
            if (P.attr.discipline >= 60) days *= 0.85f;
            return (int)MathUtil.Clamp((float)Math.Round(days), 1, MaxSentenceDays);
        }

        /// <summary>Conditions used by the arrest event.</summary>
        public bool Check(string key, float value)
        {
            bool want = value != 0;
            switch (key)
            {
                case "member": return S.member == want;
                case "canLawyer": return (sim.PlayerMoney >= LawyerFee()) == want;
                case "canBribe": return (Dirty + sim.PlayerMoney >= BribeCost()) == want;
                case "warrant": return S.warrant == want;
                case "record": return (S.record.Count > 0) == want;
            }
            return true;
        }

        /// <summary>Fills the placeholders of the arrest event.</summary>
        public string Fill(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text;
            return text.Replace("{arrest}", S.arrestText).Replace("{charges}", ChargesText()).Replace("{days}", ExpectedDays().ToString())
                       .Replace("{lawyer}", GameCalendar.Money(LawyerFee())).Replace("{bribe}", GameCalendar.Money(BribeCost()))
                       .Replace("{gang}", Cfg.gangName).Replace("{outcome}", lastOutcome);
        }

        string ChargesText()
        {
            var names = new List<string>();
            foreach (var k in Charges()) names.Add(k.title.ToLowerInvariant() + (k.counts > 1 ? " (" + k.counts + " vezes)" : ""));
            return names.Count == 0 ? "nada que se sustente" : string.Join(", ", names.ToArray());
        }

        /// <summary>The player's answer at the station: serve | lawyer | bribe | inform.</summary>
        public void Resolve(string mode)
        {
            var s = S;
            if (!s.warrant) return;
            var charges = Charges();
            float mult = 1f;
            string note = "";
            if (s.surrendered) { mult *= 0.5f; note = " Ter se entregado contou a seu favor."; }

            if (mode == "lawyer")
            {
                double fee = LawyerFee();
                string office = World;
                foreach (var b in sim.state.businesses) if (TypeId(b.placeId) == "office_law") { office = b.accountId; b.weekRevenue += fee; break; }
                if (sim.economy.Transfer(P.accountId, office, fee, "Advogado de defesa"))
                {
                    mult *= 0.55f;
                    for (int i = charges.Count - 1; i >= 0; i--)
                        if (charges[i].evidence < 70f) { s.cases.Remove(charges[i]); charges.RemoveAt(i); }
                    note += " O advogado derrubou o que era fraco e negociou o resto.";
                }
            }
            else if (mode == "bribe")
            {
                double cost = BribeCost();
                if (Pay(cost, World, "Por fora"))
                {
                    if (sim.Rng.Chance(0.5f + s.rank * 0.05f))
                    {
                        for (int i = s.cases.Count - 1; i >= 0; i--)
                        {
                            s.cases[i].evidence -= 55f;
                            if (s.cases[i].evidence <= 0) s.cases.RemoveAt(i);
                        }
                        s.warrant = false; s.surrendered = false;
                        s.heat = Math.Max(s.heat, 35f);
                        lastOutcome = "O dinheiro mudou de mão, papéis sumiram e você saiu pela porta da frente. Mas ficaram de olho.";
                        sim.Log(LogKind.Life, lastOutcome, true);
                        return;
                    }
                    mult *= 1.3f;
                    note += " A tentativa de suborno entrou no processo.";
                }
            }
            else if (mode == "inform" && s.member)
            {
                mult *= 0.3f;
                LeaveGang(true);
                note += " Você entregou nomes e endereços da facção em troca do acordo.";
            }

            s.warrant = false; s.surrendered = false;
            if (charges.Count == 0)
            {
                lastOutcome = "Sem provas que se sustentem, você foi liberado." + note;
                sim.Log(LogKind.Life, lastOutcome, true);
                return;
            }
            int days = ExpectedDays(mult);
            Convict(days, charges, note);
        }

        void Convict(int days, List<CaseState> charges, string note)
        {
            var s = S;
            var names = new List<string>();
            int worst = 1;
            foreach (var k in charges) { names.Add(k.title.ToLowerInvariant()); worst = Math.Max(worst, k.severity); }
            string what = string.Join(", ", names.ToArray());

            // What the police finds is lost: goods, the car, the package, half of the hidden money. And there is a fine.
            double seized = sim.economy.TransferUpTo(Stash.id, Treasury, Dirty * 0.5, "Apreendido");
            double fine = sim.economy.TransferUpTo(P.accountId, Treasury, sim.economy.Price(8) * days, "Multa judicial");
            s.goods = 0; s.hotCar = 0;
            if (s.run != null) { if (s.member) AddRep(-2); s.run = null; }
            s.cases.Clear();
            s.heat = 0;
            s.trace *= 0.4f;
            s.arrests++;
            s.record.Add(new ConvictionState { day = sim.Today, days = days, text = what });

            P.attr.Add("reputation", -(3 + worst * 2));
            P.needs.Add("happiness", -20);
            sim.relationships.FamilyReaction(-10);
            var prof = sim.career.Prof(P);
            if (prof != null && !prof.selfEmployed && prof.incomeModel != "owner" && (days >= 3 || Cfg.cleanRecordProfessions.Contains(prof.id)))
                sim.career.Fire(P, "A condenação custou o seu emprego.");

            lastOutcome = "Condenado por " + what + ": " + GameCalendar.FormatDays(days) + " em " + sim.content.PlaceName(Cfg.prison) + "." + note
                        + (seized > 0 ? " Apreenderam " + GameCalendar.Money(seized) + "." : "") + (fine > 0 ? " Multa de " + GameCalendar.Money(fine) + "." : "");
            sim.Log(LogKind.Life, lastOutcome, true);
            if (worst >= 3) sim.phone.AddNews("Preso suspeito de " + names[0], "A polícia de " + sim.world.layout.name + " concluiu uma investigação e levou o suspeito a julgamento.");

            s.jailDays = days;
            s.jailPending = true;
            if (!sim.time.Advancing) Serve();
        }

        /// <summary>Called when the clock stops moving: a sentence handed down in the middle of a day starts here.</summary>
        public void AfterAdvance()
        {
            WalkedAway();
            if (S.jailPending && !S.serving) Serve();
        }

        /// <summary>Prison: the days go by behind bars. There is food and a bed, and not much else.</summary>
        void Serve()
        {
            var s = S;
            if (!s.jailPending || s.serving) return;
            s.jailPending = false;
            s.serving = true;
            int days = s.jailDays;
            try
            {
                sim.travel.Relocate(Cfg.prison);
                long release = (sim.Today + days) * GameCalendar.MinutesPerDay + 8 * 60;
                int guard = 0;
                while (sim.Now < release && !sim.state.meta.gameOver && guard++ < days * 8 + 16)
                {
                    sim.time.Advance((int)Math.Min(360, release - sim.Now));
                    var n = P.needs;
                    n.satiety = Math.Max(n.satiety, 55);
                    n.energy = Math.Max(n.energy, 55);
                    n.hygiene = Math.Max(n.hygiene, 40);
                    n.Add("stress", 1.5f);
                    n.Add("happiness", -1.2f);
                }
            }
            finally { s.serving = false; }
            s.jailDays = 0;
            s.daysServed += days;
            P.attr.Add("fitness", Math.Min(3f, days * 0.15f));
            if (s.member) AddRep(Math.Min(8f, days * 0.4f));
            if (sim.state.meta.gameOver) return;
            sim.travel.Relocate(Cfg.prison);
            sim.Log(LogKind.Life, "Você cumpriu " + GameCalendar.FormatDays(days) + " em " + sim.content.PlaceName(Cfg.prison) + " e está em liberdade. A ficha fica.", true);
        }

        /// <summary>Some careers do not take people with a record.</summary>
        public bool BarsProfession(ProfessionDef prof, out string reason)
        {
            reason = "";
            if (S.record.Count == 0 || !Cfg.cleanRecordProfessions.Contains(prof.id)) return false;
            reason = "Exige ficha limpa";
            return true;
        }

        /// <summary>Walking into the station on one's own feet: the confession closes the cases, and halves the sentence.</summary>
        public ActionResult Surrender()
        {
            if (S.cases.Count == 0) return ActionResult.Fail("Não há nada contra você.");
            foreach (var k in S.cases) k.evidence = 100f;
            S.warrant = true;
            S.surrendered = true;
            S.arrestText = "Você se apresentou e contou tudo.";
            Resolve("serve");
            return ActionResult.Ok(lastOutcome);
        }
    }
}
