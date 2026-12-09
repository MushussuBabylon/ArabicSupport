using System;

namespace ArabicSupport.TextInput
{
    /// <summary>
    /// The Unicode Bidirectional Algorithm (UAX #9), for text that Unity's
    /// legacy IMGUI renderer would otherwise draw in logical order.
    ///
    /// Scope: everything except the explicit directional formatting characters
    /// (LRE, RLE, LRO, RLO, PDF, and the isolates LRI, RLI, FSI, PDI). Those
    /// are zero-width controls; the generated class table maps them to BN, so
    /// they are ignored rather than obeyed. Game text does not contain them,
    /// and ignoring them is what every plain "bidi for UI text" layer does.
    ///
    /// What is implemented, in rule order:
    ///   P2/P3  paragraph direction from the first strong character
    ///   W1-W7  weak types (marks, numbers, separators, terminators)
    ///   N0     paired brackets, including the mirroring they imply
    ///   N1/N2  neutral runs (spaces, punctuation) take a neighbour's direction
    ///   I1/I2  implicit levels from the resolved types
    ///   L1     trailing whitespace returns to the paragraph direction
    ///   L2     reordering to visual order
    ///   L4     mirrored glyphs at odd levels
    ///
    /// The character classes, bracket pairs and mirror pairs are generated
    /// from the Unicode Character Database by ucd/generate.py (BidiData.cs).
    /// </summary>
    public static class UnicodeBidi
    {
        /// <summary>The bidi class of a UTF-16 code unit (BidiData, UAX #9 table 4).</summary>
        public static BidiClass ClassOf(char c)
        {
            int value = c;

            // Private-use characters stand in for something that is not text:
            // the placeholders and rich-text tags the pipeline protects, and
            // the pre-placed harakat of the mod's fonts. They have no
            // direction of their own, so they are neutrals; treating them as
            // Latin would cut an Arabic run in two around every tag.
            if (value >= 0xE000 && value <= 0xF8FF)
                return BidiClass.ON;

            int low = 0;
            int high = BidiData.ClassRangeCount - 1;

            while (low <= high)
            {
                int mid = (low + high) >> 1;
                int i = mid * 3;

                if (value < BidiData.ClassStart[i])
                    high = mid - 1;
                else if (value > BidiData.ClassStart[i + 1])
                    low = mid + 1;
                else
                    return (BidiClass)BidiData.ClassStart[i + 2];
            }

            return BidiClass.L;
        }

        /// <summary>A strong right-to-left letter (Arabic, Hebrew, Syriac...).</summary>
        public static bool IsStrongRtl(char c)
        {
            BidiClass type = ClassOf(c);
            return type == BidiClass.R || type == BidiClass.AL;
        }

        /// <summary>
        /// P2/P3: the paragraph direction, from the first strong character.
        /// 1 = right-to-left, 0 = left-to-right. Text with no strong character
        /// at all (digits, punctuation, an empty string) takes
        /// <paramref name="defaultLevel"/>.
        /// </summary>
        public static int ParagraphLevel(string text, int defaultLevel = 0)
        {
            if (string.IsNullOrEmpty(text))
                return defaultLevel;

            for (int i = 0; i < text.Length; i++)
            {
                BidiClass type = ClassOf(text[i]);

                if (type == BidiClass.L)
                    return 0;

                if (type == BidiClass.R || type == BidiClass.AL)
                    return 1;
            }

            return defaultLevel;
        }

        /// <summary>
        /// The visual order of <paramref name="text"/>, read left to right in
        /// the order a left-to-right renderer draws it.
        ///
        /// order[k] is the index in <paramref name="text"/> of the character
        /// drawn at position k. <paramref name="levels"/> holds the resolved
        /// embedding level of every input character (1 = right-to-left run,
        /// 2 = left-to-right run inside a right-to-left paragraph, and so on).
        /// </summary>
        public static int[] VisualOrder(string text, int paragraphLevel, out byte[] levels)
        {
            int n = text?.Length ?? 0;
            levels = new byte[n];
            var order = new int[n];

            for (int i = 0; i < n; i++)
            {
                order[i] = i;
                levels[i] = (byte)paragraphLevel;
            }

            if (n == 0)
                return order;

            int[] indices = Resolve(text, paragraphLevel, levels);
            Reorder(indices, levels, order);
            return order;
        }

