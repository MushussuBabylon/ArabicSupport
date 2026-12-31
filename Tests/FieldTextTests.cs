namespace ArabicSupport.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using ArabicSupport.Core;
    using ArabicSupport.TextInput;
    using ArabicSupport.Utils;

    /// <summary>Tests of text-field conversion and label alignment.</summary>
    internal static partial class Program
    {
        private const string Spark = "\u0633\u0628\u0627\u0631\u0643";   // sbark, a name from a word list

        private static void FieldTextTests()
        {
            Section("text field form of reading-order Arabic");

            FieldConversionTests();
            FieldMultiLineTests();
            FieldConversionLeavesOtherTextAlone();
            ClipboardTests();
            BackspaceTests();
            TypingWordTests();
            PasteAfterTypingTests();

            Section("reading-order text with joined words typed into it");

            MixedTextTests();
            NameNextToPlainWordTests();
            FieldTagTests();

            Section("direction of labels with tags and placeholders");

            DirectionIgnoresMarkupTests();
            PlaceholderScanMatchesProtector();
        }

        private static void FieldConversionTests()
        {
            bool converted = FieldText.TryConvert(Spark, out string visual, out int caret);

            Check("field: a word is converted", converted, true);
            Check("field: same shaping and order as a label", visual, VisualWord(Spark));
            Check("field: the letters are joined", visual.IndexOf('\u0633'), -1);
            Check("field: reads back as the same word", ArabicText.ToLogical(visual), Spark);
            Check("field: caret is where typing continues", caret, ArabicText.TryBuildVisual(Spark, out _, out int expected) ? expected : -1);

            Check("field: converting twice", FieldText.TryConvert(visual, out string again, out _), false);
            Check("field: converting twice keeps the text", again, visual);

            string sentence = "\u0645\u0631\u062D\u0628\u0627 \u0628\u0627\u0644\u0639\u0627\u0644\u0645 42";
            Check("field: sentence converted", FieldText.TryConvert(sentence, out string sentenceVisual, out _), true);
            Check("field: sentence reads back", ArabicText.ToLogical(sentenceVisual), sentence);
        }

        private static void FieldMultiLineTests()
        {
            string text = Hello + "\n" + "plain line" + "\n" + World;
            bool converted = FieldText.TryConvert(text, out string visual, out int caret);

            Check("field: lines converted", converted, true);

            string[] lines = visual.Split('\n');
            Check("field: line count kept", lines.Length, 3);
            Check("field: first line", lines[0], VisualWord(Hello));
            Check("field: Latin line untouched", lines[1], "plain line");
            Check("field: last line", lines[2], VisualWord(World));
            Check("field: caret at the end of a multi-line text", caret, visual.Length);
        }

        private static void FieldConversionLeavesOtherTextAlone()
        {
            string visualWord = VisualWord(Hello);

            string[] unchanged = { null, "", "Hello world", "123", visualWord, "Bob " + visualWord };
            foreach (string text in unchanged)
            {
                bool converted = FieldText.TryConvert(text, out string result, out _);
                Check("field: unchanged " + (text ?? "null"), converted, false);
                Check("field: same text " + (text ?? "null"), result, text);
            }

            Check("field: reading order is recognized", FieldText.IsReadingOrder(Spark), true);
            Check("field: joined text is not reading order", FieldText.IsReadingOrder(visualWord), false);
            Check("field: English is not reading order", FieldText.IsReadingOrder("Hello"), false);
        }

        /// <summary>
        /// Copying out of a field gives normal text, and pasting normal text into a
        /// field draws it the right way round, with the caret after the pasted text.
        /// The paste is simulated the way the patch and the game do it: the clipboard
        /// is swapped for drawn text, the game inserts it at the selection, and the
        /// line is re-shaped with the selection start as the anchor.
        /// </summary>
        private static void ClipboardTests()
        {
            Section("copy and paste");

            Check("copy: a name gives normal text", FieldText.ToClipboardText(JoinedForm("فاطمة")), "فاطمة");
            Check("copy: a name with a number gives normal text",
                FieldText.ToClipboardText(JoinedForm("سيف AK-47")), "سيف AK-47");
            Check("copy: English is left alone", FieldText.ToClipboardText("Hello"), "Hello");
            Check("copy: normal Arabic is left alone", FieldText.ToClipboardText("فاطمة"), "فاطمة");

            string greeting = JoinedForm("سلام عليكم");

            CheckPaste("paste into an empty field", string.Empty, 0, 0, "فاطمة", "فاطمة", "فاطمةس");
            CheckPaste("paste at the logical end", greeting, 0, 0, " فاطمة", "سلام عليكم فاطمة", "سلام عليكم فاطمةس");
            CheckPaste("paste at the logical start", greeting, greeting.Length, 0, "فاطمة ", "فاطمة سلام عليكم", "فاطمة سسلام عليكم");
            CheckPaste("paste in the middle", greeting, JoinedForm("عليكم").Length + 1, 0, " فاطمة", "سلام فاطمة عليكم", "سلام فاطمةس عليكم");
            CheckPaste("paste over a selection", greeting, 0, JoinedForm("عليكم").Length, "فاطمة", "سلام فاطمة", "سلام فاطمةس");

            CheckPaste("paste a value with a number", string.Empty, 0, 0, "فصيل 12", "فصيل 12", "فصيل 12س");
            CheckPaste("paste English and a number into Arabic", JoinedForm("سيف"), 0, 0, " AK-47", "سيف AK-47", "سيف AK-47س");
            CheckPaste("paste two lines", string.Empty, 0, 0, "سلام\nعليكم", "سلام\nعليكم", "سلام\nعليكمس");
            CheckPaste("paste Windows line endings", string.Empty, 0, 0, "سلام\r\nعليكم", "سلام\nعليكم", "سلام\nعليكمس");
            CheckPaste("paste lam-alef and marks", string.Empty, 0, 0, "لا يا مُحَمَّد", "لا يا مُحَمَّد", "لا يا مُحَمَّدس");
            CheckPaste("paste Arabic into English text", "Hello world", 11, 0, " فاطمة", "Hello world فاطمة", "Hello world فاطمةس");

            // Pasting a letter at a cursor gives the same text, and leaves the caret
            // in the same place, as typing it there.
            PasteMatchesTyping("سلام يا صديقي", true);
            PasteMatchesTyping("لا إله إلا الله", true);

            // The same in text that mixes Arabic with English or numbers.
            PasteMatchesTyping("سيف AK-47 حديدي");
            PasteMatchesTyping("فصيل 12 وصل");
            PasteMatchesTyping("وصل فصيل 12");
            PasteMatchesTyping("Pace و Maker مزحا حول الأطعمة اللذيذة.");
            PasteMatchesTyping("سعر 12.5 فقط");
            PasteMatchesTyping("قميص (75%) جديد");
            PasteMatchesTyping("درع +5 قوي");
            PasteMatchesTyping("حرارة -5 اليوم");

            PasteNumberMatchesTyping("سيف حديدي");
            PasteNumberMatchesTyping("فصيل وصل اليوم");
            PasteNumberMatchesTyping("سيف AK حديدي");

            SelectionMatchesTyping("سيف AK-47 حديدي");
            SelectionMatchesTyping("فصيل 12 وصل");
            SelectionMatchesTyping("Pace و Maker مزحا");
            SelectionMatchesTyping("لا إله إلا الله");

            // Inside an English word the paste lands between the letters it is
            // drawn between; at its left edge it lands after the word, as typing
            // does. A selection across both deletes only what was highlighted.
            string mixed = JoinedForm("سيف AK-47 حديدي");
            CheckPaste("paste inside an English word", mixed, 7, 0, "ب",
                "سيف AبK-47 حديدي", "سيف AبسK-47 حديدي");
            CheckPaste("paste at the left edge of an English word", mixed, 6, 0, "ب",
                "سيف AK-47ب حديدي", "سيف AK-47بس حديدي");
            CheckPaste("paste over a selection across both", mixed, 0, 7, "ب",
                "سيف K-47ب", "سيف K-47بس");
            CheckPaste("paste over one English letter", mixed, 6, 1, "ب",
                "سيف بK-47 حديدي", "سيف بسK-47 حديدي");
            CheckPaste("paste a number before an English word", JoinedForm("سيف AK حديدي"), 8, 0, "12",
                "سيف 12AK حديدي", "سيف 12سAK حديدي");

            // Typing علي between A and K in "AK-47": every letter lands there,
            // not just the first one. An Arabic letter does not count as "at
            // the logical end" when the character right of the cursor is Arabic.
            string nickname = "AK-47";
            int nicknameCaret = 1;

            foreach (char ch in "علي")
                nickname = TypeLetter(nickname, nicknameCaret, ch, out nicknameCaret);

            Check("typing علي between English letters", LogicalLines(nickname), "AعليK-47");

            // Typing a number at the end of Arabic text, then an Arabic letter,
            // still adds the letter at the end, as pasting the number does.
            string faction = string.Empty;
            int factionCaret = 0;

            foreach (char ch in "فصيل12")
                faction = TypeLetter(faction, factionCaret, ch, out factionCaret);

            Check("typing Arabic after a number at the end",
                LogicalLines(TypeLetter(faction, factionCaret, 'ب')), "فصيل12ب");

            // On a line with no Arabic left, the caret stands after the new text,
            // or typing "Ali" over a selected Arabic name gives "liA".
            string name = JoinedForm("فاطمة");
            FieldText.TryPaste(name, 0, name.Length, "A", 0, out string replacedName, out int nameCaret);
            Check("paste English over an Arabic name: text", replacedName, "A");
            Check("paste English over an Arabic name: caret", nameCaret, 1);

            string twoLines = JoinedForm("سلام") + "\nHello";
            FieldText.TryPaste(twoLines, twoLines.Length, 0, "!", 0, out string greeted, out int greetCaret);
            Check("paste at the end of an English line: caret", greetCaret, greeted.Length);

            string lamAlef = JoinedForm("لا");
            string replaced = PasteInto(lamAlef, 0, lamAlef.Length, "فاطمة", 0, out _);
            Check("paste over all of lam-alef", LogicalLines(replaced), "فاطمة");

            // A length limit trims the normal text to the room left, so the end of
            // the pasted text is cut, not its start.
            string field = JoinedForm("سلام");
            string pasted = PasteInto(field, 0, 0, "فاطمة", field.Length + 3, out int caret);
            Check("paste trimmed to the room left", LogicalLines(pasted), "سلامفاط");
            Check("paste trimmed: a typed letter lands after it",
                LogicalLines(TypeLetter(pasted, caret, 'س')), "سلامفاطس");
        }

        /// <summary>
        /// Backspace after typing deletes the letter just typed. The drawn
        /// cursor alone is ambiguous where Arabic meets English or numbers, so
        /// the patch remembers the drawn text, drawn cursor and reading-order
        /// cursor after each edit it makes.
        /// </summary>
        private static void BackspaceTests()
        {
            Section("backspace after typing");

            foreach (string logical in new[] { "سلام يا صديقي", "لا إله إلا الله", "AK-47", "سيف AK جديد" })
            {
                string field = logical == "AK-47" ? logical : JoinedForm(logical);

                foreach (char ch in new[] { 'ب', 'x', '5' })
                {
                    for (int cursor = 0; cursor <= field.Length; cursor++)
                    {
                        string typed = TypeLetter(field, cursor, ch, out int caret, out string logicalText, out int logicalCaret);
                        string back = Backspace(typed, caret, typed, caret, logicalText, logicalCaret, out _, out _, out _);
                        Check("backspace after typing " + ch + " in \"" + logical + "\" at " + cursor,
                            back, field);
                    }
                }

                // "xyz" typed mid-word, then Backspace three times.
                string text = field;
                int textCaret = field.Length / 2;
                string textLogical = null;
                int textLogicalCaret = -1;

                foreach (char ch in "xyz")
                {
                    text = TypeLetter(text, textCaret, ch, out textCaret, out textLogical,
                        out textLogicalCaret);
                }

                for (int i = 0; i < 3; i++)
                {
                    string remembered = text;
                    int rememberedCaret = textCaret;
                    text = Backspace(text, textCaret, remembered, rememberedCaret, textLogical,
                        textLogicalCaret, out textCaret, out textLogical, out textLogicalCaret);
                }

                Check("backspace three times after typing xyz in \"" + logical + "\"", text, field);
            }

            // The reported cases.
            string greeting = JoinedForm("سلام");
            string withX = TypeLetter(greeting, 2, 'x', out int xCaret, out string xLogical, out int xLogicalCaret);
            Check("backspace after typing x in سلام",
                Backspace(withX, xCaret, withX, xCaret, xLogical, xLogicalCaret, out _, out _, out _), greeting);

            string withAin = TypeLetter("AK-47", 1, 'ع', out int ainCaret, out string ainLogical, out int ainLogicalCaret);
            Check("backspace after typing ع in AK-47",
                Backspace(withAin, ainCaret, withAin, ainCaret, ainLogical, ainLogicalCaret, out _, out _, out _), "AK-47");

            // The cursor was moved, so nothing is remembered: an English letter
            // or digit left of the cursor is the one deleted.
            string sword = JoinedForm("سيف AK جديد");
            int kCaret = sword.IndexOf('K') + 1;
            Check("backspace with K left of the cursor",
                LogicalLines(Backspace(sword, kCaret, null, -1, null, -1, out _, out _, out _)), "سيف A جديد");

            string faction = JoinedForm("فصيل 12 وصل");
            int digitCaret = faction.IndexOf('2') + 1;
            Check("backspace with 2 left of the cursor",
                LogicalLines(Backspace(faction, digitCaret, null, -1, null, -1, out _, out _, out _)), "فصيل 1 وصل");
        }

        /// <summary>
        /// A whole word typed into existing text stays in order. The first
        /// letter goes in by the ordinary typing rule and is remembered, and
        /// each following letter goes in at the remembered reading-order
        /// caret, so ل before ا or a letter next to English cannot jump.
        /// </summary>
        private static void TypingWordTests()
        {
            Section("typing a whole word into existing text");

            foreach (string logical in new[] { "سلام يا صديقي", "سيف AK-47 حديدي", "مزرعة %50" })
            {
                string field = JoinedForm(logical);

                foreach (string word in new[] { "سلام", "AK ب", "12", "xyz" })
                {
                    for (int cursor = 0; cursor <= field.Length; cursor++)
                    {
                        string typed = TypeWord(field, cursor, word, out int caret,
                            out string logicalText, out int logicalCaret,
                            out int insertionPoint, out string originalLogical);

                        Check("typing \"" + word + "\" in \"" + logical + "\" at " + cursor,
                            logicalText, originalLogical.Insert(insertionPoint, word));

                        string text = typed;
                        int textCaret = caret;
                        string textLogical = logicalText;
                        int textLogicalCaret = logicalCaret;

                        for (int i = 0; i < word.Length; i++)
                        {
                            string remembered = text;
                            int rememberedCaret = textCaret;
                            text = Backspace(text, textCaret, remembered, rememberedCaret, textLogical,
                                textLogicalCaret, out textCaret, out textLogical, out textLogicalCaret);
                        }

                        Check("backspace \"" + word + "\" typed in \"" + logical + "\" at " + cursor,
                            text, field);
                    }
                }
            }
        }

        /// <summary>
        /// Paste right after typing lands after the typed character. The paste
        /// goes in at the remembered reading-order caret, before the clipboard
        /// is swapped for drawn text, so علي cannot jump to the other side of
        /// a typed digit, letter or space.
        /// </summary>
        private static void PasteAfterTypingTests()
        {
            Section("paste after typing");

            foreach (string logical in new[] { "سيف AK-47 حديدي", "مزرعة %50" })
            {
                string field = JoinedForm(logical);

                foreach (char ch in new[] { '2', 'x', ' ' })
                {
                    for (int cursor = 0; cursor <= field.Length; cursor++)
                    {
                        string typed = TypeLetter(field, cursor, ch, out int caret,
                            out string logicalText, out int logicalCaret);
                        int insertionPoint = logicalCaret - 1;
                        string originalLogical = logicalText.Remove(insertionPoint, 1);

                        bool pasted = FieldText.TryInsertAtLogicalCaret(typed, logicalText, logicalCaret,
                            "علي", out string result, out int resultCaret,
                            out string resultLogicalText, out int resultLogicalCaret);

                        Check("paste علي after typing '" + ch + "' in \"" + logical + "\" at " + cursor,
                            pasted ? resultLogicalText : null,
                            originalLogical.Insert(insertionPoint, ch + "علي"));

                        string text = result;
                        int textCaret = resultCaret;
                        string textLogical = resultLogicalText;
                        int textLogicalCaret = resultLogicalCaret;

                        for (int i = 0; i < 4; i++)
                        {
                            string remembered = text;
                            int rememberedCaret = textCaret;
                            text = Backspace(text, textCaret, remembered, rememberedCaret, textLogical,
                                textLogicalCaret, out textCaret, out textLogical, out textLogicalCaret);
                        }

                        Check("backspace علي pasted after typing '" + ch + "' in \"" + logical +
                            "\" at " + cursor, text, field);
                    }
                }
            }
        }

        /// <summary>At every cursor position, pasting a letter matches typing it there.</summary>
        private static void PasteMatchesTyping(string logical, bool renormalize = false)
        {
            string field = JoinedForm(logical);

            for (int cursor = 0; cursor <= field.Length; cursor++)
            {
                string pasted = PasteInto(field, cursor, 0, "ب", 0, out int pasteCaret);
                string typed = renormalize
                    ? TypeLetterRenormalize(field, cursor, 'ب', out int typeCaret)
                    : TypeLetter(field, cursor, 'ب', out typeCaret);
                Check("paste matches typing in \"" + logical + "\" at " + cursor, pasted, typed);
                Check("paste caret matches typing in \"" + logical + "\" at " + cursor, pasteCaret, typeCaret);
            }
        }

        /// <summary>At every cursor position, pasting a number and typing a letter matches typing both.</summary>
        private static void PasteNumberMatchesTyping(string logical)
        {
            string field = JoinedForm(logical);

            for (int cursor = 0; cursor <= field.Length; cursor++)
            {
                string pasted = PasteInto(field, cursor, 0, "12", 0, out int pasteCaret);
                pasted = TypeLetter(pasted, pasteCaret, 'س', out pasteCaret);

                string typed = TypeLetter(field, cursor, '1', out int typeCaret);
                typed = TypeLetter(typed, typeCaret, '2', out typeCaret);
                typed = TypeLetter(typed, typeCaret, 'س', out typeCaret);

                Check("paste a number matches typing in \"" + logical + "\" at " + cursor, pasted, typed);
                Check("paste a number caret matches typing in \"" + logical + "\" at " + cursor, pasteCaret, typeCaret);
            }
        }

        /// <summary>Over every selection, pasting a letter matches typing it there.</summary>
        private static void SelectionMatchesTyping(string logical)
        {
            string field = JoinedForm(logical);

            for (int start = 0; start < field.Length; start++)
            {
                for (int length = 1; length <= field.Length - start; length++)
                {
                    string pasted = PasteInto(field, start, length, "ب", 0, out int pasteCaret);
                    string typed = TypeOverSelection(field, start, length, 'ب', out int typeCaret);
                    Check("paste over a selection matches typing in \"" + logical + "\" at " + start + "+" + length,
                        pasted, typed);
                    Check("paste over a selection caret matches typing in \"" + logical + "\" at " + start + "+" + length,
                        pasteCaret, typeCaret);
                }
            }
        }

        /// <summary>The field after typing one letter over a selection, the way the patch does it.</summary>
        private static string TypeOverSelection(string field, int start, int length, char ch, out int newCaret)
        {
            if (FieldText.TryPaste(field, start, length, ch.ToString(), 0, out string pasted, out newCaret))
                return pasted;

            newCaret = start + 1;
            return field.Remove(start, length).Insert(start, ch.ToString());
        }

        /// <summary>Pastes, checks the reading order, then types a letter after the pasted text.</summary>
        private static void CheckPaste(string name, string field, int selectionStart, int selectionLength,
            string clipboard, string expectedLogical, string expectedAfterTyping)
        {
            string pasted = PasteInto(field, selectionStart, selectionLength, clipboard, 0, out int caret);
            Check(name, LogicalLines(pasted), expectedLogical);
            Check(name + ": a typed letter lands after it",
                LogicalLines(TypeLetter(pasted, caret, 'س')), expectedAfterTyping);
        }

        /// <summary>
        /// The field after a paste, and where the caret lands. The clipboard is swapped
        /// for drawn text and the game inserts it at the selection; the patch then
        /// works the paste out in reading order and draws it again.
        /// </summary>
        private static string PasteInto(string field, int selectionStart, int selectionLength,
            string clipboard, int maxLength, out int caret)
        {
            if ((ArabicDetector.ContainsArabic(clipboard) || ArabicDetector.ContainsArabic(field)) &&
                FieldText.TryPaste(field, selectionStart, selectionLength, clipboard, maxLength,
                    out string pasted, out int pasteCaret))
            {
                caret = pasteCaret;
                return pasted;
            }

            int room = maxLength > 0 ? Math.Max(0, maxLength - (field.Length - selectionLength)) : int.MaxValue;
            string insert = clipboard.Replace("\r", string.Empty);

            if (insert.Length > room)
                insert = insert.Substring(0, room);

            caret = selectionStart + insert.Length;
            return field.Remove(selectionStart, selectionLength).Insert(selectionStart, insert);
        }

        /// <summary>The reading order of a field, line by line.</summary>
        private static string LogicalLines(string field)
        {
            string[] lines = field.Split('\n');

            for (int i = 0; i < lines.Length; i++)
            {
                if (FieldText.HasJoinedArabic(lines[i]))
                    lines[i] = ArabicText.ToLogical(lines[i]);
            }

            return string.Join("\n", lines);
        }

        /// <summary>The field after typing one letter at the caret, the way the patch does it.</summary>
        private static string TypeLetter(string field, int caret, char ch)
        {
            return TypeLetter(field, caret, ch, out _);
        }

        private static string TypeLetter(string field, int caret, char ch, out int newCaret)
        {
            return TypeLetter(field, caret, ch, out newCaret, out _, out _);
        }

        private static string TypeLetter(string field, int caret, char ch, out int newCaret,
            out string logicalText, out int logicalCaret)
        {
            bool arabicLetter = ArabicShaper.IsShapeableBase(ch);
            bool latinPrefix = arabicLetter && caret == field.Length &&
                               !ArabicDetector.ContainsArabic(field);

            if (field.IndexOf('\n') < 0 &&
                (latinPrefix ||
                 (ArabicText.IsAtLogicalEnd(field, caret) &&
                  !(arabicLetter && caret > 0 && caret < field.Length &&
                    ArabicDetector.ContainsArabic(field.Substring(caret, 1))))) &&
                ArabicText.IsOrderConsistent(field))
            {
                string logical = latinPrefix ? field : ArabicText.ToLogical(field);

                if (ArabicText.TryBuildVisual(logical + ch, out string visual, out newCaret))
                {
                    logicalText = logical + ch;
                    logicalCaret = logical.Length + 1;
                    return visual;
                }
            }

            // Typing is worked out in reading order, like a paste of one letter.
            if (FieldText.TryPaste(field, caret, 0, ch.ToString(), 0, out string pasted, out newCaret,
                    out logicalText, out logicalCaret))
                return pasted;

            newCaret = caret + 1;
            logicalText = LogicalLines(field).Insert(caret, ch.ToString());
            logicalCaret = caret + 1;
            return field.Insert(caret, ch.ToString());
        }

        /// <summary>
        /// The field after typing a word one character at a time, the way the
        /// patch does it: the first character by the ordinary typing rule, each
        /// following one at the remembered reading-order caret while the text
        /// and drawn caret are unchanged.
        /// </summary>
        private static string TypeWord(string field, int cursor, string word, out int caret,
            out string logicalText, out int logicalCaret, out int insertionPoint,
            out string originalLogical)
        {
            string text = field;
            caret = cursor;
            logicalText = null;
            logicalCaret = -1;
            insertionPoint = -1;
            originalLogical = null;

            string rememberedText = null;
            int rememberedCaret = -1;
            string rememberedLogicalText = null;
            int rememberedLogicalCaret = -1;

            foreach (char ch in word)
            {
                if (text == rememberedText && caret == rememberedCaret && rememberedLogicalCaret >= 0 &&
                    FieldText.TryInsertAtLogicalCaret(text, rememberedLogicalText, rememberedLogicalCaret,
                        ch.ToString(), out string inserted, out int insertedCaret,
                        out string insertedLogicalText, out int insertedLogicalCaret))
                {
                    text = inserted;
                    caret = insertedCaret;
                    logicalText = insertedLogicalText;
                    logicalCaret = insertedLogicalCaret;
                }
                else
                {
                    text = TypeLetter(text, caret, ch, out caret, out logicalText, out logicalCaret);
                }

                if (insertionPoint < 0)
                {
                    insertionPoint = logicalCaret - 1;
                    originalLogical = logicalText.Remove(insertionPoint, 1);
                }

                rememberedText = text;
                rememberedCaret = caret;
                rememberedLogicalText = logicalText;
                rememberedLogicalCaret = logicalCaret;
            }

            return text;
        }

        /// <summary>
        /// The field after Backspace, the way the patch does it: the remembered
        /// reading-order caret when the text and drawn caret are unchanged since
        /// the last edit, otherwise the drawn-caret rule.
        /// </summary>
        private static string Backspace(string field, int caret, string rememberedText,
            int rememberedCaret, string rememberedLogicalText, int rememberedLogicalCaret,
            out int newCaret, out string newLogicalText, out int newLogicalCaret)
        {
            if (field == rememberedText && caret == rememberedCaret && rememberedLogicalCaret >= 0)
            {
                if (rememberedLogicalCaret == 0)
                {
                    newCaret = caret;
                    newLogicalText = rememberedLogicalText;
                    newLogicalCaret = 0;
                    return field;
                }

                if (FieldText.TryDeleteBeforeLogicalCaret(field, rememberedLogicalText,
                        rememberedLogicalCaret, out string deleted, out newCaret,
                        out newLogicalText, out newLogicalCaret))
                    return deleted;
            }

            newLogicalText = null;
            newLogicalCaret = -1;

            if (field.IndexOf('\n') >= 0 || !ArabicDetector.ContainsArabic(field))
            {
                // The game deletes the character left of the cursor.
                if (caret <= 0)
                {
                    newCaret = caret;
                    return field;
                }

                newCaret = caret - 1;
                newLogicalCaret = FieldText.LogicalIndexOfDrawnChar(field, caret - 1);
                newLogicalText = LogicalTextAfterDeletingDrawnChar(field, caret - 1);
                return field.Remove(caret - 1, 1);
            }

            // An English letter or digit left of the cursor is the one deleted.
            if (caret > 0 && IsEnglishLetterOrDigit(field[caret - 1]))
                return DeleteDrawnChar(field, caret - 1, out newCaret, out newLogicalText,
                    out newLogicalCaret);

            if (ArabicText.IsAtLogicalEnd(field, caret))
            {
                string logical = ArabicText.ToLogical(field);
                newLogicalText = logical.Substring(0, logical.Length - 1);
                newLogicalCaret = logical.Length - 1;
                ArabicText.TryBuildVisual(newLogicalText, out string shorter, out newCaret);
                return shorter;
            }

            if (caret < field.Length && Bidi.IsStrongRtl(field[caret]))
                return DeleteDrawnChar(field, caret, out newCaret, out newLogicalText,
                    out newLogicalCaret);

            newCaret = caret - 1;
            newLogicalCaret = FieldText.LogicalIndexOfDrawnChar(field, caret - 1);
            newLogicalText = LogicalTextAfterDeletingDrawnChar(field, caret - 1);
            return field.Remove(caret - 1, 1);
        }

        private static string DeleteDrawnChar(string field, int removeAt, out int newCaret,
            out string newLogicalText, out int newLogicalCaret)
        {
            newLogicalCaret = FieldText.LogicalIndexOfDrawnChar(field, removeAt);
            newLogicalText = LogicalTextAfterDeletingDrawnChar(field, removeAt);
            string shorter = field.Remove(removeAt, 1);

            if (ArabicText.TryRenormalize(field, shorter, removeAt, false,
                    out string fixedText, out newCaret))
                return fixedText;

            newCaret = removeAt;
            return shorter;
        }

        private static string LogicalTextAfterDeletingDrawnChar(string field, int removeAt)
        {
            string logical = FieldText.LogicalText(field);
            int logicalIndex = FieldText.LogicalIndexOfDrawnChar(field, removeAt);
            int count = field[removeAt] >= '\uFEF5' && field[removeAt] <= '\uFEFC' ? 2 : 1;
            return logical.Remove(logicalIndex, count);
        }

        private static bool IsEnglishLetterOrDigit(char c)
        {
            return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9');
        }

        /// <summary>Typing as the game and the old re-shaping did it, for comparison.</summary>
        private static string TypeLetterRenormalize(string field, int caret, char ch, out int newCaret)
        {
            if (field.IndexOf('\n') < 0 && ArabicText.IsAtLogicalEnd(field, caret) &&
                ArabicText.IsOrderConsistent(field) &&
                ArabicText.TryBuildVisual(ArabicText.ToLogical(field) + ch, out string visual, out newCaret))
                return visual;

            char isolated = ArabicShaper.TryGetIsolated(ch, out char form) ? form : ch;
            string result = field.Insert(caret, isolated.ToString());

            if (ArabicText.TryRenormalize(field, result, caret, true, out string fixedText, out newCaret))
                return fixedText;

            newCaret = caret + 1;
            return result;
        }

        private const string GodName = "\u0627\u0644\u0644\u0647";   // allah

        /// <summary>A narrative template in reading order, with the god's name in the colour the game uses.</summary>
        private static string Narrative(string name)
        {
            return "<color=#d09b2c>" + name + "</color> \u0648\u0642\u0627\u0644 \u0644\u0644\u0645\u0624\u0645\u0646\u064A\u0646\u060C " +
                   "\u0625\u0646 \u0627\u0644\u0625\u0646\u0633\u0627\u0646 \u062E\u064F\u0644\u0642 \u0645\u0646 \u0627\u0644\u0637\u064A\u0646.";
        }

        private static string JoinedForm(string logical)
        {
            return ArabicText.TryBuildVisual(logical, out string visual, out _) ? visual : null;
        }

        private static void MixedTextTests()
        {
            string joinedName = JoinedForm(GodName);
            string mixed = Narrative(joinedName);
            string reading = Narrative(GodName);

            Check("mixed: the narrative is a mix", DisplayText.Classify(mixed), TextWorld.Mixed);
            Check("mixed: the joined name is turned back", DisplayText.ToReadingOrder(mixed), reading);
            Check("mixed: drawn like the same text in reading order", Restored(mixed), Restored(reading));

            string twoWords = JoinedForm(Hello + " " + World);
            string mixedTwo = "<b>" + twoWords + "</b> " + Good + " " + Hello + " " + World + " " + Good;
            Check("mixed: a name of two words", DisplayText.ToReadingOrder(mixedTwo),
                "<b>" + Hello + " " + World + "</b> " + Good + " " + Hello + " " + World + " " + Good);

            string visualOnly = Restored(reading);
            Check("mixed: reading order is kept", ReferenceEquals(DisplayText.ToReadingOrder(reading), reading), true);
            Check("mixed: joined text is kept", ReferenceEquals(DisplayText.ToReadingOrder(visualOnly), visualOnly), true);

            string tie = Hello + " " + JoinedForm(Hello);
            Check("mixed: a tie is kept", ReferenceEquals(DisplayText.ToReadingOrder(tie), tie), true);

            string drawn = Restored(mixed);
            Check("mixed: drawing twice", Restored(drawn), drawn);
        }

        /// <summary>Tests of a typed name next to plain words.</summary>
        private static void NameNextToPlainWordTests()
        {
            bool? before = DisplayText.TranslationIsRaw;

            try
            {
                string hussein = "\u062D\u0633\u064A\u0646";
                string fatima = "\u0641\u0627\u0637\u0645\u0629";
                string housewife = "\u0631\u0628\u0629 \u0645\u0646\u0632\u0644";

                DisplayText.TranslationIsRaw = true;

                foreach (string name in new[] { hussein, fatima, Hello + " " + World })
                {
                    foreach (string title in new[] { World, Good, housewife })
                    {
                        string line = JoinedForm(name) + ", " + title;
                        Check("raw: " + name + ", " + title + " is read in reading order", Restored(line), Restored(name + ", " + title));
                    }
                }

                string colored = JoinedForm(hussein) + "<color=#999999>, " + World + "</color>";
                Check("raw: a colored title", Restored(colored), Restored(hussein + "<color=#999999>, " + World + "</color>"));

                string drawn = Restored(World + "\u0640 " + hussein);
                Check("raw: drawn text stays", ReferenceEquals(DisplayText.ToReadingOrder(drawn), drawn), true);
                Check("raw: drawn text is drawn the same", Restored(drawn), drawn);

                string drawnSentence = Restored(Narrative(GodName));
                Check("raw: a drawn sentence stays", Restored(drawnSentence), drawnSentence);

                string line2 = JoinedForm(hussein) + " 12";
                Check("raw: a name and a number", ReferenceEquals(DisplayText.ToReadingOrder(line2), line2), true);

                string tie = JoinedForm(hussein) + ", " + World;
                DisplayText.TranslationIsRaw = false;
                Check("built: the line is kept as laid out", ReferenceEquals(DisplayText.ToReadingOrder(tie), tie), true);
                DisplayText.TranslationIsRaw = null;
                Check("unknown: the line is kept as laid out", ReferenceEquals(DisplayText.ToReadingOrder(tie), tie), true);
            }
            finally
            {
                DisplayText.TranslationIsRaw = before;
            }
        }

        private static void FieldTagTests()
        {
            string reading = Narrative(GodName);
            string mixed = Narrative(JoinedForm(GodName));

            Check("field: text with tags is converted", FieldText.TryConvert(reading, out string visual, out _), true);
            Check("field: tags are drawn like a label's", visual, Restored(reading));
            Check("field: the tags stay whole", visual.Contains("<color=#d09b2c>") && visual.Contains("</color>"), true);
            Check("field: the tags are balanced", IsWellFormed(visual), true);

            Check("field: mixed text is reading order", FieldText.IsReadingOrder(mixed), true);
            Check("field: mixed text is converted", FieldText.TryConvert(mixed, out string fromMixed, out _), true);
            Check("field: mixed text gives the same field text", fromMixed, visual);

            Check("field: converting the result again", FieldText.TryConvert(visual, out _, out _), false);
        }

        private static void DirectionIgnoresMarkupTests()
        {
            string title = "\u0627\u062A\u062D\u0627\u062F \u0627\u0644\u063A\u0631\u0628\u0627\u0621";

            Check("direction: colour tag before an Arabic title",
                DisplayText.IsRightToLeft("<color=#ffff00>" + title + "</color>\n" + Hello + " " + World), true);
            Check("direction: bold tag", DisplayText.IsRightToLeft("<b>" + title + "</b>"), true);
            Check("direction: nested tags", DisplayText.IsRightToLeft("<b><i>" + title + "</i></b>"), true);
            Check("direction: {0} token first", DisplayText.IsRightToLeft("{0} " + title), true);
            Check("direction: [PAWN_nameDef] first", DisplayText.IsRightToLeft("[PAWN_nameDef] " + title), true);
            Check("direction: arrow first", DisplayText.IsRightToLeft("-> " + title), true);

            Check("direction: English word first", DisplayText.IsRightToLeft("Hello " + title), false);
            Check("direction: English inside a tag's text", DisplayText.IsRightToLeft("<b>Hello</b> " + title), false);
            Check("direction: no letters in the tag decide", DisplayText.IsRightToLeft("<color=#ffff00>Hello</color>"), false);

            Check("direction: unclosed tag counts as letters", DisplayText.IsRightToLeft("<color " + title), false);

            string[] samples =
            {
                "<color=#ffff00>" + title + "</color>\n" + Hello,
                "{0}: " + title,
                "[Colonist_label] " + Hello,
                "(*Name)" + title,
                "<b>Hello</b> " + title,
            };
            foreach (string sample in samples)
            {
                PlaceholderProtector.ProtectedText protectedText = PlaceholderProtector.Protect(sample);
                bool viaMarkers = DisplayText.IsRightToLeft(protectedText.Text);
                Check("direction: matches the marker form of " + sample, DisplayText.IsRightToLeft(sample), viaMarkers);
            }

            DisplayText.LogicalParagraphDirection = ParagraphDirection.RightToLeft;
            try
            {
                Check("direction: forced right-to-left", DisplayText.IsRightToLeft("<b>Hello</b> " + title), true);
            }
            finally
            {
                DisplayText.LogicalParagraphDirection = ParagraphDirection.FirstStrong;
            }
        }

        /// <summary>Checks that PlaceholderLengthAt and Protect agree.</summary>
        private static void PlaceholderScanMatchesProtector()
        {
            const string alphabet = "<>{}[]()*/-\nab \u0627";
            var random = new Random(20241);
            int mismatches = 0;

            for (int n = 0; n < 4000; n++)
            {
                var builder = new StringBuilder();
                int length = random.Next(0, 14);
                for (int i = 0; i < length; i++)
                    builder.Append(alphabet[random.Next(alphabet.Length)]);

                string text = builder.ToString();

                var scanned = new StringBuilder();
                for (int i = 0; i < text.Length; i++)
                {
                    int skip = PlaceholderProtector.PlaceholderLengthAt(text, i);
                    if (skip > 0)
                    {
                        i += skip - 1;
                        continue;
                    }

                    scanned.Append(text[i]);
                }

                var replaced = new StringBuilder();
                foreach (char c in PlaceholderProtector.Protect(text).Text)
                {
                    if (c < '\uE000' || c > '\uF8FF')
                        replaced.Append(c);
                }

                if (scanned.ToString() != replaced.ToString())
                {
                    mismatches++;
                    if (mismatches <= 3)
                        Console.WriteLine("  scan differs for: " + text.Replace("\n", "\\n"));
                }
            }

            Check("placeholder scan matches Protect on random strings", mismatches, 0);
        }
    }
}
