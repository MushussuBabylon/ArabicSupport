using System;
using System.Reflection;
using UnityEngine;

namespace ArabicSupport.Patches
{
    /// <summary>
    /// Describes the space a label really has, for right-aligned text (see
    /// Patch_LabelAlignment). The game lays out each label rectangle for left-to-right
    /// text, and six cases break once the text is placed against the right edge:
    ///
    ///  * Reserved room. A radio button draws its 24 px box over the right end of its
    ///    label's rectangle, so right-aligned text would run underneath the box. A check
    ///    box already leaves room for its box, so its label is only kept clear of the box
    ///    (a limit, not a deduction; subtracting twice squeezes longer labels into a
    ///    rectangle that is too narrow, so they wrap and get cut off).
    ///
    ///  * Margin on the wrong side. A tab or architect button indents its label by a left
    ///    margin but keeps the full width, so the label's rectangle extends past the
    ///    button by that margin. Left-aligned text never reaches the overflow;
    ///    right-aligned text ends in it and is clipped by the neighbouring button or the
    ///    window edge.
    ///
    ///  * A rectangle that is not a real limit. A one-line label is often given a
    ///    rectangle much wider than its text (it may cover a caption and the box beside
    ///    it, or a whole tile), and the game relies on left-aligned text filling only the
    ///    first part. Right-aligned text would land at the far end, under a neighbouring
    ///    widget or outside the tile. A paragraph fills its rectangle, so aligning it is
    ///    safe. <see cref="ShouldRightAlign"/> makes this decision. A rectangle of
    ///    <see cref="UnboundedWidth"/> or more is the game's way of saying "no limit".
    ///
    ///  * A label taller than its box. Text that needs more lines than its rectangle has
    ///    is centred on the rectangle and overflows at the top and bottom, and at the top
    ///    of a window the upper line is clipped. LabelRoom lets a wrapped label grow by
    ///    the missing line, and <see cref="KeepInsideClipVertically"/> moves the result
    ///    back into the visible area.
    ///
    ///  * Labels at the two ends of a control. A slider or range draws one label at each
    ///    end, both anchored to the top. Flipping both would draw them on top of each
    ///    other, and they describe the ends of a control that is not mirrored, so they
    ///    keep their anchors.
    ///
    ///  * A rectangle that extends past the visible area. A label inside a scroll view or
    ///    window group is clipped at the edge of that group, so right-aligned text loses
    ///    its first letters. <see cref="KeepInsideClip"/> pulls the right edge back to
    ///    the edge of the visible area.
    ///
    /// Flow: Patch_WidgetLabelFrames announces the widget before it draws its label;
    /// Patch_LabelAlignment calls <see cref="Fit"/> for the rectangle to use once it has
    /// decided to right-align; the widget patch clears the announcement when the widget
    /// is done. One announcement serves one label, and only labels that were actually
    /// right-aligned ask for it, so text in other directions is never moved.
    ///
    /// Main thread only, like the drawing code that calls it.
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
        /// A rectangle this wide or wider is the game's "no limit". Right-aligned text would land
        /// thousands of pixels away and vanish, so such a label is never right-aligned.
        /// </summary>
        public const float UnboundedWidth = 5000f;

        /// <summary>
        /// True while a widget whose label room is handled here (radio buttons, check boxes,
        /// subtle buttons) is drawing. Its labels are right-aligned even when they are one line.
        /// </summary>
        public static bool IsHandledWidget
        {
            get { return frame == Frame.Reserve || frame == Frame.Mirror; }
        }

        /// <summary>
        /// The number of lines in wrapped text. A newline ends a line; a newline at the very end
        /// does not start a new one.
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
        /// is on. A one-line label stays where the game put it, except inside a widget whose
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
        /// The widget occupies <paramref name="widgetRect"/> and draws a box at its right end. A label
        /// is kept <paramref name="pixels"/> clear of the widget's right edge (the box plus a gap).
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

        /// <summary>The widget's labels belong to the two ends of a control and are not flipped.</summary>
        public static void BeginKeepAnchors()
        {
            frame = Frame.KeepAnchors;
        }

        /// <summary>Ends the current widget's announcement.</summary>
        public static void End()
        {
            frame = Frame.None;
        }

        /// <summary>True while a widget whose labels must keep their anchors is drawing.</summary>
        public static bool KeepsAnchors
        {
            get { return frame == Frame.KeepAnchors; }
        }

        /// <summary>
        /// The rectangle a right-aligned label should use instead of <paramref name="label"/>.
        /// Returns the same rectangle when no widget announced itself or when fitting would
        /// leave no room. Consumes the announcement.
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
                    // A label of some other widget (drawn while this one is open) is left alone.
                    if (!label.Overlaps(widget))
                        return label;

                    frame = Frame.None;

                    // A limit, not a deduction: where the widget already left room for its box,
                    // the label is pulled back only by the gap.
                    xMax = Mathf.Min(label.xMax, widget.xMax - reserved);
                    break;

                case Frame.Mirror:
                    // A label of some other widget (drawn while this one is open) is left alone.
                    if (!label.Overlaps(widget))
                        return label;

                    frame = Frame.None;

                    // The game leaves a margin on the left; a right-to-left layout leaves the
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

        // ---- Staying inside the visible area ----

        // Gap left between the end of the text and the clipping edge.
        private const float ClipGap = 2f;

        // A rectangle extending further than this past the edge is not a slightly oversized label; leave it alone.
        private const float MaxOverflow = 400f;

        private static Func<Rect> visibleRect;
        private static bool visibleRectLooked;

        /// <summary>
        /// Pulls the right edge of a right-aligned label back to the right edge of the currently
        /// visible area (a scroll view or window group). The visible area comes from Unity's
        /// clipping stack; if this Unity version does not expose it, the label is returned unchanged.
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
                // Called outside a GUI event, or the engine behaves differently: stop querying.
                visibleRect = null;
                return label;
            }
        }

        /// <summary>The geometry of <see cref="KeepInsideClip(Rect)"/>, for a known visible area.</summary>
        public static Rect KeepInsideClip(Rect label, Rect visible)
        {
            if (visible.width <= 0f || visible.height <= 0f)
                return label;

            // Rows scrolled out of sight are skipped: nothing is drawn there anyway.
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

        // The largest shift applied to bring a label back into view: about a line and a half.
        private const float MaxVerticalShift = 36f;

        /// <summary>
        /// Moves a label down (or up) when its rectangle extends slightly above (or below) the
        /// visible area, so the text is not clipped by the edge. A label that is mostly outside
        /// (a row scrolled out of sight) is left alone.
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

            // Mostly outside: not worth moving, and moving it would drag a scrolled-out row into view.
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
