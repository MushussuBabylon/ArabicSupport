using System;
using System.Collections.Generic;
using System.Text;

namespace ArabicSupport.TextInput
{
    /// <summary>Which of the two worlds a string of Arabic belongs to.</summary>
    public enum TextWorld
    {
        /// <summary>No Arabic at all.</summary>
        None = 0,

        /// <summary>
        /// Already shaped and reordered before it reached the game, as the
        /// Arabic translation stores its strings: joined presentation forms
        /// (U+FB50-U+FDFF, U+FE70-U+FEFC) in visual order.
        /// </summary>
        Visual = 1,

        /// <summary>
        /// Plain Arabic letters in reading order, as a keyboard, another mod,
        /// or a translation that stores logical text produces them.
        /// </summary>
        Logical = 2,

        /// <summary>
        /// Both: usually a visual translation string with logical Arabic
        /// inserted at runtime.
        /// </summary>
        Mixed = 3,
    }

    /// <summary>
    /// Turns the text the game hands to a label into text Unity's legacy
    /// renderer can draw correctly.
    ///
    /// Unity's IMGUI Text does no shaping and no bidi, so the work has to
    /// happen here, once per string, before the line is wrapped:
    ///
    ///   Logical  shape the letters, then run the Unicode bidi algorithm over
    ///            the whole string as one paragraph, then draw it left to right.
    ///   Visual   leave it as it is. The translation already did this work;
    ///            running it again would reverse and reshape it twice. The one
    ///            exception is a dash or colon the game glued onto the phrase at
    ///            run time (see MirrorRuntimeAffixes).
    ///   Mixed    shape the logical letters in place but keep the layout: with
    ///            presentation forms present, the visual layout belongs to
    ///            whoever produced it, and reordering it here would be a guess.
    ///
    /// The distinction is what lets the same mod serve both kinds of
    /// translation, and it is why shaping happens before wrapping rather than
    /// after: a line must be measured from the glyphs it will really draw.
    /// </summary>
    public static class DisplayText
    {
        /// <summary>A joined Arabic presentation form (the output of shaping).</summary>
        public static bool IsPresentationForm(char c)
        {
            return (c >= '\uFB50' && c <= '\uFDFF') ||
                   (c >= '\uFE70' && c <= '\uFEFC');
        }

        /// <summary>
        /// A letter of the Arabic script in its base form: what a keyboard or
        /// a logical translation produces, as opposed to a presentation form.
        /// </summary>
        public static bool IsLogicalArabicLetter(char c)
        {
            if (IsPresentationForm(c))
                return false;

            // AL is the bidi class of Arabic-script letters; requiring a letter
            // keeps the Arabic punctuation and marks (which are ON/NSM) out.
            return UnicodeBidi.ClassOf(c) == BidiClass.AL && char.IsLetter(c);
        }

        public static TextWorld Classify(string text)
        {
            if (string.IsNullOrEmpty(text))
                return TextWorld.None;

            bool presentation = false;
            bool logical = false;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];

                if (IsPresentationForm(c))
                {
                    presentation = true;
                }
                else if (char.IsLetter(c) && UnicodeBidi.ClassOf(c) == BidiClass.AL)
                {
                    logical = true;
                }

                if (presentation && logical)
                    return TextWorld.Mixed;
            }

            if (presentation)
                return TextWorld.Visual;

