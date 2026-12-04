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
    /// Keeps the priority numbers of the Work tab where the game puts them.
    ///
    /// The "vertical offset" sliders of the settings window move the text of a
    /// font size up or down. The Work tab draws its priority numbers (1, 2, 3, 4)
    /// with the same Medium text, so they moved with the sliders and ended up
    /// off-centre in their boxes. This patch takes the vertical offset off
    /// while a priority number is drawn and puts it back right after, so the
    /// sliders only affect words. The size and the font stay as chosen.
    ///
    /// Two methods are hooked: the one that draws the box with its number
    /// (WidgetsWork.DrawWorkBoxFor) and the Work tab's table cell that calls it
    /// (PawnColumnWorker_WorkPriority.DoCell), in case a game version draws the
    /// number in the cell itself. Both are looked up by name, so a different
    /// signature in another game version cannot stop the mod from loading; a
    /// method that is not found is simply left alone. Nested calls are counted
    /// by FontManager, so hooking both costs nothing extra.
    ///
    /// The same patch serves the 1.5 / 1.6 and the 1.7 build: each has its own
    /// FontManager with the same two methods.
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

        // Looked up once: Prepare and TargetMethods both ask, and a type search walks every loaded assembly.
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

        // __state: true when this call took the offset off, so only then is it put back.
        public static void Prefix(out bool __state)
        {
            __state = true;
            FontManager.SuspendVerticalOffset();
        }

        // A Finalizer runs even when the game's method throws: the offset must always come back.
        public static Exception Finalizer(Exception __exception, bool __state)
        {
            if (__state)
                FontManager.ResumeVerticalOffset();

            return __exception;
        }
    }
}
