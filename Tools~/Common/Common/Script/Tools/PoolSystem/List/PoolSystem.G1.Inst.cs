#region

using System;
using System.Collections.Generic;

#endregion

namespace AIO
{
    /// <summary>
    /// 对象池系统
    /// </summary>
    partial class PoolSystem<T>
    {
        /// <summary>
        /// 获取对象
        /// </summary>
        public Func<T, int> OnGetEID;

        /// <summary>
        /// 创建对象
        /// </summary>
        public Func<object[], T> OnCreate;

        /// <summary>
        /// 使用中的对象
        /// </summary>
        private readonly Dictionary<int, List<T>> busy = new Dictionary<int, List<T>>();
        private readonly Stack<List<T>> emptyBuckets = new Stack<List<T>>();

        // Remember the ID at checkout even if business fields used by GetHashCode change.
        private readonly Dictionary<T, int> referenceIds = typeof(T).IsValueType
            ? null : new Dictionary<T, int>(ReferenceEqualityComparer<T>.Instance);

        /// <summary>
        /// 空闲的对象
        /// </summary>
        private readonly Queue<T> free = new Queue<T>();

        /// <summary>
        /// 容量
        /// </summary>
        public int Capacity { get; set; }

        public void Dispose()
        {
            lock (Gate) Clear();
        }

        /// <summary>
        ///  获取实体唯一ID
        /// </summary>
        /// <param name="entity">实体</param>
        protected virtual int GetEID(T entity) { return OnGetEID?.Invoke(entity) ?? entity.GetHashCode(); }

        /// <summary>
        ///  清空缓存数据
        /// </summary>
        private void Clear()
        {
            emptyBuckets.Clear();
            busy.Clear();
            referenceIds?.Clear();
            free.Clear();
        }

        /// <summary>
        /// 分配对象
        /// </summary>
        protected virtual T CreateEntity(params object[] args)
        {
            if (OnCreate != null) return OnCreate.Invoke(args);
            return Activator.CreateInstance(typeof(T), args) is T entity ? entity : throw new Exception($"CreateInstance {typeof(T).Name} failed");
        }

        private T Checkout(object[] args)
        {
            var entity = free.Count == 0 ? CreateEntity(args) : free.Dequeue();
            int id = GetEID(entity);
            referenceIds?.Add(entity, id);
            if (!busy.TryGetValue(id, out var bucket))
            {
                bucket = emptyBuckets.Count == 0 ? new List<T>(1) : emptyBuckets.Pop();
                busy.Add(id, bucket);
            }
            bucket.Add(entity);
            return entity;
        }

        private void Return(T entity)
        {
            if (entity is null) return;
            int id;
            if (referenceIds == null) id = GetEID(entity);
            else if (!referenceIds.TryGetValue(entity, out id)) return;
            if (!busy.TryGetValue(id, out var bucket)) return;
            for (int i = 0; i < bucket.Count; i++)
            {
                bool match = referenceIds == null ? EqualityComparer<T>.Default.Equals(bucket[i], entity)
                                                  : ReferenceEquals(bucket[i], entity);
                if (!match) continue;
                referenceIds?.Remove(entity);
                free.Enqueue(bucket[i]);
                bucket.RemoveAt(i);
                if (bucket.Count == 0)
                {
                    busy.Remove(id);
                    emptyBuckets.Push(bucket);
                }
                return;
            }
        }

        private bool TryFindUnique(int id, out T entity)
        {
            if (busy.TryGetValue(id, out var bucket) && bucket.Count == 1)
            {
                entity = bucket[0];
                return true;
            }
            entity = default;
            return false;
        }
    }
}
