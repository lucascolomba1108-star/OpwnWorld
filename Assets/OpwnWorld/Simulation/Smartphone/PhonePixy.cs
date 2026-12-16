using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Pixy, the social network: a feed made from what really happened to the people the player knows, the player's own
    /// posts (their reach depends on who the player is and on what they lived that day), likes and comments from
    /// NPCs by affinity and taste, and the player's own likes and comments (a mean one leaves a grudge).
    /// </summary>
    public class PhonePixy
    {
        readonly Simulation sim;
        public PhonePixy(Simulation sim) { this.sim = sim; }

        PhoneExtras X => sim.state.phone.extras;
        CharacterState P => sim.Player;

        public const int FeedCap = 30, MineCap = 12, CommentCap = 6, DailyPosts = 3, NewPerDay = 4, PostMinutes = 10, MinAge = 12;

        public static readonly string[] Kinds = { "photo", "opinion", "achievement", "joke" };
        public static string KindName(string kind)
        {
            switch (kind)
            {
                case "photo": return "Foto do dia";
                case "opinion": return "Opinião";
                case "achievement": return "Conquista";
                case "joke": return "Piada";
                case "news": return "Novidade";
                case "birthday": return "Aniversário";
                case "outing": return "Passeio";
                case "video": return "Vídeo";
                default: return "Publicação";
            }
        }

        public int Unseen { get { int n = 0; foreach (var p in X.feed) if (!p.seen) n++; return n; } }

        // ------------------------------------------------------------------ the feed (what really happened to people)

        void AddFeed(CharacterState npc, string kind, string text, string tasteId)
        {
            var post = new PixyPost { id = "post_" + (++X.postSeq), authorId = npc.id, authorName = npc.firstName, kind = kind, text = text, tasteId = tasteId, day = sim.Today };
            float ext = npc.personality.extroversion;
            post.likes = (int)Math.Round(2 + ext * 14 + PhoneKit.Roll(npc.id, sim.Today, 11) * 6f);
            PhoneKit.AddCapped(X.feed, post, FeedCap);
        }

        string TasteOfType(string typeId)
        {
            foreach (var t in sim.content.tasteList) if (t.places.Contains(typeId)) return t.id;
            return "";
        }

        public void DayStart(long day)
        {
            if (P == null || !P.alive || sim.PlayerAge < MinAge) { X.feedScanDay = day; return; }
            var rels = new List<Relationship>(P.relationships);
            rels.Sort((a, b) => b.affinity != a.affinity ? b.affinity.CompareTo(a.affinity) : string.CompareOrdinal(a.otherId, b.otherId));
            int made = 0, scanned = 0;
            long since = Math.Max(X.feedScanDay, day - 3);
            bool outing = false;
            foreach (var r in rels)
            {
                if (made >= NewPerDay || scanned++ >= 40) break;
                var npc = sim.GetCharacter(r.otherId);
                if (npc == null || !npc.alive || npc.AgeYears(day) < MinAge) continue;
                bool close = r.affinity >= 20 || RelationshipSystem.IsFamily(r.kind);
                if (!close) continue;
                if (day > npc.birthDay && PhoneKit.DaysToBirthday(npc, day) == 0)
                {
                    AddFeed(npc, "birthday", "Fazendo " + npc.AgeYears(day) + " anos hoje!", "");
                    made++;
                    continue;
                }
                bool posted = false;
                foreach (var h in npc.history)
                {
                    if (h.day < since || h.day > day) continue;
                    string key = npc.id + ":" + h.day + ":" + h.text.Length;
                    if (X.feedDone.Contains(key)) continue;
                    PhoneKit.AddCapped(X.feedDone, key, 80);
                    AddFeed(npc, "news", npc.firstName + " " + h.text + ".", "");
                    made++; posted = true;
                    break;
                }
                if (posted || outing || r.affinity < 30 || npc.personality.extroversion < 0.4f) continue;
                // Yesterday's outing of a friend, from their real day.
                var plan = sim.npcs.PlanFor(npc, day - 1);
                for (int i = 0; i < plan.count; i++)
                {
                    var seg = plan.segments[i];
                    if (seg.end - seg.start < 45 || string.IsNullOrEmpty(seg.placeId)) continue;
                    if (seg.activity != NpcActivity.Leisure && seg.activity != NpcActivity.EatOut && seg.activity != NpcActivity.Play) continue;
                    var type = sim.content.TypeOf(seg.placeId);
                    if (type == null || type.id == "home" || type.id == "residential") continue;
                    AddFeed(npc, "outing", "Passou um tempo em " + sim.content.PlaceName(seg.placeId) + " ontem.", TasteOfType(type.id));
                    made++; outing = true;
                    break;
                }
            }
            X.feedScanDay = day;
        }

        // ------------------------------------------------------------------ the player's own posts

        /// <summary>How much the player lived today, 0..1 and the most telling thing that happened (a line of the life log).</summary>
        public float Lived(out string best)
        {
            best = "";
            float lived = 0;
            long from = sim.Today * GameCalendar.MinutesPerDay;
            for (int i = sim.state.log.Count - 1; i >= 0; i--)
            {
                var e = sim.state.log[i];
                if (e.minute < from) break;
                if (e.important) { lived += 0.25f; if (best == "") best = e.text; }
                else if (e.kind != LogKind.Info && e.kind != LogKind.Money) lived += 0.05f;
            }
            string type = sim.content.TypeOf(sim.state.meta.locationPlaceId)?.id ?? "";
            if (type != "" && type != "home" && type != "residential") lived += 0.2f;
            return Math.Min(1f, lived);
        }

        /// <summary>A real achievement the player has not posted yet: something important of the last week.</summary>
        public LogEntry Achievement()
        {
            long from = (sim.Today - GameCalendar.DaysPerWeek) * GameCalendar.MinutesPerDay;
            for (int i = sim.state.log.Count - 1; i >= 0; i--)
            {
                var e = sim.state.log[i];
                if (e.minute < from) break;
                if (!e.important || X.postedLog.Contains(e.minute)) continue;
                if (e.kind == LogKind.Career || e.kind == LogKind.Education || e.kind == LogKind.Life) return e;
            }
            return null;
        }

        public string CanPublish(string kind)
        {
            if (sim.PlayerAge < MinAge) return "Pixy é para quem já tem " + MinAge + " anos";
            if (X.postsDay == sim.Today && X.postsToday >= DailyPosts) return "Você já publicou bastante hoje";
            if (X.postsDay == sim.Today && X.postKindsToday.Contains(kind)) return "Você já fez esse tipo de publicação hoje";
            if (kind == "achievement" && Achievement() == null) return "Nenhuma conquista nova para contar";
            return "";
        }

        float Quality(string kind, float lived)
        {
            var a = P.attr;
            float skill = kind == "joke" ? a.creativity * 0.6f + a.charisma * 0.4f
                        : kind == "opinion" ? a.communication * 0.5f + a.charisma * 0.3f + a.intelligence * 0.2f
                        : kind == "achievement" ? a.charisma * 0.5f + a.communication * 0.5f
                        : a.creativity * 0.5f + a.charisma * 0.5f;
            float q = 0.15f + skill / 100f * 0.4f + lived * (kind == "photo" ? 0.3f : kind == "achievement" ? 0.1f : 0.15f)
                    + (kind == "achievement" ? 0.2f : 0f) + sim.Rng.Noise(0.2f);
            return MathUtil.Clamp01(q);
        }

        static readonly string[] Jokes =
        {
            "Acordei cedo hoje. Brincadeira, foi o despertador que acordou por mim.",
            "Minha dieta começa na segunda. Qual segunda? Ainda não decidi.",
            "O Wi-Fi caiu e eu descobri que a casa tem paredes.",
            "Diz que dinheiro não traz felicidade. Mas a gente vai ao mercado para conferir.",
        };

        public ActionResult Publish(string kind)
        {
            string block = CanPublish(kind);
            if (block != "") return ActionResult.Fail(block + ".");
            var snap = Snapshot.Take(sim);
            float lived = Lived(out string best);
            string text, taste = "";
            switch (kind)
            {
                case "photo":
                {
                    string place = sim.content.PlaceName(sim.state.meta.locationPlaceId);
                    text = best != "" ? "Meu dia: " + best : place != "" ? "Meu dia em " + place + "." : "Um dia comum, mas de bem com a vida.";
                    taste = TasteOfType(sim.content.TypeOf(sim.state.meta.locationPlaceId)?.id ?? "");
                    break;
                }
                case "opinion":
                {
                    NewsItem news = sim.state.phone.news.Count > 0 ? sim.state.phone.news[sim.state.phone.news.Count - 1] : null;
                    text = news != null && sim.Today - news.day <= 14 ? "Sobre \"" + news.title + "\": tenho minha opinião." : "Com a economia em fase de " + EconomySystem.PhaseName(sim.state.economy.phase).ToLowerInvariant() + ", tenho minha opinião.";
                    break;
                }
                case "achievement":
                {
                    var e = Achievement();
                    X.postedLog.Add(e.minute);
                    while (X.postedLog.Count > 20) X.postedLog.RemoveAt(0);
                    text = "Novidade minha: " + e.text;
                    break;
                }
                default:
                    text = Jokes[sim.Rng.Range(0, Jokes.Length)];
                    break;
            }
            float q = Quality(kind, lived);
            var post = Make("", P.firstName, kind, text, taste, q);
            string summary = Settle(post, kind, q);
            if (X.postsDay != sim.Today) { X.postsDay = sim.Today; X.postsToday = 0; X.postKindsToday.Clear(); }
            X.postsToday++;
            X.postKindsToday.Add(kind);
            sim.time.Advance(PostMinutes);
            var r = ActionResult.Ok(KindName(kind) + " publicada: " + summary);
            r.deltas = snap.Diff(sim, 3);
            return r;
        }

        PixyPost Make(string authorId, string name, string kind, string text, string taste, float q)
        {
            var post = new PixyPost { id = "post_" + (++X.postSeq), authorId = authorId, authorName = name, kind = kind, text = text, tasteId = taste, day = sim.Today, quality = q, seen = true };
            PhoneKit.AddCapped(X.mine, post, MineCap);
            return post;
        }

        /// <summary>Likes, comments and followers of a post of the player. Returns the one-line outcome.</summary>
        string Settle(PixyPost post, string kind, float q, List<string> inThePhoto = null)
        {
            var meta = sim.state.meta;
            float followers = meta.Stat("followers");
            int likes = (int)Math.Round(followers * (0.02f + 0.06f * q));
            int mean = 0;
            var rels = new List<Relationship>(P.relationships);
            rels.Sort((a, b) => b.affinity != a.affinity ? b.affinity.CompareTo(a.affinity) : string.CompareOrdinal(a.otherId, b.otherId));
            int checkedCount = 0;
            foreach (var r in rels)
            {
                if (checkedCount++ >= 24) break;
                var npc = sim.GetCharacter(r.otherId);
                if (npc == null || !npc.alive || npc.AgeYears(sim.Today) < MinAge) continue;
                bool hostile = r.kind == RelationKind.Rival || r.affinity < 12 || sim.bonds.Holds(npc);
                if (hostile)
                {
                    if (post.comments.Count < CommentCap && sim.Rng.Chance(0.05f + 0.25f * (1f - q) * (kind == "opinion" ? 1.5f : 1f)))
                    {
                        Comment(post, npc, "mean", PhoneKit.Pick(MeanTexts, npc.id, sim.Now));
                        P.attr.Add("reputation", -0.3f);
                        P.needs.Add("stress", 2f);
                        mean++;
                    }
                    continue;
                }
                if (r.affinity < 20) continue;
                int feeling = string.IsNullOrEmpty(post.tasteId) ? 0 : sim.bonds.Feeling(npc, post.tasteId);
                bool inIt = inThePhoto != null && inThePhoto.Contains(npc.id);
                float p = 0.12f + r.affinity / 160f + feeling * 0.15f + npc.personality.extroversion * 0.15f + (q - 0.5f) * 0.5f + (inIt ? 0.5f : 0f);
                if (!sim.Rng.Chance(MathUtil.Clamp(p, 0.03f, 0.97f))) continue;
                likes++;
                sim.relationships.Nudge(npc, 0.4f);
                if (post.comments.Count < CommentCap && sim.Rng.Chance(MathUtil.Clamp((p - 0.2f) * 0.5f, 0f, 0.5f)))
                {
                    string tone = kind == "joke" ? "funny" : "kind";
                    Comment(post, npc, tone, PhoneKit.Pick(tone == "funny" ? FunnyTexts : KindTexts, npc.id, sim.Now));
                    sim.relationships.Nudge(npc, 0.6f);
                }
            }
            post.likes = likes;
            // Followers: a hit brings new ones, a flop of an opinion loses a few.
            int gain = q >= 0.7f ? (int)Math.Round(2 + q * 8 + Math.Sqrt(followers) * 0.4)
                     : q >= 0.4f ? (int)Math.Round(q * 4 + Math.Sqrt(followers) * 0.15)
                     : kind == "opinion" ? -(int)Math.Round(1 + Math.Sqrt(followers) * 0.05) : 0;
            gain = Math.Max(gain, -(int)followers);
            meta.stats["followers"] = followers + gain;
            sim.music.OnPublish(gain);   // a musician's posts bring fans too
            meta.stats["postedThisWeek"] = 1;
            sim.career.UpdateInfluencer();
            // Mood and school popularity follow how it went.
            P.needs.Add("happiness", q >= 0.7f ? 2f : q < 0.4f ? -2f : 0.5f);
            if (likes >= 10 && q >= 0.65f) sim.youth.AddPopularity(1.5f);
            else if (q < 0.3f) sim.youth.AddPopularity(-1f);
            string outcome = q >= 0.7f ? "foi um sucesso" : q >= 0.4f ? "teve boa recepção" : "passou despercebida";
            return outcome + ": " + likes + (likes == 1 ? " curtida" : " curtidas") + ", " + post.comments.Count + (post.comments.Count == 1 ? " comentário" : " comentários")
                + (gain != 0 ? ", " + (gain > 0 ? "+" : "") + gain + " seguidores" : "") + (mean > 0 ? " (e um comentário maldoso)" : "");
        }

        static readonly string[] KindTexts = { "Que legal!", "Adorei, parabéns!", "Muito bom, você arrasou.", "Que bacana, fico feliz por você." };
        static readonly string[] FunnyTexts = { "Hahaha, morri aqui!", "Essa foi ótima!", "Melhor post do dia, sem dúvida.", "Não aguento, hahaha." };
        static readonly string[] MeanTexts = { "Ninguém perguntou.", "Que coisa sem graça.", "Mais uma publicação desnecessária.", "Dava para ter ficado sem postar." };

        void Comment(PixyPost post, CharacterState npc, string tone, string text)
        {
            if (post.comments.Count >= CommentCap) return;
            post.comments.Add(new PixyComment { authorId = npc != null ? npc.id : "", name = npc != null ? npc.firstName : P.firstName, text = text, tone = tone });
        }

        /// <summary>A video made with the "create content" activity also shows in the profile.</summary>
        public void RegisterVideo(float followersGained)
        {
            float q = MathUtil.Clamp01(0.35f + (P.attr.creativity + P.attr.charisma) / 400f + followersGained / 200f);
            var post = Make("", P.firstName, "video", "Vídeo novo no ar.", "", q);
            post.likes = (int)Math.Round(sim.state.meta.Stat("followers") * (0.02f + 0.06f * q));
        }

        /// <summary>Posts a photo of the gallery: the people in it are the first to like it.</summary>
        public ActionResult PostPhoto(Photo photo)
        {
            if (photo.posted) return ActionResult.Fail("Essa foto já foi publicada.");
            if (sim.PlayerAge < MinAge) return ActionResult.Fail("Pixy é para quem já tem " + MinAge + " anos.");
            if (X.postsDay == sim.Today && X.postsToday >= DailyPosts) return ActionResult.Fail("Você já publicou bastante hoje.");
            var snap = Snapshot.Take(sim);
            float q = MathUtil.Clamp01(0.4f + (P.attr.creativity + P.attr.charisma) / 500f + photo.withIds.Count * 0.05f + sim.Rng.Noise(0.15f));
            var post = Make("", P.firstName, "photo", photo.caption + (photo.placeName != "" ? " · " + photo.placeName : ""), "", q);
            string summary = Settle(post, "photo", q, photo.withIds);
            photo.posted = true;
            if (X.postsDay != sim.Today) { X.postsDay = sim.Today; X.postsToday = 0; X.postKindsToday.Clear(); }
            X.postsToday++;
            sim.time.Advance(5);
            var r = ActionResult.Ok("Foto publicada: " + summary);
            r.deltas = snap.Diff(sim, 3);
            return r;
        }

        // ------------------------------------------------------------------ the player reacts to other people's posts

        public ActionResult Like(PixyPost post)
        {
            if (post.likedByMe) return ActionResult.Fail("Você já curtiu.");
            post.likedByMe = true;
            post.likes++;
            var npc = sim.GetCharacter(post.authorId);
            if (npc != null) sim.relationships.Nudge(npc, 0.4f);
            P.needs.Add("happiness", 0.2f);
            return ActionResult.Ok("Você curtiu a publicação de " + post.authorName + ".");
        }

        public ActionResult CommentOn(PixyPost post, string tone)
        {
            if (post.commentedByMe) return ActionResult.Fail("Você já comentou.");
            var npc = sim.GetCharacter(post.authorId);
            if (npc == null || !npc.alive) return ActionResult.Fail("Essa pessoa não está mais aqui.");
            var snap = Snapshot.Take(sim);
            var rel = sim.relationships.Ensure(npc);
            post.commentedByMe = true;
            string text, msg;
            int feeling = string.IsNullOrEmpty(post.tasteId) ? 0 : sim.bonds.Feeling(npc, post.tasteId);
            if (tone == "kind")
            {
                text = PhoneKit.Pick(KindTexts, P.id, sim.Now);
                sim.relationships.Converse(npc, 1.0f + (feeling > 0 ? 0.6f : 0f), null);
                msg = npc.firstName + " gostou do seu comentário.";
            }
            else if (tone == "funny")
            {
                text = PhoneKit.Pick(FunnyTexts, P.id, sim.Now);
                float chance = MathUtil.Clamp(0.3f + (P.attr.charisma + P.attr.creativity) / 300f + npc.personality.extroversion * 0.2f, 0.1f, 0.9f);
                if (sim.Rng.Chance(chance)) { sim.relationships.Converse(npc, 1.6f); msg = npc.firstName + " riu do seu comentário."; }
                else { sim.relationships.Converse(npc, -0.8f); msg = npc.firstName + " não achou graça."; }
            }
            else
            {
                text = PhoneKit.Pick(MeanTexts, P.id, sim.Now);
                sim.relationships.Converse(npc, -3f, "você fez um comentário maldoso na minha publicação");
                sim.bonds.Hurt(npc, 5f, "um comentário maldoso na rede");
                P.attr.Add("reputation", -0.3f);
                msg = npc.firstName + " ficou magoado(a) com o seu comentário.";
            }
            post.comments.Add(new PixyComment { authorId = P.id, name = "Você", text = text, tone = tone });
            if (post.comments.Count > CommentCap + 2) post.comments.RemoveAt(0);
            sim.time.Advance(2);
            var r = ActionResult.Ok(msg);
            r.deltas = snap.Diff(sim, 2);
            return r;
        }

        // ------------------------------------------------------------------ pages

        static string Count(int n, string one, string many) => n + " " + (n == 1 ? one : many);

        public UiPage Page(Func<UiPage> contentButton)
        {
            var page = new UiPage { title = "Pixy", subtitle = "@" + P.firstName.ToLowerInvariant() };
            float followers = sim.state.meta.Stat("followers");
            page.Row("Seguidores", followers.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', '.'));
            page.Row("Receita semanal estimada", followers >= 1000 ? GameCalendar.Money(Math.Round(followers * CareerSystem.AdIncomePerFollower * sim.state.economy.priceIndex)) : "A partir de 1.000 seguidores");
            page.Header("Publicar");
            foreach (var kind in Kinds)
            {
                string k = kind;
                string block = CanPublish(k);
                page.Button(KindName(k), block != "" ? block : PublishHint(k), () => { var r = Publish(k); sim.Notify(PhoneKit.WithDeltas(r)); return null; }, block == "");
            }
            if (contentButton != null) { var extra = contentButton(); if (extra != null) foreach (var it in extra.items) page.items.Add(it); }
            page.Header("Seu perfil");
            if (X.mine.Count == 0) page.Text("Você ainda não publicou nada.");
            for (int i = X.mine.Count - 1, shown = 0; i >= 0 && shown < 4; i--, shown++)
            {
                var post = X.mine[i];
                page.Button(KindName(post.kind) + " · " + GameCalendar.FormatDay(post.day), Count(post.likes, "curtida", "curtidas") + ", " + Count(post.comments.Count, "comentário", "comentários") + " · " + Trim(post.text), () => PostPage(post));
            }
            page.Header("Feed");
            if (X.feed.Count == 0) page.Text("Nada novo na rede por enquanto.");
            for (int i = X.feed.Count - 1, shown = 0; i >= 0 && shown < 10; i--, shown++)
            {
                var post = X.feed[i];
                page.Button(post.authorName + (post.seen ? "" : " (novo)"), Trim(post.text) + " · " + Count(post.likes, "curtida", "curtidas"), () => PostPage(post));
            }
            return page;
        }

        string PublishHint(string kind)
        {
            switch (kind)
            {
                case "photo": return "10 min · rende mais quando o dia teve o que contar";
                case "opinion": return "10 min · divide opiniões: pode render ou custar seguidores";
                case "achievement": { var e = Achievement(); return e != null ? "10 min · " + Trim(e.text) : ""; }
                default: return "10 min · depende de criatividade e carisma";
            }
        }

        static string Trim(string s) => s.Length > 80 ? s.Substring(0, 80) + "..." : s;

        UiPage PostPage(PixyPost post)
        {
            bool mine = post.authorId == "";
            post.seen = true;
            var page = new UiPage { title = mine ? "Sua publicação" : post.authorName, subtitle = KindName(post.kind) + " · " + GameCalendar.FormatDay(post.day) };
            page.rebuild = () => PostPage(post);
            page.Text(post.text);
            page.Row("Curtidas", post.likes.ToString());
            if (mine) page.Stat("Alcance", post.quality, post.quality >= 0.7f ? "sucesso" : post.quality >= 0.4f ? "boa" : "fraco");
            page.Header("Comentários");
            if (post.comments.Count == 0) page.Text("Ninguém comentou ainda.");
            foreach (var c in post.comments) page.Row(c.name, c.tone == "mean" ? "maldoso" : "", c.text);
            if (!mine)
            {
                page.Header("Reagir");
                page.Button("Curtir", "Um gesto pequeno que agrada", () => { sim.Notify(Like(post).message); return null; }, !post.likedByMe);
                bool can = !post.commentedByMe;
                page.Button("Comentar com gentileza", can ? "Aproxima vocês" : "Você já comentou", () => { sim.Notify(PhoneKit.WithDeltas(CommentOn(post, "kind"))); return null; }, can);
                page.Button("Comentar com humor", can ? "Depende do seu carisma e da sua criatividade" : "Você já comentou", () => { sim.Notify(PhoneKit.WithDeltas(CommentOn(post, "funny"))); return null; }, can);
                page.Button("Comentar com ironia maldosa", can ? "Deixa mágoa e custa reputação" : "Você já comentou", () => { sim.Notify(PhoneKit.WithDeltas(CommentOn(post, "mean"))); return null; }, can);
            }
            return page;
        }
    }
}
