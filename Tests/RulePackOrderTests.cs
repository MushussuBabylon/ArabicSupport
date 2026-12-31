namespace ArabicSupport.Tests
{
    using System;
    using System.Collections.Generic;
    using ArabicSupport.Core;
    using ArabicSupport.Translation;

    /// <summary>Tests of the rule order of a raw translation.</summary>
    internal static partial class Program
    {
        private static void RulePackOrderTests()
        {
            Section("rule packs of a raw translation");

            string creed = "\u0645\u0630\u0647\u0628";

            RulePackOrder.ForgetScriptVotes();
            var raw = new List<string> { "r_ideoName->[keyDeity] [creed]", "creed->" + creed, "r_x->[a][b]", "r_ideoName(p=2)->[memeAdjective] [creed]" };
            int changed = RulePackOrder.Rewrite(raw, out bool decided);
            Check("raw pack: two rules are rewritten", changed, 2);
            IsTrue("raw pack: decided", decided);
            Check("raw pack: the rule is in reading order", raw[0], "r_ideoName->[creed] [keyDeity]");
            Check("raw pack: the rule with conditions too", raw[3], "r_ideoName(p=2)->[creed] [memeAdjective]");
            Check("raw pack: words and glued pieces stay", raw[1] + "|" + raw[2], "creed->" + creed + "|r_x->[a][b]");

            RulePackOrder.ForgetScriptVotes();
            string built = TranslationText.ProcessText("creed->" + creed);
            var builtPack = new List<string> { "r_ideoName->[keyDeity] [creed]", built };
            Check("built pack: nothing changes", RulePackOrder.Rewrite(builtPack, out decided), 0);
            Check("built pack: the rule stays in drawn order", builtPack[0], "r_ideoName->[keyDeity] [creed]");
            IsTrue("built pack: decided", decided);

            RulePackOrder.ForgetScriptVotes();
            var plain = new List<string> { "r->[a] [b]" };
            Check("a pack without Arabic and nothing seen before: nothing changes", RulePackOrder.Rewrite(plain, out decided), 0);
            IsTrue("...and it is not decided", !decided);
            RulePackOrder.Rewrite(new List<string> { "creed->" + creed }, out decided);
            Check("the same pack after a raw pack was seen: rewritten", RulePackOrder.Rewrite(plain, out decided), 1);
            Check("...into reading order", plain[0], "r->[b] [a]");

            RulePackOrder.ForgetScriptVotes();
            RulePackOrder.Rewrite(builtPack, out decided);
            var afterBuilt = new List<string> { "r->[a] [b]" };
            Check("a pack without Arabic after built packs: nothing changes", RulePackOrder.Rewrite(afterBuilt, out decided), 0);
            IsTrue("...and it is decided", decided);

            RulePackOrder.ForgetScriptVotes();
            var tie = new List<string> { "r->[a] [b]", "creed->" + creed, built };
            Check("a pack with as many joined letters as base letters is not raw", RulePackOrder.Rewrite(tie, out decided) + tie.Count, 3);

            RulePackOrder.ForgetScriptVotes();
            var log = new List<string> { "r_logentry->[INITIATOR_definite] [action]", "action->[a] [b]", "x->" + creed };
            Check("log pack with r_logentry: nothing changes", RulePackOrder.Rewrite(log, out decided), 0);

            var damage = new List<string> { "damage_source(p=2)->[a] [b]", "x->" + creed };
            Check("log pack with damage_source: nothing changes", RulePackOrder.Rewrite(damage, out decided), 0);

            var combat = new List<string> { "using->" + creed, "wielding(p=4,INITIATOR_gender==Female)->" + creed, "skillDescMelee->[using] [implement] [skillAdv]" };
            Check("pack with rules on the initiator: nothing changes", RulePackOrder.Rewrite(combat, out decided), 0);

            var tale = new List<string>
            {
                "tale_noun->[RESPONDER_nameDef] [fight_name_present] [INITIATOR_nameDef]",
                "fight_name_present(INITIATOR_gender==Female)->" + creed,
            };
            Check("tale pack with rules on the initiator: rewritten", RulePackOrder.Rewrite(tale, out decided), 1);
            Check("...into reading order", tale[0], "tale_noun->[INITIATOR_nameDef] [fight_name_present] [RESPONDER_nameDef]");

            string stuff = "\u0628\u0644\u0627\u0633\u062A\u064A\u0644\u064A";
            var keyed = new List<string> { "{0} {1}", "{0}: {1}", stuff, null, "{0} {1} {2}", "" };
            int keyedChanged = KeyedOrder.Rewrite(keyed, out bool keyedRaw);
            IsTrue("keyed: raw language", keyedRaw);
            Check("keyed: two strings are rewritten", keyedChanged, 2);
            Check("keyed: the strings", string.Join("|", keyed.ConvertAll(v => v ?? "<null>")), "{1} {0}|{0}: {1}|" + stuff + "|<null>|{2} {1} {0}|");

            var keyedBuilt = new List<string> { "{0} {1}", TranslationText.ProcessText(stuff) };
            Check("keyed: a built language is left alone", KeyedOrder.Rewrite(keyedBuilt, out keyedRaw), 0);
            IsTrue("keyed: ...and is not raw", !keyedRaw);
            Check("keyed: ...its string stays in drawn order", keyedBuilt[0], "{0} {1}");
            Check("keyed: a language without Arabic is left alone", KeyedOrder.Rewrite(new List<string> { "{0} {1}" }, out keyedRaw), 0);
            Check("keyed: null and empty are fine", KeyedOrder.Rewrite(null, out keyedRaw) + KeyedOrder.Rewrite(new List<string>(), out keyedRaw), 0);

            IsTrue("keyed: raw language is recognized", KeyedOrder.IsRaw(new List<string> { stuff, "{0} {1}" }));
            IsTrue("keyed: built language is not raw", !KeyedOrder.IsRaw(keyedBuilt));
            IsTrue("keyed: no strings is not raw", !KeyedOrder.IsRaw(null) && !KeyedOrder.IsRaw(new List<string>()));

            // The paragraph direction is set from the language each time one loads, so an
            // Arabic translation is recognised by name, and by its strings when the name
            // cannot be read. A raw and a built Arabic translation both count.
            IsTrue("language: Arabic by folder name", KeyedOrder.IsArabicLanguage("Arabic", null, null) == true);
            IsTrue("language: Arabic by English name", KeyedOrder.IsArabicLanguage(null, "Arabic", null) == true);
            IsTrue("language: Arabic by native name", KeyedOrder.IsArabicLanguage(null, null, "العربية") == true);
            IsTrue("language: English is not Arabic", KeyedOrder.IsArabicLanguage("English", "English", "English") == false);
            IsTrue("language: no name is undecided", KeyedOrder.IsArabicLanguage(null, null, null) == null);
            IsTrue("keyed: raw Arabic strings are Arabic", KeyedOrder.IsArabic(new List<string> { stuff, "{0} {1}" }));
            IsTrue("keyed: built Arabic strings are Arabic", KeyedOrder.IsArabic(keyedBuilt));
            IsTrue("keyed: English strings are not Arabic",
                !KeyedOrder.IsArabic(new List<string> { "Plasteel", "{0} {1}", "A trader from {0} arrived." }));
            IsTrue("keyed: no strings are not Arabic", !KeyedOrder.IsArabic(null) && !KeyedOrder.IsArabic(new List<string>()));

            // After a language reload, the Keyed strings seed the votes, so a pack without
            // Arabic is decided even if the new language's rules were counted and forgotten.
            RulePackOrder.SetScriptVotes(true);
            var seededRaw = new List<string> { "r->[a] [b]" };
            Check("seeded raw votes: a pack without Arabic is rewritten", RulePackOrder.Rewrite(seededRaw, out decided), 1);
            IsTrue("seeded raw votes: decided", decided);
            RulePackOrder.SetScriptVotes(false);
            var seededBuilt = new List<string> { "r->[a] [b]" };
            Check("seeded built votes: a pack without Arabic stays", RulePackOrder.Rewrite(seededBuilt, out decided), 0);
            IsTrue("seeded built votes: decided", decided);

            Check("no rules: nothing happens", RulePackOrder.Rewrite(new List<string>(), out decided), 0);
            Check("null: nothing happens", RulePackOrder.Rewrite(null, out decided), 0);
            RulePackOrder.ForgetScriptVotes();
        }
    }
}
