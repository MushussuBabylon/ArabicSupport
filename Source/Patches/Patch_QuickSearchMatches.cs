#if !TEXT_ONLY
namespace ArabicSupport.Patches
{
    using System;
    using System.Reflection;
    using System.Runtime.CompilerServices;
    using ArabicSupport.Settings;
    using ArabicSupport.TextInput;
    using ArabicSupport.Utils;
    using HarmonyLib;
    using RimWorld;
    using Verse;

    /// <summary>Makes RimWorld's quick-search boxes match Arabic.</summary>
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

        /// <summary>Matches the label with Arabic search.</summary>
        public static bool Prefix(QuickSearchFilter __instance, string __0, ref bool __result)
        {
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

            if (!UnityData.IsInMainThread)
                return true;

            result = ArabicSearch.Matches(query, label);
            return false;
        }
    }
}
#endif
