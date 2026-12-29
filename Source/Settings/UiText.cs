#if !TEXT_ONLY
namespace ArabicSupport.Settings
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Reflection;
    using ArabicSupport.TextInput;
    using ArabicSupport.Utils;
    using HarmonyLib;
    using Verse;

    /// <summary>Supplies the text of the settings window.</summary>
    internal static class UiText
    {
        private const int MaxShown = 512;

        private static readonly Dictionary<string, string> shown = new Dictionary<string, string>();

        private static MethodInfo tryTranslate;
        private static bool lookupResolved;

        /// <summary>The text of key in the active language as logical text (Arabic not yet shaped).</summary>
        public static string Raw(string key, string english)
        {
            return TryLookup(key, out string text) ? text : english;
        }

        /// <summary>Returns a translated UI string, formatted and ready to draw.</summary>
        public static string Get(string key, string english, params object[] args)
        {
            return Show(Format(Raw(key, english), english, args));
        }

        /// <summary>Converts logical text to drawable text.</summary>
        public static string Show(string logical)
        {
            if (string.IsNullOrEmpty(logical) || !ArabicDetector.ContainsArabic(logical))
                return logical;

            if (shown.TryGetValue(logical, out string cached))
                return cached;

            string visual;
            try
            {
                visual = ArabicText.ToVisual(logical, out _);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[Arabic Support] Could not shape a settings text: " + ex.Message, 102783483);
                visual = logical;
            }

            if (shown.Count >= MaxShown)
                shown.Clear();

            shown[logical] = visual;
            return visual;
        }

        private static string Format(string pattern, string english, object[] args)
        {
            if (args == null || args.Length == 0)
                return pattern;

            try
            {
                return string.Format(CultureInfo.InvariantCulture, pattern, args);
            }
            catch (FormatException)
            {
                try
                {
                    return string.Format(CultureInfo.InvariantCulture, english, args);
                }
                catch (FormatException)
                {
                    return english;
                }
            }
        }

        private static bool TryLookup(string key, out string text)
        {
            text = null;

            try
            {
                if (!lookupResolved)
                {
                    lookupResolved = true;

                    Type translator = AccessTools.TypeByName("Verse.Translator");
                    Type tagged = AccessTools.TypeByName("Verse.TaggedString");

                    if (translator != null && tagged != null)
                    {
                        tryTranslate = translator.GetMethod(
                            "TryTranslate",
                            BindingFlags.Public | BindingFlags.Static,
                            null,
                            new[] { typeof(string), tagged.MakeByRefType() },
                            null);
                    }
                }

                if (tryTranslate == null)
                    return false;

                var args = new object[] { key, null };
                if (!(bool)tryTranslate.Invoke(null, args) || args[1] == null)
                    return false;

                text = args[1].ToString();
                return !string.IsNullOrEmpty(text);
            }
            catch (Exception ex)
            {
                tryTranslate = null;
                Log.ErrorOnce("[Arabic Support] Translation lookup failed, using English: " + ex.Message, 102783482);
                return false;
            }
        }
    }
}
#endif
