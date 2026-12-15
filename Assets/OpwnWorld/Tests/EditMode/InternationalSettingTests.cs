using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace OpwnWorld.Tests
{
    /// <summary>
    /// The city is fictional and no country is ever named: nothing that exists only in one country may reach the player.
    /// Scans every content JSON file and every C# string literal under Assets/OpwnWorld for a banned-term list.
    /// </summary>
    [TestFixture]
    public class InternationalSettingTests
    {
        /// <summary>Whole-word terms (case-insensitive, letters and digits around them never count as a boundary).</summary>
        static readonly string[] BannedWords =
        {
            "pix", "boleto", "boletos", "enem", "vestibular", "vestibulares", "clt", "mei", "cnpj", "cpf", "inss", "fgts", "sus", "upa",
            "comarca", "cartório", "cartórios", "lotérica", "loteria", "coxinha", "coxinhas", "pastel", "pastéis", "feijoada", "marmita", "marmitas",
            "brigadeiro", "brigadeiros", "açaí", "cachaça", "caipirinha", "carnaval", "kitnet", "kitnets", "jeitinho",
            "brasil", "brasileiro", "brasileira", "brasileiros", "brasileiras", "eja", "gari", "garis", "diarista", "diaristas", "camelô",
            "batente", "bico", "bicos", "resenha", "cursinho", "cursinhos", "tecnólogo", "feijão", "farofa", "tapioca", "guaraná",
            "novela", "novelas", "samba", "forró", "sertanejo", "flamengo", "corinthians", "palmeiras",
        };

        /// <summary>Multi-word terms and symbols, matched as plain text (case-insensitive).</summary>
        static readonly string[] BannedPhrases =
        {
            "R$", "ensino fundamental", "ensino médio", "ensino medio", "jovem aprendiz", "carteira assinada", "carteira de trabalho",
            "13º salário", "13o salário", "décimo terceiro", "polícia militar", "policial militar", "bolsa família", "festa junina",
            "pão de queijo", "prato feito", "cesta básica", "são paulo", "rio de janeiro", "minas gerais", "salvador da bahia",
            "mulher do padre", "pique-bandeira", "vigilância sanitária",
        };

        /// <summary>
        /// TEMPORARY exclusion list: these files belong to other workstreams (districts and routines) and are renamed there.
        /// Remove an entry as soon as that file is clean; the list must stay empty in the final state.
        /// </summary>
        static readonly string[] TemporarilyExcludedFiles = { "places.json", "world.json", "activities.json" };

        static string AssetsRoot() => Path.GetFullPath(Path.Combine(TestSupport.ContentDir(), "..", ".."));

        static Regex WordRegex()
        {
            var parts = new List<string>();
            foreach (var w in BannedWords) parts.Add(Regex.Escape(w).Replace("\\ ", "\\s+"));
            return new Regex("(?<![\\p{L}\\p{N}_])(" + string.Join("|", parts.ToArray()) + ")(?![\\p{L}\\p{N}_])",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        static Regex PhraseRegex()
        {
            var parts = new List<string>();
            foreach (var p in BannedPhrases) parts.Add(Regex.Escape(p).Replace("\\ ", "\\s+"));
            return new Regex("(" + string.Join("|", parts.ToArray()) + ")", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        /// <summary>Returns the contents of every string literal in a C# file; comments and char literals are skipped.</summary>
        static List<string> StringLiterals(string src)
        {
            var result = new List<string>();
            int i = 0, n = src.Length;
            while (i < n)
            {
                char c = src[i];
                if (c == '/' && i + 1 < n && src[i + 1] == '/') { while (i < n && src[i] != '\n') i++; continue; }
                if (c == '/' && i + 1 < n && src[i + 1] == '*') { i += 2; while (i + 1 < n && !(src[i] == '*' && src[i + 1] == '/')) i++; i += 2; continue; }
                if (c == '\'')
                {
                    i++;
                    while (i < n && src[i] != '\'') { if (src[i] == '\\') i++; i++; }
                    i++;
                    continue;
                }
                if (c == '"' || ((c == '@' || c == '$') && i + 1 < n && (src[i + 1] == '"' || (src[i + 1] == '@' || src[i + 1] == '$'))))
                {
                    bool verbatim = false;
                    while (i < n && src[i] != '"') { if (src[i] == '@') verbatim = true; i++; }
                    i++;
                    var sb = new StringBuilder();
                    while (i < n)
                    {
                        if (verbatim && src[i] == '"' && i + 1 < n && src[i + 1] == '"') { sb.Append('"'); i += 2; continue; }
                        if (!verbatim && src[i] == '\\' && i + 1 < n) { sb.Append(src[i + 1]); i += 2; continue; }
                        if (src[i] == '"') break;
                        sb.Append(src[i]);
                        i++;
                    }
                    i++;
                    result.Add(sb.ToString());
                    continue;
                }
                i++;
            }
            return result;
        }

        static readonly Regex IdLike = new Regex("^[a-z0-9_:.\\-]+$", RegexOptions.CultureInvariant);
        static readonly Regex JsonString = new Regex("\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.CultureInvariant);

        /// <summary>Internal ids (lowercase, no spaces) are never shown to the player and are allowed to keep old words.</summary>
        static bool IsInternalId(string value) => IdLike.IsMatch(value);

        static void Scan(string label, string text, Regex words, Regex phrases, List<string> hits)
        {
            if (IsInternalId(text)) return;
            foreach (Match m in words.Matches(text)) hits.Add(label + " : '" + m.Value + "'");
            foreach (Match m in phrases.Matches(text)) hits.Add(label + " : '" + m.Value + "'");
        }

        [Test]
        public void ContentFilesHaveNoCountrySpecificTerms()
        {
            var words = WordRegex();
            var phrases = PhraseRegex();
            var hits = new List<string>();
            foreach (var file in Directory.GetFiles(TestSupport.ContentDir(), "*.json"))
            {
                string name = Path.GetFileName(file);
                if (Array.IndexOf(TemporarilyExcludedFiles, name) >= 0) continue;
                foreach (Match m in JsonString.Matches(File.ReadAllText(file))) Scan(name, Regex.Unescape(m.Groups[1].Value), words, phrases, hits);
            }
            Assert.IsEmpty(hits, "Country-specific terms in content:\n" + string.Join("\n", hits.ToArray()));
        }

        [Test]
        public void CodeStringsHaveNoCountrySpecificTerms()
        {
            var words = WordRegex();
            var phrases = PhraseRegex();
            var hits = new List<string>();
            string root = AssetsRoot();
            foreach (var file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                string rel = file.Substring(root.Length).Replace('\\', '/').TrimStart('/');
                if (rel.StartsWith("Tests/", StringComparison.Ordinal)) continue;
                foreach (var literal in StringLiterals(File.ReadAllText(file))) Scan(rel, literal, words, phrases, hits);
            }
            Assert.IsEmpty(hits, "Country-specific terms in code strings:\n" + string.Join("\n", hits.ToArray()));
        }

        [Test]
        public void MoneyUsesTheDollarSymbolOnly()
        {
            var text = OpwnWorld.Sim.GameCalendar.Money(1234.5) + OpwnWorld.Sim.GameCalendar.MoneyShort(2500000) + OpwnWorld.Sim.GameCalendar.MoneyShort(-12000);
            StringAssert.DoesNotContain("R$", text);
            StringAssert.StartsWith("$ ", OpwnWorld.Sim.GameCalendar.Money(5));
            StringAssert.StartsWith("-$ ", OpwnWorld.Sim.GameCalendar.Money(-5));
        }
    }
}
