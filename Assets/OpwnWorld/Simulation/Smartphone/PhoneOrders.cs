using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public struct RideQuote
    {
        public bool ok;
        public string why, note;
        public int minutes;
        public double price;
    }

    /// <summary>
    /// What the phone brings to the door or takes the player to: food delivery from the city's restaurants, online
    /// shopping that arrives days later, and rides to any place. Money always moves between accounts (the restaurant or
    /// the shop is paid, the rest goes to the outside of the city); nothing is created or destroyed here.
    /// </summary>
    public class PhoneOrders
    {
        readonly Simulation sim;
        public PhoneOrders(Simulation sim) { this.sim = sim; }

        PhoneExtras X => sim.state.phone.extras;
        CharacterState P => sim.Player;

        public const int MinAge = 14, MaxFoodInFlight = 3, MaxShopInFlight = 6, OrdersKept = 20, RidesKept = 8;
        public const float FoodMarkup = 1.35f, OnlineDiscount = 0.92f, DelayChance = 0.12f;
        public const double FoodFeeBase = 3.0, ShippingBase = 2.5, FreeShippingFrom = 60.0;
        public static readonly string[] FoodTypes = { "restaurant", "pizzeria", "cafe", "bar", "ice_cream" };

        static string StatusName(string s)
        {
            switch (s)
            {
                case "preparing": return "Em preparo";
                case "shipped": return "A caminho";
                case "onway": return "Saiu para entrega";
                case "delivered": return "Entregue";
                default: return "Cancelado";
            }
        }

        bool Active(DeliveryOrder o) => o.status == "preparing" || o.status == "shipped" || o.status == "onway";

        int InFlight(string kind) { int n = 0; foreach (var o in X.orders) if (o.kind == kind && Active(o)) n++; return n; }
        public int ActiveCount { get { int n = 0; foreach (var o in X.orders) if (Active(o)) n++; return n; } }

        void Trim()
        {
            while (X.orders.Count > OrdersKept)
            {
                int old = X.orders.FindIndex(o => !Active(o));
                if (old < 0) break;
                X.orders.RemoveAt(old);
            }
        }

        // ------------------------------------------------------------------ food delivery

        public List<BusinessState> Restaurants()
        {
            var list = new List<BusinessState>();
            string city = sim.travel.District;
            foreach (var b in sim.state.businesses)
            {
                var type = sim.content.TypeOf(b.placeId);
                if (type == null || Array.IndexOf(FoodTypes, type.id) < 0) continue;
                if (sim.world.DistrictOf(b.placeId) != city || !sim.world.IsOnMap(b.placeId)) continue;
                list.Add(b);
            }
            return list;
        }

        public List<ItemDef> Menu(BusinessState b)
        {
            var list = new List<ItemDef>();
            foreach (var item in sim.inventory.SoldAt(b.placeId))
                if (item.category == "refeicao" || item.category == "comida") list.Add(item);
            return list;
        }

        public double FoodPrice(ItemDef item) => MathUtil.Round2(sim.economy.Price(item.price) * FoodMarkup);
        public double FoodFee(BusinessState b) => MathUtil.Round2(sim.economy.Price(FoodFeeBase + sim.travel.CellsTo(b.placeId) / 100.0));
        public int FoodMinutes(BusinessState b) => 15 + Math.Min(35, sim.travel.CellsTo(b.placeId) / 10);

        public string FoodBlock(BusinessState b, ItemDef item)
        {
            if (sim.PlayerAge < MinAge) return "A partir de " + MinAge + " anos";
            if (!sim.interactions.IsOpen(b.placeId)) return "Fechado agora";
            var type = sim.content.TypeOf(b.placeId);
            int eta = FoodMinutes(b);
            if (type != null && type.openTo < 24 && (GameCalendar.MinuteOfDay(sim.Now) + eta) / 60 >= type.openTo) return "Fecha antes de entregar";
            if (sim.PlayerAge < item.minAge) return "A partir de " + item.minAge + " anos";
            if (InFlight("food") >= MaxFoodInFlight) return "Muitos pedidos a caminho";
            double total = FoodPrice(item) + FoodFee(b);
            if (sim.PlayerMoney < total) return "Faltam " + GameCalendar.Money(total - sim.PlayerMoney);
            return "";
        }

        public ActionResult OrderFood(BusinessState b, ItemDef item)
        {
            string block = FoodBlock(b, item);
            if (block != "") return ActionResult.Fail(block + ".");
            var snap = Snapshot.Take(sim);
            double price = FoodPrice(item), fee = FoodFee(b);
            if (!sim.economy.PlayerPay(price, b.placeId, "Pedido: " + item.name)) return ActionResult.Fail("Dinheiro insuficiente.");
            if (!sim.economy.Transfer(P.accountId, sim.state.economy.worldAccountId, fee, "Taxa de entrega"))
            {
                sim.economy.Transfer(b.accountId, P.accountId, price, "Pedido desfeito");
                b.weekRevenue = Math.Max(0, b.weekRevenue - price);
                return ActionResult.Fail("Dinheiro insuficiente para a taxa.");
            }
            int eta = FoodMinutes(b);
            var o = new DeliveryOrder
            {
                id = "ord_" + (++X.orderSeq), kind = "food", businessId = b.id, placeId = b.placeId, itemId = item.id, itemName = item.name,
                status = "onway", price = price, fee = fee, placedAt = sim.Now, arriveAt = sim.Now + eta
            };
            X.orders.Add(o);
            Trim();
            sim.time.Advance(2);
            var r = ActionResult.Ok(item.name + " pedido em " + b.name + ": chega em cerca de " + eta + " min.");
            r.deltas = snap.Diff(sim, 2);
            return r;
        }

        // ------------------------------------------------------------------ online shopping

        public double OnlinePrice(ItemDef item) => MathUtil.Round2(sim.economy.Price(item.price * OnlineDiscount));
        public double Shipping(double subtotal) => subtotal >= sim.economy.Price(FreeShippingFrom) ? 0 : MathUtil.Round2(sim.economy.Price(ShippingBase));

        public static bool OnlineCategory(string c) => c != "refeicao" && c != "comida";

        BusinessState SellerFor(ItemDef item)
        {
            string city = sim.travel.District;
            foreach (var b in sim.state.businesses)
            {
                var type = sim.content.TypeOf(b.placeId);
                if (type != null && type.sells.Contains(item.category) && sim.world.DistrictOf(b.placeId) == city) return b;
            }
            return null;
        }

        public string ShopBlock(ItemDef item)
        {
            if (sim.PlayerAge < 16) return "A partir de 16 anos";
            if (sim.PlayerAge < item.minAge) return "A partir de " + item.minAge + " anos";
            if (InFlight("shop") >= MaxShopInFlight) return "Muitos pedidos em andamento";
            bool pending = X.orders.Exists(o => o.kind == "shop" && o.itemId == item.id && Active(o));
            var h = sim.HouseholdOf(P);
            if (item.homeUpgrade && ((h != null && h.upgrades.Contains(item.id)) || pending)) return "Já instalado ou a caminho";
            if (!item.consumable && item.meals == 0 && !item.homeUpgrade && item.category != "presentes" && (P.HasItem(item.id) || pending)) return "Você já tem";
            double total = OnlinePrice(item) + Shipping(OnlinePrice(item));
            if (sim.PlayerMoney < total) return "Faltam " + GameCalendar.Money(total - sim.PlayerMoney);
            return "";
        }

        public ActionResult OrderOnline(ItemDef item)
        {
            string block = ShopBlock(item);
            if (block != "") return ActionResult.Fail(block + ".");
            var snap = Snapshot.Take(sim);
            double price = OnlinePrice(item), fee = Shipping(price);
            var seller = SellerFor(item);
            string to = seller != null ? seller.accountId : sim.state.economy.worldAccountId;
            if (!sim.economy.Transfer(P.accountId, to, price, "Compra online: " + item.name)) return ActionResult.Fail("Dinheiro insuficiente.");
            if (seller != null) seller.weekRevenue += price;
            if (!sim.economy.Transfer(P.accountId, sim.state.economy.worldAccountId, fee, "Frete"))
            {
                Refund(new DeliveryOrder { businessId = seller?.id ?? "", price = price, fee = 0 });
                return ActionResult.Fail("Dinheiro insuficiente para o frete.");
            }
            long today = sim.Today;
            int days = sim.Rng.Range(2, 5);               // 2 to 4 days in all
            int hour = sim.Rng.Range(9, 18);
            var o = new DeliveryOrder
            {
                id = "ord_" + (++X.orderSeq), kind = "shop", businessId = seller?.id ?? "", itemId = item.id, itemName = item.name, status = "preparing",
                price = price, fee = fee, placedAt = sim.Now, shipAt = (today + 1) * GameCalendar.MinutesPerDay + 8 * 60,
                arriveAt = (today + days) * GameCalendar.MinutesPerDay + hour * 60
            };
            X.orders.Add(o);
            Trim();
            sim.time.Advance(3);
            var r = ActionResult.Ok(item.name + " comprado: chega em " + days + (days == 1 ? " dia." : " dias."));
            r.deltas = snap.Diff(sim, 2);
            return r;
        }

        public bool CanCancel(DeliveryOrder o) => o.kind == "shop" && o.status == "preparing" && sim.Now < o.shipAt;

        public ActionResult Cancel(DeliveryOrder o)
        {
            if (!CanCancel(o)) return ActionResult.Fail("Esse pedido já saiu e não pode mais ser cancelado.");
            Refund(o);
            o.status = "cancelled";
            return ActionResult.Ok("Pedido cancelado: " + GameCalendar.Money(o.price + o.fee) + " devolvidos.");
        }

        void Refund(DeliveryOrder o)
        {
            var seller = sim.GetBusiness(o.businessId);
            string world = sim.state.economy.worldAccountId;
            double back = 0;
            if (seller != null) back = sim.economy.TransferUpTo(seller.accountId, P.accountId, o.price, "Reembolso");
            if (seller != null) seller.weekRevenue = Math.Max(0, seller.weekRevenue - back);
            double rest = MathUtil.Round2(o.price - back + o.fee);
            if (rest > 0) sim.economy.Transfer(world, P.accountId, rest, "Reembolso");
        }

        // ------------------------------------------------------------------ time: what arrives

        /// <summary>After the clock moved: shipped orders and orders that reached the door.</summary>
        public void Tick()
        {
            long now = sim.Now;
            foreach (var o in X.orders)
            {
                if (o.kind == "shop" && o.status == "preparing" && now >= o.shipAt) o.status = "shipped";
                if (Active(o) && now >= o.arriveAt) Deliver(o);
            }
        }

        void Deliver(DeliveryOrder o)
        {
            o.status = "delivered";
            if (!sim.content.items.TryGetValue(o.itemId, out var item)) return;
            sim.inventory.Receive(item);
            string where = o.kind == "food" ? "Seu pedido chegou: " + o.itemName + "." : "Sua encomenda chegou: " + o.itemName + ".";
            sim.phone.notices.Add("entrega", o.kind == "food" ? "Pedido entregue" : "Encomenda entregue", where);
            sim.Notify(where);
            sim.Log(LogKind.Money, where, false);
        }

        /// <summary>Start of a day: a shop order due today may be late.</summary>
        public void DayStart(long day)
        {
            foreach (var o in X.orders)
            {
                if (o.kind != "shop" || !Active(o) || o.delayed || o.arriveAt / GameCalendar.MinutesPerDay != day) continue;
                if (PhoneKit.Roll(o.id, day) >= DelayChance) continue;
                int extra = PhoneKit.Roll(o.id, day, 2) < 0.5f ? 1 : 2;
                o.arriveAt += extra * GameCalendar.MinutesPerDay;
                o.delayed = true;
                sim.phone.notices.Add("entrega", "Encomenda atrasou", o.itemName + " atrasou " + extra + (extra == 1 ? " dia." : " dias."));
            }
        }

        // ------------------------------------------------------------------ rides

        public RideQuote Quote(string placeId)
        {
            var q = new RideQuote { why = "", note = "" };
            if (string.IsNullOrEmpty(placeId) || sim.world.DistrictOf(placeId) == null) { q.why = "Esse lugar não é atendido"; return q; }
            if (placeId == sim.state.meta.locationPlaceId) { q.why = "Você já está aqui"; return q; }
            int hour = GameCalendar.MinuteOfDay(sim.Now) / 60;
            double surge = 1.0;
            if (hour >= 22 || hour < 5) { surge = 1.5; q.note = "tarifa noturna"; }
            else if (!GameCalendar.IsWeekend(sim.Today) && ((hour >= 7 && hour < 9) || (hour >= 17 && hour < 19))) { surge = 1.25; q.note = "horário de pico"; }
            int pickup = 3 + (int)(Rng.Hash01(Rng.StableHash(placeId), sim.Now / 15) * 5);
            double fare = sim.content.economy.busFare;
            if (sim.world.DistrictOf(placeId) == sim.travel.District)
            {
                int cells = sim.travel.CellsTo(placeId);
                if (cells <= TravelSystem.NearCells) { q.why = "É aqui do lado: vá a pé"; return q; }
                q.minutes = Math.Max(3, TravelSystem.BusTime(cells) * 4 / 10) + pickup;
                q.price = MathUtil.Round2(sim.economy.Price(fare * (1.4 + cells / 45.0)) * surge);
            }
            else
            {
                q.minutes = TravelSystem.CoachMinutes * 45 / 100 + pickup;
                q.price = MathUtil.Round2(sim.economy.Price(fare * TravelSystem.CoachFares * 2.5) * surge);
            }
            q.ok = true;
            return q;
        }

        public string RideBlock(string placeId, out RideQuote q)
        {
            q = Quote(placeId);
            if (!q.ok) return q.why;
            if (sim.PlayerAge < MinAge) return "A partir de " + MinAge + " anos";
            if (sim.youth.Grounded) return "Você está de castigo";
            if (sim.PlayerMoney < q.price) return "Faltam " + GameCalendar.Money(q.price - sim.PlayerMoney);
            return "";
        }

        public ActionResult Ride(string placeId)
        {
            string block = RideBlock(placeId, out var q);
            if (block != "") return ActionResult.Fail(block + ".");
            var snap = Snapshot.Take(sim);
            string from = sim.content.PlaceName(sim.state.meta.locationPlaceId);
            BusinessState company = null;
            foreach (var b in sim.state.businesses)
                if (sim.content.TypeOf(b.placeId)?.id == "transport" && (company == null || sim.world.DistrictOf(b.placeId) == sim.travel.District)) company = b;
            bool paid = company != null ? sim.economy.PlayerPay(q.price, company.placeId, "Corrida")
                                        : sim.economy.Transfer(P.accountId, sim.state.economy.worldAccountId, q.price, "Corrida");
            if (!paid) return ActionResult.Fail("Dinheiro insuficiente.");
            sim.time.Advance(q.minutes, sim.activities.Get("rest"));
            sim.travel.Relocate(placeId);
            X.ridesTaken++;
            PhoneKit.AddCapped(X.rides, new RideRecord { day = sim.Today, fromName = from, toName = sim.content.PlaceName(placeId), minutes = q.minutes, price = q.price }, RidesKept);
            var r = ActionResult.Ok("Você chegou em " + sim.content.PlaceName(placeId) + " (" + q.minutes + " min).");
            r.deltas = snap.Diff(sim, 2);
            return r;
        }

        // ------------------------------------------------------------------ pages

        void AddOrders(UiPage page)
        {
            bool any = false;
            for (int i = X.orders.Count - 1; i >= 0; i--)
            {
                var o = X.orders[i];
                if (!Active(o)) continue;
                if (!any) { page.Header("Pedidos em andamento"); any = true; }
                var order = o;
                long left = Math.Max(0, o.arriveAt - sim.Now);
                string eta = o.kind == "food" ? "chega em " + left + " min" : "chega em " + GameCalendar.FormatDays((left + GameCalendar.MinutesPerDay - 1) / GameCalendar.MinutesPerDay) + (o.delayed ? " (atrasou)" : "");
                page.Row(o.itemName, StatusName(o.status), eta + " · " + GameCalendar.Money(o.price + o.fee));
                if (CanCancel(order))
                    page.Button("  Cancelar " + o.itemName, "Antes de sair: devolve " + GameCalendar.Money(o.price + o.fee), () => { sim.Notify(Cancel(order).message); return null; });
            }
        }

        public UiPage FoodPage()
        {
            var page = new UiPage { title = "Entregas", subtitle = "Comida em casa, mais cara que no balcão" };
            AddOrders(page);
            page.Header("Restaurantes que entregam");
            var list = Restaurants();
            if (list.Count == 0) page.Text("Nenhum restaurante entrega por aqui.");
            foreach (var biz in list)
            {
                var b = biz;
                bool open = sim.interactions.IsOpen(b.placeId);
                page.Button(b.name, (open ? "Aberto" : "Fechado agora") + " · entrega em cerca de " + FoodMinutes(b) + " min · taxa " + GameCalendar.Money(FoodFee(b)), () => MenuPage(b));
            }
            return page;
        }

        UiPage MenuPage(BusinessState b)
        {
            var page = new UiPage { title = b.name, subtitle = "Taxa de entrega " + GameCalendar.Money(FoodFee(b)) + " · cerca de " + FoodMinutes(b) + " min" };
            page.rebuild = () => MenuPage(b);
            AddOrders(page);
            page.Header("Cardápio");
            foreach (var it in Menu(b))
            {
                var item = it;
                string block = FoodBlock(b, item);
                page.Button(item.name + " — " + GameCalendar.Money(FoodPrice(item)), block != "" ? block : "No balcão: " + GameCalendar.Money(sim.economy.Price(item.price)) + " · mata a fome onde você estiver", () => { sim.Notify(PhoneKit.WithDeltas(OrderFood(b, item))); return null; }, block == "");
            }
            return page;
        }

        static string CategoryName(string c)
        {
            switch (c)
            {
                case "mercado": return "Mercado";
                case "papelaria": return "Papelaria";
                case "brinquedos": return "Brinquedos";
                case "eletronicos": return "Eletrônicos";
                case "roupas": return "Roupas";
                case "casa": return "Casa";
                case "presentes": return "Presentes";
                default: return c;
            }
        }

        public UiPage ShopPage()
        {
            var page = new UiPage { title = "Marketplace", subtitle = "Compras online · chegam em 2 a 4 dias" };
            AddOrders(page);
            page.Header("Departamentos");
            var seen = new List<string>();
            foreach (var item in sim.content.itemList)
                if (OnlineCategory(item.category) && !seen.Contains(item.category)) seen.Add(item.category);
            foreach (var c in seen)
            {
                string cat = c;
                int n = 0;
                foreach (var item in sim.content.itemList) if (item.category == cat) n++;
                page.Button(CategoryName(cat), n + (n == 1 ? " produto" : " produtos"), () => CategoryPage(cat));
            }
            page.Text("Cerca de " + (int)Math.Round((1 - OnlineDiscount) * 100) + "% mais barato que na loja, mais frete de " + GameCalendar.Money(Shipping(0)) + " (grátis a partir de " + GameCalendar.Money(sim.economy.Price(FreeShippingFrom)) + "). Dá para cancelar antes de a encomenda sair.");
            return page;
        }

        UiPage CategoryPage(string cat)
        {
            var page = new UiPage { title = CategoryName(cat), subtitle = "Marketplace" };
            page.rebuild = () => CategoryPage(cat);
            AddOrders(page);
            page.Header("Produtos");
            foreach (var it in sim.content.itemList)
            {
                if (it.category != cat) continue;
                var item = it;
                string block = ShopBlock(item);
                double price = OnlinePrice(item), fee = Shipping(price);
                page.Button(item.name + " — " + GameCalendar.Money(price), block != "" ? block : "Na loja: " + GameCalendar.Money(sim.economy.Price(item.price)) + " · frete " + (fee > 0 ? GameCalendar.Money(fee) : "grátis"), () => { sim.Notify(PhoneKit.WithDeltas(OrderOnline(item))); return null; }, block == "");
            }
            return page;
        }

        public UiPage RidePage()
        {
            var page = new UiPage { title = "Corridas", subtitle = "Do seu lugar até a porta do destino" };
            page.rebuild = RidePage;
            string at = sim.content.PlaceName(sim.state.meta.locationPlaceId);
            page.Row("Você está em", at != "" ? at : "na rua");
            int hour = GameCalendar.MinuteOfDay(sim.Now) / 60;
            if (hour >= 22 || hour < 5) page.Text("Tarifa noturna: as corridas custam 50% a mais.");
            else if (!GameCalendar.IsWeekend(sim.Today) && ((hour >= 7 && hour < 9) || (hour >= 17 && hour < 19))) page.Text("Horário de pico: as corridas custam 25% a mais.");
            page.Header("Atalhos");
            string home = sim.housing.PlayerHome;
            AddDestination(page, "Casa", home);
            if (P.job != null)
            {
                var biz = sim.GetBusiness(P.job.businessId);
                if (biz != null) AddDestination(page, "Trabalho", biz.placeId);
            }
            if (P.education.InBasicSchool)
            {
                string school = null; int best = int.MaxValue;
                foreach (var pl in sim.content.placeList)
                {
                    if (pl.type != "school" || sim.world.DistrictOf(pl.id) != sim.travel.District || !sim.world.IsOnMap(pl.id)) continue;
                    int c = sim.travel.CellsTo(pl.id);
                    if (c < best) { best = c; school = pl.id; }
                }
                if (school != null) AddDestination(page, "Escola", school);
            }
            page.Header("Por bairro");
            foreach (var sector in sim.world.layout.sectors)
            {
                var s = sector;
                page.Button(s.name, "Escolher o destino", () => SectorPage(s));
            }
            page.Header("Outras cidades");
            foreach (var d in sim.world.Districts)
            {
                if (d.id == sim.travel.District || string.IsNullOrEmpty(d.busStop)) continue;
                AddDestination(page, d.name, d.busStop);
            }
            if (X.rides.Count > 0)
            {
                page.Header("Últimas corridas");
                for (int i = X.rides.Count - 1; i >= 0 && i >= X.rides.Count - 3; i--)
                    page.Row(X.rides[i].toName, GameCalendar.Money(X.rides[i].price), GameCalendar.FormatDay(X.rides[i].day) + " · " + X.rides[i].minutes + " min");
            }
            return page;
        }

        void AddDestination(UiPage page, string label, string placeId)
        {
            string block = RideBlock(placeId, out var q);
            string detail = q.ok ? q.minutes + " min · " + GameCalendar.Money(q.price) + (q.note != "" ? " (" + q.note + ")" : "") + (block != "" ? " · " + block : "") : block;
            page.Button(label + (sim.content.PlaceName(placeId) != "" && sim.content.PlaceName(placeId) != label ? " — " + sim.content.PlaceName(placeId) : ""), detail, () => { sim.Notify(PhoneKit.WithDeltas(Ride(placeId))); return null; }, block == "");
        }

        UiPage SectorPage(SectorDef sector)
        {
            var page = new UiPage { title = sector.name, subtitle = "Corridas" };
            page.rebuild = () => SectorPage(sector);
            foreach (var pl in sim.content.placeList)
            {
                if (pl.offMap || pl.type == "home" || pl.type == "residential" || sim.world.SectorOf(pl.id) != sector.id) continue;
                var type = sim.content.TypeOf(pl.id);
                if (type == null || type.id == "bus_stop") continue;
                AddDestination(page, pl.name, pl.id);
            }
            return page;
        }
    }
}
