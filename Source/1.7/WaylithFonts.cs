#if V1_7
namespace ArabicSupport.Fonts
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using UnityEngine;

    /// <summary>Reaches the parts of the RimWorld 1.7 engine that the font code needs.</summary>
    internal static class WaylithFonts
    {
        private const BindingFlags AnyMember =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        /// <summary>Rendering mode passed to RegisterFont (smooth, hinted).</summary>
        private const int SmoothHintedMode = 1;

        private static bool resolved;
        private static string problem;

        private static PropertyInfo backendProperty;
        private static FieldInfo backendField;
        private static Type backendType;          // declared type of GuiBackend.Current (the IGuiBackend interface)

        private static MethodInfo registerMethod;
        private static bool registerHasMode;

        private static PropertyInfo indexProperty;
        private static PropertyInfo sizeProperty;
        private static FieldInfo materialField;

        /// <summary>Why the engine's font system cannot be used, or null when it can.</summary>
        public static string Problem
        {
            get
            {
                Resolve();
                return problem;
            }
        }

        /// <summary>Returns the engine's GUI backend, or null when it is not ready.</summary>
        public static object GetBackend()
        {
            Resolve();
            if (problem != null)
                return null;

            try
            {
                return backendProperty != null
                    ? backendProperty.GetValue(null, null)
                    : backendField.GetValue(null);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Registers font bytes with the engine and returns the font index.</summary>
        public static int Register(object backend, string name, byte[] data, float size)
        {
            MethodInfo method = FindRegisterMethod(backend);

            object[] args = registerHasMode
                ? new object[] { name, data, size, SmoothHintedMode }
                : new object[] { name, data, size };

            try
            {
                return Convert.ToInt32(method.Invoke(backend, args));
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                throw new InvalidOperationException(ex.InnerException.Message, ex.InnerException);
            }
        }

        /// <summary>Gets the index of the registered font that font draws with.</summary>
        public static int GetIndex(Font font)
        {
            Resolve();
            if (indexProperty == null)
                throw new InvalidOperationException(problem ?? "Font.GameFontIndex is not available.");

            return Convert.ToInt32(indexProperty.GetValue(font, null));
        }

        /// <summary>Makes font draw with the registered font at index.</summary>
        public static void SetIndex(Font font, int index)
        {
            Resolve();
            if (indexProperty == null)
                throw new InvalidOperationException(problem ?? "Font.GameFontIndex is not available.");

            indexProperty.SetValue(font, index, null);
        }

        /// <summary>Returns the font's pixel size as reported by the engine, or 0 when unknown.</summary>
        public static int GetSize(Font font)
        {
            Resolve();
            if (sizeProperty == null)
                return 0;

            try
            {
                return Convert.ToInt32(sizeProperty.GetValue(font, null));
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>Returns the font's cached material (an engine object), or null.</summary>
        public static object GetMaterial(Font font)
        {
            Resolve();
            return materialField == null ? null : materialField.GetValue(font);
        }

        /// <summary>Replaces the font's cached material; used to reset it after the font index changes.</summary>
        public static void SetMaterial(Font font, object material)
        {
            Resolve();
            if (materialField != null)
                materialField.SetValue(font, material);
        }

        /// <summary>Looks up the engine members once and records Problem when something is missing.</summary>
        private static void Resolve()
        {
            if (resolved)
                return;
            resolved = true;

            try
            {
                Type font = typeof(Font);

                indexProperty = font.GetProperty("GameFontIndex", AnyMember);
                if (indexProperty == null || !indexProperty.CanRead || !indexProperty.CanWrite)
                {
                    indexProperty = null;
                    problem = "this game has no Font.GameFontIndex, so it is not RimWorld 1.7 or newer.";
                    return;
                }

                sizeProperty = font.GetProperty("fontSize", AnyMember);
                materialField = font.GetField("_material", AnyMember);

                Type guiBackend = font.Assembly.GetType("UnityStubs.Gui.GuiBackend", false)
                                  ?? FindType("UnityStubs.Gui.GuiBackend");
                if (guiBackend == null)
                {
                    problem = "the engine's GUI backend (UnityStubs.Gui.GuiBackend) was not found.";
                    return;
                }

                backendProperty = guiBackend.GetProperty("Current", AnyMember);
                if (backendProperty != null)
                {
                    backendType = backendProperty.PropertyType;
                }
                else
                {
                    backendField = guiBackend.GetField("Current", AnyMember);
                    if (backendField != null)
                        backendType = backendField.FieldType;
                }

                if (backendType == null)
                    problem = "UnityStubs.Gui.GuiBackend.Current was not found.";
            }
            catch (Exception ex)
            {
                problem = "the engine's font API could not be inspected (" + ex.Message + ").";
            }
        }

        /// <summary>Searches all loaded assemblies for a type by full name.</summary>
        private static Type FindType(string fullName)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    Type type = assembly.GetType(fullName, false);
                    if (type != null)
                        return type;
                }
                catch
                {
                }
            }

            return null;
        }

        /// <summary>Finds the backend's RegisterFont method.</summary>
        private static MethodInfo FindRegisterMethod(object backend)
        {
            if (registerMethod != null)
                return registerMethod;

            if (backend == null)
                throw new ArgumentNullException("backend");

            var types = new List<Type>();
            if (backendType != null)
                types.Add(backendType);
            types.Add(backend.GetType());

            MethodInfo withoutMode = null;

            foreach (Type type in types)
            {
                foreach (MethodInfo method in type.GetMethods(AnyMember))
                {
                    if (method.Name != "RegisterFont" || method.ReturnType != typeof(int))
                        continue;

                    ParameterInfo[] p = method.GetParameters();
                    if (p.Length < 3 || p.Length > 4 ||
                        p[0].ParameterType != typeof(string) ||
                        p[1].ParameterType != typeof(byte[]) ||
                        p[2].ParameterType != typeof(float))
                        continue;

                    if (p.Length == 4)
                    {
                        if (p[3].ParameterType != typeof(int))
                            continue;

                        registerMethod = method;
                        registerHasMode = true;
                        return method;
                    }

                    if (withoutMode == null)
                        withoutMode = method;
                }
            }

            if (withoutMode != null)
            {
                registerMethod = withoutMode;
                registerHasMode = false;
                return withoutMode;
            }

            throw new MissingMethodException("The engine's GUI backend has no RegisterFont(string, byte[], float, int).");
        }
    }
}
#endif
