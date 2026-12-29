#if !TEXT_ONLY
namespace ArabicSupport.Utils
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Reflection;
    using HarmonyLib;
    using UnityEngine;
    using Verse;

    /// <summary>Clears the text measurements that the game caches for itself.</summary>
    internal static class GameTextCaches
    {
        private static readonly HashSet<string> reported = new HashSet<string>();

        public static void Reset()
        {
            Step("Widgets.ClearLabelCache", () => CallStatic(typeof(Widgets), "ClearLabelCache"));
            Step("GenUI.ClearLabelWidthCache", () => CallStatic(AccessTools.TypeByName("Verse.GenUI"), "ClearLabelWidthCache"));
            Step("colonist bar labels", ResetColonistBar);
            Step("work tab headers", ResetWorkHeaders);
            Step("bottom bar buttons", ResetMainButtons);
        }

        private static void CallStatic(Type type, string name)
        {
            MethodInfo method = type == null ? null : type.GetMethod(name,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null, Type.EmptyTypes, null);

            if (method != null)
                method.Invoke(null, null);
        }

        /// <summary>Clears the colonist bar's label cache.</summary>
        private static void ResetColonistBar()
        {
            PropertyInfo state = typeof(Current).GetProperty("ProgramState", BindingFlags.Public | BindingFlags.Static);
            object current = state == null ? null : state.GetValue(null, null);
            if (current == null || current.ToString() != "Playing")
                return;

            PropertyInfo barProperty = typeof(Find).GetProperty("ColonistBar", BindingFlags.Public | BindingFlags.Static);
            object bar = barProperty == null ? null : barProperty.GetValue(null, null);
            if (bar == null)
                return;

            FieldInfo drawerField = AccessTools.Field(bar.GetType(), "drawer");
            object drawer = drawerField == null ? null : drawerField.GetValue(bar);
            if (drawer == null)
                return;

            MethodInfo clear = drawer.GetType().GetMethod("ClearLabelCache",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);

            if (clear != null)
                clear.Invoke(drawer, null);
        }

        /// <summary>Clears the cached Work tab header sizes.</summary>
        private static void ResetWorkHeaders()
        {
            Type defType = AccessTools.TypeByName("RimWorld.PawnColumnDef");
            FieldInfo workerField = defType == null ? null : AccessTools.Field(defType, "workerInt");
            if (workerField == null)
                return;

            foreach (object def in AllDefs(defType))
            {
                object worker = workerField.GetValue(def);
                if (worker == null)
                    continue;

                FieldInfo size = AccessTools.Field(worker.GetType(), "cachedWorkLabelSize");
                if (size != null && size.FieldType == typeof(Vector2))
                    size.SetValue(worker, Vector2.zero);
            }
        }

        /// <summary>Clears the cached main button captions.</summary>
        private static void ResetMainButtons()
        {
            Type defType = AccessTools.TypeByName("RimWorld.MainButtonDef");
            if (defType == null)
                return;

            FieldInfo capWidth = AccessTools.Field(defType, "cachedLabelCapWidth");
            FieldInfo shortWidth = AccessTools.Field(defType, "cachedShortenedLabelCapWidth");
            FieldInfo shortCap = AccessTools.Field(defType, "cachedShortenedLabelCap");

            foreach (object def in AllDefs(defType))
            {
                if (capWidth != null && capWidth.FieldType == typeof(float))
                    capWidth.SetValue(def, -1f);

                if (shortWidth != null && shortWidth.FieldType == typeof(float))
                    shortWidth.SetValue(def, -1f);

                if (shortCap != null && shortCap.FieldType == typeof(string))
                    shortCap.SetValue(def, null);
            }
        }

        private static IEnumerable<object> AllDefs(Type defType)
        {
            Type database = typeof(DefDatabase<>).MakeGenericType(defType);
            PropertyInfo list = database.GetProperty("AllDefsListForReading", BindingFlags.Public | BindingFlags.Static);
            IEnumerable defs = list == null ? null : list.GetValue(null, null) as IEnumerable;

            if (defs == null)
                yield break;

            foreach (object def in defs)
            {
                if (def != null)
                    yield return def;
            }
        }

        /// <summary>Runs one cache-clearing step and ignores its failure.</summary>
        private static void Step(string name, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                if (reported.Add(name))
                    Log.Warning("[Arabic Support] Could not reset the game's cache '" + name + "': " + ex.Message);
            }
        }
    }
}
#endif
