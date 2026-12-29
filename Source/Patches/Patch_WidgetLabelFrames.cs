#if !TEXT_ONLY
namespace ArabicSupport.Patches
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using ArabicSupport.Settings;
    using HarmonyLib;
    using UnityEngine;
    using Verse;

    /// <summary>Tells LabelLayout which widget is drawing a label.</summary>
    [HarmonyPatch]
    public static class Patch_WidgetLabelFrames
    {
        /// <summary>Width of the game's check and radio boxes.</summary>
        private const float BoxSize = 24f;

        /// <summary>Space between the end of the text and the box.</summary>
        private const float BoxGap = 4f;

        private static List<MethodBase> targets;

        public static IEnumerable<MethodBase> TargetMethods()
        {
            if (targets != null)
                return targets;

            targets = new List<MethodBase>();

            try
            {
                foreach (MethodInfo method in AccessTools.GetDeclaredMethods(typeof(Widgets)))
                {
                    if (!method.IsStatic || method.IsGenericMethodDefinition)
                        continue;

                    if (!IsWatched(method.Name))
                        continue;

                    ParameterInfo[] parameters = method.GetParameters();

                    if (parameters.Length >= 1 && parameters[0].ParameterType == typeof(Rect))
                        targets.Add(method);
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[Arabic Support] Could not look up the label widgets: " + ex.Message);
            }

            return targets;
        }

        public static bool Prepare()
        {
            try
            {
                return TargetMethods().Any();
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool IsWatched(string name)
        {
            return name == "RadioButtonLabeled" ||
                   name == "CheckboxLabeled" ||
                   name == "CheckboxLabeledSelectable" ||
                   name == "ButtonTextSubtle" ||
                   KeepsEndLabels(name);
        }

        /// <summary>HorizontalSlider (including renamed variants) and the range widgets.</summary>
        private static bool KeepsEndLabels(string name)
        {
            return name.StartsWith("HorizontalSlider", StringComparison.Ordinal) ||
                   name == "FloatRange" ||
                   name == "IntRange" ||
                   name == "QualityRange";
        }

        /// <summary>Records the widget that is drawing.</summary>
        public static void Prefix(MethodBase __originalMethod, Rect __0)
        {
            try
            {
                ArabicSupportSettings settings = ArabicSupportMod.Settings;
                if (settings == null || !settings.rightAlignArabic)
                    return;

                if (!UnityData.IsInMainThread)
                    return;

                string name = __originalMethod.Name;

                if (name == "ButtonTextSubtle")
                    LabelLayout.BeginMirror(__0);
                else if (KeepsEndLabels(name))
                    LabelLayout.BeginKeepAnchors();
                else
                    LabelLayout.BeginReserve(__0, BoxSize + BoxGap);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[Arabic Support] Label layout failed: {ex}", 102783491);
            }
        }

        /// <summary>Ends the widget's layout state, even after an error.</summary>
        public static Exception Finalizer(Exception __exception)
        {
            LabelLayout.End();
            return __exception;
        }
    }
}
#endif
