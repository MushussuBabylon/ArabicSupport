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
    /// right-aligned Arabic text fits the room the widget really leaves for it:
    ///
    ///   RadioButtonLabeled, CheckboxLabeled, CheckboxLabeledSelectable
    ///       draw a box at the right end of the widget, so the text is kept clear of
    ///       it (the difficulty and storyteller options, every checkbox in the settings
    ///       windows). A radio button draws its box over its label, a check box leaves
    ///       room for it already: the label is limited, not shortened by a fixed amount.
    ///
    ///   ButtonTextSubtle
    ///       the bottom tab bar and the architect menu: the label is moved in by a
    ///       margin, so the text is kept inside the button with the same margin on
    ///       the right.
    ///
    ///   HorizontalSlider, FloatRange, IntRange, QualityRange
    ///       draw a label at each end of the control. Both are anchored to the top
    ///       and both would be flipped to the right, on top of each other; they
    ///       describe the ends of a control that is not mirrored, so they keep
    ///       their anchors.
    ///
    /// Only active while "Right-align Arabic text" is on, and it only prepares a
    /// rectangle: nothing is drawn or moved here. Every overload whose first
    /// parameter is a Rect is patched, because the exact set differs between game
    /// versions; a widget that does not exist in this version is simply skipped.
    /// </summary>
    [HarmonyPatch]
    public static class Patch_WidgetLabelFrames
    {
        // The game's check and radio boxes are 24 pixels wide, at the right edge.
        private const float BoxSize = 24f;

        // Air between the end of the text and the box.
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

        // HorizontalSlider and its renamed variants, and the range widgets.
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

        // The announcement ends with the widget, whether or not a label used it,
        // and whether or not the widget threw.
        public static Exception Finalizer(Exception __exception)
        {
            LabelLayout.End();
            return __exception;
        }
    }
}
