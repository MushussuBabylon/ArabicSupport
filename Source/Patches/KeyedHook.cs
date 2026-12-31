#if !TEXT_ONLY
namespace ArabicSupport.Patches
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Reflection;
    using ArabicSupport.Caching;
    using ArabicSupport.Core;
    using ArabicSupport.Settings;
    using ArabicSupport.TextInput;
    using HarmonyLib;
    using Verse;

    /// <summary>Reads the Keyed strings of the active language each time a language is loaded.</summary>
    internal static class KeyedHook
    {
        /// <summary>Frames to wait for the active language (about half a minute).</summary>
        private const int MaxFramesToWait = 1800;

        /// <summary>Calls between two looks for a language that was loaded again.</summary>
        private const int CallsBetweenChecks = 30;

        private const int MaxKeysInLog = 24;

        private static bool failed;
        private static int frames;
        private static int calls;

        private static Type database;
        private static PropertyInfo busy;
        private static FieldInfo activeLanguageField;
        private static PropertyInfo activeLanguageProperty;
        private static Type replacementsType;
        private static FieldInfo replacementsField;
        private static PropertyInfo replacementsProperty;

        /// <summary>The language already read, and one of its entries to tell whether it was loaded again.</summary>
        private static object handledLanguage;
        private static object sampleKey;
        private static object sampleEntry;

        /// <summary>The reloaded language whose rule-pack votes were already forgotten, if any.</summary>
        private static object votesResetLanguage;
        private static object votesResetEntry;

        /// <summary>The language the paragraph direction was last set for.</summary>
        private static object directionLanguage;

        /// <summary>Rewrites the Keyed strings once a language is loaded.</summary>
        public static void TryRun()
        {
            if (failed)
                return;

            if (handledLanguage != null && ++calls < CallsBetweenChecks)
                return;

            calls = 0;

            try
            {
                if (database == null)
                    Find();

                // While the game is loading, the strings may be only half there.
                if (busy != null && (bool)busy.GetValue(null, null))
                    return;

                object language = ActiveLanguage();
                if (language == null)
                    return;

                var replacements = KeyedReplacements(language);

                if (ReferenceEquals(language, handledLanguage) && SameStrings(replacements))
                    return;

                // A line that starts with an English name is still a right-to-left
                // paragraph in an Arabic translation, so the direction follows the
                // language, not the first strong letter of each line.
                ApplyParagraphDirection(language, null);

                if (replacements == null || replacements.Count == 0)
                {
                    if (++frames > MaxFramesToWait)
                        Fail("the active language has no Keyed strings");

                    return;
                }

                bool reload = handledLanguage != null;
                Forget();
                frames = 0;
                Rewrite(language, replacements, reload);
                Remember(language, replacements);
            }
            catch (Exception ex)
            {
                Fail(ex.GetType().Name + ": " + ex.Message);
            }
        }

        /// <summary>
        /// Forgets the rule-pack votes as soon as a rule pack shows the language was loaded
        /// again, before that pack is counted. TryRun only looks every few dozen frames and
        /// not while the game is loading, so without this the new language's rules could be
        /// counted and then forgotten when the reload is noticed.
        /// </summary>
        public static void CheckForLanguageReload()
        {
            if (failed || handledLanguage == null)
                return;

            try
            {
                if (database == null)
                    Find();

                object language = ActiveLanguage();
                if (language == null)
                    return;

                var replacements = KeyedReplacements(language);

                if (ReferenceEquals(language, handledLanguage) && SameStrings(replacements))
                    return;

                ApplyParagraphDirection(language, null);

                object entry = replacements != null && sampleKey != null && replacements.Contains(sampleKey)
                    ? replacements[sampleKey]
                    : null;

                if (ReferenceEquals(language, votesResetLanguage) && ReferenceEquals(entry, votesResetEntry))
                    return;

                RulePackOrder.ForgetScriptVotes();
                votesResetLanguage = language;
                votesResetEntry = entry;
            }
            catch
            {
                // TryRun reports the problem when it next runs.
            }
        }

        private static void Find()
        {
            Type type = AccessTools.TypeByName("Verse.LanguageDatabase");
            if (type == null)
                throw new InvalidOperationException("the game has no LanguageDatabase class");

            Type events = AccessTools.TypeByName("Verse.LongEventHandler");
            busy = events == null ? null : AccessTools.Property(events, "AnyEventNowOrWaiting");
            database = type;
        }

        private static void Remember(object language, IDictionary replacements)
        {
            handledLanguage = language;
            sampleKey = null;
            sampleEntry = null;

            foreach (DictionaryEntry pair in replacements)
            {
                if (pair.Value == null || pair.Value.GetType().IsValueType)
                    continue;

                sampleKey = pair.Key;
                sampleEntry = pair.Value;
                break;
            }
        }

        private static bool SameStrings(IDictionary replacements)
        {
            if (sampleKey == null)
                return true;

            return replacements != null && replacements.Contains(sampleKey) &&
                   ReferenceEquals(replacements[sampleKey], sampleEntry);
        }

        /// <summary>Drops what was learned from the language before.</summary>
        private static void Forget()
        {
            // Only after a reload: on the first load these votes belong to the language being read.
            // If a rule pack already showed the reload, the votes counted since are the new
            // language's and are kept.
            if (handledLanguage != null && votesResetLanguage == null)
                RulePackOrder.ForgetScriptVotes();

            votesResetLanguage = null;
            votesResetEntry = null;
            DisplayText.TranslationIsRaw = null;
            DisplayText.SetBuiltTemplates(null);
        }

        private static void Fail(string problem)
        {
            failed = true;
            Log.Warning("[Arabic Support] The Keyed strings could not be read: " + problem +
                        ". A raw translation may join the pieces of a string written in drawn order (\"{0} {1}\") in the wrong order, " +
                        "and a typed name next to a short plain word may be drawn in the wrong order.");
        }

        /// <summary>The active language. The member is looked up once: rule packs ask often.</summary>
        private static object ActiveLanguage()
        {
            if (activeLanguageField == null && activeLanguageProperty == null)
            {
                activeLanguageField = AccessTools.Field(database, "activeLanguage");
                if (activeLanguageField == null)
                    activeLanguageProperty = AccessTools.Property(database, "activeLanguage");
            }

            return activeLanguageField != null
                ? activeLanguageField.GetValue(null)
                : activeLanguageProperty?.GetValue(null, null);
        }

        /// <summary>The Keyed strings of a language, with the member looked up once per type.</summary>
        private static IDictionary KeyedReplacements(object language)
        {
            Type type = language.GetType();

            if (type != replacementsType)
            {
                replacementsType = type;
                replacementsField = AccessTools.Field(type, "keyedReplacements");
                replacementsProperty = replacementsField == null
                    ? AccessTools.Property(type, "keyedReplacements")
                    : null;
            }

            object value = replacementsField != null
                ? replacementsField.GetValue(language)
                : replacementsProperty?.GetValue(language, null);
            return value as IDictionary;
        }

        /// <summary>
        /// Sets the paragraph direction for the language being loaded: right to left
        /// for an Arabic translation, first strong letter otherwise. The language is
        /// known by its names when they can be read, and by its Keyed strings when not.
        /// </summary>
        private static void ApplyParagraphDirection(object language, IList<string> values)
        {
            if (values == null && ReferenceEquals(language, directionLanguage))
                return;

            bool? arabic = KeyedOrder.IsArabicLanguage(
                LanguageName(language, "folderName"),
                LanguageName(language, "friendlyNameEnglish"),
                LanguageName(language, "friendlyNameNative"));

            if (arabic == null && values != null)
                arabic = KeyedOrder.IsArabic(values);

            if (arabic == null)
                return;

            directionLanguage = language;
            ParagraphDirection direction = arabic.Value
                ? ParagraphDirection.RightToLeft
                : ParagraphDirection.FirstStrong;

            if (DisplayText.LogicalParagraphDirection == direction)
                return;

            DisplayText.LogicalParagraphDirection = direction;
            TextCaches.ClearAll();
        }

        /// <summary>One name of a language, or null when the game does not expose it.</summary>
        private static string LanguageName(object language, string member)
        {
            if (language == null)
                return null;

            try
            {
                Type type = language.GetType();
                FieldInfo field = AccessTools.Field(type, member);
                if (field != null)
                    return field.GetValue(language) as string;

                PropertyInfo property = AccessTools.Property(type, member);
                return property == null ? null : property.GetValue(language, null) as string;
            }
            catch
            {
                return null;
            }
        }

        private static void Rewrite(object language, IDictionary replacements, bool reload)
        {
            var keys = new List<object>();
            var entries = new List<object>();
            var values = new List<string>();
            FieldInfo valueField = null;

            foreach (DictionaryEntry pair in replacements)
            {
                if (pair.Value == null)
                    continue;

                if (valueField == null)
                {
                    valueField = pair.Value.GetType().GetField("value", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (valueField == null || valueField.FieldType != typeof(string))
                        throw new InvalidOperationException(pair.Value.GetType().FullName + " has no string field \"value\"");
                }

                keys.Add(pair.Key);
                entries.Add(pair.Value);
                values.Add(valueField.GetValue(pair.Value) as string);
            }

            bool raw = KeyedOrder.IsRaw(values);

            ApplyParagraphDirection(language, values);
            DisplayText.TranslationIsRaw = raw;
            DisplayText.SetBuiltTemplates(raw ? null : values);
            TextCaches.ClearAll();

            // Rules of the new language may have been counted before the reload was
            // noticed, and then forgotten. The Keyed strings say which script it is.
            if (reload)
                RulePackOrder.SetScriptVotes(raw);

            ArabicSupportSettings settings = ArabicSupportMod.Settings;
            bool rewrite = settings == null || settings.rulesInReadingOrder;

            if (!raw)
            {
                Log.Message("[Arabic Support] The Keyed strings are not plain Arabic (" + values.Count + " strings): the translation is treated as built, and the strings are left as they are.");
                return;
            }

            if (!rewrite)
            {
                Log.Message("[Arabic Support] The translation is plain Arabic in reading order. Its strings are left as they are (the setting for rewriting them is off).");
                return;
            }

            var before = new List<string>(values);
            int changed = KeyedOrder.Rewrite(values, out raw);

            var names = new List<string>();

            for (int i = 0; i < values.Count; i++)
            {
                if (ReferenceEquals(values[i], before[i]))
                    continue;

                object entry = entries[i];
                valueField.SetValue(entry, values[i]);

                if (entry.GetType().IsValueType)
                    replacements[keys[i]] = entry;

                if (names.Count < MaxKeysInLog)
                    names.Add(Convert.ToString(keys[i]));
            }

            Log.Message("[Arabic Support] " + changed + (changed == 1 ? " Keyed string" : " Keyed strings") + " of a raw translation " + (changed == 1 ? "was" : "were") + " written in reading order (of " +
                        values.Count + ")" + (changed > 0 ? ": " + string.Join(", ", names.ToArray()) + (changed > names.Count ? ", ..." : "") : "") + ".");
        }
    }
}
#endif
