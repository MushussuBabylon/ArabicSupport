namespace ArabicSupport.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using ArabicSupport.Core;
    using ArabicSupport.TextInput;

    /// <summary>Tests of bidi ordering, shaping and normalization.</summary>
    internal static partial class Program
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
            ExtendedLetterTests();
            TextWorldTests();
            NormalizeTests();
            RuntimeAffixTests();
            TaggedAffixTests();
            ListMarkerTests();
            NestedColonTests();
            RepeatCountTests();
            MoreAffixShapesTests();
            TranslationPipelineTests();
            TaggedTextTests();
            FieldTextTests();
            RulePackOrderTests();
            MixedLineTests();
            RecipeTooltipTests();
            DeferredLogTests();

            Console.WriteLine();
            Console.WriteLine(failures == 0
                ? $"All {checks} checks passed."
                : $"{failures} of {checks} checks FAILED.");

            return failures == 0 ? 0 : 1;
        }

        private static void RecipeTooltipTests()
        {
            Section("recipe tooltip heading");

            var heading = new RecipeTooltipHeading();
            string replaces = "<color=#ff0000>يستبدل: </color>";
            string replacesTitle = "<b>يستبدل: </b>";

            // The heading is held, not drawn.
            IsTrue("recipe heading held", heading.TryHold(replaces, replaces, replacesTitle));
            IsTrue("recipe heading is held", heading.HasHeldHeading);

            // The next text comes out as heading + text, drawn as one label.
            IsTrue("recipe heading joined", heading.TryJoin("الذراع", out string joined));
            Check("recipe heading + names", joined, replaces + "الذراع");
            IsTrue("recipe heading cleared after join", !heading.HasHeldHeading);

            // The other heading form is held too.
            IsTrue("recipe title heading held", heading.TryHold(replacesTitle, replaces, replacesTitle));
            IsTrue("recipe title heading joined", heading.TryJoin("الساق", out joined));
            Check("recipe title heading + names", joined, replacesTitle + "الساق");

            // Other text is untouched: not held, not joined.
            IsTrue("recipe other heading untouched",
                !heading.TryHold("المكونات: ", replaces, replacesTitle));
            IsTrue("recipe other text not joined", !heading.TryJoin("المكونات: ", out joined));
            Check("recipe other text unchanged", joined, "المكونات: ");

            // Reset clears a held heading, so it cannot leak into the next tooltip.
            IsTrue("recipe heading held before reset", heading.TryHold(replaces, replaces, replacesTitle));
            heading.Reset();
            IsTrue("recipe reset clears held heading", !heading.HasHeldHeading);
            IsTrue("recipe no join after reset", !heading.TryJoin("الذراع", out joined));
            Check("recipe text unchanged after reset", joined, "الذراع");
        }

        private static void DeferredLogTests()
        {
            Section("deferred log");

            var log = new DeferredLog();
            log.EnqueueMessage("first");
            log.EnqueueWarning("second");
            log.EnqueueErrorOnce("third", 123);

            var drained = log.Drain();
            Check("deferred log count", drained.Count, 3);
            Check("deferred log order", drained[0].Message + "," + drained[1].Message + "," + drained[2].Message,
                "first,second,third");
            Check("deferred log kinds", drained[0].Kind + "," + drained[1].Kind + "," + drained[2].Kind,
                "Message,Warning,ErrorOnce");
            Check("deferred log error once id", drained[2].ErrorOnceId, 123);
            Check("deferred log empty after drain", log.Drain().Count, 0);
        }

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

            // Social log lines in an Arabic translation start with a name, which may be
            // English. With the paragraph direction set from the language, the name is
            // drawn rightmost and the full stop leftmost, as in a line that starts in Arabic.
            ParagraphDirection before = DisplayText.LogicalParagraphDirection;
            DisplayText.LogicalParagraphDirection = ParagraphDirection.RightToLeft;

            try
            {
                foreach (string line in new[]
                {
                    "Pace و Maker مزحا حول الأطعمة اللذيذة.",
                    "Pace علّق على ممارسة نرد إلى فاطمة.",
                })
                {
                    string drawn = Restored(line);
                    IsTrue("social log, name rightmost: " + line, drawn.EndsWith("Pace", StringComparison.Ordinal));
                    IsTrue("social log, full stop leftmost: " + line, drawn.StartsWith(".", StringComparison.Ordinal));
                }

                // A sign directly before a digit belongs to the number in a
                // label, so "-15" is drawn as "-15", not "15-", after Arabic
                // text. The field engine keeps the sign as it was: giving it
                // the digit's type there breaks ToLogical(ToVisual(x)) == x,
                // so ToVisual still shows "15-", "5+" and so on.
                foreach (string[] pair in new[]
                {
                    new[] { "- حبيبة سابقة: -15", "-15", "15-" },
                    new[] { "المزاج +5", "+5", "5+" },
                    new[] { "المزاج \u22125", "\u22125", "5\u2212" },
                    new[] { "التغيير (-15)", "(-15)", "(15-)" },
                    new[] { "-5 درجة", "-5", "5-" },
                    new[] { "من 5-10 أيام", "5-10", "5-10" },
                    new[] { "الفرق 5 - 3", "3 - 5", "3 - 5" },
                    new[] { "AK-47", "AK-47", "AK-47" },
                })
                {
                    string normalized = Restored(pair[0]);

                    // The two engines already disagree on a range: Normalize
                    // draws "5-10" as "10-5" in a right-to-left line and
                    // ToVisual keeps "5-10". The sign fix must not change
                    // either.
                    string normalizedPart = pair[0] == "من 5-10 أيام" ? "10-5" : pair[1];
                    IsTrue("number sign in Normalize: " + pair[0],
                        normalized.Contains(normalizedPart));

                    string visual = ArabicText.ToVisual(pair[0], out _);
                    IsTrue("number sign in ToVisual: " + pair[0],
                        visual.Contains(pair[2]));
                    Check("number sign round trip: " + pair[0],
                        ArabicText.ToLogical(visual, out _), pair[0]);
                }

                // The field engine must round-trip exactly, signs included.
                foreach (string text in new[]
                {
                    "من 5-", "ا5-", "+1ب", "سيف -1ب", "-5درجة",
                    "رقم 5- أ", "فصيل 2- الشمال",
                })
                {
                    Check("sign round trip: " + text,
                        ArabicText.ToLogical(ArabicText.ToVisual(text, out _), out _), text);
                }
            }
            finally
            {
                DisplayText.LogicalParagraphDirection = before;
            }
        }

        private static void ReorderTests()
        {
            Section("reordering");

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

            Same("Hello, world! 123", "Hello, world! 123");
            Same("", "");
            Same("\t  ", "\t  ");
        }

        private static void ShapingTests()
        {
            Section("shaping");

            Shaped("\uFEB3\uFEFC\uFEE1", "سلام");
            Shaped("\uFEFB", "لا");
            Shaped("\uFE8D", "ا");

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

            Shaped("\uFB56", "\u067E");
            Shaped("\uFB7A", "\u0686");
            Shaped("\uFB8A", "\u0698");
            Shaped("\uFB8E", "\u06A9");
            Shaped("\uFB92", "\u06AF");
            Shaped("\uFBFC", "\u06CC");

            Shaped("\uFB58\uFEAE\uFB7C\uFEE2", "\u067E\u0631\u0686\u0645");
            Shaped("\uFB94\uFEB0\uFE8D\uFEAD\uFEB5", "\u06AF\u0632\u0627\u0631\u0634");
            Shaped("\uFB8A\uFE8D\uFEDF\uFEEA", "\u0698\u0627\u0644\u0647");
            Shaped("\uFB7C\uFE8E\uFBFC", "\u0686\u0627\u06CC");
            Shaped("\uFB90\uFE98\uFE8E\uFE91\uFEA8\uFE8E\uFEE7\uFEEA", "\u06A9\u062A\u0627\u0628\u062E\u0627\u0646\u0647");
            Shaped("\uFE8D\uFBFE\uFEAE\uFE8D\uFEE7\uFBFD", "\u0627\u06CC\u0631\u0627\u0646\u06CC");
            Shaped("\uFEAF\uFEE7\uFEAA\uFB94\uFBFD", "\u0632\u0646\u062F\u06AF\u06CC");
            Shaped("\uFEE3\uFBFD\u200C\uFEA7\uFEEE\uFE8D\uFEEB\uFEE2", "\u0645\u06CC\u200C\u062E\u0648\u0627\u0647\u0645");

            Shaped("\uFE8D\uFB8A\uFEA9\uFEEB\uFE8E", "\u0627\u0698\u062F\u0647\u0627");

            foreach (char c in new[] { '\u067E', '\u0686', '\u0698', '\u06A9', '\u06AF', '\u06CC' })
                Check("shapeable " + (int)c, ArabicShaper.IsShapeableBase(c), true);
            Check("isolated form of farsi yeh", ArabicShaper.TryGetIsolated('\u06CC', out char isolatedYeh) ? isolatedYeh : '?', '\uFBFC');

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

            CheckNormalized("normalize persian", "\u067E\u0631\u0686\u0645", "\uFEE2\uFB7C\uFEAE\uFB58", true);
            CheckNormalized("normalize persian", "\u06A9\u062A\u0627\u0628\u062E\u0627\u0646\u0647", "\uFEEA\uFEE7\uFE8E\uFEA8\uFE91\uFE8E\uFE98\uFB90", true);
            CheckNormalized("normalize persian", "\u0645\u06CC\u200C\u062E\u0648\u0627\u0647\u0645", "\uFEE2\uFEEB\uFE8D\uFEEE\uFEA7\uFBFD\uFEE3", true);
            CheckNormalized("normalize persian sentence", "\u067E\u0631\u0686\u0645 \u0627\u06CC\u0631\u0627\u0646", "\uFEE5\uFE8D\uFEAE\uFBFE\uFE8D \uFEE2\uFB7C\uFEAE\uFB58", true);

            Check("search match", ArabicSearch.Matches(Visual("\u0643\u062A\u0627\u0628"), Visual("\u06A9\u062A\u0627\u0628")), true);
            Check("search match", ArabicSearch.Matches(Visual("\u06A9\u062A\u0627\u0628"), Visual("\u0643\u062A\u0627\u0628")), true);
            Check("search match", ArabicSearch.Matches(Visual("\u0627\u064A\u0631\u0627\u0646"), Visual("\u0627\u06CC\u0631\u0627\u0646\u06CC")), true);
            Check("search match", ArabicSearch.Matches(Visual("\u0645\u06CC\u062E\u0648\u0627\u0647\u0645"), Visual("\u0645\u06CC\u200C\u062E\u0648\u0627\u0647\u0645")), true);
            Check("search keeps peh and beh apart", ArabicSearch.Matches(Visual("\u0628\u0631\u0686\u0645"), Visual("\u067E\u0631\u0686\u0645")), false);

            // The drawn query from the search field must find the label whether
            // the label is still in logical order or already drawn. Reversing a
            // logical-order label made "فولاذ" find nothing while "ف" matched.
            Check("search drawn query, plain label", ArabicSearch.Matches(Visual("فولاذ"), "فولاذ مضغوط"), true);
            Check("search drawn query, drawn label", ArabicSearch.Matches(Visual("فولاذ"), Visual("فولاذ مضغوط")), true);

            // A pre-shaped, reordered translation works too, and so does a label
            // that mixes pre-shaped words with ordinary ones, such as an item
            // plus a typed name. Every word must be found in each form.
            foreach (string searchText in new[] { "فولاذ مضغوط", "ذرة", "أرز", "درع", "لا إله" })
            {
                string drawn = Visual(searchText);
                string[] labels = { searchText, drawn, drawn + " فاطمة" };
                string[] labelKinds = { "plain label", "drawn label", "mixed label" };

                for (int i = 0; i < labels.Length; i++)
                {
                    foreach (string word in searchText.Split(' '))
                    {
                        Check("search " + word + " in " + labelKinds[i] + " \"" + searchText + "\"",
                            ArabicSearch.Matches(Visual(word), labels[i]), true);
                    }
                }

                Check("search فاطمة in mixed label \"" + searchText + "\"",
                    ArabicSearch.Matches(Visual("فاطمة"), labels[2]), true);
            }

            // The game may search on a worker thread, where the normalised
            // label retry must not run. Plain and drawn labels still match
            // without it; only a mixed label needs the retry.
            Check("search drawn query, plain label, no retry",
                ArabicSearch.Matches(Visual("فولاذ"), "فولاذي", false), true);
            Check("search drawn query, drawn label, no retry",
                ArabicSearch.Matches(Visual("فولاذ"), Visual("فولاذ مضغوط"), false), true);
            Check("search mixed label needs the retry",
                ArabicSearch.Matches(Visual("فاطمة"), Visual("فولاذ مضغوط") + " فاطمة", false), false);
            Check("search mixed label with the retry",
                ArabicSearch.Matches(Visual("فاطمة"), Visual("فولاذ مضغوط") + " فاطمة", true), true);

            // Searches on several threads at once, with different queries, must
            // not corrupt the cache or the remembered query.
            string[] queries = { Visual("فولاذ"), Visual("كتاب"), Visual("سلام"), Visual("ذرة") };
            string[] searchLabels = { "فولاذ مضغوط", Visual("كتاب جديد"), "سلام يا صديقي", Visual("ذرة صفراء") };
            int searchFailures = 0;

            System.Threading.Tasks.Parallel.For(0, 4000, i =>
            {
                int k = i % queries.Length;

                if (!ArabicSearch.Matches(queries[k], searchLabels[k], false) ||
                    ArabicSearch.Matches(queries[k], searchLabels[(k + 1) % queries.Length], false))
                    System.Threading.Interlocked.Increment(ref searchFailures);
            });

            Check("search on several threads at once", searchFailures, 0);

        }


        private static void ExtendedLetterTests()
        {
            Section("extended Arabic-script letters, joiners and search");

            // Isolated forms of letters that used to stay unshaped: alef wasla, veh, tteh, ddal, oe, yeh barree.
            Shaped("\uFB50", "\u0671");
            Shaped("\uFB6A", "\u06A4");
            Shaped("\uFB66", "\u0679");
            Shaped("\uFB88", "\u0688");
            Shaped("\uFBD9", "\u06C6");
            Shaped("\uFBAE", "\u06D2");

            // Veh joins on both sides, like feh: initial in "vanilla", medial between two letters.
            Shaped("\uFB6C\uFE8E", "\u06A4\u0627");
            Shaped("\uFE91\uFB6D\uFE90", "\u0628\u06A4\u0628");
            // A right-joining letter takes its final form after a joining letter and does not join onwards.
            Shaped("\uFE91\uFB89\uFE8F", "\u0628\u0688\u0628");

            string[] corpus =
            {
                "\u06A4\u064A\u062A\u0627\u0645\u064A\u0646",
                "\u0671\u0644\u0633\u0644\u0627\u0645",
                "\u0679\u0645\u0627\u0679\u0631",
                "\u0688\u0627\u06A9\u0679\u0631",
                "\u06C6\u06CC\u063A\u0648\u0631",
                "\u06A4\u0627\u0646\u064A\u0644\u0627 12",
            };

            foreach (string text in corpus)
            {
                Check("unshape(shape) " + text, ArabicShaper.UnshapeAll(ArabicShaper.Shape(text, out _)), text);

                string visual = ArabicText.ToVisual(text, out _);
                Check("round trip " + text, ArabicText.ToLogical(visual), text);
                Check("order consistent " + text, ArabicText.IsOrderConsistent(visual), true);
            }

            foreach (char c in new[] { '\u0671', '\u0679', '\u0688', '\u06A4', '\u06C6', '\u06D2' })
                Check("shapeable " + (int)c, ArabicShaper.IsShapeableBase(c), true);

            // The zero width joiner asks for a cursive form; the non-joiner forbids one.
            Shaped("\uFE91\u200D", "\u0628\u200D");
            Shaped("\u200D\uFE90", "\u200D\u0628");
            Shaped("\uFE91\u200D\uFE90", "\u0628\u200D\u0628");
            Shaped("\uFE8F\u200C\uFE8F", "\u0628\u200C\u0628");

            // Invisible controls are not drawn (most shipped fonts have no glyph for them),
            // but a joiner inside a non-Arabic sequence is left alone.
            string drawn = Normalize("\u0645\u0631\u062D\u0628\u0627\u200F", out _);
            Check("right-to-left mark is not drawn", drawn.IndexOf('\u200F'), -1);
            drawn = Normalize("\u0628\u200D\u0628", out _);
            Check("joiner is not drawn", drawn, "\uFE90\uFE91");
            drawn = Normalize("\u0645\u0631\u062D\u0628\u0627 \U0001F468\u200D\U0001F469", out _);
            Check("emoji joiner is kept", drawn.IndexOf('\u200D') >= 0, true);

            // Whole-word ligatures are kept as the single character when editing, and are
            // expanded only for search.
            Check("allah ligature is kept", ArabicShaper.UnshapeAll("\uFDF2"), "\uFDF2");
            Check("bismillah ligature is kept", ArabicShaper.UnshapeAll("\uFDFD"), "\uFDFD");
            Check("allah ligature round trip",
                ArabicText.ToLogical(ArabicText.ToVisual("\u0639\u0628\u062F \uFDF2", out _)),
                "\u0639\u0628\u062F \uFDF2");
            Check("salla ligature round trip",
                ArabicText.ToLogical(ArabicText.ToVisual("\u0645\u062D\u0645\u062F \uFDFA", out _)),
                "\u0645\u062D\u0645\u062F \uFDFA");
            Check("search allah ligature by its word",
                ArabicSearch.Matches(Visual("\u0627\u0644\u0644\u0647"), "\uFDF2"), true);
            Check("search allah word by its ligature",
                ArabicSearch.Matches("\uFDF2", Visual("\u0627\u0644\u0644\u0647")), true);
            Check("search salla ligature by its words",
                ArabicSearch.Matches(Visual("\u0635\u0644\u0649 \u0627\u0644\u0644\u0647 \u0639\u0644\u064A\u0647 \u0648\u0633\u0644\u0645"), "\uFDFA"), true);
            Check("search bismillah ligature by its words",
                ArabicSearch.Matches(Visual("\u0628\u0633\u0645 \u0627\u0644\u0644\u0647"), "\uFDFD"), true);
            Check("plain sentence with allah ligature draws in order",
                Normalize("\u0639\u0628\u062F \uFDF2", out _),
                "\uFDF2 " + ArabicText.ToVisual("\u0639\u0628\u062F", out _));

            // Search: digits in any of the three sets, alef wasla, hamza seats and Urdu heh/yeh match.
            Check("search Arabic-Indic digit", ArabicSearch.Matches(Visual("\u0643\u062A\u0627\u0628 \u0665"), Visual("\u0643\u062A\u0627\u0628 5")), true);
            Check("search Eastern digit", ArabicSearch.Matches(Visual("\u0643\u062A\u0627\u0628 5"), Visual("\u0643\u062A\u0627\u0628 \u06F5")), true);
            Check("search alef wasla", ArabicSearch.Matches(Visual("\u0627\u0644\u0633\u0644\u0627\u0645"), Visual("\u0671\u0644\u0633\u0644\u0627\u0645")), true);
            Check("search hamza seat", ArabicSearch.Matches(Visual("\u0645\u0633\u0648\u0648\u0644"), Visual("\u0645\u0633\u0624\u0648\u0644")), true);
            Check("search veh word", ArabicSearch.Matches(Visual("\u06A4\u0627\u0646\u064A\u0644\u0627"), Visual("\u06A4\u0627\u0646\u064A\u0644\u0627")), true);
            Check("search keeps veh and feh apart", ArabicSearch.Matches(Visual("\u0641\u0627\u0646\u064A\u0644\u0627"), Visual("\u06A4\u0627\u0646\u064A\u0644\u0627")), false);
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

            CheckNormalized("normalize logical", "\u0645\u0631\u062D\u0628\u0627",
                "\uFE8E\uFE92\uFEA3\uFEAE\uFEE3", true);

            CheckNormalized("normalize with digits", "\u0645\u0631\u062D\u0628\u0627 123 \u0639\u0627\u0644\u0645",
                "\uFEE2\uFEDF\uFE8E\uFECB 123 \uFE8E\uFE92\uFEA3\uFEAE\uFEE3", true);

            CheckNormalized("normalize English first", "abc \u0645\u0631\u062D\u0628\u0627 def",
                "abc \uFE8E\uFE92\uFEA3\uFEAE\uFEE3 def", false);

            string visual = "\uFEE3\uFEAE\uFEA3\uFE92\uFE8E";
            CheckNormalized("visual text untouched", visual, visual, true);

            foreach (string text in new[] { "\u0645\u0631\u062D\u0628\u0627", "abc \u0645\u0631\u062D\u0628\u0627 def", visual })
            {
                string once = Normalize(text, out _);
                Check("normalize is idempotent " + text, Normalize(once, out _), once);
            }

            foreach (string text in new[] { "\u0645\u0631\u062D\u0628\u0627", "\u0644\u0627 \u0625\u0644\u0647 \u0625\u0644\u0627 \u0627\u0644\u0644\u0647", "\u0645\u0631\u062D\u0628\u0627 123 \u0639\u0627\u0644\u0645" })
            {
                string normalized = Normalize(text, out _);
                bool anyBaseLetter = false;
                foreach (char c in normalized)
                    anyBaseLetter |= DisplayText.IsLogicalArabicLetter(c);
                Check("no base letters left " + text, anyBaseLetter, false);
            }

            string mixed = "\u0645\u0631\u062D\u0628\u0627 abc " + visual;
            string mixedOut = Normalize(mixed, out bool mixedRtl);
            Check("mixed keeps its tail", mixedOut.EndsWith(" abc " + visual, StringComparison.Ordinal), true);
            Check("mixed stays right to left", mixedRtl, true);

            CheckNormalized("normalize empty", "", "", false);
            CheckNormalized("normalize English", "Hello world", "Hello world", false);

            Check("normalize lines", DisplayText.NormalizeLines("\u0645\u0631\u062D\u0628\u0627\n\u0639\u0627\u0644\u0645"),
                "\uFE8E\uFE92\uFEA3\uFEAE\uFEE3\n\uFEE2\uFEDF\uFE8E\uFECB");
            Check("normalize single line", DisplayText.NormalizeLines("Hello"), "Hello");
        }

        private static string Visual(string logical)
        {
            return ArabicText.ToVisual(logical, out _);
        }

        private static void RuntimeAffixTests()
        {
            Section("dashes and colons added at run time");

            string silver = Visual("\u0641\u0636\u0629");
            string meal = Visual("\u0648\u062C\u0628\u0629 \u0646\u062C\u0627\u0629 \u0645\u063A\u0644\u0641\u0629");
            string startWith = Visual("\u0627\u0644\u0628\u062F\u0621 \u0645\u0639");

            CheckAffix("dash and amount", "- " + silver + " x800", "x800 " + silver + " -");
            CheckAffix("dash and amount, long phrase", "- " + meal + " x50", "x50 " + meal + " -");
            CheckAffix("dash, no amount", "- " + silver, silver + " -");
            CheckAffix("dash, indent", "  - " + silver + " x3", "x3 " + silver + " -  ");

            CheckAffix("amount without a dash stays", silver + " x800", silver + " x800");

            CheckAffix("closing colon", startWith + ":", ":" + startWith);
            CheckAffix("closing colon, trailing blank", startWith + ": ", ":" + startWith);
            CheckAffix("dash and colon", "- " + startWith + ":", ":" + startWith + " -");

            CheckAffix("dash without a blank, with amount", "-" + silver + " x800", "x800 " + silver + "-");
            CheckAffix("dash without a blank, long phrase", "-" + meal + " x50", "x50 " + meal + "-");
            CheckAffix("dash without a blank, alone", "-" + silver, silver + "-");

            string open = "\uE000";
            string close = "\uE001";
            CheckAffix("tagged heading", open + startWith + ":" + close, open + ":" + startWith + close);
            CheckAffix("tagged heading with a dash", open + "- " + startWith + ":" + close, open + ":" + startWith + " -" + close);
            CheckAffix("tag between phrase and colon", open + startWith + close + ":", open + ":" + startWith + close);

            string movement = Visual("\u0635\u0639\u0648\u0628\u0629 \u0627\u0644\u062D\u0631\u0643\u0629");
            string baseliner = Visual("\u0627\u0644\u0628\u0634\u0631\u064A \u0627\u0644\u0623\u0633\u0627\u0633\u064A");
            CheckAffix("label and value", movement + ": 1", "1 :" + movement);
            CheckAffix("label and value, unit", movement + ": 16.2C (4C to 29C)", "16.2C (4C to 29C) :" + movement);
            CheckAffix("dash, label and value", "- " + baseliner + ": 82%", "82% :" + baseliner + " -");
            CheckAffix("tagged value stays", movement + ": " + open + "+30" + close, movement + ": " + open + "+30" + close);

            string clear = Visual("\u0645\u0636\u0627\u0621");
            CheckAffix("bracket group", clear + " (69%)", "(69%) " + clear);
            CheckAffix("bracket group with Arabic stays", clear + " (" + silver + ")", clear + " (" + silver + ")");
            CheckAffix("bracket group alone stays", "(69%)", "(69%)");
            CheckAffix("bracket group first stays", "(69%) " + clear, "(69%) " + clear);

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

            string normalized = Normalize("- " + silver + " x800", out bool rtl);
            Check("normalize moves the dash", normalized, "x800 " + silver + " -");
            Check("normalize keeps the direction", rtl, true);
            Check("normalize moves the colon", Normalize(startWith + ":", out _), ":" + startWith);

            DisplayText.MirrorAffixesEnabled = false;
            Check("switched off: dash stays", Normalize("- " + silver + " x800", out _), "- " + silver + " x800");
            Check("switched off: colon stays", Normalize(startWith + ":", out _), startWith + ":");
            DisplayText.MirrorAffixesEnabled = true;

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
                new[] { "- \u0627\u0644\u0628\u0634\u0631\u064A \u0627\u0644\u0623\u0633\u0627\u0633\u064A: 82", "- " + baseliner + ": 82" },
            })
            {
                Check("logical and visual agree: " + pair[0],
                    Normalize(pair[1], out _), Normalize(pair[0], out _));
            }
        }

        /// <summary>Visual text of a sentence that mixes Arabic and Latin names, laid out right to left.</summary>
        private static string VisualRtl(string logical)
        {
            return UnicodeBidi.Reorder(ArabicShaper.Shape(logical, out _), 1);
        }

        /// <summary>Test name wrapped in a colour tag.</summary>
        private static string Gold(string text)
        {
            return "<color=#d09b61>" + text + "</color>";
        }

        private static string ColourNames(string text)
        {
            return text.Replace("Ruiz", Gold("Ruiz")).Replace("Flo", Gold("Flo"));
        }

        /// <summary>Runs a line through the same steps as FullPipeline.</summary>
        private static string ThroughPipeline(string line)
        {
            PlaceholderProtector.ProtectedText p = PlaceholderProtector.Protect(line);
            string normalized = DisplayText.Normalize(p.Text, out _, p.Placeholders);
            return PlaceholderProtector.Restore(normalized, p.Placeholders);
        }

        private static void TaggedAffixTests()
        {
            Section("coloured names in a glued line");

            string cause = Visual("السبب");

            string sentence = VisualRtl("Ruiz شقت Flo في الساق اليسرى.");
            string plainOut = DisplayText.Normalize(cause + ": " + sentence, out _);
            Check("plain line: the phrase goes to the right end", plainOut.EndsWith(" :" + cause, StringComparison.Ordinal), true);

            string taggedIn = cause + ": " + ColourNames(sentence);
            string taggedOut = ThroughPipeline(taggedIn);
            Check("coloured value moves like a plain one", taggedOut, ColourNames(plainOut));
            Check("coloured value, repaired twice", ThroughPipeline(taggedOut), taggedOut);

            string first = VisualRtl("شقت Ruiz");
            Check("name first in the value", ThroughPipeline(cause + ": " + ColourNames(first)),
                ColourNames(DisplayText.Normalize(cause + ": " + first, out _)));

            Check("plain line is unchanged by the table", ThroughPipeline(cause + ": " + sentence), plainOut);

            string startWith = Visual("البدء مع");
            Check("tagged heading", ThroughPipeline("<color=red>" + startWith + ":</color>"),
                "<color=red>:" + startWith + "</color>");
            Check("tag between phrase and colon", ThroughPipeline("<b>" + startWith + "</b>:"),
                ":<b>" + startWith + "</b>");

            string straddle = "<b>" + cause + ": x</b> y";
            Check("tag across the colon stays", ThroughPipeline(straddle), straddle);

            string silver = Visual("فضة");
            Check("dash before a coloured phrase", ThroughPipeline("- " + Gold(silver)), Gold(silver) + " -");
            Check("dash, coloured phrase and amount", ThroughPipeline("- " + Gold(silver) + " x800"), "x800 " + Gold(silver) + " -");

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

            string head = VisualRtl("ملهم: تجنيد ملهم");
            string phrase = VisualRtl("تنتهي صلاحيته في");
            string days = VisualRtl("7.1 أيام");
            string game = head + " (" + phrase + ": " + days + ")";

            string expected = "(" + days + " :" + phrase + ") " + head;
            Check("group moves as a whole, colon mirrored inside", ThroughPipeline(game), expected);
            Check("repaired twice", ThroughPipeline(expected), expected);

            string byAlgorithm = VisualRtl("ملهم: تجنيد ملهم (تنتهي صلاحيته في: 7.1 أيام)");
            Check("same as the bidi algorithm for the whole sentence", expected, byAlgorithm);

            Check("opens at the left end", expected[0], '(');
            Check("closes before the head", expected.IndexOf(") " + head, StringComparison.Ordinal) > 0, true);

            string name = Gold("Ruiz");
            Check("coloured value inside the group",
                ThroughPipeline(head + " (" + phrase + ": " + name + ")"),
                "(" + name + " :" + phrase + ") " + head);

            string unclosed = head + " (" + phrase + ": " + days;
            Check("unclosed group stays", ThroughPipeline(unclosed), unclosed);

            string twoGroups = head + " (" + phrase + ": 1) (" + phrase + ": 2)";
            Check("two groups stay", ThroughPipeline(twoGroups), twoGroups);

            string trailing = head + " (" + phrase + ": " + days + ") x2";
            Check("text after the group stays", ThroughPipeline(trailing), trailing);

            Check("list entry keeps the group whole",
                ThroughPipeline("- " + head + " (" + phrase + ": 5)"),
                head + " (" + phrase + ": 5) -");

            string colonAfter = head + " (" + phrase + "): " + days;
            Check("colon after the group moves with the value", ThroughPipeline(colonAfter), days + " :" + head + " (" + phrase + ")");
            Check("group without a colon", ThroughPipeline(head + " (69%)"), "(69%) " + head);

            string raw = head + " (" + phrase + ": \uE000Ruiz\uE001)";
            Check("no table: tagged value stays", DisplayText.MirrorRuntimeAffixes(raw), raw);
        }

        private static void RepeatCountTests()
        {
            Section("a repeat count before the colon");

            string green = "<color=#88e044>", end = "</color>";
            string trader = VisualRtl("تاجر");
            string gift = VisualRtl("قدم هدية");

            Check("event without a count", ThroughPipeline("  - " + gift + ": " + green + "+68" + end),
                green + "+68" + end + " :" + gift + " -  ");

            Check("event with a count", ThroughPipeline("  - " + trader + " x2: " + green + "+16" + end),
                green + "+16" + end + " :x2 " + trader + " -  ");
            Check("count of two digits", ThroughPipeline("- " + trader + " x10: +160"), "+160 :x10 " + trader + " -");
            Check("count with a decimal point", ThroughPipeline("- " + trader + " x2.5: +16"), "+16 :x2.5 " + trader + " -");
            Check("multiplication sign", ThroughPipeline("- " + trader + " ×2: +16"), "+16 :×2 " + trader + " -");

            Check("no list marker", ThroughPipeline(trader + " x2: +16"), "+16 :x2 " + trader);
            Check("no value", ThroughPipeline(trader + " x2:"), ":x2 " + trader);

            string once = ThroughPipeline("  - " + trader + " x2: " + green + "+16" + end);
            Check("repaired twice", ThroughPipeline(once), once);

            Check("amount of a list entry", ThroughPipeline("- " + VisualRtl("فضة") + " x800"), "x800 " + VisualRtl("فضة") + " -");
            string right = "+16 :x2 " + trader;
            Check("already in order", ThroughPipeline(right), right);
            Check("Latin phrase", ThroughPipeline("Trader x2: +16"), "Trader x2: +16");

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

            Check("colon after an ASCII group", ThroughPipeline(cut + " (x2): 6.4"), "6.4 :(x2) " + cut);
            Check("same with a list marker", ThroughPipeline("- " + cut + " (x2): 6.4"), "6.4 :(x2) " + cut + " -");
            Check("group with Arabic stays in the label", ThroughPipeline(cut + " (" + knife + "): 6.4"), "6.4 :" + cut + " (" + knife + ")");

            Check("colon after a percent", ThroughPipeline(ratio + " 50%: ok"), "ok :" + ratio + " 50%");
            Check("colon after a number", ThroughPipeline(thing + " 5: +3"), "+3 :" + thing + " 5");

            Check("colon inside the colour", ThroughPipeline(yellow + cut + ":" + end + " 5"), "5 :" + yellow + cut + end);
            Check("colon outside the colour", ThroughPipeline(yellow + cut + end + ": 5"), "5 :" + yellow + cut + end);
            Check("both coloured", ThroughPipeline(yellow + cut + ":" + end + " " + green + "5" + end),
                green + "5" + end + " :" + yellow + cut + end);
            Check("list marker, colon inside the colour", ThroughPipeline("- " + yellow + cut + ":" + end + " 5"),
                "5 :" + yellow + cut + end + " -");

            Check("two colons", ThroughPipeline(cut + ": " + knife + ": 5"), "5 :" + knife + " :" + cut);
            Check("two colons, list entry", ThroughPipeline("- " + cut + ": " + knife + ": 5"), "5 :" + knife + " :" + cut + " -");

            Check("group, count and colon", ThroughPipeline("- " + cut + " (" + knife + ") x2: +16"),
                "+16 :x2 " + cut + " (" + knife + ") -");
            Check("ASCII group, count and colon", ThroughPipeline("- " + cut + " (x3) x2: +16"),
                "+16 :x2 (x3) " + cut + " -");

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

            string label = head + "\n  - " + Gold("Ruiz") + "\n\nend";
            Check("dash goes to the right end", EntryOf(label, 1), Gold("Ruiz") + " -  ");
            Check("plain name", EntryOf(head + "\n- Ruiz", 1), "Ruiz -");
            Check("name with an amount keeps its order", EntryOf(head + "\n- Hussein x5", 1), "Hussein x5 -");
            Check("other markers", EntryOf(head + "\n* Ruiz", 1), "Ruiz *");

            Check("list marker is stable", DisplayText.MirrorListMarker("Ruiz -  ", label), "Ruiz -  ");

            Check("agrees with the bidi algorithm", EntryOf(head + "\n  - Ruiz", 1), UnicodeBidi.Reorder("  - Ruiz", 1));
            Check("agrees with the bidi algorithm, no indent", EntryOf(head + "\n- Ruiz", 1), UnicodeBidi.Reorder("- Ruiz", 1));

            Check("English label stays", EntryOf("These colonists are down:\n  - " + Gold("Ruiz"), 1), "  - " + Gold("Ruiz"));
            Check("label led by Latin text stays", EntryOf("Colonists: مرحبا\n- Ruiz", 1), "- Ruiz");
            Check("a number is not a list entry", EntryOf(head + "\n-5 apples", 1), "-5 apples");
            Check("dash alone stays", EntryOf(head + "\n- ", 1), "- ");
            Check("no marker stays", EntryOf(head + "\nRuiz", 1), "Ruiz");
            Check("line with Arabic is left to the affix repair", EntryOf(head + "\n- " + Visual("فضة"), 1),
                "- " + Visual("فضة"));

            Check("logical Arabic label", EntryOf("هؤلاء:\n- Ruiz", 1), "Ruiz -");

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

        /// <summary>Prints the visual order of lines read from standard input.</summary>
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
