using System;
using System.Collections.Generic;
using System.Text;
using ArabicSupport.TextInput;

namespace ArabicSupport.Tests
{
    /// <summary>
    /// The test suite for the text engine. No test framework: a few dozen
    /// checks run in a second, and every failure prints what was expected and
    /// what came out.
    /// </summary>
    internal static class Program
    {
        private static int failures;
        private static int checks;

        private static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "compare")
            {
                CompareMode();
                return 0;
            }

            Console.OutputEncoding = Encoding.UTF8;

            ParagraphDirectionTests();
            ReorderTests();
            ReorderInvariantTests();
            ShapingTests();
            RoundTripTests();
            TextWorldTests();
            NormalizeTests();
            RuntimeAffixTests();

            Console.WriteLine();
            Console.WriteLine(failures == 0
                ? $"All {checks} checks passed."
                : $"{failures} of {checks} checks FAILED.");

            return failures == 0 ? 0 : 1;
        }

        // ------------------------------------------------------------------

        private static void ParagraphDirectionTests()
        {
            Section("paragraph direction");

            Level(0, "Hello world");
            Level(1, "مرحبا بالعالم");
            Level(0, "abc مرحبا def");
            Level(1, "123 مرحبا");
            Level(0, "123");
            Level(0, "123 ", "no strong character");
            Level(1, "  مرحبا");
            Level(1, "(مرحبا)");
            Level(0, "(hello)");
        }

        private static void ReorderTests()
        {
            Section("reordering");

            // Expected strings come from an independent implementation of the
            // same standard (python-bidi); they are what a right-to-left
            // reader sees, left to right on screen.
            Visual("ملاعلاب ابحرم", "مرحبا بالعالم");
            Visual("Hello world", "Hello world");
            Visual("ملاع 123 ابحرم", "مرحبا 123 عالم");
            Visual("123 ابحرم", "مرحبا 123");
            Visual("abc ابحرم def", "abc مرحبا def");
            Visual("abc (ابحرم) def", "abc (مرحبا) def");
            Visual("ملاع (hello) ابحرم", "مرحبا (hello) عالم");
            Visual("[ابحرم]", "[مرحبا]");
            Visual("ملاع - ابحرم", "مرحبا - عالم");
            Visual("ابحرم -", "- مرحبا");
            Visual("5 :ابحرم", "مرحبا: 5");
            Visual("مايأ ٥", "٥ أيام");
            Visual("طقف %12.5 رعس", "سعر 12.5% فقط");
            Visual("!ملاع ،ابحرم", "مرحبا، عالم!");
            Visual("Randall Elliott مايأ 3 هيدل", "Randall Elliott لديه 3 أيام");
            Visual("ABC-123 ابحرم", "ABC-123 مرحبا");
            Visual("  ابحرم", "مرحبا  ");
            Visual("ملاع\tابحرم", "مرحبا\tعالم");
        }

        private static void ReorderInvariantTests()
        {
            Section("reordering invariants");

            string[] corpus =
            {
                "مرحبا",
                "مرحبا 123 عالم",
                "abc مرحبا def",
                "سعر 12.5% فقط",
                "Randall Elliott لديه 3 أيام",
                "مرحبا، عالم!",
                "(مرحبا) [عالم]",
                "٥ أيام و 3 ليال",
                "Hello, world!",
                "مرحبا\tعالم\nسطر",
                "",
            };

            foreach (string text in corpus)
            {
                string visual = UnicodeBidi.Reorder(text, UnicodeBidi.ParagraphLevel(text));
                CheckSameCharacters(text, visual);
            }

            // Text with no right-to-left character must come back unchanged.
            Same("Hello, world! 123", "Hello, world! 123");
            Same("", "");
            Same("\t  ", "\t  ");
        }

        private static void ShapingTests()
        {
            Section("shaping");

            // Base letters become their joined presentation forms.
            Shaped("\uFEB3\uFEFC\uFEE1", "سلام");
            Shaped("\uFEFB", "لا");
            Shaped("\uFE8D", "ا");

            // A mark stays after its letter, which is where the harakat
            // mapper expects it once the line is in visual order.
            string withMark = "مَ";
            string shaped = ArabicShaper.Shape(withMark, out _);
            Check("mark kept", shaped, "\uFEE1\u064E");

            string[] corpus =
            {
                "مرحبا",
                "سلام",
                "لا إله إلا الله",
                "الْحَمْدُ لِلَّهِ",
                "كتاب",
                "مدرسة",
            };

            foreach (string text in corpus)
                Check("unshape(shape) " + text, ArabicShaper.UnshapeAll(ArabicShaper.Shape(text, out _)), text);
        }

        private static void RoundTripTests()
        {
            Section("visual/logical round trip");

            string[] corpus =
            {
                "مرحبا",
                "مرحبا بالعالم",
                "مرحبا 123 عالم",
                "سعر 12.5% فقط",
                "Randall Elliott لديه 3 أيام",
                "abc مرحبا def",
                "مرحبا، عالم!",
                "لا إله إلا الله",
            };

            foreach (string logical in corpus)
            {
                string visual = ArabicText.ToVisual(logical, out _);
                string back = ArabicText.ToLogical(visual);
                Check("round trip " + logical, back, logical);
                Check("order consistent " + logical, ArabicText.IsOrderConsistent(visual), true);
            }
        }

        private static void TextWorldTests()
        {
            Section("text worlds");

            Check("world of empty text", DisplayText.Classify(""), TextWorld.None);
            Check("world of English", DisplayText.Classify("Hello world"), TextWorld.None);
            Check("world of logical Arabic", DisplayText.Classify("\u0645\u0631\u062D\u0628\u0627"), TextWorld.Logical);
            Check("world of logical with English", DisplayText.Classify("Hello \u0645\u0631\u062D\u0628\u0627"), TextWorld.Logical);
            Check("world of visual Arabic", DisplayText.Classify("\uFEE3\uFEAE\uFEA3\uFE92\uFE8E"), TextWorld.Visual);
            Check("world of visual with English", DisplayText.Classify("abc \uFEE3\uFEAE\uFEA3\uFE92\uFE8E"), TextWorld.Visual);
            Check("world of both", DisplayText.Classify("\u0645\u0631\u062D\u0628\u0627 \uFEE3\uFEAE\uFEA3\uFE92\uFE8E"), TextWorld.Mixed);

            Check("direction of logical Arabic", DisplayText.IsRightToLeft("\u0645\u0631\u062D\u0628\u0627"), true);
            Check("direction of English", DisplayText.IsRightToLeft("Hello"), false);
            Check("direction of visual Arabic", DisplayText.IsRightToLeft("\uFEE3\uFEAE\uFEA3\uFE92\uFE8E"), true);
        }

        private static void NormalizeTests()
        {
            Section("normalizing text for drawing");

            // A logical word comes out shaped and in visual order, so the
            // letters join and the line reads right to left.
            CheckNormalized("normalize logical", "\u0645\u0631\u062D\u0628\u0627",
                "\uFE8E\uFE92\uFEA3\uFEAE\uFEE3", true);

            // Numbers inside an Arabic sentence keep their own direction.
            CheckNormalized("normalize with digits", "\u0645\u0631\u062D\u0628\u0627 123 \u0639\u0627\u0644\u0645",
                "\uFEE2\uFEDF\uFE8E\uFECB 123 \uFE8E\uFE92\uFEA3\uFEAE\uFEE3", true);

            // A sentence that starts with English runs left to right as a
            // whole; only its Arabic run is turned around.
            CheckNormalized("normalize English first", "abc \u0645\u0631\u062D\u0628\u0627 def",
                "abc \uFE8E\uFE92\uFEA3\uFEAE\uFEE3 def", false);

            // Visual text is left exactly as the translation stored it: it was
            // shaped and ordered before it reached the game, and doing it
            // again would reverse it a second time.
            string visual = "\uFEE3\uFEAE\uFEA3\uFE92\uFE8E";
            CheckNormalized("visual text untouched", visual, visual, true);

            // Normalizing twice changes nothing.
            foreach (string text in new[] { "\u0645\u0631\u062D\u0628\u0627", "abc \u0645\u0631\u062D\u0628\u0627 def", visual })
            {
                string once = Normalize(text, out _);
                Check("normalize is idempotent " + text, Normalize(once, out _), once);
            }

            // No plain Arabic letter survives normalization: every one of them
            // became a joined form the font can draw.
            foreach (string text in new[] { "\u0645\u0631\u062D\u0628\u0627", "\u0644\u0627 \u0625\u0644\u0647 \u0625\u0644\u0627 \u0627\u0644\u0644\u0647", "\u0645\u0631\u062D\u0628\u0627 123 \u0639\u0627\u0644\u0645" })
            {
                string normalized = Normalize(text, out _);
                bool anyBaseLetter = false;
                foreach (char c in normalized)
                    anyBaseLetter |= DisplayText.IsLogicalArabicLetter(c);
                Check("no base letters left " + text, anyBaseLetter, false);
            }

            // Mixed text keeps the layout its producer chose and only joins the
            // loose letters, so the visual half stays where it was.
            string mixed = "\u0645\u0631\u062D\u0628\u0627 abc " + visual;
            string mixedOut = Normalize(mixed, out bool mixedRtl);
            Check("mixed keeps its tail", mixedOut.EndsWith(" abc " + visual, StringComparison.Ordinal), true);
            Check("mixed stays right to left", mixedRtl, true);

            CheckNormalized("normalize empty", "", "", false);
            CheckNormalized("normalize English", "Hello world", "Hello world", false);

            // Every line of a multi-line string is normalized separately, and
            // the line breaks stay where they were.
            Check("normalize lines", DisplayText.NormalizeLines("\u0645\u0631\u062D\u0628\u0627\n\u0639\u0627\u0644\u0645"),
                "\uFE8E\uFE92\uFEA3\uFEAE\uFEE3\n\uFEE2\uFEDF\uFE8E\uFECB");
            Check("normalize single line", DisplayText.NormalizeLines("Hello"), "Hello");
        }

        // ------------------------------------------------------------------
        //  Dashes and colons the game glues onto a translated phrase
        // ------------------------------------------------------------------

        private static string Visual(string logical)
        {
            return ArabicText.ToVisual(logical, out _);
        }

        private static void RuntimeAffixTests()
        {
            Section("dashes and colons added at run time");

            // The words of the scenario screen: silver, packaged survival meal, "start with".
            string silver = Visual("\u0641\u0636\u0629");
            string meal = Visual("\u0648\u062C\u0628\u0629 \u0646\u062C\u0627\u0629 \u0645\u063A\u0644\u0641\u0629");
            string startWith = Visual("\u0627\u0644\u0628\u062F\u0621 \u0645\u0639");

            // "- phrase x800": the dash goes to the right edge, the amount to the left end.
            CheckAffix("dash and amount", "- " + silver + " x800", "x800 " + silver + " -");
            CheckAffix("dash and amount, long phrase", "- " + meal + " x50", "x50 " + meal + " -");
            CheckAffix("dash, no amount", "- " + silver, silver + " -");
            CheckAffix("dash, indent", "  - " + silver + " x3", "x3 " + silver + " -  ");

            // The amount is only moved for a list entry; the rest of the line is not touched.
            CheckAffix("amount without a dash stays", silver + " x800", silver + " x800");

            // "phrase:": the colon goes to the left end.
            CheckAffix("closing colon", startWith + ":", ":" + startWith);
            CheckAffix("closing colon, trailing blank", startWith + ": ", ":" + startWith);
            CheckAffix("dash and colon", "- " + startWith + ":", ":" + startWith + " -");

            // Strings that are already right are not touched.
            CheckAffix("full stop at the left stays", "." + silver, "." + silver);
            CheckAffix("colon at the left stays", ":" + startWith, ":" + startWith);
            CheckAffix("colon in the middle stays", silver + ": 55%", silver + ": 55%");
            CheckAffix("negative number stays", "-5 " + silver, "-5 " + silver);
            CheckAffix("dash without a blank stays", "-" + silver, "-" + silver);
            CheckAffix("English entry stays", "- Hussein x5", "- Hussein x5");
            CheckAffix("English name after the phrase stays", silver + " Hussein", silver + " Hussein");
            CheckAffix("colon after a name stays", "Hussein:", "Hussein:");
            CheckAffix("short text stays", "-", "-");
            CheckAffix("empty stays", "", "");

            // Applying it twice changes nothing more than applying it once.
            foreach (string text in new[]
            {
                "- " + silver + " x800", "- " + meal + " x50", startWith + ":", "- " + startWith + ":",
                "  - " + silver, silver, "." + silver,
            })
            {
                string once = DisplayText.MirrorRuntimeAffixes(text);
                Check("affix repair is idempotent " + text, DisplayText.MirrorRuntimeAffixes(once), once);
            }

            // It goes through Normalize for visual text, as the drawing code calls it.
            string normalized = Normalize("- " + silver + " x800", out bool rtl);
            Check("normalize moves the dash", normalized, "x800 " + silver + " -");
            Check("normalize keeps the direction", rtl, true);
            Check("normalize moves the colon", Normalize(startWith + ":", out _), ":" + startWith);

            // The switch of the settings window turns it off.
            DisplayText.MirrorAffixesEnabled = false;
            Check("switched off: dash stays", Normalize("- " + silver + " x800", out _), "- " + silver + " x800");
            Check("switched off: colon stays", Normalize(startWith + ":", out _), startWith + ":");
            DisplayText.MirrorAffixesEnabled = true;

            // The check that matters: the same line stored in reading order goes through the
            // bidirectional algorithm instead, and must come out exactly as the visual line
            // does after the repair. Two different roads, one picture.
            string logicalSilver = "\u0641\u0636\u0629";
            string logicalMeal = "\u0648\u062C\u0628\u0629 \u0646\u062C\u0627\u0629 \u0645\u063A\u0644\u0641\u0629";
            string logicalStart = "\u0627\u0644\u0628\u062F\u0621 \u0645\u0639";

            foreach (var pair in new[]
            {
                new[] { "- " + logicalSilver + " x800", "- " + silver + " x800" },
                new[] { "- " + logicalMeal + " x50", "- " + meal + " x50" },
                new[] { logicalStart + ":", startWith + ":" },
            })
            {
                Check("logical and visual agree: " + pair[0],
                    Normalize(pair[1], out _), Normalize(pair[0], out _));
            }
        }

        private static void CheckAffix(string name, string input, string expected)
        {
            Check("affix " + name, DisplayText.MirrorRuntimeAffixes(input), expected);
        }

        private static string Normalize(string text, out bool rightToLeft)
        {
            return DisplayText.Normalize(text, out rightToLeft);
        }

        private static void CheckNormalized(string name, string text, string expected, bool expectedRtl)
        {
            string actual = Normalize(text, out bool rtl);
            Check(name + " text", actual, expected);
            Check(name + " direction", rtl, expectedRtl);
        }

        // ------------------------------------------------------------------
        //  Helpers
        // ------------------------------------------------------------------

        private static void CompareMode()
        {
            Console.OutputEncoding = Encoding.UTF8;
            var input = new StringBuilder();

            string line;
            while ((line = Console.ReadLine()) != null)
            {
                Console.WriteLine(UnicodeBidi.Reorder(line, UnicodeBidi.ParagraphLevel(line)));
            }
        }

        private static void Section(string name)
        {
            Console.WriteLine();
            Console.WriteLine("== " + name);
        }

        private static void Level(int expected, string text, string note = null)
        {
            int level = UnicodeBidi.ParagraphLevel(text);
            Check("paragraph level of \"" + text + "\"" + (note == null ? "" : " (" + note + ")"),
                level, expected);
        }

        private static void Visual(string expected, string logical)
        {
            string actual = UnicodeBidi.Reorder(logical, UnicodeBidi.ParagraphLevel(logical));
            Check("visual order of \"" + logical + "\"", actual, expected);
        }

        private static void Same(string expected, string text)
        {
            Visual(expected, text);
        }

        private static void Shaped(string expected, string logical)
        {
            Check("shape \"" + logical + "\"", ArabicShaper.Shape(logical, out _), expected);
        }

        private static void CheckSameCharacters(string input, string output)
        {
            char[] a = input.ToCharArray();
            char[] b = output.ToCharArray();
            Array.Sort(a);
            Array.Sort(b);
            Check("same characters \"" + input + "\"", new string(b), new string(a));
        }

        private static void Check(string name, object actual, object expected)
        {
            checks++;

            bool ok = Equals(actual, expected);

            if (ok)
                return;

            failures++;
            Console.WriteLine($"FAIL {name}");
            Console.WriteLine($"     expected: {Escape(Convert.ToString(expected))}");
            Console.WriteLine($"     actual:   {Escape(Convert.ToString(actual))}");
        }

        private static string Escape(string text)
        {
            if (text == null)
                return "(null)";

            var sb = new StringBuilder("\"");
            foreach (char c in text)
            {
                if (c < 0x20 || c > 0x7E)
                    sb.Append("\\u").Append(((int)c).ToString("X4"));
                else
                    sb.Append(c);
            }

            return sb.Append('"').ToString();
        }
    }
}