        /// <summary>
        /// Reorders <paramref name="text"/> for a left-to-right renderer and
        /// mirrors the glyphs that must be mirrored. The paragraph direction is
        /// detected from the text (P2/P3).
        /// </summary>
        public static string Reorder(string text, out int paragraphLevel)
        {
            paragraphLevel = ParagraphLevel(text);
            return Reorder(text, paragraphLevel);
        }

        /// <summary>Same as <see cref="Reorder(string, out int)"/> with a known paragraph direction.</summary>
        public static string Reorder(string text, int paragraphLevel)
        {
            if (string.IsNullOrEmpty(text))
                return text;

            int[] order = VisualOrder(text, paragraphLevel, out byte[] levels);
            var chars = new char[text.Length];

            for (int k = 0; k < order.Length; k++)
            {
                int src = order[k];
                char c = text[src];

                // L4: at an odd level the glyph is drawn mirrored.
                if ((levels[src] & 1) != 0)
                    c = Mirror(c);

                chars[k] = c;
            }

            return new string(chars);
        }

        /// <summary>The mirrored glyph for a character, or the character itself (L4).</summary>
        public static char Mirror(char c)
        {
            int value = c;
            int low = 0;
            int high = BidiData.MirrorPairCount - 1;

            while (low <= high)
            {
                int mid = (low + high) >> 1;
                int i = mid * 2;

                if (value < BidiData.MirrorPairs[i])
                    high = mid - 1;
                else if (value > BidiData.MirrorPairs[i])
                    low = mid + 1;
                else
                    return (char)BidiData.MirrorPairs[i + 1];
            }

            return c;
        }

        // ------------------------------------------------------------------
        //  The algorithm itself
        // ------------------------------------------------------------------

        /// <summary>
        /// Runs the rules that decide a level for every character, and returns
        /// the indices of the characters that take part in reordering (BN is
        /// removed, X9). <paramref name="levels"/> receives the resolved
        /// levels of all characters.
        /// </summary>
        private static int[] Resolve(string text, int paragraphLevel, byte[] levels)
        {
            int n = text.Length;
            var types = new BidiClass[n];
            var original = new BidiClass[n];
            var active = new int[n];
            int m = 0;

            for (int i = 0; i < n; i++)
            {
                BidiClass type = ClassOf(text[i]);

                // X9 removes BN characters from the algorithm. They are
                // zero-width, so treating them as neutrals keeps them in place
                // next to the text they belong to without changing the layout.
                if (type == BidiClass.BN)
                    type = BidiClass.ON;

                types[i] = type;
                original[i] = type;
                active[m++] = i;
            }

            if (m == 0)
                return Array.Empty<int>();


            BidiClass sos = paragraphLevel == 1 ? BidiClass.R : BidiClass.L;
            BidiClass eos = sos;

            ResolveWeakTypes(types, active, m, sos);
            ResolveBrackets(text, types, original, active, m, paragraphLevel, sos);
            ResolveNeutrals(types, active, m, paragraphLevel, sos, eos);
            ResolveImplicitLevels(types, active, m, paragraphLevel, levels);
            ResolveWhitespaceLevels(types, active, m, paragraphLevel, levels);

            return active;
        }

