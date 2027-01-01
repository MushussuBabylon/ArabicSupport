#if !TEXT_ONLY
namespace ArabicSupport.Patches
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using System.Runtime.CompilerServices;
    using System.Threading;
    using ArabicSupport.Settings;
    using ArabicSupport.TextInput;
    using ArabicSupport.Utils;
    using HarmonyLib;
    using RimWorld;
    using Verse;

    /// <summary>
    /// Makes RimWorld's quick-search boxes match Arabic.
    ///
    /// Both QuickSearchFilter.Matches(string) and the private MatchImpl(string)
    /// are patched, because MatchImpl may be inlined into Matches in the
    /// compiled game and either entry may be the one that runs. The map and
    /// world search windows are patched at Dialog_Search&lt;T&gt;.TextMatch(string)
    /// as well, since that is the matching those windows call for their
    /// elements and it may not go through the filter at all.
    /// </summary>
    [HarmonyPatch]
    public static class Patch_QuickSearchMatches
    {
        private static volatile bool failed;
        private static int loggedHook;

        public static bool Prepare()
        {
            if (TargetMethods().Any())
                return true;

            Log.Warning("[Arabic Support] QuickSearchFilter.MatchImpl/Matches(string) and Dialog_Search.TextMatch(string) not found; Arabic search matching is disabled.");
            return false;
        }

        public static IEnumerable<MethodBase> TargetMethods()
        {
            MethodBase matchImpl = AccessTools.Method(typeof(QuickSearchFilter), "MatchImpl", new[] { typeof(string) });
            if (matchImpl != null)
                yield return matchImpl;

            MethodBase matches = AccessTools.Method(typeof(QuickSearchFilter), nameof(QuickSearchFilter.Matches), new[] { typeof(string) });
            if (matches != null)
                yield return matches;

            MethodBase mapTextMatch = AccessTools.Method(typeof(Dialog_Search<Thing>), "TextMatch", new[] { typeof(string) });
            if (mapTextMatch != null)
                yield return mapTextMatch;

            MethodBase worldTextMatch = AccessTools.Method(typeof(Dialog_Search<WorldSearchElement>), "TextMatch", new[] { typeof(string) });
            if (worldTextMatch != null)
                yield return worldTextMatch;
        }

        /// <summary>Matches the label with Arabic search.</summary>
        public static bool Prefix(object __instance, string __0, ref bool __result, MethodBase __originalMethod)
        {
            if (failed || string.IsNullOrEmpty(__0) || __instance == null)
                return true;

            try
            {
                return PrefixImpl(__instance, __0, ref __result, __originalMethod);
            }
            catch (Exception ex)
            {
                failed = true;
                Log.ErrorOnce($"[Arabic Support] Arabic search matching failed and is switched off: {ex}", 102783473);
                return true;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool PrefixImpl(object instance, string label, ref bool result, MethodBase originalMethod)
        {
            ArabicSupportSettings settings = ArabicSupportMod.Settings;
            if (settings != null && !settings.textInputFix)
                return true;

            string query = QueryOf(instance);

            if (string.IsNullOrEmpty(query) || !ArabicDetector.ContainsArabic(query))
                return true;

            // The game may search on a worker thread in 1.7, so there is no
            // main-thread return here. ArabicSearch locks its cache and last
            // query, and the normalised-label retry runs only on the main
            // thread.
            bool mainThread = UnityData.IsInMainThread;

            if (Interlocked.Exchange(ref loggedHook, 1) == 0)
            {
                string method = originalMethod == null
                    ? "?"
                    : originalMethod.DeclaringType.Name + "." + originalMethod.Name;
                Log.Message($"[Arabic Support] search hook active ({method}, main thread: {mainThread})");
            }

            result = ArabicSearch.Matches(query, label, mainThread);
            return false;
        }

        /// <summary>The search text of a filter, or of a search window's widget.</summary>
        private static string QueryOf(object instance)
        {
            if (instance is QuickSearchFilter filter)
                return filter.Text;

            QuickSearchWidget widget =
                (instance as Dialog_Search<Thing>)?.CommonSearchWidget ??
                (instance as Dialog_Search<WorldSearchElement>)?.CommonSearchWidget;

            return widget?.filter?.Text;
        }
    }
}
#endif
