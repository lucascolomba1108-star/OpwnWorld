using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>Bonds between people: family, friends, classmates, coworkers, partners. Affinity changes through interaction and decays with neglect.</summary>
    public class RelationshipSystem
    {
        readonly Simulation sim;
        public RelationshipSystem(Simulation sim) { this.sim = sim; }

        public static string KindLabel(RelationKind k)
        {
            switch (k)
            {
                case RelationKind.Friend: return "Amigo(a)";
                case RelationKind.BestFriend: return "Melhor amigo(a)";
                case RelationKind.Classmate: return "Colega de escola";
                case RelationKind.Coworker: return "Colega de trabalho";
                case RelationKind.Boss: return "Chefe";
                case RelationKind.Mother: return "Mãe";
                case RelationKind.Father: return "Pai";
                case RelationKind.Child: return "Filho(a)";
                case RelationKind.Sibling: return "Irmão(ã)";
                case RelationKind.Partner: return "Namorado(a)";
                case RelationKind.Spouse: return "Cônjuge";
                case RelationKind.Rival: return "Rival";
                case RelationKind.Neighbor: return "Vizinho(a)";
                default: return "Conhecido(a)";
            }
        }

        public static bool IsFamily(RelationKind k) => k == RelationKind.Mother || k == RelationKind.Father || k == RelationKind.Child || k == RelationKind.Sibling;

        public void Link(CharacterState a, CharacterState b, RelationKind kindAtoB, RelationKind kindBtoA, float affinity)
        {
            Set(a, b, kindAtoB, affinity);
            Set(b, a, kindBtoA, affinity);
        }

        void Set(CharacterState a, CharacterState b, RelationKind kind, float affinity)
        {
            var r = a.GetRelationship(b.id);
            if (r == null) { r = new Relationship { otherId = b.id, lastDay = sim.Today }; a.relationships.Add(r); }
            r.kind = kind;
            r.affinity = MathUtil.Clamp100(affinity);
        }

        RelationKind DefaultKind(CharacterState npc)
        {
            var p = sim.Player;
            int pa = sim.PlayerAge, na = npc.AgeYears(sim.Today);
            if (p.job != null && npc.job != null && p.job.businessId != "" && p.job.businessId == npc.job.businessId)
                return npc.job.professionId == p.job.professionId && npc.job.level > p.job.level ? RelationKind.Boss : RelationKind.Coworker;
            if (pa < 18 && na >= 6 && na < 18 && Math.Abs(pa - na) <= 3) return RelationKind.Classmate;
            if (sim.content.places.TryGetValue(npc.homePlaceId ?? "", out var home) && !home.offMap) return RelationKind.Neighbor;
            return RelationKind.Acquaintance;
        }

        /// <summary>Gets the player's relationship with an NPC, creating a first-contact record when they meet.</summary>
        public Relationship Ensure(CharacterState npc)
        {
            var p = sim.Player;
            var r = p.GetRelationship(npc.id);
            if (r != null) return r;
            var kind = DefaultKind(npc);
            Link(p, npc, kind, kind == RelationKind.Boss ? RelationKind.Coworker : kind, 18 + npc.personality.kindness * 10);
            return p.GetRelationship(npc.id);
        }

        public int CountOfKind(RelationKind a, RelationKind b)
        {
            int n = 0;
            foreach (var r in sim.Player.relationships)
                if ((r.kind == a || r.kind == b) && (sim.GetCharacter(r.otherId)?.alive ?? false)) n++;
            return n;
        }

        void Change(CharacterState npc, float delta, string memory = null)
        {
            var p = sim.Player;
            var r = Ensure(npc);
            delta = sim.bonds.Damp(npc, delta);
            r.affinity = MathUtil.Clamp100(r.affinity + delta);
            r.lastDay = sim.Today;
            r.interactions++;
            var back = npc.GetRelationship(p.id);
            if (back != null) { back.affinity = MathUtil.Clamp100(back.affinity + delta * 0.9f); back.lastDay = sim.Today; }
            if (memory != null)
            {
                r.history.Add(GameCalendar.FormatDay(sim.Today) + ": " + memory);
                if (r.history.Count > 8) r.history.RemoveAt(0);
            }
            sim.npcs.OnPlayerInteraction(npc, delta, memory);
            UpdateKind(r, npc);
        }

        /// <summary>What others said moved the bond a little: no meeting took place, nothing is remembered.</summary>
        public void Nudge(CharacterState npc, float delta)
        {
            var r = sim.Player.GetRelationship(npc.id);
            if (r == null) return;
            r.affinity = MathUtil.Clamp100(r.affinity + delta);
            var back = npc.GetRelationship(sim.Player.id);
            if (back != null) back.affinity = MathUtil.Clamp100(back.affinity + delta * 0.9f);
            UpdateKind(r, npc);
        }

        /// <summary>Affinity change caused by something said in a conversation; optionally leaves a shared memory.</summary>
        public void Converse(CharacterState npc, float delta, string memory = null) => Change(npc, delta, memory);

        void UpdateKind(Relationship r, CharacterState npc)
        {
            if (IsFamily(r.kind) || r.kind == RelationKind.Partner || r.kind == RelationKind.Spouse || r.kind == RelationKind.Boss) return;
            var old = r.kind;
            if (r.affinity >= 85) r.kind = RelationKind.BestFriend;
            else if (r.affinity >= 55) r.kind = RelationKind.Friend;
            else if (r.affinity < 8) r.kind = RelationKind.Rival;
            else if ((old == RelationKind.Friend || old == RelationKind.BestFriend || old == RelationKind.Rival) && r.affinity < 40 && r.affinity >= 8) r.kind = DefaultKind(npc);
            if (r.kind != old)
            {
                var back = npc.GetRelationship(sim.Player.id);
                if (back != null) back.kind = r.kind;
                if (r.kind == RelationKind.Friend && old != RelationKind.BestFriend) sim.Log(LogKind.Social, npc.firstName + " agora é seu amigo(a).", true);
                else if (r.kind == RelationKind.BestFriend) sim.Log(LogKind.Social, npc.firstName + " se tornou seu(sua) melhor amigo(a).", true);
                else if (r.kind == RelationKind.Rival) sim.Log(LogKind.Social, npc.firstName + " agora não gosta nada de você.", true);
            }
        }

        /// <summary>Used by effects: role is "npc" (event counterpart), "parents", "family", "friends", "classmates", "coworkers", "boss" or "teammates".</summary>
        public void Adjust(string role, string npcId, float delta)
        {
            if (role == "npc" || role == "")
            {
                var npc = sim.GetCharacter(npcId);
                if (npc != null && npc.alive) Change(npc, delta);
                return;
            }
            if (role == "parents") { FamilyReaction(delta); return; }
            foreach (var r in sim.Player.relationships.ToArray())
            {
                var npc = sim.GetCharacter(r.otherId);
                if (npc == null || !npc.alive) continue;
                bool match = role == "friends" ? (r.kind == RelationKind.Friend || r.kind == RelationKind.BestFriend)
                           : role == "coworkers" ? (r.kind == RelationKind.Coworker || r.kind == RelationKind.Boss)
                           : role == "boss" ? r.kind == RelationKind.Boss
                           : role == "family" ? (IsFamily(r.kind) || r.kind == RelationKind.Spouse)
                           : role == "teammates" ? sim.sports.IsTeammate(npc)
                           : role == "classmates" && r.kind == RelationKind.Classmate;
                if (match) Change(npc, delta);
            }
        }

        public void FamilyReaction(float delta)
        {
            if (delta == 0) return;
            foreach (var r in sim.Player.relationships)
            {
                if (r.kind != RelationKind.Mother && r.kind != RelationKind.Father) continue;
                var npc = sim.GetCharacter(r.otherId);
                if (npc == null || !npc.alive) continue;
                r.affinity = MathUtil.Clamp100(r.affinity + delta);
                var back = npc.GetRelationship(sim.Player.id);
                if (back != null) back.affinity = r.affinity;
            }
        }

        List<CharacterState> RoleCandidates(string role)
        {
            var p = sim.Player;
            var list = new List<CharacterState>();
            int pa = sim.PlayerAge;
            foreach (var c in sim.state.characters)
            {
                if (c == p || !c.alive) continue;
                var r = p.GetRelationship(c.id);
                int age = c.AgeYears(sim.Today);
                bool ok = false;
                switch (role)
                {
                    case "classmate": ok = p.education.InBasicSchool && age >= 6 && age < 18 && Math.Abs(age - pa) <= 3 && (r == null || !IsFamily(r.kind)); break;
                    case "friend": ok = r != null && (r.kind == RelationKind.Friend || r.kind == RelationKind.BestFriend); break;
                    case "parent": ok = r != null && (r.kind == RelationKind.Mother || r.kind == RelationKind.Father); break;
                    case "coworker": ok = p.job != null && p.job.businessId != "" && c.job != null && c.job.businessId == p.job.businessId; break;
                    case "boss": ok = p.job != null && p.job.businessId != "" && c.job != null && c.job.businessId == p.job.businessId && (sim.career.IsManager(c) || c.job.level > p.job.level); break;
                    case "neighbor": ok = c.householdId != p.householdId && age >= 18 && sim.content.places.TryGetValue(c.homePlaceId ?? "", out var h) && !h.offMap; break;
                    case "partner": ok = c.id == p.partnerId; break;
                    default: ok = sim.npcs.MatchesRole(role, c, r); break;   // roles driven by the NPCs' inner state
                }
                if (ok) list.Add(c);
            }
            return list;
        }

        public string PickByRole(string role)
        {
            var list = RoleCandidates(role);
            if (list.Count == 0) return null;
            var npc = sim.Rng.Pick(list);
            Ensure(npc);
            return npc.id;
        }

        /// <summary>Shared activities (class, playing, hanging out) slowly build bonds without explicit interaction.</summary>
        public void PassiveContact(string role, float amount)
        {
            var list = RoleCandidates(role);
            if (list.Count == 0) return;
            for (int i = 0; i < 2; i++)
            {
                var npc = sim.Rng.Pick(list);
                float compat = 0.6f + npc.personality.kindness * 0.5f + sim.Player.attr.charisma / 200f;
                var rel = sim.Player.GetRelationship(npc.id);
                float aff = rel != null ? rel.affinity : 0;
                if (aff >= 70) continue; // closer than this takes real, direct interaction
                Change(npc, amount * compat * (1f - aff / 90f));
            }
        }

        /// <summary>Days without contact after which a bond starts to cool. One contact a week keeps any bond steady.</summary>
        public const int NeglectGraceDays = 9;
        /// <summary>Weekly loss of affinity of a neglected friendship (romance cools twice as fast).</summary>
        public const float NeglectDecay = 2f;

        /// <summary>
        /// Every Monday: family ties mend a little on their own, and bonds without contact for more than
        /// <see cref="NeglectGraceDays"/> days cool down. A friend (55) left without any contact drops back to an
        /// acquaintance (below 40) after about nine weeks.
        /// </summary>
        public void WeekTick(long day)
        {
            var p = sim.Player;
            if (p == null || !p.alive) return;
            foreach (var r in p.relationships)
            {
                var npc = sim.GetCharacter(r.otherId);
                if (npc == null || !npc.alive) continue;
                if (IsFamily(r.kind))
                {
                    if (r.affinity < 55) r.affinity += 1f;
                    continue;
                }
                if (day - r.lastDay > NeglectGraceDays && r.affinity > 20)
                {
                    r.affinity -= r.kind == RelationKind.Partner || r.kind == RelationKind.Spouse ? 2f * NeglectDecay : NeglectDecay;
                    UpdateKind(r, npc);
                }
            }
            // A neglected romance ends.
            var partner = sim.GetCharacter(p.partnerId);
            if (partner != null)
            {
                var r = p.GetRelationship(partner.id);
                if (r != null && r.affinity < 35)
                {
                    // A spouse who leaves takes the matter to court: money and children are settled there.
                    if (r.kind == RelationKind.Spouse) sim.kin.Divorce(partner, false, true, true);
                    else
                    {
                        EndRomance(partner);
                        sim.Log(LogKind.Social, partner.firstName + " terminou o relacionamento com você.", true);
                        p.needs.Add("happiness", -15);
                    }
                }
            }
        }

        /// <summary>The romance is over: both are single again and whoever lived in the player's home leaves it.</summary>
        public void EndRomance(CharacterState partner)
        {
            var p = sim.Player;
            p.partnerId = "";
            partner.partnerId = "";
            var r = p.GetRelationship(partner.id);
            if (r != null) { r.kind = RelationKind.Acquaintance; r.affinity = Math.Min(r.affinity, 30); }
            var back = partner.GetRelationship(p.id);
            if (back != null) { back.kind = RelationKind.Acquaintance; back.affinity = Math.Min(back.affinity, 30); }
            sim.family.OnSeparated(partner);
        }

        // ------------------------------------------------------------------ direct social actions

        /// <summary>Dating time before a proposal can be made (half a year).</summary>
        public const int MinDatingDays = GameCalendar.DaysPerYear / 2;

        /// <summary>The player and this NPC become a couple (whoever asked).</summary>
        public void StartDating(CharacterState npc)
        {
            var p = sim.Player;
            var r = Ensure(npc);
            p.partnerId = npc.id; npc.partnerId = p.id; p.partnerSince = sim.Today; npc.partnerSince = sim.Today;
            Link(p, npc, RelationKind.Partner, RelationKind.Partner, Math.Max(r.affinity, 75));
            p.needs.Add("happiness", 18);
            sim.Log(LogKind.Social, "Você e " + npc.firstName + " começaram a namorar.", true);
        }

        bool CanRomance(CharacterState npc, Relationship r)
        {
            int pa = sim.PlayerAge, na = npc.AgeYears(sim.Today);
            if (IsFamily(r.kind)) return false;
            if (pa < 16 || na < 16) return false;
            if ((pa < 18) != (na < 18)) return false;      // minors only date minors
            return Math.Abs(pa - na) <= 12;
        }

        public void CollectActions(CharacterState npc, List<InteractionOption> into)
        {
            var p = sim.Player;
            var r = Ensure(npc);
            int pa = sim.PlayerAge, na = npc.AgeYears(sim.Today);
            bool family = IsFamily(r.kind);

            // Talking is a real conversation (DialogueSystem). The one-line chat below is only the safety net for when no dialogue content fits.
            var talk = sim.dialogue.TalkOption(npc);
            var converse = talk.execute;
            var quick = Social("talk", "Conversar", "15 min", "Conversando", 15, () =>
            {
                float gain = 1.5f + p.attr.communication * 0.03f + npc.personality.kindness * 2f + sim.Rng.Noise(1.2f);
                Change(npc, gain, "conversaram");
                p.attr.Add("communication", 0.15f);
                p.needs.Add("happiness", 2);
                return npc.firstName + ": " + Smalltalk(npc);
            });
            talk.execute = () => converse() ?? quick.execute();
            into.Add(talk);

            // Someone deeply hurt does not want company: first make peace.
            if (sim.bonds.HoldsDeep(npc))
                into.Add(InteractionOption.Disabled(pa < 13 && na < 13 ? "Brincar juntos" : "Passar um tempo juntos", npc.firstName + " não quer ficar perto de você"));
            else if (sim.youth.Grounded && sim.state.meta.locationPlaceId != "" && sim.housing.PlayerHome != sim.state.meta.locationPlaceId && ((pa < 13 && na < 13) || (pa >= 13 && na >= 13)))
                into.Add(InteractionOption.Disabled(pa < 13 && na < 13 ? "Brincar juntos" : "Passar um tempo juntos", "Você está de castigo: nada de sair"));
            else if (pa < 13 && na < 13)
                into.Add(Social("play", "Brincar juntos", "1 h", "Brincando", 60, () =>
                {
                    Change(npc, 4.5f + p.attr.charisma * 0.03f + sim.Rng.Noise(1.5f), "brincaram juntos");
                    p.needs.Add("happiness", 9); p.needs.Add("stress", -8); p.needs.Add("energy", -5);
                    p.attr.Add("charisma", 0.2f); p.attr.Add("fitness", 0.12f);
                    return "Vocês brincaram até cansar.";
                }));
            else if (pa >= 13 && na >= 13)
                into.Add(Social("hangout", "Passar um tempo juntos", "2 h", "Passando um tempo", 120, () =>
                {
                    Change(npc, 5.5f + p.attr.charisma * 0.03f + sim.Rng.Noise(1.5f), "passaram um tempo juntos");
                    p.needs.Add("happiness", 9); p.needs.Add("stress", -10);
                    p.attr.Add("charisma", 0.18f); p.attr.Add("communication", 0.12f);
                    return "Foi um bom tempo com " + npc.firstName + ".";
                }));

            into.Add(Social("help", "Ajudar " + npc.firstName, "1 h", "Ajudando", 60, () =>
            {
                Change(npc, 5f + sim.Rng.Noise(1f), "você ajudou");
                p.attr.Add("reputation", 0.4f); p.attr.Add("discipline", 0.1f); p.needs.Add("energy", -4);
                return npc.firstName + " agradeceu a ajuda.";
            }));

            if (r.kind == RelationKind.Child)
            {
                if (na < 4)
                    into.Add(Social("care_child", "Cuidar de " + npc.firstName, "1 h", "Cuidando", 60, () =>
                    {
                        Change(npc, 4f + sim.Rng.Noise(1f), "você cuidou dela(e)");
                        p.needs.Add("happiness", 7); p.needs.Add("energy", -7); p.attr.Add("discipline", 0.1f);
                        return npc.firstName + " está de banho tomado, alimentado(a) e tranquilo(a).";
                    }));
                else if (na < 13)
                    into.Add(Social("play_child", "Brincar com " + npc.firstName, "1 h", "Brincando", 60, () =>
                    {
                        Change(npc, 5f + sim.Rng.Noise(1.5f), "brincaram juntos");
                        p.needs.Add("happiness", 10); p.needs.Add("stress", -8); p.needs.Add("energy", -5);
                        return npc.firstName + " adorou brincar com você.";
                    }));
                if (na >= 6 && na < 18)
                    into.Add(Social("homework", "Ajudar na lição de casa", "1 h", "Ajudando na lição", 60, () =>
                    {
                        Change(npc, 3f + sim.Rng.Noise(1f), "você ajudou na lição");
                        npc.attr.Add("intelligence", 0.25f); npc.attr.Add("discipline", 0.2f);
                        p.attr.Add("communication", 0.1f); p.needs.Add("energy", -4);
                        return "Lição feita. " + npc.firstName + " entendeu a matéria.";
                    }));
            }
            if ((r.kind == RelationKind.Partner || r.kind == RelationKind.Spouse) && !sim.family.LivesWithPlayer(npc))
            {
                bool can = sim.family.CanMoveIn(npc, out string why) && (r.kind == RelationKind.Spouse || r.affinity >= 80);
                var invite = Social("move_in", "Convidar para morar junto", can ? "15 min" : why != "" ? why : "Exige muita afinidade", "Conversando", 15, () =>
                {
                    if (!sim.family.MoveIn(npc)) return npc.firstName + " não pôde se mudar agora.";
                    Change(npc, 4f, "foram morar juntos");
                    p.needs.Add("happiness", 12);
                    return npc.firstName + " aceitou! Vocês agora moram juntos.";
                });
                invite.enabled = can;
                into.Add(invite);
            }

            sim.bonds.CollectActions(npc, into);
            sim.initiative.CollectInvite(npc, into);

            if ((r.kind == RelationKind.Mother || r.kind == RelationKind.Father) && sim.PlayerIsDependent)
            {
                bool cooled = sim.state.meta.cooldowns.TryGetValue("askmoney", out long until) && until > sim.Today;
                var opt = Social("ask_money", "Pedir um dinheirinho", cooled ? "Você pediu há pouco tempo" : "5 min", "Pedindo", 5, () =>
                {
                    sim.state.meta.cooldowns["askmoney"] = sim.Today + GameCalendar.DaysPerWeek;
                    var h = sim.HouseholdOf(p);
                    var acc = h != null ? sim.GetAccount(h.accountId) : null;
                    double amount = sim.economy.Price(4 + pa);
                    if (acc != null && acc.balance > sim.economy.Price(30) && r.affinity > 35 && sim.economy.Transfer(acc.id, p.accountId, amount, "Presente da família"))
                    {
                        Change(npc, -1f);
                        return npc.firstName + " te deu " + GameCalendar.Money(amount) + ".";
                    }
                    Change(npc, -0.5f);
                    return npc.firstName + ": \"Agora não dá, o dinheiro está curto.\"";
                });
                opt.enabled = !cooled;
                into.Add(opt);
                sim.youth.CollectParentActions(npc, r, into);
            }

            if (CanRomance(npc, r))
            {
                bool npcFree = npc.partnerId == "" || npc.partnerId == p.id;
                if (r.kind != RelationKind.Partner && r.kind != RelationKind.Spouse)
                {
                    var flirt = Social("flirt", "Paquerar", npcFree ? "15 min" : npc.firstName + " é comprometido(a)", "Paquerando", 15, () =>
                    {
                        float chance = 0.25f + p.attr.charisma / 160f + (r.affinity - 40) / 120f;
                        if (sim.Rng.Value() < chance) { Change(npc, 4.5f, "trocaram olhares"); p.needs.Add("happiness", 4); return npc.firstName + " sorriu e entrou na brincadeira."; }
                        Change(npc, -3f); p.needs.Add("happiness", -2);
                        return npc.firstName + " ficou sem graça e mudou de assunto.";
                    });
                    flirt.enabled = npcFree && p.partnerId == "";
                    into.Add(flirt);
                    if (r.affinity >= 68 && npcFree && p.partnerId == "")
                        into.Add(Social("date", "Pedir em namoro", "15 min", "Se declarando", 15, () =>
                        {
                            if (sim.Rng.Value() < 0.45f + (r.affinity - 68) / 50f)
                            {
                                StartDating(npc);
                                return npc.firstName + " disse sim!";
                            }
                            Change(npc, -6f);
                            return npc.firstName + " prefere continuar só na amizade.";
                        }));
                }
                else if (r.kind == RelationKind.Partner)
                {
                    if (sim.kin.Fiance == npc)
                    {
                        // Engaged: the wedding is planned in the family app, or signed today with nobody watching.
                        double fee = sim.kin.WeddingCost("civil", "familia", false);
                        var now = Social("marry_now", "Casar agora no registro civil", "30 min · " + GameCalendar.Money(fee) + " · a festa se planeja no app Família", "Assinando os papéis", 30, () =>
                        {
                            var done = sim.kin.MarryNow();
                            return done.success ? "Vocês estão casados." : done.message;
                        });
                        now.enabled = sim.PlayerMoney >= fee;
                        into.Add(now);
                    }
                    else
                    {
                        bool canMarry = pa >= 18 && na >= 18 && r.affinity >= 85 && sim.Today - p.partnerSince >= MinDatingDays;
                        var marry = Social("propose", "Pedir em casamento", canMarry ? "30 min" : "Exige 18 anos, " + GameCalendar.FormatDays(MinDatingDays) + " de namoro e muita afinidade", "Pedindo a mão", 30, () =>
                        {
                            sim.kin.Engage(npc);
                            return npc.firstName + " aceitou! Vocês estão noivos: escolham o casamento no app Família.";
                        });
                        marry.enabled = canMarry;
                        into.Add(marry);
                    }
                }
                if (r.kind == RelationKind.Partner || r.kind == RelationKind.Spouse)
                    into.Add(Social("breakup", r.kind == RelationKind.Spouse ? "Pedir o divórcio" : "Terminar o namoro", "15 min", "Conversando", 15, () =>
                    {
                        bool spouse = r.kind == RelationKind.Spouse;
                        if (spouse)
                        {
                            // In peace when the two still talk, before a judge when they do not. (The family app lets the player choose.)
                            sim.kin.Divorce(npc, sim.kin.CanDivorceFriendly(npc, out _));
                            return "Fim do casamento.";
                        }
                        EndRomance(npc);
                        p.needs.Add("happiness", -10); p.needs.Add("stress", 10);
                        sim.Log(LogKind.Social, spouse ? "Você e " + npc.firstName + " se divorciaram." : "Você terminou o namoro com " + npc.firstName + ".", true);
                        return "Fim do relacionamento.";
                    }));
            }
        }

        InteractionOption Social(string id, string label, string detail, string verb, int minutes, Func<string> run)
        {
            return new InteractionOption
            {
                id = id, label = label, detail = detail, progressVerb = verb,
                execute = () =>
                {
                    var snap = Snapshot.Take(sim);
                    string msg = run();
                    sim.time.Advance(minutes, sim.content.activities.TryGetValue("socialize", out var a) ? a : null);
                    var res = ActionResult.Ok(msg);
                    res.deltas = snap.Diff(sim, 4);
                    return res;
                }
            };
        }

        string Smalltalk(CharacterState npc)
        {
            var lines = new List<string>();
            int age = npc.AgeYears(sim.Today);
            if (npc.job != null) lines.Add("\"O trabalho como " + sim.career.Title(npc).ToLowerInvariant() + " anda puxado.\"");
            if (age < 18) { lines.Add("\"Você fez a lição de casa?\""); lines.Add("\"Bora jogar bola na praça depois?\""); }
            else
            {
                lines.Add(sim.state.economy.phase == 2 ? "\"Está tudo tão caro… e emprego, nem se fala.\"" : "\"As coisas estão melhorando aos poucos, né?\"");
                lines.Add("\"A vida aqui no bairro é simples, mas a gente se ajuda.\"");
            }
            if (npc.goal != "") lines.Add("\"Meu sonho é " + npc.goal + ".\"");
            return sim.Rng.Pick(lines);
        }
    }
}
