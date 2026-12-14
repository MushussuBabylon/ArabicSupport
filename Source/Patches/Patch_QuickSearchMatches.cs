using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using ArabicSupport.Settings;
using ArabicSupport.TextInput;
using ArabicSupport.Utils;
using HarmonyLib;
using RimWorld;
using Verse;

namespace ArabicSupport.Patches
{
    /// <summary>
    /// Makes RimWorld's quick-search boxes match Arabic.
    ///
    /// The search text is stored in shaped, visual form, and a half-typed word is
    /// shaped differently from the same letters inside the full word (its last letter
    /// takes the final form instead of the medial one), so the game's plain IndexOf
    /// never finds it. When the query contains Arabic, the query and the label are
    /// both converted back to base letters and compared there (see ArabicSearch),
    /// ignoring diacritics and common spelling variants (alef forms, alef maksura and
    /// yeh, teh marbuta and heh).
    ///
    /// Target: QuickSearchFilter.MatchImpl(string), the private method the game calls
    /// only when its per-label result cache misses, so the Arabic comparison runs once
    /// per label per query rather than every frame. If MatchImpl does not exist,
    /// Matches(string) is patched instead; if neither exists the patch disables itself
    /// and logs a warning.
    ///
    /// Used by all builds (1.5, 1.6 and 1.7). The work is done in PrefixImpl so that an
    /// exception caused by a missing member in another game version is caught in Prefix,
    /// logged once and the patch switched off, and never propagates into the game's
    /// search code.
    /// </summary>
    [HarmonyPatch]
    public static class Patch_QuickSearchMatches
    {
        private static bool failed;

        public static bool Prepare()
        {
            if (TargetMethod() != null)
                return true;

            Log.Warning("[Arabic Support] QuickSearchFilter.MatchImpl/Matches(string) not found; Arabic search matching is disabled.");
            return false;
        }

        public static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(QuickSearchFilter), "MatchImpl", new[] { typeof(string) })
                ?? AccessTools.Method(typeof(QuickSearchFilter), nameof(QuickSearchFilter.Matches), new[] { typeof(string) });
        }

        // __0 is the (string) label being tested.
        public static bool Prefix(QuickSearchFilter __instance, string __0, ref bool __result)
        {
            // Cheap rejections first: this can run for every entry in a list.
            if (failed || string.IsNullOrEmpty(__0) || __instance == null)
                return true;

            try
            {
                return PrefixImpl(__instance, __0, ref __result);
            }
            catch (Exception ex)
            {
                failed = true;
                Log.ErrorOnce($"[Arabic Support] Arabic search matching failed and is switched off: {ex}", 102783473);
                return true;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool PrefixImpl(QuickSearchFilter filter, string label, ref bool result)
        {
            ArabicSupportSettings settings = ArabicSupportMod.Settings;
            if (settings != null && !settings.textInputFix)
                return true;

            string query = filter.Text;

            if (string.IsNullOrEmpty(query) || !ArabicDetector.ContainsArabic(query))
                return true;

            // The matching caches are main-thread only.
            if (!UnityData.IsInMainThread)
                return true;

            result = ArabicSearch.Matches(query, label);
            return false;
        }
    }
}
