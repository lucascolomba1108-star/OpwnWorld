using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    // ------------------------------------------------------------------ content (computer.json)

    /// <summary>A job somebody posts on the net: a skill, some hours, a pay.</summary>
    public class GigDef
    {
        public string id, title;
        public string skill = "programacao";
        public float minSkill;             // below this the work comes out poor
        public int minutes = 120;
        public float pay;                  // at wage index 1, for a job well done
        public float minRating;            // clients of this kind only look at freelancers rated this or more
    }

    /// <summary>Something sold on the anonymous market.</summary>
    public class MarketDef
    {
        public string id, name;
        public string desc = "";
        public string kind = "item";       // item (arrives as an object) | goods (arrives as merchandise to sell on) | anon (a service, at once)
        public string item = "";
        public float price;                // at price index 1
        public float value = 1f;           // goods: what the lot is worth to a buyer, as a multiple of the price
        public int days = 2;               // until it is waiting at a pickup point
        public int severity = 2;           // how serious it is to be caught collecting it
    }

    /// <summary>An intrusion somebody pays for.</summary>
    public class ContractDef
    {
        public string id, title;
        public int severity = 2;
        public float pay;                  // at price index 1
        public float minSkill;
    }

    public class ComputerFile
    {
        public List<GigDef> gigs = new List<GigDef>();
        public List<MarketDef> market = new List<MarketDef>();
        public List<ContractDef> contracts = new List<ContractDef>();
    }

    // ------------------------------------------------------------------ state

    /// <summary>A lock being picked: a secret sequence, a number of attempts, and what each attempt revealed.</summary>
    public class HackState
    {
        public string crimeId = "", contractId = "", placeId = "", title = "";
        public int severity = 1;
        public double pay;                 // contracts
        public List<int> secret = new List<int>();
        public int symbols = 5;
        public int attemptsLeft, attemptsMade, hintsLeft;
        public List<int> guess = new List<int>();
        public List<int> known = new List<int>();        // per position: the symbol a hint revealed, or -1
        public List<string> history = new List<string>();
    }

    public class DarkOrder
    {
        public string marketId = "", pickup = "";
        public long arriveDay;
        public double paid;
    }

    public class ComputerState
    {
        public long salt;
        public long gigsWeek = -1;
        public List<string> gigs = new List<string>();       // ids on offer this week
        public float rating = 30;                            // what clients think of the freelancer, 0..100
        public int gigsDone, gigsToday;
        public long gigDay = -1;
        public double gigEarned;
        public long contractsWeek = -1;
        public List<string> contracts = new List<string>();
        public HackState hack;
        public int hacksWon, hacksLost;
        public List<DarkOrder> orders = new List<DarkOrder>();
    }

    /// <summary>
    /// The computer at home (or an hour at a cyber café): honest work found on the net, the locks of other people's
    /// systems as a puzzle of attempts, and a market where things without a receipt are bought and delivered to a
    /// pickup point. Everything is a rule of the game: numbers, chances and consequences.
    /// </summary>
    public class ComputerSystem : IInteractionProvider
    {
        readonly Simulation sim;
        public ComputerSystem(Simulation sim) { this.sim = sim; }

        ComputerState S => sim.state.computer;
        CharacterState P => sim.Player;

        public const int GigsOnOffer = 4, GigsPerDay = 2, ContractsOnOffer = 2, MaxOrders = 4;
        public const int MarketSkill = 10;          // what it takes to find the anonymous market at all
        public static readonly string[] Symbols = { "A", "B", "C", "D", "E", "F", "G", "H" };

        GigDef Gig(string id) => sim.content.gigs.Find(g => g.id == id);
        MarketDef Item(string id) => sim.content.market.Find(m => m.id == id);
        ContractDef Contract(string id) => sim.content.contracts.Find(c => c.id == id);

        float Roll(string key, long n)
        {
            if (S.salt == 0) S.salt = Rng.StableHash("computer" + P.FullName) ^ (P.birthDay * 5519L) | 1L;
            return Rng.Hash01(n * 92821L + S.salt, Rng.StableHash(key));
        }

        // ------------------------------------------------------------------ the machine

        public bool CanUse(string placeId, out string reason)
        {
            reason = "";
            if (sim.crime.HasMachine(placeId)) return true;
            reason = sim.crime.IsOwnHome(placeId) ? "Você não tem computador: as lojas de eletrônicos vendem" : "Aqui não há um computador para usar";
            return false;
        }

        public void Collect(InteractionTarget target, List<InteractionOption> into)
        {
            if (target.kind == TargetKind.Npc) return;
            string place = target.placeId;
            string type = sim.content.places.TryGetValue(place ?? "", out var p) ? p.type : "";
            bool home = sim.crime.IsOwnHome(place);
            bool here = target.kind == TargetKind.Object ? (target.objectType == "computer" && (home || type == "internet_cafe"))
                                                         : (type == "internet_cafe" || (home && P.HasItem("computador")));
            if (here)
            {
                bool can = CanUse(place, out string why);
                into.Add(new InteractionOption
                {
                    id = "computer", label = "Usar o computador", detail = can ? "Trabalhos online, rede anônima e o que mais houver" : why, enabled = can,
                    instant = true, page = () => Desktop(place), execute = () => ActionResult.Ok("Computador ligado.")
                });
            }
            // A parcel of the anonymous market waiting at this depot or terminal.
            if (target.kind != TargetKind.Place) return;
            foreach (var order in S.orders)
            {
                if (order.pickup != place || order.arriveDay > sim.Today) continue;
                var o = order;
                var def = Item(o.marketId);
                into.Add(new InteractionOption
                {
                    id = "parcel", label = "Retirar a encomenda", detail = (def != null ? def.name : "Pacote") + " · alguém pode estar de olho",
                    progressVerb = "Retirando", execute = () => Collect(o)
                });
            }
        }

        // ------------------------------------------------------------------ work found on the net

        /// <summary>The jobs on offer this week: what the freelancer's rating gives access to, in an order of the week's own.</summary>
        public List<GigDef> Gigs()
        {
            long week = GameCalendar.SeasonIndex(sim.Today);
            if (S.gigsWeek != week)
            {
                S.gigsWeek = week;
                var pool = new List<GigDef>();
                foreach (var g in sim.content.gigs) if (g.minRating <= S.rating + 10f) pool.Add(g);
                pool.Sort((a, b) =>
                {
                    float x = Roll("gig" + a.id, week), y = Roll("gig" + b.id, week);
                    return x != y ? x.CompareTo(y) : string.CompareOrdinal(a.id, b.id);
                });
                S.gigs = new List<string>();
                for (int i = 0; i < pool.Count && i < GigsOnOffer; i++) S.gigs.Add(pool[i].id);
            }
            var list = new List<GigDef>();
            foreach (var id in S.gigs) { var g = Gig(id); if (g != null) list.Add(g); }
            return list;
        }

        public double GigPay(GigDef g) => Math.Round(sim.economy.Wage(g.pay));

        public bool CanDoGig(GigDef g, string placeId, out string reason)
        {
            reason = "";
            if (g == null || !S.gigs.Contains(g.id)) { reason = "Esse trabalho já não está disponível"; return false; }
            if (!sim.crime.IsOwnHome(placeId) || !P.HasItem("computador")) { reason = "Trabalho online se faz no seu computador, em casa"; return false; }
            if (sim.PlayerAge < 14) { reason = "A partir dos 14 anos"; return false; }
            if (P.Skill(g.skill) < g.minSkill - 15f) { reason = "Exige mais " + sim.content.SkillName(g.skill).ToLowerInvariant() + " (" + Math.Round(P.Skill(g.skill)) + " de " + (g.minSkill - 15f) + ")"; return false; }
            if (S.gigDay == sim.Today && S.gigsToday >= GigsPerDay) { reason = "Dois trabalhos por dia é o limite"; return false; }
            if (P.needs.energy < 15) { reason = "Você está cansado demais"; return false; }
            return true;
        }

        /// <summary>Does a job: the hours, then what the client thought of it. <paramref name="roll"/> fixes the luck (tests).</summary>
        public ActionResult DoGig(GigDef g, string placeId, float? roll = null)
        {
            if (!CanDoGig(g, placeId, out string reason)) return ActionResult.Fail(reason);
            float skill = P.Skill(g.skill);
            sim.activities.Perform(sim.content.activities["trabalho_online"], g.minutes, placeId, true);
            if (S.gigDay != sim.Today) { S.gigDay = sim.Today; S.gigsToday = 0; }
            S.gigsToday++;
            S.gigs.Remove(g.id);
            // One to five stars: what the worker knows against what the job asked, and a little of the client's mood.
            float quality = MathUtil.Clamp((skill - g.minSkill + 25f) / 50f + ((roll ?? sim.Rng.Value()) - 0.5f) * 0.3f, 0f, 1f);
            int stars = 1 + (int)Math.Round(quality * 4f);
            double gross = Math.Round(GigPay(g) * (0.4 + 0.15 * stars));
            double tax = sim.economy.IncomeTax(gross);
            var eco = sim.state.economy;
            sim.economy.Transfer(eco.worldAccountId, P.accountId, gross - tax, "Trabalho online: " + g.title);
            if (tax > 0) sim.economy.Transfer(eco.worldAccountId, eco.treasuryAccountId, tax, "Imposto sobre a renda");
            sim.economy.NoteEarned(gross - tax);
            S.gigEarned += gross - tax;
            S.gigsDone++;
            S.rating = MathUtil.Clamp100(MathUtil.Lerp(S.rating, stars * 20f, 0.25f));
            P.AddSkill(g.skill, 0.8f);
            if (stars == 5) P.attr.Add("reputation", 0.1f);
            string text = g.title + ": " + stars + (stars == 1 ? " estrela" : " estrelas") + ", " + GameCalendar.Money(gross - tax) + " na conta.";
            sim.Log(LogKind.Career, text);
            return ActionResult.Ok(text);
        }

        // ------------------------------------------------------------------ breaking in: the puzzle

        public HackState Hack => S.hack;

        /// <summary>How hard a lock is, and how much help practice gives.</summary>
        void Shape(HackState h, int severity)
        {
            float skill = P.Skill("programacao");
            int positions = severity <= 2 ? 4 : 5;
            h.symbols = Math.Min(Symbols.Length, 4 + severity);
            h.attemptsLeft = 7 + (severity >= 3 ? 1 : 0) + (int)(skill / 30f);
            h.hintsLeft = (int)(skill / 40f);
            h.severity = severity;
            h.secret = new List<int>();
            h.known = new List<int>();
            for (int i = 0; i < positions; i++) { h.secret.Add(sim.Rng.Range(0, h.symbols)); h.known.Add(-1); }
        }

        /// <summary>Sits down at a system: the hour is spent, and the lock appears.</summary>
        public ActionResult StartHack(CrimeDef crime, string placeId)
        {
            if (S.hack != null) return ActionResult.Fail("Você já está no meio de uma invasão");
            if (!CanUse(placeId, out string reason)) return ActionResult.Fail(reason);
            var begun = sim.crime.BeginHack(crime, placeId);
            if (!begun.success) return begun;
            var h = new HackState { crimeId = crime.id, placeId = placeId, title = crime.name };
            Shape(h, crime.severity);
            S.hack = h;
            return ActionResult.Ok("Você está dentro da rede. Falta a fechadura.");
        }

        public List<ContractDef> Contracts()
        {
            long week = GameCalendar.SeasonIndex(sim.Today);
            if (S.contractsWeek != week)
            {
                S.contractsWeek = week;
                var pool = new List<ContractDef>(sim.content.contracts);
                pool.Sort((a, b) =>
                {
                    float x = Roll("contract" + a.id, week), y = Roll("contract" + b.id, week);
                    return x != y ? x.CompareTo(y) : string.CompareOrdinal(a.id, b.id);
                });
                S.contracts = new List<string>();
                for (int i = 0; i < pool.Count && i < ContractsOnOffer; i++) S.contracts.Add(pool[i].id);
            }
            var list = new List<ContractDef>();
            foreach (var id in S.contracts) { var c = Contract(id); if (c != null) list.Add(c); }
            return list;
        }

        public bool CanTakeContract(ContractDef c, string placeId, out string reason)
        {
            reason = "";
            if (c == null || !S.contracts.Contains(c.id)) { reason = "Esse serviço já foi dado a outro"; return false; }
            if (S.hack != null) { reason = "Você já está no meio de uma invasão"; return false; }
            if (!CanBrowse(placeId, out reason)) return false;
            if (P.Skill("programacao") < c.minSkill) { reason = "Exige programação " + c.minSkill; return false; }
            if (P.needs.energy < 12) { reason = "Você está cansado demais"; return false; }
            return true;
        }

        public ActionResult TakeContract(ContractDef c, string placeId)
        {
            if (!CanTakeContract(c, placeId, out string reason)) return ActionResult.Fail(reason);
            sim.crime.MarketVisit();
            sim.time.Advance(60);
            S.contracts.Remove(c.id);
            var h = new HackState { contractId = c.id, placeId = placeId, title = c.title, pay = Math.Round(sim.economy.Price(c.pay)) };
            Shape(h, c.severity);
            S.hack = h;
            return ActionResult.Ok("Serviço aceito. Falta a fechadura.");
        }

        public ActionResult Press(int symbol)
        {
            var h = S.hack;
            if (h == null) return ActionResult.Fail("Nenhuma invasão em curso");
            if (symbol < 0 || symbol >= h.symbols) return ActionResult.Fail("Símbolo inválido");
            if (h.guess.Count >= h.secret.Count) return ActionResult.Fail("A sequência está completa: confirme ou apague");
            h.guess.Add(symbol);
            return ActionResult.Ok("");
        }

        public ActionResult Erase()
        {
            var h = S.hack;
            if (h == null || h.guess.Count == 0) return ActionResult.Fail("Nada para apagar");
            h.guess.RemoveAt(h.guess.Count - 1);
            return ActionResult.Ok("");
        }

        /// <summary>Uses what practice taught: one position of the sequence is shown.</summary>
        public ActionResult Hint()
        {
            var h = S.hack;
            if (h == null) return ActionResult.Fail("Nenhuma invasão em curso");
            if (h.hintsLeft <= 0) return ActionResult.Fail("Você não conhece mais nenhum atalho neste sistema");
            for (int i = 0; i < h.secret.Count; i++)
            {
                if (h.known[i] >= 0) continue;
                h.known[i] = h.secret[i];
                h.hintsLeft--;
                return ActionResult.Ok("Posição " + (i + 1) + ": " + Symbols[h.secret[i]] + ".");
            }
            return ActionResult.Fail("Todas as posições já são conhecidas");
        }

        /// <summary>How many symbols of a guess are right and in place, and how many are right but elsewhere.</summary>
        public static void Compare(List<int> secret, List<int> guess, out int exact, out int misplaced)
        {
            exact = 0;
            var left = new int[16];
            var mine = new int[16];
            for (int i = 0; i < secret.Count; i++)
            {
                if (i < guess.Count && guess[i] == secret[i]) exact++;
                else { left[secret[i]]++; if (i < guess.Count) mine[guess[i]]++; }
            }
            misplaced = 0;
            for (int s = 0; s < left.Length; s++) misplaced += Math.Min(left[s], mine[s]);
        }

        static string Show(List<int> seq)
        {
            var parts = new List<string>();
            foreach (int s in seq) parts.Add(Symbols[s]);
            return string.Join(" ", parts);
        }

        /// <summary>Tries the sequence. Right: the system opens. Wrong: one attempt less and a little more of a trail.</summary>
        public ActionResult Submit()
        {
            var h = S.hack;
            if (h == null) return ActionResult.Fail("Nenhuma invasão em curso");
            if (h.guess.Count < h.secret.Count) return ActionResult.Fail("Faltam " + (h.secret.Count - h.guess.Count) + " símbolos");
            Compare(h.secret, h.guess, out int exact, out int misplaced);
            h.attemptsMade++;
            if (exact == h.secret.Count) return Win();
            h.attemptsLeft--;
            h.history.Add(Show(h.guess) + "  →  " + exact + " no lugar · " + misplaced + " fora do lugar");
            while (h.history.Count > 12) h.history.RemoveAt(0);
            h.guess.Clear();
            sim.crime.HackSlip(h.placeId);
            if (h.attemptsLeft <= 0) return Lose();
            return ActionResult.Ok(exact + " no lugar certo, " + misplaced + " certos fora do lugar. Restam " + h.attemptsLeft + " tentativas.");
        }

        ActionResult Win()
        {
            var h = S.hack;
            S.hack = null;
            S.hacksWon++;
            if (h.contractId != "") return sim.crime.EndContract(h.title, h.severity, h.pay, h.placeId, true, false);
            var crime = sim.content.crime.crimes.Find(c => c.id == h.crimeId);
            return crime != null ? sim.crime.EndHack(crime, h.placeId, true, false) : ActionResult.Ok("O sistema abriu.");
        }

        /// <summary>
        /// The attempts ran out. Losing always costs something: either the system strikes back and takes money from the
        /// player's own account, or the intrusion is traced and an investigation opens. The hardest systems do both.
        /// </summary>
        ActionResult Lose()
        {
            var h = S.hack;
            S.hack = null;
            S.hacksLost++;
            bool strike = sim.PlayerMoney >= sim.economy.Price(20) && (h.severity >= 4 || sim.Rng.Chance(0.5f));
            bool investigate = !strike || h.severity >= 4;
            double taken = strike ? sim.crime.CounterStrike(h.severity) : 0;
            if (taken <= 0) investigate = true;
            ActionResult end;
            if (h.contractId != "") end = sim.crime.EndContract(h.title, h.severity, h.pay, h.placeId, false, investigate);
            else
            {
                var crime = sim.content.crime.crimes.Find(c => c.id == h.crimeId);
                end = crime != null ? sim.crime.EndHack(crime, h.placeId, false, investigate) : ActionResult.Ok("O sistema travou você para fora.");
            }
            string cost = (taken > 0 ? " O sistema revidou e levou " + GameCalendar.Money(taken) + " da sua conta." : "") + (investigate ? " A invasão foi rastreada: há uma investigação." : "");
            sim.Log(LogKind.Life, h.title + ": as tentativas acabaram." + cost, true);
            return ActionResult.Ok(end.message + cost);
        }

        /// <summary>Pulls out before the attempts end: nothing gained, a little trail left.</summary>
        public ActionResult Abort()
        {
            var h = S.hack;
            if (h == null) return ActionResult.Fail("Nenhuma invasão em curso");
            S.hack = null;
            sim.crime.HackSlip(h.placeId);
            sim.crime.HackSlip(h.placeId);
            return ActionResult.Ok("Você saiu antes de ser pego. Ficou algum rastro.");
        }

        // ------------------------------------------------------------------ the anonymous market

        public bool CanBrowse(string placeId, out string reason)
        {
            reason = "";
            if (!CanUse(placeId, out reason)) return false;
            if (!sim.crime.Available) { reason = "A partir dos " + sim.content.crime.minAge + " anos"; return false; }
            if (P.Skill("programacao") < MarketSkill && !sim.crime.Anonymous) { reason = "Você não sabe chegar lá: programação " + MarketSkill + " ou uma rede anônima"; return false; }
            return true;
        }

        public double MarketPrice(MarketDef m) => Math.Round(sim.economy.Price(m.price));

        public bool CanOrder(MarketDef m, string placeId, out string reason)
        {
            reason = "";
            if (m == null) { reason = "Item desconhecido"; return false; }
            if (!CanBrowse(placeId, out reason)) return false;
            if (m.kind != "anon" && S.orders.Count >= MaxOrders) { reason = "Há encomendas demais a caminho"; return false; }
            if (m.kind == "item" && P.HasItem(m.item)) { reason = "Você já tem"; return false; }
            if (m.kind == "item" && S.orders.Exists(o => o.marketId == m.id)) { reason = "Já está a caminho"; return false; }
            if (!sim.crime.CanAffordShadow(MarketPrice(m))) { reason = "Custa " + GameCalendar.Money(MarketPrice(m)); return false; }
            if (m.kind != "anon" && sim.crime.PickupPlaces(PlayerTown).Count == 0) { reason = "Não há ponto de retirada nesta cidade"; return false; }
            return true;
        }

        string PlayerTown { get { string d = sim.state.meta.districtId; return string.IsNullOrEmpty(d) ? sim.content.world.startDistrict : d; } }

        /// <summary>Buys on the anonymous market. Objects and merchandise arrive days later at a pickup point of the town.</summary>
        public ActionResult Order(MarketDef m, string placeId)
        {
            if (!CanOrder(m, placeId, out string reason)) return ActionResult.Fail(reason);
            if (m.kind == "anon") return sim.crime.BuyAnonymity();
            double price = MarketPrice(m);
            if (!sim.crime.PayShadow(price, "Compra anônima")) return ActionResult.Fail("Custa " + GameCalendar.Money(price));
            sim.crime.MarketVisit();
            var points = sim.crime.PickupPlaces(PlayerTown);
            string pickup = points[(int)(Roll("pickup" + m.id, sim.Today) * points.Count) % points.Count];
            S.orders.Add(new DarkOrder { marketId = m.id, pickup = pickup, arriveDay = sim.Today + m.days, paid = price });
            string text = m.name + ": chega em " + GameCalendar.FormatDay(sim.Today + m.days) + ", para retirar em " + sim.content.PlaceName(pickup) + ".";
            sim.Log(LogKind.Life, "Encomenda feita. " + text);
            return ActionResult.Ok(text);
        }

        /// <summary>Picks a parcel up. It may be watched. <paramref name="roll"/> fixes the luck (tests).</summary>
        public ActionResult Collect(DarkOrder order, float? roll = null)
        {
            if (order == null || !S.orders.Contains(order)) return ActionResult.Fail("Não há encomenda sua aqui");
            if (order.arriveDay > sim.Today) return ActionResult.Fail("Ainda não chegou");
            var m = Item(order.marketId);
            S.orders.Remove(order);
            sim.time.Advance(15);
            if (m == null) return ActionResult.Ok("O pacote estava vazio.");
            if ((roll ?? sim.Rng.Value()) < sim.crime.ParcelRisk(order.pickup))
            {
                sim.crime.ParcelCaught(m.name, m.severity);
                return ActionResult.Ok("A encomenda estava sendo vigiada. Você perdeu o pacote" + (m.severity >= 3 ? " e a liberdade." : " e saiu correndo."));
            }
            if (m.kind == "goods")
            {
                double worth = MathUtil.Round2(order.paid * m.value);
                sim.crime.AddGoods(worth);
                return ActionResult.Ok("Mercadoria que vale " + GameCalendar.Money(worth) + ": falta achar quem compre.");
            }
            P.items[m.item] = P.ItemCount(m.item) + 1;
            sim.Log(LogKind.Life, "Você retirou a encomenda: " + m.name + ".", true);
            return ActionResult.Ok(m.name + " está com você.");
        }

        public List<DarkOrder> Orders => S.orders;
        public float Rating => S.rating;

        // ------------------------------------------------------------------ screens

        static string Stars(float rating) => (rating / 20f).ToString("0.0") + " de 5";

        /// <summary>The desktop: what the machine in front of the player can do.</summary>
        public UiPage Desktop(string placeId)
        {
            if (S.hack != null) return HackPage(placeId);
            var page = new UiPage { title = "Computador" };
            page.rebuild = () => Desktop(placeId);
            bool home = sim.crime.IsOwnHome(placeId);
            page.Text(home ? "O seu computador, em casa." : "Uma hora alugada em " + sim.content.PlaceName(placeId) + ". Trabalho online só no seu computador.");
            page.Header("Trabalho");
            page.Button("Trabalhos online", "Avaliação " + Stars(S.rating) + " · " + S.gigsDone + " feitos · " + GameCalendar.Money(S.gigEarned) + " ganhos", () => GigsPage(placeId));
            page.Header("Rede anônima");
            bool browse = CanBrowse(placeId, out string why);
            page.Button("Mercado", browse ? "O que não se vende em loja, entregue num ponto de retirada" : why, () => MarketPage(placeId), browse);
            page.Button("Invasões", browse ? "Sistemas para abrir, por conta própria ou por encomenda" : why, () => HacksPage(placeId), browse);
            if (S.orders.Count > 0)
            {
                page.Header("Encomendas a caminho");
                foreach (var o in S.orders)
                {
                    var m = Item(o.marketId);
                    page.Row(m != null ? m.name : "Pacote", o.arriveDay <= sim.Today ? "chegou" : GameCalendar.FormatDay(o.arriveDay), "Retirar em " + sim.content.PlaceName(o.pickup));
                }
            }
            return page;
        }

        public UiPage GigsPage(string placeId)
        {
            var page = new UiPage { title = "Trabalhos online" };
            page.rebuild = () => GigsPage(placeId);
            page.Stat("Sua avaliação", S.rating / 100f, Stars(S.rating));
            page.Text("Quatro trabalhos novos por semana. Quanto melhor a avaliação, melhores os clientes. Até dois por dia.");
            var gigs = Gigs();
            if (gigs.Count == 0) page.Text("Nada mais nesta semana.");
            foreach (var gig in gigs)
            {
                var g = gig;
                bool can = CanDoGig(g, placeId, out string why);
                float skill = P.Skill(g.skill);
                string fit = skill >= g.minSkill + 15 ? "você domina" : skill >= g.minSkill ? "no seu nível" : "puxado para você";
                page.Button(g.title, can ? GameCalendar.FormatDuration(g.minutes) + " · até " + GameCalendar.Money(Math.Round(GigPay(g) * 1.15)) + " · " + sim.content.SkillName(g.skill) + " · " + fit : why,
                    () => { sim.Notify(DoGig(g, placeId).message); return null; }, can);
            }
            return page;
        }

        public UiPage MarketPage(string placeId)
        {
            var page = new UiPage { title = "Mercado anônimo" };
            page.rebuild = () => MarketPage(placeId);
            page.Text(sim.crime.Anonymous ? "Você está numa rede anônima: as compras não deixam rastro." : "Sem rede anônima, cada compra deixa rastro.");
            page.Row("Dinheiro sem origem", GameCalendar.Money(sim.crime.Dirty), "As compras usam esse primeiro, depois a sua conta");
            foreach (var item in sim.content.market)
            {
                var m = item;
                bool can = CanOrder(m, placeId, out string why);
                page.Button(m.name + " — " + GameCalendar.Money(MarketPrice(m)), can ? m.desc + (m.kind == "anon" ? "" : " · chega em " + m.days + " dias") : why,
                    () => { sim.Notify(Order(m, placeId).message); return null; }, can);
            }
            return page;
        }

        public UiPage HacksPage(string placeId)
        {
            if (S.hack != null) return HackPage(placeId);
            var page = new UiPage { title = "Invasões" };
            page.rebuild = () => HacksPage(placeId);
            page.Text("Cada sistema tem uma sequência secreta. Você tem um número de tentativas; cada erro deixa rastro. Se as tentativas acabam, você perde dinheiro ou vira alvo de investigação.");
            page.Row("Vencidas e perdidas", S.hacksWon + " · " + S.hacksLost, "Rastro digital: " + Math.Round(sim.state.crime.trace));
            page.Header("Por conta própria");
            foreach (var crime in sim.crime.CyberCrimes())
            {
                var c = crime;
                bool can = sim.crime.CanCommit(c, placeId, out string why);
                page.Button(c.name, can ? GameCalendar.FormatDuration(c.minutes) + " · dificuldade " + c.severity + " de 4" + (c.desc != "" ? " · " + c.desc : "") : why,
                    () => { var r = StartHack(c, placeId); if (!r.success) sim.Notify(r.message); return null; }, can);
            }
            page.Header("Por encomenda");
            var contracts = Contracts();
            if (contracts.Count == 0) page.Text("Nenhum serviço novo nesta semana.");
            foreach (var contract in contracts)
            {
                var c = contract;
                bool can = CanTakeContract(c, placeId, out string why);
                page.Button(c.title, can ? "Pagam " + GameCalendar.Money(Math.Round(sim.economy.Price(c.pay))) + " · dificuldade " + c.severity + " de 4" : why,
                    () => { var r = TakeContract(c, placeId); if (!r.success) sim.Notify(r.message); return null; }, can);
            }
            return page;
        }

        /// <summary>The lock: the sequence being built, what earlier attempts revealed, and the keys.</summary>
        public UiPage HackPage(string placeId)
        {
            var h = S.hack;
            if (h == null) return Desktop(placeId);
            var page = new UiPage { title = h.title };
            page.rebuild = () => S.hack != null ? HackPage(placeId) : Desktop(placeId);
            page.Text("Descubra a sequência de " + h.secret.Count + " símbolos entre " + string.Join(" ", new List<string>(Symbols).GetRange(0, h.symbols)) + ". Um símbolo pode se repetir.");
            page.Stat("Tentativas", h.attemptsLeft / (float)(h.attemptsLeft + h.attemptsMade), h.attemptsLeft + " restantes");
            foreach (var line in h.history) page.Row(line, "");
            var shown = new List<string>();
            for (int i = 0; i < h.secret.Count; i++) shown.Add(i < h.guess.Count ? Symbols[h.guess[i]] : h.known[i] >= 0 ? "(" + Symbols[h.known[i]] + ")" : "_");
            page.Row("Sua sequência", string.Join(" ", shown), "Entre parênteses: o que você já sabe");
            for (int s = 0; s < h.symbols; s++)
            {
                int symbol = s;
                page.Button(Symbols[symbol], "", () => { Press(symbol); return null; }, h.guess.Count < h.secret.Count);
            }
            page.Button("Apagar o último", "", () => { Erase(); return null; }, h.guess.Count > 0);
            page.Button("Confirmar a sequência", h.guess.Count < h.secret.Count ? "Faltam " + (h.secret.Count - h.guess.Count) : "Um erro custa uma tentativa e deixa rastro",
                () => { sim.Notify(Submit().message); return null; }, h.guess.Count == h.secret.Count);
            page.Button("Usar um atalho", h.hintsLeft > 0 ? "Revela uma posição · restam " + h.hintsLeft : "Mais programação, mais atalhos", () => { sim.Notify(Hint().message); return null; }, h.hintsLeft > 0);
            page.Button("Sair agora", "Nada ganho, um pouco de rastro, nenhuma punição", () => { sim.Notify(Abort().message); return null; });
            return page;
        }
    }
}
