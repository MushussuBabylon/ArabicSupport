namespace ArabicSupport.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using ArabicSupport.Core;
    using ArabicSupport.TextInput;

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
