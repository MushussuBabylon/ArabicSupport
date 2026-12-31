#if V1_7
namespace ArabicSupport.Patches
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using System.Runtime.CompilerServices;
    using System.Text.RegularExpressions;
    using ArabicSupport.Caching;
    using ArabicSupport.Settings;
    using ArabicSupport.TextInput;
    using ArabicSupport.Utils;
    using HarmonyLib;
    using UnityEngine;
    using Verse;

    /// <summary>Makes typing Arabic work in the game's text fields.</summary>
    public static class TextInputCore
    {
        /// <summary>Converts Arabic-Indic digits to 0-9.</summary>
        private const bool ConvertArabicIndicDigits = true;

        private const int MaxFailures = 3;

        /// <summary>Per-call state handed from the prefix to the postfix.</summary>
        public struct InputState
        {
            public bool Outer;          // this call is the outermost patched call
            public string Original;     // text as the caller passed it in (set on key events only)
            public bool Handled;        // this patch produced the final text itself
            public bool Changed;        // ... and it differs from Original
            public bool HasAnchor;      // the visual index of the edit is known
            public int Anchor;
            public bool Inserted;       // a character was inserted by the game
            public int MaxLength;       // limit of the field (0 = none)
            public string Raw;          // the text as the caller passed it in, when it was converted for display
            public string Converted;    // ... and what the field was given instead

            /// <summary>The character typed, used when no editor object was found.</summary>
            public char Typed;
            public char Pending;        // the letter or digit to add at the logical end (0 = none)
            public char Substituted;    // what the game received instead (the isolated form), or the same character
            public bool PendingBackspace;
            public string ClipboardBefore;  // the clipboard as the prefix found it
            public bool HasClipboardBefore;
            public string EngineClipboardBefore;    // ... and the engine's own clipboard
            public bool HasEngineClipboardBefore;
            public bool Paste;          // this call is a paste
            public string PasteText;    // the normal text being pasted
            public string PasteVisual;  // ... and the drawn text the game was given instead
            public string PasteClipboard;   // the clipboards to put back after the paste
            public string PasteEngineClipboard;
            public bool RestoreClipboard;
            public bool HasSelection;   // the selection the paste or cut acts on is known
            public int SelectionStart;
            public int SelectionLength;
            public string PendingLogicalText;   // reading-order text after a delete the game re-shapes
            public int PendingLogicalCaret;     // ... and where the caret stands in it (-1 = none)
        }

        private enum ClipboardAction { None, Copy, Cut, Paste }

        private static int depth;

        // The last edit this patch made: drawn text, drawn caret, and the
        // reading-order text and caret. The drawn caret alone is ambiguous
        // where Arabic meets English or numbers, so Backspace right after an
        // edit deletes the reading-order character before the remembered caret.
        private static string lastEditText;
        private static int lastEditCaret = -1;
        private static string lastEditLogicalText;
        private static int lastEditLogicalCaret = -1;

        private static bool loggedFirstKey;
        private static bool loggedRenormalizeFailure;
        private static bool disabled;
        private static bool conversionFailed;
        private static bool editorBroken;
        private static bool editorByGetState;
        private static int failures;
        private static readonly HashSet<string> warned = new HashSet<string>();

        /// <summary>True when the text field method can be patched.</summary>
        public static bool CanPatch(string label, MethodBase method, string[] parameterNames)
        {
            string problem = null;
            if (method == null)
            {
                problem = "was not found in this game version";
            }
            else
            {
                ParameterInfo[] parameters = method.GetParameters();
                for (int i = 0; i < parameterNames.Length; i++)
                {
                    if (i >= parameters.Length || parameters[i].Name != parameterNames[i])
                    {
                        problem = "has different parameter names in this game version";
                        break;
                    }
                }
            }

            if (problem == null) return true;

            if (warned.Add(label))
                Log.Warning("[Arabic Support] " + label + " " + problem + ": Arabic typing is not available for it.");
            return false;
        }

        public static void Prefix(Rect rect, ref string text, int maxLength, Regex validator, bool readOnly,
            out InputState state)
        {
            state = default(InputState);
            state.PendingLogicalCaret = -1;
            state.Outer = depth == 0;
            depth++;

            if (!state.Outer) return;

            string raw = text;
            ConvertReadingOrderText(ref text);
            if (!ReferenceEquals(raw, text))
            {
                state.Raw = raw;
                state.Converted = text;
            }

            if (disabled) return;

            try
            {
                PrefixGate(rect, ref text, maxLength, validator, readOnly, ref state);
            }
            catch (Exception ex)
            {
                Fail("prefix", ex);
            }
        }

        /// <summary>Converts Arabic the game put into a field in reading order.</summary>
        private static void ConvertReadingOrderText(ref string text)
        {
            if (conversionFailed || string.IsNullOrEmpty(text) || !ArabicDetector.ContainsArabic(text)) return;

            ArabicSupportSettings settings = ArabicSupportMod.Settings;
            if (settings != null && !settings.textInputFix) return;

            if (!UnityData.IsInMainThread) return;

            try
            {
                text = FieldTextCache.Get(text);
            }
            catch (Exception ex)
            {
                conversionFailed = true;
                Log.ErrorOnce("[Arabic Support] Converting text for a text field failed: " + ex, 102783476);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PrefixGate(Rect rect, ref string text, int maxLength, Regex validator,
            bool readOnly, ref InputState state)
        {
            Event e = Event.current;
            if (e == null || (e.type != EventType.KeyDown && e.type != EventType.ExecuteCommand)) return;

            ArabicSupportSettings settings = ArabicSupportMod.Settings;
            if (settings != null && !settings.textInputFix) return;

            state.MaxLength = maxLength;
            PrefixImpl(e, rect, ref text, maxLength, validator, readOnly, ref state);
        }

        public static void Postfix(Rect rect, ref string result, InputState state)
        {
            if (state.Outer)
            {
                try
                {
                    ConvertCopiedClipboard(state);
                    RestorePasteClipboard(state);
                }
                catch (Exception ex)
                {
                    Log.ErrorOnce("[Arabic Support] Text input (clipboard) failed: " + ex, 102783478);
                }
            }

            if (state.Outer && state.Raw != null && string.Equals(result, state.Converted, StringComparison.Ordinal))
                result = state.Raw;

            if (!state.Outer || state.Original == null || disabled) return;

            try
            {
                PostfixImpl(rect, ref result, state);
            }
            catch (Exception ex)
            {
                Fail("postfix", ex);
            }
        }

        public static void Finalizer(InputState state)
        {
            if (depth > 0) depth--;

            // Also here, so a paste that throws still leaves the clipboard as it was.
            if (state.Outer)
            {
                try
                {
                    RestorePasteClipboard(state);
                }
                catch (Exception)
                {
                }
            }
        }

        /// <summary>
        /// A copy or cut out of a field puts drawn text on the clipboard; the
        /// clipboard holds normal text, so it is turned back into reading order.
        /// Both the Unity clipboard and the engine's own are checked, because it
        /// is not known which of them the game itself uses.
        /// </summary>
        private static void ConvertCopiedClipboard(InputState state)
        {
            if (state.Paste) return;

            string system = state.HasClipboardBefore ? ClipboardAccess.GetSystem() : null;
            string engine = state.HasEngineClipboardBefore ? ClipboardAccess.GetEngine() : null;

            if (system != null && system != state.ClipboardBefore && FieldText.HasJoinedArabic(system))
                ClipboardAccess.SetSystem(FieldText.ToClipboardText(system));

            if (engine != null && engine != state.EngineClipboardBefore && FieldText.HasJoinedArabic(engine))
                ClipboardAccess.SetEngine(FieldText.ToClipboardText(engine));
        }

        /// <summary>Puts back the clipboards that were swapped for drawn text for a paste.</summary>
        private static void RestorePasteClipboard(InputState state)
        {
            if (!state.RestoreClipboard) return;

            ClipboardAccess.SetSystem(state.PasteClipboard);
            ClipboardAccess.SetEngine(state.PasteEngineClipboard);
        }

        private static void Fail(string where, Exception ex)
        {
            failures++;
            Log.ErrorOnce("[Arabic Support] Text input (" + where + ") failed: " + ex, 102783470 + (where == "prefix" ? 0 : 4));

            if (failures >= MaxFailures && !disabled)
            {
                disabled = true;
                Log.Warning("[Arabic Support] Text input handling failed " + failures + " times and is switched off for this session. " +
                            "The game's own text fields keep working. Please report the first error above.");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PostfixImpl(Rect rect, ref string result, InputState state)
        {
            if (state.Handled)
            {
                if (state.Changed) MarkChanged();
                return;
            }

            string original = state.Original;

            if (result == null) return;

            if (state.Paste && TryFixPaste(rect, original, ref result, state))
                return;

            if (result == original || result.Length == 0) return;
            if (!ArabicDetector.ContainsArabic(result) && !ArabicDetector.ContainsArabic(original)) return;

            object ed = FindEditor(rect, result);
            int editorCaret = 0;
            int editorSelect = 0;
            bool editorSelection = false;
            bool hasEditor = ed != null && ReadEditor(ed, out editorCaret, out editorSelect, out editorSelection);

            if (state.Pending != '\0' || state.PendingBackspace)
            {
                string completed;
                int completedCaret;
                string completedLogicalText;
                int completedLogicalCaret;
                if (TryComplete(original, result, state, out completed, out completedCaret,
                        out completedLogicalText, out completedLogicalCaret))
                {
                    if (hasEditor) WriteEditor(ed, completed, completedCaret);
                    result = completed;
                    RememberEdit(completed, completedCaret, completedLogicalText, completedLogicalCaret);
                    return;
                }
            }

            int anchor;
            if (state.HasAnchor) anchor = state.Anchor;
            else if (hasEditor && result.Length == original.Length + 1) anchor = editorCaret - 1;
            else anchor = ArabicText.CommonPrefixLength(original, result);

            // A paste is re-shaped with inserted = false, or the caret lands inside
            // a pasted number.
            bool inserted = !state.Paste && (state.Inserted || result.Length > original.Length);

            string fixedText;
            int caret;
            if (!ArabicText.TryRenormalize(original, result, anchor, inserted, out fixedText, out caret))
            {
                if (!loggedRenormalizeFailure)
                {
                    loggedRenormalizeFailure = true;
                    Log.Warning("[Arabic Support] Text input: could not safely re-shape an edit " +
                                "(unusual mix of Arabic, digits and Latin). The text was left as typed.");
                }
                return;
            }

            result = fixedText;
            if (hasEditor) WriteEditor(ed, fixedText, caret);

            if (state.PendingLogicalCaret >= 0)
                RememberEdit(fixedText, caret, state.PendingLogicalText, state.PendingLogicalCaret);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PrefixImpl(Event e, Rect rect, ref string text, int maxLength, Regex validator,
            bool readOnly, ref InputState state)
        {
            string current = text ?? string.Empty;

            state.Original = current;

            ClipboardAction action = ClipboardActionOf(e);

            if (action != ClipboardAction.None)
            {
                state.ClipboardBefore = ClipboardAccess.GetSystem();
                state.HasClipboardBefore = true;
                state.EngineClipboardBefore = ClipboardAccess.GetEngine();
                state.HasEngineClipboardBefore = true;

                if (action == ClipboardAction.Copy)
                    return;

                if (readOnly)
                    return;

                if (action == ClipboardAction.Paste)
                {
                    PreparePaste(e, rect, ref text, current, maxLength, validator, ref state);
                    return;
                }

                // A cut: the game removes the selection and copies it. The anchor is
                // where the selection stood, so the join is re-shaped there.
                RememberSelection(rect, current, ref state);
                state.HasAnchor = state.HasSelection;
                state.Anchor = state.SelectionStart;
                return;
            }

            if (readOnly || e.type != EventType.KeyDown) return;

            bool command, control, alt;
            ReadModifiers(e, out command, out control, out alt);

            char ch = e.character;
            bool typedChar = ch >= ' ' && ch != (char)127 && !command && !(control && !alt);
            bool deleteKey = !typedChar &&
                             (e.keyCode == KeyCode.Backspace || e.keyCode == KeyCode.Delete) &&
                             !control && !alt && !command;

            if (!typedChar && !deleteKey) return;

            object ed = FindEditor(rect, current);
            int caret = 0;
            int select = 0;
            bool selection = false;
            if (ed != null && !ReadEditor(ed, out caret, out select, out selection)) ed = null;

            if (ed == null)
            {
                HandleWithoutEditor(e, current, ch, typedChar, ref state);
                return;
            }

            if (typedChar)
            {
                HandleTypedChar(e, ed, caret, select, selection, ref text, current, ch, maxLength, validator, ref state);
                return;
            }

            HandleDelete(e, ed, caret, selection, ref text, current, ref state);
        }

        /// <summary>The copy, cut or paste a key or command event asks for, if any.</summary>
        private static ClipboardAction ClipboardActionOf(Event e)
        {
            bool shift;
            string commandName;
            ReadShiftCommand(e, out shift, out commandName);

            if (e.type == EventType.ExecuteCommand)
            {
                if (commandName == "Copy") return ClipboardAction.Copy;
                if (commandName == "Cut") return ClipboardAction.Cut;
                if (commandName == "Paste") return ClipboardAction.Paste;
                return ClipboardAction.None;
            }

            if (e.type != EventType.KeyDown) return ClipboardAction.None;

            bool command, control, alt;
            ReadModifiers(e, out command, out control, out alt);
            bool shortcut = (control || command) && !alt;

            if (shortcut && e.keyCode == KeyCode.C) return ClipboardAction.Copy;
            if (shortcut && e.keyCode == KeyCode.X) return ClipboardAction.Cut;
            if (shortcut && e.keyCode == KeyCode.V) return ClipboardAction.Paste;
            if (control && !alt && e.keyCode == KeyCode.Insert) return ClipboardAction.Copy;
            if (shift && e.keyCode == KeyCode.Insert) return ClipboardAction.Paste;
            if (shift && e.keyCode == KeyCode.Delete) return ClipboardAction.Cut;

            return ClipboardAction.None;
        }

        /// <summary>Remembers the selection of the focused field, when it can be found.</summary>
        private static void RememberSelection(Rect rect, string current, ref InputState state)
        {
            object ed = FindEditor(rect, current);
            int caret, select;
            bool selection;

            if (ed == null || !ReadEditor(ed, out caret, out select, out selection))
                return;

            int start = Math.Min(caret, select);
            int end = Math.Max(caret, select);
            state.SelectionStart = Math.Max(0, Math.Min(start, current.Length));
            state.SelectionLength = Math.Max(0, Math.Min(end, current.Length) - state.SelectionStart);
            state.HasSelection = true;
        }

        /// <summary>
        /// Pastes at the remembered reading-order caret when there is no
        /// selection and the text and drawn cursor are unchanged since the
        /// last edit this patch made. The normal clipboard text is inserted
        /// into the remembered reading-order text and the event is used, so
        /// the game does not paste as well and the clipboards are never swapped.
        /// False when today's paste path should be used instead.
        /// </summary>
        private static bool TryRememberedPaste(Event e, Rect rect, ref string textArg, string current,
            string clipboard, int maxLength, Regex validator, ref InputState state)
        {
            if (!state.HasSelection || state.SelectionLength != 0 ||
                current != lastEditText || state.SelectionStart != lastEditCaret ||
                lastEditLogicalCaret < 0)
                return false;

            object ed = FindEditor(rect, current);
            if (ed == null) return false;

            string normal = clipboard.Replace("\r", string.Empty);

            // Text that is already drawn is turned back first, as in TryPaste.
            if (FieldText.HasJoinedArabic(normal) && DisplayText.Classify(normal) == TextWorld.Visual)
                normal = FieldText.LogicalText(normal);

            int room = maxLength > 0 ? Math.Max(0, maxLength - current.Length) : int.MaxValue;

            if (normal.Length > room)
            {
                int cut = room;

                if (cut > 0 && char.IsHighSurrogate(normal[cut - 1]))
                    cut--;

                normal = normal.Substring(0, cut);
            }

            string inserted;
            int insertedCaret;
            string insertedLogicalText;
            int insertedLogicalCaret;

            if (normal.Length == 0)
            {
                e.Use();
                state.Handled = true;
                return true;
            }

            if (!FieldText.TryInsertAtLogicalCaret(current, lastEditLogicalText, lastEditLogicalCaret,
                    normal, out inserted, out insertedCaret,
                    out insertedLogicalText, out insertedLogicalCaret))
                return false;

            if ((maxLength > 0 && inserted.Length > maxLength) ||
                (validator != null && !validator.IsMatch(inserted)))
            {
                e.Use();
                state.Handled = true;
                return true;
            }

            Apply(e, ed, ref textArg, inserted, insertedCaret,
                insertedLogicalText, insertedLogicalCaret, ref state);
            return true;
        }

        /// <summary>
        /// Swaps the clipboard for drawn text, so the game pastes text in the form
        /// the field holds instead of normal text that re-shaping would reverse.
        /// Both clipboards are swapped, and put back in the postfix and finalizer.
        /// </summary>
        private static void PreparePaste(Event e, Rect rect, ref string textArg, string current,
            int maxLength, Regex validator, ref InputState state)
        {
            state.Paste = true;
            RememberSelection(rect, current, ref state);
            state.HasAnchor = true;
            state.Anchor = state.HasSelection ? state.SelectionStart : current.Length;

            string system = state.HasClipboardBefore ? state.ClipboardBefore : ClipboardAccess.GetSystem();
            string engine = state.HasEngineClipboardBefore ? state.EngineClipboardBefore : ClipboardAccess.GetEngine();
            string clipboard = ArabicDetector.ContainsArabic(engine) ? engine
                : ArabicDetector.ContainsArabic(system) ? system
                : !string.IsNullOrEmpty(engine) ? engine
                : system;
            state.PasteText = clipboard;

            if (string.IsNullOrEmpty(clipboard)) return;

            // Paste right after an edit this patch made goes in at the
            // remembered reading-order caret, before the clipboard is swapped.
            if (TryRememberedPaste(e, rect, ref textArg, current, clipboard, maxLength, validator, ref state))
                return;

            if (!ArabicDetector.ContainsArabic(clipboard) && !ArabicDetector.ContainsArabic(current)) return;

            int selectionLength = state.HasSelection ? state.SelectionLength : 0;
            int room = maxLength > 0
                ? Math.Max(0, maxLength - (current.Length - selectionLength))
                : int.MaxValue;

            string visual;

            if (!FieldText.TryPreparePaste(clipboard, room, out visual))
            {
                // English or a number pasted into Arabic text is drawn as a segment
                // of the right-to-left line, spaces and all.
                string normal = clipboard.Replace("\r", string.Empty);

                if (normal.Length > room)
                    normal = normal.Substring(0, room);

                visual = ArabicText.ToVisual(normal, out _);
            }

            state.PasteVisual = visual;
            state.PasteClipboard = system;
            state.PasteEngineClipboard = engine;
            state.RestoreClipboard = true;
            ClipboardAccess.SetSystem(visual);
            ClipboardAccess.SetEngine(visual);
        }

        /// <summary>
        /// Works a paste out in reading order and draws it again, once the game has
        /// inserted the drawn text at the selection. False when the game did not
        /// paste what it was given, and the ordinary re-shaping should be tried.
        /// </summary>
        private static bool TryFixPaste(Rect rect, string original, ref string result, InputState state)
        {
            if (state.PasteText == null) return false;
            if (!ArabicDetector.ContainsArabic(result) && !ArabicDetector.ContainsArabic(original) &&
                !ArabicDetector.ContainsArabic(state.PasteText))
                return false;

            int selectionStart = state.SelectionStart;
            int selectionLength = state.SelectionLength;

            if (!state.HasSelection)
            {
                selectionStart = ArabicText.CommonPrefixLength(original, result);
                int suffix = 0;

                while (suffix < original.Length - selectionStart && suffix < result.Length - selectionStart &&
                       original[original.Length - 1 - suffix] == result[result.Length - 1 - suffix])
                    suffix++;

                selectionLength = original.Length - selectionStart - suffix;
            }

            if (state.PasteVisual != null)
            {
                string expected = original.Remove(selectionStart, selectionLength)
                    .Insert(selectionStart, state.PasteVisual);

                if (result != expected) return false;
            }
            else if (result == original)
            {
                return false;
            }

            string fixedText;
            int caret;
            string logicalText;
            int logicalCaret;

            if (!FieldText.TryPaste(original, selectionStart, selectionLength, state.PasteText,
                    state.MaxLength, out fixedText, out caret, out logicalText, out logicalCaret))
                return false;

            object ed = FindEditor(rect, result);
            result = fixedText;
            WriteEditor(ed, fixedText, caret);
            RememberEdit(fixedText, caret, logicalText, logicalCaret);
            return true;
        }

        private static void HandleWithoutEditor(Event e, string text, char ch, bool typedChar, ref InputState state)
        {
            bool textHasArabic = ArabicDetector.ContainsArabic(text);

            if (!typedChar)
            {
                if (e.keyCode == KeyCode.Backspace && textHasArabic && text.IndexOf('\n') < 0)
                    state.PendingBackspace = true;
                return;
            }

            state.Typed = ch;

            if (ConvertArabicIndicDigits && IsArabicIndicDigit(ch))
            {
                ch = ToAsciiDigit(ch);
                SetCharacter(e, ch);
            }

            bool arabicLetter = ArabicShaper.IsShapeableBase(ch);

            if (!arabicLetter && !textHasArabic)
                return;

            if (arabicLetter) LogFirstArabicKey(ch);

            state.Pending = ch;
            state.Substituted = ch;

            char isolated;
            if (arabicLetter && ArabicShaper.TryGetIsolated(ch, out isolated))
            {
                SetCharacter(e, isolated);
                state.Substituted = isolated;
            }

            state.Inserted = true;
        }

        /// <summary>Fixes the field text after the game has added or removed a character.</summary>
        private static bool TryComplete(string original, string result, InputState state,
            out string completed, out int caret, out string logicalText, out int logicalCaret)
        {
            completed = null;
            caret = 0;
            logicalText = null;
            logicalCaret = -1;

            if (original.IndexOf('\n') >= 0 || result.IndexOf('\n') >= 0) return false;

            bool originalHasArabic = ArabicDetector.ContainsArabic(original);

            if (state.Pending != '\0')
            {
                if (!IsSingleInsertion(original, result, state)) return false;

                string logical;
                if (!originalHasArabic)
                {
                    logical = original;
                }
                else
                {
                    if (!ArabicText.IsOrderConsistent(original)) return false;
                    logical = ArabicText.ToLogical(original);
                }

                string visual;
                int visualCaret;
                if (!ArabicText.TryBuildVisual(logical + state.Pending, out visual, out visualCaret)) return false;
                if (state.MaxLength > 0 && visual.Length > state.MaxLength) return false;

                completed = visual;
                caret = visualCaret;
                logicalText = logical + state.Pending;
                logicalCaret = logical.Length + 1;
                return true;
            }

            if (!originalHasArabic || !IsSingleDeletion(original, result)) return false;
            if (!ArabicText.IsOrderConsistent(original)) return false;

            string all = ArabicText.ToLogical(original);
            if (all.Length == 0) return false;

            string shorter;
            int shorterCaret;
            if (!ArabicText.TryBuildVisual(all.Substring(0, all.Length - 1), out shorter, out shorterCaret)) return false;

            completed = shorter;
            caret = shorterCaret;
            logicalText = all.Substring(0, all.Length - 1);
            logicalCaret = all.Length - 1;
            return true;
        }

        /// <summary>True when exactly one expected character was added.</summary>
        private static bool IsSingleInsertion(string original, string result, InputState state)
        {
            if (result.Length != original.Length + 1) return false;

            for (int k = 0; k <= original.Length; k++)
            {
                char c = result[k];
                if ((c == state.Substituted || c == state.Pending || c == state.Typed) &&
                    string.CompareOrdinal(result, k + 1, original, k, original.Length - k) == 0)
                    return true;

                if (k < original.Length && result[k] != original[k]) break;
            }

            return false;
        }

        /// <summary>True when result is original with exactly one character removed.</summary>
        private static bool IsSingleDeletion(string original, string result)
        {
            if (result.Length != original.Length - 1) return false;

            for (int k = 0; k < original.Length; k++)
            {
                if (string.CompareOrdinal(original, k + 1, result, k, result.Length - k) == 0)
                    return true;

                if (k < result.Length && original[k] != result[k]) break;
            }

            return false;
        }

        private static void HandleTypedChar(Event e, object ed, int caret, int select, bool selection,
            ref string textArg, string text, char ch, int maxLength, Regex validator, ref InputState state)
        {
            if (ConvertArabicIndicDigits && IsArabicIndicDigit(ch))
            {
                ch = ToAsciiDigit(ch);
                SetCharacter(e, ch);
            }

            // Typing right after an edit this patch made, with no selection and
            // the text and drawn cursor unchanged, inserts at the remembered
            // reading-order caret. Guessing from the drawn cursor can put the
            // next letter of a word in the wrong place.
            string inserted;
            int insertedCaret;
            string insertedLogicalText;
            int insertedLogicalCaret;

            if (!selection &&
                text == lastEditText && caret == lastEditCaret && lastEditLogicalCaret >= 0 &&
                CanRender(ed, ch) &&
                FieldText.TryInsertAtLogicalCaret(text, lastEditLogicalText, lastEditLogicalCaret,
                    ch.ToString(), out inserted, out insertedCaret,
                    out insertedLogicalText, out insertedLogicalCaret))
            {
                if ((maxLength > 0 && inserted.Length > maxLength) ||
                    (validator != null && !validator.IsMatch(inserted)))
                {
                    e.Use();
                    state.Handled = true;
                    return;
                }

                Apply(e, ed, ref textArg, inserted, insertedCaret,
                    insertedLogicalText, insertedLogicalCaret, ref state);
                return;
            }

            bool arabicLetter = ArabicShaper.IsShapeableBase(ch);

            if (!arabicLetter && !ArabicDetector.ContainsArabic(text))
                return;

            if (arabicLetter) LogFirstArabicKey(ch);

            bool latinPrefix = arabicLetter &&
                               caret == text.Length &&
                               !ArabicDetector.ContainsArabic(text);

            if (!selection &&
                text.IndexOf('\n') < 0 &&
                (latinPrefix || (ArabicText.IsAtLogicalEnd(text, caret) && !(arabicLetter && caret > 0 && caret < text.Length && ArabicDetector.ContainsArabic(text.Substring(caret, 1))))) &&
                CanRender(ed, ch) &&
                TryAppend(e, ed, ref textArg, text, ch, latinPrefix, maxLength, validator, ref state))
            {
                return;
            }

            // Typing is worked out in reading order, like a paste of one letter.
            // Letting the game insert the isolated form and re-shaping the line
            // garbles an English word or a number the caret stands inside.
            if (CanRender(ed, ch) &&
                TryTypeChar(e, ed, caret, select, ref textArg, text, ch, maxLength, validator, ref state))
            {
                return;
            }

            char isolated;
            if (arabicLetter && ArabicShaper.TryGetIsolated(ch, out isolated))
                SetCharacter(e, isolated);

            state.Inserted = true;
        }

        /// <summary>Types one character at the selection, in reading order.</summary>
        private static bool TryTypeChar(Event e, object ed, int caret, int select, ref string textArg,
            string text, char ch, int maxLength, Regex validator, ref InputState state)
        {
            int start = Math.Max(0, Math.Min(Math.Min(caret, select), text.Length));
            int end = Math.Max(0, Math.Min(Math.Max(caret, select), text.Length));

            if (maxLength > 0 && text.Length - (end - start) >= maxLength)
            {
                e.Use();
                state.Handled = true;
                return true;
            }

            string visual;
            int newCaret;
            string logicalText;
            int logicalCaret;

            if (!FieldText.TryPaste(text, start, end - start, ch.ToString(), maxLength,
                    out visual, out newCaret, out logicalText, out logicalCaret))
                return false;

            if ((maxLength > 0 && visual.Length > maxLength) ||
                (validator != null && !validator.IsMatch(visual)))
            {
                e.Use();
                state.Handled = true;
                return true;
            }

            Apply(e, ed, ref textArg, visual, newCaret, logicalText, logicalCaret, ref state);
            return true;
        }

        /// <summary>Adds one character at the logical end of the text.</summary>
        private static bool TryAppend(Event e, object ed, ref string textArg, string text, char ch,
            bool textIsLogical, int maxLength, Regex validator, ref InputState state)
        {
            string logical;
            if (textIsLogical)
            {
                logical = text;
            }
            else
            {
                if (!ArabicText.IsOrderConsistent(text)) return false;
                logical = ArabicText.ToLogical(text);
            }

            string visual;
            int caret;
            if (!ArabicText.TryBuildVisual(logical + ch, out visual, out caret))
                return false;

            if ((maxLength > 0 && visual.Length > maxLength) ||
                (validator != null && !validator.IsMatch(visual)))
            {
                e.Use();
                state.Handled = true;
                return true;
            }

            Apply(e, ed, ref textArg, visual, caret, logical + ch, logical.Length + 1, ref state);
            return true;
        }

        private static void HandleDelete(Event e, object ed, int caret, bool selection, ref string textArg,
            string text, ref InputState state)
        {
            if (selection) return;

            caret = Math.Max(0, Math.Min(caret, text.Length));
            bool backspace = e.keyCode == KeyCode.Backspace;

            // Backspace right after an edit this patch made, with the text and
            // drawn caret unchanged, deletes the reading-order character before
            // the remembered caret. Guessing from the drawn caret deletes the
            // wrong letter where Arabic meets English or numbers.
            if (backspace && text == lastEditText && caret == lastEditCaret && lastEditLogicalCaret >= 0)
            {
                if (lastEditLogicalCaret == 0)
                {
                    e.Use();
                    state.Handled = true;
                    return;
                }

                string deleted;
                int deletedCaret;
                string deletedLogicalText;
                int deletedLogicalCaret;

                if (FieldText.TryDeleteBeforeLogicalCaret(text, lastEditLogicalText, lastEditLogicalCaret,
                        out deleted, out deletedCaret, out deletedLogicalText, out deletedLogicalCaret))
                {
                    Apply(e, ed, ref textArg, deleted, deletedCaret,
                        deletedLogicalText, deletedLogicalCaret, ref state);
                    return;
                }
            }

            if (text.IndexOf('\n') >= 0 || !ArabicDetector.ContainsArabic(text)) return;

            // The cursor was moved: an English letter or digit left of it is
            // the one Backspace deletes.
            if (backspace && caret > 0 && IsEnglishLetterOrDigit(text[caret - 1]))
            {
                DeleteDrawnChar(e, ed, ref textArg, text, caret - 1, ref state);
                return;
            }

            if (ArabicText.IsAtLogicalEnd(text, caret))
            {
                if (!ArabicText.IsOrderConsistent(text)) return;

                if (!backspace)
                {
                    e.Use();
                    state.Handled = true;
                    return;
                }

                string logical = ArabicText.ToLogical(text);
                if (logical.Length == 0)
                {
                    e.Use();
                    state.Handled = true;
                    return;
                }

                string shorterLogical = logical.Substring(0, logical.Length - 1);
                string shorterVisual;
                int newCaret;

                if (ArabicText.TryBuildVisual(shorterLogical, out shorterVisual, out newCaret))
                    Apply(e, ed, ref textArg, shorterVisual, newCaret,
                        shorterLogical, shorterLogical.Length, ref state);

                return;
            }

            int removeAt = backspace ? caret : caret - 1;
            if (removeAt < 0 || removeAt >= text.Length || !Bidi.IsStrongRtl(text[removeAt])) return;

            DeleteDrawnChar(e, ed, ref textArg, text, removeAt, ref state);
        }

        /// <summary>
        /// Deletes one drawn character and lets the postfix re-shape the join.
        /// The reading-order text and caret after the delete are remembered, so
        /// a following Backspace deletes the right letter.
        /// </summary>
        private static void DeleteDrawnChar(Event e, object ed, ref string textArg, string text,
            int removeAt, ref InputState state)
        {
            int logicalCaret;
            string logicalText = LogicalTextAfterDeletingDrawnChar(text, removeAt, out logicalCaret);
            string shorter = text.Remove(removeAt, 1);

            textArg = shorter;
            WriteEditor(ed, shorter, removeAt);
            e.Use();

            state.HasAnchor = true;
            state.Anchor = removeAt;
            state.PendingLogicalText = logicalText;
            state.PendingLogicalCaret = logicalCaret;

            RememberEdit(shorter, removeAt, logicalText, logicalCaret);
        }

        private static string LogicalTextAfterDeletingDrawnChar(string field, int removeAt,
            out int logicalCaret)
        {
            string logical = FieldText.LogicalText(field);
            logicalCaret = FieldText.LogicalIndexOfDrawnChar(field, removeAt);
            int count = field[removeAt] >= '\uFEF5' && field[removeAt] <= '\uFEFC' ? 2 : 1;
            return logical.Remove(logicalCaret, count);
        }

        private static bool IsEnglishLetterOrDigit(char c)
        {
            return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9');
        }

        /// <summary>Remembers an edit this patch made, for a following Backspace.</summary>
        private static void RememberEdit(string text, int caret, string logicalText, int logicalCaret)
        {
            lastEditText = text;
            lastEditCaret = caret;
            lastEditLogicalText = logicalText;
            lastEditLogicalCaret = logicalCaret;
        }

        private static void Apply(Event e, object ed, ref string textArg, string visual, int caret,
            string logicalText, int logicalCaret, ref InputState state)
        {
            textArg = visual;
            WriteEditor(ed, visual, caret);

            e.Use();

            state.Handled = true;
            state.Changed = true;

            RememberEdit(visual, caret, logicalText, logicalCaret);
        }

        private static void LogFirstArabicKey(char ch)
        {
            if (loggedFirstKey) return;

            loggedFirstKey = true;
            Log.Message("[Arabic Support] Arabic key input detected (U+" + ((int)ch).ToString("X4") + "); text input handling is active.");
        }

        private static bool IsArabicIndicDigit(char c)
        {
            return (c >= (char)0x0660 && c <= (char)0x0669) || (c >= (char)0x06F0 && c <= (char)0x06F9);
        }

        private static char ToAsciiDigit(char c)
        {
            return (char)('0' + (c >= (char)0x06F0 ? c - 0x06F0 : c - 0x0660));
        }

        /// <summary>True when the font can draw the character.</summary>
        private static bool CanRender(object ed, char ch)
        {
            if (ed == null || ch < 128 || ArabicShaper.IsShapeableBase(ch)) return true;

            try
            {
                return EditorAccess.CanRender(ed, ch);
            }
            catch (Exception)
            {
                return true;
            }
        }

        /// <summary>Changes the character of the key event, if the engine allows it.</summary>
        private static void SetCharacter(Event e, char c)
        {
            try
            {
                EventAccess.SetCharacter(e, c);
            }
            catch (Exception)
            {
            }
        }

        /// <summary>The Ctrl, Alt and Command state of the key event.</summary>
        private static void ReadModifiers(Event e, out bool command, out bool control, out bool alt)
        {
            command = false;
            control = false;
            alt = false;

            try
            {
                EventAccess.ReadModifiers(e, out command, out control, out alt);
            }
            catch (Exception)
            {
                command = false;
                control = false;
                alt = false;
            }
        }

        /// <summary>The Shift state and command name of the key event.</summary>
        private static void ReadShiftCommand(Event e, out bool shift, out string commandName)
        {
            shift = false;
            commandName = null;

            try
            {
                EventAccess.ReadShiftCommand(e, out shift, out commandName);
            }
            catch (Exception)
            {
                shift = false;
                commandName = null;
            }
        }

        /// <summary>Tells the game that a field changed.</summary>
        private static void MarkChanged()
        {
            try
            {
                EventAccess.MarkChanged();
            }
            catch (Exception)
            {
            }
        }

        /// <summary>Returns the text editor of the focused field.</summary>
        private static object FindEditor(Rect rect, string text)
        {
            if (editorBroken) return null;

            try
            {
                return EditorAccess.Find(rect, text, editorByGetState);
            }
            catch (MissingMemberException)
            {
                if (!editorByGetState)
                {
                    editorByGetState = true;
                    return FindEditor(rect, text);
                }

                editorBroken = true;
                return null;
            }
            catch (Exception)
            {
                editorBroken = true;
                return null;
            }
        }

        private static bool ReadEditor(object ed, out int caret, out int select, out bool selection)
        {
            caret = 0;
            select = 0;
            selection = false;
            try
            {
                EditorAccess.Read(ed, out caret, out select, out selection);
                return true;
            }
            catch (Exception)
            {
                editorBroken = true;
                return false;
            }
        }

        private static void WriteEditor(object ed, string text, int caret)
        {
            if (ed == null) return;

            try
            {
                EditorAccess.Write(ed, text, caret);
            }
            catch (Exception)
            {
                editorBroken = true;
            }
        }
    }

    /// <summary>Optional members of the key event.</summary>
    internal static class EventAccess
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void SetCharacter(Event e, char c)
        {
            e.character = c;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ReadModifiers(Event e, out bool command, out bool control, out bool alt)
        {
            command = e.command;
            control = e.control;
            alt = e.alt;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ReadShiftCommand(Event e, out bool shift, out string commandName)
        {
            shift = e.shift;
            commandName = e.commandName;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void MarkChanged()
        {
            GUI.changed = true;
        }
    }

    /// <summary>
    /// The two clipboards a paste or copy might use: the Unity one, and the
    /// engine's own (Waylith.Input.Clipboard.Text), reached by reflection so a
    /// game version without it still works.
    /// </summary>
    internal static class ClipboardAccess
    {
        private static PropertyInfo engineText;
        private static bool engineMissing;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string GetSystem()
        {
            try
            {
                return GUIUtility.systemCopyBuffer;
            }
            catch (Exception)
            {
                return null;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void SetSystem(string text)
        {
            try
            {
                GUIUtility.systemCopyBuffer = text;
            }
            catch (Exception)
            {
            }
        }

        public static string GetEngine()
        {
            PropertyInfo property = EngineText();

            if (property == null)
                return null;

            try
            {
                return property.GetValue(null, null) as string;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static void SetEngine(string text)
        {
            PropertyInfo property = EngineText();

            if (property == null)
                return;

            try
            {
                property.SetValue(null, text, null);
            }
            catch (Exception)
            {
            }
        }

        private static PropertyInfo EngineText()
        {
            if (engineText != null || engineMissing)
                return engineText;

            try
            {
                Type type = AccessTools.TypeByName("Waylith.Input.Clipboard");
                engineText = type == null ? null : AccessTools.Property(type, "Text");
            }
            catch (Exception)
            {
                engineText = null;
            }

            if (engineText == null)
                engineMissing = true;

            return engineText;
        }
    }

    /// <summary>The only code that touches Unity's text editor.</summary>
    internal static class EditorAccess
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static object Find(Rect rect, string text, bool create)
        {
            int id = GUIUtility.keyboardControl;
            if (id == 0) return null;

            TextEditor ed = (create ? GetState(id) : QueryState(id)) as TextEditor;
            if (ed == null) return null;
            if (ed.text != text) return null;

            bool samePlace;
            try
            {
                samePlace = PlacementMatches(ed, rect, id);
            }
            catch (Exception)
            {
                samePlace = true;
            }

            return samePlace ? ed : null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static object QueryState(int id)
        {
            return GUIUtility.QueryStateObject(typeof(TextEditor), id);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static object GetState(int id)
        {
            return GUIUtility.GetStateObject(typeof(TextEditor), id);
        }

        /// <summary>True when the editor is in the same place as the field.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool PlacementMatches(TextEditor ed, Rect rect, int id)
        {
            if (ed.controlID != 0 && ed.controlID != id) return false;

            Rect p = ed.position;
            if (p.width > 0f && p.height > 0f)
            {
                Vector2 c = p.center;
                if (c.x < rect.xMin - 1f || c.x > rect.xMax + 1f || c.y < rect.yMin - 1f || c.y > rect.yMax + 1f)
                    return false;
            }

            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Read(object editor, out int caret, out int select, out bool selection)
        {
            TextEditor ed = (TextEditor)editor;
            caret = ed.cursorIndex;
            select = ed.selectIndex;
            selection = ed.hasSelection;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Write(object editor, string text, int caret)
        {
            TextEditor ed = (TextEditor)editor;
            ed.text = text;
            ed.cursorIndex = caret;
            ed.selectIndex = caret;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool CanRender(object editor, char ch)
        {
            TextEditor ed = (TextEditor)editor;
            Font font = ed.style != null ? ed.style.font : null;
            return font == null || font.HasCharacter(ch);
        }
    }

    /// <summary>Applies TextInputCore to Widgets.TextField(Rect, string).</summary>
    [HarmonyPatch]
    public static class Patch_TextField
    {
        private static readonly Type[] Signature = { typeof(Rect), typeof(string) };

        public static MethodBase TargetMethod() => AccessTools.Method(typeof(Widgets), "TextField", Signature);

        public static bool Prepare() =>
            TextInputCore.CanPatch("Widgets.TextField(Rect, string)", TargetMethod(), new[] { "rect", "text" });

        public static void Prefix(Rect rect, ref string text, out TextInputCore.InputState __state)
            => TextInputCore.Prefix(rect, ref text, 0, null, false, out __state);

        public static void Postfix(Rect rect, ref string __result, TextInputCore.InputState __state)
            => TextInputCore.Postfix(rect, ref __result, __state);

        public static void Finalizer(TextInputCore.InputState __state) => TextInputCore.Finalizer(__state);
    }

    /// <summary>Applies TextInputCore to Widgets.TextField(Rect, string, int, Regex).</summary>
    [HarmonyPatch]
    public static class Patch_TextFieldLimited
    {
        private static readonly Type[] Signature = { typeof(Rect), typeof(string), typeof(int), typeof(Regex) };

        public static MethodBase TargetMethod() => AccessTools.Method(typeof(Widgets), "TextField", Signature);

        public static bool Prepare() =>
            TextInputCore.CanPatch("Widgets.TextField(Rect, string, int, Regex)", TargetMethod(),
                new[] { "rect", "text", "maxLength", "inputValidator" });

        public static void Prefix(Rect rect, ref string text, int maxLength, Regex inputValidator,
            out TextInputCore.InputState __state)
            => TextInputCore.Prefix(rect, ref text, maxLength, inputValidator, false, out __state);

        public static void Postfix(Rect rect, ref string __result, TextInputCore.InputState __state)
            => TextInputCore.Postfix(rect, ref __result, __state);

        public static void Finalizer(TextInputCore.InputState __state) => TextInputCore.Finalizer(__state);
    }

    /// <summary>Applies TextInputCore to Widgets.TextArea(Rect, string, bool).</summary>
    [HarmonyPatch]
    public static class Patch_TextArea
    {
        private static readonly Type[] Signature = { typeof(Rect), typeof(string), typeof(bool) };

        public static MethodBase TargetMethod() => AccessTools.Method(typeof(Widgets), "TextArea", Signature);

        public static bool Prepare() =>
            TextInputCore.CanPatch("Widgets.TextArea(Rect, string, bool)", TargetMethod(), new[] { "rect", "text", "readOnly" });

        public static void Prefix(Rect rect, ref string text, bool readOnly, out TextInputCore.InputState __state)
            => TextInputCore.Prefix(rect, ref text, 0, null, readOnly, out __state);

        public static void Postfix(Rect rect, ref string __result, TextInputCore.InputState __state)
            => TextInputCore.Postfix(rect, ref __result, __state);

        public static void Finalizer(TextInputCore.InputState __state) => TextInputCore.Finalizer(__state);
    }
}
#endif
