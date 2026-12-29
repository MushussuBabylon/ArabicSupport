namespace ArabicSupport.Core
{
    using System.Collections.Generic;
    using System.Text.RegularExpressions;
    using ArabicSupport.TextInput;
    using ArabicSupport.Translation;

    /// <summary>Fixes the order of the rules of a raw translation.</summary>
    public static class RulePackOrder
    {
        private static readonly object Gate = new object();

        /// <summary>Counts of raw and joined letters seen so far.</summary>
        private static int rawLetters;
        private static int builtLetters;

        private static readonly Regex LogRule =
            new Regex(@"^\s*(?:r_logentry|damage_source)\s*(?:\([^)]*\))?\s*->", RegexOptions.CultureInvariant);

        /// <summary>A rule whose conditions name the initiator or the recipient of an interaction.</summary>
        private static readonly Regex InteractionRule =
            new Regex(@"^\s*[^\s(\-]+\([^)]*(?:INITIATOR_|RECIPIENT_)[^)]*\)\s*->", RegexOptions.CultureInvariant);

        private static readonly Regex TaleRule =
            new Regex(@"^\s*tale_noun\s*(?:\([^)]*\))?\s*->", RegexOptions.CultureInvariant);

        /// <summary>Forgets which script the rules seen so far were written in.</summary>
        public static void ForgetScriptVotes()
        {
            lock (Gate)
            {
                rawLetters = 0;
                builtLetters = 0;
            }
        }

        /// <summary>
        /// Replaces the votes with what the Keyed strings of a reloaded language say.
        /// Rules of the new language may already have been counted before the reload was
        /// noticed; this keeps a pack without Arabic from being left undecided, or decided
        /// by the language before.
        /// </summary>
        public static void SetScriptVotes(bool raw)
        {
            lock (Gate)
            {
                rawLetters = raw ? 1 : 0;
                builtLetters = raw ? 0 : 1;
            }
        }

        /// <summary>Rewrites rules that are in drawn order; returns how many.</summary>
        public static int Rewrite(IList<string> rules, out bool decided)
        {
            decided = true;

            if (rules == null || rules.Count == 0)
                return 0;

            lock (Gate)
            {
                int raw = 0;
                int built = 0;

                for (int i = 0; i < rules.Count; i++)
                    CountLetters(rules[i], ref raw, ref built);

                rawLetters += raw;
                builtLetters += built;

                bool isRaw = raw + built > 0 ? raw > built : rawLetters > builtLetters;
                if (!isRaw)
                {
                    decided = raw + built > 0 || rawLetters + builtLetters > 0;
                    return 0;
                }

                var options = new TranslationOptions { LogRules = IsLogPack(rules) };
                int changed = 0;

                for (int i = 0; i < rules.Count; i++)
                {
                    string rule = rules[i];
                    string rewritten = TranslationText.ToReadingOrderRule(rule, options);

                    if (!string.Equals(rewritten, rule, System.StringComparison.Ordinal))
                    {
                        rules[i] = rewritten;
                        changed++;
                    }
                }

                return changed;
            }
        }

        private static void CountLetters(string rule, ref int raw, ref int built)
        {
            if (string.IsNullOrEmpty(rule))
                return;

            int arrow = rule.IndexOf("->", System.StringComparison.Ordinal);

            for (int i = arrow < 0 ? 0 : arrow + 2; i < rule.Length; i++)
            {
                char c = rule[i];

                if (c < '\u0600')
                    continue;

                if (DisplayText.IsPresentationForm(c))
                    built++;
                else if (DisplayText.IsLogicalArabicLetter(c))
                    raw++;
            }
        }

        private static bool IsLogPack(IList<string> rules)
        {
            bool interaction = false;
            bool tale = false;

            for (int i = 0; i < rules.Count; i++)
            {
                string rule = rules[i];
                if (string.IsNullOrEmpty(rule))
                    continue;

                if (LogRule.IsMatch(rule))
                    return true;

                interaction |= InteractionRule.IsMatch(rule);
                tale |= TaleRule.IsMatch(rule);
            }

            return interaction && !tale;
        }
    }
}
