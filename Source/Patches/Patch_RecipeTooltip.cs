namespace ArabicSupport.Core
{
    using ArabicSupport.Utils;

    /// <summary>
    /// Holds a recipe tooltip heading until the names that follow it arrive.
    /// BillUtility.LayoutTooltip calls RecipeTooltipLayout.Label twice, first
    /// with the "Replaces:" heading and then with the part names, and Label
    /// places calls left to right, so an Arabic heading lands on the wrong
    /// side of the names. Holding the heading and drawing it joined to the
    /// names as one label lets the bidi layout put it on the right.
    /// </summary>
    public sealed class RecipeTooltipHeading
    {
        private string held;

        public bool HasHeldHeading => held != null;

        /// <summary>
        /// When a heading is held, joins it to the text and clears it.
        /// Returns false, with the text unchanged, when nothing is held.
        /// </summary>
        public bool TryJoin(string text, out string result)
        {
            if (held == null)
            {
                result = text;
                return false;
            }

            result = held + text;
            held = null;
            return true;
        }

        /// <summary>
        /// Holds the text when it contains Arabic and exactly equals one of
        /// the two heading forms. Returns true when it was held and must not
        /// be drawn yet.
        /// </summary>
        public bool TryHold(string text, string heading, string headingTitle)
        {
            if (text == null || !ArabicDetector.ContainsArabic(text))
                return false;

            if (text != heading && text != headingTitle)
                return false;

            held = text;
            return true;
        }

        /// <summary>Forgets a held heading, so it cannot leak into the next tooltip.</summary>
        public void Reset()
        {
            held = null;
        }
    }
}

#if !TEXT_ONLY
namespace ArabicSupport.Patches
{
    using System;
    using System.Reflection;
    using ArabicSupport.Core;
    using ArabicSupport.Utils;
    using HarmonyLib;
    using Verse;

    /// <summary>The heading shared by the two recipe tooltip patches.</summary>
    internal static class RecipeTooltipState
    {
        public static readonly RecipeTooltipHeading Heading = new RecipeTooltipHeading();

        /// <summary>The layout type, found by name; null when the game has none.</summary>
        public static Type LayoutType()
        {
            try
            {
                return AccessTools.TypeByName("RimWorld.RecipeTooltipLayout");
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    /// <summary>Holds the "Replaces:" heading until the part names arrive.</summary>
    [HarmonyPatch]
    public static class Patch_RecipeTooltipLabel
    {
        public static bool Prepare()
        {
            return TargetMethod() != null;
        }

        public static MethodBase TargetMethod()
        {
            Type layout = RecipeTooltipState.LayoutType();
            return layout == null
                ? null
                : AccessTools.Method(layout, "Label", new[] { typeof(string), typeof(bool), typeof(GameFont) });
        }

        public static bool Prefix(ref string text, bool draw, GameFont font)
        {
            try
            {
                if (RecipeTooltipState.Heading.TryJoin(text, out string joined))
                {
                    text = joined;
                    return true;
                }

                if (string.IsNullOrEmpty(text) || !ArabicDetector.ContainsArabic(text))
                    return true;

                string heading = ("Replaces".Translate() + ": ").Colorize(ColoredText.WarningColor);
                string headingTitle = ("Replaces".Translate() + ": ").AsTipTitle();

                return !RecipeTooltipState.Heading.TryHold(text, heading, headingTitle);
            }
            catch (Exception)
            {
                return true;
            }
        }
    }

    /// <summary>Clears a held heading when the layout starts again.</summary>
    [HarmonyPatch]
    public static class Patch_RecipeTooltipReset
    {
        public static bool Prepare()
        {
            return TargetMethod() != null;
        }

        public static MethodBase TargetMethod()
        {
            Type layout = RecipeTooltipState.LayoutType();
            return layout == null
                ? null
                : AccessTools.Method(layout, "Reset", new[] { typeof(float) });
        }

        public static void Prefix()
        {
            RecipeTooltipState.Heading.Reset();
        }
    }
}
#endif
