using System;
using System.Collections.Generic;

namespace AIO
{
    /// <summary>固定容量缓存的淘汰策略。</summary>
    public enum CacheEvictionStrategy
    {
        /// <summary>先进先出。</summary>
        Fifo,

        /// <summary>最少使用，同频率按最久未访问淘汰。</summary>
        Lfu,

        /// <summary>最近最少使用。</summary>
        Lru
    }

    /// <summary>
    /// 固定容量缓存。FIFO 按首次插入顺序淘汰；LRU 按最近访问时间淘汰；
    /// LFU 按访问次数淘汰，同频率时淘汰最久未访问项。
    /// 读取和更新均视为访问；更新不会改变 FIFO 的插入顺序。过期时间从每次写入开始计算。
    /// 此类型不是线程安全的。
    /// </summary>
    public sealed class StrategyCache<TKey, TValue>
    {
        private sealed class Entry
        {
            public TKey Key;
            public TValue Value;
            public long Frequency;
            public DateTimeOffset? ExpiresAt;
        }

        private readonly Dictionary<TKey, LinkedListNode<Entry>> entries;
        private readonly LinkedList<Entry> order = new LinkedList<Entry>();
        private readonly Func<DateTimeOffset> clock;
        private readonly CacheEvictionStrategy strategy;

        /// <summary>最大条目数。</summary>
        public int Capacity { get; }

        /// <summary>当前未过期条目数，查询时清理过期条目。</summary>
        public int Count
        {
            get
            {
                RemoveExpired(clock());
                return entries.Count;
            }
        }

        /// <summary>创建缓存；clock 可用于提供可控时钟。</summary>
        public StrategyCache(int capacity, CacheEvictionStrategy strategy, IEqualityComparer<TKey> comparer = null,
            Func<DateTimeOffset> clock = null)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            if (strategy != CacheEvictionStrategy.Fifo && strategy != CacheEvictionStrategy.Lfu &&
                strategy != CacheEvictionStrategy.Lru)
                throw new ArgumentOutOfRangeException(nameof(strategy));
            Capacity = capacity;
            this.strategy = strategy;
            this.clock = clock ?? (() => DateTimeOffset.UtcNow);
            entries = new Dictionary<TKey, LinkedListNode<Entry>>(comparer);
        }

        /// <summary>写入值；ttl 为 null 表示永不过期，必须为正数。</summary>
        public void Set(TKey key, TValue value, TimeSpan? ttl = null)
        {
            if (ReferenceEquals(key, null)) throw new ArgumentNullException(nameof(key));
            if (ttl.HasValue && ttl.Value <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(ttl));
            var now = clock();
            DateTimeOffset? expiry = ttl.HasValue ? now.Add(ttl.Value) : (DateTimeOffset?)null;
            RemoveExpired(now);
            if (entries.TryGetValue(key, out var node))
            {
                node.Value.Value = value;
                node.Value.ExpiresAt = expiry;
                Touch(node);
                return;
            }

            if (entries.Count == Capacity) Evict();
            var added = order.AddLast(new Entry { Key = key, Value = value, Frequency = 1, ExpiresAt = expiry });
            entries.Add(key, added);
        }

        /// <summary>读取未过期值；在到期时刻起返回未命中。</summary>
        public bool TryGetValue(TKey key, out TValue value)
        {
            if (ReferenceEquals(key, null)) throw new ArgumentNullException(nameof(key));
            if (entries.TryGetValue(key, out var node))
            {
                if (node.Value.ExpiresAt.HasValue && clock() >= node.Value.ExpiresAt.Value) RemoveNode(node);
                else
                {
                    value = node.Value.Value;
                    Touch(node);
                    return true;
                }
            }

            value = default(TValue);
            return false;
        }

        /// <summary>移除指定条目。</summary>
        public bool Remove(TKey key)
        {
            if (ReferenceEquals(key, null)) throw new ArgumentNullException(nameof(key));
            if (!entries.TryGetValue(key, out var node)) return false;
            RemoveNode(node);
            return true;
        }

        /// <summary>清空缓存。</summary>
        public void Clear()
        {
            entries.Clear();
            order.Clear();
        }

        private void Touch(LinkedListNode<Entry> node)
        {
            if (strategy == CacheEvictionStrategy.Fifo) return;
            if (strategy == CacheEvictionStrategy.Lfu && node.Value.Frequency < long.MaxValue) node.Value.Frequency++;
            order.Remove(node);
            order.AddLast(node);
        }

        private void Evict()
        {
            var victim = order.First;
            if (strategy == CacheEvictionStrategy.Lfu)
                for (var node = victim.Next; node != null; node = node.Next)
                    if (node.Value.Frequency < victim.Value.Frequency)
                        victim = node;
            RemoveNode(victim);
        }

        private void RemoveExpired(DateTimeOffset now)
        {
            var node = order.First;
            while (node != null)
            {
                var next = node.Next;
                if (node.Value.ExpiresAt.HasValue && now >= node.Value.ExpiresAt.Value) RemoveNode(node);
                node = next;
            }
        }

        private void RemoveNode(LinkedListNode<Entry> node)
        {
            entries.Remove(node.Value.Key);
            order.Remove(node);
        }
    }
}