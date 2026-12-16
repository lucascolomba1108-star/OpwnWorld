using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public class MusicStyle
    {
        public string id, name, taste;
        public float happiness, stress;       // per hour of listening with the subscription (halved by the ads of the free plan)
    }

    /// <summary>
    /// Music and the photo gallery. Music plays in the background and eases mood and stress for the hours it plays; the
    /// styles line up with the tastes people have (see BondSystem). Photos are text records the game keeps at the
    /// moments that matter, and the player can take one now, look at old ones, post them or send them.
    /// </summary>
    public class PhoneMedia
    {
        readonly Simulation sim;
        public PhoneMedia(Simulation sim) { this.sim = sim; }

        PhoneExtras X => sim.state.phone.extras;
        CharacterState P => sim.Player;

        public const int MinAge = 8, PhotoCap = 60, PhotosPerDay = 3, PhotoMinutes = 2;
        public const double SubscriptionBase = 12;       // per season, at price index 1
        public const float AdsFactor = 0.5f;
        public const int ReviewCooldownDays = 7;

        public static readonly MusicStyle[] Styles =
        {
            new MusicStyle { id = "agito", name = "Agito", taste = "festas", happiness = 1.6f, stress = -0.8f },
            new MusicStyle { id = "calma", name = "Calma", taste = "sossego", happiness = 0.8f, stress = -2.0f },
            new MusicStyle { id = "classica", name = "Clássica", taste = "arte", happiness = 0.9f, stress = -1.5f },
            new MusicStyle { id = "folk", name = "Violão e folk", taste = "natureza", happiness = 1.0f, stress = -1.4f },
            new MusicStyle { id = "eletronica", name = "Eletrônica", taste = "tecnologia", happiness = 1.3f, stress = -0.6f },
            new MusicStyle { id = "pop", name = "Pop", taste = "musica", happiness = 1.4f, stress = -1.0f },
        };

        public static MusicStyle StyleOf(string id) { foreach (var s in Styles) if (s.id == id) return s; return null; }

        // ------------------------------------------------------------------ music

        public MusicState Music => X.music;
        public bool Playing => X.music.style != "" && sim.Now < X.music.playingUntil;
        public double Subscription => MathUtil.Round2(sim.economy.Price(SubscriptionBase));

        /// <summary>The taste of the style playing now ("" when nothing plays): people who love it enjoy talking about it.</summary>
        public string PlayingTaste() => Playing ? StyleOf(X.music.style)?.taste ?? "" : "";

        public float HappinessPerHour(MusicStyle s) => s.happiness * (X.music.subscribed ? 1f : AdsFactor);
        public float StressPerHour(MusicStyle s) => s.stress * (X.music.subscribed ? 1f : AdsFactor);

        public ActionResult Play(MusicStyle style, int hours)
        {
            if (style == null) return ActionResult.Fail("Esse estilo não existe.");
            if (sim.PlayerAge < MinAge) return ActionResult.Fail("A partir de " + MinAge + " anos.");
            var m = X.music;
            m.style = style.id;
            m.startedAt = sim.Now;
            m.playingUntil = sim.Now + hours * 60;
            m.sessions++;
            return ActionResult.Ok("Tocando " + style.name + " pelas próximas " + hours + (hours == 1 ? " hora." : " horas.") + (m.subscribed ? "" : " Com anúncios, o efeito é menor."));
        }

        public ActionResult Stop()
        {
            if (!Playing) return ActionResult.Fail("Nada está tocando.");
            X.music.playingUntil = sim.Now;
            return ActionResult.Ok("Música parada.");
        }

        public ActionResult Subscribe()
        {
            var m = X.music;
            if (m.subscribed) return ActionResult.Fail("Você já assina.");
            if (!sim.economy.Transfer(P.accountId, sim.state.economy.worldAccountId, Subscription, "Assinatura de música")) return ActionResult.Fail("Dinheiro insuficiente: " + GameCalendar.Money(Subscription) + " por estação.");
            m.subscribed = true;
            m.chargedSeason = GameCalendar.SeasonIndex(sim.Today);
            return ActionResult.Ok("Assinatura ativa: sem anúncios, " + GameCalendar.Money(Subscription) + " por estação.");
        }

        public ActionResult Unsubscribe()
        {
            if (!X.music.subscribed) return ActionResult.Fail("Você não assina.");
            X.music.subscribed = false;
            return ActionResult.Ok("Assinatura cancelada. A música volta com anúncios.");
        }

        /// <summary>Each season the subscription is charged; without the money it lapses by itself.</summary>
        public void SeasonTick(long day)
        {
            var m = X.music;
            if (!m.subscribed || P == null || !P.alive) return;
            long season = GameCalendar.SeasonIndex(day);
            if (m.chargedSeason >= season) return;
            if (sim.economy.Transfer(P.accountId, sim.state.economy.worldAccountId, Subscription, "Assinatura de música")) m.chargedSeason = season;
            else
            {
                m.subscribed = false;
                sim.phone.notices.Add("musica", "Assinatura cancelada", "Faltou saldo para a assinatura de música (" + GameCalendar.Money(Subscription) + ").");
            }
        }

        /// <summary>After the clock moved: the hours of music that passed ease mood and stress.</summary>
        public void Tick(long from, long now)
        {
            var m = X.music;
            if (m.style == "" || from < 0) return;
            long a = Math.Max(from, m.startedAt), b = Math.Min(now, m.playingUntil);
            if (b <= a) return;
            var style = StyleOf(m.style);
            if (style == null) return;
            float hours = (b - a) / 60f;
            P.needs.Add("happiness", HappinessPerHour(style) * hours);
            P.needs.Add("stress", StressPerHour(style) * hours);
        }

        public UiPage MusicPage()
        {
            var m = X.music;
            var page = new UiPage { title = "Música", subtitle = Playing ? "Tocando: " + StyleOf(m.style)?.name : "Nada tocando" };
            page.rebuild = MusicPage;
            if (Playing)
            {
                long left = m.playingUntil - sim.Now;
                page.Row("Tocando agora", StyleOf(m.style)?.name ?? "", "Mais " + GameCalendar.FormatDuration((int)left));
                page.Button("Parar", "", () => { sim.Notify(Stop().message); return null; });
            }
            page.Header("Plano");
            page.Row(m.subscribed ? "Assinante" : "Plano gratuito", m.subscribed ? "sem anúncios" : "com anúncios", m.subscribed ? "Cobrado a cada estação: " + GameCalendar.Money(Subscription) : "O efeito da música é a metade");
            if (m.subscribed) page.Button("Cancelar assinatura", "Para de pagar já", () => { sim.Notify(Unsubscribe().message); return null; });
            else page.Button("Assinar", GameCalendar.Money(Subscription) + " por estação, sem anúncios", () => { sim.Notify(Subscribe().message); return null; }, sim.PlayerMoney >= Subscription);
            page.Header("Estilos");
            foreach (var st in Styles)
            {
                var style = st;
                string taste = sim.content.tastes.TryGetValue(style.taste, out var t) ? t.name : style.taste;
                string effect = "por hora: " + PhoneKit.Pt(HappinessPerHour(style)) + " bem-estar, " + PhoneKit.Pt(StressPerHour(style)) + " estresse · quem gosta de " + taste + " curte";
                page.Button(style.name + " · 1 h", effect, () => { sim.Notify(Play(style, 1).message); return null; });
                page.Button(style.name + " · 4 h", "Fica tocando enquanto você faz outras coisas", () => { sim.Notify(Play(style, 4).message); return null; });
            }
            page.Text("Quando você ouve algo de que a pessoa gosta, a conversa rende mais.");
            return page;
        }

        // ------------------------------------------------------------------ photos

        public Photo AddPhoto(string kind, string caption, string placeId, List<string> withIds, long day = -1)
        {
            var ph = new Photo
            {
                id = "pic_" + (++X.photoSeq), kind = kind, caption = caption, day = day >= 0 ? day : sim.Today,
                placeId = placeId ?? "", placeName = sim.content.PlaceName(placeId), withIds = withIds ?? new List<string>()
            };
            PhoneKit.AddCapped(X.photos, ph, PhotoCap);
            return ph;
        }

        List<string> Closest(int count, Func<Relationship, CharacterState, bool> pick)
        {
            var rels = new List<Relationship>(P.relationships);
            rels.Sort((a, b) => b.affinity != a.affinity ? b.affinity.CompareTo(a.affinity) : string.CompareOrdinal(a.otherId, b.otherId));
            var ids = new List<string>();
            foreach (var r in rels)
            {
                var npc = sim.GetCharacter(r.otherId);
                if (npc == null || !npc.alive || !pick(r, npc)) continue;
                ids.Add(npc.id);
                if (ids.Count >= count) break;
            }
            return ids;
        }

        bool Once(string key)
        {
            if (X.photoDone.Contains(key)) return false;
            PhoneKit.AddCapped(X.photoDone, key, 60);
            return true;
        }

        /// <summary>Start of a day: the moments that matter since yesterday are photographed.</summary>
        public void DayStart(long day)
        {
            if (P == null || !P.alive) return;
            string here = sim.state.meta.locationPlaceId;
            var edu = P.education;
            bool first = X.lastEduLevel < 0;
            // Birthday.
            if (day > P.birthDay && (day - P.birthDay) % GameCalendar.DaysPerYear == 0)
                AddPhoto("aniversario", "Aniversário de " + sim.PlayerAge + " anos", sim.housing.PlayerHome, Closest(4, (r, n) => r.affinity >= 50), day);
            // Graduation: a level of schooling or a course finished.
            if (!first && ((int)edu.level > X.lastEduLevel || edu.completedCourses.Count > X.lastCourses))
            {
                string what = edu.completedCourses.Count > X.lastCourses && edu.completedCourses.Count > 0 && sim.content.courses.TryGetValue(edu.completedCourses[edu.completedCourses.Count - 1], out var c)
                    ? c.name : EducationSystem.LevelName(edu.level);
                AddPhoto("formatura", "Formatura: " + what, here, Closest(3, (r, n) => r.kind == RelationKind.Classmate || RelationshipSystem.IsFamily(r.kind)), day);
            }
            X.lastEduLevel = (int)edu.level;
            X.lastCourses = edu.completedCourses.Count;
            // First job.
            if (P.job != null && sim.career.HasShiftJob(P) && Once("job"))
            {
                var biz = sim.GetBusiness(P.job.businessId);
                AddPhoto("emprego", "Primeiro emprego: " + sim.career.Title(P) + (biz != null ? " em " + biz.name : ""), biz != null ? biz.placeId : here,
                    Closest(3, (r, n) => r.kind == RelationKind.Coworker || r.kind == RelationKind.Boss), P.job.startDay > 0 && P.job.startDay <= day ? P.job.startDay : day);
            }
            // Wedding.
            if (P.partnerId != "" && sim.GetCharacter(P.partnerId) != null && P.GetRelationship(P.partnerId)?.kind == RelationKind.Spouse && Once("wedding"))
            {
                var ids = Closest(3, (r, n) => RelationshipSystem.IsFamily(r.kind));
                ids.Insert(0, P.partnerId);
                AddPhoto("casamento", "Casamento com " + sim.GetCharacter(P.partnerId).firstName, here, ids, day);
            }
            // Trips.
            string district = sim.world.DistrictId;
            if (X.lastDistrict != "" && X.lastDistrict != district)
                AddPhoto("viagem", "Viagem: " + sim.travel.DistrictName(district), here, new List<string>(), day);
            X.lastDistrict = district;
            // Outings that were kept.
            foreach (var inv in sim.initiative.All)
            {
                if (inv.status != InviteStatus.Done || inv.kind == InviteKind.Help || !Once("inv:" + inv.id)) continue;
                var type = sim.content.TypeOf(inv.placeId);
                bool party = type != null && (type.id == "bar" || type.id == "nightclub" || type.id == "venue");
                var with = new List<string> { inv.npcId };
                var npc = sim.GetCharacter(inv.npcId);
                AddPhoto(party ? "festa" : "passeio", (party ? "Noite fora com " : "Passeio com ") + (npc != null ? npc.firstName : "amigos"), inv.placeId, with, inv.day);
            }
        }

        public string TakeBlock()
        {
            if (sim.PlayerAge < MinAge) return "A partir de " + MinAge + " anos";
            if (X.photosDay == sim.Today && X.photosToday >= PhotosPerDay) return "Você já tirou fotos demais hoje";
            return "";
        }

        public ActionResult TakePhoto()
        {
            string block = TakeBlock();
            if (block != "") return ActionResult.Fail(block + ".");
            string here = sim.state.meta.locationPlaceId;
            var ids = new List<string>();
            if (!string.IsNullOrEmpty(here))
                foreach (var c in sim.npcs.PeopleAt(here, sim.Now))
                {
                    if (P.GetRelationship(c.id) == null || ids.Count >= 4) continue;
                    ids.Add(c.id);
                }
            var names = new List<string>();
            foreach (var id in ids) names.Add(sim.GetCharacter(id).firstName);
            string place = sim.content.PlaceName(here);
            var ph = AddPhoto("momento", names.Count > 0 ? "Foto com " + PhoneKit.Join(names) : "Selfie", here, ids);
            if (X.photosDay != sim.Today) { X.photosDay = sim.Today; X.photosToday = 0; }
            X.photosToday++;
            sim.time.Advance(PhotoMinutes);
            P.needs.Add("happiness", 0.3f);
            return ActionResult.Ok("Foto guardada" + (place != "" ? " em " + place : "") + (names.Count > 0 ? ", com " + PhoneKit.Join(names) : "") + ".");
        }

        public ActionResult Review(Photo ph)
        {
            if (sim.Today - ph.lastViewed < ReviewCooldownDays) return ActionResult.Ok("Você já matou a saudade dessa foto há pouco.");
            float sum = 0; int n = 0;
            foreach (var id in ph.withIds)
            {
                var rel = P.GetRelationship(id);
                if (rel != null) { sum += rel.affinity; n++; }
            }
            float warmth = n > 0 ? sum / n / 100f : 0f;
            float happy = 0.8f + warmth * 0.8f;
            ph.lastViewed = sim.Today;
            P.needs.Add("happiness", happy);
            P.needs.Add("stress", -0.8f);
            sim.time.Advance(3);
            return ActionResult.Ok("Você revê a foto e sorri: +" + PhoneKit.Pt(happy) + " bem-estar.");
        }

        public ActionResult Send(Photo ph, CharacterState npc)
        {
            if (npc == null || !npc.alive) return ActionResult.Fail("Não foi possível enviar.");
            if (ph.sentTo.Contains(npc.id)) return ActionResult.Fail("Você já mandou essa foto para " + npc.firstName + ".");
            ph.sentTo.Add(npc.id);
            var t = sim.phone.chat.DirectWith(npc);
            sim.phone.chat.Add(t, true, "Você", "(foto) " + ph.caption);
            sim.phone.chat.Add(t, false, npc.firstName, "Que lembrança boa! Obrigado(a) por mandar.");
            sim.relationships.Converse(npc, 2.0f, "você me mandou uma foto nossa");
            P.needs.Add("happiness", 0.5f);
            sim.time.Advance(2);
            return ActionResult.Ok(npc.firstName + " adorou a foto: \"" + ph.caption + "\".");
        }

        public UiPage GalleryPage()
        {
            var page = new UiPage { title = "Galeria", subtitle = X.photos.Count + (X.photos.Count == 1 ? " foto" : " fotos") };
            page.rebuild = GalleryPage;
            string block = TakeBlock();
            page.Button("Tirar uma foto agora", block != "" ? block : "Registra o momento com quem estiver por perto", () => { sim.Notify(TakePhoto().message); return null; }, block == "");
            var years = new List<int>();
            foreach (var ph in X.photos) { int y = GameCalendar.YearOf(ph.day); if (!years.Contains(y)) years.Add(y); }
            years.Sort((a, b) => b.CompareTo(a));
            if (years.Count == 0) page.Text("Nenhuma foto ainda. O jogo guarda os momentos importantes: aniversários, formaturas, o primeiro emprego, viagens, saídas.");
            foreach (var year in years)
            {
                int y = year, count = 0;
                foreach (var ph in X.photos) if (GameCalendar.YearOf(ph.day) == y) count++;
                page.Button("Ano " + y, count + (count == 1 ? " foto" : " fotos"), () => YearPage(y));
            }
            return page;
        }

        UiPage YearPage(int year)
        {
            var page = new UiPage { title = "Fotos de " + year, subtitle = "Galeria" };
            page.rebuild = () => YearPage(year);
            for (int i = X.photos.Count - 1; i >= 0; i--)
            {
                var ph = X.photos[i];
                if (GameCalendar.YearOf(ph.day) != year) continue;
                var photo = ph;
                page.Button(ph.caption, GameCalendar.FormatDay(ph.day) + (ph.placeName != "" ? " · " + ph.placeName : ""), () => PhotoPage(photo));
            }
            return page;
        }

        UiPage PhotoPage(Photo ph)
        {
            var page = new UiPage { title = ph.caption, subtitle = GameCalendar.FormatDay(ph.day) };
            page.rebuild = () => PhotoPage(ph);
            page.Row("Onde", ph.placeName != "" ? ph.placeName : "na rua");
            var names = new List<string>();
            foreach (var id in ph.withIds) { var c = sim.GetCharacter(id); if (c != null) names.Add(c.firstName); }
            page.Row("Quem estava", names.Count > 0 ? PhoneKit.Join(names) : "só você");
            bool fresh = sim.Today - ph.lastViewed >= ReviewCooldownDays;
            page.Button("Rever a foto", fresh ? "Dá saudade e um pouco de bem-estar" : "Você viu há pouco", () => { sim.Notify(Review(ph).message); return null; });
            page.Button(ph.posted ? "Já publicada no Pixy" : "Publicar no Pixy", ph.posted ? "" : "As pessoas da foto são as primeiras a curtir", () => { sim.Notify(PhoneKit.WithDeltas(sim.phone.pixy.PostPhoto(ph))); return null; }, !ph.posted && sim.PlayerAge >= PhonePixy.MinAge);
            foreach (var id in ph.withIds)
            {
                var npc = sim.GetCharacter(id);
                if (npc == null || !npc.alive) continue;
                var person = npc;
                bool sent = ph.sentTo.Contains(id);
                page.Button("Mandar para " + npc.firstName, sent ? "Já enviada" : "Uma lembrança aproxima", () => { sim.Notify(Send(ph, person).message); return null; }, !sent);
            }
            return page;
        }
    }
}
