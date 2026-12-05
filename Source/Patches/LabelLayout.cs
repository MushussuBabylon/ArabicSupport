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
    ///  * Reserved room. A checkbox or radio button is drawn over the right end of
    ///    the very rectangle its label gets (the label is on the left, the box 24
    ///    pixels wide at the right edge). Right-aligned text then runs underneath
    ///    the box and its first letters are hidden.
    ///
    ///  * A margin on the wrong side. A tab or architect button moves its label to
    ///    the right by a left margin but keeps the full width, so the label's
    ///    rectangle sticks out of the button by the margin. Left-aligned text never
    ///    reaches the overflow; right-aligned text ends in it and is cut off by the
    ///    neighbouring button or the window edge.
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
        }

        // A label narrower than this after fitting is left as the game gave it.
        private const float MinWidth = 8f;

        private static Frame frame;
        private static float reserved;
        private static Rect widget;

        /// <summary>The widget draws a box of <paramref name="pixels"/> over the right end of its label.</summary>
        public static void BeginReserve(float pixels)
        {
            frame = Frame.Reserve;
            reserved = pixels;
        }

        /// <summary>The widget occupies <paramref name="widgetRect"/> and offsets its label inside it.</summary>
        public static void BeginMirror(Rect widgetRect)
        {
            frame = Frame.Mirror;
            widget = widgetRect;
        }

        public static void End()
        {
            frame = Frame.None;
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
                case Frame.Reserve:
                    frame = Frame.None;
                    xMax = label.xMax - reserved;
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
    }
}
