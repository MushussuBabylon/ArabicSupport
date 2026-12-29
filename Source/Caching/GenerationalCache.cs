namespace ArabicSupport.Caching
{
    using System.Collections.Generic;

    /// <summary>A cache with a size limit that drops old entries.</summary>
    internal sealed class GenerationalCache<TKey, TValue>
    {
        private Dictionary<TKey, TValue> hot;
        private Dictionary<TKey, TValue> cold;
        private readonly int generationSize;

        public GenerationalCache(int maxEntries, IEqualityComparer<TKey> comparer = null)
        {
            generationSize = maxEntries / 2 < 16 ? 16 : maxEntries / 2;
            hot = new Dictionary<TKey, TValue>(generationSize, comparer);
            cold = new Dictionary<TKey, TValue>(generationSize, comparer);
        }

        public int Count => hot.Count + cold.Count;

        public bool TryGetValue(TKey key, out TValue value)
        {
            if (hot.TryGetValue(key, out value))
                return true;

            if (cold.TryGetValue(key, out value))
            {
                Promote(key, value);
                return true;
            }

            return false;
        }

        public void Set(TKey key, TValue value)
        {
            if (hot.ContainsKey(key))
            {
                hot[key] = value;
                return;
            }

            cold.Remove(key);
            Promote(key, value);
        }

        private void Promote(TKey key, TValue value)
        {
            if (hot.Count >= generationSize)
            {
                Dictionary<TKey, TValue> t = cold;
                cold = hot;
                hot = t;
                hot.Clear();
            }

            hot[key] = value;
        }

        public void Clear()
        {
            hot.Clear();
            cold.Clear();
        }
    }
}
