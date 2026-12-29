namespace ArabicSupport.TextInput
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using ArabicSupport.Core;

    /// <summary>Plain Arabic inside a line that is already joined and ordered.</summary>
    public static partial class DisplayText
    {
        private const char Tatweel = '\u0640';

        /// <summary>One built sentence that takes values, split into fixed text and the places values go.</summary>
        private sealed class BuiltTemplate
        {
            /// <summary>Fixed text, or null where a value or a formatting marker goes.</summary>
            public string[] Parts;

            /// <summary>True for a part that a value fills; false for fixed text and formatting markers.</summary>
            public bool[] IsSlot;

            /// <summary>How much fixed text the sentence has, for choosing between matches.</summary>
            public int FixedLength;

            /// <summary>True when every fixed part is a single word, so a match is weak evidence on its own.</summary>
            public bool WeakFixedText;
        }

        /// <summary>Where each part of a built sentence was found in a finished line.</summary>
        private sealed class TemplateMatch
        {
            public BuiltTemplate Template;
            public int[] Starts;
            public int[] Ends;
            public int Start;
            public int End;
        }

        /// <summary>Built sentences, filed under their longest joined word.</summary>
        private static Dictionary<string, List<BuiltTemplate>> builtTemplates;

        /// <summary>
        /// Learns the sentences of a built translation that the game puts values into ("... {0}").
        /// Pass null to forget them.
        /// </summary>
        public static void SetBuiltTemplates(IEnumerable<string> values)
        {
            if (values == null)
            {
                builtTemplates = null;
                return;
            }

            var templates = new Dictionary<string, List<BuiltTemplate>>(StringComparer.Ordinal);
            var seen = new HashSet<string>(StringComparer.Ordinal);

            foreach (string value in values)
            {
                if (string.IsNullOrEmpty(value) || (value.IndexOf('{') < 0 && value.IndexOf('[') < 0))
                    continue;

                // A finished paragraph is matched on its own, so learn each line of a string separately.
                foreach (string line in value.Split('\n'))
                {
                    BuiltTemplate template = ParseBuiltTemplate(line, out string key, out string word);

                    if (template == null || !seen.Add(key))
                        continue;

                    if (!templates.TryGetValue(word, out List<BuiltTemplate> filed))
                    {
                        filed = new List<BuiltTemplate>();
                        templates[word] = filed;
                    }

                    filed.Add(template);
                }
            }

            builtTemplates = templates;
        }

        /// <summary>Splits a built sentence at its values ({0}, [name]) and formatting markers (tags).</summary>
        private static BuiltTemplate ParseBuiltTemplate(string line, out string key, out string word)
        {
            key = null;
            word = null;

            var parts = new List<string>();
            var isSlot = new List<bool>();
            var fixedText = new StringBuilder();
            bool hasSlot = false;
            bool hasJoined = false;
            bool weakFixedText = true;
            int fixedLength = 0;
            string longestWord = null;

            void FlushFixed()
            {
                if (fixedText.Length == 0)
                    return;

                string part = fixedText.ToString();
                parts.Add(part);
                isSlot.Add(false);
                fixedLength += part.Length;

                if (CountWords(part) > 1)
                    weakFixedText = false;

                foreach (string joined in JoinedWords(part))
                {
                    hasJoined = true;

                    if (longestWord == null || joined.Length > longestWord.Length)
                        longestWord = joined;
                }

                fixedText.Clear();
            }

            for (int i = 0; i < line.Length;)
            {
                int length = PlaceholderProtector.PlaceholderLengthAt(line, i);

                if (length == 0)
                {
                    fixedText.Append(line[i]);
                    i++;
                    continue;
                }

                FlushFixed();

                // "{0}" and "[name]" are filled with a value. A tag, "(*Name)" or an escaped
                // "{{" stays in the finished line as a marker, so it is matched as one marker.
                bool slot = (line[i] == '{' && (i + 1 >= line.Length || line[i + 1] != '{')) || line[i] == '[';
                parts.Add(null);
                isSlot.Add(slot);
                hasSlot |= slot;
                i += length;
            }

            FlushFixed();

            if (!hasSlot || !hasJoined)
                return null;

            word = longestWord;

            var keyText = new StringBuilder();

            for (int i = 0; i < parts.Count; i++)
            {
                keyText.Append(isSlot[i] ? '\u0001' : parts[i] == null ? '\u0002' : '\u0003');
                keyText.Append(parts[i]);
                keyText.Append('\u0004');
            }

            key = keyText.ToString();
            return new BuiltTemplate
            {
                Parts = parts.ToArray(),
                IsSlot = isSlot.ToArray(),
                FixedLength = fixedLength,
                WeakFixedText = weakFixedText,
            };
        }

        /// <summary>Words in a fixed part: stretches between spaces that hold a letter or a digit.</summary>
        private static int CountWords(string part)
        {
            int words = 0;
            bool inWord = false;

            for (int i = 0; i < part.Length; i++)
            {
                if (char.IsWhiteSpace(part[i]))
                {
                    inWord = false;
                }
                else if (char.IsLetterOrDigit(part[i]) && !inWord)
                {
                    words++;
                    inWord = true;
                }
            }

            return words;
        }

        /// <summary>True when the line is a finished built sentence: the whole pattern, not one word of it.</summary>
        private static bool MatchesBuiltTemplate(string text)
        {
            return TryMatchBuiltTemplate(text, out _);
        }

        /// <summary>Finds the built sentence a finished line came from, and where its values sit.</summary>
        private static bool TryMatchBuiltTemplate(string text, out TemplateMatch match)
        {
            match = null;

            if (builtTemplates == null || builtTemplates.Count == 0 || string.IsNullOrEmpty(text))
                return false;

            var tried = new HashSet<BuiltTemplate>();

            foreach (string word in JoinedWords(text))
            {
                if (!builtTemplates.TryGetValue(word, out List<BuiltTemplate> candidates))
                    continue;

                foreach (BuiltTemplate template in candidates)
                {
                    if (!tried.Add(template))
                        continue;

                    if (!TryMatchTemplate(template, text, out TemplateMatch found))
                        continue;

                    if (IsPlainSentenceAround(found, text) || FixedWordInsideJoinedPhrase(found, text))
                        continue;

                    if (match == null || BetterMatch(found, match, text.Length))
                        match = found;
                }
            }

            return match != null;
        }

        /// <summary>
        /// True when a match whose fixed parts are all single words sits inside plain Arabic.
        /// One joined word typed into a plain sentence does not make the sentence a finished
        /// line, so the sentence is read as a sentence. Plain text inside the value is fine;
        /// only plain text left outside the match counts against it.
        /// </summary>
        private static bool IsPlainSentenceAround(TemplateMatch match, string text)
        {
            if (!match.Template.WeakFixedText)
                return false;

            return HasPlainArabic(text, 0, match.Start) || HasPlainArabic(text, match.End, text.Length);
        }

        private static bool HasPlainArabic(string text, int start, int end)
        {
            for (int i = start; i < end; i++)
            {
                if (IsLogicalArabicLetter(text[i]))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// True when a match whose fixed parts are all single words found its fixed word
        /// inside a joined phrase, with joined letters on both sides of it. A joined item
        /// name typed into a plain sentence ("سيف من الحديد") holds the word من that way,
        /// and the values either side of it swallow the whole sentence, so no plain text
        /// is left outside the match to give it away. Joined letters on one side only
        /// still match: a real finished line can sit next to another finished sentence.
        /// </summary>
        private static bool FixedWordInsideJoinedPhrase(TemplateMatch match, string text)
        {
            if (!match.Template.WeakFixedText)
                return false;

            for (int part = 0; part < match.Template.Parts.Length; part++)
            {
                if (match.Template.Parts[part] == null)
                    continue;

                int i = match.Starts[part];
                int end = match.Ends[part];

                while (i < end)
                {
                    if (!IsJoinedWordChar(text[i]))
                    {
                        i++;
                        continue;
                    }

                    int wordStart = i;
                    bool joined = false;

                    while (i < end && IsJoinedWordChar(text[i]))
                    {
                        joined |= IsPresentationForm(text[i]);
                        i++;
                    }

                    if (joined && HasJoinedNeighbour(text, wordStart, -1) && HasJoinedNeighbour(text, i, 1))
                        return true;
                }
            }

            return false;
        }

        /// <summary>True when the next letter that way, past spaces, marks and stretching marks, is joined.</summary>
        private static bool HasJoinedNeighbour(string text, int index, int step)
        {
            for (int i = index + (step < 0 ? -1 : 0); i >= 0 && i < text.Length; i += step)
            {
                if (IsBlank(text[i]) || ArabicShaper.IsMark(text[i]) || text[i] == Tatweel)
                    continue;

                return IsPresentationForm(text[i]);
            }

            return false;
        }

        /// <summary>A character that can sit in a joined word: a presentation form, a mark, or a stretching mark.</summary>
        private static bool IsJoinedWordChar(char c)
        {
            return IsPresentationForm(c) || ArabicShaper.IsMark(c) || c == Tatweel;
        }

        private static bool BetterMatch(TemplateMatch candidate, TemplateMatch current, int textLength)
        {
            bool candidateWhole = candidate.Start == 0 && candidate.End == textLength;
            bool currentWhole = current.Start == 0 && current.End == textLength;

            if (candidateWhole != currentWhole)
                return candidateWhole;

            if (candidate.Template.FixedLength != current.Template.FixedLength)
                return candidate.Template.FixedLength > current.Template.FixedLength;

            return candidate.End - candidate.Start > current.End - current.Start;
        }

        private static bool TryMatchTemplate(BuiltTemplate template, string text, out TemplateMatch match)
        {
            match = null;

            var starts = new int[template.Parts.Length];
            var ends = new int[template.Parts.Length];
            var failed = new HashSet<long>();

            bool MatchPart(int part, int pos)
            {
                if (part == template.Parts.Length)
                    return true;

                long state = ((long)part << 32) | (uint)pos;

                if (failed.Contains(state))
                    return false;

                bool matched = false;

                if (template.IsSlot[part])
                {
                    if (part == template.Parts.Length - 1)
                    {
                        int end = text.IndexOf('\n', pos);
                        starts[part] = pos;
                        ends[part] = end < 0 ? text.Length : end;
                        matched = true;
                    }
                    else if (template.Parts[part + 1] != null)
                    {
                        // The value ends where the fixed text after it begins. Try the first
                        // place that lets the rest of the sentence match.
                        string fixedAfter = template.Parts[part + 1];

                        for (int end = text.IndexOf(fixedAfter, pos, StringComparison.Ordinal);
                             end >= 0 && !matched;
                             end = text.IndexOf(fixedAfter, end + 1, StringComparison.Ordinal))
                        {
                            if (text.IndexOf('\n', pos, end - pos) >= 0)
                                break;

                            starts[part] = pos;
                            ends[part] = end;
                            matched = MatchPart(part + 1, end);
                        }
                    }
                    else
                    {
                        for (int end = pos; end < text.Length && !matched; end++)
                        {
                            if (text[end] == '\n')
                                break;

                            if (!IsPlaceholder(text[end]))
                                continue;

                            starts[part] = pos;
                            ends[part] = end;
                            matched = MatchPart(part + 1, end);
                        }
                    }
                }
                else if (template.Parts[part] == null)
                {
                    if (pos < text.Length && IsPlaceholder(text[pos]))
                    {
                        starts[part] = pos;
                        ends[part] = pos + 1;
                        matched = MatchPart(part + 1, pos + 1);
                    }
                }
                else if (pos + template.Parts[part].Length <= text.Length &&
                         string.CompareOrdinal(text, pos, template.Parts[part], 0, template.Parts[part].Length) == 0)
                {
                    starts[part] = pos;
                    ends[part] = pos + template.Parts[part].Length;
                    matched = MatchPart(part + 1, ends[part]);
                }

                if (!matched)
                    failed.Add(state);

                return matched;
            }

            // The sentence may sit inside a longer line (a list marker before it, another
            // value after it), so its first fixed piece may start anywhere.
            if (template.Parts[0] != null)
            {
                string first = template.Parts[0];

                for (int start = text.IndexOf(first, StringComparison.Ordinal);
                     start >= 0;
                     start = text.IndexOf(first, start + 1, StringComparison.Ordinal))
                {
                    if (!MatchPart(0, start))
                        continue;

                    match = new TemplateMatch
                    {
                        Template = template,
                        Starts = starts,
                        Ends = ends,
                        Start = start,
                        End = ends[ends.Length - 1],
                    };
                    return true;
                }

                return false;
            }

            // A value at the start of the sentence does not include a list marker in front
            // of it ("- {0} ..."): the marker belongs to the line, not to the value, and
            // taking it into the value would move it into the middle of the sentence.
            int valueStart = template.IsSlot[0] ? SkipListMarker(text) : 0;

            if (!MatchPart(0, valueStart))
                return false;

            match = new TemplateMatch
            {
                Template = template,
                Starts = starts,
                Ends = ends,
                Start = valueStart,
                End = ends[ends.Length - 1],
            };
            return true;
        }

        /// <summary>Where a value at the start of a line begins, past any indentation and list markers.</summary>
        private static int SkipListMarker(string text)
        {
            int i = 0;

            while (true)
            {
                while (i < text.Length && IsBlank(text[i]))
                    i++;

                if (i + 1 >= text.Length || !IsListMarker(text[i]) || !IsBlank(text[i + 1]))
                    return i;

                i++;
            }
        }

        /// <summary>
        /// Joined words: presentation forms with their marks and stretching marks. Spaces and
        /// punctuation end a word, so a sentence is still found by its longest joined word
        /// when the next finished sentence joins onto its fixed text and the two form one
        /// stretch of joined letters.
        /// </summary>
        private static IEnumerable<string> JoinedWords(string text)
        {
            int start = -1;
            bool joined = false;

            for (int i = 0; i <= text.Length; i++)
            {
                char c = i < text.Length ? text[i] : '\n';

                if (IsJoinedWordChar(c))
                {
                    if (start < 0)
                    {
                        start = i;
                        joined = false;
                    }

                    joined |= IsPresentationForm(c);
                    continue;
                }

                if (start >= 0 && joined)
                    yield return text.Substring(start, i - start);

                start = -1;
            }
        }

        /// <summary>
        /// Shapes and orders each stretch of plain Arabic where it stands, leaving the joined text around it
        /// as it is. Without this the plain words are drawn backwards.
        /// </summary>
        private static string LayOutPlainRuns(string text, IList<string> placeholders)
        {
            // A value put into a built sentence is laid out whole, numbers and English
            // included, so it draws as it does in the same sentence written plainly.
            if (TryMatchBuiltTemplate(text, out TemplateMatch match))
                return LayOutMatchedTemplate(text, match, placeholders);

            return LayOutPlainRunsIn(text, placeholders);
        }

        /// <summary>Lays out the values of a finished built sentence, leaving its fixed text as it is.</summary>
        private static string LayOutMatchedTemplate(string text, TemplateMatch match, IList<string> placeholders)
        {
            var result = new StringBuilder(text.Length);

            if (match.Start > 0)
                result.Append(LayOutPlainRunsIn(text.Substring(0, match.Start), placeholders, joinedTextAfter: true));

            for (int part = 0; part < match.Template.Parts.Length; part++)
            {
                int start = match.Starts[part];
                int end = match.Ends[part];
                string piece = text.Substring(start, end - start);

                if (!match.Template.IsSlot[part])
                {
                    result.Append(piece);
                    continue;
                }

                if (!ContainsShapeableBase(piece) || ContainsPresentationForm(piece))
                {
                    result.Append(LayOutPlainRunsIn(piece, placeholders,
                        joinedTextBefore: part > 0 || match.Start > 0,
                        joinedTextAfter: part < match.Template.Parts.Length - 1 || match.End < text.Length));
                    continue;
                }

                // Drawn order runs right to left: what follows in the string is read before the value.
                bool joinedBefore = end < text.Length && IsBuiltTatweel(text, end, 1);
                bool joinedAfter = start > 0 && IsBuiltTatweel(text, start - 1, -1);
                result.Append(ArrangeJoined(piece, joinedBefore, joinedAfter, placeholders));
            }

            if (match.End < text.Length)
                result.Append(LayOutPlainRunsIn(text.Substring(match.End), placeholders, joinedTextBefore: true));

            return result.ToString();
        }

        private static bool ContainsShapeableBase(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (ArabicShaper.IsShapeableBase(text[i]))
                    return true;
            }

            return false;
        }

        private static bool ContainsPresentationForm(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (IsPresentationForm(text[i]))
                    return true;
            }

            return false;
        }

        /// <summary>Shapes and orders each stretch of plain Arabic in a piece of a line.</summary>
        private static string LayOutPlainRunsIn(string text, IList<string> placeholders,
            bool joinedTextBefore = false, bool joinedTextAfter = false)
        {
            var result = new StringBuilder(text.Length);
            int copied = 0;
            int i = 0;

            while (i < text.Length)
            {
                if (!ArabicShaper.IsShapeableBase(text[i]))
                {
                    i++;
                    continue;
                }

                int start = i;
                int end = i;

                for (int k = i + 1; k < text.Length && text[k] != '\n' && !IsPresentationForm(text[k]); k++)
                {
                    if (ArabicShaper.IsShapeableBase(text[k]))
                        end = k;
                }

                // Marks and letters without joined forms belong to the word they touch.
                while (start > copied && IsPlainWordPart(text[start - 1]) && !IsBuiltTatweel(text, start - 1, -1))
                    start--;

                while (end + 1 < text.Length && IsPlainWordPart(text[end + 1]) && !IsBuiltTatweel(text, end + 1, 1))
                    end++;

                TakeBrackets(text, copied, ref start, ref end);
                TakeEndPunctuation(text, ref end);
                TakeBrackets(text, copied, ref start, ref end);
                TakeValueFringe(text, copied, ref start, ref end, joinedTextBefore, joinedTextAfter);

                // Drawn order runs right to left: what follows in the string is read before the run.
                bool joinedBefore = end + 1 < text.Length && IsBuiltTatweel(text, end + 1, 1);
                bool joinedAfter = start > 0 && IsBuiltTatweel(text, start - 1, -1);

                result.Append(text, copied, start - copied);
                result.Append(ArrangeJoined(text.Substring(start, end - start + 1), joinedBefore, joinedAfter, placeholders));

                copied = end + 1;
                i = end + 1;
            }

            if (copied == 0)
                return text;

            result.Append(text, copied, text.Length - copied);
            return result.ToString();
        }

        private static bool IsPlainWordPart(char c)
        {
            return IsArabicWordChar(c) && !IsPresentationForm(c);
        }

        /// <summary>
        /// True for a stretching mark that belongs to a joined word next to it, as in the prefix of "\u0644\u0640{0}".
        /// </summary>
        private static bool IsBuiltTatweel(string text, int index, int step)
        {
            if (text[index] != Tatweel)
                return false;

            while (index >= 0 && index < text.Length && text[index] == Tatweel)
                index += step;

            return index >= 0 && index < text.Length && IsPresentationForm(text[index]);
        }

        /// <summary>Arranges a stretch whose ends may join a stretching mark that stays with the built word.</summary>
        private static string ArrangeJoined(string run, bool joinedBefore, bool joinedAfter, IList<string> placeholders)
        {
            string logical = (joinedBefore ? Tatweel.ToString() : string.Empty) + run +
                             (joinedAfter ? Tatweel.ToString() : string.Empty);
            string visual = ArrangePlain(logical, placeholders);

            // The marks only served to pick the letter forms; the built word already has its own.
            if (joinedBefore)
                visual = visual.Remove(visual.LastIndexOf(Tatweel), 1);

            if (joinedAfter)
                visual = visual.Remove(visual.IndexOf(Tatweel), 1);

            return visual;
        }

        /// <summary>Takes in the other half of a bracket or tag pair that the stretch cuts in two.</summary>
        private static void TakeBrackets(string text, int lowest, ref int start, ref int end)
        {
            const string Opening = "([{\u00AB";
            const string Closing = ")]}\u00BB";

            for (int pair = 0; pair < Opening.Length; pair++)
            {
                int open = 0;
                int unopened = 0;

                for (int k = start; k <= end; k++)
                {
                    if (text[k] == Opening[pair])
                        open++;
                    else if (text[k] == Closing[pair])
                    {
                        if (open > 0) open--;
                        else unopened++;
                    }
                }

                while (open > 0 && end + 1 < text.Length && text[end + 1] == Closing[pair])
                {
                    end++;
                    open--;
                }

                while (unopened > 0 && start > lowest && text[start - 1] == Opening[pair])
                {
                    start--;
                    unopened--;
                }
            }
        }

        /// <summary>A full stop or similar written directly after the last plain word is part of that text.</summary>
        private static void TakeEndPunctuation(string text, ref int end)
        {
            const string Marks = ".,:;!?\u060C\u061B\u061F\u2026";

            int last = end;
            while (last + 1 < text.Length && Marks.IndexOf(text[last + 1]) >= 0)
                last++;

            if (last + 1 >= text.Length || char.IsWhiteSpace(text[last + 1]) || IsPlaceholder(text[last + 1]))
                end = last;
        }

        /// <summary>
        /// Takes in the numbers and English at either end of a plain value ("سيف AK", "12 فصيل",
        /// "قميص (75%)"). They belong to the value, so they move with it; stopping at the last
        /// Arabic letter would leave them on the wrong side. A fringe is only taken when it runs
        /// up to the joined text or the end of the line, so fixed text is not swallowed.
        /// </summary>
        private static void TakeValueFringe(string text, int lowest, ref int start, ref int end,
            bool joinedBefore, bool joinedAfter)
        {
            // Without joined text on the other side, English next to a plain word may be
            // fixed text of the line rather than part of the value, so it is left where it is.
            // A matched template needs no such guess: its value is laid out whole.
            bool takeRight = joinedBefore || ContainsPresentationForm(text.Substring(lowest, start - lowest));
            bool takeLeft = joinedAfter || ContainsPresentationForm(text.Substring(end + 1));

            int scan = end + 1;
            int included = end;

            while (takeRight && scan < text.Length && IsFringeSeparator(text[scan]))
            {
                int tokenStart = scan + 1;
                int tokenEnd = tokenStart;

                while (tokenEnd < text.Length && IsFringeChar(text[tokenEnd]))
                    tokenEnd++;

                if (!IsFringeToken(text, tokenStart, tokenEnd))
                    break;

                included = tokenEnd - 1;
                scan = tokenEnd;

                if (FringeEndsHere(text, tokenEnd))
                {
                    end = included;
                    break;
                }
            }

            scan = start;
            included = start;

            while (takeLeft && scan > lowest && IsFringeSeparator(text[scan - 1]))
            {
                int tokenEnd = scan - 1;
                int tokenStart = tokenEnd;

                while (tokenStart > lowest && IsFringeChar(text[tokenStart - 1]))
                    tokenStart--;

                if (!IsFringeToken(text, tokenStart, tokenEnd))
                    break;

                included = tokenStart;
                scan = tokenStart;

                if (FringeStartsHere(text, lowest, tokenStart))
                {
                    start = included;
                    break;
                }
            }
        }

        private static bool IsFringeSeparator(char c)
        {
            return c == ' ' || c == '\t';
        }

        /// <summary>A character that can sit in the number or English part of a value.</summary>
        private static bool IsFringeChar(char c)
        {
            if (c >= '\u0660' && c <= '\u0669')
                return true;

            if (c >= '\u06F0' && c <= '\u06F9')
                return true;

            if (IsArabicScript(c) || IsPlaceholder(c))
                return false;

            return char.IsLetterOrDigit(c) || "+-$%€£¥¢°/.,:;'\"()[]{}«»<>=*#@&_~^|\\!?¡¿\u066A\u066B\u066C".IndexOf(c) >= 0;
        }

        private static bool IsFringeToken(string text, int start, int end)
        {
            for (int i = start; i < end; i++)
            {
                if (char.IsLetterOrDigit(text[i]))
                    return true;
            }

            return false;
        }

        /// <summary>True when a fringe token runs up to joined text, a tag or the end of the line.</summary>
        private static bool FringeEndsHere(string text, int tokenEnd)
        {
            if (tokenEnd >= text.Length)
                return true;

            if (IsPresentationForm(text[tokenEnd]) || IsPlaceholder(text[tokenEnd]))
                return true;

            return IsFringeSeparator(text[tokenEnd]) && tokenEnd + 1 < text.Length &&
                   (IsPresentationForm(text[tokenEnd + 1]) || IsPlaceholder(text[tokenEnd + 1]));
        }

        /// <summary>True when a fringe token starts after joined text, a tag or the start of the line.</summary>
        private static bool FringeStartsHere(string text, int lowest, int tokenStart)
        {
            if (tokenStart <= lowest)
                return true;

            if (IsPresentationForm(text[tokenStart - 1]) || IsPlaceholder(text[tokenStart - 1]))
                return true;

            return tokenStart >= 2 && IsFringeSeparator(text[tokenStart - 1]) &&
                   (IsPresentationForm(text[tokenStart - 2]) || IsPlaceholder(text[tokenStart - 2]));
        }

        /// <summary>Reading order to drawn order for one stretch, keeping its tags on their words.</summary>
        private static string ArrangePlain(string run, IList<string> placeholders)
        {
            if (TaggedReorder.TryNormalize(run, 1, placeholders, out string tagged))
                return tagged;

            // A marker whose partner lies outside the stretch stays where it is.
            for (int i = 0; i < run.Length; i++)
            {
                if (IsPlaceholder(run[i]))
                {
                    return ArrangePlain(run.Substring(0, i), placeholders) + run[i] +
                           ArrangePlain(run.Substring(i + 1), placeholders);
                }
            }

            if (run.Length == 0)
                return run;

            string shaped = ArabicShaper.Shape(run, out _);
            return UnicodeBidi.Reorder(shaped, 1, out _, true);
        }
    }
}
