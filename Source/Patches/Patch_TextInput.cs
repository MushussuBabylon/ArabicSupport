#if !V1_7 && !TEXT_ONLY
namespace ArabicSupport.Patches
{
    using System;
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

        /// <summary>Per-call state handed from the prefix to the postfix.</summary>
        public struct InputState
        {
            public bool Outer;          // this call is the outermost patched call
            public string Original;     // text as the caller passed it in (set on key events only)
            public bool Handled;        // this patch produced the final text itself
            public bool Changed;        // ... and it differs from Original
            public bool HasAnchor;      // the visual index of the edit is known
            public int Anchor;
            public bool Inserted;       // a character was inserted by Unity
            public int MaxLength;       // limit of the field (0 = none)
            public string Raw;          // the text as the caller passed it in, when it was converted for display
            public string Converted;    // ... and what the field was given instead
            public string ClipboardBefore;  // the clipboard as the prefix found it
            public bool HasClipboardBefore;
            public bool Paste;          // this call is a paste
            public string PasteText;    // the normal text being pasted
            public string PasteVisual;  // ... and the drawn text the game was given instead
            public string PasteClipboard;   // the clipboard to put back after the paste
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
        private static bool conversionFailed;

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

            Event e = Event.current;
            if (e == null || (e.type != EventType.KeyDown && e.type != EventType.ExecuteCommand)) return;

            ArabicSupportSettings settings = ArabicSupportMod.Settings;
            if (settings != null && !settings.textInputFix) return;

