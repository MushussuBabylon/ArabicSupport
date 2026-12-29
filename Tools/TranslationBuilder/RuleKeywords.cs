namespace ArabicSupport.Translation
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text;
    using System.Text.RegularExpressions;

    /// <summary>Finds the grammar keywords that expand into Arabic text.</summary>
    public static class RuleKeywords
    {
        /// <summary>Name of the language folder in the game.</summary>
        public const string LanguageFolder = "Arabic";

        /// <summary>Share of alternatives that must be Arabic for a keyword to count.</summary>
        public const double ArabicShare = 0.5;

        /// <summary>Keywords the game fills with Arabic text at run time.</summary>
        public static readonly string[] RuntimeArabicKeywords =
        {
            "keyDeity",
            "thingLabel",
            "packIdeoName",
            "packIdeoNameStructure",
            "subject_primary",
            "subject_primary_story",
        };

        /// <summary>Folders that are never treated as packs.</summary>
        private static readonly HashSet<string> NotPacks = new HashSet<string>(StringComparer.Ordinal)
        {
            "node_modules", "dist", "dist-ts", "Mods", "Scripts", "Images", "LanguageWorker_Arabic",
        };

        /// <summary>Matches a rule line such as keyword-&gt;text.</summary>
        private static readonly Regex RuleLine =
            JsRegex.Create(@"^§s*([A-Za-z0-9_.]+)§s*(?:\([^)]*\))?§s*->([\s\S]*)\z");

        private static readonly Regex Reference = new Regex(@"\[([^\[\]]+)\]", RegexOptions.CultureInvariant);

        private static readonly Regex RulesStringsBlock =
            new Regex(@"<([A-Za-z0-9_.]*\.rulesStrings)>([\s\S]*?)</\1>", RegexOptions.CultureInvariant);

        private static readonly Regex RulesFilesBlock =
            new Regex(@"<([A-Za-z0-9_.]*\.rulesFiles)>([\s\S]*?)</\1>", RegexOptions.CultureInvariant);

        private static readonly Regex ListItem = new Regex(@"<li>([\s\S]*?)</li>", RegexOptions.CultureInvariant);

        /// <summary>The text of a name joiner: nothing but hyphens / apostrophes.</summary>
        private static readonly Regex NameJoinerText = new Regex(@"^[\-'\u2019]+\z", RegexOptions.CultureInvariant);

        private static readonly Regex PawnNameReference = new Regex(@"_name", RegexOptions.CultureInvariant);

        /// <summary>Maps each keyword to every text it can expand to.</summary>
        public sealed class RuleAlternatives
        {
            private readonly Dictionary<string, List<string>> map = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            private readonly List<string> order = new List<string>();

            public IList<string> Keywords { get { return order; } }

            public bool Has(string keyword) { return map.ContainsKey(keyword); }

            public IList<string> TextsOf(string keyword) { return map[keyword]; }

            public void Add(string keyword, string text)
            {
                List<string> list;
                if (!map.TryGetValue(keyword, out list))
                {
                    list = new List<string>();
                    map[keyword] = list;
                    order.Add(keyword);
                }
                list.Add(text);
            }
        }

        private static string DecodeEntities(string s)
        {
            return s.Replace("&lt;", "<").Replace("&gt;", ">").Replace("&quot;", "\"").Replace("&apos;", "'").Replace("&amp;", "&");
        }

        private static List<string> References(string text)
        {
            var refs = new List<string>();
            foreach (Match m in Reference.Matches(text))
                refs.Add(JsText.Trim(m.Groups[1].Value));
            return refs;
        }

        /// <summary>Returns the names of the pack folders.</summary>
        public static List<string> FindPacks(string root)
        {
            var packs = new List<string>();

            foreach (string dir in Directory.GetDirectories(root))
            {
                string name = Path.GetFileName(dir);

                if (name.StartsWith(".", StringComparison.Ordinal) || NotPacks.Contains(name))
                    continue;

                if (Directory.Exists(Path.Combine(dir, "Keyed")) || Directory.Exists(Path.Combine(dir, "DefInjected")))
                    packs.Add(name);
            }

            packs.Sort(delegate (string a, string b)
            {
                if (a == "Core") return b == "Core" ? 0 : -1;
                if (b == "Core") return 1;

                int c = string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
                return c != 0 ? c : string.CompareOrdinal(a, b);
            });

            return packs;
        }

        /// <summary>The full paths of the pack folders of a repo root, in the order of FindPacks.</summary>
        private static List<string> PackFolders(string packsDir)
        {
            var folders = new List<string>();
            foreach (string pack in FindPacks(packsDir))
                folders.Add(Path.Combine(packsDir, pack));
            return folders;
        }

        /// <summary>Reads the lines of a word list the way the game does.</summary>
        private static List<string> WordListLines(string file)
        {
            string text = File.ReadAllText(file, Encoding.UTF8);
            if (text.Length > 0 && text[0] == '\uFEFF')
                text = text.Substring(1);

            var lines = new List<string>();
            foreach (string raw in text.Split('\n'))
            {
                string line = JsText.Trim(raw.EndsWith("\r", StringComparison.Ordinal) ? raw.Substring(0, raw.Length - 1) : raw);

                if (line.Length > 0 && !JsText.StartsWith(line, "//"))
                    lines.Add(line);
            }
            return lines;
        }

        private static void ReadLanguageFolder(string langDir, RuleAlternatives map, List<KeyValuePair<string, string>> pendingFiles)
        {
            string defDir = Path.Combine(langDir, "DefInjected");
            if (!Directory.Exists(defDir))
                return;

            string[] files = Directory.GetFiles(defDir, "*", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.Ordinal);

            foreach (string file in files)
            {
                if (!string.Equals(Path.GetExtension(file), ".xml", StringComparison.OrdinalIgnoreCase))
                    continue;

                string xml = JsText.RemoveXmlComments(File.ReadAllText(file, Encoding.UTF8));

                foreach (Match block in RulesStringsBlock.Matches(xml))
                {
                    foreach (Match li in ListItem.Matches(block.Groups[2].Value))
                    {
                        Match rule = RuleLine.Match(DecodeEntities(li.Groups[1].Value));
                        if (rule.Success)
                            map.Add(rule.Groups[1].Value, JsText.Trim(rule.Groups[2].Value));
                    }
                }

                foreach (Match block in RulesFilesBlock.Matches(xml))
                {
                    foreach (Match li in ListItem.Matches(block.Groups[2].Value))
                    {
                        Match rule = RuleLine.Match(DecodeEntities(li.Groups[1].Value));
                        if (rule.Success)
                            pendingFiles.Add(new KeyValuePair<string, string>(rule.Groups[1].Value, JsText.Trim(rule.Groups[2].Value)));
                    }
                }
            }
        }

        /// <summary>Collects every rule keyword with all of its alternatives.</summary>
        public static RuleAlternatives CollectRuleAlternatives(string packsDir)
        {
            return CollectRuleAlternatives(PackFolders(packsDir));
        }

        /// <summary>Collects every rule keyword with all of its alternatives.</summary>
        public static RuleAlternatives CollectRuleAlternatives(IEnumerable<string> languageFolders)
        {
            var map = new RuleAlternatives();
            var pendingFiles = new List<KeyValuePair<string, string>>();
            var stringsRoots = new List<string>();

            foreach (string langDir in languageFolders)
            {
                ReadLanguageFolder(langDir, map, pendingFiles);
                stringsRoots.Add(Path.Combine(langDir, "Strings"));
            }

            foreach (KeyValuePair<string, string> pending in pendingFiles)
            {
                foreach (string root in stringsRoots)
                {
                    string file = Path.Combine(root, pending.Value + ".txt");
                    if (!File.Exists(file))
                        continue;

                    foreach (string line in WordListLines(file))
                        map.Add(pending.Key, line);
                }
            }

            return map;
        }

        /// <summary>Returns the keywords that expand into Arabic text.</summary>
        public static HashSet<string> ArabicKeywordsOf(RuleAlternatives alternatives)
        {
            var arabic = new HashSet<string>(StringComparer.Ordinal);

            foreach (string keyword in alternatives.Keywords)
            {
                int filled = 0;
                bool allJoiners = true;

                foreach (string text in alternatives.TextsOf(keyword))
                {
                    if (text.Length == 0)
                        continue;
                    filled++;
                    if (!NameJoinerText.IsMatch(text))
                        allJoiners = false;
                }

                if (filled > 0 && allJoiners)
                    arabic.Add(keyword);
            }

            Func<string, bool> isPawnName = delegate (string text)
            {
                if (TranslationText.HasRtl(text) || JsText.Trim(Reference.Replace(text, "")).Length != 0)
                    return false;

                List<string> refs = References(text);
                if (refs.Count == 0)
                    return false;

                foreach (string r in refs)
                {
                    if (alternatives.Has(r) || !PawnNameReference.IsMatch(r))
                        return false;
                }
                return true;
            };

            Func<string, bool> isArabicAlternative = delegate (string text)
            {
                if (TranslationText.HasRtl(text))
                    return true;

                List<string> refs = References(text);
                if (refs.Count == 0)
                    return false;

                foreach (string r in refs)
                {
                    if (!arabic.Contains(r))
                        return false;
                }
                return true;
            };

            bool changed = true;
            while (changed)
            {
                changed = false;

                foreach (string keyword in alternatives.Keywords)
                {
                    if (arabic.Contains(keyword))
                        continue;

                    int filled = 0, arabicCount = 0;
                    foreach (string text in alternatives.TextsOf(keyword))
                    {
                        if (text.Length == 0 || isPawnName(text))
                            continue;
                        filled++;
                        if (isArabicAlternative(text))
                            arabicCount++;
                    }

                    if (filled == 0)
                        continue;

                    if ((double)arabicCount / filled > ArabicShare)
                    {
                        arabic.Add(keyword);
                        changed = true;
                    }
                }
            }

            return arabic;
        }

        /// <summary>Returns the keywords that can expand into several lines.</summary>
        public static HashSet<string> MultilineKeywordsOf(RuleAlternatives alternatives)
        {
            var multiline = new HashSet<string>(StringComparer.Ordinal);

            Func<string, bool> isMultiline = delegate (string text)
            {
                if (text.IndexOf("\\n", StringComparison.Ordinal) >= 0 || text.IndexOf('\n') >= 0)
                    return true;

                foreach (string r in References(text))
                {
                    if (multiline.Contains(r))
                        return true;
                }
                return false;
            };

            return GrowToFixedPoint(alternatives, multiline, isMultiline);
        }

        /// <summary>Returns the keywords that use a {replace: ...} directive.</summary>
        public static HashSet<string> ReplaceKeywordsOf(RuleAlternatives alternatives)
        {
            var replaced = new HashSet<string>(StringComparer.Ordinal);

            Func<string, bool> hasReplace = delegate (string text)
            {
                if (text.IndexOf("{replace:", StringComparison.Ordinal) >= 0)
                    return true;

                foreach (string r in References(text))
                {
                    if (replaced.Contains(r))
                        return true;
                }
                return false;
            };

            return GrowToFixedPoint(alternatives, replaced, hasReplace);
        }

        /// <summary>Grows a keyword set until nothing new matches.</summary>
        private static HashSet<string> GrowToFixedPoint(RuleAlternatives alternatives, HashSet<string> set, Func<string, bool> anyAlternative)
        {
            bool changed = true;
            while (changed)
            {
                changed = false;

                foreach (string keyword in alternatives.Keywords)
                {
                    if (set.Contains(keyword))
                        continue;

                    foreach (string text in alternatives.TextsOf(keyword))
                    {
                        if (anyAlternative(text))
                        {
                            set.Add(keyword);
                            changed = true;
                            break;
                        }
                    }
                }
            }

            return set;
        }

        /// <summary>Returns the keywords that expand into one line of Arabic text.</summary>
        public static HashSet<string> Collect(string packsDir)
        {
            return Collect(PackFolders(packsDir));
        }

        /// <summary>Returns the keywords that expand into one line of Arabic text.</summary>
        public static HashSet<string> Collect(IEnumerable<string> languageFolders)
        {
            RuleAlternatives alternatives = CollectRuleAlternatives(languageFolders);
            HashSet<string> multiline = MultilineKeywordsOf(alternatives);
            HashSet<string> replaced = ReplaceKeywordsOf(alternatives);

            var keywords = new HashSet<string>(StringComparer.Ordinal);
            foreach (string keyword in ArabicKeywordsOf(alternatives))
            {
                if (!multiline.Contains(keyword) && !replaced.Contains(keyword))
                    keywords.Add(keyword);
            }

            foreach (string keyword in RuntimeArabicKeywords)
            {
                if (!alternatives.Has(keyword))
                    keywords.Add(keyword);
            }

            return keywords;
        }
    }
}
