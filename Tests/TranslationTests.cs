namespace ArabicSupport.Tests
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using ArabicSupport.TextInput;
    using ArabicSupport.Translation;

    /// <summary>Tests of the translation processing.</summary>
    internal static partial class Program
    {
        private static TranslationOptions Options(bool log = false, ISet<string> keywords = null)
        {
            return new TranslationOptions { LogRules = log, ArabicKeywords = keywords };
        }

        private static string Process(string text, bool log = false, ISet<string> keywords = null)
        {
            return TranslationText.ProcessText(text, Options(log, keywords));
        }

        private static ISet<string> Words(params string[] words)
        {
            return new HashSet<string>(words, StringComparer.Ordinal);
        }

        private static void IsTrue(string name, bool condition)
        {
            Check(name, condition, true);
        }

        /// <summary>The "[...]" and "{...}" placeholders of a string, in order.</summary>
        private static string Placeholders(string text)
        {
            var parts = new List<string>();
            foreach (Match m in Regex.Matches(text, @"\[[^\]]*\]|\{[^{}]*\}"))
                parts.Add(m.Value);
            return string.Join("|", parts);
        }

        private static string Reversed(params string[] list)
        {
            Array.Reverse(list);
            return string.Join("|", list);
        }

        /// <summary>Returns the list items of a processed XML string.</summary>
        private static List<string> ListItems(string xml)
        {
            var items = new List<string>();
            foreach (Match m in Regex.Matches(xml.Replace("&gt;", ">"), "<li>(.*?)</li>"))
                items.Add(m.Groups[1].Value);
            return items;
        }

        private static void TranslationPipelineTests()
        {
            WordInfoTests();
            PlaceholderOrderTests();
            LogRuleTests();
            NameRuleTests();
            KeywordSetTests();
            PhraseRuleTests();
            RichTextTagTests();
            MirroringTests();
            RuntimeDirectionTests();
            TranslationXmlTests();
            TranslationFileTests();
            TranslationBuildInputTests();
            ReadingOrderRuleTests();
            ByteOrderMarkTests();
            GoldenTests();
        }

        private static void WordInfoTests()
        {
            Section("translation: WordInfo tables");

            IsTrue("detects WordInfo tables", TranslationText.IsWordInfoFile("Core/WordInfo/Plural.txt"));
            IsTrue("detects nested WordInfo tables", TranslationText.IsWordInfoFile("Mods/X/Languages/Arabic/WordInfo/Gender/Male.txt"));
            IsTrue("detects Windows paths", TranslationText.IsWordInfoFile("Core\\WordInfo\\Dual.txt"));
            IsTrue("ignores other txt files", !TranslationText.IsWordInfoFile("Core/Strings/Words/Terrain.txt"));
            IsTrue("ignores xml files", !TranslationText.IsWordInfoFile("Core/WordInfo/Plural.xml"));

            string key = Process("دواء");
            string plural = Process("أدوية");
            string line = TranslationText.ProcessWordInfoText("دواء; أدوية");

            string[] fields = line.Split(';');
            Check("line still has exactly two fields", fields.Length, 2);
            Check("key stays first", fields[0].Trim(), key);
            Check("value stays second", fields[1].Trim(), plural);
            IsTrue("a whole-line ProcessText would have produced a different (broken) order", Process("دواء; أدوية") != line);

            string twoLines = TranslationText.ProcessWordInfoText("دواء; أدوية\nمكون; مكونات");
            string[] rows = twoLines.Split('\n');
            Check("line count is preserved", rows.Length, 2);
            Check("first key stays first", rows[0].Split(';')[0].Trim(), Process("دواء"));
            Check("second key stays first", rows[1].Split(';')[0].Trim(), Process("مكون"));

            IsTrue("trailing newline is preserved", TranslationText.ProcessWordInfoText("دواء; أدوية\n").EndsWith("\n", StringComparison.Ordinal));
            IsTrue("CRLF is preserved", TranslationText.ProcessWordInfoText("دواء; أدوية\r\n").EndsWith("\r\n", StringComparison.Ordinal));
            Check("Latin-only lines are untouched", TranslationText.ProcessWordInfoText("medicine; medicines"), "medicine; medicines");
            Check("empty input stays empty", TranslationText.ProcessWordInfoText(""), "");

            string[] gendered = TranslationText.ProcessWordInfoText("ممرض; ممرضون; ممرضون; ممرضات").Split(';');
            Check("gendered row keeps four fields", gendered.Length, 4);
            Check("gendered row key stays first", gendered[0].Trim(), Process("ممرض"));
            Check("gendered masculine form", gendered[2].Trim(), Process("ممرضون"));
            Check("gendered feminine form", gendered[3].Trim(), Process("ممرضات"));

            Check("comment lines are left alone", TranslationText.ProcessWordInfoText("// ThingDef"), "// ThingDef");
        }

        private static void PlaceholderOrderTests()
        {
            Section("translation: placeholder order");

            Check("neighbouring placeholders are reversed like the words around them",
                Placeholders(Process("r_logentry->[INITIATOR_nameDef] [talkedabout] [subject] مع [RECIPIENT_nameDef].")),
                Reversed("[INITIATOR_nameDef]", "[talkedabout]", "[subject]", "[RECIPIENT_nameDef]"));
            Check("placeholders after a word are reversed too",
                Placeholders(Process("r_logentry->[INITIATOR_nameDef] و [RECIPIENT_nameDef] [talkedabout] [subject].")),
                Reversed("[INITIATOR_nameDef]", "[RECIPIENT_nameDef]", "[talkedabout]", "[subject]"));
            Check("placeholders written without a space between them are reversed",
                Placeholders(Process("r_logentry->[INITIATOR_nameDef] أبدى اهتماماً بـ[PersonalCharacteristic][RECIPIENT_possessive].")),
                Reversed("[INITIATOR_nameDef]", "[PersonalCharacteristic]", "[RECIPIENT_possessive]"));
            Check("sentence punctuation between placeholders does not make them a number-like unit",
                Placeholders(Process("سبب: [A]، [B].")), Reversed("[A]", "[B]"));
            Check("rich-text tags between placeholders are ignored",
                Placeholders(Process("<color=#ff0000>[A]</color> [B] مع [C]")), Reversed("[A]", "[B]", "[C]"));

            string switchText = "{PAWN_gender ? تحدث : تحدثت}";
            string switchOut = Placeholders(Process(switchText)).Split('|')[0];
            Check("a gender switch next to a name keeps its place",
                Placeholders(Process(switchText + " [PAWN_nameDef] مع [OTHER_nameDef]")),
                Reversed(switchOut, "[PAWN_nameDef]", "[OTHER_nameDef]"));

            foreach (string source in new[]
            {
                "يحتوي على {0} / {1} من البيرة.",
                "العمر {0}-{1}",
                "لا يوجد مسار إلى {0}x {1}.",
                "{0}: {1}px (الافتراضي)",
                "مفاتيح {Key:Up}-{Key:Left}-{Key:Down}",
            })
            {
                Check("number-like join stays in written order: " + source, Placeholders(Process(source)), Placeholders(source));
            }
        }

        private static void LogRuleTests()
        {
            Section("translation: log rules");

            string firedAt = "r_logentry->[INITIATOR_definite] [firedat] [RECIPIENT_definite].";
            Check("placeholder-only rule is left alone by default", Process(firedAt), firedAt);
            Check("placeholder-only log rule is put into right-to-left order",
                Process(firedAt, log: true).Replace("r_logentry->", ""),
                ".[RECIPIENT_definite] [firedat] [INITIATOR_definite]");
            Check("single placeholder with a leading space: the space changes sides",
                Process("skillAdvMaybe-> [skillAdv]", log: true), "skillAdvMaybe->[skillAdv] ");
            Check("lines without a rule prefix are never treated as sentences", Process("[A] [B]", log: true), "[A] [B]");

            IsTrue("DefinesLogEntries finds an r_logentry rule", TranslationText.DefinesLogEntries("<li>r_logentry->[a] [b].</li>"));
            IsTrue("DefinesLogEntries finds an r_logentry rule with conditions", TranslationText.DefinesLogEntries("<li>r_logentry(p=0.5)->[a] [b].</li>"));
            IsTrue("DefinesLogEntries finds the damage_source rules of the damage log", TranslationText.DefinesLogEntries("<li>damage_source->[source] [attacked]</li>"));
            IsTrue("DefinesLogEntries ignores comments", !TranslationText.DefinesLogEntries("<!-- EN: <li>r_logentry->[a] [b].</li> --><li>name->[a] [b]</li>"));

            string keyedXml = "<LanguageData>\n  <ThingMadeOfStuffLabel>{0} {1}</ThingMadeOfStuffLabel>\n  <Other>{0}: {1}</Other>\n</LanguageData>";
            Check("xml: a Keyed string in drawn order is rewritten",
                TranslationXml.ToReadingOrderRules(keyedXml), keyedXml.Replace("{0} {1}</ThingMadeOfStuffLabel>", "{1} {0}</ThingMadeOfStuffLabel>"));

            string logXml = "<LanguageData><X.rulePack.rulesStrings><li>r_logentry->[INITIATOR_definite] [firedat] [RECIPIENT_definite] مع ص.</li><li>firedat->[verb] [adv]</li></X.rulePack.rulesStrings></LanguageData>";
            string namerXml = "<LanguageData><Y.rulePack.rulesStrings><li>r_name->[first] [second]</li><li>first->اسم</li></Y.rulePack.rulesStrings></LanguageData>";
            Check("ProcessXml: placeholder-only rule of a log file is ordered", ListItems(TranslationXml.ProcessXml(logXml))[1], "firedat->[adv] [verb]");
            IsTrue("ProcessXml: placeholder-only rule of another file is untouched",
                TranslationXml.ProcessXml(namerXml).Replace("&gt;", ">").Contains("<li>r_name->[first] [second]</li>"));

            string spacedXml = "<LanguageData><X.rulePack.rulesStrings><li>r_logentry->[a] [b] مع ص.</li><li>adv-> بحماس</li><li>adv2-> [adv]</li></X.rulePack.rulesStrings></LanguageData>";
            List<string> spaced = ListItems(TranslationXml.ProcessXml(spacedXml));
            IsTrue("ProcessXml: the space after \"->\" of a log rule survives as a trailing space", spaced[1].EndsWith(" ", StringComparison.Ordinal));
            Check("ProcessXml: a single placeholder with a leading space", spaced[2], "adv2->[adv] ");
            IsTrue("ProcessXml: ordinary values are still trimmed", Regex.IsMatch(TranslationXml.ProcessXml("<LanguageData><K> بحماس </K></LanguageData>"), @"<K>\S+</K>"));
            IsTrue("ProcessXml: a rule outside the log files is still trimmed",
                Regex.IsMatch(TranslationXml.ProcessXml("<LanguageData><li>adv-> بحماس</li></LanguageData>").Replace("&gt;", ">"), @"<li>adv->\S+</li>"));
        }

        private static void NameRuleTests()
        {
            Section("translation: generated names");

            ISet<string> arabicWords = Words("SylE", "place_end", "syl", "end", "firstName", "Syl", "End", "a", "b", "c");
            Func<string, string> names = text => Process(text, false, arabicWords);

            Check("name rule: two syllables change sides", names("PlaceOutlander->[SylE][place_end]"), "PlaceOutlander->[place_end][SylE]");
            Check("name rule: three pieces are reversed", names("x->[a][b][c]"), "x->[c][b][a]");
            Check("name rule: constraints of the rule are kept", names("townname(p=2)->[SylE][end]"), "townname(p=2)->[end][SylE]");
            Check("name rule: hyphen between syllables", names("name->[syl]-[syl][end]"), "name->[end][syl]-[syl]");
            Check("name rule: apostrophe between syllables", names("name->[syl]'[syl][end]"), "name->[end][syl]'[syl]");
            Check("name rule: a spaced piece is reordered together with the glued ones", names("r_name->[firstName] [Syl][End]"), "r_name->[End][Syl] [firstName]");
            Check("name rule: second paragraph of a rule", names("desc->[a][b]\\n\\n[a] [b][c]."), "desc->[b][a]\\n\\n.[c][b] [a]");
            Check("name rule: without the keyword list nothing changes", Process("PlaceOutlander->[SylE][place_end]"), "PlaceOutlander->[SylE][place_end]");
            Check("name rule: pieces only separated by spaces keep their order", names("x->[a] [b]"), "x->[a] [b]");
            Check("name rule: an unknown piece keeps the rule as it is", names("x->[Digit][Digit]"), "x->[Digit][Digit]");
            Check("name rule: one unknown piece is enough to keep it", names("x->[SylE][PAWN_nameDef]"), "x->[SylE][PAWN_nameDef]");
            Check("name rule: Latin letters next to the pieces keep it", names("x->[a][b]x"), "x->[a][b]x");
            Check("name rule: numbers keep their order", names("x->{0}-{1}"), "x->{0}-{1}");
            Check("name rule: a hyphen between numbers is still not a name", names("x->[a]-{1}"), "x->[a]-{1}");
            Check("name rule: a single piece has nothing to reorder", names("x->[a]"), "x->[a]");
            Check("name rule: a line without a rule prefix is never a name", names("[a][b]"), "[a][b]");
            Check("name rule: rules with Arabic letters are processed as before", names("x->مرحبا [a][b]"), Process("x->مرحبا [a][b]"));

            string suffixOnly = Process("x->ية");
            Check("hyphen name with Arabic letters: pieces change sides", names("x->[a]-[b]ية"), suffixOnly + "[b]-[a]");
            Check("hyphen name with Arabic letters: apostrophe too", names("x->[a]'[b]ية"), suffixOnly + "[b]'[a]");
            Check("hyphen name with Arabic letters: without the keyword list as before", Process("x->[a]-[b]ية"), suffixOnly + "[a]-[b]");
            Check("hyphen name with Arabic letters: unknown pieces keep the order", names("x->[Digit]-[Digit]ية"), suffixOnly + "[Digit]-[Digit]");
            Check("hyphen name with Arabic letters: one unknown piece is enough", names("x->[a]-[PAWN_nameDef]ية"), suffixOnly + "[a]-[PAWN_nameDef]");

            string namerKeywordXml = "<LanguageData><X.rulePack.rulesStrings><li>place->[SylE][place_end]</li><li>SylE->تيد</li><li>digits->[Digit][Digit]</li></X.rulePack.rulesStrings></LanguageData>";
            Check("ProcessXml: a name rule is reordered when the keyword list is given",
                ListItems(TranslationXml.ProcessXml(namerKeywordXml, Options(false, arabicWords)))[0], "place->[place_end][SylE]");
            Check("ProcessXml: ...and untouched without it", ListItems(TranslationXml.ProcessXml(namerKeywordXml))[0], "place->[SylE][place_end]");
            Check("ProcessXml: a rule with unknown pieces stays as written",
                ListItems(TranslationXml.ProcessXml(namerKeywordXml, Options(false, arabicWords)))[2], "digits->[Digit][Digit]");

            IsTrue("DefinesNameRules: a file of nothing but name rules (no Arabic letter at all)", TranslationText.DefinesNameRules(namerKeywordXml, arabicWords));
            IsTrue("DefinesNameRules: ignores comments",
                !TranslationText.DefinesNameRules("<LanguageData><!-- EN: <li>place->[SylE][place_end]</li> --></LanguageData>", arabicWords));
            IsTrue("DefinesNameRules: a file without name rules",
                !TranslationText.DefinesNameRules("<LanguageData><li>digits->[Digit][Digit]</li><li>x->[a] [b]</li></LanguageData>", arabicWords));

            Check("name with a joiner keyword: pieces change sides",
                Process("x->[a][maybeHyphen][b]", false, Words("a", "b", "maybeHyphen")), "x->[b][maybeHyphen][a]");
        }

        private static RuleKeywords.RuleAlternatives Alternatives(params object[][] entries)
        {
            var map = new RuleKeywords.RuleAlternatives();
            foreach (object[] entry in entries)
            {
                for (int i = 1; i < entry.Length; i++)
                    map.Add((string)entry[0], (string)entry[i]);
            }
            return map;
        }

        private static void KeywordSetTests()
        {
            Section("translation: rule keywords");

            RuleKeywords.RuleAlternatives alternatives = Alternatives(
                new object[] { "SylE", "تيد", "أوم", "سلين" },
                new object[] { "place_end", "ان", "ستان" },
                new object[] { "place", "[SylE][place_end]", "[SylE]" },
                new object[] { "Digit", "0", "1", "2" },
                new object[] { "digits", "[Digit][Digit]" },
                new object[] { "mostlyLatin", "abc", "def", "عربي" },
                new object[] { "withEmpty", "", "", "عربي" },
                new object[] { "empty", "" },
                new object[] { "paragraphs", "\\n\\nنص", "" },
                new object[] { "both", "[paragraphs][paragraphs]" },
                new object[] { "plain", "نص" });

            HashSet<string> arabicSet = RuleKeywords.ArabicKeywordsOf(alternatives);
            IsTrue("keywords: plain Arabic lists", arabicSet.Contains("SylE") && arabicSet.Contains("place_end"));
            IsTrue("keywords: a rule of Arabic keywords is Arabic", arabicSet.Contains("place"));
            IsTrue("keywords: numbers and rules of numbers are not Arabic", !arabicSet.Contains("Digit") && !arabicSet.Contains("digits"));
            IsTrue("keywords: a mostly Latin keyword is not Arabic", !arabicSet.Contains("mostlyLatin"));
            IsTrue("keywords: empty alternatives do not count", arabicSet.Contains("withEmpty") && !arabicSet.Contains("empty"));

            HashSet<string> multilineSet = RuleKeywords.MultilineKeywordsOf(alternatives);
            IsTrue("keywords: a keyword with a line break is multi-line", multilineSet.Contains("paragraphs"));
            IsTrue("keywords: ...and so is every rule that uses it", multilineSet.Contains("both"));
            IsTrue("keywords: one-line keywords are not", !multilineSet.Contains("plain") && !multilineSet.Contains("SylE"));

            RuleKeywords.RuleAlternatives joiner = Alternatives(
                new object[] { "SylE", "تيد", "أوم" },
                new object[] { "maybeHyphen", "", "-", "" },
                new object[] { "connector", "'", "-" },
                new object[] { "bookCompound", "[SylE][connector][SylE]", "[SylE][SylE]" },
                new object[] { "storyname", "[PAWN_nameFull]", "الكاتب [SylE]" },
                new object[] { "mapish", "{replace: |F|خريطة; \"|M|\"-\"{1} مُعلّق\"}" },
                new object[] { "usesMapish", "[mapish] [SylE]" });

            HashSet<string> joinerSet = RuleKeywords.ArabicKeywordsOf(joiner);
            IsTrue("keywords: a joiner keyword (hyphen / apostrophe only) is a name piece", joinerSet.Contains("maybeHyphen") && joinerSet.Contains("connector"));
            IsTrue("keywords: ...so a rule that uses it is Arabic too", joinerSet.Contains("bookCompound"));
            IsTrue("keywords: a pawn name does not decide the language of a keyword", joinerSet.Contains("storyname"));
            IsTrue("keywords: ...but another piece that only the game fills in does",
                !RuleKeywords.ArabicKeywordsOf(Alternatives(new object[] { "x", "[genePrefix]", "عربي" })).Contains("x"));

            HashSet<string> replacedSet = RuleKeywords.ReplaceKeywordsOf(joiner);
            IsTrue("keywords: a keyword with a {replace:} directive is found", replacedSet.Contains("mapish"));
            IsTrue("keywords: ...and so is every rule that uses it", replacedSet.Contains("usesMapish"));
            IsTrue("keywords: other keywords are not", !replacedSet.Contains("SylE") && !replacedSet.Contains("connector"));

            string root = Path.Combine(Path.GetTempPath(), "arabicsupport-keywords-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(root, "Royalty", "DefInjected", "Defs"));
                Directory.CreateDirectory(Path.Combine(root, "Core", "DefInjected", "RulePackDef"));
                Directory.CreateDirectory(Path.Combine(root, "Core", "Strings", "Words"));
                Directory.CreateDirectory(Path.Combine(root, "Scripts", "Keyed"));
                Directory.CreateDirectory(Path.Combine(root, "Anomaly", "Keyed"));
                Directory.CreateDirectory(Path.Combine(root, "Images"));

                File.WriteAllText(Path.Combine(root, "Core", "DefInjected", "RulePackDef", "Names.xml"),
                    "<LanguageData>\n<!-- <X.rulePack.rulesStrings><li>ignored->عربي</li></X.rulePack.rulesStrings> -->\n" +
                    "<N.rulePack.rulesStrings>\n<li>name->[SylE][place_end]</li>\n<li>SylE->تيد</li>\n<li>place_end(p=2)->ان</li>\n" +
                    "<li>animal->Words/Animals</li>\n</N.rulePack.rulesStrings>\n" +
                    "<N.rulePack.rulesFiles>\n<li>animalList->Words/Animals</li>\n</N.rulePack.rulesFiles>\n</LanguageData>", new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(root, "Core", "Strings", "Words", "Animals.txt"), "\uFEFF// a comment\n\nكلب\r\nقطة\r\n", new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(root, "Royalty", "DefInjected", "Defs", "Names.xml"),
                    "<LanguageData><R.rulePack.rulesStrings><li>title->[SylE] &amp; [SylE]</li><li>keyDeity->[a]</li></R.rulePack.rulesStrings></LanguageData>", new UTF8Encoding(false));

                Check("FindPacks: Core first, then alphabetical, non-packs left out",
                    string.Join(",", RuleKeywords.FindPacks(root)), "Core,Anomaly,Royalty");

                HashSet<string> collected = RuleKeywords.Collect(root);
                IsTrue("Collect: reads the rulesStrings of every pack", collected.Contains("SylE") && collected.Contains("place_end"));
                IsTrue("Collect: a rule of Arabic keywords", collected.Contains("name"));
                IsTrue("Collect: rules of a commented-out block are ignored", !collected.Contains("ignored"));
                IsTrue("Collect: word lists of rulesFiles count (BOM, comments and blank lines skipped)", collected.Contains("animalList"));
                IsTrue("Collect: keywords the game fills in at run time are added", collected.Contains("subject_primary") && collected.Contains("thingLabel"));
                IsTrue("Collect: ...unless the packs define them", !collected.Contains("keyDeity"));
            }
            finally
            {
                if (Directory.Exists(root))
                    Directory.Delete(root, true);
            }
        }

        private static void PhraseRuleTests()
        {
            Section("translation: punctuated phrase rules");

            ISet<string> phraseWords = Words("intro", "story", "subtitle");
            Func<string, string> phrase = text => Process(text, false, phraseWords);

            Check("punctuated phrase: sentences change sides", phrase("x->[intro]. [story]."), "x->.[story] .[intro]");
            Check("punctuated phrase: a colon too", phrase("x->[intro]: [subtitle]"), "x->[subtitle] :[intro]");
            Check("punctuated phrase: pieces written against each other stay against each other", phrase("x->[intro]. [subtitle][story]."), "x->.[story][subtitle] .[intro]");
            Check("punctuated phrase: only spaces between the pieces keeps the order as written", phrase("x->[intro] [story]"), "x->[intro] [story]");
            Check("punctuated phrase: an unknown piece keeps the rule as written", phrase("x->[intro]. [PAWN_nameDef]."), "x->[intro]. [PAWN_nameDef].");
            Check("punctuated phrase: text of its own keeps the rule as written", phrase("x->[intro]. {0}"), "x->[intro]. {0}");
            Check("punctuated phrase: a lone sentence has its full stop moved to the end", phrase("x->[intro]."), "x->.[intro]");
            Check("punctuated phrase: a lone piece without punctuation is not a phrase", phrase("x->[intro]"), "x->[intro]");
            Check("punctuated phrase: a rule that starts with its punctuation is already in drawn order", phrase("x->. [intro]"), "x->. [intro]");
            Check("punctuated phrase: \".[b] .[a]\" is already in drawn order", phrase("x->.[story] .[intro]"), "x->.[story] .[intro]");
            Check("punctuated phrase: spaces between the pieces and a full stop at the end keep the order", phrase("x->[intro] [story]."), "x->[intro] [story].");
            Check("punctuated phrase: without the keyword list as before", Process("x->[intro]. [story]."), "x->[intro]. [story].");
        }

        private static void RichTextTagTests()
        {
            Section("translation: rich-text tags");

            string bold = Process("هذا <b>مهم</b> جدا");
            IsTrue("a tag pair is opened before it is closed", bold.IndexOf("<b>", StringComparison.Ordinal) < bold.IndexOf("</b>", StringComparison.Ordinal));
            IsTrue("a tag pair keeps its text in between",
                Regex.IsMatch(bold, "<b>[^<]+</b>"));

            string colored = Process("<color=#ff0000>خطر</color> قريب");
            IsTrue("a colour tag pair is opened before it is closed",
                colored.IndexOf("<color=#ff0000>", StringComparison.Ordinal) < colored.IndexOf("</color>", StringComparison.Ordinal));

            string name = Process("قابل (*Pawn)أحمد(/Pawn) هنا");
            IsTrue("a (*Name)..(/Name) pair is opened before it is closed",
                name.IndexOf("(*Pawn)", StringComparison.Ordinal) < name.IndexOf("(/Pawn)", StringComparison.Ordinal));

            Check("FixInvertedTags: an inverted pair is turned around", TranslationText.FixInvertedTags("</b>x<b>"), "<b>x</b>");
            Check("FixInvertedTags: a correct pair is left alone", TranslationText.FixInvertedTags("<b>x</b>"), "<b>x</b>");
            Check("FixInvertedTags: text without tags is left alone", TranslationText.FixInvertedTags("abc"), "abc");
        }

        private static void MirroringTests()
        {
            Section("translation: bracket mirroring");

            string source = "abc (def) ghi مرحبا";
            string strict = TranslationText.ProcessText(source, new TranslationOptions());
            string compat = TranslationText.ProcessText(source, new TranslationOptions { MirrorAtEveryLevel = true });

            IsTrue("L4: a bracket pair inside Latin text is left as written", strict.Contains("(def)"));
            IsTrue("mirror-at-every-level mode: the same pair is turned around", compat.Contains(")def("));
            Check("both modes agree on the Arabic part", compat.Replace(")def(", "(def)"), strict);

            string arabicInBrackets = TranslationText.ProcessText("(مرحبا)", new TranslationOptions());
            IsTrue("brackets around Arabic text are mirrored so they face the text", arabicInBrackets.StartsWith("(", StringComparison.Ordinal) && arabicInBrackets.EndsWith(")", StringComparison.Ordinal));
            Check("the same in mirror-at-every-level mode", TranslationText.ProcessText("(مرحبا)", new TranslationOptions { MirrorAtEveryLevel = true }), arabicInBrackets);
        }

        private static void RuntimeDirectionTests()
        {
            Section("translation: run-time paragraph direction");

            ParagraphDirection saved = DisplayText.LogicalParagraphDirection;
            try
            {
                string[] latinFirst =
                {
                    "ESC: الخروج من وضع التخطيط.",
                    "RimWorld هو مولد قصص، وليس اختبار مهارة.",
                    "Shift + انقر: زيادة الأولوية",
                    "Steam لا يعمل (أو غير متصل) الآن.",
                };

                DisplayText.LogicalParagraphDirection = ParagraphDirection.FirstStrong;
                bool rtl;
                DisplayText.Normalize(latinFirst[0], out rtl);
                IsTrue("default: a string that starts with Latin text is a left-to-right paragraph", !rtl);
                IsTrue("default: IsRightToLeft agrees", !DisplayText.IsRightToLeft(latinFirst[0]));
                DisplayText.Normalize("الخروج ESC", out rtl);
                IsTrue("default: a string that starts with Arabic is a right-to-left paragraph", rtl);

                DisplayText.LogicalParagraphDirection = ParagraphDirection.RightToLeft;
                foreach (string text in latinFirst)
                {
                    string drawn = DisplayText.Normalize(text, out rtl);
                    IsTrue("RightToLeft: paragraph is right-to-left: " + text, rtl && DisplayText.IsRightToLeft(text));
                    Check("RightToLeft: the run-time result is the build result: " + text, drawn, TranslationText.ProcessText(text));
                }

                string english = "Hello world";
                DisplayText.Normalize(english, out rtl);
                IsTrue("RightToLeft: text without Arabic is still left-to-right", !rtl && !DisplayText.IsRightToLeft(english));

                string visual = Process("ESC: الخروج من وضع التخطيط.");
                DisplayText.Normalize(visual, out rtl);
                IsTrue("RightToLeft: a string stored in visual form is a right-to-left paragraph in both modes", rtl);
                Check("RightToLeft: a string stored in visual form is not touched", DisplayText.Normalize(visual, out rtl), visual);

                DisplayText.LogicalParagraphDirection = ParagraphDirection.FirstStrong;
                Check("default: a string stored in visual form is not touched", DisplayText.Normalize(visual, out rtl), visual);
            }
            finally
            {
                DisplayText.LogicalParagraphDirection = saved;
            }
        }

        private static void TranslationXmlTests()
        {
            Section("translation: XML files");

            string arabic = Process("مرحبا بالعالم");

            string xml = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<LanguageData>\r\n  <!-- مرحبا -->\r\n  <Greeting>  مرحبا بالعالم  </Greeting>\r\n  <Plain>Hello</Plain>\r\n  <Empty/>\r\n  <Blank>   </Blank>\r\n</LanguageData>\r\n";
            string result = TranslationXml.ProcessXml(xml);

            IsTrue("only the translated value changes: the rest of the file is copied byte for byte",
                result == xml.Replace("  مرحبا بالعالم  ", arabic).Replace("<Blank>   </Blank>", "<Blank></Blank>"));
            IsTrue("a value without Arabic is processed as it is", result.Contains("<Plain>Hello</Plain>"));

            string special = TranslationXml.ProcessXml("<LanguageData><K>a &lt; b &amp; c &gt; d &quot;x&quot; &#65; &#x42; مرحبا</K></LanguageData>");
            IsTrue("entities are decoded before processing and escaped after it", special.Contains("&lt;") && special.Contains("&amp;") && special.Contains("&gt;"));
            IsTrue("quotes and numeric references come out as characters", special.Contains("\"x\"") && special.Contains("A") && special.Contains("B"));

            string cdata = TranslationXml.ProcessXml("<LanguageData><K><![CDATA[<b>مرحبا</b> & x]]></K></LanguageData>");
            IsTrue("CDATA text is a value too, and is escaped afterwards", cdata.Contains("&lt;") && cdata.Contains("&amp;") && !cdata.Contains("CDATA"));

            string mixed = TranslationXml.ProcessXml("<LanguageData><K>مرحبا<!-- gone --> بالعالم</K></LanguageData>");
            IsTrue("a comment inside a value is dropped", !mixed.Contains("gone"));

            string keepsComment = "<LanguageData><K><!-- only a comment --></K></LanguageData>";
            Check("an element with nothing but a comment is untouched", TranslationXml.ProcessXml(keepsComment), keepsComment);

            string nested = "<LanguageData><Group><A>مرحبا</A><B>Hello</B></Group></LanguageData>";
            string nestedResult = TranslationXml.ProcessXml(nested);
            IsTrue("elements with child elements are not values", nestedResult.StartsWith("<LanguageData><Group><A>", StringComparison.Ordinal) && nestedResult.Contains("</A><B>Hello</B></Group>"));

            string attributes = "<LanguageData><li Class=\"X\" Name='Y &amp; Z'>مرحبا</li><Self a=\"1\"/></LanguageData>";
            IsTrue("attributes are copied as they are", TranslationXml.ProcessXml(attributes).Contains("<li Class=\"X\" Name='Y &amp; Z'>"));

            IsTrue("a byte order mark is kept", TranslationXml.ProcessXml("\uFEFF<LanguageData><K>مرحبا</K></LanguageData>").StartsWith("\uFEFF<LanguageData>", StringComparison.Ordinal));
            Check("a file without any value is returned as it is", TranslationXml.ProcessXml("<LanguageData/>"), "<LanguageData/>");

            foreach (string bad in new[]
            {
                "<LanguageData><K>x</L></LanguageData>",
                "<LanguageData><K>x</K>",
                "<LanguageData></LanguageData><Other/>",
                "<LanguageData><K>&unknown;</K></LanguageData>",
                "<LanguageData><K>x</K></LanguageData> trailing",
                "<LanguageData><K a=b>x</K></LanguageData>",
                "<LanguageData><!-- open",
                "just text",
                "",
            })
            {
                bool threw = false;
                try { TranslationXml.ProcessXml(bad); }
                catch (FormatException) { threw = true; }
                IsTrue("not well-formed XML is rejected: " + bad, threw);
            }
        }

        private static void TranslationFileTests()
        {
            Section("translation: files");

            Check("a png is never processed", TranslationFiles.ProcessFile("Core/LangIcon.png", "مرحبا"), null);
            Check("a file without Arabic is left alone", TranslationFiles.ProcessFile("Core/Keyed/A.xml", "<LanguageData><K>Hello</K></LanguageData>"), null);
            Check("an xml file is processed as XML", TranslationFiles.ProcessFile("Core/Keyed/A.xml", "<LanguageData><K>مرحبا</K></LanguageData>"),
                "<LanguageData><K>" + Process("مرحبا") + "</K></LanguageData>");
            Check("a WordInfo table is processed field by field", TranslationFiles.ProcessFile("Core/WordInfo/Plural.txt", "دواء; أدوية"), TranslationText.ProcessWordInfoText("دواء; أدوية"));
            Check("any other txt file is processed as text", TranslationFiles.ProcessFile("Core/Strings/Words/A.txt", "مرحبا"), Process("مرحبا"));

            string names = "<LanguageData><li>place->[SylE][place_end]</li></LanguageData>";
            Check("a file of nothing but name rules is left alone without the keyword list", TranslationFiles.ProcessFile("Core/DefInjected/N.xml", names), null);
            Check("...and processed with it",
                TranslationFiles.ProcessFile("Core/DefInjected/N.xml", names, Options(false, Words("SylE", "place_end"))),
                "<LanguageData><li>place-&gt;[place_end][SylE]</li></LanguageData>");
        }

        private static void TranslationBuildInputTests()
        {
            Section("translation: builder inputs");

            string comment = "// تعليق هنا";
            string list = "قطيع\n" + comment + "\nأسد";
            string processedList = TranslationFiles.ProcessFile("Core/Strings/Words/A.txt", list);
            Check("a txt comment line stays as written", processedList.Split('\n')[1], comment);
            Check("...and the words around it are processed", processedList.Split('\n')[0] + "|" + processedList.Split('\n')[2], Process("قطيع") + "|" + Process("أسد"));
            Check("an XML value that starts with // is processed (only txt has comments)", Process(comment) != comment, true);

            string root = Path.Combine(Path.GetTempPath(), "arabicsupport-build-" + Guid.NewGuid().ToString("N"));
            try
            {
                string pack = Path.Combine(root, "in-packs", "Core");
                Directory.CreateDirectory(Path.Combine(pack, "Keyed"));
                Directory.CreateDirectory(Path.Combine(pack, "Strings", "Words"));
                File.WriteAllText(Path.Combine(pack, "Keyed", "K.xml"), "<LanguageData><K>مرحبا</K></LanguageData>", new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(pack, "Strings", "Words", "W.txt"), "قطيع\r\nأسد\r\n", new UTF8Encoding(false));
                File.WriteAllBytes(Path.Combine(pack, "LangIcon.png"), new byte[] { 1, 2, 3 });

                string outPacks = Path.Combine(root, "out-packs");
                var counts = new TranslationCounts();
                TranslationInput kind = TranslationFiles.Build(Path.Combine(root, "in-packs"), outPacks, new List<string>(), counts);
                Check("packs: recognized as a folder of packs", kind, TranslationInput.Packs);
                Check("packs: counts (xml, txt, copied)", counts.Xml + "," + counts.Text + "," + counts.Copied, "1,1,1");
                Check("packs: the txt file is reshaped and reordered", File.ReadAllText(Path.Combine(outPacks, "Core", "Strings", "Words", "W.txt")),
                    Process("قطيع") + "\r\n" + Process("أسد") + "\r\n");

                string outLanguage = Path.Combine(root, "out-language");
                counts = new TranslationCounts();
                kind = TranslationFiles.Build(pack, outLanguage, new List<string>(), counts);
                Check("language folder: recognized as one folder", kind, TranslationInput.Folder);
                Check("language folder: counts", counts.Xml + "," + counts.Text + "," + counts.Copied, "1,1,1");
                Check("language folder: same layout, txt processed", File.ReadAllText(Path.Combine(outLanguage, "Strings", "Words", "W.txt")),
                    Process("قطيع") + "\r\n" + Process("أسد") + "\r\n");

                string outStrings = Path.Combine(root, "out-strings");
                counts = new TranslationCounts();
                kind = TranslationFiles.Build(Path.Combine(pack, "Strings"), outStrings, new List<string>(), counts);
                Check("Strings folder: recognized as one folder", kind, TranslationInput.Folder);
                Check("Strings folder: txt processed", File.ReadAllText(Path.Combine(outStrings, "Words", "W.txt")),
                    Process("قطيع") + "\r\n" + Process("أسد") + "\r\n");

                string source = Path.Combine(pack, "Strings", "Words", "W.txt");
                string newFile = Path.Combine(root, "one", "Result.txt");
                counts = new TranslationCounts();
                kind = TranslationFiles.Build(source, newFile, new List<string>(), counts);
                Check("one file: recognized as a file", kind, TranslationInput.File);
                Check("one file: written to the new name", File.ReadAllText(newFile), Process("قطيع") + "\r\n" + Process("أسد") + "\r\n");

                string existing = Path.Combine(root, "existing");
                Directory.CreateDirectory(existing);
                TranslationFiles.Build(source, existing, new List<string>(), new TranslationCounts());
                IsTrue("one file: written into an existing folder under its own name", File.Exists(Path.Combine(existing, "W.txt")));

                string latinFile = Path.Combine(root, "Latin.txt");
                File.WriteAllText(latinFile, "cat\ndog", new UTF8Encoding(false));
                counts = new TranslationCounts();
                TranslationFiles.Build(latinFile, Path.Combine(root, "LatinOut.txt"), new List<string>(), counts);
                Check("one file without Arabic: copied", counts.Changed + "," + counts.Copied, "0,1");
                Check("...unchanged", File.ReadAllText(Path.Combine(root, "LatinOut.txt")), "cat\ndog");
            }
            finally
            {
                if (Directory.Exists(root))
                    Directory.Delete(root, true);
            }
        }

        private static void ReadingOrderRuleTests()
        {
            Section("translation: rules in drawn order become reading order");

            string Rule(string text, bool log = false) => TranslationText.ToReadingOrderRule(text, Options(log));

            Check("two pieces change places", Rule("r_ideoName->[keyDeity] [creed]"), "r_ideoName->[creed] [keyDeity]");
            Check("three pieces: the order and the blanks between them are reversed",
                Rule("r_art_name(p=4)->[ConceptAny] [Trans]  [Artwork]"), "r_art_name(p=4)->[Artwork]  [Trans] [ConceptAny]");
            Check("blanks around the value stay where they are", Rule("r->  [a] [b] "), "r->  [b] [a] ");
            Check("a tab between the pieces counts as a blank", Rule("r->[a]\t[b]"), "r->[b]\t[a]");

            Check("one piece is left alone", Rule("r->[a]"), "r->[a]");
            Check("pieces written against each other are a name, not a phrase", Rule("r->[a][b]"), "r->[a][b]");
            Check("a name with a spaced piece in front is left alone", Rule("r_name->[firstName] [Syl][End]"), "r_name->[firstName] [Syl][End]");
            Check("a value with its own Arabic words is left alone", Rule("r->[a] \u0639\u0642\u064A\u062F\u0629 [b]"), "r->[a] \u0639\u0642\u064A\u062F\u0629 [b]");
            Check("a value with its own Latin words is left alone", Rule("r->[a] of [b]"), "r->[a] of [b]");
            Check("a value with punctuation is left alone", Rule("r->[a] [b]."), "r->[a] [b].");
            Check("a line without a rule prefix is left alone", Rule("[a] [b]"), "[a] [b]");
            Check("two lines are left alone", Rule("r->[a] [b]\n[c] [d]"), "r->[a] [b]\n[c] [d]");
            Check("a rule with a literal \\n is left alone", Rule("r->\\n\\n[a] [b]"), "r->\\n\\n[a] [b]");

            Check("a rule of a log file is already in reading order: left alone", Rule("r_logentry->[a] [b]", true), "r_logentry->[a] [b]");
            Check("...and the same rule of another file is turned", Rule("r_logentry->[a] [b]", false), "r_logentry->[b] [a]");

            string Phrase(string text) => TranslationText.ToReadingOrderPhrase(text, Options(false));

            Check("phrase: two pieces change places", Phrase("{0} {1}"), "{1} {0}");
            Check("phrase: three pieces and their blanks are reversed", Phrase("{0} {1}  {2}"), "{2}  {1} {0}");
            Check("phrase: named and bracket pieces", Phrase("{PAWN_gender} [x]"), "[x] {PAWN_gender}");
            Check("phrase: blanks around the string stay", Phrase(" {0} {1} "), " {1} {0} ");
            Check("phrase: one piece is left alone", Phrase("{0}"), "{0}");
            Check("phrase: pieces written against each other are left alone", Phrase("{0}{1}"), "{0}{1}");
            Check("phrase: a string with words is left alone", Phrase("{0} of {1}"), "{0} of {1}");
            Check("phrase: a string with punctuation is left alone", Phrase("{0}: {1}"), "{0}: {1}");
            Check("phrase: a switch block is text, so the string is left alone", Phrase("{0} {PAWN_gender ? a : b}"), "{0} {PAWN_gender ? a : b}");
            Check("phrase: a rule is not a phrase", Phrase("r->{0} {1}"), "r->{0} {1}");
            Check("phrase: Arabic text is left alone", Phrase("{0} \u0639\u0642\u064A\u062F\u0629 {1}"), "{0} \u0639\u0642\u064A\u062F\u0629 {1}");

            string xml = "<LanguageData>\n  <li>r_ideoName->[keyDeity] [creed]</li>\n  <li>creed->\u0645\u0630\u0647\u0628</li>\n  <li>r_x->[a][b]</li>\n</LanguageData>";
            Check("xml: only the drawn-order rule is rewritten",
                TranslationXml.ToReadingOrderRules(xml), xml.Replace("<li>r_ideoName->[keyDeity] [creed]</li>", "<li>r_ideoName-&gt;[creed] [keyDeity]</li>"));

            string logXml = "<LanguageData><li>r_logentry->[a] [b] [c].</li><li>x->[c] [d]</li></LanguageData>";
            Check("xml: the rules of a log file are not touched", TranslationXml.ToReadingOrderRules(logXml), logXml);

            var reading = new TranslationOptions { ReadingOrderRules = true };
            string mixedXml = "<LanguageData><li>a->[x] [y]</li><K>\u0645\u0631\u062D\u0628\u0627</K></LanguageData>";
            Check("file: the Arabic text stays in reading order, the rule is turned",
                TranslationFiles.ProcessFile("Core/DefInjected/A.xml", mixedXml, reading), "<LanguageData><li>a-&gt;[y] [x]</li><K>\u0645\u0631\u062D\u0628\u0627</K></LanguageData>");
            Check("file: a txt file is never touched", TranslationFiles.ProcessFile("Core/Strings/Words/A.txt", "a->[x] [y]", reading), null);
            Check("file: an xml file without such a rule needs nothing", TranslationFiles.ProcessFile("Core/Keyed/K.xml", "<LanguageData><K>\u0645\u0631\u062D\u0628\u0627</K></LanguageData>", reading), null);

            string root = Path.Combine(Path.GetTempPath(), "arabicsupport-rules-" + Guid.NewGuid().ToString("N"));
            try
            {
                string pack = Path.Combine(root, "in", "Core");
                Directory.CreateDirectory(Path.Combine(pack, "Keyed"));
                Directory.CreateDirectory(Path.Combine(pack, "DefInjected"));
                File.WriteAllText(Path.Combine(pack, "Keyed", "K.xml"), "<LanguageData><K>\u0645\u0631\u062D\u0628\u0627</K></LanguageData>", new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(pack, "DefInjected", "R.xml"), xml, new UTF8Encoding(false));

                var counts = new TranslationCounts();
                TranslationFiles.Build(Path.Combine(root, "in"), Path.Combine(root, "out"), new List<string>(), counts, false, true);
                Check("build: counts (xml, txt, copied)", counts.Xml + "," + counts.Text + "," + counts.Copied, "1,0,1");
                Check("build: the Keyed file is copied as it is",
                    File.ReadAllText(Path.Combine(root, "out", "Core", "Keyed", "K.xml")), "<LanguageData><K>\u0645\u0631\u062D\u0628\u0627</K></LanguageData>");
                IsTrue("build: the rule file has the rule in reading order",
                    File.ReadAllText(Path.Combine(root, "out", "Core", "DefInjected", "R.xml")).Contains("<li>r_ideoName-&gt;[creed] [keyDeity]</li>"));
            }
            finally
            {
                if (Directory.Exists(root))
                    Directory.Delete(root, true);
            }

            string deity = "\u0632\u0648\u062A\u064A\u0646\u064A";
            string creed = "\u0645\u0630\u0647\u0628";
            string drawn = Process(deity) + " " + Process(creed);
            Check("ideology name: the drawn-order rule is read creed first, deity second", ArabicText.ToLogical(drawn), creed + " " + deity);
            Check("ideology name: the reading-order rule is drawn the same way",
                DisplayText.Normalize(creed + " " + deity, out _), drawn);
            IsTrue("ideology name: the drawn-order rule joined as plain Arabic would show the other way round",
                DisplayText.Normalize(deity + " " + creed, out _) != drawn);

            string stuff = "\u0628\u0644\u0627\u0633\u062A\u064A\u0644\u064A";
            string knife = "\u0633\u0643\u064A\u0646";
            string drawnLabel = Process(stuff) + " " + Process(knife);
            Check("stuff label: the string {0} {1} of a built translation reads the thing first", ArabicText.ToLogical(drawnLabel), knife + " " + stuff);
            Check("stuff label: {1} {0} is drawn the same way by the mod",
                DisplayText.Normalize(knife + " " + stuff, out _), drawnLabel);

            string[] arabic = { deity, creed, "\u063A\u0637\u0627\u0621 \u0631\u0623\u0633", "\u0633\u0628\u0627\u0631\u0643", "\u0639\u0642\u064A\u062F\u0629 \u0627\u0644\u0634\u0645\u0633" };
            string[] latin = { "Bob", "Bob Smith", "Zeus", "3", "12" };
            var random = new Random(20260225);
            ParagraphDirection previous = DisplayText.LogicalParagraphDirection;
            int same = 0;
            int bad = 0;
            int startsArabic = 0;
            int badDefault = 0;
            string firstBad = null;

            try
            {
                for (int round = 0; round < 6000; round++)
                {
                    bool phrase = round % 2 == 1;
                    int count = 2 + random.Next(3);
                    var values = new string[count];
                    var isLatin = new bool[count];

                    for (int k = 0; k < count; k++)
                    {
                        isLatin[k] = k > 0 && !isLatin[k - 1] && random.Next(3) == 0;
                        values[k] = isLatin[k] ? latin[random.Next(latin.Length)] : arabic[random.Next(arabic.Length)];
                    }

                    string rule = phrase ? "" : "r->";
                    for (int k = 0; k < count; k++)
                        rule += (k > 0 ? " " : "") + (phrase ? "{p" + k + "}" : "[p" + k + "]");

                    string drawnLine = string.Join(" ", Array.ConvertAll(values, v => Process(v)));
                    string reordered = phrase ? Phrase(rule) : Rule(rule);
                    var logical = new List<string>();
                    foreach (Match m in Regex.Matches(reordered, @"[\[{]p(\d+)[\]}]"))
                        logical.Add(values[int.Parse(m.Groups[1].Value)]);
                    string readingLine = string.Join(" ", logical);

                    DisplayText.LogicalParagraphDirection = ParagraphDirection.RightToLeft;
                    string picture = DisplayText.Normalize(readingLine, out _);
                    DisplayText.LogicalParagraphDirection = previous;

                    if (picture == drawnLine)
                        same++;
                    else
                    {
                        bad++;
                        if (firstBad == null)
                            firstBad = rule + " | " + string.Join(" / ", values);
                    }

                    if (TranslationText.HasRtl(readingLine.Substring(0, 1)))
                    {
                        startsArabic++;
                        if (DisplayText.Normalize(readingLine, out _) != drawnLine)
                            badDefault++;
                    }
                }
            }
            finally
            {
                DisplayText.LogicalParagraphDirection = previous;
            }

            Check("6000 random rules and strings: drawn picture equals the reading-order picture (first mismatch: " + firstBad + ")", bad, 0);
            IsTrue("the random rules and strings were really compared", same == 6000);
            Check("the default direction gives the same picture when the line starts with Arabic", badDefault, 0);
            IsTrue("...and many of the random lines did start with Arabic", startsArabic > 1000);
        }

        private static void ByteOrderMarkTests()
        {
            Section("translation: byte order mark");

            string list = "\uFEFFقطيع\r\nأسد\r\n";
            string expected = "\uFEFF" + Process("قطيع") + "\r\n" + Process("أسد") + "\r\n";

            Check("a word list that starts with a BOM keeps it at the start", Process(list), expected);
            Check("...and so does the first entry: no BOM at the end of it", Process(list).Split('\n')[0].TrimEnd('\r').EndsWith("\uFEFF", StringComparison.Ordinal), false);
            Check("the same through ProcessFile", TranslationFiles.ProcessFile("Core/Strings/Words/A.txt", list), expected);
            Check("a list without a BOM is unchanged by this rule", Process("قطيع\nأسد"), Process("قطيع") + "\n" + Process("أسد"));
            string latin = "\uFEFFcat\ndog";
            string latinResult = TranslationFiles.ProcessFile("Core/Strings/Words/A.txt", latin);
            IsTrue("a Latin word list with a BOM comes out unchanged", latinResult == null || latinResult == latin);

            string wordInfo = TranslationText.ProcessWordInfoText("\uFEFFدواء; أدوية\nمكون; مكونات");
            IsTrue("WordInfo: the BOM stays at the start of the file", wordInfo.StartsWith("\uFEFF", StringComparison.Ordinal));
            Check("WordInfo: the first key is not touched by it", wordInfo.Substring(1).Split('\n')[0].Split(';')[0].Trim(), Process("دواء"));

            string xml = TranslationXml.ProcessXml("\uFEFF<LanguageData><K>قطيع</K></LanguageData>");
            IsTrue("XML: the BOM stays at the start of the file", xml.StartsWith("\uFEFF<LanguageData>", StringComparison.Ordinal));
        }

        private static void GoldenTests()
        {
            Section("translation: golden strings");

            string jsonl = Path.Combine(AppContext.BaseDirectory, "translation-golden.jsonl");

            if (!File.Exists(jsonl))
            {
                Check("the golden file is copied next to the test program", false, true);
                return;
            }

            var keywords = new HashSet<string>(StringComparer.Ordinal);

            int total = 0, exact = 0, mirrorOnly = 0, plain = 0, runtimeSame = 0;
            ParagraphDirection savedDirection = DisplayText.LogicalParagraphDirection;
            DisplayText.LogicalParagraphDirection = ParagraphDirection.RightToLeft;
            var firstFailures = new List<string>();

            foreach (string row in File.ReadAllLines(jsonl, Encoding.UTF8))
            {
                if (row.Length == 0)
                    continue;

                using (JsonDocument doc = JsonDocument.Parse(row))
                {
                    if (doc.RootElement.TryGetProperty("keywords", out JsonElement list))
                    {
                        foreach (JsonElement k in list.EnumerateArray())
                            keywords.Add(k.GetString());
                        continue;
                    }

                    string input = doc.RootElement.GetProperty("t").GetString();
                    string expected = doc.RootElement.GetProperty("o").GetString();
                    bool log = doc.RootElement.GetProperty("log").GetBoolean();
                    total++;

                    string compat = TranslationText.ProcessText(input, new TranslationOptions { LogRules = log, ArabicKeywords = keywords, MirrorAtEveryLevel = true });
                    if (compat == expected)
                        exact++;
                    else if (firstFailures.Count < 5)
                        firstFailures.Add("input " + Escape(input) + "\n     expected " + Escape(expected) + "\n     actual   " + Escape(compat));

                    string strict = TranslationText.ProcessText(input, new TranslationOptions { LogRules = log, ArabicKeywords = keywords });
                    if (OnlyMirroredBrackets(expected, strict))
                        mirrorOnly++;
                    else if (firstFailures.Count < 5)
                        firstFailures.Add("default mode, input " + Escape(input) + "\n     expected " + Escape(expected) + "\n     actual   " + Escape(strict));

                    if (!log && input.IndexOfAny(new[] { '[', ']', '{', '}', '<', '>', '\\', '\n' }) < 0 &&
                        input.IndexOf("->", StringComparison.Ordinal) < 0 && input.IndexOf("(*", StringComparison.Ordinal) < 0)
                    {
                        plain++;
                        bool rtl;
                        string drawn = DisplayText.Normalize(input, out rtl);
                        if (drawn == strict && rtl)
                            runtimeSame++;
                        else if (firstFailures.Count < 5)
                            firstFailures.Add("run-time path, input " + Escape(input) + "\n     expected " + Escape(strict) + "\n     actual   " + Escape(drawn));
                    }
                }
            }

            DisplayText.LogicalParagraphDirection = savedDirection;

            foreach (string failure in firstFailures)
                Console.WriteLine("FAIL " + failure);

            Check("golden file has strings", total > 0, true);
            Check("mirror-at-every-level mode: every golden string is identical (" + total + " strings)", exact, total);
            Check("default mode: every golden string differs at most in mirrored brackets", mirrorOnly, total);
            Check("golden file has plain strings for the run-time path", plain > 50, true);
            Check("run-time path (RightToLeft): every plain golden string equals the build result (" + plain + " strings)", runtimeSame, plain);
        }

        private static bool OnlyMirroredBrackets(string expected, string actual)
        {
            if (expected.Length != actual.Length)
                return false;

            for (int i = 0; i < expected.Length; i++)
            {
                char e = expected[i], a = actual[i];
                if (e != a && !(IsBracket(e) && Mirrored(e) == a))
                    return false;
            }

            return true;
        }

        private static bool IsBracket(char c)
        {
            return "()[]{}<>«»".IndexOf(c) >= 0;
        }

        private static char Mirrored(char c)
        {
            switch (c)
            {
                case '(': return ')';
                case ')': return '(';
                case '[': return ']';
                case ']': return '[';
                case '{': return '}';
                case '}': return '{';
                case '<': return '>';
                case '>': return '<';
                case '«': return '»';
                case '»': return '«';
                default: return c;
            }
        }
    }
}
