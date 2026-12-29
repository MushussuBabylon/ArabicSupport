namespace ArabicSupport.TextInput
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;

    /// <summary>The form in which a string stores its Arabic text.</summary>
    public enum TextWorld
    {
        /// <summary>No Arabic at all.</summary>
        None = 0,

        /// <summary>Text already shaped and in visual order.</summary>
        Visual = 1,

        /// <summary>Plain Arabic in reading order.</summary>
        Logical = 2,

        /// <summary>A mix of both forms.</summary>
        Mixed = 3,
    }

    /// <summary>How the direction of a logical (reading-order) string is decided.</summary>
    public enum ParagraphDirection
    {
        /// <summary>The first strong letter decides the direction.</summary>
        FirstStrong = 0,

        /// <summary>A string with Arabic in it is always a right-to-left paragraph, however it starts.</summary>
        RightToLeft = 1,
    }

    /// <summary>Turns game text into text that draws correctly.</summary>
    public static partial class DisplayText
    {
        /// <summary>Decides the paragraph direction of logical text.</summary>
        public static ParagraphDirection LogicalParagraphDirection { get; set; } = ParagraphDirection.FirstStrong;

        private static int LogicalParagraphLevel(string text)
        {
            return LogicalParagraphDirection == ParagraphDirection.RightToLeft ? 1 : UnicodeBidi.ParagraphLevel(text);
        }

        /// <summary>Returns the direction, ignoring tags and placeholders.</summary>
        private static int MarkupFreeParagraphLevel(string text)
        {
            if (LogicalParagraphDirection == ParagraphDirection.RightToLeft)
                return 1;

            for (int i = 0; i < text.Length; i++)
            {
                int skip = Core.PlaceholderProtector.PlaceholderLengthAt(text, i);
                if (skip > 0)
                {
                    i += skip - 1;
                    continue;
                }

                BidiClass type = UnicodeBidi.ClassOf(text[i]);

                if (type == BidiClass.L)
                    return 0;

                if (type == BidiClass.R || type == BidiClass.AL)
                    return 1;
            }

            return 0;
        }

        /// <summary>A joined Arabic presentation form (the output of shaping).</summary>
        public static bool IsPresentationForm(char c)
        {
            return (c >= '\uFB50' && c <= '\uFDFF') ||
                   (c >= '\uFE70' && c <= '\uFEFC');
        }

        /// <summary>True for an Arabic letter in its base form.</summary>
        public static bool IsLogicalArabicLetter(char c)
        {
            if (IsPresentationForm(c))
                return false;

            return UnicodeBidi.ClassOf(c) == BidiClass.AL && char.IsLetter(c);
        }

        /// <summary>Determines which form of Arabic text contains.</summary>
        public static TextWorld Classify(string text)
        {
            if (string.IsNullOrEmpty(text))
                return TextWorld.None;

            bool presentation = false;
            bool joined = false;
            bool logical = false;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];

                if (IsPresentationForm(c))
                {
                    presentation = true;

                    // ﷲ and ﷺ are single logical characters, not joined forms of a word,
                    // so plain text holding one is still reading-order text.
                    if (!ArabicShaper.IsWholeWordLigature(c))
                        joined = true;
                }
                else if (char.IsLetter(c) && UnicodeBidi.ClassOf(c) == BidiClass.AL)
                {
                    logical = true;
                }

                if (joined && logical)
                    return TextWorld.Mixed;
            }

            if (logical)
                return TextWorld.Logical;

            if (presentation)
                return TextWorld.Visual;

            return TextWorld.None;
        }

        /// <summary>Puts partly joined text back into reading order.</summary>
        public static string ToReadingOrder(string text)
        {
            if (Classify(text) != TextWorld.Mixed)
                return text;

            // A sentence of the built translation stays as laid out, however long the plain text put into it is.
            if (MatchesBuiltTemplate(text))
                return text;

            if (!BaseLettersOutnumberJoinedOnes(text) && !(TranslationIsRaw == true && HasPlainWord(text)))
                return text;

            var result = new StringBuilder(text.Length);
            int i = 0;

            while (i < text.Length)
            {
                if (!IsPresentationForm(text[i]))
                {
                    result.Append(text[i]);
                    i++;
                    continue;
                }

                int end = i;
                for (int k = i; k < text.Length; k++)
                {
                    char c = text[k];

                    if (IsPresentationForm(c))
                        end = k;
                    else if (char.IsLetter(c) || c == '\n' || IsPlaceholder(c))
                        break;
                }

                string run = text.Substring(i, end - i + 1);
                result.Append(ArabicText.ToLogical(run));
                i = end + 1;
            }

            return result.ToString();
        }

        /// <summary>True when the active translation is raw, false when built.</summary>
        public static bool? TranslationIsRaw { get; set; }

        /// <summary>True when the text has a word made of base letters.</summary>
        private static bool HasPlainWord(string text)
        {
            int i = 0;

            while (i < text.Length)
            {
                if (!IsArabicWordChar(text[i]))
                {
                    i++;
                    continue;
                }

                bool joined = false;
                bool shapeable = false;

                for (; i < text.Length && IsArabicWordChar(text[i]); i++)
                {
                    if (IsPresentationForm(text[i]))
                        joined = true;
                    else if (ArabicShaper.IsShapeableBase(text[i]))
                        shapeable = true;
                }

                if (shapeable && !joined)
                    return true;
            }

            return false;
        }

        /// <summary>True for an Arabic letter or mark.</summary>
        private static bool IsArabicWordChar(char c)
        {
            return IsArabicScript(c) &&
                   (char.IsLetter(c) || CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark);
        }

        /// <summary>True when mixed text has more base letters than joined ones.</summary>
        private static bool BaseLettersOutnumberJoinedOnes(string text)
        {
            int baseLetters = 0, joinedLetters = 0, baseWords = 0, joinedWords = 0;
            bool inBaseWord = false, inJoinedWord = false;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];

                if (IsPresentationForm(c))
                {
                    joinedLetters++;
                    if (!inJoinedWord) joinedWords++;
                    inJoinedWord = true;
                    inBaseWord = false;
                }
                else if (IsLogicalArabicLetter(c))
                {
                    baseLetters++;
                    if (!inBaseWord) baseWords++;
                    inBaseWord = true;
                    inJoinedWord = false;
                }
                else if (char.IsWhiteSpace(c))
                {
                    inBaseWord = false;
                    inJoinedWord = false;
                }
            }

            return baseLetters > joinedLetters || baseWords > joinedWords;
        }

        /// <summary>Returns the text to draw and its direction.</summary>
        public static string Normalize(string text, out bool rightToLeft, IList<string> placeholders = null)
        {
            // A built sentence whose only joined text is a whole-word ligature (ﷲ: {0})
            // classifies as plain text, but it is already laid out.
            if (Classify(text) == TextWorld.Logical && MatchesBuiltTemplate(text))
            {
                rightToLeft = true;
                string laidOut = LayOutPlainRuns(text, placeholders);
                string joined = ArabicShaper.Shape(laidOut, out _);
                return DropInvisibleControls(MirrorAffixesEnabled ? MirrorRuntimeAffixes(joined, placeholders) : joined);
            }

            switch (Classify(text))
            {
                case TextWorld.Logical:
                {
                    int level = LogicalParagraphLevel(text);
                    rightToLeft = level == 1;

                    if (TaggedReorder.TryNormalize(text, level, placeholders, out string tagged))
                        return DropInvisibleControls(tagged);

                    string shaped = ArabicShaper.Shape(text, out _);
                    return DropInvisibleControls(UnicodeBidi.Reorder(shaped, level, out _, true));
                }

                case TextWorld.Visual:
                    rightToLeft = true;
                    return DropInvisibleControls(MirrorAffixesEnabled ? MirrorRuntimeAffixes(text, placeholders) : text);

                case TextWorld.Mixed:
                {
                    string readingOrder = ToReadingOrder(text);
                    if (!ReferenceEquals(readingOrder, text) && Classify(readingOrder) == TextWorld.Logical)
                        return Normalize(readingOrder, out rightToLeft, placeholders);

                    rightToLeft = true;
                    // The line is already laid out: only the plain words in it still need shaping and ordering.
                    string laidOut = LayOutPlainRuns(text, placeholders);
                    string joined = ArabicShaper.Shape(laidOut, out _);
                    return DropInvisibleControls(MirrorAffixesEnabled ? MirrorRuntimeAffixes(joined, placeholders) : joined);
                }

                default:
                    rightToLeft = false;
                    return text;
            }
        }

        private static readonly char[] InvisibleControls =
        {
            '\u061C', '\u200C', '\u200D', '\u200E', '\u200F',
            '\u202A', '\u202B', '\u202C', '\u202D', '\u202E',
            '\u2066', '\u2067', '\u2068', '\u2069', '\uFEFF',
        };

        /// <summary>
        /// Removes invisible direction and joining controls once they have done their work.
        /// Most shipped fonts have no glyph for them, so leaving one in draws a missing-character
        /// box. A joiner or non-joiner next to non-Arabic text (an emoji sequence, say) is kept.
        /// </summary>
        private static string DropInvisibleControls(string text)
        {
            if (text.IndexOfAny(InvisibleControls) < 0)
                return text;

            var result = new StringBuilder(text.Length);

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];

                if (c == '\u200C' || c == '\u200D')
                {
                    if (NextToArabicScript(text, i))
                        continue;
                }
                else if (Array.IndexOf(InvisibleControls, c) >= 0)
                {
                    continue;
                }

                result.Append(c);
            }

            return result.ToString();
        }

        private static bool NextToArabicScript(string text, int index)
        {
            for (int i = index - 1; i >= 0; i--)
            {
                if (Array.IndexOf(InvisibleControls, text[i]) >= 0 || ArabicShaper.IsMark(text[i]))
                    continue;
                if (IsArabicScript(text[i]))
                    return true;
                break;
            }

            for (int i = index + 1; i < text.Length; i++)
            {
                if (Array.IndexOf(InvisibleControls, text[i]) >= 0 || ArabicShaper.IsMark(text[i]))
                    continue;
                return IsArabicScript(text[i]);
            }

            return false;
        }

        /// <summary>Normalizes each line and keeps the line breaks.</summary>
        public static string NormalizeLines(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('\n') < 0)
                return Normalize(text ?? string.Empty, out _);

            string[] lines = text.Split('\n');

            for (int i = 0; i < lines.Length; i++)
                lines[i] = Normalize(lines[i], out _);

            return string.Join("\n", lines);
        }

        /// <summary>Setting that turns MirrorRuntimeAffixes on or off.</summary>
        public static bool MirrorAffixesEnabled = true;

        /// <summary>Lines with more colons than this are left alone.</summary>
        private const int MaxColonsInLine = 8;

        /// <summary>Moves pieces the game appends to their right-to-left side.</summary>
        public static string MirrorRuntimeAffixes(string line, IList<string> placeholders = null)
        {
            if (string.IsNullOrEmpty(line) || line.Length < 3)
                return line;

            int length = line.Length;

            int colons = 0;
            for (int i = 0; i < length; i++)
            {
                if (line[i] == ':' && ++colons > MaxColonsInLine)
                    return line;
            }

            int leadEnd = 0;
            while (leadEnd < length && IsPlaceholder(line[leadEnd]))
                leadEnd++;

            int tailStart = length;
            while (tailStart > leadEnd && IsPlaceholder(line[tailStart - 1]))
                tailStart--;

            if (placeholders != null)
                FitWrappingTags(line, placeholders, ref leadEnd, ref tailStart);

            int pos = leadEnd;
            while (pos < tailStart && IsBlank(line[pos]))
                pos++;

            int indentStart = leadEnd;
            int indentEnd = pos;
            char marker = '\0';
            string gap = string.Empty;

            if (pos + 1 < tailStart && IsListMarker(line[pos]) &&
                (IsBlank(line[pos + 1]) || IsArabicScript(line[pos + 1])))
            {
                marker = line[pos];
                int afterGap = pos + 1;
                while (afterGap < tailStart && IsBlank(line[afterGap]))
                    afterGap++;

                gap = line.Substring(pos + 1, afterGap - (pos + 1));
                pos = afterGap;
            }
            else
            {
                pos = leadEnd;
                indentStart = indentEnd = leadEnd;
            }

            int bodyStart = pos;
            int end = tailStart;
            while (end > bodyStart && IsBlank(line[end - 1]))
                end--;

            string quantity = null;
            if (marker != '\0')
            {
                int q = end;
                while (q > bodyStart && (char.IsDigit(line[q - 1]) || line[q - 1] == '.' || line[q - 1] == ','))
                    q--;

                if (q < end && q - 2 > bodyStart && IsMultiplySign(line[q - 1]) && IsBlank(line[q - 2]))
                {
                    quantity = line.Substring(q - 1, end - (q - 1));
                    end = q - 1;
                    while (end > bodyStart && IsBlank(line[end - 1]))
                        end--;
                }
            }

            int colon = -1;
            int colonAfter = -1;
            int colonMultiplier = -1;
            int nestedColon = -1;
            int nestedOpen = -1;
            int depth = 0;
            int groupOpen = -1;
            for (int i = bodyStart; i < end; i++)
            {
                char c = line[i];

                if (c == '(')
                {
                    if (depth == 0)
                        groupOpen = i;
                    depth++;
                    continue;
                }

                if (c == ')')
                {
                    if (depth > 0)
                        depth--;
                    continue;
                }

                if (c != ':' || i == bodyStart)
                    continue;

                int before = i - 1;
                while (before >= bodyStart && IsPlaceholder(line[before]))
                    before--;

                if (before < bodyStart)
                    continue;

                int multiplier = -1;
                char last = line[before];
                if (!IsArabicScript(last))
                {
                    if ((last != ')' && last != '%' && !char.IsDigit(last)) || !HasArabicScript(line, bodyStart, before))
                        continue;

                    if (char.IsDigit(last))
                        multiplier = MultiplierStart(line, bodyStart, before);
                }

                int after = i + 1;
                while (after < end && IsPlaceholder(line[after]))
                    after++;

                if (after == end || IsBlank(line[after]))
                {
                    if (depth > 0)
                    {
                        if (nestedColon < 0)
                        {
                            nestedColon = i;
                            nestedOpen = groupOpen;
                        }
                        continue;
                    }

                    colon = i;
                    colonAfter = after;
                    colonMultiplier = multiplier;
                    break;
                }
            }

            if (colon < 0 && nestedColon >= 0 && marker == '\0' && quantity == null)
            {
                string nested = MirrorNestedColon(line, leadEnd, bodyStart, end, tailStart, nestedOpen, nestedColon, placeholders);
                if (nested != null)
                    return nested;
            }

            string label;
            string value = null;
            bool colonMoved = false;

            if (colon >= 0)
            {
                int valueStart = colonAfter;
                while (valueStart < end && IsBlank(line[valueStart]))
                    valueStart++;

                label = line.Substring(bodyStart, colon - bodyStart) + line.Substring(colon + 1, colonAfter - (colon + 1));

                if (valueStart < end)
                {
                    value = line.Substring(valueStart, end - valueStart);

                    if (!CanMoveWithTags(value, placeholders) || !CanMoveWithTags(label, placeholders))
                    {
                        if (marker == '\0' && quantity == null)
                            return line;

                        label = line.Substring(bodyStart, end - bodyStart);
                        value = null;
                        colon = -1;
                        colonMultiplier = -1;
                    }
                    else
                    {
                        value = MirrorRuntimeAffixes(value, placeholders);
                    }
                }

                colonMoved = colon >= 0;
            }
            else
            {
                label = line.Substring(bodyStart, end - bodyStart);
            }

            string multiplierText = null;
            if (colonMoved && colonMultiplier > bodyStart)
            {
                int cut = colonMultiplier - bodyStart;
                string phrase = label.Substring(0, cut).TrimEnd(' ', '\u00A0', '\t');
                string count = label.Substring(cut);

                if (phrase.Length > 0 && CanMoveWithTags(phrase, placeholders) && CanMoveWithTags(count, placeholders))
                {
                    multiplierText = count;
                    label = phrase;
                }
            }

            string bracket = null;
            {
                int open;
                if (EndsWithPlainBracketGroup(label, out open) && HasArabicScript(label, 0, open))
                {
                    bracket = label.Substring(open);
                    label = label.Substring(0, open).TrimEnd(' ', '\u00A0', '\t');
                }
            }

            if (marker == '\0' && !colonMoved && bracket == null)
                return line;

            if (!HasArabicScript(label, 0, label.Length))
                return line;

            var result = new StringBuilder(length + 2);

            result.Append(line, 0, leadEnd);

            if (quantity != null)
                result.Append(quantity).Append(' ');

            if (colonMoved)
            {
                if (value != null)
                    result.Append(value).Append(' ');

                result.Append(':');

                if (multiplierText != null)
                    result.Append(multiplierText).Append(' ');
            }

            if (bracket != null)
                result.Append(bracket).Append(' ');

            result.Append(label);

            if (marker != '\0')
            {
                result.Append(gap).Append(marker);
                result.Append(line, indentStart, indentEnd - indentStart);
            }

            result.Append(line, tailStart, length - tailStart);

            return result.ToString();
        }

        /// <summary>Returns where the "x2" sign starts, or -1.</summary>
        private static int MultiplierStart(string line, int bodyStart, int last)
        {
            if (!char.IsDigit(line[last]))
                return -1;

            int q = last;
            while (q > bodyStart && (char.IsDigit(line[q - 1]) || line[q - 1] == '.' || line[q - 1] == ','))
                q--;

            if (q - 2 < bodyStart || !IsMultiplySign(line[q - 1]) || !IsBlank(line[q - 2]))
                return -1;

            int p = q - 2;
            while (p >= bodyStart && (IsBlank(line[p]) || IsPlaceholder(line[p])))
                p--;

            if (p < bodyStart || !HasArabicScript(line, bodyStart, p + 1))
                return -1;

            return q - 1;
        }

        /// <summary>Handles a colon inside brackets.</summary>
        private static string MirrorNestedColon(string line, int leadEnd, int bodyStart, int end, int tailStart,
            int open, int colon, IList<string> placeholders)
        {
            if (open < bodyStart || colon <= open)
                return null;

            int depth = 0;
            int close = -1;
            for (int i = open; i < end; i++)
            {
                if (line[i] == '(')
                    depth++;
                else if (line[i] == ')' && --depth == 0)
                {
                    close = i;
                    break;
                }
            }

            if (close != end - 1)
                return null;

            int valueStart = colon + 1;
            while (valueStart < close && IsBlank(line[valueStart]))
                valueStart++;

            int valueEnd = close;
            while (valueEnd > valueStart && IsBlank(line[valueEnd - 1]))
                valueEnd--;

            string head = line.Substring(bodyStart, open - bodyStart).TrimEnd(' ', '\u00A0', '\t');
            string phrase = line.Substring(open + 1, colon - (open + 1));
            string value = line.Substring(valueStart, valueEnd - valueStart);

            if (phrase.Length == 0 || value.Length == 0)
                return null;

            if (!CanMoveWithTags(head, placeholders) || !CanMoveWithTags(phrase, placeholders) ||
                !CanMoveWithTags(value, placeholders))
                return null;

            var result = new StringBuilder(line.Length + 2);

            result.Append(line, 0, leadEnd);
            result.Append('(').Append(value).Append(" :").Append(phrase).Append(')');

            if (head.Length > 0)
                result.Append(' ').Append(head);

            result.Append(line, tailStart, line.Length - tailStart);

            return result.ToString();
        }

        /// <summary>Moves a list dash to the right-hand side.</summary>
        public static string MirrorListMarker(string line, string wholeLabel, IList<string> placeholders = null)
        {
            if (!MirrorAffixesEnabled || string.IsNullOrEmpty(line) || line.Length < 3)
                return line;

            int length = line.Length;

            int leadEnd = 0;
            while (leadEnd < length && IsPlaceholder(line[leadEnd]))
                leadEnd++;

            int tailStart = length;
            while (tailStart > leadEnd && IsPlaceholder(line[tailStart - 1]))
                tailStart--;

            if (placeholders != null)
                FitWrappingTags(line, placeholders, ref leadEnd, ref tailStart);

            int marker = leadEnd;
            while (marker < tailStart && IsBlank(line[marker]))
                marker++;

            if (marker + 1 >= tailStart || !IsListMarker(line[marker]) || !IsBlank(line[marker + 1]))
                return line;

            int bodyStart = marker + 1;
            while (bodyStart < tailStart && IsBlank(line[bodyStart]))
                bodyStart++;

            int end = tailStart;
            while (end > bodyStart && IsBlank(line[end - 1]))
                end--;

            if (bodyStart >= end || HasArabicScript(line, 0, length))
                return line;

            if (!IsRightToLeft(wholeLabel))
                return line;

            var result = new StringBuilder(length);

            result.Append(line, 0, leadEnd);
            result.Append(line, bodyStart, end - bodyStart);
            result.Append(line, marker + 1, bodyStart - (marker + 1));
            result.Append(line[marker]);
            result.Append(line, leadEnd, marker - leadEnd);
            result.Append(line, tailStart, length - tailStart);

            return result.ToString();
        }

        /// <summary>True when the text ends with a short group like "(69%)".</summary>
        private static bool EndsWithPlainBracketGroup(string text, out int open)
        {
            open = -1;

            int last = text.Length - 1;
            if (last < 3 || text[last] != ')')
                return false;

            open = text.LastIndexOf('(', last - 1);
            if (open < 1 || !IsBlank(text[open - 1]) || last - open > 32)
                return false;

            for (int i = open + 1; i < last; i++)
            {
                char c = text[i];
                if (c == '(' || c == ')' || c > '\u007E' || IsPlaceholder(c))
                {
                    open = -1;
                    return false;
                }
            }

            return last - open > 1;
        }

        private static bool IsPlaceholder(char c)
        {
            return c >= '\uE000' && c <= '\uE3FF';
        }

        /// <summary>Returns +1 for an opening tag, -1 for a closing tag, otherwise 0.</summary>
        private static int TagDelta(char c, IList<string> placeholders)
        {
            if (!IsPlaceholder(c))
                return 0;

            int index = c - '\uE000';
            if (index >= placeholders.Count)
                return 0;

            string token = placeholders[index];
            if (token == null || token.Length < 3 || token[0] != '<')
                return 0;

            bool closing = token[1] == '/';
            if (!char.IsLetterOrDigit(token[closing ? 2 : 1]))
                return 0;

            return closing ? -1 : 1;
        }

        /// <summary>True when a piece can be moved without breaking tags.</summary>
        private static bool CanMoveWithTags(string piece, IList<string> placeholders)
        {
            int depth = 0;

            for (int i = 0; i < piece.Length; i++)
            {
                if (!IsPlaceholder(piece[i]))
                    continue;

                if (placeholders == null)
                    return false;

                depth += TagDelta(piece[i], placeholders);
                if (depth < 0)
                    return false;
            }

            return depth == 0;
        }

        /// <summary>Keeps outer tags around the whole line only if they match.</summary>
        private static void FitWrappingTags(string line, IList<string> placeholders, ref int leadEnd, ref int tailStart)
        {
            int unclosed = 0;
            int stray = 0;

            for (int i = leadEnd; i < tailStart; i++)
            {
                int delta = TagDelta(line[i], placeholders);

                if (delta > 0)
                    unclosed++;
                else if (delta < 0 && unclosed > 0)
                    unclosed--;
                else if (delta < 0)
                    stray++;
            }

            while (unclosed > 0 && tailStart < line.Length)
            {
                if (TagDelta(line[tailStart], placeholders) < 0)
                    unclosed--;

                tailStart++;
            }

            while (stray > 0 && leadEnd > 0)
            {
                leadEnd--;

                if (TagDelta(line[leadEnd], placeholders) > 0)
                    stray--;
            }
        }

        private static bool IsBlank(char c)
        {
            return c == ' ' || c == '\u00A0' || c == '\t';
        }

        /// <summary>The characters a game or mod places in front of a list entry.</summary>
        private static bool IsListMarker(char c)
        {
            switch (c)
            {
                case '-':
                case '\u2013':
                case '\u2014':
                case '\u2022':
                case '*':
                case '\u00B7':
                case '\u25AA':
                case '\u25AB':
                case '\u25E6':
                case '\u2023':
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsMultiplySign(char c)
        {
            return c == 'x' || c == 'X' || c == '\u00D7';
        }

        /// <summary>A character of the Arabic script, joined or not (the ranges used by ArabicDetector).</summary>
        private static bool IsArabicScript(char c)
        {
            return (c >= '\u0600' && c <= '\u06FF') ||
                   (c >= '\u0750' && c <= '\u077F') ||
                   (c >= '\u0870' && c <= '\u08FF') ||
                   (c >= '\uFB50' && c <= '\uFDFF') ||
                   (c >= '\uFE70' && c <= '\uFEFF');
        }

        private static bool HasArabicScript(string text, int start, int end)
        {
            for (int i = start; i < end; i++)
            {
                if (IsArabicScript(text[i]))
                    return true;
            }

            return false;
        }

        /// <summary>The direction of a paragraph, determined without shaping it.</summary>
        public static bool IsRightToLeft(string text)
        {
            switch (Classify(text))
            {
                case TextWorld.Logical:
                    return MarkupFreeParagraphLevel(text) == 1;

                case TextWorld.Visual:
                case TextWorld.Mixed:
                    return true;

                default:
                    return false;
            }
        }
    }
}
