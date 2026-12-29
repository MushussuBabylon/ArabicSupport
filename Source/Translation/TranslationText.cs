namespace ArabicSupport.Translation
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using System.Text.RegularExpressions;
    using ArabicSupport.TextInput;

    /// <summary>Options of TranslationText.ProcessText.</summary>
    public sealed class TranslationOptions
    {
        /// <summary>True for play-log and battle-log files.</summary>
        public bool LogRules;

        /// <summary>The rule keywords that expand into Arabic text (see RuleKeywords).</summary>
        public ISet<string> ArabicKeywords;

        /// <summary>Mirrors brackets inside left-to-right runs too.</summary>
        public bool MirrorAtEveryLevel;

        /// <summary>Leaves lines that start with // unchanged.</summary>
        public bool KeepCommentLines;

        /// <summary>Builds files for a mod that reorders at run time.</summary>
        public bool ReadingOrderRules;
    }

    /// <summary>Shapes and reorders translation strings for drawing.</summary>
    public static class TranslationText
    {
        /// <summary>True for a Hebrew or Arabic character.</summary>
        public static bool IsRtlChar(char c)
        {
            return (c >= '\u0590' && c <= '\u06FF') ||
                   (c >= '\uFB50' && c <= '\uFDFF') ||
                   (c >= '\uFE70' && c <= '\uFEFF');
        }

        /// <summary>True when the text has any Arabic / Hebrew letter.</summary>
        public static bool HasRtl(string text)
        {
            if (text == null)
                return false;

            for (int i = 0; i < text.Length; i++)
            {
                if (IsRtlChar(text[i]))
                    return true;
            }

            return false;
        }

        private static readonly HashSet<string> RichTextTags = new HashSet<string>(StringComparer.Ordinal)
        {
            "b", "i", "size", "color", "material", "quad", "a", "align", "cspace", "font",
            "indent", "line-height", "line-indent", "link", "lowercase", "uppercase",
            "smallcaps", "margin", "mark", "mspace", "noparse", "nobr", "page", "pos",
            "space", "sprite", "s", "u", "voffset", "width"
        };

        private static readonly Regex TagTokenRegex = JsRegex.Create(@"<§.*?>|\(\*§.*?\)|\(/§.*?\)");
        private static readonly Regex OpeningTagName = new Regex(@"^<([a-zA-Z0-9-]+)", RegexOptions.CultureInvariant);
        private static readonly Regex ClosingTagName = new Regex(@"^</([a-zA-Z0-9-]+)>", RegexOptions.CultureInvariant);

        private static bool IsOpeningRichTextTag(string tag)
        {
            if (JsText.StartsWith(tag, "(*") && tag.EndsWith(")", StringComparison.Ordinal))
                return true;

            if (!JsText.StartsWith(tag, "<") || JsText.StartsWith(tag, "</") || tag.EndsWith("/>", StringComparison.Ordinal))
                return false;

            Match m = OpeningTagName.Match(tag);
            return m.Success && RichTextTags.Contains(m.Groups[1].Value.ToLowerInvariant());
        }

        private static bool IsClosingRichTextTag(string tag)
        {
            if (JsText.StartsWith(tag, "(/") && tag.EndsWith(")", StringComparison.Ordinal))
                return true;

            if (!JsText.StartsWith(tag, "</"))
                return false;

            Match m = ClosingTagName.Match(tag);
            return m.Success && RichTextTags.Contains(m.Groups[1].Value.ToLowerInvariant());
        }

        /// <summary>One tag found in a line.</summary>
        private sealed class TagToken
        {
            public string Value;
            public bool IsTag;
            public string Name = "";
            public bool IsOpening;
            public bool IsClosing;
        }

        /// <summary>Repairs tags that reordering turned around.</summary>
        public static string FixInvertedTags(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;

            if (text.IndexOf('<') < 0 && text.IndexOf("(*", StringComparison.Ordinal) < 0 &&
                text.IndexOf("(/", StringComparison.Ordinal) < 0)
                return text;

            var tokens = new List<TagToken>();
            int lastIndex = 0;

            foreach (Match match in TagTokenRegex.Matches(text))
            {
                if (match.Index > lastIndex)
                    tokens.Add(new TagToken { Value = text.Substring(lastIndex, match.Index - lastIndex) });

                string tag = match.Value;
                bool isClosing = IsClosingRichTextTag(tag);
                bool isOpening = IsOpeningRichTextTag(tag);
                string name = "";

                if (isClosing)
                {
                    if (JsText.StartsWith(tag, "(/"))
                    {
                        name = tag.Substring(2, tag.Length - 3).ToLowerInvariant();
                    }
                    else
                    {
                        Match m = ClosingTagName.Match(tag);
                        name = m.Success ? m.Groups[1].Value.ToLowerInvariant() : "";
                    }
                }

                if (isOpening)
                {
                    if (JsText.StartsWith(tag, "(*"))
                    {
                        name = tag.Substring(2, tag.Length - 3).ToLowerInvariant();
                    }
                    else
                    {
                        Match m = OpeningTagName.Match(tag);
                        name = m.Success ? m.Groups[1].Value.ToLowerInvariant() : "";
                    }
                }

                tokens.Add(new TagToken { Value = tag, IsTag = true, Name = name, IsOpening = isOpening, IsClosing = isClosing });
                lastIndex = match.Index + tag.Length;
            }

            if (lastIndex < text.Length)
                tokens.Add(new TagToken { Value = text.Substring(lastIndex) });

            var stack = new List<int>();

            for (int i = 0; i < tokens.Count; i++)
            {
                TagToken t = tokens[i];

                if (t.IsTag && t.IsClosing)
                {
                    stack.Add(i);
                }
                else if (t.IsTag && t.IsOpening)
                {
                    for (int j = stack.Count - 1; j >= 0; j--)
                    {
                        TagToken closing = tokens[stack[j]];

                        if (closing.Name != t.Name)
                            continue;

                        string swap = closing.Value;
                        closing.Value = t.Value;
                        t.Value = swap;

                        closing.IsClosing = false;
                        closing.IsOpening = true;
                        t.IsClosing = true;
                        t.IsOpening = false;

                        stack.RemoveAt(j);
                        break;
                    }
                }
            }

            var sb = new StringBuilder(text.Length);
            foreach (TagToken t in tokens)
                sb.Append(t.Value);

            return sb.ToString();
        }

        /// <summary>Pattern of everything the game must receive untouched.</summary>
        private static readonly string PlaceholderSrc =
            JsRegex.Source(@"\(\{+[^{}]*\}+\)|\{+[^{}]*\}+|<§.*?>|\(\*§.*?\)|\(/§.*?\)|->|\[§.*?\]");

        /// <summary>Same, but keeps switch blocks open for processing.</summary>
        private static readonly string PlaceholderSrcSwitchAware =
            PlaceholderSrc.Replace(@"\(\{+[^{}]*\}+\)", JsRegex.Source(@"\(\{+(?!§s*[A-Za-z0-9_]+§s*\?)[^{}]*\}+\)"));

        /// <summary>Pattern of gender and plural switches.</summary>
        private static readonly string SwitchSrc = JsRegex.Source(@"\{§s*[A-Za-z0-9_]+§s*\?[^{}]*\}");
        private static readonly Regex SwitchBlock = JsRegex.Create(@"^\{(§s*[A-Za-z0-9_]+§s*\?)([^{}]*)\}\z");

        private static readonly Regex PlaceholdersWithSwitches =
            new Regex(SwitchSrc + "|" + PlaceholderSrcSwitchAware, RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex PlaceholdersOnly =
            new Regex(PlaceholderSrc, RegexOptions.CultureInvariant | RegexOptions.Compiled);

        /// <summary>Markers that stand in for finished blocks while reordering.</summary>
        private static readonly char[] SwitchMarkerPool = BuildSwitchMarkerPool();

        private static char[] BuildSwitchMarkerPool()
        {
            var pool = new List<char>();
            for (int c = 0x0780; c <= 0x07A5; c++) pool.Add((char)c);
            for (int c = 0x0712; c <= 0x072F; c++) pool.Add((char)c);
            return pool.ToArray();
        }

        private static bool IsSwitchMarker(char c)
        {
            return (c >= '\u0712' && c <= '\u072F') || (c >= '\u0780' && c <= '\u07A5');
        }

        private static bool IsLtrMarker(char c)
        {
            return c >= '\uE000' && c <= '\uF8FF';
        }

        /// <summary>Reorders one shaped line into visual order.</summary>
        private static string ToVisualOrder(string line, bool mirrorAtEveryLevel)
        {
            if (string.IsNullOrEmpty(line))
                return line;

            int[] order = UnicodeBidi.VisualOrder(line, 1, out byte[] levels, BidiClass.L);
            var chars = new char[line.Length];

            for (int k = 0; k < order.Length; k++)
            {
                int source = order[k];
                char c = line[source];

                if (mirrorAtEveryLevel || (levels[source] & 1) != 0)
                    c = UnicodeBidi.Mirror(c);

                chars[k] = c;
            }

            return new string(chars);
        }

        /// <summary>One branch of a switch (text between '?' / ':' / '}'), already shaped.</summary>
        private static string BranchToVisualOrder(string branch, bool mirrorAtEveryLevel)
        {
            string core = JsText.Trim(branch);

            if (core.Length == 0 || !HasRtl(core))
                return branch;

            int leadLength = branch.Length - JsText.TrimStart(branch).Length;
            string lead = branch.Substring(0, leadLength);
            string trail = branch.Substring(leadLength + core.Length);

            Protected protectedCore = ProtectPlaceholders(core, false, WordGap, null, mirrorAtEveryLevel);
            return lead + protectedCore.Restore(ToVisualOrder(protectedCore.Marked, mirrorAtEveryLevel)) + trail;
        }

        /// <summary>"{KEY ? a : b}" -> the same block with every branch in visual order.</summary>
        private static string SwitchToVisualOrder(string block, bool mirrorAtEveryLevel)
        {
            Match m = SwitchBlock.Match(block);
            if (!m.Success)
                return block;

            string head = m.Groups[1].Value;
            string[] branches = m.Groups[2].Value.Split(':');

            for (int i = 0; i < branches.Length; i++)
                branches[i] = BranchToVisualOrder(branches[i], mirrorAtEveryLevel);

            return "{" + head + string.Join(":", branches) + "}";
        }

        /// <summary>Placeholders that only format (rich-text tags, "(*Name)" / "(/Name)", "-&gt;").</summary>
        private static readonly Regex FormattingPlaceholder = JsRegex.Create(@"^(?:<§.*>|\(\*§.*\)|\(/§.*\)|->)\z");

        /// <summary>What may stand between two consecutive word placeholders.</summary>
        private static readonly Regex WordGap = JsRegex.Create(@"^[§w.,\u060C:;\u061B!?\u061F\u2026]*\z");

        /// <summary>What may stand between two pieces of a generated name.</summary>
        private static readonly Regex NameGap = JsRegex.Create(@"^[§w.,\u060C:;\u061B!?\u061F\u2026\-'\u2019]*\z");

        /// <summary>The joiner between two pieces of a name.</summary>
        private static readonly Regex NameJoiner = new Regex(@"^[\-'\u2019]+\z", RegexOptions.CultureInvariant);

        private static bool IsLatinOrDigit(string text, int index)
        {
            if (index < 0 || index >= text.Length)
                return false;

            char c = text[index];
            return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9');
        }

        /// <summary>One placeholder found in a line.</summary>
        private struct FoundPlaceholder
        {
            public string Text;
            public int Start;
            public int End;
        }

        private static List<FoundPlaceholder> FindPlaceholders(string text, bool withSwitches)
        {
            var found = new List<FoundPlaceholder>();

            if (text.IndexOfAny(PlaceholderTriggers) < 0 && text.IndexOf("->", StringComparison.Ordinal) < 0)
                return found;

            foreach (Match m in (withSwitches ? PlaceholdersWithSwitches : PlaceholdersOnly).Matches(text))
                found.Add(new FoundPlaceholder { Text = m.Value, Start = m.Index, End = m.Index + m.Length });

            return found;
        }

        private static readonly char[] PlaceholderTriggers = { '<', '{', '(', '[' };

        /// <summary>Finds placeholders that are consecutive words of a sentence.</summary>
        private static HashSet<int> ConsecutiveWordPlaceholders(
            string text,
            List<FoundPlaceholder> found,
            bool withSwitches,
            Regex allowedGap,
            Func<string, bool> isArabicPiece)
        {
            var result = new HashSet<int>();

            if (text.IndexOf("{replace:", StringComparison.Ordinal) >= 0)
                return result;

            int prev = -1;

            for (int k = 0; k < found.Count; k++)
            {
                FoundPlaceholder f = found[k];

                if (FormattingPlaceholder.IsMatch(f.Text))
                    continue;

                if (withSwitches && SwitchBlock.IsMatch(f.Text))
                {
                    prev = -1;
                    continue;
                }

                if (IsLatinOrDigit(text, f.Start - 1) || IsLatinOrDigit(text, f.End))
                {
                    prev = -1;
                    continue;
                }

                if (prev >= 0)
                {
                    var gap = new StringBuilder();
                    int pos = found[prev].End;

                    for (int j = prev + 1; j < k; j++)
                    {
                        gap.Append(text, pos, found[j].Start - pos);
                        pos = found[j].End;
                    }

                    gap.Append(text, pos, f.Start - pos);
                    string gapText = gap.ToString();

                    bool joinedName = isArabicPiece != null && NameJoiner.IsMatch(gapText) &&
                                      isArabicPiece(found[prev].Text) && isArabicPiece(f.Text);

                    if (allowedGap.IsMatch(gapText) || joinedName)
                    {
                        result.Add(prev);
                        result.Add(k);
                    }
                }

                prev = k;
            }

            return result;
        }

        /// <summary>A line with markers in place of placeholders.</summary>
        private sealed class Protected
        {
            public string Marked;
            public Func<string, string> Restore;
        }

        /// <summary>Replaces placeholders with markers and can restore them.</summary>
        private static Protected ProtectPlaceholders(
            string text,
            bool withSwitches,
            Regex allowedGap,
            Func<string, bool> isArabicPiece,
            bool mirrorAtEveryLevel)
        {
            List<FoundPlaceholder> found = FindPlaceholders(text, withSwitches);

            if (found.Count == 0)
                return new Protected { Marked = text, Restore = visual => visual };

            HashSet<int> words = ConsecutiveWordPlaceholders(text, found, withSwitches, allowedGap, isArabicPiece);

            var freeRtlMarkers = new Queue<char>();
            foreach (char marker in SwitchMarkerPool)
            {
                if (text.IndexOf(marker) < 0)
                    freeRtlMarkers.Enqueue(marker);
            }

            var rtlMarkers = new Dictionary<char, string>();
            var ltrMarkers = new List<string>();

            var marked = new StringBuilder(text.Length);
            int pos = 0;

            for (int k = 0; k < found.Count; k++)
            {
                FoundPlaceholder f = found[k];
                marked.Append(text, pos, f.Start - pos);
                pos = f.End;

                bool isSwitch = withSwitches && SwitchBlock.IsMatch(f.Text);

                if ((isSwitch || words.Contains(k)) && freeRtlMarkers.Count > 0)
                {
                    char marker = freeRtlMarkers.Dequeue();
                    rtlMarkers[marker] = isSwitch ? SwitchToVisualOrder(f.Text, mirrorAtEveryLevel) : f.Text;
                    marked.Append(marker);
                }
                else
                {
                    ltrMarkers.Add(f.Text);
                    marked.Append((char)(0xE000 + ltrMarkers.Count - 1));
                }
            }

            marked.Append(text, pos, text.Length - pos);

            Func<string, string> restore = visual =>
            {
                var sb = new StringBuilder(visual.Length + 16);

                foreach (char c in visual)
                {
                    if (IsLtrMarker(c) && c - 0xE000 < ltrMarkers.Count)
                        sb.Append(ltrMarkers[c - 0xE000]);
                    else if (rtlMarkers.Count > 0 && IsSwitchMarker(c) && rtlMarkers.TryGetValue(c, out string original))
                        sb.Append(original);
                    else
                        sb.Append(c);
                }

                return sb.ToString();
            };

            return new Protected { Marked = marked.ToString(), Restore = restore };
        }

        /// <summary>True when a file defines log entries.</summary>
        public static bool DefinesLogEntries(string xml)
        {
            return LogEntryRule.IsMatch(JsText.RemoveXmlComments(xml));
        }

        private static readonly Regex LogEntryRule =
            JsRegex.Create(@"<li>§s*(?:r_logentry|damage_source)§s*(?:\([^)]*\))?§s*->");

        private static readonly Regex LeafItem = new Regex(@"<li>([^<]*)</li>", RegexOptions.CultureInvariant);

        /// <summary>True when an XML file has generated-name rules.</summary>
        public static bool DefinesNameRules(string xml, ISet<string> arabicKeywords)
        {
            var options = new TranslationOptions { ArabicKeywords = arabicKeywords };

            foreach (Match m in LeafItem.Matches(JsText.RemoveXmlComments(xml)))
            {
                string item = JsText.Trim(m.Groups[1].Value);

                if (!string.Equals(ProcessText(item, options), item, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        /// <summary>True for a rule made only of word placeholders.</summary>
        private static bool IsPlaceholderSentence(string body)
        {
            List<FoundPlaceholder> found = FindPlaceholders(body, true);
            int words = 0;

            foreach (FoundPlaceholder f in found)
            {
                if (!FormattingPlaceholder.IsMatch(f.Text))
                    words++;
            }

            if (words < 1)
                return false;

            var rest = new StringBuilder();
            int pos = 0;

            foreach (FoundPlaceholder f in found)
            {
                rest.Append(body, pos, f.Start - pos);
                pos = f.End;
            }

            rest.Append(body, pos, body.Length - pos);
            return WordGap.IsMatch(rest.ToString());
        }

        private static readonly Regex NotAGeneratedRule = JsRegex.Create(@"[{}<>]|\(\*|\(/|->");
        private static readonly Regex RuleReference = new Regex(@"\[([^\[\]]*)\]", RegexOptions.CultureInvariant);
        private static readonly Regex NameJoinerGap = new Regex(@"^[\-'\u2019]*\z", RegexOptions.CultureInvariant);
        private static readonly Regex StartsWithPunctuation = JsRegex.Create(@"^§s*[.,\u060C:;\u061B!?\u061F\u2026]");
        private static readonly Regex AnyPunctuation = new Regex(@"[.,\u060C:;\u061B!?\u061F\u2026]", RegexOptions.CultureInvariant);

        /// <summary>True for a generated-name rule.</summary>
        private static bool IsNameRule(string body, ISet<string> keywords)
        {
            if (NotAGeneratedRule.IsMatch(body))
                return false;

            MatchCollection refs = RuleReference.Matches(body);
            if (refs.Count < 2)
                return false;

            foreach (Match m in refs)
            {
                if (!keywords.Contains(JsText.Trim(m.Groups[1].Value)))
                    return false;
            }

            bool glued = false;
            var rest = new StringBuilder();
            int pos = 0;

            for (int k = 0; k < refs.Count; k++)
            {
                string gap = body.Substring(pos, refs[k].Index - pos);
                rest.Append(gap);

                if (k > 0 && NameJoinerGap.IsMatch(gap))
                    glued = true;

                pos = refs[k].Index + refs[k].Length;
            }

            rest.Append(body, pos, body.Length - pos);
            return glued && NameGap.IsMatch(rest.ToString());
        }

        /// <summary>True for a sentence of placeholders with punctuation.</summary>
        private static bool IsPunctuatedPhraseRule(string body, ISet<string> keywords)
        {
            if (NotAGeneratedRule.IsMatch(body))
                return false;

            if (StartsWithPunctuation.IsMatch(body))
                return false;

            MatchCollection refs = RuleReference.Matches(body);
            if (refs.Count < 1)
                return false;

            foreach (Match m in refs)
            {
                if (!keywords.Contains(JsText.Trim(m.Groups[1].Value)))
                    return false;
            }

            var rest = new StringBuilder();
            int pos = 0;
            bool punctuated = false;

            for (int k = 0; k < refs.Count; k++)
            {
                string gap = body.Substring(pos, refs[k].Index - pos);
                rest.Append(gap);

                if (k > 0 && AnyPunctuation.IsMatch(gap))
                    punctuated = true;

                pos = refs[k].Index + refs[k].Length;
            }

            string tail = body.Substring(pos);
            rest.Append(tail);

            if (refs.Count == 1 && AnyPunctuation.IsMatch(tail))
                punctuated = true;

            return punctuated && WordGap.IsMatch(rest.ToString());
        }

        private static readonly Regex LineBreak = new Regex(@"(\\n|\r\n|\n)", RegexOptions.CultureInvariant);

        /// <summary>Returns the length of the "rule-&gt;" prefix, or 0.</summary>
        private static int RulePrefixLength(string line)
        {
            for (int end = 1; end + 2 <= line.Length; end++)
            {
                if (IsRtlChar(line[end - 1]))
                    return 0;

                if (line[end] == '-' && line[end + 1] == '>')
                    return end + 2;
            }

            return 0;
        }

        /// <summary>Shapes and reorders one piece of translation text.</summary>
        public static string ProcessText(string text, TranslationOptions options = null)
        {
            if (string.IsNullOrEmpty(text))
                return text;

            if (text[0] == '\uFEFF')
                return "\uFEFF" + ProcessText(text.Substring(1), options);

            options = options ?? new TranslationOptions();

            string[] parts = LineBreak.Split(text);

            bool isRule = RulePrefixLength(parts[0]) > 0;

            ISet<string> keywords = options.ArabicKeywords;
            Func<string, bool> isArabicPiece = null;

            if (keywords != null)
            {
                isArabicPiece = placeholder =>
                    placeholder.Length >= 2 && placeholder[0] == '[' && placeholder[placeholder.Length - 1] == ']' &&
                    placeholder.IndexOf('[', 1) < 0 && placeholder.IndexOf(']') == placeholder.Length - 1 &&
                    keywords.Contains(JsText.Trim(placeholder.Substring(1, placeholder.Length - 2)));
            }

            for (int i = 0; i < parts.Length; i += 2)
            {
                string line = parts[i];

                if (string.IsNullOrEmpty(line))
                    continue;

                if (options.KeepCommentLines && JsText.StartsWith(JsText.TrimStart(line), "//"))
                    continue;

                string prefix = "";
                int prefixLength = RulePrefixLength(line);

                if (prefixLength > 0)
                {
                    prefix = line.Substring(0, prefixLength);
                    line = line.Substring(prefixLength);
                }

                Regex gap = WordGap;

                if (!HasRtl(line))
                {
                    bool ruleEntry = prefix.Length > 0 || isRule;

                    if (ruleEntry && keywords != null && IsNameRule(line, keywords))
                    {
                        gap = NameGap;
                    }
                    else if (ruleEntry && keywords != null && IsPunctuatedPhraseRule(line, keywords))
                    {
                    }
                    else if (!(options.LogRules && prefix.Length > 0 && IsPlaceholderSentence(line)))
                    {
                        continue;
                    }
                }

                string shaped = ArabicShaper.Shape(line, out _);

                Protected protectedLine = ProtectPlaceholders(shaped, true, gap, isArabicPiece, options.MirrorAtEveryLevel);

                string finalLine = protectedLine.Restore(ToVisualOrder(protectedLine.Marked, options.MirrorAtEveryLevel));

                parts[i] = prefix + FixInvertedTags(finalLine);
            }

            return string.Concat(parts);
        }

        /// <summary>"[a] [b]": rule pieces and nothing else, each pair separated by blanks.</summary>
        private static readonly Regex SpacedRulePieces =
            new Regex(@"^\[[^\[\]]*\](?:[ \t]+\[[^\[\]]*\])+\z", RegexOptions.CultureInvariant);

        private static readonly Regex RulePiece = new Regex(@"\[[^\[\]]*\]", RegexOptions.CultureInvariant);

        /// <summary>Puts a rule whose value is written in drawn order into reading order.</summary>
        public static string ToReadingOrderRule(string text, TranslationOptions options = null)
        {
            if (string.IsNullOrEmpty(text))
                return text;

            int prefixLength = RulePrefixLength(text);
            if (prefixLength == 0)
                return text;

            return ReverseSpacedPieces(text, prefixLength, SpacedRulePieces, RulePiece, options);
        }

        /// <summary>"{0} {1}" or "[a] [b]": the pieces of a phrase of a Keyed string, and nothing else.</summary>
        private static readonly Regex SpacedPhrasePieces =
            new Regex(@"^(?:\{[^{}?]*\}|\[[^\[\]]*\])(?:[ \t]+(?:\{[^{}?]*\}|\[[^\[\]]*\]))+\z", RegexOptions.CultureInvariant);

        private static readonly Regex PhrasePiece = new Regex(@"\{[^{}?]*\}|\[[^\[\]]*\]", RegexOptions.CultureInvariant);

        /// <summary>Puts a drawn-order string into reading order.</summary>
        public static string ToReadingOrderPhrase(string text, TranslationOptions options = null)
        {
            if (string.IsNullOrEmpty(text) || RulePrefixLength(text) != 0)
                return text;

            return ReverseSpacedPieces(text, 0, SpacedPhrasePieces, PhrasePiece, options);
        }

        /// <summary>Reverses the order of the pieces in a value.</summary>
        private static string ReverseSpacedPieces(string text, int prefixLength, Regex whole, Regex piece, TranslationOptions options)
        {
            string body = text.Substring(prefixLength);
            string core = JsText.Trim(body);
            if (!whole.IsMatch(core))
                return text;

            if (!string.Equals(ProcessText(text, options), text, StringComparison.Ordinal))
                return text;

            MatchCollection pieces = piece.Matches(core);
            var reversed = new StringBuilder(core.Length);

            for (int k = pieces.Count - 1; k >= 0; k--)
            {
                reversed.Append(pieces[k].Value);

                if (k > 0)
                    reversed.Append(core, pieces[k - 1].Index + pieces[k - 1].Length, pieces[k].Index - (pieces[k - 1].Index + pieces[k - 1].Length));
            }

            int start = body.IndexOf(core, StringComparison.Ordinal);
            return text.Substring(0, prefixLength) + body.Substring(0, start) + reversed + body.Substring(start + core.Length);
        }

        private static readonly Regex WordInfoPath = JsRegex.Create(@"(^|[\\/])WordInfo[\\/]§.*\.txt\z", RegexOptions.IgnoreCase);

        /// <summary>True for a WordInfo table file.</summary>
        public static bool IsWordInfoFile(string file)
        {
            return file != null && WordInfoPath.IsMatch(file);
        }

        /// <summary>Processes each key and value of a WordInfo table.</summary>
        public static string ProcessWordInfoText(string text, TranslationOptions options = null)
        {
            if (string.IsNullOrEmpty(text))
                return text;

            if (text[0] == '\uFEFF')
                return "\uFEFF" + ProcessWordInfoText(text.Substring(1), options);

            string[] lines = text.Split('\n');

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                string cr = line.EndsWith("\r", StringComparison.Ordinal) ? "\r" : "";
                string body = cr.Length > 0 ? line.Substring(0, line.Length - 1) : line;

                if (body.Length == 0 || !HasRtl(body) || JsText.StartsWith(JsText.TrimStart(body), "//"))
                    continue;

                var fields = new List<string>();
                foreach (string field in body.Split(';'))
                {
                    string trimmed = JsText.Trim(field);
                    if (trimmed.Length > 0)
                        fields.Add(trimmed);
                }

                string processed;

                if (fields.Count < 2)
                {
                    processed = ProcessText(body, options);
                }
                else
                {
                    for (int f = 0; f < fields.Count; f++)
                        fields[f] = ProcessText(fields[f], options);

                    processed = string.Join("; ", fields);
                }

                lines[i] = processed + cr;
            }

            return string.Join("\n", lines);
        }
    }
}
