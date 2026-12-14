using System;
using System.Collections.Generic;
using System.Text;
using ArabicSupport.Core;
using ArabicSupport.TextInput;

namespace ArabicSupport.Tests
{
    /// <summary>
    /// Test suite for the text engine (bidi reordering, shaping, display normalization and the
    /// repair of dashes, colons and brackets). It uses no test framework: each check compares an
    /// actual string with the expected one, and a failure prints both. The process exit code is
    /// non-zero when any check fails. Run with "compare" to reorder lines read from standard input.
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
            PersianTests();
            TextWorldTests();
            NormalizeTests();
            RuntimeAffixTests();
            TaggedAffixTests();
            ListMarkerTests();
            NestedColonTests();
            RepeatCountTests();
            MoreAffixShapesTests();

            Console.WriteLine();
            Console.WriteLine(failures == 0
                ? $"All {checks} checks passed."
                : $"{failures} of {checks} checks FAILED.");

            return failures == 0 ? 0 : 1;
        }

        // ---- Paragraph direction, reordering, shaping and normalization ----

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

            // The expected strings come from an independent implementation of the same standard
            // (python-bidi). Each one is the visual order, as displayed from left to right.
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

            // A mark stays after its letter, which is where the harakat mapper
            // expects it once the line is in visual order.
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

        private static void PersianTests()
        {
            Section("Persian letters");

            // Each Persian letter has its own isolated form.
            Shaped("\uFB56", "\u067E");   // peh
            Shaped("\uFB7A", "\u0686");   // tcheh
            Shaped("\uFB8A", "\u0698");   // jeh
            Shaped("\uFB8E", "\u06A9");   // keheh
            Shaped("\uFB92", "\u06AF");   // gaf
            Shaped("\uFBFC", "\u06CC");   // farsi yeh

            // Words: joined forms in logical order (checked against an independent reshaper).
            Shaped("\uFB58\uFEAE\uFB7C\uFEE2", "\u067E\u0631\u0686\u0645");   // parcham, flag
            Shaped("\uFB94\uFEB0\uFE8D\uFEAD\uFEB5", "\u06AF\u0632\u0627\u0631\u0634");   // gozaresh, report
            Shaped("\uFB8A\uFE8D\uFEDF\uFEEA", "\u0698\u0627\u0644\u0647");   // zhaleh, a name
            Shaped("\uFB7C\uFE8E\uFBFC", "\u0686\u0627\u06CC");   // chay, tea
            Shaped("\uFB90\uFE98\uFE8E\uFE91\uFEA8\uFE8E\uFEE7\uFEEA", "\u06A9\u062A\u0627\u0628\u062E\u0627\u0646\u0647");   // ketabkhaneh, library
            Shaped("\uFE8D\uFBFE\uFEAE\uFE8D\uFEE7\uFBFD", "\u0627\u06CC\u0631\u0627\u0646\u06CC");   // irani, Iranian
            Shaped("\uFEAF\uFEE7\uFEAA\uFB94\uFBFD", "\u0632\u0646\u062F\u06AF\u06CC");   // zendegi, life
            Shaped("\uFEE3\uFBFD\u200C\uFEA7\uFEEE\uFE8D\uFEEB\uFEE2", "\u0645\u06CC\u200C\u062E\u0648\u0627\u0647\u0645");   // mikhaham, "I want": the non-joiner keeps the yeh from joining the khah

            // jeh joins only to the letter before it, so the next letter starts a new form.
            Shaped("\uFE8D\uFB8A\uFEA9\uFEEB\uFE8E", "\u0627\u0698\u062F\u0647\u0627");   // izhdaha, dragon

            // Persian letters are accepted as typed letters and take part in typing.
            foreach (char c in new[] { '\u067E', '\u0686', '\u0698', '\u06A9', '\u06AF', '\u06CC' })
                Check("shapeable " + (int)c, ArabicShaper.IsShapeableBase(c), true);
            Check("isolated form of farsi yeh", ArabicShaper.TryGetIsolated('\u06CC', out char isolatedYeh) ? isolatedYeh : '?', '\uFBFC');

            // Shaping can be undone, and a text survives the trip to visual order and back.
            string[] corpus =
            {
                "\u067E\u0631\u0686\u0645",
                "\u06AF\u0632\u0627\u0631\u0634",
                "\u0698\u0627\u0644\u0647",
                "\u0686\u0627\u06CC",
                "\u06A9\u062A\u0627\u0628\u062E\u0627\u0646\u0647",
                "\u0627\u06CC\u0631\u0627\u0646\u06CC",
                "\u0632\u0646\u062F\u06AF\u06CC",
                "\u0645\u06CC\u200C\u062E\u0648\u0627\u0647\u0645",
                "\u067E\u0631\u0686\u0645 \u0627\u06CC\u0631\u0627\u0646",
                "\u0645\u06CC\u200C\u062E\u0648\u0627\u0647\u0645 \u06AF\u0632\u0627\u0631\u0634 \u0628\u0646\u0648\u06CC\u0633\u0645",
                "\u0686\u0627\u06CC \u0648 \u06A9\u062A\u0627\u0628\u200C\u062E\u0627\u0646\u0647",
                "\u06AF\u0644 \u0648 \u0686\u0627\u06CC 12",
                "abc \u0632\u0646\u062F\u06AF\u06CC def",
                "\u0633\u0644\u0627\u0645 \u06A9\u062A\u0627\u0628 \u0643\u062A\u0627\u0628",
            };

            foreach (string text in corpus)
            {
                Check("unshape(shape) " + text, ArabicShaper.UnshapeAll(ArabicShaper.Shape(text, out _)), text);

                string visual = ArabicText.ToVisual(text, out _);
                Check("round trip " + text, ArabicText.ToLogical(visual), text);
                Check("order consistent " + text, ArabicText.IsOrderConsistent(visual), true);
            }

            // Logical Persian text is shaped and reversed for drawing, like Arabic.
            CheckNormalized("normalize persian", "\u067E\u0631\u0686\u0645", "\uFEE2\uFB7C\uFEAE\uFB58", true);   // parcham, flag
            CheckNormalized("normalize persian", "\u06A9\u062A\u0627\u0628\u062E\u0627\u0646\u0647", "\uFEEA\uFEE7\uFE8E\uFEA8\uFE91\uFE8E\uFE98\uFB90", true);   // ketabkhaneh, library
            CheckNormalized("normalize persian", "\u0645\u06CC\u200C\u062E\u0648\u0627\u0647\u0645", "\uFEE2\uFEEB\uFE8D\uFEEE\uFEA7\u200C\uFBFD\uFEE3", true);   // mikhaham, "I want"
            CheckNormalized("normalize persian sentence", "\u067E\u0631\u0686\u0645 \u0627\u06CC\u0631\u0627\u0646", "\uFEE5\uFE8D\uFEAE\uFBFE\uFE8D \uFEE2\uFB7C\uFEAE\uFB58", true);

            // Search treats the Persian kaf and yeh as the Arabic ones, and ignores the non-joiner.
            Check("search match", ArabicSearch.Matches(Visual("\u0643\u062A\u0627\u0628"), Visual("\u06A9\u062A\u0627\u0628")), true);
            Check("search match", ArabicSearch.Matches(Visual("\u06A9\u062A\u0627\u0628"), Visual("\u0643\u062A\u0627\u0628")), true);
            Check("search match", ArabicSearch.Matches(Visual("\u0627\u064A\u0631\u0627\u0646"), Visual("\u0627\u06CC\u0631\u0627\u0646\u06CC")), true);
            Check("search match", ArabicSearch.Matches(Visual("\u0645\u06CC\u062E\u0648\u0627\u0647\u0645"), Visual("\u0645\u06CC\u200C\u062E\u0648\u0627\u0647\u0645")), true);
            Check("search keeps peh and beh apart", ArabicSearch.Matches(Visual("\u0628\u0631\u0686\u0645"), Visual("\u067E\u0631\u0686\u0645")), false);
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

            // A logical word comes out shaped and in visual order, so the letters join
            // and the line reads right to left.
            CheckNormalized("normalize logical", "\u0645\u0631\u062D\u0628\u0627",
                "\uFE8E\uFE92\uFEA3\uFEAE\uFEE3", true);

            // Numbers inside an Arabic sentence keep their own direction.
            CheckNormalized("normalize with digits", "\u0645\u0631\u062D\u0628\u0627 123 \u0639\u0627\u0644\u0645",
                "\uFEE2\uFEDF\uFE8E\uFECB 123 \uFE8E\uFE92\uFEA3\uFEAE\uFEE3", true);

            // A sentence that starts with English runs left to right as a whole;
            // only its Arabic run is reversed.
            CheckNormalized("normalize English first", "abc \u0645\u0631\u062D\u0628\u0627 def",
                "abc \uFE8E\uFE92\uFEA3\uFEAE\uFEE3 def", false);

            // Visual text is left exactly as stored: it was shaped and ordered before it
            // reached the game, and processing it again would reverse it a second time.
            string visual = "\uFEE3\uFEAE\uFEA3\uFE92\uFE8E";
            CheckNormalized("visual text untouched", visual, visual, true);

            // Normalizing twice changes nothing.
            foreach (string text in new[] { "\u0645\u0631\u062D\u0628\u0627", "abc \u0645\u0631\u062D\u0628\u0627 def", visual })
            {
                string once = Normalize(text, out _);
                Check("normalize is idempotent " + text, Normalize(once, out _), once);
            }

            // No base Arabic letter survives normalization: each one becomes a joined
            // presentation form.
            foreach (string text in new[] { "\u0645\u0631\u062D\u0628\u0627", "\u0644\u0627 \u0625\u0644\u0647 \u0625\u0644\u0627 \u0627\u0644\u0644\u0647", "\u0645\u0631\u062D\u0628\u0627 123 \u0639\u0627\u0644\u0645" })
            {
                string normalized = Normalize(text, out _);
                bool anyBaseLetter = false;
                foreach (char c in normalized)
                    anyBaseLetter |= DisplayText.IsLogicalArabicLetter(c);
                Check("no base letters left " + text, anyBaseLetter, false);
            }

            // Mixed text keeps its existing layout and only the unshaped letters are joined,
            // so the visual part stays where it was.
            string mixed = "\u0645\u0631\u062D\u0628\u0627 abc " + visual;
            string mixedOut = Normalize(mixed, out bool mixedRtl);
            Check("mixed keeps its tail", mixedOut.EndsWith(" abc " + visual, StringComparison.Ordinal), true);
            Check("mixed stays right to left", mixedRtl, true);

            CheckNormalized("normalize empty", "", "", false);
            CheckNormalized("normalize English", "Hello world", "Hello world", false);

            // Each line of a multi-line string is normalized separately and the line breaks
            // are preserved.
            Check("normalize lines", DisplayText.NormalizeLines("\u0645\u0631\u062D\u0628\u0627\n\u0639\u0627\u0644\u0645"),
                "\uFE8E\uFE92\uFEA3\uFEAE\uFEE3\n\uFEE2\uFEDF\uFE8E\uFECB");
            Check("normalize single line", DisplayText.NormalizeLines("Hello"), "Hello");
        }

        // ---- Dashes and colons that the game appends to a translated phrase ----

        private static string Visual(string logical)
        {
            return ArabicText.ToVisual(logical, out _);
        }

        private static void RuntimeAffixTests()
        {
            Section("dashes and colons added at run time");

            // Phrases from the scenario screen: "silver", "packaged survival meal", "start with".
            string silver = Visual("\u0641\u0636\u0629");
            string meal = Visual("\u0648\u062C\u0628\u0629 \u0646\u062C\u0627\u0629 \u0645\u063A\u0644\u0641\u0629");
            string startWith = Visual("\u0627\u0644\u0628\u062F\u0621 \u0645\u0639");

            // "- phrase x800": the dash moves to the right edge and the amount to the left end.
            CheckAffix("dash and amount", "- " + silver + " x800", "x800 " + silver + " -");
            CheckAffix("dash and amount, long phrase", "- " + meal + " x50", "x50 " + meal + " -");
            CheckAffix("dash, no amount", "- " + silver, silver + " -");
            CheckAffix("dash, indent", "  - " + silver + " x3", "x3 " + silver + " -  ");

            // The amount is moved only for a list entry; the rest of the line is unchanged.
            CheckAffix("amount without a dash stays", silver + " x800", silver + " x800");

            // "phrase:": the colon moves to the left end.
            CheckAffix("closing colon", startWith + ":", ":" + startWith);
            CheckAffix("closing colon, trailing blank", startWith + ": ", ":" + startWith);
            CheckAffix("dash and colon", "- " + startWith + ":", ":" + startWith + " -");

            // The game's scenario lines have no space after the dash: "-Silver x800".
            CheckAffix("dash without a blank, with amount", "-" + silver + " x800", "x800 " + silver + "-");
            CheckAffix("dash without a blank, long phrase", "-" + meal + " x50", "x50 " + meal + "-");
            CheckAffix("dash without a blank, alone", "-" + silver, silver + "-");

            // A heading wrapped in a colour tag: the colon moves inside the tags, which stay around it.
            string open = "\uE000";
            string close = "\uE001";
            CheckAffix("tagged heading", open + startWith + ":" + close, open + ":" + startWith + close);
            CheckAffix("tagged heading with a dash", open + "- " + startWith + ":" + close, open + ":" + startWith + " -" + close);
            CheckAffix("tag between phrase and colon", open + startWith + close + ":", open + ":" + startWith + close);

            // "phrase: value": the value moves to the left end and the colon stays beside the phrase.
            string movement = Visual("\u0635\u0639\u0648\u0628\u0629 \u0627\u0644\u062D\u0631\u0643\u0629");
            string baseliner = Visual("\u0627\u0644\u0628\u0634\u0631\u064A \u0627\u0644\u0623\u0633\u0627\u0633\u064A");
            CheckAffix("label and value", movement + ": 1", "1 :" + movement);
            CheckAffix("label and value, unit", movement + ": 16.2C (4C to 29C)", "16.2C (4C to 29C) :" + movement);
            CheckAffix("dash, label and value", "- " + baseliner + ": 82%", "82% :" + baseliner + " -");
            CheckAffix("tagged value stays", movement + ": " + open + "+30" + close, movement + ": " + open + "+30" + close);

            // "phrase (extra)": a plain bracket group moves to the left end.
            string clear = Visual("\u0645\u0636\u0627\u0621");
            CheckAffix("bracket group", clear + " (69%)", "(69%) " + clear);
            CheckAffix("bracket group with Arabic stays", clear + " (" + silver + ")", clear + " (" + silver + ")");
            CheckAffix("bracket group alone stays", "(69%)", "(69%)");
            CheckAffix("bracket group first stays", "(69%) " + clear, "(69%) " + clear);

            // Strings that are already in the right order are not changed.
            CheckAffix("full stop at the left stays", "." + silver, "." + silver);
            CheckAffix("colon at the left stays", ":" + startWith, ":" + startWith);
            CheckAffix("value and colon already ordered stays", "82% :" + silver, "82% :" + silver);
            CheckAffix("time after a phrase stays", silver + " 10:30", silver + " 10:30");
            CheckAffix("value after a colon moves to the left end", silver + ": 55%", "55% :" + silver);
            CheckAffix("negative number stays", "-5 " + silver, "-5 " + silver);
            CheckAffix("English entry stays", "- Hussein x5", "- Hussein x5");
            CheckAffix("English name after the phrase stays", silver + " Hussein", silver + " Hussein");
            CheckAffix("colon after a name stays", "Hussein:", "Hussein:");
            CheckAffix("short text stays", "-", "-");
            CheckAffix("empty stays", "", "");

            // Applying the repair twice gives the same result as applying it once.
            foreach (string text in new[]
            {
                "- " + silver + " x800", "- " + meal + " x50", startWith + ":", "- " + startWith + ":",
                "  - " + silver, silver, "." + silver,
                "-" + silver + " x800", movement + ": 1", "- " + baseliner + ": 82%", clear + " (69%)",
                "\uE000" + startWith + ":\uE001",
            })
            {
                string once = DisplayText.MirrorRuntimeAffixes(text);
                Check("affix repair is idempotent " + text, DisplayText.MirrorRuntimeAffixes(once), once);
            }

            // The repair is applied through Normalize for visual text, as the drawing code calls it.
            string normalized = Normalize("- " + silver + " x800", out bool rtl);
            Check("normalize moves the dash", normalized, "x800 " + silver + " -");
            Check("normalize keeps the direction", rtl, true);
            Check("normalize moves the colon", Normalize(startWith + ":", out _), ":" + startWith);

            // The settings option turns the repair off.
            DisplayText.MirrorAffixesEnabled = false;
            Check("switched off: dash stays", Normalize("- " + silver + " x800", out _), "- " + silver + " x800");
            Check("switched off: colon stays", Normalize(startWith + ":", out _), startWith + ":");
            DisplayText.MirrorAffixesEnabled = true;

            // Consistency check: the same line stored in reading order goes through the
            // bidirectional algorithm instead, and must produce exactly the same output as
            // the visual line after the repair.
            string logicalSilver = "\u0641\u0636\u0629";
            string logicalMeal = "\u0648\u062C\u0628\u0629 \u0646\u062C\u0627\u0629 \u0645\u063A\u0644\u0641\u0629";
            string logicalStart = "\u0627\u0644\u0628\u062F\u0621 \u0645\u0639";

            foreach (var pair in new[]
            {
                new[] { "- " + logicalSilver + " x800", "- " + silver + " x800" },
                new[] { "- " + logicalMeal + " x50", "- " + meal + " x50" },
                new[] { logicalStart + ":", startWith + ":" },
                new[] { "-" + logicalSilver + " x800", "-" + silver + " x800" },
                new[] { "\u0635\u0639\u0648\u0628\u0629 \u0627\u0644\u062D\u0631\u0643\u0629: 1", movement + ": 1" },
                // (A value with a percent sign is left out on purpose: the bidirectional algorithm
                // turns digits after Arabic letters into Arabic numbers and moves the "%" in front
                // of them, while the repair keeps the game's "82%" as it was written.)
                new[] { "- \u0627\u0644\u0628\u0634\u0631\u064A \u0627\u0644\u0623\u0633\u0627\u0633\u064A: 82", "- " + baseliner + ": 82" },
            })
            {
                Check("logical and visual agree: " + pair[0],
                    Normalize(pair[1], out _), Normalize(pair[0], out _));
            }
        }

        // ---- Rich-text tags inside the pieces the game concatenates ----

        // Visual text of a sentence that mixes Arabic and Latin names, laid out right to left.
        private static string VisualRtl(string logical)
        {
            return UnicodeBidi.Reorder(ArabicShaper.Shape(logical, out _), 1);
        }

        // The game colours a pawn's name, for example <color=#d09b61>Ruiz</color>.
        private static string Gold(string text)
        {
            return "<color=#d09b61>" + text + "</color>";
        }

        private static string ColourNames(string text)
        {
            return text.Replace("Ruiz", Gold("Ruiz")).Replace("Flo", Gold("Flo"));
        }

        // Runs a line through the same steps as FullPipeline: tags become markers, the line is
        // normalized with the marker table, and the tags are restored.
        private static string ThroughPipeline(string line)
        {
            PlaceholderProtector.ProtectedText p = PlaceholderProtector.Protect(line);
            string normalized = DisplayText.Normalize(p.Text, out _, p.Placeholders);
            return PlaceholderProtector.Restore(normalized, p.Placeholders);
        }

        private static void TaggedAffixTests()
        {
            Section("coloured names in a glued line");

            string cause = Visual("السبب");     // "Cause"

            // The health tab's "Cause: Ruiz cut Flo in the left leg." The game colours both names.
            // Ruiz comes last in the visual string, so the line ends with a closing tag; it does not
            // wrap the whole line but closes the tag opened for the name.
            string sentence = VisualRtl("Ruiz شقت Flo في الساق اليسرى.");
            string plainOut = DisplayText.Normalize(cause + ": " + sentence, out _);
            Check("plain line: the phrase goes to the right end", plainOut.EndsWith(" :" + cause, StringComparison.Ordinal), true);

            string taggedIn = cause + ": " + ColourNames(sentence);
            string taggedOut = ThroughPipeline(taggedIn);
            Check("coloured value moves like a plain one", taggedOut, ColourNames(plainOut));
            Check("coloured value, repaired twice", ThroughPipeline(taggedOut), taggedOut);

            // A name at the start of the visual string (an opening tag right after the colon).
            string first = VisualRtl("شقت Ruiz");
            Check("name first in the value", ThroughPipeline(cause + ": " + ColourNames(first)),
                ColourNames(DisplayText.Normalize(cause + ": " + first, out _)));

            // The same line without a marker table: the plain case is unchanged.
            Check("plain line is unchanged by the table", ThroughPipeline(cause + ": " + sentence), plainOut);

            // Tags that wrap the whole line stay around the result.
            string startWith = Visual("البدء مع");
            Check("tagged heading", ThroughPipeline("<color=red>" + startWith + ":</color>"),
                "<color=red>:" + startWith + "</color>");
            Check("tag between phrase and colon", ThroughPipeline("<b>" + startWith + "</b>:"),
                ":<b>" + startWith + "</b>");

            // A tag that opens in the phrase and closes in the value cannot move with either part, so the line is unchanged.
            string straddle = "<b>" + cause + ": x</b> y";
            Check("tag across the colon stays", ThroughPipeline(straddle), straddle);

            // A list entry whose name comes last: the dash must stay outside the colour tag.
            string silver = Visual("فضة");
            Check("dash before a coloured phrase", ThroughPipeline("- " + Gold(silver)), Gold(silver) + " -");
            Check("dash, coloured phrase and amount", ThroughPipeline("- " + Gold(silver) + " x800"), "x800 " + Gold(silver) + " -");

            // Without the marker table the tags are unknown, so the line is left unchanged.
            string open = "\uE000";
            string close = "\uE001";
            string raw = cause + ": " + open + "Ruiz" + close;
            Check("no table: tagged value stays", DisplayText.MirrorRuntimeAffixes(raw), raw);
        }

        private static string EntryOf(string label, int paragraph)
        {
            PlaceholderProtector.ProtectedText p = PlaceholderProtector.Protect(label);
            string[] paragraphs = p.Text.Split('\n');
            string mirrored = DisplayText.MirrorListMarker(paragraphs[paragraph], p.Text, p.Placeholders);
            return PlaceholderProtector.Restore(mirrored, p.Placeholders);
        }

        private static void NestedColonTests()
        {
            Section("a colon inside a bracket group");

            // The pawn's inspiration line: "Inspired: Recruitment (Expires in: 7.1 days)".
            // The game builds it in reading order from translated pieces, each in visual order,
            // with a colon inside the brackets.
            string head = VisualRtl("ملهم: تجنيد ملهم");
            string phrase = VisualRtl("تنتهي صلاحيته في");
            string days = VisualRtl("7.1 أيام");
            string game = head + " (" + phrase + ": " + days + ")";

            string expected = "(" + days + " :" + phrase + ") " + head;
            Check("group moves as a whole, colon mirrored inside", ThroughPipeline(game), expected);
            Check("repaired twice", ThroughPipeline(expected), expected);

            // The same sentence in logical order, laid out by the bidirectional algorithm, has the
            // same shape: the group at the left end with "value :phrase" inside it.
            string byAlgorithm = VisualRtl("ملهم: تجنيد ملهم (تنتهي صلاحيته في: 7.1 أيام)");
            Check("same as the bidi algorithm for the whole sentence", expected, byAlgorithm);

            // Each bracket still faces the text it encloses.
            Check("opens at the left end", expected[0], '(');
            Check("closes before the head", expected.IndexOf(") " + head, StringComparison.Ordinal) > 0, true);

            // Coloured value inside the group: the tags travel with the value.
            string name = Gold("Ruiz");
            Check("coloured value inside the group",
                ThroughPipeline(head + " (" + phrase + ": " + name + ")"),
                "(" + name + " :" + phrase + ") " + head);

            // A group that is not last on the line, or is not closed, is never split.
            string unclosed = head + " (" + phrase + ": " + days;
            Check("unclosed group stays", ThroughPipeline(unclosed), unclosed);

            string twoGroups = head + " (" + phrase + ": 1) (" + phrase + ": 2)";
            Check("two groups stay", ThroughPipeline(twoGroups), twoGroups);

            string trailing = head + " (" + phrase + ": " + days + ") x2";
            Check("text after the group stays", ThroughPipeline(trailing), trailing);

            // A list entry: the dash moves to the right end and the group stays whole.
            Check("list entry keeps the group whole",
                ThroughPipeline("- " + head + " (" + phrase + ": 5)"),
                head + " (" + phrase + ": 5) -");

            // A colon after the group is the colon of the line: it and the value swap places as in
            // any "phrase: value", and the label (head and group) stays as the game built it.
            string colonAfter = head + " (" + phrase + "): " + days;
            Check("colon after the group moves with the value", ThroughPipeline(colonAfter), days + " :" + head + " (" + phrase + ")");
            Check("group without a colon", ThroughPipeline(head + " (69%)"), "(69%) " + head);

            // Without the marker table the tags are unknown, so a value that contains a marker is not moved.
            string raw = head + " (" + phrase + ": \uE000Ruiz\uE001)";
            Check("no table: tagged value stays", DisplayText.MirrorRuntimeAffixes(raw), raw);
        }

        private static void RepeatCountTests()
        {
            Section("a repeat count before the colon");

            // Faction tab, "Recent events": "  - <event>[ xN]: <goodwill>", with the goodwill coloured by the game.
            string green = "<color=#88e044>", end = "</color>";
            string trader = VisualRtl("تاجر");
            string gift = VisualRtl("قدم هدية");

            // Without a count the line is already correct and serves as the reference shape.
            Check("event without a count", ThroughPipeline("  - " + gift + ": " + green + "+68" + end),
                green + "+68" + end + " :" + gift + " -  ");

            // With a count the colon follows the number: the count stays beside the phrase, on its left.
            Check("event with a count", ThroughPipeline("  - " + trader + " x2: " + green + "+16" + end),
                green + "+16" + end + " :x2 " + trader + " -  ");
            Check("count of two digits", ThroughPipeline("- " + trader + " x10: +160"), "+160 :x10 " + trader + " -");
            Check("count with a decimal point", ThroughPipeline("- " + trader + " x2.5: +16"), "+16 :x2.5 " + trader + " -");
            Check("multiplication sign", ThroughPipeline("- " + trader + " ×2: +16"), "+16 :×2 " + trader + " -");

            // Without a list marker, or without a value.
            Check("no list marker", ThroughPipeline(trader + " x2: +16"), "+16 :x2 " + trader);
            Check("no value", ThroughPipeline(trader + " x2:"), ":x2 " + trader);

            // Repairing twice gives the same result.
            string once = ThroughPipeline("  - " + trader + " x2: " + green + "+16" + end);
            Check("repaired twice", ThroughPipeline(once), once);

            // Cases that must remain unchanged.
            Check("amount of a list entry", ThroughPipeline("- " + VisualRtl("فضة") + " x800"), "x800 " + VisualRtl("فضة") + " -");
            string right = "+16 :x2 " + trader;
            Check("already in order", ThroughPipeline(right), right);
            Check("Latin phrase", ThroughPipeline("Trader x2: +16"), "Trader x2: +16");

            // A plain number is not a count: the label stays whole and only the colon and value move.
            Check("a number that is not a count", ThroughPipeline(trader + " 2: +16"), "+16 :" + trader + " 2");
        }

        private static void MoreAffixShapesTests()
        {
            Section("other lines the game builds in reading order");

            string cut = VisualRtl("قطع");
            string knife = VisualRtl("نصل سكين");
            string ratio = VisualRtl("نسبة");
            string thing = VisualRtl("شيء");
            string yellow = "<color=#ffff00>", green = "<color=#88e044>", end = "</color>";

            // Colon after a bracket group: the group is plain ASCII, so it stays beside the phrase.
            Check("colon after an ASCII group", ThroughPipeline(cut + " (x2): 6.4"), "6.4 :(x2) " + cut);
            Check("same with a list marker", ThroughPipeline("- " + cut + " (x2): 6.4"), "6.4 :(x2) " + cut + " -");
            Check("group with Arabic stays in the label", ThroughPipeline(cut + " (" + knife + "): 6.4"), "6.4 :" + cut + " (" + knife + ")");

            // Colon after a number or a percent.
            Check("colon after a percent", ThroughPipeline(ratio + " 50%: ok"), "ok :" + ratio + " 50%");
            Check("colon after a number", ThroughPipeline(thing + " 5: +3"), "+3 :" + thing + " 5");

            // The game colours the phrase, and the colon may sit inside or outside the colour.
            Check("colon inside the colour", ThroughPipeline(yellow + cut + ":" + end + " 5"), "5 :" + yellow + cut + end);
            Check("colon outside the colour", ThroughPipeline(yellow + cut + end + ": 5"), "5 :" + yellow + cut + end);
            Check("both coloured", ThroughPipeline(yellow + cut + ":" + end + " " + green + "5" + end),
                green + "5" + end + " :" + yellow + cut + end);
            Check("list marker, colon inside the colour", ThroughPipeline("- " + yellow + cut + ":" + end + " 5"),
                "5 :" + yellow + cut + end + " -");

            // Two colons: the value is a "phrase: value" itself.
            Check("two colons", ThroughPipeline(cut + ": " + knife + ": 5"), "5 :" + knife + " :" + cut);
            Check("two colons, list entry", ThroughPipeline("- " + cut + ": " + knife + ": 5"), "5 :" + knife + " :" + cut + " -");

            // Bracket group, then the count, then the colon.
            Check("group, count and colon", ThroughPipeline("- " + cut + " (" + knife + ") x2: +16"),
                "+16 :x2 " + cut + " (" + knife + ") -");
            Check("ASCII group, count and colon", ThroughPipeline("- " + cut + " (x3) x2: +16"),
                "+16 :x2 (x3) " + cut + " -");

            // Repairing any of these twice gives the same result.
            string[] built =
            {
                cut + " (x2): 6.4",
                "- " + cut + " (x2): 6.4",
                cut + " (" + knife + "): 6.4",
                ratio + " 50%: ok",
                thing + " 5: +3",
                yellow + cut + ":" + end + " 5",
                yellow + cut + end + ": " + green + "5" + end,
                cut + ": " + knife + ": 5",
                "- " + cut + " (" + knife + ") x2: +16",
                "- " + cut + " (x3) x2: +16",
            };

            foreach (string line in built)
            {
                string once = ThroughPipeline(line);
                Check("repaired twice: " + once, ThroughPipeline(once), once);
            }

            // Lines that are already in order, and lines without Arabic, are left unchanged.
            foreach (string right in new[]
            {
                VisualRtl("قطع (سكين): 6.4"),
                VisualRtl("قطع 5: +3"),
                VisualRtl("نسبة 50%: جيد"),
                VisualRtl("قطع: سكين نصل: 5"),
                VisualRtl("- قطع (x2): 6.4"),
            })
            {
                Check("already in order: " + right, ThroughPipeline(right), right);
            }

            // A line with dozens of colons is a list or prose rather than one "phrase: value", so it is
            // left unchanged (which also keeps the work bounded however long the line is).
            string many = string.Empty;
            for (int i = 0; i < 400; i++)
                many += cut + " (" + i + "): ";
            Check("hundreds of colons stay as built", ThroughPipeline(many + "5"), many + "5");

            string few = string.Empty;
            for (int i = 0; i < 4; i++)
                few += cut + ": ";
            Check("a few colons are still repaired", ThroughPipeline(few + "5") != few + "5", true);

            foreach (string latin in new[] { "Cut (x2): 6.4", "Ratio 50%: ok", "Thing 5: +3", "Cut: Knife: 5", "- Cut (x2) x2: +16" })
                Check("Latin line: " + latin, ThroughPipeline(latin), latin);
        }

        private static void ListMarkerTests()
        {
            Section("list entries without Arabic in an Arabic label");

            string head = Visual("هؤلاء المستعمرون") + ":";

            // "  - " + coloured name, as the rescue alert builds it.
            string label = head + "\n  - " + Gold("Ruiz") + "\n\nend";
            Check("dash goes to the right end", EntryOf(label, 1), Gold("Ruiz") + " -  ");
            Check("plain name", EntryOf(head + "\n- Ruiz", 1), "Ruiz -");
            Check("name with an amount keeps its order", EntryOf(head + "\n- Hussein x5", 1), "Hussein x5 -");
            Check("other markers", EntryOf(head + "\n* Ruiz", 1), "Ruiz *");

            // Applying the repair twice gives the same result.
            Check("list marker is stable", DisplayText.MirrorListMarker("Ruiz -  ", label), "Ruiz -  ");

            // The bidirectional algorithm, given the same entry as a paragraph of a right-to-left label,
            // produces the same result.
            Check("agrees with the bidi algorithm", EntryOf(head + "\n  - Ruiz", 1), UnicodeBidi.Reorder("  - Ruiz", 1));
            Check("agrees with the bidi algorithm, no indent", EntryOf(head + "\n- Ruiz", 1), UnicodeBidi.Reorder("- Ruiz", 1));

            // Cases that must remain unchanged.
            Check("English label stays", EntryOf("These colonists are down:\n  - " + Gold("Ruiz"), 1), "  - " + Gold("Ruiz"));
            Check("label led by Latin text stays", EntryOf("Colonists: مرحبا\n- Ruiz", 1), "- Ruiz");
            Check("a number is not a list entry", EntryOf(head + "\n-5 apples", 1), "-5 apples");
            Check("dash alone stays", EntryOf(head + "\n- ", 1), "- ");
            Check("no marker stays", EntryOf(head + "\nRuiz", 1), "Ruiz");
            Check("line with Arabic is left to the affix repair", EntryOf(head + "\n- " + Visual("فضة"), 1),
                "- " + Visual("فضة"));

            // A label stored in reading order counts as right to left too.
            Check("logical Arabic label", EntryOf("هؤلاء:\n- Ruiz", 1), "Ruiz -");

            // The settings option turns it off together with the other affix repairs.
            DisplayText.MirrorAffixesEnabled = false;
            Check("switched off: list marker stays", EntryOf(head + "\n- Ruiz", 1), "- Ruiz");
            DisplayText.MirrorAffixesEnabled = true;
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

        // ---- Helpers ----

        // Reads lines from standard input and prints their visual order, so the output can be
        // compared with another bidi implementation.
        private static void CompareMode()
        {
            Console.OutputEncoding = Encoding.UTF8;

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
