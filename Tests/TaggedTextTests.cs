namespace ArabicSupport.Tests
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using System.Text.RegularExpressions;
    using ArabicSupport.Core;
    using ArabicSupport.TextInput;

    /// <summary>Tests of tagged text and the zero width non-joiner.</summary>
    internal static partial class Program
    {
        /// <summary>Test sentence.</summary>
        private const string Hello = "\u0645\u0631\u062D\u0628\u0627";
        private const string World = "\u0639\u0627\u0644\u0645";         // alam
        private const string Good = "\u062C\u064A\u062F";                // jayyid

        private static void TaggedTextTests()
        {
            Section("rich-text tags in logical text");

            DisplayText.LogicalParagraphDirection = ParagraphDirection.RightToLeft;

            try
            {
                TagsStayOnTheirWords();
                TagsAcrossScripts();
                TagsDoNotChangeTheLetters();
                UnbalancedTagsAreLeftAlone();
                WrappedTaggedLinesAreWellFormed();
                NonJoinerTests();
                ValueAfterColonTests();
            }
            finally
            {
                DisplayText.LogicalParagraphDirection = ParagraphDirection.FirstStrong;
            }
        }

        /// <summary>Tests of values written after a colon.</summary>
        private static void ValueAfterColonTests()
        {
            string gift = "\u0642\u062F\u0645 \u0647\u062F\u064A\u0629";
            string trader = "\u062A\u0627\u062C\u0631";
            string green = "<color=#00ff00>";

            Check("value: a colored signed number", Restored("- " + gift + " x2: " + green + "+13</color>").TrimEnd(),
                  green + "+13</color> :x2 " + VisualWord(gift) + " -");
            Check("value: a plain signed number", Restored("- " + trader + " x2: +5").TrimEnd(),
                  "+5 :x2 " + VisualWord(trader) + " -");
            Check("value: a number without a sign", Restored("- " + trader + " x2: 5").TrimEnd(),
                  "5 :x2 " + VisualWord(trader) + " -");
            Check("value: a negative number", Restored("- " + trader + " x2: -5").TrimEnd(),
                  "-5 :x2 " + VisualWord(trader) + " -");

            string shaped = ArabicShaper.Shape("- " + trader + " x2: +5", out _);
            Check("value: the plain algorithm joins the run", UnicodeBidi.Reorder(shaped, 1, out _, false).TrimEnd(),
                  "x2: +5 " + VisualWord(trader) + " -");

            string[] same =
            {
                "\u062D\u0633\u0646 \u0627\u0644\u0646\u064A\u0629: +73, \u062D\u0644\u064A\u0641",
                "- " + trader + " 2: +5",
                "- " + trader + " x2: " + gift,
                "- " + trader + " x2:+5",
            };

            foreach (string text in same)
            {
                string expected = UnicodeBidi.Reorder(ArabicShaper.Shape(text, out _), 1);
                Check("value: unchanged " + text, Restored(text), expected);
            }

            DisplayText.LogicalParagraphDirection = ParagraphDirection.FirstStrong;
            try
            {
                string latinFirst = "Alpha: +5 " + trader;
                Check("value: a left-to-right paragraph", Restored(latinFirst),
                      UnicodeBidi.Reorder(ArabicShaper.Shape(latinFirst, out _), 0));
            }
            finally
            {
                DisplayText.LogicalParagraphDirection = ParagraphDirection.RightToLeft;
            }
        }

        /// <summary>Normalizes a string the way the pipeline does: placeholders become markers first.</summary>
        private static string NormalizeTagged(string text, out List<string> placeholders)
        {
            PlaceholderProtector.ProtectedText p = PlaceholderProtector.Protect(text);
            placeholders = p.Placeholders;
            return DisplayText.Normalize(p.Text, out _, p.Placeholders);
        }

        /// <summary>The visual text with its tags written out as ordinary characters.</summary>
        private static string Restored(string text)
        {
            string normalized = NormalizeTagged(text, out List<string> placeholders);
            return PlaceholderProtector.Restore(normalized, placeholders);
        }

        /// <summary>The shaped and reordered form of each word of a plain sentence.</summary>
        private static string VisualWord(string word)
        {
            return DisplayText.Normalize(word, out _);
        }

        /// <summary>Returns the words that carry the given tag.</summary>
        private static List<string> WordsInside(string restored, string tagName)
        {
            var result = new List<string>();
            int depth = 0;
            var sb = new StringBuilder();

            foreach (string piece in Regex.Split(restored, "(<[^>]*>)"))
            {
                if (piece.StartsWith("</", StringComparison.Ordinal))
                {
                    if (piece == "</" + tagName + ">")
                        depth--;
                    continue;
                }

                if (piece.StartsWith("<", StringComparison.Ordinal) && piece.Length > 1)
                {
                    if (piece.StartsWith("<" + tagName, StringComparison.Ordinal))
                        depth++;
                    continue;
                }

                if (depth > 0)
                    sb.Append(piece);
            }

            foreach (string word in sb.ToString().Split(' '))
                if (word.Length > 0)
                    result.Add(word);

            return result;
        }

        private static bool IsWellFormed(string text)
        {
            var stack = new Stack<string>();

            foreach (Match m in Regex.Matches(text, "<(/?)([A-Za-z]+)[^>]*>"))
            {
                if (m.Groups[1].Value == "/")
                {
                    if (stack.Count == 0 || stack.Pop() != m.Groups[2].Value)
                        return false;
                }
                else
                {
                    stack.Push(m.Groups[2].Value);
                }
            }

            return stack.Count == 0;
        }

        private static void TagsStayOnTheirWords()
        {
            string coloured = Restored(Hello + " <color=#ff0000>" + World + "</color> " + Good);
            Check("coloured word keeps its colour", coloured,
                VisualWord(Good) + " <color=#ff0000>" + VisualWord(World) + "</color> " + VisualWord(Hello));

            string phrase = Restored("<b>" + Hello + " " + World + "</b> " + Good);
            Check("tagged phrase stays together", phrase,
                VisualWord(Good) + " <b>" + VisualWord(World) + " " + VisualWord(Hello) + "</b>");

            Check("tag at the start", Restored("<i>" + Hello + "</i> " + World),
                VisualWord(World) + " <i>" + VisualWord(Hello) + "</i>");
            Check("tag at the end", Restored(Hello + " <i>" + World + "</i>"),
                "<i>" + VisualWord(World) + "</i> " + VisualWord(Hello));

            Check("whole string coloured", Restored("<color=#d09b61>" + Hello + "</color>"),
                "<color=#d09b61>" + VisualWord(Hello) + "</color>");

            string nested = Restored("<color=#00ff00>" + Hello + " <b>" + World + "</b></color> " + Good);
            Check("nested tags are well formed", IsWellFormed(nested), true);
            Check("nested: outer tag covers both words", WordsInside(nested, "color").Count, 2);
            Check("nested: inner tag covers one word", WordsInside(nested, "b").Count, 1);
            Check("nested: inner tag is on the right word", string.Join(" ", WordsInside(nested, "b")), VisualWord(World));

            string overlap = Restored("<b>" + Hello + " <i>" + World + "</b> " + Good + "</i>");
            Check("overlapping tags are well formed", IsWellFormed(overlap), true);
            Check("overlap: bold words", string.Join(" ", WordsInside(overlap, "b")), VisualWord(World) + " " + VisualWord(Hello));
            Check("overlap: italic words", string.Join(" ", WordsInside(overlap, "i")), VisualWord(Good) + " " + VisualWord(World));

            Check("empty tag pair is dropped", Restored(Hello + "<b></b> " + World), VisualWord(World) + " " + VisualWord(Hello));
        }

        private static void TagsAcrossScripts()
        {
            string latin = Restored(Hello + " <color=red>RimWorld</color> " + World);
            Check("English word keeps its tag", latin,
                VisualWord(World) + " <color=red>RimWorld</color> " + VisualWord(Hello));

            string both = Restored("<b>" + Hello + " RimWorld</b> " + World);
            Check("tag over mixed scripts is well formed", IsWellFormed(both), true);
            Check("tag over mixed scripts covers both", WordsInside(both, "b").Count, 2);

            string brackets = Restored("<b>" + Hello + "</b> (" + World + ")");
            Check("brackets still mirror", brackets, "(" + VisualWord(World) + ") <b>" + VisualWord(Hello) + "</b>");
        }

        private static void TagsDoNotChangeTheLetters()
        {
            string[] sentences =
            {
                Hello + " " + World + " " + Good,
                Hello + " 123 " + World,
                "\u0644\u0627 \u0625\u0644\u0647 \u0625\u0644\u0627 \u0627\u0644\u0644\u0647 " + Hello,
                Hello + " RimWorld " + World,
            };

            foreach (string plain in sentences)
            {
                string[] words = plain.Split(' ');

                for (int first = 0; first < words.Length; first++)
                {
                    for (int last = first; last < words.Length; last++)
                    {
                        var parts = new List<string>(words);
                        parts[first] = "<color=#ff8800>" + parts[first];
                        parts[last] = parts[last] + "</color>";
                        string tagged = string.Join(" ", parts);

                        string restored = Restored(tagged);
                        string withoutTags = Regex.Replace(restored, "<[^>]*>", string.Empty);

                        Check("same letters with and without tags \"" + tagged + "\"",
                            withoutTags, DisplayText.Normalize(plain, out _));
                        Check("tags stay well formed \"" + tagged + "\"", IsWellFormed(restored), true);

                        string styled = string.Join(" ", WordsInside(restored, "color"));
                        string expected = DisplayText.Normalize(string.Join(" ", words, first, last - first + 1), out _);
                        Check("styled words \"" + tagged + "\"", styled, expected);
                    }
                }
            }

            string text = Hello + " <b>" + World + "</b>";
            PlaceholderProtector.ProtectedText p = PlaceholderProtector.Protect(text);
            int before = p.Placeholders.Count;
            DisplayText.Normalize(p.Text, out _, p.Placeholders);
            Check("placeholder table is unchanged", p.Placeholders.Count, before);
        }

        private static void UnbalancedTagsAreLeftAlone()
        {
            foreach (string text in new[]
            {
                "<color=red>" + Hello + " " + World,
                Hello + " " + World + "</color>",
                Hello + "</b> <b>" + World,
            })
            {
                PlaceholderProtector.ProtectedText p = PlaceholderProtector.Protect(text);
                string expected = UnicodeBidi.Reorder(ArabicShaper.Shape(p.Text, out _), 1);
                Check("unbalanced tags use the plain path \"" + text + "\"",
                    DisplayText.Normalize(p.Text, out _, p.Placeholders), expected);
            }

            string withArgument = Restored(Hello + " {0} " + World);
            Check("a placeholder that is not a tag is kept", withArgument,
                VisualWord(World) + " {0} " + VisualWord(Hello));
        }

        /// <summary>Splits text into words and repairs the tags of each line.</summary>
        private static List<string> WrapByWords(string text, int wordsPerLine)
        {
            PlaceholderProtector.ProtectedText p = PlaceholderProtector.Protect(text);
            string normalized = DisplayText.Normalize(p.Text, out _, p.Placeholders);
            string[] words = normalized.Split(' ');

            var before = new List<PlaceholderProtector.OpenTag>[words.Length];
            var after = new List<PlaceholderProtector.OpenTag>[words.Length];
            var running = PlaceholderProtector.EmptyState();

            for (int i = 0; i < words.Length; i++)
            {
                before[i] = running;
                running = PlaceholderProtector.AdvanceTagState(running, words[i], p.Placeholders);
                after[i] = running;
            }

            var lines = new List<string>();
            int last = words.Length - 1;

            while (last >= 0)
            {
                int first = Math.Max(0, last - wordsPerLine + 1);
                string line = string.Join(" ", words, first, last - first + 1);

                lines.Add(PlaceholderProtector.WrapLineWithTagState(
                    PlaceholderProtector.Restore(line, p.Placeholders), before[first], after[last]));

                last = first - 1;
            }

            return lines;
        }

        private static void WrappedTaggedLinesAreWellFormed()
        {
            string text = "\u0647\u0630\u0627 <color=#ff0000>\u0646\u0635 \u0623\u062D\u0645\u0631 \u0637\u0648\u064A\u0644 \u062C\u062F\u0627</color> " +
                          "\u062B\u0645 <b>\u0646\u0635 \u063A\u0627\u0645\u0642 <i>\u0648\u0645\u0627\u0626\u0644</i></b> \u0641\u064A \u0627\u0644\u0646\u0647\u0627\u064A\u0629";

            foreach (int perLine in new[] { 1, 2, 3, 4 })
            {
                List<string> lines = WrapByWords(text, perLine);
                bool allWellFormed = true;
                var redWords = new List<string>();

                foreach (string line in lines)
                {
                    allWellFormed &= IsWellFormed(line);
                    redWords.AddRange(WordsInside(line, "color"));
                }

                Check("every wrapped line is well formed (" + perLine + " words per line)", allWellFormed, true);
                Check("red words after wrapping (" + perLine + " words per line)", redWords.Count, 4);
            }
        }

        private static void NonJoinerTests()
        {
            const string zwnj = "\u200C";

            string persian = "\u0645\u06CC" + zwnj + "\u0631\u0648\u062F";
            string drawn = DisplayText.Normalize(persian, out _);
            Check("no non-joiner is drawn", drawn.IndexOf('\u200C'), -1);
            Check("non-joiner still separates the letters", drawn,
                DisplayText.Normalize("\u0645\u06CC \u0631\u0648\u062F", out _).Replace(" ", string.Empty));

            string visualWithNonJoiner = drawn.Substring(0, 2) + zwnj + drawn.Substring(2);
            Check("non-joiner is removed from visual text", DisplayText.Normalize(visualWithNonJoiner, out _), drawn);

            Check("text without a non-joiner is unchanged", DisplayText.Normalize(drawn, out _), drawn);

            string tagged = Restored("<b>" + persian + "</b>");
            Check("non-joiner is removed inside tags", tagged.IndexOf('\u200C'), -1);
        }
    }
}
