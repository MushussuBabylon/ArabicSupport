using System;
using System.Reflection;
using UnityEngine;

namespace ArabicSupport.Patches
{
    /// <summary>
    /// What the widget around a label knows about the space the label really has.
    ///
    /// A label is handed a rectangle, and the game lays that rectangle out for
    /// left-to-right text. Two habits break as soon as the text is put against the
    /// RIGHT edge of it (Patch_LabelAlignment):
    ///
    ///  * Reserved room. A radio button is drawn over the right end of the very
    ///    rectangle its label gets (the label is on the left, the box 24 pixels wide
    ///    at the right edge). Right-aligned text then runs underneath the box and its
    ///    first letters are hidden. A check box already leaves room for its box in the
    ///    label's rectangle, so the label is only kept clear of the box (a limit, not
    ///    a deduction: taking the room off twice squeezed check box labels into a
    ///    rectangle too narrow for them, and the longer ones wrapped and were cut off).
    ///
    ///  * A margin on the wrong side. A tab or architect button moves its label to
    ///    the right by a left margin but keeps the full width, so the label's
    ///    rectangle sticks out of the button by the margin. Left-aligned text never
    ///    reaches the overflow; right-aligned text ends in it and is cut off by the
    ///    neighbouring button or the window edge.
    ///
    ///  * A rectangle that is not a real limit. A label of one line is often given a
    ///    rectangle much wider than its text (it covers a caption and the box beside
    ///    it, or a whole tile), and the game relies on left-aligned text only filling
    ///    the first part of it. Right-aligned text moves to the far end of that
    ///    rectangle, under the neighbouring widget or out of the tile. A paragraph is
    ///    different: it fills its rectangle, so aligning it is safe. <see cref="ShouldRightAlign"/>
    ///    makes that decision; a rectangle of <see cref="UnboundedWidth"/> or more is the
    ///    game's way of saying "no limit" and its text would end up far off screen.
    ///
    ///  * A label that is higher than its box. Text that needs more lines than its
    ///    rectangle has (a long Arabic label wrapped into two lines in a box one line
    ///    high) is centred on the rectangle and runs over its top and bottom. At the top
    ///    of a window or a tab the upper line is then cut off by the edge.
    ///    LabelRoom lets a wrapped label grow by the missing line, and
    ///    <see cref="KeepInsideClipVertically"/> pushes the result back inside the visible area.
    ///
    ///  * Labels that belong to the two ends. A slider or a range draws a label at its
    ///    left end and another at its right end, both anchored to the top. Flip both and
    ///    they land on the same side and are drawn on top of each other. They describe
    ///    the two ends of a control that is not mirrored, so they must stay where they are.
    ///
    ///  * A rectangle that sticks out of the visible area. A label inside a scroll view or
    ///    a window group is cut off at the edge of that group; right-aligned text whose
    ///    rectangle reaches past it loses its first letters. <see cref="KeepInsideClip"/>
    ///    pulls the right edge back to the edge of what is visible.
    ///
    /// The widget patches (Patch_WidgetLabelFrames) announce the widget before it
    /// draws its label, Patch_LabelAlignment asks <see cref="Fit"/> for the
    /// rectangle to use once it has decided to right-align, and the widget patch
    /// clears the announcement when the widget is done. One announcement serves one
    /// label, and only a label that was really right-aligned asks for it, so text
    /// in any other direction is never moved.
    ///
    /// MAIN THREAD ONLY, like the drawing code that calls it.
    /// </summary>
    internal static class LabelLayout
    {
        private enum Frame
        {
            None,

            /// <summary>The widget draws something over the right end of the label's rectangle.</summary>
            Reserve,

            /// <summary>The label's rectangle was moved by a margin inside the widget's rectangle.</summary>
            Mirror,

            /// <summary>The widget's labels sit at the two ends of a control and keep their anchors.</summary>
            KeepAnchors,
        }

        // A label narrower than this after fitting is left as the game gave it.
        private const float MinWidth = 8f;

        /// <summary>
        /// A rectangle this wide or wider is the game's "no limit": right-aligned text would land
        /// thousands of pixels away and vanish, so such a label is never right-aligned.
        /// </summary>
        public const float UnboundedWidth = 5000f;