        // W1-W7.
        private static void ResolveWeakTypes(BidiClass[] types, int[] active, int m, BidiClass sos)
        {
            // W1: a combining mark takes the type of the character before it.
            for (int k = 0; k < m; k++)
            {
                int i = active[k];
                if (types[i] != BidiClass.NSM)
                    continue;

                types[i] = k == 0 ? sos : types[active[k - 1]];
            }

            // W2: a number after an Arabic letter is an Arabic number.
            BidiClass lastStrong = sos;
            for (int k = 0; k < m; k++)
            {
                int i = active[k];
                BidiClass type = types[i];

                if (type == BidiClass.L || type == BidiClass.R || type == BidiClass.AL)
                    lastStrong = type;
                else if (type == BidiClass.EN && lastStrong == BidiClass.AL)
                    types[i] = BidiClass.AN;
            }

            // W3: Arabic letters act as ordinary right-to-left letters from here on.
            for (int k = 0; k < m; k++)
            {
                int i = active[k];
                if (types[i] == BidiClass.AL)
                    types[i] = BidiClass.R;
            }

            // W4/W5/W6 need neighbours, so work on the active sequence.
            for (int k = 0; k < m; k++)
            {
                int i = active[k];
                BidiClass type = types[i];

                if (type == BidiClass.ES || type == BidiClass.CS)
                {
                    BidiClass before = k > 0 ? types[active[k - 1]] : sos;
                    BidiClass after = k + 1 < m ? types[active[k + 1]] : sos;

                    if (before == BidiClass.EN && after == BidiClass.EN)
                        types[i] = BidiClass.EN;
                    else if (type == BidiClass.CS && before == BidiClass.AN && after == BidiClass.AN)
                        types[i] = BidiClass.AN;
                }
            }

            // W5: a run of terminators next to a number belongs to the number.
            for (int k = 0; k < m;)
            {
                if (types[active[k]] != BidiClass.ET)
                {
                    k++;
                    continue;
                }

                int start = k;
                while (k < m && types[active[k]] == BidiClass.ET)
                    k++;

                bool nextToNumber =
                    (start > 0 && types[active[start - 1]] == BidiClass.EN) ||
                    (k < m && types[active[k]] == BidiClass.EN);

                if (nextToNumber)
                    for (int j = start; j < k; j++)
                        types[active[j]] = BidiClass.EN;
            }

            // W6: separators and terminators that are still left are neutrals.
            for (int k = 0; k < m; k++)
            {
                int i = active[k];
                BidiClass type = types[i];

                if (type == BidiClass.ES || type == BidiClass.ET || type == BidiClass.CS)
                    types[i] = BidiClass.ON;
            }

            // W7: a number after Latin text belongs to the Latin text.
            lastStrong = sos;
            for (int k = 0; k < m; k++)
            {
                int i = active[k];
                BidiClass type = types[i];

                if (type == BidiClass.L || type == BidiClass.R)
                    lastStrong = type;
                else if (type == BidiClass.EN && lastStrong == BidiClass.L)
                    types[i] = BidiClass.L;
            }
        }

