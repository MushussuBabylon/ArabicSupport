namespace ArabicSupport.Tests
{
    using System.Collections.Generic;
    using ArabicSupport.TextInput;

    /// <summary>Plain Arabic (from another mod) inside a line of the built translation.</summary>
    internal static partial class Program
    {
        private static void MixedLineTests()
        {
            Section("plain words inside a built line");

            bool? before = DisplayText.TranslationIsRaw;

            try
            {
                DisplayText.TranslationIsRaw = false;

                // "a trader from {0} arrived" and "made {0}" as the build writes them.
                string arrived = JoinedForm("وصل تاجر من");
                string made = JoinedForm("صنع");
                DisplayText.SetBuiltTemplates(new List<string> { "{0} " + arrived, "{0} " + made });

                string oneWord = "الأنبار";
                string fourWords = "اتحاد الغرباء البعيد الكبير";
                string item = "سيف حديدي قديم";

                foreach (string value in new[] { oneWord, fourWords })
                {
                    Check("built line, plain value: " + value,
                        Restored(value + " " + arrived), JoinedForm(value) + " " + arrived);
                }

                Check("short built label, long value", Restored(item + " " + made), JoinedForm(item) + " " + made);
                Check("value with a number inside", Restored("فصيل 12 الكبير " + arrived),
                    Restored("فصيل 12 الكبير") + " " + arrived);
                Check("value with a full stop", Restored(oneWord + ". " + arrived), Restored(oneWord + ".") + " " + arrived);
                Check("value in brackets", Restored("(" + item + ") " + made), Restored("(" + item + ")") + " " + made);
                Check("brackets inside a value", Restored("سيف (قديم) " + made), Restored("سيف (قديم)") + " " + made);
                Check("colored value", Restored("<color=#ff0000>" + fourWords + "</color> " + arrived),
                    "<color=#ff0000>" + JoinedForm(fourWords) + "</color> " + arrived);
                Check("color inside a value", Restored("سيف <b>حديدي</b> قديم " + made),
                    Restored("سيف <b>حديدي</b> قديم") + " " + made);
                Check("two values", Restored(oneWord + " " + arrived + " " + item),
                    JoinedForm(oneWord) + " " + arrived + " " + JoinedForm(item));

                // "to {0}": the prefix is joined to the value with a stretching mark.
                string to = JoinedForm("\u0644\u0640");
                Check("value glued to a built prefix", Restored(oneWord + to + " " + arrived),
                    Restored("\u0640" + oneWord).Replace("\u0640", string.Empty) + to + " " + arrived);

                string once = Restored(fourWords + " " + arrived);
                Check("drawing twice", Restored(once), once);

                // A plain sentence with a typed name is still read as a sentence.
                string name = JoinedForm("علي");
                Check("plain sentence, typed name", Restored("وصل " + name + " إلى المستعمرة"),
                    Restored("وصل علي إلى المستعمرة"));

                BuiltTemplateValueTests();
                BuiltTemplateMatchTests();
            }
            finally
            {
                DisplayText.SetBuiltTemplates(null);
                DisplayText.TranslationIsRaw = before;
            }
        }

        /// <summary>Values put into a built line draw as they do in the whole plain sentence.</summary>
        private static void BuiltTemplateValueTests()
        {
            string silver = JoinedForm("الفضة");
            string[] templates =
            {
                "{0} " + JoinedForm("وصل تاجر من"),
                JoinedForm("قد رحل") + " {0}",
                JoinedForm("إلى هنا") + " {0} " + JoinedForm("وصل"),
                silver + ": {0}",
            };
            DisplayText.SetBuiltTemplates(new List<string>(templates));

            // One joined word from a template does not make a plain sentence a finished line.
            Check("plain sentence holding a template word",
                Restored("يريد التاجر شراء " + silver + " من هنا"),
                Restored("يريد التاجر شراء الفضة من هنا"));

            string[] values =
            {
                "فصيل 12", "12 فصيل", "فصيل ١٢", "سيف AK", "AK سيف", "سيف x3",
                "قميص (75%)", "درع +5", "حرارة -5", "سعر $100",
                "سيف حديدي", "سيف AK حديدي", "سيف (جيد)", "سيف!", "سيف - قديم", "«سيف»",
            };

            foreach (string value in values)
            {
                CheckBuiltValue("value at the end: " + value,
                    templates[0].Replace("{0}", value), "وصل تاجر من " + value);
                CheckBuiltValue("value at the start: " + value,
                    templates[1].Replace("{0}", value), value + " قد رحل");
                CheckBuiltValue("value in the middle: " + value,
                    templates[2].Replace("{0}", value), "وصل " + value + " إلى هنا");
            }
        }

        /// <summary>List markers, plain sentences holding one template word, and two finished sentences in a row.</summary>
        private static void BuiltTemplateMatchTests()
        {
            string tail = JoinedForm("وصل تاجر من");
            string value = "اتحاد الغرباء البعيد الكبير";
            DisplayText.SetBuiltTemplates(new List<string> { "{0} " + tail });

            // A list marker before the value stays at the edge of the line; it is not part of the value.
            foreach (string marker in new[] { "-", "•", "*" })
            {
                Check("list marker before a value: " + marker,
                    Restored(marker + " " + value + " " + tail),
                    Restored(marker + " " + JoinedForm(value) + " " + tail));
            }

            Check("indented list marker before a value",
                Restored("  - " + value + " " + tail),
                Restored("  - " + JoinedForm(value) + " " + tail));
            Check("indentation before a value",
                Restored("  " + value + " " + tail),
                Restored("  " + JoinedForm(value) + " " + tail));

            // A dash that is part of the value, with no space after it, is not a list marker.
            CheckBuiltValue("value starting with a negative number",
                "-5 فصيل " + tail, "وصل تاجر من -5 فصيل");

            // The next finished sentence joins onto this one's fixed text, so the template's
            // joined stretch is only part of the joined stretch in the line.
            string today = JoinedForm("اليوم صباحا");
            Check("two finished sentences in a row",
                Restored(value + " " + tail + " " + today),
                Restored(JoinedForm(value) + " " + tail + " " + today));
            Check("list marker and two finished sentences",
                Restored("- " + value + " " + tail + " " + today),
                Restored("- " + JoinedForm(value) + " " + tail + " " + today));
            Check("finished sentence before the value",
                Restored(today + " " + value + " " + tail),
                Restored(today + " " + JoinedForm(value) + " " + tail));
            Check("punctuation between finished sentences",
                Restored(value + " " + tail + "، " + today),
                Restored(JoinedForm(value) + " " + tail + "، " + today));

            // The same joining happens when the fixed text comes before the value.
            DisplayText.SetBuiltTemplates(new List<string> { tail + " {0}" });
            Check("two finished sentences, fixed text first",
                Restored(today + " " + tail + " " + value),
                Restored(today + " " + tail + " " + JoinedForm(value)));

            // A plain sentence holding the one joined word of a template is still a plain
            // sentence, however much plain text stands on either side of that word.
            string silver = JoinedForm("الفضة");
            DisplayText.SetBuiltTemplates(new List<string> { "{0} " + silver });
            Check("plain sentence around a single template word",
                Restored("يريد التاجر الغريب شراء كمية كبيرة جدا " + silver + " هي كل ما يريده ذلك التاجر"),
                Restored("يريد التاجر الغريب شراء كمية كبيرة جدا الفضة هي كل ما يريده ذلك التاجر"));

            // The same template still matches a real finished line, list marker and all,
            // and a joined sentence after it is not plain text left outside the match.
            Check("single-word template with a list marker",
                Restored("- " + value + " " + silver),
                Restored("- " + JoinedForm(value) + " " + silver));
            Check("single-word template before a finished sentence",
                Restored(value + " " + silver + " " + today),
                Restored(JoinedForm(value) + " " + silver + " " + today));

            // A colon stuck to the one fixed word does not make it two words.
            DisplayText.SetBuiltTemplates(new List<string> { silver + ": {0}" });
            Check("plain sentence around a single template word with a colon",
                Restored("قال التاجر الغريب " + silver + ": هي كل ما يريده ذلك التاجر"),
                Restored("قال التاجر الغريب الفضة: هي كل ما يريده ذلك التاجر"));

            // A joined item name inside a plain sentence holds the one fixed word of a
            // template with joined letters on both sides of it. The values on either side
            // of that word swallow the whole sentence, so no plain text is left outside
            // the match to give it away; the joined neighbours are what give it away.
            DisplayText.SetBuiltTemplates(new List<string> { "{1} " + JoinedForm("من") + " {0}" });
            Check("plain sentence holding a joined item name with من",
                Restored("يريد التاجر الغريب شراء " + JoinedForm("سيف من الحديد") + " قبل نهاية هذا الأسبوع"),
                Restored("يريد التاجر الغريب شراء سيف من الحديد قبل نهاية هذا الأسبوع"));

            DisplayText.SetBuiltTemplates(new List<string> { "{1} " + JoinedForm("و") + " {0}" });
            Check("plain sentence holding a joined item name with و",
                Restored("يريد التاجر الغريب شراء " + JoinedForm("خشب و حديد") + " قبل نهاية هذا الأسبوع"),
                Restored("يريد التاجر الغريب شراء خشب و حديد قبل نهاية هذا الأسبوع"));
        }

        private static void CheckBuiltValue(string name, string finishedLine, string plainSentence)
        {
            ParagraphDirection before = DisplayText.LogicalParagraphDirection;
            string expected;

            try
            {
                DisplayText.LogicalParagraphDirection = ParagraphDirection.RightToLeft;
                expected = Restored(plainSentence);
            }
            finally
            {
                DisplayText.LogicalParagraphDirection = before;
            }

            Check(name, Restored(finishedLine), expected);
        }
    }
}
