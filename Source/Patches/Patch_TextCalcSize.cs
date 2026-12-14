using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ArabicSupport.Caching;
using ArabicSupport.Utils;
using HarmonyLib;
using Verse;

namespace ArabicSupport.Patches
{
    /// <summary>
    /// Makes Text.CalcSize measure the same text that the label draws.
    ///
    /// A logical Arabic string must be shaped and reordered before it is measured,
    /// because a presentation form is not the same width as the base letter it
    /// replaces. Measuring the raw string while drawing the processed one produces
    /// clipped or overlapping labels. Widgets.Label and Text.CalcHeight already use
    /// the same pipeline; this patch covers the remaining measurement path.
    ///
    /// Every static overload whose first parameter is a string is patched, since the
    /// set of overloads differs between game versions. Results are cached by string
    /// content (see NormalizedTextCache) because these calls run for every label on
    /// screen, every frame.
    /// </summary>
    [HarmonyPatch]
    public static class Patch_TextCalcSize
    {
        private static List<MethodBase> targets;

        public static IEnumerable<MethodBase> TargetMethods()
        {
            if (targets != null)
                return targets;

            targets = new List<MethodBase>();

            try
            {
                foreach (MethodInfo method in AccessTools.GetDeclaredMethods(typeof(Text)))
                {
                    if (method.Name != nameof(Text.CalcSize) || !method.IsStatic)
                        continue;

                    ParameterInfo[] parameters = method.GetParameters();

                    if (parameters.Length >= 1 && parameters[0].ParameterType == typeof(string))
                        targets.Add(method);
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[Arabic Support] Could not look up Text.CalcSize: " + ex.Message);
            }

            return targets;
        }

        public static bool Prepare()
        {
            try
            {
                if (TargetMethods().Any())
                    return true;

                Log.Warning("[Arabic Support] Text.CalcSize was not found; text measured by the game may be sized before shaping.");
            }
            catch (Exception ex)
            {
                Log.Warning("[Arabic Support] Could not look up Text.CalcSize: " + ex.Message);
            }

            return false;
        }

        // __0 is the text being measured, whichever overload this is.
        public static void Prefix(ref string __0)
        {
            if (string.IsNullOrEmpty(__0) || !ArabicDetector.ContainsArabic(__0))
                return;

            if (!UnityData.IsInMainThread)
                return;

            try
            {
                __0 = NormalizedTextCache.Get(__0);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[Arabic Support] Text.CalcSize failed: {ex}", 102783454);
            }
        }
    }
}
