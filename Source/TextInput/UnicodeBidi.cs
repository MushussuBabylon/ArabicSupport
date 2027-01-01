namespace ArabicSupport.TextInput
{
    using System;

    /// <summary>The Unicode Bidirectional Algorithm (UAX #9).</summary>
    public static class UnicodeBidi
    {
        /// <summary>The bidi class of a UTF-16 code unit (BidiData, UAX #9 table 4).</summary>
        public static BidiClass ClassOf(char c)
        {
            return ClassOf(c, BidiClass.ON);
        }

        /// <summary>The bidi class of a UTF-16 code unit, with a choice for private-use characters.</summary>
        public static BidiClass ClassOf(char c, BidiClass privateUseClass)
        {
            int value = c;

            if (value >= 0xE000 && value <= 0xF8FF)
                return privateUseClass;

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

        /// <summary>True for a strong right-to-left letter (Arabic, Hebrew, Syriac, ...).</summary>
        public static bool IsStrongRtl(char c)
        {
            BidiClass type = ClassOf(c);
            return type == BidiClass.R || type == BidiClass.AL;
        }

        /// <summary>Returns the paragraph direction from the first strong character.</summary>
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

        /// <summary>Returns the order in which the characters are drawn.</summary>
        public static int[] VisualOrder(string text, int paragraphLevel, out byte[] levels)
        {
            return VisualOrder(text, paragraphLevel, out levels, BidiClass.ON);
        }

        /// <summary>Returns the order in which the characters are drawn.</summary>
        public static int[] VisualOrder(string text, int paragraphLevel, out byte[] levels, BidiClass privateUseClass)
        {
            return VisualOrder(text, paragraphLevel, out levels, privateUseClass, false);
        }

        /// <summary>Returns the order in which the characters are drawn.</summary>
        public static int[] VisualOrder(string text, int paragraphLevel, out byte[] levels, BidiClass privateUseClass, bool valueAfterColon)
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

            int[] indices = Resolve(text, paragraphLevel, levels, privateUseClass, valueAfterColon);
            Reorder(indices, levels, order);
            return order;
        }

        /// <summary>Returns the text in visual order.</summary>
        public static string Reorder(string text, out int paragraphLevel)
        {
            paragraphLevel = ParagraphLevel(text);
            return Reorder(text, paragraphLevel);
        }

        /// <summary>Returns the text in visual order.</summary>
        public static string Reorder(string text, int paragraphLevel)
        {
            return Reorder(text, paragraphLevel, out _);
        }

        /// <summary>Returns the text in visual order.</summary>
        public static string Reorder(string text, int paragraphLevel, out int[] order)
        {
            return Reorder(text, paragraphLevel, out order, false);
        }

        /// <summary>Returns the text in visual order.</summary>
        public static string Reorder(string text, int paragraphLevel, out int[] order, bool valueAfterColon)
        {
            if (string.IsNullOrEmpty(text))
            {
                order = new int[0];
                return text;
            }

            order = VisualOrder(text, paragraphLevel, out byte[] levels, BidiClass.ON, valueAfterColon);
            var chars = new char[text.Length];

            for (int k = 0; k < order.Length; k++)
            {
                int src = order[k];
                char c = text[src];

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

        /// <summary>Makes a number after "word: " stand on its own.</summary>
        private static void SeparateValues(string text, BidiClass[] types)
        {
            for (int i = 1; i + 2 < text.Length; i++)
            {
                if (text[i] != ':' || !char.IsWhiteSpace(text[i + 1]) || !EndsLatinWord(text, i))
                    continue;

                int number = i + 2;

                while (number < text.Length && char.IsWhiteSpace(text[number]))
                    number++;

                int sign = -1;

                if (number < text.Length && (text[number] == '+' || text[number] == '-' || text[number] == '\u2212'))
                {
                    sign = number;
                    number++;
                }

                if (number >= text.Length || text[number] < '0' || text[number] > '9')
                    continue;

                types[i + 1] = BidiClass.R;

                if (sign >= 0)
                    types[sign] = BidiClass.L;
            }
        }

        /// <summary>True when a Latin word ends before the colon.</summary>
        private static bool EndsLatinWord(string text, int colon)
        {
            for (int j = colon - 1; j >= 0 && !char.IsWhiteSpace(text[j]); j--)
            {
                char c = text[j];

                if (char.IsLetter(c) && ClassOf(c) == BidiClass.L)
                    return true;
            }

            return false;
        }

        private static int[] Resolve(string text, int paragraphLevel, byte[] levels, BidiClass privateUseClass, bool valueAfterColon)
        {
            int n = text.Length;
            var types = new BidiClass[n];
            var original = new BidiClass[n];
            var active = new int[n];
            int m = 0;

            for (int i = 0; i < n; i++)
            {
                BidiClass type = ClassOf(text[i], privateUseClass);

                if (type == BidiClass.BN)
                    type = BidiClass.ON;

                types[i] = type;
                original[i] = type;
                active[m++] = i;
            }

            if (m == 0)
                return Array.Empty<int>();

            AttachNumberSigns(text, types);

            if (valueAfterColon && paragraphLevel == 1)
                SeparateValues(text, types);

            BidiClass sos = paragraphLevel == 1 ? BidiClass.R : BidiClass.L;
            BidiClass eos = sos;

            ResolveWeakTypes(types, active, m, sos);
            ResolveBrackets(text, types, original, active, m, paragraphLevel, sos);
            ResolveNeutrals(types, active, m, paragraphLevel, sos, eos);
            ResolveImplicitLevels(types, active, m, paragraphLevel, levels);
            ResolveWhitespaceLevels(types, active, m, paragraphLevel, levels);

            return active;
        }

        /// <summary>
        /// A "+", "-" or U+2212 directly before a digit, at the start of a
        /// line or after a space or ( [ { : =, belongs to the number and
        /// takes the digit's type, so "-15" after Arabic text is drawn as
        /// "-15", not "15-". A sign between digits, as in "5-10", or after a
        /// letter, as in "AK-47", is left alone.
        /// </summary>
        private static void AttachNumberSigns(string text, BidiClass[] types)
        {
            for (int i = 0; i + 1 < text.Length; i++)
            {
                char c = text[i];

                if (c != '+' && c != '-' && c != '\u2212')
                    continue;

                if (types[i + 1] != BidiClass.EN && types[i + 1] != BidiClass.AN)
                    continue;

                if (i > 0)
                {
                    char before = text[i - 1];

                    if (before != ' ' && before != '\t' && before != '\n' &&
                        before != '(' && before != '[' && before != '{' &&
                        before != ':' && before != '=')
                        continue;
                }

                types[i] = types[i + 1];
            }
        }

        /// <summary>Bidi rules W1-W7.</summary>
        private static void ResolveWeakTypes(BidiClass[] types, int[] active, int m, BidiClass sos)
        {
            for (int k = 0; k < m; k++)
            {
                int i = active[k];
                if (types[i] != BidiClass.NSM)
                    continue;

                types[i] = k == 0 ? sos : types[active[k - 1]];
            }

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

            for (int k = 0; k < m; k++)
            {
                int i = active[k];
                if (types[i] == BidiClass.AL)
                    types[i] = BidiClass.R;
            }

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

            for (int k = 0; k < m; k++)
            {
                int i = active[k];
                BidiClass type = types[i];

                if (type == BidiClass.ES || type == BidiClass.ET || type == BidiClass.CS)
                    types[i] = BidiClass.ON;
            }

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

        /// <summary>N0: brackets take the direction of the text they enclose.</summary>
        private static void ResolveBrackets(
            string text,
            BidiClass[] types,
            BidiClass[] original,
            int[] active,
            int m,
            int paragraphLevel,
            BidiClass sos)
        {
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

                    depth = s;
                    break;
                }
            }

            if (pairs == 0)
                return;

            SortPairs(openings, closings, pairs);

            BidiClass embedding = paragraphLevel == 1 ? BidiClass.R : BidiClass.L;
            BidiClass opposite = embedding == BidiClass.R ? BidiClass.L : BidiClass.R;

            for (int p = 0; p < pairs; p++)
            {
                int open = openings[p];
                int close = closings[p];
                int openIndex = active[open];
                int closeIndex = active[close];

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
                    continue;
                }

                SetWithMarks(types, original, active, m, open, resolved);
                SetWithMarks(types, original, active, m, close, resolved);
            }
        }

        /// <summary>Sets a bracket and any combining marks that directly follow it (N0).</summary>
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

        /// <summary>Bidi rules N1 and N2.</summary>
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

        /// <summary>Bidi rules I1 and I2.</summary>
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

        /// <summary>Gives spaces and separators the paragraph direction.</summary>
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

        /// <summary>Returns the text in visual order.</summary>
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
                return;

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
