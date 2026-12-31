namespace ArabicSupport.TextInput
{
    using System;
    using System.Text;
    using ArabicSupport.Core;
    using ArabicSupport.Utils;

    /// <summary>The form in which a text field holds Arabic.</summary>
    public static class FieldText
    {
        /// <summary>True when the text holds Arabic in reading order.</summary>
        public static bool IsReadingOrder(string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;

            TextWorld world = DisplayText.Classify(text);

            if (world == TextWorld.Logical)
                return true;

            return world == TextWorld.Mixed && DisplayText.Classify(DisplayText.ToReadingOrder(text)) == TextWorld.Logical;
        }

        /// <summary>Converts reading-order Arabic into the form a text field holds.</summary>
        public static bool TryConvert(string text, out string visual, out int caret)
        {
            visual = text;
            caret = 0;

            if (!IsReadingOrder(text))
                return false;

            string reading = DisplayText.ToReadingOrder(text);

            if (reading.IndexOf('\n') < 0)
            {
                if (!TryConvertLine(reading, out string single, out int singleCaret))
                    return false;

                visual = single;
                caret = singleCaret;
                return visual != text;
            }

            string[] lines = reading.Split('\n');
            var result = new StringBuilder(reading.Length);

            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0)
                    result.Append('\n');

                string line = lines[i];

                if (DisplayText.Classify(line) != TextWorld.Logical)
                {
                    result.Append(line);
                    continue;
                }

                if (!TryConvertLine(line, out string converted, out _))
                {
                    visual = text;
                    return false;
                }

                result.Append(converted);
            }

            visual = result.ToString();
            caret = visual.Length;
            return visual != text;
        }

        /// <summary>True when the text holds joined Arabic forms, as a field holds them.</summary>
        public static bool HasJoinedArabic(string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;

            for (int i = 0; i < text.Length; i++)
            {
                if (DisplayText.IsPresentationForm(text[i]) && !ArabicShaper.IsWholeWordLigature(text[i]))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// The text to put on the clipboard for a selection copied out of a field.
        /// A field holds drawn text; the clipboard holds normal text, so joined
        /// Arabic is turned back into reading order. Anything else is left alone.
        /// </summary>
        public static string ToClipboardText(string fieldText)
        {
            return HasJoinedArabic(fieldText) ? ArabicText.ToLogical(fieldText) : fieldText;
        }

        /// <summary>
        /// The text to put on the clipboard for a paste into a field, so the game
        /// inserts drawn text instead of normal text that re-shaping would reverse.
        /// Carriage returns are dropped, and the normal text is trimmed to the room
        /// left in the field before it is drawn, so a length limit cuts the end of
        /// the pasted text rather than its start. False when there is no Arabic to
        /// prepare, and the clipboard should be left as it is.
        /// </summary>
        public static bool TryPreparePaste(string clipboard, int room, out string visual)
        {
            visual = clipboard;

            if (string.IsNullOrEmpty(clipboard) || !ArabicDetector.ContainsArabic(clipboard))
                return false;

            string normal = clipboard.Replace("\r", string.Empty);

            if (room < 0)
                room = 0;

            if (normal.Length > room)
            {
                int cut = room;

                // Do not leave half of a surrogate pair at the cut.
                if (cut > 0 && char.IsHighSurrogate(normal[cut - 1]))
                    cut--;

                normal = normal.Substring(0, cut);
            }

            if (normal.Length == 0)
            {
                visual = string.Empty;
                return true;
            }

            // Text that is already drawn (copied from a field before this fix, say)
            // is pasted as it stands; drawing it again would reverse it.
            if (HasJoinedArabic(normal) && DisplayText.Classify(normal) == TextWorld.Visual)
            {
                visual = normal;
                return true;
            }

            if (TryConvert(normal, out string converted, out _))
            {
                visual = converted;
                return true;
            }

            visual = ArabicText.ToVisual(normal, out _);
            return true;
        }

        /// <summary>
        /// The field after pasting normal text at the selection, and where the caret
        /// lands so a typed letter continues after the pasted text. The paste is
        /// worked out in reading order and drawn again, because inserting drawn text
        /// at the visual caret and re-shaping the line puts the pasted text in the
        /// wrong place when it starts or ends with English, a number, or a new line.
        /// </summary>
        public static bool TryPaste(string field, int selectionStart, int selectionLength,
            string clipboard, int maxLength, out string result, out int caret)
        {
            return TryPaste(field, selectionStart, selectionLength, clipboard, maxLength,
                out result, out caret, out _, out _);
        }

        /// <summary>
        /// As above, and the reading-order text and where the caret stands in
        /// it. The drawn caret alone is ambiguous where Arabic meets English
        /// or numbers, and the drawn text does not always say which reading
        /// order it came from, so the patch remembers both after an edit and
        /// a following Backspace deletes the character before the caret.
        /// </summary>
        public static bool TryPaste(string field, int selectionStart, int selectionLength,
            string clipboard, int maxLength, out string result, out int caret,
            out string logicalText, out int logicalCaret)
        {
            result = field;
            caret = selectionStart;
            logicalText = null;
            logicalCaret = -1;

            if (clipboard == null)
                return false;

            field = field ?? string.Empty;
            selectionStart = Math.Max(0, Math.Min(selectionStart, field.Length));
            selectionLength = Math.Max(0, Math.Min(selectionLength, field.Length - selectionStart));

            string paste = clipboard.Replace("\r", string.Empty);

            if (HasJoinedArabic(paste) && DisplayText.Classify(paste) == TextWorld.Visual)
                paste = ToLogicalLines(paste);

            int room = maxLength > 0
                ? Math.Max(0, maxLength - (field.Length - selectionLength))
                : int.MaxValue;

            if (paste.Length > room)
            {
                int cut = room;

                if (cut > 0 && char.IsHighSurrogate(paste[cut - 1]))
                    cut--;

                paste = paste.Substring(0, cut);
            }

            string logicalField = ToLogicalLines(field, out int[] visualToLogical, out bool[] lineRightToLeft,
                out int[] visualLineStarts, out int[] logicalLineStarts);

            int logicalStart;
            int logicalEnd;

            if (selectionLength == 0)
            {
                logicalStart = VisualToLogical(field, selectionStart, paste, visualToLogical, lineRightToLeft,
                    visualLineStarts, logicalLineStarts, logicalField);
                logicalEnd = logicalStart;
            }
            else
            {
                logicalStart = int.MaxValue;
                logicalEnd = int.MinValue;
                int selectedLetters = 0;

                for (int i = selectionStart; i < selectionStart + selectionLength; i++)
                {
                    int logical = visualToLogical[i];

                    // A lam-alef shape is two letters, and the map holds the second.
                    int first = field[i] >= '\uFEF5' && field[i] <= '\uFEFC' ? logical - 1 : logical;
                    logicalStart = Math.Min(logicalStart, first);
                    logicalEnd = Math.Max(logicalEnd, logical + 1);
                    selectedLetters += logical + 1 - first;
                }

                // A selection across a change of direction holds letters that are
                // not neighbours in reading order. Deleting the whole span between
                // them would delete text that was not highlighted, so the drawn
                // text is replaced where it stands and the line is re-shaped.
                if (logicalEnd - logicalStart != selectedLetters)
                {
                    string visual;

                    if (!TryPreparePaste(clipboard, room, out visual))
                        visual = ArabicText.ToVisual(paste, out _);

                    string replaced = field.Remove(selectionStart, selectionLength)
                        .Insert(selectionStart, visual);

                    if (ArabicText.TryRenormalize(field, replaced, selectionStart, false,
                            out string reshaped, out int reshapedCaret))
                    {
                        result = reshaped;
                        caret = reshapedCaret;
                    }
                    else
                    {
                        result = replaced;
                        caret = selectionStart + visual.Length;
                    }

                    logicalText = ToLogicalLines(result);
                    logicalCaret = LogicalBoundaryAtDrawnCaret(result, caret, paste);
                    return true;
                }
            }

            string newLogical = logicalField.Remove(logicalStart, logicalEnd - logicalStart)
                .Insert(logicalStart, paste);
            logicalText = newLogical;
            logicalCaret = logicalStart + paste.Length;

            result = ToVisualLines(newLogical, out int[][] lineMaps, out int[] newVisualLineStarts,
                out int[] newVisualLineLengths, out int[] newLogicalLineStarts, out bool[] newLineRightToLeft);
            caret = PasteCaret(result, newLogical, logicalStart, logicalCaret, lineMaps, newVisualLineStarts,
                newVisualLineLengths, newLogicalLineStarts, newLineRightToLeft);
            return true;
        }

        /// <summary>
        /// The field after deleting the reading-order character before the
        /// remembered reading-order caret, and where both carets stand then.
        /// Backspace guessed from the drawn caret deletes the wrong letter
        /// where Arabic meets English or numbers: typing "x" in the middle of
        /// سلام and pressing Backspace deleted an Arabic letter and left the
        /// x, and typing ع after A in "AK-47" deleted the 7.
        /// </summary>
        public static bool TryDeleteBeforeLogicalCaret(string field, string logicalField, int logicalCaret,
            out string result, out int caret, out string newLogicalText, out int newLogicalCaret)
        {
            result = field;
            caret = 0;
            newLogicalText = logicalField;
            newLogicalCaret = logicalCaret;

            if (string.IsNullOrEmpty(field) || string.IsNullOrEmpty(logicalField) || logicalCaret <= 0)
                return false;

            if (logicalCaret > logicalField.Length)
                return false;

            int deleteStart = logicalCaret - 1;

            // A surrogate pair is one character.
            if (deleteStart > 0 && char.IsLowSurrogate(logicalField[deleteStart]) &&
                char.IsHighSurrogate(logicalField[deleteStart - 1]))
                deleteStart--;

            string newLogical = logicalField.Remove(deleteStart, logicalCaret - deleteStart);
            newLogicalText = newLogical;
            newLogicalCaret = deleteStart;

            result = ToVisualLines(newLogical, out int[][] lineMaps, out int[] visualLineStarts,
                out int[] visualLineLengths, out int[] logicalLineStarts, out bool[] lineRightToLeft);
            caret = PasteCaret(result, newLogical, deleteStart, deleteStart, lineMaps, visualLineStarts,
                visualLineLengths, logicalLineStarts, lineRightToLeft);
            return true;
        }

        /// <summary>
        /// The field after inserting text at the remembered reading-order
        /// caret, and where both carets stand then. Typing guessed from the
        /// drawn caret can put the next letter of a word in the wrong place,
        /// such as ل before ا or next to English, so a typed character right
        /// after an edit this patch made goes in at the remembered caret.
        /// </summary>
        public static bool TryInsertAtLogicalCaret(string field, string logicalField, int logicalCaret,
            string insert, out string result, out int caret,
            out string newLogicalText, out int newLogicalCaret)
        {
            result = field;
            caret = 0;
            newLogicalText = logicalField;
            newLogicalCaret = logicalCaret;

            if (logicalField == null || string.IsNullOrEmpty(insert) ||
                logicalCaret < 0 || logicalCaret > logicalField.Length)
                return false;

            string newLogical = logicalField.Insert(logicalCaret, insert);
            newLogicalText = newLogical;
            newLogicalCaret = logicalCaret + insert.Length;

            result = ToVisualLines(newLogical, out int[][] lineMaps, out int[] visualLineStarts,
                out int[] visualLineLengths, out int[] logicalLineStarts, out bool[] lineRightToLeft);
            caret = PasteCaret(result, newLogical, logicalCaret, newLogicalCaret, lineMaps,
                visualLineStarts, visualLineLengths, logicalLineStarts, lineRightToLeft);
            return true;
        }

        /// <summary>The reading-order index of a drawn character, or -1.</summary>
        public static int LogicalIndexOfDrawnChar(string field, int drawnIndex)
        {
            if (string.IsNullOrEmpty(field) || drawnIndex < 0 || drawnIndex >= field.Length)
                return -1;

            ToLogicalLines(field, out int[] visualToLogical, out _, out _, out _);
            int logical = visualToLogical[drawnIndex];

            // A lam-alef shape is two letters, and the map holds the second.
            if (field[drawnIndex] >= '\uFEF5' && field[drawnIndex] <= '\uFEFC')
                logical--;

            return logical;
        }

        /// <summary>
        /// The reading-order boundary a drawn caret stands at, for text being
        /// inserted there. Ambiguous where Arabic meets English or numbers,
        /// which is why an edit remembers its reading-order caret instead of
        /// working it out from the drawn caret later.
        /// </summary>
        public static int LogicalBoundaryAtDrawnCaret(string field, int caret, string inserted)
        {
            field = field ?? string.Empty;
            caret = Math.Max(0, Math.Min(caret, field.Length));

            string logicalField = ToLogicalLines(field, out int[] visualToLogical, out bool[] lineRightToLeft,
                out int[] visualLineStarts, out int[] logicalLineStarts);

            return VisualToLogical(field, caret, inserted ?? string.Empty, visualToLogical, lineRightToLeft,
                visualLineStarts, logicalLineStarts, logicalField);
        }

        /// <summary>The reading-order text a field holds, line by line.</summary>
        public static string LogicalText(string field)
        {
            return ToLogicalLines(field ?? string.Empty);
        }

        /// <summary>Reading-order text, line by line.</summary>
        private static string ToLogicalLines(string text)
        {
            return ToLogicalLines(text, out _, out _, out _, out _);
        }

        /// <summary>
        /// Reading-order text, line by line, with the reading-order index of each
        /// drawn character. A line without joined Arabic is already in reading order.
        /// </summary>
        private static string ToLogicalLines(string text, out int[] visualToLogical, out bool[] lineRightToLeft,
            out int[] visualLineStarts, out int[] logicalLineStarts)
        {
            string[] lines = text.Split('\n');
            var result = new StringBuilder(text.Length);
            visualToLogical = new int[text.Length];
            lineRightToLeft = new bool[lines.Length];
            visualLineStarts = new int[lines.Length];
            logicalLineStarts = new int[lines.Length];

            int visualStart = 0;

            for (int line = 0; line < lines.Length; line++)
            {
                if (line > 0)
                {
                    visualToLogical[visualStart - 1] = result.Length;
                    result.Append('\n');
                }

                visualLineStarts[line] = visualStart;
                logicalLineStarts[line] = result.Length;

                string drawn = lines[line];
                bool rightToLeft = HasJoinedArabic(drawn);
                lineRightToLeft[line] = rightToLeft;

                if (!rightToLeft)
                {
                    for (int i = 0; i < drawn.Length; i++)
                        visualToLogical[visualStart + i] = result.Length + i;

                    result.Append(drawn);
                }
                else
                {
                    string logical = ArabicText.ToLogical(drawn, out int[] logToVisual);

                    for (int i = 0; i < logToVisual.Length; i++)
                        visualToLogical[visualStart + logToVisual[i]] = result.Length + i;

                    result.Append(logical);
                }

                visualStart += drawn.Length + 1;
            }

            return result.ToString();
        }

        /// <summary>Drawn text, line by line, with the drawn index of each reading-order character.</summary>
        private static string ToVisualLines(string text, out int[][] lineMaps, out int[] visualLineStarts,
            out int[] visualLineLengths, out int[] logicalLineStarts, out bool[] lineRightToLeft)
        {
            string[] lines = text.Split('\n');
            var result = new StringBuilder(text.Length);
            lineMaps = new int[lines.Length][];
            visualLineStarts = new int[lines.Length];
            visualLineLengths = new int[lines.Length];
            logicalLineStarts = new int[lines.Length];
            lineRightToLeft = new bool[lines.Length];

            int logicalStart = 0;

            for (int line = 0; line < lines.Length; line++)
            {
                if (line > 0)
                    result.Append('\n');

                visualLineStarts[line] = result.Length;
                logicalLineStarts[line] = logicalStart;
                lineRightToLeft[line] = ArabicDetector.ContainsArabic(lines[line]);

                if (!lineRightToLeft[line])
                {
                    lineMaps[line] = new int[lines[line].Length];

                    for (int i = 0; i < lines[line].Length; i++)
                        lineMaps[line][i] = i;

                    result.Append(lines[line]);
                }
                else
                {
                    result.Append(ArabicText.ToVisual(lines[line], out lineMaps[line]));
                }

                visualLineLengths[line] = result.Length - visualLineStarts[line];
                logicalStart += lines[line].Length + 1;
            }

            return result.ToString();
        }

        /// <summary>The reading-order index a visual caret stands at.</summary>
        private static int VisualToLogical(string field, int visualIndex, string paste, int[] visualToLogical,
            bool[] lineRightToLeft, int[] visualLineStarts, int[] logicalLineStarts, string logicalField)
        {
            int line = LineAt(visualLineStarts, visualIndex);
            int visualLineEnd = line + 1 < visualLineStarts.Length
                ? visualLineStarts[line + 1] - 1
                : field.Length;
            int logicalLineEnd = line + 1 < logicalLineStarts.Length
                ? logicalLineStarts[line + 1] - 1
                : logicalField.Length;

            if (visualIndex <= visualLineStarts[line])
                return lineRightToLeft[line] ? logicalLineEnd : logicalLineStarts[line];

            if (visualIndex >= visualLineEnd)
                return lineRightToLeft[line] ? logicalLineStarts[line] : logicalLineEnd;

            // At the left edge of an English word or a number in a right-to-left
            // line, the caret stands after the whole run in reading order, as it
            // does when typing there. Inside the run it stands between the two
            // characters it is drawn between. A run at the start of the drawn
            // line is at the end of the line in reading order, so the caret at
            // its right edge stands there too.
            if (lineRightToLeft[line])
            {
                string drawn = field.Substring(visualLineStarts[line], visualLineEnd - visualLineStarts[line]);
                Bidi.VisualOrder(drawn, out byte[] levels);
                int local = visualIndex - visualLineStarts[line];

                if (local < levels.Length && levels[local] == 2 &&
                    (local == 0 || levels[local - 1] != 2))
                {
                    int runEnd = local;

                    while (runEnd < levels.Length && levels[runEnd] == 2)
                        runEnd++;

                    int after = logicalLineStarts[line];

                    for (int i = local; i < runEnd; i++)
                        after = Math.Max(after, visualToLogical[visualLineStarts[line] + i] + 1);

                    return after;
                }

                if (local > 0 && local <= levels.Length && levels[0] == 2)
                {
                    int runEnd = 0;

                    while (runEnd < levels.Length && levels[runEnd] == 2)
                        runEnd++;

                    // Unless the typed or pasted text starts with an Arabic
                    // letter and the character right of the cursor is Arabic:
                    // then the caret stands after that Arabic, as it does after
                    // typing ع between A and K in "AK-47", and the next letter
                    // belongs there, not at the end of the line.
                    if (local == runEnd &&
                        !(paste.Length > 0 && ArabicDetector.ContainsArabic(paste.Substring(0, 1)) &&
                          visualIndex < field.Length &&
                          ArabicDetector.ContainsArabic(field.Substring(visualIndex, 1))))
                        return logicalLineEnd;
                }
            }

            // The caret stands between two drawn characters. In a right-to-left
            // line it is after the character on its right in reading order, so
            // the insertion point is one past that character.
            int right = visualToLogical[visualIndex];
            int left = visualToLogical[visualIndex - 1];
            return lineRightToLeft[line] && right < left ? right + 1 : right;
        }

        /// <summary>
        /// Where the caret stands after a paste: at the first drawn character of the
        /// pasted text in its last line, which is where typing continues after it.
        /// </summary>
        private static int PasteCaret(string result, string logical, int logicalStart, int logicalCaret,
            int[][] lineMaps, int[] visualLineStarts, int[] visualLineLengths, int[] logicalLineStarts,
            bool[] lineRightToLeft)
        {
            if (logicalCaret == logicalStart)
            {
                int line = LineAt(logicalLineStarts, logicalCaret);
                int local = logicalCaret - logicalLineStarts[line];

                if (local <= 0)
                    return visualLineStarts[line] + (lineRightToLeft[line] ? visualLineLengths[line] : 0);

                if (local >= lineMaps[line].Length)
                    return visualLineStarts[line] + (lineRightToLeft[line] ? 0 : visualLineLengths[line]);

                return visualLineStarts[line] + lineMaps[line][local];
            }

            int last = logicalCaret - 1;

            while (last > logicalStart && logical[last] == '\n')
                last--;

            int caretLine = LineAt(logicalLineStarts, last);
            int first = Math.Max(logicalStart, logicalLineStarts[caretLine]);
            int drawn = int.MaxValue;
            int drawnEnd = int.MinValue;

            for (int i = first; i <= last; i++)
            {
                int local = i - logicalLineStarts[caretLine];

                if (local >= 0 && local < lineMaps[caretLine].Length)
                {
                    drawn = Math.Min(drawn, lineMaps[caretLine][local]);
                    drawnEnd = Math.Max(drawnEnd, lineMaps[caretLine][local]);
                }
            }

            if (drawn == int.MaxValue)
                return Math.Min(result.Length, visualLineStarts[caretLine]);

            // A paste that ends with English or a number: if it joins a run on
            // its right, the caret stands between the pasted text and that run;
            // otherwise it stands at the left edge of the run it ends, which is
            // where typing continues after the run.
            if (!lineRightToLeft[caretLine])
                return visualLineStarts[caretLine] + drawnEnd + 1;

            BidiClass lastClass = UnicodeBidi.ClassOf(logical[last]);

            if (lastClass == BidiClass.L || lastClass == BidiClass.EN || lastClass == BidiClass.AN)
            {
                string drawnLine = result.Substring(visualLineStarts[caretLine], visualLineLengths[caretLine]);
                Bidi.VisualOrder(drawnLine, out byte[] levels);

                if (drawnEnd + 1 < levels.Length && levels[drawnEnd + 1] == 2)
                    return visualLineStarts[caretLine] + drawnEnd + 1;

                while (drawn > 0 && drawn < levels.Length && levels[drawn] == 2 && levels[drawn - 1] == 2)
                    drawn--;
            }

            return visualLineStarts[caretLine] + drawn;
        }

        /// <summary>The line an index stands in, from the line starts.</summary>
        private static int LineAt(int[] lineStarts, int index)
        {
            int line = 0;

            while (line + 1 < lineStarts.Length && lineStarts[line + 1] <= index)
                line++;

            return line;
        }

        /// <summary>One line of reading-order text.</summary>
        private static bool TryConvertLine(string line, out string visual, out int caret)
        {
            visual = line;
            caret = 0;

            PlaceholderProtector.ProtectedText protectedLine = PlaceholderProtector.Protect(line);

            if (protectedLine.Placeholders == null || protectedLine.Placeholders.Count == 0)
                return ArabicText.TryBuildVisual(line, out visual, out caret);

            string normalized = DisplayText.Normalize(protectedLine.Text, out _, protectedLine.Placeholders);
            visual = PlaceholderProtector.Restore(normalized, protectedLine.Placeholders);
            caret = visual.Length;
            return true;
        }
    }
}