            return logical ? TextWorld.Logical : TextWorld.None;
        }

        /// <summary>
        /// The text to draw, and the paragraph direction its lines run in.
        /// <paramref name="rightToLeft"/> is the one decision the rest of the
        /// pipeline uses: it picks the wrapping direction and the alignment,
        /// instead of each of them guessing from the text separately.
        /// </summary>
        public static string Normalize(string text, out bool rightToLeft, IList<string> placeholders = null)
        {
            switch (Classify(text))
            {
                case TextWorld.Logical:
                {
                    int level = UnicodeBidi.ParagraphLevel(text);
                    string shaped = ArabicShaper.Shape(text, out _);
                    rightToLeft = level == 1;
                    return UnicodeBidi.Reorder(shaped, level);
                }

                case TextWorld.Visual:
                    rightToLeft = true;
                    return MirrorAffixesEnabled ? MirrorRuntimeAffixes(text, placeholders) : text;

                case TextWorld.Mixed:
                {
                    // Keep the layout, join whatever arrived as base letters.
                    rightToLeft = true;
                    string joined = ArabicShaper.Shape(text, out _);
                    return MirrorAffixesEnabled ? MirrorRuntimeAffixes(joined, placeholders) : joined;
                }

                default:
                    rightToLeft = false;
                    return text;
            }
        }

        /// <summary>
        /// Normalizes every line of a possibly multi-line string, keeping the
        /// line breaks exactly where they were. Used where a string is
        /// measured whole (Text.CalcSize) rather than wrapped here.
        /// </summary>
        public static string NormalizeLines(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('\n') < 0)
                return Normalize(text ?? string.Empty, out _);

            string[] lines = text.Split('\n');

            for (int i = 0; i < lines.Length; i++)
                lines[i] = Normalize(lines[i], out _);

            return string.Join("\n", lines);
        }

        // ------------------------------------------------------------------
        //  Dashes and colons the game adds at run time
        // ------------------------------------------------------------------

        /// <summary>
        /// Switch for <see cref="MirrorRuntimeAffixes"/>. The settings window sets it
        /// (Layout tab); it is a plain field so this file stays free of the game's types
        /// and the test project can compile it.
        /// </summary>
        public static bool MirrorAffixesEnabled = true;

        // More colons than this in one line: not a game-built "phrase: value" (see MirrorRuntimeAffixes).
        private const int MaxColonsInLine = 8;

        /// <summary>
        /// Puts the pieces the game glues onto a translated phrase where a right-to-left
        /// line has them.
        ///
        /// A translated phrase arrives already in visual order, but the game builds many
        /// lines around it at run time, in reading order for a left-to-right language:
        ///
        ///     "-" + phrase + " x800"       the scenario's starting items
        ///     phrase + ":"                 "Start with:", "Map affected by:"
        ///     phrase + ": " + value        "Movement difficulty: 1", "- Baseliner: 82%"
        ///     phrase + " (" + extra + ")"  "Sheep (69%)"
        ///
        /// The pieces the game adds are plain ASCII, so they land on the wrong end of the
        /// visual string. No ordering algorithm can see this, because the visual phrase is
        /// already ordered and the rest is a separate string. What can be done is to
        /// recognise these shapes and move the pieces to where the Unicode bidirectional
        /// algorithm would have put them for the same line in reading order:
        ///
        ///     "-phrase x800"    ->  "x800 phrase-"       dash at the right edge, amount at the left end
        ///     "phrase:"         ->  ":phrase"            colon at the left end
        ///     "phrase: value"   ->  "value :phrase"      value at the left end, colon beside the phrase
        ///     "phrase (extra)"  ->  "(extra) phrase"     the bracket group at the left end
        ///
        /// Only these shapes are touched, and only when the line really contains Arabic.
        /// The signature that separates them from a phrase the translation already ordered
        /// correctly is where the ASCII sits: the colon here directly follows an Arabic
        /// letter and is followed by a blank or the end, whereas a visual line has its
        /// colon before the letters of the phrase it ends ("value :phrase"); a visual line
        /// never starts with a dash, because its full stop and closing colon are at the
        /// left. So correct text is returned unchanged, and so is the result of this method:
        /// it is stable when applied twice, which matters because the text is measured
        /// again after it has been drawn through the pipeline.
        ///
        /// The pipeline replaces rich-text tags and placeholders by private-use characters
        /// before this runs; tags that open at the start of the line and close at its end
        /// stay where they are, around the whole result.
        ///
        /// <paramref name="line"/> is one line: the pipeline works paragraph by paragraph.
        ///
        /// <paramref name="placeholders"/> is the table behind the private-use markers
        /// (PlaceholderProtector). With it, a phrase or value that carries rich-text tags
        /// is still moved when every tag it opens it also closes: "Cause: Flo cut Ruiz",
        /// where the game colours both names, is such a line. Without it the tags cannot be
        /// told apart, and a line whose phrase or value holds one is left as the game built it.
        /// </summary>
        public static string MirrorRuntimeAffixes(string line, IList<string> placeholders = null)
        {
            if (string.IsNullOrEmpty(line) || line.Length < 3)
                return line;

            int length = line.Length;

            // The game builds a line from a handful of pieces. A line with dozens of colons is a
            // list or prose, not one "phrase: value", and the work below (the value is treated as a
            // line of its own) grows with the number of colons: leave such a line as it is. Moving
            // a colon never changes how many there are, so a second pass decides the same way.
            int colons = 0;
            for (int i = 0; i < length; i++)
            {
                if (line[i] == ':' && ++colons > MaxColonsInLine)
                    return line;
            }

            // Opening tags at the very start, closing tags at the very end: they wrap the result.
            int leadEnd = 0;
            while (leadEnd < length && IsPlaceholder(line[leadEnd]))
                leadEnd++;

            int tailStart = length;
            while (tailStart > leadEnd && IsPlaceholder(line[tailStart - 1]))
                tailStart--;

            if (placeholders != null)
                FitWrappingTags(line, placeholders, ref leadEnd, ref tailStart);

            // A leading list marker: optional blanks (an indent), one marker character, and
            // then a blank or, as in the game's own "-Silver x800", the word itself.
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

            // The game appends the amount of a list entry: "x800". It belongs to the other
            // end of the line, like everything else the game put after the phrase.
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

            // "phrase:" and "phrase: value": the first colon that directly follows an Arabic
            // letter (tags may sit between them) and is followed by a blank or the end.
            // A colon inside a bracket group is not that colon: "head (phrase: value)" is one
            // thing with a colon in it, and splitting the group would put its two brackets at
            // the two ends of the line (see MirrorNestedColon).
            int colon = -1;
            int colonAfter = -1;        // past the colon and the tags that close right behind it
            int colonMultiplier = -1;   // where the "x2" of "phrase x2: value" starts, if the colon follows one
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

                // What the label ends with. An Arabic letter is the plain case. The others are
                // what the game adds to a phrase, or what a phrase can end with: a closing bracket
                // ("phrase (group): value"), a number or a percent ("phrase 5:", "phrase 50%:") and
                // the repeat count ("phrase x2: value"). They count only when the label has Arabic
                // in it. A correctly ordered visual line never has such a colon followed by a blank:
                // its colon stands before the letters it belongs to.
                int multiplier = -1;
                char last = line[before];
                if (!IsArabicScript(last))
                {
                    if ((last != ')' && last != '%' && !char.IsDigit(last)) || !HasArabicScript(line, bodyStart, before))
                        continue;

                    if (char.IsDigit(last))
                        multiplier = MultiplierStart(line, bodyStart, before);   // -1: just a number
                }

                // The colon is followed by a blank or the end. Tags that close right after it
                // ("<color=#ff0>phrase:</color> value") belong to the phrase.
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

            // No colon of the line itself, but one inside a group that closes the line.
            if (colon < 0 && nestedColon >= 0 && marker == '\0' && quantity == null)
            {
                string nested = MirrorNestedColon(line, leadEnd, bodyStart, end, tailStart, nestedOpen, nestedColon, placeholders);
                if (nested != null)
                    return nested;
            }

            string label;          // the part that stays the phrase
            string value = null;   // what the game put after the colon
            bool colonMoved = false;

            if (colon >= 0)
            {
                int valueStart = colonAfter;
                while (valueStart < end && IsBlank(line[valueStart]))
                    valueStart++;

                // The colon itself is not part of the label, but the tags that close behind it are.
                label = line.Substring(bodyStart, colon - bodyStart) + line.Substring(colon + 1, colonAfter - (colon + 1));

                if (valueStart < end)
                {
                    value = line.Substring(valueStart, end - valueStart);

                    // A value or phrase that carries tags of its own can only be moved when the
                    // tags go with it as a whole (every tag opened is closed inside the same
                    // piece). A tag that opens in one piece and closes in the other would end up
                    // out of order: leave such a line as the game built it.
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
                        // What the game put after the colon is itself built in reading order, so it
                        // gets the same treatment: "a: b: 5", "a: phrase (69%)".
                        value = MirrorRuntimeAffixes(value, placeholders);
                    }
                }

                colonMoved = colon >= 0;
            }
            else
            {
                label = line.Substring(bodyStart, end - bodyStart);
            }

            // "phrase x2: value": the count belongs beside the phrase, on its left, like the amount of
            // a list entry ("x2 phrase"). The colon then stands in front of both: "value :x2 phrase".
            string multiplierText = null;
            if (colonMoved && colonMultiplier > bodyStart)
            {
                int cut = colonMultiplier - bodyStart;
                string phrase = label.Substring(0, cut).TrimEnd(' ', ' ', '\t');
                string count = label.Substring(cut);

                // Only when the tags allow the two pieces to change places.
                if (phrase.Length > 0 && CanMoveWithTags(phrase, placeholders) && CanMoveWithTags(count, placeholders))
                {
                    multiplierText = count;
                    label = phrase;
                }
            }

            // "phrase (extra)": a plain bracket group at the end goes to the left of the phrase.
            // With a colon it stays beside the phrase: "phrase (extra): value" -> "value :(extra) phrase".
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

            // Nothing Arabic to put the pieces around ("- Hussein", "- x5"): leave it alone.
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
                result.Append(line, indentStart, indentEnd - indentStart);   // an indent is on the right in a right-to-left line
            }

            result.Append(line, tailStart, length - tailStart);

            return result.ToString();
        }

        /// <summary>
        /// Where the multiply sign of "phrase x2" is, when <paramref name="last"/> is the last digit
        /// of the count and an Arabic phrase comes before the sign; -1 otherwise. The game adds
        /// the repeat count to an event of the faction tab ("- Trader x2: +16") before its colon.
        /// </summary>
        private static int MultiplierStart(string line, int bodyStart, int last)
        {
            if (!char.IsDigit(line[last]))
                return -1;

            int q = last;
            while (q > bodyStart && (char.IsDigit(line[q - 1]) || line[q - 1] == '.' || line[q - 1] == ','))
                q--;

            if (q - 2 < bodyStart || !IsMultiplySign(line[q - 1]) || !IsBlank(line[q - 2]))
                return -1;

            // Arabic somewhere before the count: the phrase may end in a bracket group or a name.
            int p = q - 2;
            while (p >= bodyStart && (IsBlank(line[p]) || IsPlaceholder(line[p])))
                p--;

            if (p < bodyStart || !HasArabicScript(line, bodyStart, p + 1))
                return -1;

            return q - 1;
        }

        /// <summary>
        /// The game puts a colon inside a bracket group when it builds
        /// "head (phrase: value)", for example the inspiration line
        /// "Inspired: Recruitment (expires in: 7.1 days)". The group is one piece and goes
        /// to the left end as a whole, like "phrase (extra)"; inside it the colon is the same
        /// "phrase: value" as anywhere else:
        ///
        ///     "head (phrase: value)"   ->   "(value :phrase) head"
        ///
        /// Returns null when the line is not that shape: the group does not close exactly at
        /// the end of the line, a piece is empty, or a tag would be split. The caller then
        /// leaves the line as the game built it, which is better than splitting a bracket
        /// pair. Applying the result again changes nothing: its colon follows a blank, not
        /// an Arabic letter.
        /// </summary>
        private static string MirrorNestedColon(string line, int leadEnd, int bodyStart, int end, int tailStart,
            int open, int colon, IList<string> placeholders)
        {
            if (open < bodyStart || colon <= open)
                return null;

            // The group that holds the colon must be the last thing on the line.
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

            string head = line.Substring(bodyStart, open - bodyStart).TrimEnd(' ', ' ', '\t');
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

        /// <summary>
        /// The dash of a list entry that has no Arabic letter of its own, in a label that
        /// reads right to left.
        ///
        /// The game lists colonists as "  - " + name, and a name is Latin, so the paragraph
        /// has nothing for the pipeline to work on and was left alone: its dash stayed at the
        /// left of the name while every entry that does hold Arabic has it at the right.
        /// Here the dash (with the blank after it, and the indent in front) goes to the right
        /// end, which is where the bidirectional algorithm puts it when the same line is the
        /// paragraph of a right-to-left label:
        ///
        ///     "  - Ruiz"    ->  "Ruiz -  "
        ///
        /// The direction is the direction of <paramref name="wholeLabel"/>, the text this line
        /// is one paragraph of, so a left-to-right label never changes. Only a marker followed
        /// by a blank counts ("-5 apples" is a number), and a line with Arabic in it is left to
        /// <see cref="MirrorRuntimeAffixes"/>. Applying it twice changes nothing more than once.
        /// </summary>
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

            // Nothing after the dash, or text that belongs to MirrorRuntimeAffixes.
            if (bodyStart >= end || HasArabicScript(line, 0, length))
                return line;

            if (!IsRightToLeft(wholeLabel))
                return line;

            var result = new StringBuilder(length);

            result.Append(line, 0, leadEnd);
            result.Append(line, bodyStart, end - bodyStart);
            result.Append(line, marker + 1, bodyStart - (marker + 1));   // the blank after the dash
            result.Append(line[marker]);
            result.Append(line, leadEnd, marker - leadEnd);              // the indent is on the right now
            result.Append(line, tailStart, length - tailStart);

            return result.ToString();
        }

        // "(69%)" at the end, after a blank: ASCII only, short, not nested.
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

            // Drop the blank before the group from the phrase, keep the group itself.
            return last - open > 1;
        }

        private static bool IsPlaceholder(char c)
        {
            // The private-use range PlaceholderProtector writes its markers in.
            return c >= '\uE000' && c <= '\uE3FF';
        }

        /// <summary>
        /// What a private-use marker stands for, as far as rich text goes: +1 an opening tag,
        /// -1 a closing tag, 0 anything else (not a marker, or an argument such as "{0}", which
        /// is an opaque object that can travel freely).
        /// </summary>
        private static int TagDelta(char c, IList<string> placeholders)
        {
            if (!IsPlaceholder(c))
                return 0;

            int index = c - '';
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

        /// <summary>
        /// True when a piece of a line can be moved on its own: it holds no tags, or (when the
        /// placeholder table is known) every tag it opens it also closes and it closes none that
        /// was opened outside it. Without the table any marker says "no".
        /// </summary>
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

        /// <summary>
        /// The tags at the two ends of a line wrap the whole result only while they pair up with
        /// each other. A closing tag at the end that closes a tag opened inside the line (a
        /// coloured name that comes last: "...Ruiz") is part of the line, and so is an opening tag
        /// at the start that is closed inside it ("Ruiz: ..."). Moving the line's pieces around
        /// the tags that really wrap it is right; moving them around half a pair is not.
        /// </summary>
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

        // The characters a game or a mod puts in front of a list entry.
        private static bool IsListMarker(char c)
        {
            switch (c)
            {
                case '-':
                case '\u2013':   // en dash
                case '\u2014':   // em dash
                case '\u2022':   // bullet
                case '*':
                case '\u00B7':   // middle dot
                case '\u25AA':   // small black square
                case '\u25AB':   // small white square
                case '\u25E6':   // white bullet
                case '\u2023':   // triangular bullet
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsMultiplySign(char c)
        {
            return c == 'x' || c == 'X' || c == '\u00D7';
        }

        /// <summary>A character of the Arabic script, joined or not (the ranges ArabicDetector uses).</summary>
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

        /// <summary>
        /// The direction of a paragraph, without shaping it. Visual text is
        /// right-to-left because that is how the translation laid it out.
        /// </summary>
        public static bool IsRightToLeft(string text)
        {
            switch (Classify(text))
            {
                case TextWorld.Logical:
                    return UnicodeBidi.ParagraphLevel(text) == 1;

                case TextWorld.Visual:
                case TextWorld.Mixed:
                    return true;

                default:
                    return false;
            }
        }
    }
}