        /// <summary>
        /// True while a widget whose label room is handled here (radio buttons, check boxes,
        /// subtle buttons) is drawing: its labels are right-aligned even when they are one line.
        /// </summary>
        public static bool IsHandledWidget
        {
            get { return frame == Frame.Reserve || frame == Frame.Mirror; }
        }

        /// <summary>
        /// The number of lines in text that has been wrapped (a newline ends a line; one at the
        /// very end starts none).
        /// </summary>
        public static int CountLines(string text)
        {
            if (string.IsNullOrEmpty(text))
                return 0;

            int lines = 1;
            int last = text.Length - 1;

            for (int i = 0; i < last; i++)
            {
                if (text[i] == '\n')
                    lines++;
            }

            return lines;
        }

        /// <summary>
        /// Whether a right-to-left label is put against the right edge of its rectangle.
        ///
        /// A paragraph (more than one line) is right-aligned when <paramref name="paragraphs"/>
        /// is on. A label of one line stays where the game put it, except inside a widget whose
        /// geometry is handled here (radio buttons, check boxes, subtle buttons), where it is
        /// right-aligned as well. A rectangle with no real limit is never used.
        /// </summary>
        public static bool ShouldRightAlign(int lineCount, float rectWidth, bool paragraphs)
        {
            if (!paragraphs)
                return false;

            if (rectWidth >= UnboundedWidth)
                return false;

            return IsHandledWidget || lineCount > 1;
        }

        private static Frame frame;
        private static float reserved;
        private static Rect widget;

        /// <summary>
        /// The widget occupies <paramref name="widgetRect"/> and draws a box at its right end: a label
        /// is kept <paramref name="pixels"/> clear of the widget's right edge (the box plus some air).
        /// </summary>
        public static void BeginReserve(Rect widgetRect, float pixels)
        {
            frame = Frame.Reserve;
            widget = widgetRect;
            reserved = pixels;
        }

        /// <summary>The widget occupies <paramref name="widgetRect"/> and offsets its label inside it.</summary>
        public static void BeginMirror(Rect widgetRect)
        {
            frame = Frame.Mirror;
            widget = widgetRect;
        }

        /// <summary>The widget's labels belong to the two ends of a control: they are not flipped.</summary>
        public static void BeginKeepAnchors()
        {
            frame = Frame.KeepAnchors;
        }

        public static void End()
        {
            frame = Frame.None;
        }

        /// <summary>True while a widget that wants its labels left where they are is drawing.</summary>
        public static bool KeepsAnchors
        {
            get { return frame == Frame.KeepAnchors; }
        }

        /// <summary>
        /// The rectangle a right-aligned label should use instead of
        /// <paramref name="label"/>. Returns the same rectangle when no widget announced
        /// itself or when fitting would leave no room. Consumes the announcement.
        /// </summary>
        public static Rect Fit(Rect label)
        {
            Frame current = frame;
            if (current == Frame.None)
                return label;

            float xMax;

            switch (current)
            {
                case Frame.KeepAnchors:
                    return label;

                case Frame.Reserve:
                    // The label of some other widget (drawn while this one is open) is left alone.
                    if (!label.Overlaps(widget))
                        return label;

                    frame = Frame.None;

                    // A limit, not a deduction: where the widget already left room for its box
                    // the label is only pulled back the few pixels of air.
                    xMax = Mathf.Min(label.xMax, widget.xMax - reserved);
                    break;

                case Frame.Mirror:
                    // The label of some other widget (drawn while this one is open) is left alone.
                    if (!label.Overlaps(widget))
                        return label;

                    frame = Frame.None;

                    // The game left a margin on the left; a right-to-left layout leaves the
                    // same margin on the right. The text never starts outside the widget.
                    float margin = Mathf.Max(0f, label.xMin - widget.xMin);
                    xMax = Mathf.Min(label.xMax, widget.xMax - margin);
                    break;

                default:
                    return label;
            }

            if (xMax - label.xMin < MinWidth)
                return label;

            return Rect.MinMaxRect(label.xMin, label.yMin, xMax, label.yMax);
        }