            try
            {
                PrefixImpl(e, rect, ref text, maxLength, validator, readOnly, ref state);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[Arabic Support] Text input (prefix) failed: {ex}", 102783470);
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
                Log.ErrorOnce($"[Arabic Support] Converting text for a text field failed: {ex}", 102783476);
            }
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
                    Log.ErrorOnce($"[Arabic Support] Text input (clipboard) failed: {ex}", 102783478);
                }
            }

            if (state.Outer && state.Raw != null && string.Equals(result, state.Converted, StringComparison.Ordinal))
                result = state.Raw;

            if (!state.Outer || state.Original == null) return;

            try
            {
                PostfixImpl(rect, ref result, state);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[Arabic Support] Text input (postfix) failed: {ex}", 102783474);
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
        /// </summary>
        private static void ConvertCopiedClipboard(InputState state)
        {
            if (state.Paste || !state.HasClipboardBefore) return;

            string clipboard = GUIUtility.systemCopyBuffer;

            if (clipboard != null && clipboard != state.ClipboardBefore && FieldText.HasJoinedArabic(clipboard))
                GUIUtility.systemCopyBuffer = FieldText.ToClipboardText(clipboard);
        }

        /// <summary>Puts back the clipboard that was swapped for drawn text for a paste.</summary>
        private static void RestorePasteClipboard(InputState state)
        {
            if (state.RestoreClipboard)
                GUIUtility.systemCopyBuffer = state.PasteClipboard;
        }

        private static void PostfixImpl(Rect rect, ref string result, InputState state)
        {
            if (state.Handled)
            {
                if (state.Changed) GUI.changed = true;
                return;
            }

            string original = state.Original;

            if (result == null) return;

            if (state.Paste && TryFixPaste(rect, original, ref result, state))
                return;

            if (result == original || result.Length == 0) return;
            if (!ArabicDetector.ContainsArabic(result) && !ArabicDetector.ContainsArabic(original)) return;

            TextEditor ed = FindEditor(rect, result);

            int anchor;
            if (state.HasAnchor) anchor = state.Anchor;
            else if (ed != null && result.Length == original.Length + 1) anchor = ed.cursorIndex - 1;
            else anchor = ArabicText.CommonPrefixLength(original, result);

            // A paste is re-shaped with inserted = false, or the caret lands inside
            // a pasted number.
            bool inserted = !state.Paste && (state.Inserted || result.Length > original.Length);

            if (!ArabicText.TryRenormalize(original, result, anchor, inserted, out string fixedText, out int caret))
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

            if (ed != null)
            {
                ed.text = fixedText;
                ed.cursorIndex = caret;
                ed.selectIndex = caret;
            }

            if (state.PendingLogicalCaret >= 0)
                RememberEdit(fixedText, caret, state.PendingLogicalText, state.PendingLogicalCaret);
        }

        private static void PrefixImpl(Event e, Rect rect, ref string text, int maxLength, Regex validator,
            bool readOnly, ref InputState state)
        {
            string current = text ?? string.Empty;

            state.Original = current;
            state.MaxLength = maxLength;

            ClipboardAction action = ClipboardActionOf(e);

            if (action != ClipboardAction.None)
            {
                state.ClipboardBefore = GUIUtility.systemCopyBuffer;
                state.HasClipboardBefore = true;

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

            char ch = e.character;
            bool typedChar = ch >= ' ' && ch != '\u007F' && !e.command && !(e.control && !e.alt);
            bool deleteKey = !typedChar &&
                             (e.keyCode == KeyCode.Backspace || e.keyCode == KeyCode.Delete) &&
                             !e.control && !e.alt && !e.command;

            if (!typedChar && !deleteKey) return;

            TextEditor ed = FindEditor(rect, current);

            if (typedChar)
            {
                HandleTypedChar(e, ed, ref text, current, ch, maxLength, validator, ref state);
                return;
            }

            HandleDelete(e, ed, ref text, current, ref state);
        }

        /// <summary>The copy, cut or paste a key or command event asks for, if any.</summary>
        private static ClipboardAction ClipboardActionOf(Event e)
        {
            if (e.type == EventType.ExecuteCommand)
            {
                if (e.commandName == "Copy") return ClipboardAction.Copy;
                if (e.commandName == "Cut") return ClipboardAction.Cut;
                if (e.commandName == "Paste") return ClipboardAction.Paste;
                return ClipboardAction.None;
            }

            if (e.type != EventType.KeyDown) return ClipboardAction.None;

            bool shortcut = (e.control || e.command) && !e.alt;

            if (shortcut && e.keyCode == KeyCode.C) return ClipboardAction.Copy;
            if (shortcut && e.keyCode == KeyCode.X) return ClipboardAction.Cut;
            if (shortcut && e.keyCode == KeyCode.V) return ClipboardAction.Paste;
            if (e.control && !e.alt && e.keyCode == KeyCode.Insert) return ClipboardAction.Copy;
            if (e.shift && e.keyCode == KeyCode.Insert) return ClipboardAction.Paste;
            if (e.shift && e.keyCode == KeyCode.Delete) return ClipboardAction.Cut;

            return ClipboardAction.None;
        }

        /// <summary>Remembers the selection of the focused field, when it can be found.</summary>
        private static void RememberSelection(Rect rect, string current, ref InputState state)
        {
            TextEditor ed = FindEditor(rect, current);

            if (ed == null) return;

            int start = Math.Min(ed.cursorIndex, ed.selectIndex);
            int end = Math.Max(ed.cursorIndex, ed.selectIndex);
            state.SelectionStart = Math.Max(0, Math.Min(start, current.Length));
            state.SelectionLength = Math.Max(0, Math.Min(end, current.Length) - state.SelectionStart);
            state.HasSelection = true;
        }

        /// <summary>
        /// Pastes at the remembered reading-order caret when there is no
        /// selection and the text and drawn cursor are unchanged since the
        /// last edit this patch made. The normal clipboard text is inserted
        /// into the remembered reading-order text and the event is used, so
        /// the game does not paste as well and the clipboard is never swapped.
        /// False when today's paste path should be used instead.
        /// </summary>
        private static bool TryRememberedPaste(Event e, Rect rect, ref string textArg, string current,
            string clipboard, int maxLength, Regex validator, ref InputState state)
        {
            if (!state.HasSelection || state.SelectionLength != 0 ||
                current != lastEditText || state.SelectionStart != lastEditCaret ||
                lastEditLogicalCaret < 0)
                return false;

            TextEditor ed = FindEditor(rect, current);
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

            if (normal.Length == 0)
            {
                e.Use();
                state.Handled = true;
                return true;
            }

            if (!FieldText.TryInsertAtLogicalCaret(current, lastEditLogicalText, lastEditLogicalCaret,
                    normal, out string inserted, out int insertedCaret,
                    out string insertedLogicalText, out int insertedLogicalCaret))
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
        /// The original clipboard is put back in the postfix and the finalizer.
        /// </summary>
        private static void PreparePaste(Event e, Rect rect, ref string textArg, string current,
            int maxLength, Regex validator, ref InputState state)
        {
            state.Paste = true;
            RememberSelection(rect, current, ref state);
            state.HasAnchor = true;
            state.Anchor = state.HasSelection ? state.SelectionStart : current.Length;

            string clipboard = GUIUtility.systemCopyBuffer;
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
            state.PasteClipboard = clipboard;
            state.RestoreClipboard = true;
            GUIUtility.systemCopyBuffer = visual;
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

            if (!FieldText.TryPaste(original, selectionStart, selectionLength, state.PasteText,
                    state.MaxLength, out string fixedText, out int caret,
                    out string logicalText, out int logicalCaret))
                return false;

            TextEditor ed = FindEditor(rect, result);
            result = fixedText;

            if (ed != null)
            {
                ed.text = fixedText;
                ed.cursorIndex = caret;
                ed.selectIndex = caret;
            }

            RememberEdit(fixedText, caret, logicalText, logicalCaret);
            return true;
        }

        private static void HandleTypedChar(Event e, TextEditor ed, ref string textArg, string text, char ch,
            int maxLength, Regex validator, ref InputState state)
        {
            if (ConvertArabicIndicDigits && IsArabicIndicDigit(ch))
            {
                ch = ToAsciiDigit(ch);
                e.character = ch;
            }

            // Typing right after an edit this patch made, with no selection and
            // the text and drawn cursor unchanged, inserts at the remembered
            // reading-order caret. Guessing from the drawn cursor can put the
            // next letter of a word in the wrong place.
            if (ed != null && !ed.hasSelection &&
                text == lastEditText && ed.cursorIndex == lastEditCaret && lastEditLogicalCaret >= 0 &&
                CanRender(ed, ch) &&
                FieldText.TryInsertAtLogicalCaret(text, lastEditLogicalText, lastEditLogicalCaret,
                    ch.ToString(), out string inserted, out int insertedCaret,
                    out string insertedLogicalText, out int insertedLogicalCaret))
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

            if (arabicLetter && !loggedFirstKey)
            {
                loggedFirstKey = true;
                Log.Message($"[Arabic Support] Arabic key input detected (U+{(int)ch:X4}); text input handling is active.");
            }

            bool latinPrefix = arabicLetter && ed != null &&
                               ed.cursorIndex == text.Length &&
                               !ArabicDetector.ContainsArabic(text);

            if (ed != null &&
                !ed.hasSelection &&
                text.IndexOf('\n') < 0 &&
                (latinPrefix || (ArabicText.IsAtLogicalEnd(text, ed.cursorIndex) && !(arabicLetter && ed.cursorIndex > 0 && ed.cursorIndex < text.Length && ArabicDetector.ContainsArabic(text.Substring(ed.cursorIndex, 1))))) &&
                CanRender(ed, ch) &&
                TryAppend(e, ed, ref textArg, text, ch, latinPrefix, maxLength, validator, ref state))
            {
                return;
            }

            // Typing is worked out in reading order, like a paste of one letter.
            // Letting the game insert the isolated form and re-shaping the line
            // garbles an English word or a number the caret stands inside.
            if (ed != null && CanRender(ed, ch) &&
                TryTypeChar(e, ed, ref textArg, text, ch, maxLength, validator, ref state))
            {
                return;
            }

            if (arabicLetter && ArabicShaper.TryGetIsolated(ch, out char isolated))
                e.character = isolated;

            state.Inserted = true;
        }

        /// <summary>Types one character at the selection, in reading order.</summary>
        private static bool TryTypeChar(Event e, TextEditor ed, ref string textArg, string text, char ch,
            int maxLength, Regex validator, ref InputState state)
        {
            int start = Math.Max(0, Math.Min(Math.Min(ed.cursorIndex, ed.selectIndex), text.Length));
            int end = Math.Max(0, Math.Min(Math.Max(ed.cursorIndex, ed.selectIndex), text.Length));

            if (maxLength > 0 && text.Length - (end - start) >= maxLength)
            {
                e.Use();
                state.Handled = true;
                return true;
            }

            if (!FieldText.TryPaste(text, start, end - start, ch.ToString(), maxLength,
                    out string visual, out int caret, out string logicalText, out int logicalCaret))
                return false;

            if ((maxLength > 0 && visual.Length > maxLength) ||
                (validator != null && !validator.IsMatch(visual)))
            {
                e.Use();
                state.Handled = true;
                return true;
            }

            Apply(e, ed, ref textArg, visual, caret, logicalText, logicalCaret, ref state);
            return true;
        }

        /// <summary>Adds one character at the logical end of the text.</summary>
        private static bool TryAppend(Event e, TextEditor ed, ref string textArg, string text, char ch,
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

            if (!ArabicText.TryBuildVisual(logical + ch, out string visual, out int caret))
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

        private static void HandleDelete(Event e, TextEditor ed, ref string textArg, string text,
            ref InputState state)
        {
            if (ed == null || ed.hasSelection) return;

            int caret = Math.Max(0, Math.Min(ed.cursorIndex, text.Length));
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

                if (FieldText.TryDeleteBeforeLogicalCaret(text, lastEditLogicalText, lastEditLogicalCaret,
                        out string deleted, out int deletedCaret,
                        out string deletedLogicalText, out int deletedLogicalCaret))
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

                if (ArabicText.TryBuildVisual(shorterLogical, out string shorterVisual, out int newCaret))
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
        private static void DeleteDrawnChar(Event e, TextEditor ed, ref string textArg, string text,
            int removeAt, ref InputState state)
        {
            string logicalText = LogicalTextAfterDeletingDrawnChar(text, removeAt, out int logicalCaret);
            string shorter = text.Remove(removeAt, 1);

            textArg = shorter;
            ed.text = shorter;
            ed.cursorIndex = removeAt;
            ed.selectIndex = removeAt;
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

        private static void Apply(Event e, TextEditor ed, ref string textArg, string visual, int caret,
            string logicalText, int logicalCaret, ref InputState state)
        {
            textArg = visual;

            ed.text = visual;
            ed.cursorIndex = caret;
            ed.selectIndex = caret;

            e.Use();

            state.Handled = true;
            state.Changed = true;

            RememberEdit(visual, caret, logicalText, logicalCaret);
        }

        private static bool IsArabicIndicDigit(char c)
        {
            return (c >= '\u0660' && c <= '\u0669') || (c >= '\u06F0' && c <= '\u06F9');
        }

        private static char ToAsciiDigit(char c)
        {
            return (char)('0' + (c >= '\u06F0' ? c - '\u06F0' : c - '\u0660'));
        }

        /// <summary>True when the font can draw the character.</summary>
        private static bool CanRender(TextEditor ed, char ch)
        {
            if (ch < 128 || ArabicShaper.IsShapeableBase(ch)) return true;

            Font font = ed.style != null ? ed.style.font : null;
            return font == null || font.HasCharacter(ch);
        }

        /// <summary>Returns the text editor of the focused field.</summary>
        private static TextEditor FindEditor(Rect rect, string text)
        {
            int id = GUIUtility.keyboardControl;
            if (id == 0) return null;

            if (!(GUIUtility.QueryStateObject(typeof(TextEditor), id) is TextEditor ed)) return null;
            if (ed.text != text) return null;
            if (ed.controlID != 0 && ed.controlID != id) return null;

            Rect p = ed.position;
            if (p.width > 0f && p.height > 0f)
            {
                Vector2 c = p.center;
                if (c.x < rect.xMin - 1f || c.x > rect.xMax + 1f || c.y < rect.yMin - 1f || c.y > rect.yMax + 1f)
                    return null;
            }

            return ed;
        }
    }

    /// <summary>Applies TextInputCore to Widgets.TextField(Rect, string).</summary>
    [HarmonyPatch(typeof(Widgets), nameof(Widgets.TextField), new[] { typeof(Rect), typeof(string) })]
    public static class Patch_TextField
    {
        public static void Prefix(Rect rect, ref string text, out TextInputCore.InputState __state)
            => TextInputCore.Prefix(rect, ref text, 0, null, false, out __state);

        public static void Postfix(Rect rect, ref string __result, TextInputCore.InputState __state)
            => TextInputCore.Postfix(rect, ref __result, __state);

        public static void Finalizer(TextInputCore.InputState __state) => TextInputCore.Finalizer(__state);
    }

    /// <summary>Applies TextInputCore to Widgets.TextField(Rect, string, int, Regex).</summary>
    [HarmonyPatch(typeof(Widgets), nameof(Widgets.TextField), new[] { typeof(Rect), typeof(string), typeof(int), typeof(Regex) })]
    public static class Patch_TextFieldLimited
    {
        public static void Prefix(Rect rect, ref string text, int maxLength, Regex inputValidator,
            out TextInputCore.InputState __state)
            => TextInputCore.Prefix(rect, ref text, maxLength, inputValidator, false, out __state);

        public static void Postfix(Rect rect, ref string __result, TextInputCore.InputState __state)
            => TextInputCore.Postfix(rect, ref __result, __state);

        public static void Finalizer(TextInputCore.InputState __state) => TextInputCore.Finalizer(__state);
    }

    /// <summary>Applies TextInputCore to Widgets.TextArea(Rect, string, bool).</summary>
    [HarmonyPatch(typeof(Widgets), nameof(Widgets.TextArea), new[] { typeof(Rect), typeof(string), typeof(bool) })]
    public static class Patch_TextArea
    {
        public static void Prefix(Rect rect, ref string text, bool readOnly, out TextInputCore.InputState __state)
            => TextInputCore.Prefix(rect, ref text, 0, null, readOnly, out __state);

        public static void Postfix(Rect rect, ref string __result, TextInputCore.InputState __state)
            => TextInputCore.Postfix(rect, ref __result, __state);

        public static void Finalizer(TextInputCore.InputState __state) => TextInputCore.Finalizer(__state);
    }
}
#endif