        // N0: brackets take the direction of the text they enclose.
        private static void ResolveBrackets(
            string text,
            BidiClass[] types,
            BidiClass[] original,
            int[] active,
            int m,
            int paragraphLevel,
            BidiClass sos)
        {
            // BD16: pair the brackets with a stack, at most 63 deep.
            const int MaxDepth = 63;
            var stack = new int[MaxDepth];
            var openings = new int[m / 2 + 1];
            var closings = new int[m / 2 + 1];
            int pairs = 0;
            int depth = 0;

            for (int k = 0; k < m; k++)
            {
                int i = active[k];
                if (types[i] != BidiClass.ON)
                    continue;

                if (!TryGetBracket(text[i], out char partner, out bool isOpen))
                    continue;

                if (isOpen)
                {
                    if (depth < MaxDepth)
                        stack[depth++] = k;
                    continue;
                }

                for (int s = depth - 1; s >= 0; s--)
                {
                    if (text[active[stack[s]]] != partner)
                        continue;

                    if (pairs < openings.Length)
                    {
                        openings[pairs] = stack[s];
                        closings[pairs] = k;
                        pairs++;
                    }

                    depth = s;      // the match and everything inside it are closed
                    break;
                }
            }

            if (pairs == 0)
                return;

            // Process outer pairs first, in opening order (BD16 order).
            SortPairs(openings, closings, pairs);

            BidiClass embedding = paragraphLevel == 1 ? BidiClass.R : BidiClass.L;
            BidiClass opposite = embedding == BidiClass.R ? BidiClass.L : BidiClass.R;

            for (int p = 0; p < pairs; p++)
            {
                int open = openings[p];
                int close = closings[p];
                int openIndex = active[open];
                int closeIndex = active[close];

                // A bracket already set by another pair is left alone.
                if (types[openIndex] != BidiClass.ON && types[closeIndex] != BidiClass.ON)
                    continue;

                bool embeddingInside = false;
                bool oppositeInside = false;

                for (int k = open + 1; k < close; k++)
                {
                    BidiClass direction = StrongDirection(types[active[k]]);

                    if (direction == embedding)
                        embeddingInside = true;
                    else if (direction == opposite)
                        oppositeInside = true;
                }

                BidiClass resolved;

                if (embeddingInside)
                {
                    resolved = embedding;
                }
                else if (oppositeInside)
                {
                    BidiClass preceding = PrecedingStrong(types, active, open, sos);
                    resolved = preceding == opposite ? opposite : embedding;
                }
                else
                {
                    continue;       // no strong text inside: N1/N2 decide, with the rest
                }

                SetWithMarks(types, original, active, m, open, resolved);
                SetWithMarks(types, original, active, m, close, resolved);
            }
        }

        // Sets a bracket and any combining marks that directly follow it (N0).
        private static void SetWithMarks(
            BidiClass[] types,
            BidiClass[] original,
            int[] active,
            int m,
            int position,
            BidiClass value)
        {
            types[active[position]] = value;

            for (int k = position + 1; k < m && original[active[k]] == BidiClass.NSM; k++)
                types[active[k]] = value;
        }

        private static BidiClass PrecedingStrong(BidiClass[] types, int[] active, int before, BidiClass sos)
        {
            for (int k = before - 1; k >= 0; k--)
            {
                BidiClass direction = StrongDirection(types[active[k]]);
                if (direction != BidiClass.ON)
                    return direction;
            }

            return sos;
        }

        private static BidiClass StrongDirection(BidiClass type)
        {
            if (type == BidiClass.L)
                return BidiClass.L;

            if (type == BidiClass.R || type == BidiClass.EN || type == BidiClass.AN)
                return BidiClass.R;

            return BidiClass.ON;
        }

        private static bool TryGetBracket(char c, out char partner, out bool isOpen)
        {
            int value = c;
            int low = 0;
            int high = BidiData.BracketPairCount - 1;

            while (low <= high)
            {
                int mid = (low + high) >> 1;
                int i = mid * 3;

                if (value < BidiData.BracketPairs[i])
                {
                    high = mid - 1;
                }
                else if (value > BidiData.BracketPairs[i])
                {
                    low = mid + 1;
                }
                else
                {
                    partner = (char)BidiData.BracketPairs[i + 1];
                    isOpen = BidiData.BracketPairs[i + 2] == 1;
                    return true;
                }
            }

            partner = c;
            isOpen = false;
            return false;
        }

        private static void SortPairs(int[] openings, int[] closings, int count)
        {
            // Insertion sort: bracket pairs in one label are few, and this
            // keeps the method allocation-free.
            for (int i = 1; i < count; i++)
            {
                int open = openings[i];
                int close = closings[i];
                int j = i - 1;

                while (j >= 0 && openings[j] > open)
                {
                    openings[j + 1] = openings[j];
                    closings[j + 1] = closings[j];
                    j--;
                }

                openings[j + 1] = open;
                closings[j + 1] = close;
            }
        }

