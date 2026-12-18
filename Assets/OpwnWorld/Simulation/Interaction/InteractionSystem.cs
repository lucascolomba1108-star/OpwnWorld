using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Generic interaction architecture: given what the player tapped, every registered provider contributes the actions
    /// it knows about. Adding a new feature to all establishments means adding one provider, not editing each place.
    /// </summary>
    public class InteractionSystem
    {
        readonly Simulation sim;
        readonly List<IInteractionProvider> providers = new List<IInteractionProvider>();

        public InteractionSystem(Simulation sim)
        {
            this.sim = sim;
            Register(new FarmInteractions(sim));
            Register(new EducationInteractions(sim));
            Register(new CareerInteractions(sim));
            Register(new ActivityInteractions(sim));
            Register(new ShopInteractions(sim));
            Register(new HomeInteractions(sim));
            Register(new SocialInteractions(sim));
            Register(new TransportInteractions(sim));
            Register(new FurnitureInteractions(sim));
        }

        public void Register(IInteractionProvider provider) => providers.Add(provider);

        public List<InteractionOption> GetOptions(InteractionTarget target)
        {
            var list = new List<InteractionOption>();
            foreach (var p in providers) p.Collect(target, list);
            return list;
        }

        public string Title(InteractionTarget t)
        {
            if (t.kind == TargetKind.Npc) return sim.GetCharacter(t.npcId)?.FullName ?? "";
            if (t.kind == TargetKind.Object && ObjectNames.TryGetValue(t.objectType, out var n)) return n;
            if (t.kind == TargetKind.Object && FurnitureSystem.TypeName(t.objectType) != null) return FurnitureSystem.TypeName(t.objectType);
            return sim.content.PlaceName(t.placeId);
        }

        public string Subtitle(InteractionTarget t)
        {
            if (t.kind == TargetKind.Npc)
            {
                var npc = sim.GetCharacter(t.npcId);
                if (npc == null) return "";
                var r = sim.relationships.Ensure(npc);
                return RelationshipSystem.KindLabel(r.kind) + " · " + npc.AgeYears(sim.Today) + " anos · afinidade " + r.affinity.ToString("0") + " · " + sim.npcs.ActivityAt(npc, sim.Now);
            }
            if (t.kind == TargetKind.Object) return sim.content.PlaceName(t.placeId);
            var type = sim.content.TypeOf(t.placeId);
            if (type == null) return "";
            if (type.id == "home") return sim.housing.PlayerHome == t.placeId ? "Seu lar" : "Residência";
            string hours = type.openFrom <= 0 && type.openTo >= 24 ? "Aberto 24 h" : "Aberto das " + type.openFrom + "h às " + type.openTo + "h";
            return type.name + " · " + hours;
        }

        public bool IsOpen(string placeId)
        {
            var type = sim.content.TypeOf(placeId);
            if (type == null) return true;
            int hour = GameCalendar.MinuteOfDay(sim.Now) / 60;
            return hour >= type.openFrom && hour < type.openTo;
        }

        static readonly Dictionary<string, string> ObjectNames = new Dictionary<string, string>
        {
            { "farm_plot", "Lote da cooperativa" },
            { "bed", "Cama" }, { "fridge", "Geladeira" }, { "table", "Mesa" }, { "shower", "Chuveiro" }, { "sofa", "Sofá" },
            { "desk", "Escrivaninha" }, { "stove", "Fogão" }, { "shelf", "Prateleira" }, { "checkout", "Caixa" }, { "counter", "Balcão" },
            { "board", "Quadro" }, { "bookshelf", "Biblioteca" }, { "playground", "Parquinho" }, { "bench", "Banco da praça" },
            { "fountain", "Chafariz" }, { "fountain_grand", "Chafariz" }, { "gazebo", "Coreto" }, { "busstop", "Ponto de ônibus" }
        };
    }

    // ---------------------------------------------------------------------------------------------- providers

    abstract class ProviderBase : IInteractionProvider
    {
        protected readonly Simulation sim;
        protected ProviderBase(Simulation sim) { this.sim = sim; }
        public abstract void Collect(InteractionTarget target, List<InteractionOption> into);

        protected bool PlayerLivesAt(string placeId) => sim.housing.PlayerHome == placeId;
        protected string TypeId(string placeId) => sim.content.TypeOf(placeId)?.id ?? "";
    }

    /// <summary>Furniture of the player's home: any piece can be picked up and moved from its own panel.</summary>
    class FurnitureInteractions : ProviderBase
    {
        public FurnitureInteractions(Simulation sim) : base(sim) { }

        public override void Collect(InteractionTarget t, List<InteractionOption> into)
        {
            if (t.kind != TargetKind.Object || t.objectX < 0 || !PlayerLivesAt(t.placeId) || sim.PlayerAge < FurnitureSystem.MinAge) return;
            string key = sim.furniture.KeyAt(t.placeId, t.objectX, t.objectZ);
            var item = sim.furniture.Item(key);
            if (item == null) return;
            if (item.fixture && sim.PlayerIsDependent) return;
            into.Add(new InteractionOption
            {
                id = "move_furniture", label = "Mudar de lugar", detail = "Arrumar a casa: mover, girar ou guardar", instant = true,
                execute = () => sim.furniture.RequestEdit(key),
            });
        }
    }

    /// <summary>Data-defined activities offered by a place type or by an object inside it.</summary>
    class ActivityInteractions : ProviderBase
    {
        public ActivityInteractions(Simulation sim) : base(sim) { }

        public override void Collect(InteractionTarget t, List<InteractionOption> into)
        {
            if (t.kind == TargetKind.Npc) return;
            string type = TypeId(t.placeId);
            if (type == "home" && !PlayerLivesAt(t.placeId)) return;
            var found = new List<KeyValuePair<ActivityDef, InteractionOption>>();
            foreach (var a in sim.content.activityList)
            {
                bool offered;
                if (t.kind == TargetKind.Object) offered = a.places.Contains(t.objectType);
                else
                {
                    offered = a.places.Contains(type);
                    if (!offered)
                        foreach (var tag in a.places)
                            if (sim.world.HasObjectType(t.placeId, tag)) { offered = true; break; }
                }
                if (!offered) continue;
                if (a.special == "meal" && type != "home") continue;   // the pantry is at home; elsewhere you buy food
                int age = sim.PlayerAge;
                if (age < a.minAge - 2 || age > a.maxAge) continue;   // hide what is far out of reach, show what is almost unlocked
                var act = a;
                bool ok = sim.activities.CanPerform(act, out string reason, t.placeId);
                string detail = GameCalendar.FormatDuration(sim.activities.ManualMinutes(act));
                if (act.cost > 0) detail += " · " + GameCalendar.Money(sim.economy.Price(act.cost));
                // Grounded: the outing is refused, but the player may choose to sneak out (a risk drawn from the parents' diligence).
                bool sneak = !ok && sim.youth.CanSneak(act, t.placeId);
                var option = new InteractionOption
                {
                    id = "act:" + act.id, label = act.name, detail = ok ? detail : sneak ? reason + " · dá para escapar, com risco" : reason, enabled = ok || sneak,
                    progressVerb = act.verb != "" ? act.verb : act.name,
                    execute = ok ? (Func<ActionResult>)(() => sim.activities.PerformManual(act, t.placeId)) : null
                };
                if (sneak)
                    option.children = () => new List<InteractionOption>
                    {
                        new InteractionOption
                        {
                            id = "sneak:" + act.id, label = "Sair escondido", progressVerb = "Saindo de fininho",
                            detail = detail + " · se os pais perceberem, o castigo aumenta", execute = () => sim.youth.SneakOut(act, t.placeId)
                        }
                    };
                found.Add(new KeyValuePair<ActivityDef, InteractionOption>(act, option));
            }
            // Adding a computer or a shelf must not bury the destination's main activities.
            if (t.kind == TargetKind.Place && type != "home" && found.Count > 8)
            {
                var local = found.FindAll(pair => pair.Key.places.Contains(type));
                if (local.Count <= 5)
                {
                    foreach (var pair in local) into.Add(pair.Value);
                    found.RemoveAll(pair => pair.Key.places.Contains(type));
                }
            }
            AddGrouped(t, found, into);
        }

        /// <summary>
        /// A home offers dozens of chores: on a place they are folded into one entry per area of life (bundles stay on top),
        /// on an object the short list is shown as it is.
        /// </summary>
        static void AddGrouped(InteractionTarget t, List<KeyValuePair<ActivityDef, InteractionOption>> found, List<InteractionOption> into)
        {
            if (t.kind == TargetKind.Object || found.Count <= 8)
            {
                foreach (var kv in found) into.Add(kv.Value);
                return;
            }
            // The core actions (no frequency in the data: sleep, eat, shower, rest...) and the bundles always stay on top.
            foreach (var kv in found) if (kv.Key.IsBundle || kv.Key.frequency == "") into.Add(kv.Value);
            foreach (string cat in ActivityCategories.Order)
            {
                var members = new List<InteractionOption>();
                foreach (var kv in found) if (!kv.Key.IsBundle && kv.Key.frequency != "" && kv.Key.category == cat) members.Add(kv.Value);
                if (members.Count == 0) continue;
                if (members.Count == 1) { into.Add(members[0]); continue; }
                int usable = 0;
                foreach (var m in members) if (m.enabled) usable++;
                var list = members;
                into.Add(new InteractionOption
                {
                    id = "cat:" + cat, label = ActivityCategories.Name(cat), detail = usable + " de " + members.Count + " disponíveis",
                    enabled = usable > 0, children = () => list
                });
            }
            foreach (var kv in found)
                if (!kv.Key.IsBundle && kv.Key.frequency != "" && !ActivityCategories.Known(kv.Key.category)) into.Add(kv.Value);
        }
    }

    class ShopInteractions : ProviderBase
    {
        public ShopInteractions(Simulation sim) : base(sim) { }

        public override void Collect(InteractionTarget t, List<InteractionOption> into)
        {
            if (t.kind == TargetKind.Npc) return;
            string unit=MallLayout.Department(sim.world.Building(t.placeId),t);
            if (t.kind == TargetKind.Object && unit=="" && t.objectType != "shelf" && t.objectType != "checkout" && t.objectType != "counter") return;
            var items = sim.inventory.SoldAt(t.placeId);
            if(unit!="") items.RemoveAll(item=>!MallLayout.Stocks(unit,item.category));
            if (items.Count == 0) return;
            bool open = sim.interactions.IsOpen(t.placeId);
            string placeId = t.placeId;
            into.Add(new InteractionOption
            {
                id = "shop", label = unit==""?"Fazer compras":unit, detail = open ? items.Count + " produtos" : "Fechado agora", enabled = open,
                children = () =>
                {
                    var list = new List<InteractionOption>();
                    foreach (var item in items)
                    {
                        var it = item;
                        bool ok = sim.inventory.CanBuy(it, out string reason);
                        list.Add(new InteractionOption
                        {
                            id = "buy:" + it.id, label = it.name + " — " + GameCalendar.Money(sim.economy.Price(it.price)),
                            detail = ok ? it.desc : reason, enabled = ok, progressVerb = "Comprando",
                            execute = () => sim.inventory.Buy(it, placeId)
                        });
                    }
                    return list;
                }
            });
        }
    }

    class CareerInteractions : ProviderBase
    {
        public CareerInteractions(Simulation sim) : base(sim) { }

        public override void Collect(InteractionTarget t, List<InteractionOption> into)
        {
            if (t.kind == TargetKind.Npc) return;
            if (t.kind == TargetKind.Object && t.objectType != "checkout" && t.objectType != "counter" && t.objectType != "board") return;
            var biz = sim.BusinessAt(t.placeId);
            if (biz == null) return;
            var p = sim.Player;
            bool worksHere = p.job != null && p.job.businessId == biz.id;
            bool owner = biz.ownerId == p.id;

            if (worksHere && sim.career.HasShiftJob(p))
            {
                bool can = sim.career.CanWorkNow(out string reason);
                string hours = p.job.partTime ? "13h–17h" : "8h–17h";
                into.Add(new InteractionOption
                {
                    id = "work", label = "Trabalhar (turno " + hours + ")", detail = can ? "Participar do turno e tomar decisões" : reason, enabled = can,
                    progressVerb = "Trabalhando", execute = () => WithDeltas(() => sim.career.WorkNow())
                });
                into.Add(new InteractionOption
                {
                    id = "boss", label = "Conversar com o gerente", detail = sim.career.Title(p) + " · desempenho " + p.job.performance.ToString("0"),
                    children = () =>
                    {
                        // Pay and terms depend on who the boss is and on what the player brings to the table (see Career/WorkLife).
                        var talk = sim.work.BossOptions();
                        talk.Add(new InteractionOption { id = "quit", label = "Pedir demissão", detail = "Você deixa o cargo imediatamente", progressVerb = "Conversando",
                            execute = () => { sim.career.Quit(p); return ActionResult.Ok("Você pediu demissão."); } });
                        return talk;
                    }
                });
            }
            if ((worksHere && sim.career.IsManager(p)) || owner)
                into.Add(new InteractionOption
                {
                    id = "manage", label = "Administrar", detail = "Reunião de gestão · 2 h", progressVerb = "Em reunião",
                    execute = () => owner && !worksHere ? ManageAsOwner(biz) : WithDeltas(() => sim.career.Manage())
                });
            if (owner)
                into.Add(InteractionOption.Disabled("Resultado da última semana", "Receita " + GameCalendar.MoneyShort(biz.lastRevenue) + " · lucro " + GameCalendar.MoneyShort(biz.lastProfit)));

            if (sim.business.IsFactory(biz) && t.kind == TargetKind.Place)
                into.Add(new InteractionOption
                {
                    id = "products", label = "Produtos fabricados aqui", detail = owner ? "Crie produtos e mude preços no app Empresas" : sim.business.ActiveProducts(biz).Count + " no catálogo",
                    children = () =>
                    {
                        var list = new List<InteractionOption>();
                        foreach (var row in sim.business.Catalogue(biz)) list.Add(InteractionOption.Disabled(row[0], row[1]));
                        if (list.Count == 0) list.Add(InteractionOption.Disabled("Nada em produção", "A fábrica só atende encomendas"));
                        return list;
                    }
                });

            var openings = sim.career.GetOpenings(p, t.placeId);
            if (openings.Count > 0)
                into.Add(new InteractionOption
                {
                    id = "jobs", label = "Procurar emprego", detail = openings.Count + (openings.Count == 1 ? " vaga" : " vagas"),
                    children = () =>
                    {
                        var list = new List<InteractionOption>();
                        foreach (var o in sim.career.GetOpenings(p, t.placeId))
                        {
                            var opening = o;
                            list.Add(new InteractionOption
                            {
                                id = "apply:" + o.professionId, label = o.title + " — " + GameCalendar.Money(o.salary) + " por semana",
                                detail = o.eligible ? (o.partTime ? "Meio período · entrevista de 1 h" : "Período integral · entrevista de 1 h") : o.reason,
                                enabled = o.eligible, progressVerb = "Em entrevista", execute = () => sim.career.Interview(opening)
                            });
                        }
                        return list;
                    }
                });

            var type = sim.content.TypeOf(t.placeId);
            if (type != null && type.canBuy && !owner && t.kind == TargetKind.Place)
            {
                bool can = sim.business.CanBuy(biz, out string reason);
                into.Add(new InteractionOption
                {
                    id = "buybiz", label = "Comprar estabelecimento", detail = can ? "Valor: " + GameCalendar.MoneyShort(sim.business.Valuation(biz)) : reason, enabled = can,
                    progressVerb = "Negociando",
                    execute = () => sim.business.Buy(biz) ? ActionResult.Ok("Negócio fechado! " + biz.name + " agora é seu.") : ActionResult.Fail("A compra não foi concluída.")
                });
            }
        }

        ActionResult ManageAsOwner(BusinessState biz)
        {
            // An owner employed elsewhere still manages: temporarily act through the owned business context.
            sim.time.Advance(120, sim.content.activities["work_shift"]);
            sim.Player.AddSkill("gestao", 0.5f);
            biz.quality = MathUtil.Clamp(biz.quality + 0.02f, 0.6f, 1.5f);
            return ActionResult.Ok("Você revisou as contas e orientou a equipe de " + biz.name + ".");
        }

        ActionResult WithDeltas(Func<ActionResult> run)
        {
            var snap = Snapshot.Take(sim);
            var r = run();
            if (r.success) r.deltas = snap.Diff(sim);
            return r;
        }
    }

    class EducationInteractions : ProviderBase
    {
        public EducationInteractions(Simulation sim) : base(sim) { }

        public override void Collect(InteractionTarget t, List<InteractionOption> into)
        {
            if (t.kind == TargetKind.Npc) return;
            string type = TypeId(t.placeId);
            var p = sim.Player;
            if ((type == "school" || (sim.neighborhood.Campus!="" && sim.neighborhood.Campus==t.placeId)) && (t.kind == TargetKind.Place || t.objectType == "desk" || t.objectType == "board"))
            {
                if (p.education.InBasicSchool)
                {
                    bool can = sim.education.CanAttendNow(out string reason);
                    into.Add(new InteractionOption
                    {
                        id = "class", label = "Assistir aula", detail = can ? "Até 12:00 · " + sim.education.Describe(p) : reason, enabled = can, progressVerb = "Em aula",
                        execute = () =>
                        {
                            var snap = Snapshot.Take(sim);
                            var r = sim.education.AttendNow();
                            if (r.success) r.deltas = snap.Diff(sim);
                            return r;
                        }
                    });
                }
                else if (t.kind == TargetKind.Place) into.Add(InteractionOption.Disabled("Assistir aula", "Você não é aluno desta escola"));
            }
            if (type == "college" && t.kind == TargetKind.Place)
            {
                if (p.education.InCourse)
                {
                    bool can = sim.education.CanAttendCourseNow(out string reason);
                    into.Add(new InteractionOption
                    {
                        id = "course", label = "Assistir aula do curso", detail = can ? sim.content.courses[p.education.courseId].name + " · 19h–22h" : reason, enabled = can,
                        progressVerb = "Em aula", execute = () => sim.education.AttendCourseNow()
                    });
                }
                into.Add(new InteractionOption { id = "courses", label = "Cursos e matrículas", detail = "Universidade, cursos técnicos e educação de adultos", children = () => CourseOptions(sim) });
            }
        }

        public static List<InteractionOption> CourseOptions(Simulation sim)
        {
            var list = new List<InteractionOption>();
            foreach (var c in sim.content.courseList)
            {
                var course = c;
                bool can = sim.education.CanEnroll(course, out string reason);
                string length = GameCalendar.FormatMonths(course.months);
                if (course.cutoff >= 0)
                    list.Add(new InteractionOption
                    {
                        id = "vest:" + course.id, label = course.name + " — exame de admissão (gratuito)",
                        detail = can ? length + " · nota de corte " + course.cutoff.ToString("0.0") + " · sua nota estimada " + sim.education.EntranceScore(sim.Player).ToString("0.0") : reason,
                        enabled = can, progressVerb = "Fazendo a prova", execute = () => sim.education.TryPublic(course)
                    });
                list.Add(new InteractionOption
                {
                    id = "enroll:" + course.id, label = course.name + (course.tuition > 0 ? " — " + GameCalendar.Money(sim.economy.Price(course.tuition)) + " por semana" : " — gratuito"),
                    detail = can ? length + " · aulas à noite" : reason, enabled = can, progressVerb = "Fazendo matrícula", execute = () => sim.education.EnrollPrivate(course)
                });
            }
            return list;
        }
    }

    class HomeInteractions : ProviderBase
    {
        public HomeInteractions(Simulation sim) : base(sim) { }

        public override void Collect(InteractionTarget t, List<InteractionOption> into)
        {
            if (t.kind != TargetKind.Place || TypeId(t.placeId) != "home") return;
            var place = sim.content.places[t.placeId];
            if (PlayerLivesAt(t.placeId))
            {
                into.Add(new InteractionOption
                {
                    id = "house_state", label = "Estado da casa", detail = "Limpeza, roupa, louça, lixo, papéis...",
                    children = () =>
                    {
                        var list = new List<InteractionOption>();
                        foreach (var kv in sim.household.Status())
                            list.Add(InteractionOption.Disabled(HouseholdSystem.Label(kv.Key), HouseholdSystem.Describe(kv.Value) + " (" + kv.Value.ToString("0") + ")"));
                        return list;
                    }
                });
                if (sim.PlayerIsDependent && sim.PlayerAge >= 14)
                    into.Add(new InteractionOption
                    {
                        id = "contribute", label = "Ajudar nas contas de casa", detail = "Escolha um valor",
                        children = () =>
                        {
                            var list = new List<InteractionOption>();
                            foreach (double v in new[] { 15.0, 50.0, 125.0 })
                            {
                                double amount = v;
                                bool can = sim.PlayerMoney >= sim.economy.Price(amount);
                                list.Add(new InteractionOption
                                {
                                    id = "contribute:" + v, label = "Dar " + GameCalendar.Money(sim.economy.Price(amount)), detail = can ? "Sua família fica mais tranquila" : "Você não tem esse valor",
                                    enabled = can, progressVerb = "Conversando", execute = () => sim.housing.Contribute(amount)
                                });
                            }
                            return list;
                        }
                    });
            }
            else if (place.rentable)
            {
                bool can = sim.housing.CanRent(place, out string reason);
                into.Add(new InteractionOption
                {
                    id = "rent", label = "Alugar este imóvel", detail = can ? GameCalendar.Money(sim.economy.Price(place.rent)) + " por semana + caução" : reason, enabled = can,
                    progressVerb = "Assinando contrato", execute = () => sim.housing.Rent(place)
                });
            }
        }
    }

    class SocialInteractions : ProviderBase
    {
        public SocialInteractions(Simulation sim) : base(sim) { }

        public override void Collect(InteractionTarget t, List<InteractionOption> into)
        {
            if (t.kind == TargetKind.Npc)
            {
                var npc = sim.GetCharacter(t.npcId);
                if (npc != null && npc.alive) sim.relationships.CollectActions(npc, into);
                return;
            }
            if (t.kind != TargetKind.Place) return;
            var people = sim.npcs.PeopleAt(t.placeId, sim.Now);
            if (people.Count == 0) return;
            int hour = GameCalendar.MinuteOfDay(sim.Now) / 60;
            bool asleep = TypeId(t.placeId) == "home" && (hour < 6 || hour >= 22);
            into.Add(new InteractionOption
            {
                id = "people", knownNonempty = true, label = TypeId(t.placeId) == "home" && !PlayerLivesAt(t.placeId) ? "Visitar moradores" : "Pessoas aqui",
                detail = asleep ? "Todos dormindo" : people.Count + (people.Count == 1 ? " pessoa" : " pessoas"), enabled = !asleep,
                children = () =>
                {
                    var list = new List<InteractionOption>();
                    foreach (var npc in sim.npcs.PeopleAt(t.placeId, sim.Now))
                    {
                        var person = npc;
                        var r = sim.relationships.Ensure(person);
                        list.Add(new InteractionOption
                        {
                            id = "npc:" + person.id, knownNonempty = true, label = person.FullName,
                            detail = RelationshipSystem.KindLabel(r.kind) + " · afinidade " + r.affinity.ToString("0"),
                            children = () => { var sub = new List<InteractionOption>(); sim.relationships.CollectActions(person, sub); return sub; }
                        });
                    }
                    return list;
                }
            });
        }
    }

    /// <summary>
    /// The bus stop links the city: a ride to another stop of the same map, or a round trip to a place that is not on
    /// any map — fare and time, then the destination's own interactions apply. Other cities are reached from the bus
    /// terminal (the coach, or the road with a vehicle of one's own) and from the airport (a flight).
    /// </summary>
    class TransportInteractions : ProviderBase
    {
        public const int TravelMinutes = TravelSystem.BusMinutes;
        public TransportInteractions(Simulation sim) : base(sim) { }

        public override void Collect(InteractionTarget t, List<InteractionOption> into)
        {
            string kind = TypeId(t.placeId);
            if (kind == "bus_terminal" || kind == "airport") { Journeys(t, kind == "airport", into); return; }
            if (kind != "bus_stop") return;
            double fare = sim.economy.Price(sim.content.economy.busFare);
            // A town with no terminal of its own: the coach calls at the bus stop.
            if (sim.travel.PlaceOfType(sim.world.DistrictOf(t.placeId) ?? sim.travel.District, "bus_terminal") == null) Journeys(t, false, into);
            // City bus: the other stops of this map.
            if (sim.world.IsOnMap(t.placeId))
                foreach (var stop in sim.world.stops)
                {
                    if (stop == t.placeId) continue;
                    string to = stop;
                    bool can = sim.PlayerMoney >= fare;
                    string sector = sim.world.SectorName(sim.world.SectorOf(stop) ?? "");
                    into.Add(new InteractionOption
                    {
                        id = "stop:" + to, label = "Ônibus para " + (sector != "" ? sector : sim.content.PlaceName(stop)),
                        detail = can ? sim.content.PlaceName(stop) + " · " + GameCalendar.Money(fare) + " · " + sim.travel.StopMinutes(t.placeId, to) + " min (ou vá a pé, de graça)"
                                     : "Você não tem dinheiro para a passagem (" + GameCalendar.Money(fare) + "): dá para ir a pé",
                        enabled = can, progressVerb = "No ônibus", execute = () => sim.travel.RideToStop(to)
                    });
                }
            foreach (var place in sim.content.placeList)
            {
                if (!place.offMap || place.type == "residential") continue;
                var dest = place;
                var inner = sim.interactions.GetOptions(InteractionTarget.Place(dest.id));
                if (inner.Count == 0) continue;
                into.Add(new InteractionOption
                {
                    id = "bus:" + dest.id, label = "Ir para " + dest.name, detail = "Ônibus " + GameCalendar.Money(fare) + " por trecho · " + TravelMinutes + " min",
                    children = () => Wrap(sim.interactions.GetOptions(InteractionTarget.Place(dest.id)))
                });
            }
        }

        static string Hours(int minutes) => minutes < 60 ? minutes + " min" : minutes % 60 == 0 ? minutes / 60 + " h" : minutes / 60 + " h " + minutes % 60 + " min";

        /// <summary>Trips to the other cities: flights at the airport; the coach and the road at the bus terminal.</summary>
        void Journeys(InteractionTarget t, bool plane, List<InteractionOption> into)
        {
            string here = sim.world.DistrictOf(t.placeId) ?? sim.travel.District;
            if (here != sim.travel.District) return;
            var ownDef = sim.vehicles.Def(sim.travel.Vehicle);
            foreach (var district in sim.world.Districts)
            {
                if (district.id == here) continue;
                string to = district.id;
                if (plane)
                {
                    if (sim.travel.PlaceOfType(to, "airport") == null) continue;
                    double ticket = sim.travel.FlightFare;
                    bool pays = sim.PlayerMoney >= ticket;
                    into.Add(new InteractionOption
                    {
                        id = "fly:" + to, label = "Voar para " + district.name,
                        detail = pays ? "Passagem " + GameCalendar.Money(ticket) + " · " + Hours(TravelSystem.FlightMinutes) + " · você desembarca no aeroporto de lá"
                                      : "Você não tem dinheiro para a passagem (" + GameCalendar.Money(ticket) + ")",
                        enabled = pays, progressVerb = "Voando", execute = () => sim.travel.Fly(to)
                    });
                    continue;
                }
                double fare = sim.travel.CoachFare;
                bool can = sim.PlayerMoney >= fare;
                into.Add(new InteractionOption
                {
                    id = "coach:" + to, label = "Ônibus de viagem para " + district.name,
                    detail = can ? "Passagem " + GameCalendar.Money(fare) + " · " + Hours(TravelSystem.CoachMinutes) + " · você desce na rodoviária de lá"
                                 : "Você não tem dinheiro para a passagem (" + GameCalendar.Money(fare) + ")",
                    enabled = can, progressVerb = "Na estrada", execute = () => sim.travel.Ride(to)
                });
                if (ownDef != null)
                    into.Add(new InteractionOption
                    {
                        id = "drive:" + to, label = "Pegar a estrada " + sim.travel.ModeLabel + ": " + district.name,
                        detail = ownDef.name + " · " + Hours(TravelSystem.RoadMinutes(ownDef)), progressVerb = "Na estrada", execute = () => sim.travel.Drive(to)
                    });
            }
        }

        List<InteractionOption> Wrap(List<InteractionOption> options)
        {
            foreach (var o in options)
            {
                o.dialogueNpcId = "";   // far away there is no face-to-face overlay: the talk runs as a quick action with the fare
                if (o.children != null)
                {
                    var inner = o.children;
                    o.children = () => Wrap(inner());
                }
                if (o.execute != null)
                {
                    var run = o.execute;
                    o.execute = () =>
                    {
                        double fare = sim.economy.Price(sim.content.economy.busFare * 2);
                        if (!sim.economy.Transfer(sim.Player.accountId, sim.state.economy.treasuryAccountId, fare, "Ônibus"))
                            return ActionResult.Fail("Você não tem dinheiro para a passagem (" + GameCalendar.Money(fare) + " ida e volta).");
                        sim.time.Advance(TravelMinutes);
                        var r = run();
                        sim.time.Advance(TravelMinutes);
                        return r;
                    };
                }
            }
            return options;
        }
    }
}
