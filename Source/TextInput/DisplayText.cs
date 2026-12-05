using System;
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
        public static string Normalize(string text, out bool rightToLeft)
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
                    return MirrorAffixesEnabled ? MirrorRuntimeAffixes(text) : text;

                case TextWorld.Mixed:
                {
                    // Keep the layout, join whatever arrived as base letters.
                    rightToLeft = true;
                    string joined = ArabicShaper.Shape(text, out _);
                    return MirrorAffixesEnabled ? MirrorRuntimeAffixes(joined) : joined;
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

        /// <summary>
        /// Puts a list dash and a closing colon where a right-to-left line has them.
        ///
        /// A translated phrase arrives already in visual order, but the game builds many
        /// lines around it at run time, in reading order for a left-to-right language:
        ///
        ///     "- " + phrase + " x800"      the scenario's starting items
        ///     phrase + ":"                 "Start with:", "Map affected by:"
        ///
        /// The pieces the game adds are plain ASCII, so they land on the wrong end of the
        /// visual string: the dash at the left edge of a line that is read from the right,
        /// the colon at the right end of a phrase that ends on its left. No ordering
        /// algorithm can see this, because the visual phrase is already ordered and the
        /// dash is a separate string. What can be done is to recognise the two shapes and
        /// move the pieces to where the Unicode bidirectional algorithm would have put
        /// them for the same line in reading order:
        ///
        ///     "- phrase x800"  ->  "x800 phrase -"      (dash at the right edge)
        ///     "phrase:"        ->  ":phrase"            (colon at the left end)
        ///
        /// Only these shapes are touched, and only when the line really contains Arabic:
        /// a dash that is followed by a blank and leads the line, a quantity such as x800
        /// after it, and a colon that directly follows an Arabic letter at the very end.
        /// A phrase the translation itself ordered correctly never has either at those
        /// ends (its full stop and its closing colon are already at the left), so it is
        /// returned unchanged, and so is the result of this method: it is stable when it
        /// is applied twice, which matters because the text is measured again after it
        /// has been drawn through the pipeline.
        ///
        /// <paramref name="line"/> is one line: the pipeline works paragraph by paragraph.
        /// </summary>
        public static string MirrorRuntimeAffixes(string line)
        {
            if (string.IsNullOrEmpty(line) || line.Length < 3)
                return line;

            int length = line.Length;

            // A leading list marker: optional blanks (an indent), one marker character, a blank.
            int pos = 0;
            while (pos < length && IsBlank(line[pos]))
                pos++;

            int indentLength = pos;
            char marker = '\0';

            if (pos + 1 < length && IsListMarker(line[pos]) && IsBlank(line[pos + 1]))
            {
                marker = line[pos];
                pos++;
                while (pos < length && IsBlank(line[pos]))
                    pos++;
            }
            else
            {
                pos = 0;
                indentLength = 0;
            }

            int bodyStart = pos;

            // A closing colon: the very last character, directly after an Arabic letter.
            int end = length;
            while (end > bodyStart && IsBlank(line[end - 1]))
                end--;

            bool colon = false;
            if (end - 2 >= bodyStart && line[end - 1] == ':' && IsArabicScript(line[end - 2]))
            {
                colon = true;
                end--;
            }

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

            if (marker == '\0' && !colon)
                return line;

            // Nothing Arabic to put the pieces around ("- Hussein", "- x5"): leave it alone.
            if (!HasArabicScript(line, bodyStart, end))
                return line;

            var result = new StringBuilder(length);

            if (colon)
                result.Append(':');

            if (quantity != null)
                result.Append(quantity).Append(' ');

            result.Append(line, bodyStart, end - bodyStart);

            if (marker != '\0')
            {
                result.Append(' ').Append(marker);
                result.Append(line, 0, indentLength);   // an indent is on the right in a right-to-left line
            }

            return result.ToString();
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