        // N1/N2.
        private static void ResolveNeutrals(
            BidiClass[] types,
            int[] active,
            int m,
            int paragraphLevel,
            BidiClass sos,
            BidiClass eos)
        {
            BidiClass embedding = paragraphLevel == 1 ? BidiClass.R : BidiClass.L;

            for (int k = 0; k < m;)
            {
                if (!IsNeutral(types[active[k]]))
                {
                    k++;
                    continue;
                }

                int start = k;
                while (k < m && IsNeutral(types[active[k]]))
                    k++;

                BidiClass before = start == 0 ? sos : StrongDirection(types[active[start - 1]]);
                BidiClass after = k >= m ? eos : StrongDirection(types[active[k]]);

                if (before == BidiClass.ON)
                    before = embedding;
                if (after == BidiClass.ON)
                    after = embedding;

                BidiClass resolved = before == after ? before : embedding;

                for (int j = start; j < k; j++)
                    types[active[j]] = resolved;
            }
        }

        private static bool IsNeutral(BidiClass type)
        {
            return type == BidiClass.B || type == BidiClass.S ||
                   type == BidiClass.WS || type == BidiClass.ON;
        }

        // I1/I2.
        private static void ResolveImplicitLevels(
            BidiClass[] types,
            int[] active,
            int m,
            int paragraphLevel,
            byte[] levels)
        {
            for (int k = 0; k < m; k++)
            {
                int i = active[k];
                BidiClass type = types[i];
                int level = paragraphLevel;

                if ((level & 1) == 0)
                {
                    if (type == BidiClass.R)
                        level += 1;
                    else if (type == BidiClass.AN || type == BidiClass.EN)
                        level += 2;
                }
                else
                {
                    if (type == BidiClass.L || type == BidiClass.AN || type == BidiClass.EN)
                        level += 1;
                }

                levels[i] = (byte)level;
            }
        }

        // L1: separators and the whitespace around them take the paragraph level,
        // and so does trailing whitespace at the end of the line.
        private static void ResolveWhitespaceLevels(
            BidiClass[] types,
            int[] active,
            int m,
            int paragraphLevel,
            byte[] levels)
        {
            int runStart = 0;

            for (int k = 0; k < m; k++)
            {
                int i = active[k];
                BidiClass type = types[i];

                if (type == BidiClass.B || type == BidiClass.S)
                {
                    for (int j = runStart; j <= k; j++)
                        levels[active[j]] = (byte)paragraphLevel;

                    runStart = k + 1;
                    continue;
                }

                if (type != BidiClass.WS)
                    runStart = k + 1;
            }

            for (int k = runStart; k < m; k++)
            {
                if (types[active[k]] == BidiClass.WS)
                    levels[active[k]] = (byte)paragraphLevel;
            }
        }

        // L2: reverse runs from the highest level down to the lowest odd level.
        private static void Reorder(int[] active, byte[] levels, int[] order)
        {
            int m = active.Length;
            int highest = 0;
            int lowestOdd = byte.MaxValue;

            for (int k = 0; k < m; k++)
            {
                int level = levels[active[k]];

                if (level > highest)
                    highest = level;

                if ((level & 1) != 0 && level < lowestOdd)
                    lowestOdd = level;
            }

            if (lowestOdd > highest)
                return;         // no right-to-left run: the text is already in order

            var sequence = new int[m];
            Array.Copy(active, sequence, m);

            for (int level = highest; level >= lowestOdd; level--)
            {
                for (int k = 0; k < m;)
                {
                    if (levels[sequence[k]] < level)
                    {
                        k++;
                        continue;
                    }

                    int start = k;
                    while (k < m && levels[sequence[k]] >= level)
                        k++;

                    Array.Reverse(sequence, start, k - start);
                }
            }

            Array.Copy(sequence, order, m);
        }
    }
}
