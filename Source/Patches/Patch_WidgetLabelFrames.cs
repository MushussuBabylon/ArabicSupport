using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ArabicSupport.Settings;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace ArabicSupport.Patches
{
    /// <summary>
    /// Tells <see cref="LabelLayout"/> which widget is about to draw a label, so that
    /// right-aligned Arabic text fits the room the widget actually leaves for it:
    ///
    ///   RadioButtonLabeled, CheckboxLabeled, CheckboxLabeledSelectable
    ///       Draw a box at the right end of the widget, so the text is kept clear of it
    ///       (difficulty and storyteller options, every check box in the settings
    ///       windows). A radio button draws its box over its label, while a check box
    ///       already leaves room for it; the label is limited to the free area rather
    ///       than shortened by a fixed amount.
    ///
    ///   ButtonTextSubtle
    ///       The bottom tab bar and the architect menu. The label is indented by a
    ///       margin, so the text is kept inside the button with the same margin on the
    ///       right.
    ///
    ///   HorizontalSlider, FloatRange, IntRange, QualityRange
    ///       Draw a label at each end of the control. Both are top-anchored and would
    ///       both be flipped to the right, on top of each other. They describe the ends
    ///       of a control that is not mirrored, so they keep their anchors.
    ///
    /// Active only while "Right-align Arabic text" is on. It only prepares layout state;
    /// nothing is drawn or moved here. Every overload whose first parameter is a Rect is
    /// patched, since the set of overloads differs between game versions, and a widget
    /// that does not exist in the installed version is skipped.
    /// </summary>
    [HarmonyPatch]
    public static class Patch_WidgetLabelFrames
    {
        // The game's check and radio boxes are 24 pixels wide and sit at the right edge.
        private const float BoxSize = 24f;

        // Space between the end of the text and the box.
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

        // HorizontalSlider (including renamed variants) and the range widgets.
        private static bool KeepsEndLabels(string name)
        {
            return name.StartsWith("HorizontalSlider", StringComparison.Ordinal) ||
                   name == "FloatRange" ||
                   name == "IntRange" ||
                   name == "QualityRange";
        }

        // __0 is the widget's rectangle, whichever overload this is.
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

        // The layout state ends with the widget, whether or not a label used it and
        // whether or not the widget threw.
        public static Exception Finalizer(Exception __exception)
        {
            LabelLayout.End();
            return __exception;
        }
    }
}
