namespace ArabicSupport.Core
{
    using System.Collections.Generic;

    /// <summary>The kind of a queued log message.</summary>
    public enum DeferredLogKind
    {
        Message,
        Warning,
        ErrorOnce,
    }

    /// <summary>One queued log message.</summary>
    public sealed class DeferredLogEntry
    {
        public DeferredLogEntry(DeferredLogKind kind, string message, int errorOnceId)
        {
            Kind = kind;
            Message = message;
            ErrorOnceId = errorOnceId;
        }

        public DeferredLogKind Kind { get; }
        public string Message { get; }
        public int ErrorOnceId { get; }
    }

    /// <summary>
    /// Log messages queued while drawing, to be written at the start of a
    /// frame. Writing to the log while the developer log window is drawing
    /// its list changes that list under it, and the game throws
    /// "Collection was modified".
    /// </summary>
    public sealed class DeferredLog
    {
        /// <summary>The queue the patches write to and the frame hooks drain.</summary>
        public static readonly DeferredLog Shared = new DeferredLog();

        private const int MaxQueued = 64;
        private readonly Queue<DeferredLogEntry> queue = new Queue<DeferredLogEntry>();

        public void EnqueueMessage(string message)
        {
            Enqueue(DeferredLogKind.Message, message, 0);
        }

        public void EnqueueWarning(string message)
        {
            Enqueue(DeferredLogKind.Warning, message, 0);
        }

        public void EnqueueErrorOnce(string message, int errorOnceId)
        {
            Enqueue(DeferredLogKind.ErrorOnce, message, errorOnceId);
        }

        private void Enqueue(DeferredLogKind kind, string message, int errorOnceId)
        {
            if (message == null || queue.Count >= MaxQueued)
                return;

            queue.Enqueue(new DeferredLogEntry(kind, message, errorOnceId));
        }

        /// <summary>Returns every queued message in order and empties the queue.</summary>
        public List<DeferredLogEntry> Drain()
        {
            var drained = new List<DeferredLogEntry>(queue);
            queue.Clear();
            return drained;
        }
    }
}
