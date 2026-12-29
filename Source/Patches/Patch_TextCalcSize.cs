#if !TEXT_ONLY
namespace ArabicSupport.Patches
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using ArabicSupport.Caching;
    using ArabicSupport.Utils;
    using HarmonyLib;
    using Verse;

    /// <summary>Makes Text.CalcSize measure the same text that the label draws.</summary>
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

        /// <summary>Prepares the text before it is measured.</summary>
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
#endif
