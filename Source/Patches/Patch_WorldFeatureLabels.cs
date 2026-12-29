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

    /// <summary>Shapes and orders the names written on the world map.</summary>
    [HarmonyPatch]
    public static class Patch_WorldFeatureLabels
    {
        private static readonly string[] MeshTypes =
        {
            "RimWorld.Planet.WorldFeatureTextMesh_Legacy",
            "RimWorld.Planet.WorldFeatureTextMesh_TextMeshPro",
        };

        private static List<MethodBase> targets;
        private static bool failed;

        public static bool Prepare()
        {
            try
            {
                if (TargetMethods().Any())
                    return true;

                Log.Warning("[Arabic Support] The world map's label classes were not found; Arabic names on the world map are not shaped.");
            }
            catch (Exception ex)
            {
                Log.Warning("[Arabic Support] Could not look up the world map's label classes: " + ex.Message);
            }

            return false;
        }

        /// <summary>Finds the methods to patch (cached).</summary>
        public static IEnumerable<MethodBase> TargetMethods()
        {
            if (targets != null)
                return targets;

            targets = new List<MethodBase>();

            foreach (string typeName in MeshTypes)
            {
                Type type = AccessTools.TypeByName(typeName);
                MethodBase setter = type == null ? null : AccessTools.PropertySetter(type, "Text");

                if (setter != null)
                    targets.Add(setter);
            }

            return targets;
        }

        /// <summary>Shapes and orders the world map label.</summary>
        public static void Prefix(ref string __0)
        {
            if (failed || string.IsNullOrEmpty(__0) || !ArabicDetector.ContainsArabic(__0))
                return;

            try
            {
                PrefixImpl(ref __0);
            }
            catch (Exception ex)
            {
                failed = true;
                Log.ErrorOnce($"[Arabic Support] Shaping world map labels failed and is switched off: {ex}", 102783475);
            }
        }

        private static void PrefixImpl(ref string text)
        {
            if (!UnityData.IsInMainThread)
                return;

            text = NormalizedTextCache.Get(text);
        }
    }
}
#endif