        // ------------------------------------------------------------------
        //  Staying inside the visible area
        // ------------------------------------------------------------------

        // Room left between the end of the text and the cut.
        private const float ClipGap = 2f;

        // More than this past the edge is not a label that sticks out a little, it is something else.
        private const float MaxOverflow = 400f;

        private static Func<Rect> visibleRect;
        private static bool visibleRectLooked;

        /// <summary>
        /// Pulls the right edge of a right-aligned label back to the right edge of the area
        /// that is currently visible (a scroll view, a window's group). The visible area
        /// comes from Unity's clipping stack; if this version of Unity does not have it, the
        /// label is returned as it is.
        /// </summary>
        public static Rect KeepInsideClip(Rect label)
        {
            Func<Rect> getter = VisibleRectGetter();
            if (getter == null)
                return label;

            try
            {
                return KeepInsideClip(label, getter());
            }
            catch (Exception)
            {
                // Outside a GUI event, or an engine that disagrees: stop asking.
                visibleRect = null;
                return label;
            }
        }

        /// <summary>The geometry of <see cref="KeepInsideClip(Rect)"/>, for a known visible area.</summary>
        public static Rect KeepInsideClip(Rect label, Rect visible)
        {
            if (visible.width <= 0f || visible.height <= 0f)
                return label;

            // Not the rows that are scrolled out of sight: nothing is drawn there anyway.
            if (label.yMax <= visible.yMin || label.yMin >= visible.yMax)
                return label;

            float overflow = label.xMax - visible.xMax;
            if (overflow <= 0.5f || overflow > MaxOverflow)
                return label;

            float xMax = visible.xMax - ClipGap;
            if (xMax - label.xMin < MinWidth)
                return label;

            return Rect.MinMaxRect(label.xMin, label.yMin, xMax, label.yMax);
        }

        // The most a label is moved to bring it back into view: about a line and a half.
        private const float MaxVerticalShift = 36f;

        /// <summary>
        /// Moves a label down (or up) when its rectangle sticks out of the top (or bottom) of the
        /// visible area by a little, so the text is not cut off by the edge. A label that is mostly
        /// outside (a row scrolled out of sight) is left alone.
        /// </summary>
        public static Rect KeepInsideClipVertically(Rect label)
        {
            Func<Rect> getter = VisibleRectGetter();
            if (getter == null)
                return label;

            try
            {
                return KeepInsideClipVertically(label, getter());
            }
            catch (Exception)
            {
                visibleRect = null;
                return label;
            }
        }

        /// <summary>The geometry of <see cref="KeepInsideClipVertically(Rect)"/>, for a known visible area.</summary>
        public static Rect KeepInsideClipVertically(Rect label, Rect visible)
        {
            if (visible.width <= 0f || visible.height <= 0f || label.height > visible.height)
                return label;

            // Mostly outside: nothing worth rescuing, and moving it would drag a scrolled row into view.
            float centre = label.yMin + label.height * 0.5f;
            if (centre <= visible.yMin || centre >= visible.yMax)
                return label;

            float shift = 0f;
            if (label.yMin < visible.yMin)
                shift = visible.yMin - label.yMin;
            else if (label.yMax > visible.yMax)
                shift = visible.yMax - label.yMax;

            if (shift == 0f || Mathf.Abs(shift) > MaxVerticalShift)
                return label;

            return new Rect(label.x, label.y + shift, label.width, label.height);
        }

        private static Func<Rect> VisibleRectGetter()
        {
            if (visibleRectLooked)
                return visibleRect;

            visibleRectLooked = true;

            try
            {
                Type clip = typeof(GUI).Assembly.GetType("UnityEngine.GUIClip");
                PropertyInfo property = clip == null ? null : clip.GetProperty("visibleRect",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                MethodInfo getter = property == null ? null : property.GetGetMethod(true);

                if (getter != null && getter.ReturnType == typeof(Rect) && getter.GetParameters().Length == 0)
                    visibleRect = (Func<Rect>)Delegate.CreateDelegate(typeof(Func<Rect>), getter);
            }
            catch (Exception)
            {
                visibleRect = null;
            }

            return visibleRect;
        }
    }
}
