#if !TEXT_ONLY
namespace ArabicSupport.Patches
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using ArabicSupport.Fonts;
    using HarmonyLib;
    using Verse;

    /// <summary>Keeps the Work tab's priority numbers at the position the game gives them.</summary>
    [HarmonyPatch]
    public static class Patch_WorkPriorityNumbers
    {
        private static readonly string[][] Targets =
        {
            new[] { "RimWorld.WidgetsWork", "DrawWorkBoxFor" },
            new[] { "RimWorld.PawnColumnWorker_WorkPriority", "DoCell" },
        };

        public static bool Prepare()
        {
            try
            {
                if (FindTargets().Any())
                    return true;

                Log.Warning("[Arabic Support] The Work tab's priority-number methods were not found; the vertical offset sliders will move those numbers too.");
            }
            catch (Exception ex)
            {
                Log.Warning("[Arabic Support] Could not look up the Work tab's priority-number methods: " + ex.Message);
            }

            return false;
        }

        public static IEnumerable<MethodBase> TargetMethods()
        {
            return FindTargets();
        }

        /// <summary>Cached result of the target method search.</summary>
        private static List<MethodBase> targetCache;

        private static IEnumerable<MethodBase> FindTargets()
        {
            if (targetCache != null)
                return targetCache;

            var found = new List<MethodBase>();

            foreach (string[] target in Targets)
            {
                Type type = AccessTools.TypeByName(target[0]);
                if (type == null)
                    continue;

                foreach (MethodInfo method in AccessTools.GetDeclaredMethods(type))
                {
                    if (method.Name == target[1] && !method.IsAbstract && !method.IsGenericMethodDefinition)
                        found.Add(method);
                }
            }

            targetCache = found;
            return found;
        }

        /// <summary>Removes the vertical offset while the numbers are drawn.</summary>
        public static void Prefix(out bool __state)
        {
            __state = true;
            FontManager.SuspendVerticalOffset();
        }

        /// <summary>Restores the offset, even after an error.</summary>
        public static Exception Finalizer(Exception __exception, bool __state)
        {
            if (__state)
                FontManager.ResumeVerticalOffset();

            return __exception;
        }
    }
}
#endif
