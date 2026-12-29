#if !TEXT_ONLY
namespace ArabicSupport.Patches
{
    using System;
    using System.Linq;
    using HarmonyLib;
    using Verse;

    /// <summary>Applies every [HarmonyPatch] class of this assembly at game startup.</summary>
    [StaticConstructorOnStartup]
    public static class HarmonyInit
    {
        public const string HarmonyId = "mushussubabylon.arabicsupport";

        static HarmonyInit()
        {
            var harmony = new Harmony(HarmonyId);
            try
            {
                var patchTypes = typeof(HarmonyInit).Assembly
                    .GetTypes()
                    .Where(t => t.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0);

                foreach (var type in patchTypes)
                {
                    try
                    {
                        harmony.CreateClassProcessor(type).Patch();
                    }
                    catch (Exception ex)
                    {
                        Log.Error($"[Arabic Support] Failed to apply {type.FullName}: {ex}");
                    }
                }
                RulePackHook.Install(harmony);

#if V1_7
                Log.Message("[Arabic Support] Harmony patches applied successfully (RimWorld 1.7 build: text wrapping, harakat, fonts and Arabic typing).");
#else
                Log.Message("[Arabic Support] Harmony patches applied successfully.");
#endif
            }
            catch (Exception ex)
            {
                Log.Error($"[Arabic Support] Harmony initialization failed: {ex}");
            }
        }
    }
}
#endif
