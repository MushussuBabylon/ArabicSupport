#if !TEXT_ONLY
namespace ArabicSupport.Patches
{
    using System;
    using System.Reflection;
    using UnityEngine;

    /// <summary>Finds the real space a right-aligned label has.</summary>
    internal static class LabelLayout
    {
        /// <summary>Layout state of the widget being drawn.</summary>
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

        /// <summary>A label narrower than this after fitting is left as the game gave it.</summary>
        private const float MinWidth = 8f;

        /// <summary>A rectangle this wide or wider is the game's "no limit".</summary>
        public const float UnboundedWidth = 5000f;

        /// <summary>True while a radio button, check box or subtle button is drawing.</summary>
        public static bool IsHandledWidget
        {
            get { return frame == Frame.Reserve || frame == Frame.Mirror; }
        }

        /// <summary>The number of lines in wrapped text.</summary>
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

        /// <summary>Whether a right-to-left label is put against the right edge of its rectangle.</summary>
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

        /// <summary>The widget occupies widgetRect and draws a box at its right end.</summary>
        public static void BeginReserve(Rect widgetRect, float pixels)
        {
            frame = Frame.Reserve;
            widget = widgetRect;
            reserved = pixels;
        }

        /// <summary>The widget occupies widgetRect and offsets its label inside it.</summary>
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

        /// <summary>The rectangle a right-aligned label should use instead of label.</summary>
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
                    if (!label.Overlaps(widget))
                        return label;

                    frame = Frame.None;

                    xMax = Mathf.Min(label.xMax, widget.xMax - reserved);
                    break;

                case Frame.Mirror:
                    if (!label.Overlaps(widget))
                        return label;

                    frame = Frame.None;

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

        /// <summary>Gap left between the end of the text and the clipping edge.</summary>
        private const float ClipGap = 2f;

        /// <summary>Overflow past the edge that is still corrected.</summary>
        private const float MaxOverflow = 400f;

        private static Func<Rect> visibleRect;
        private static bool visibleRectLooked;

        /// <summary>Keeps a right-aligned label inside the visible area.</summary>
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
                visibleRect = null;
                return label;
            }
        }

        /// <summary>Keeps a right-aligned label inside the visible area.</summary>
        public static Rect KeepInsideClip(Rect label, Rect visible)
        {
            if (visible.width <= 0f || visible.height <= 0f)
                return label;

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

        /// <summary>The largest shift applied to bring a label back into view: about a line and a half.</summary>
        private const float MaxVerticalShift = 36f;

        /// <summary>Keeps a label from being clipped at the top or bottom.</summary>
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

        /// <summary>Keeps a label from being clipped at the top or bottom.</summary>
        public static Rect KeepInsideClipVertically(Rect label, Rect visible)
        {
            if (visible.width <= 0f || visible.height <= 0f || label.height > visible.height)
                return label;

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
#endif
