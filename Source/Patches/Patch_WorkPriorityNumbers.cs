using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ArabicSupport.Fonts;
using HarmonyLib;
using Verse;

namespace ArabicSupport.Patches
{
    /// <summary>
    /// Keeps the Work tab's priority numbers at the position the game gives them.
    ///
    /// The vertical-offset sliders of the settings window shift all text of a font
    /// size. The Work tab draws its priority numbers (1, 2, 3, 4) with the same
    /// Medium text, so they would move with the sliders and sit off-centre in their
    /// boxes. This patch removes the offset while a priority number is drawn and
    /// restores it afterwards, so the sliders affect words only. Size and font are
    /// unchanged.
    ///
    /// Two methods are hooked: WidgetsWork.DrawWorkBoxFor, which draws the box and
    /// its number, and PawnColumnWorker_WorkPriority.DoCell, the table cell that
    /// calls it (for game versions that draw the number in the cell itself). Both are
    /// resolved by name, so a different signature in another game version cannot
    /// prevent the mod from loading, and a method that is not found is skipped.
    /// FontManager counts nested calls, so hooking both is harmless.
    ///
    /// The 1.5 / 1.6 and 1.7 builds share this patch; each has its own FontManager
    /// that provides the same two methods.
    /// </summary>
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

        // Resolved once: Prepare and TargetMethods both need the result, and a type search walks every loaded assembly.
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

                // Every overload with that name declared by the type itself.
                foreach (MethodInfo method in AccessTools.GetDeclaredMethods(type))
                {
                    if (method.Name == target[1] && !method.IsAbstract && !method.IsGenericMethodDefinition)
                        found.Add(method);
                }
            }

            targetCache = found;
            return found;
        }

        // __state: true when this call removed the offset, so only then is it restored.
        public static void Prefix(out bool __state)
        {
            __state = true;
            FontManager.SuspendVerticalOffset();
        }

        // A finalizer runs even when the game's method throws, so the offset is always restored.
        public static Exception Finalizer(Exception __exception, bool __state)
        {
            if (__state)
                FontManager.ResumeVerticalOffset();

            return __exception;
        }
    }
}
