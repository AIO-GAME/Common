#region

using System;
using System.Collections.Generic;
using System.Linq;

#endregion

namespace AIO
{
    /// <summary>
    /// 对象池系统
    /// </summary>
    public static class PoolSystem
    {
        /// <summary>
        /// 回收对象
        /// </summary>
        /// <param name="entity">实体</param>
        public static void Recycle<T>(T entity)
        where T : new()
        {
            PoolSystem<T>.Recycle(entity);
        }

        /// <summary>
        /// 回收对象
        /// </summary>
        /// <param name="id">已借出实体的唯一 ID。多个活动实体共用此 ID 时请按对象归还。</param>
        public static void Recycle<T>(int id)
        where T : new()
        {
            PoolSystem<T>.Recycle(id);
        }

        /// <summary>
        /// 分配对象
        /// </summary>
        /// <returns>实体</returns>
        public static T Alloc<T>()
        where T : new()
        {
            return PoolSystem<T>.Alloc();
        }

        /// <summary>
        /// 分配对象
        /// </summary>
        /// <returns>实体</returns>
        public static T Alloc<T>(params object[] args)
        where T : new()
        {
            return PoolSystem<T>.Alloc(args);
        }

        /// <summary>
        /// 分配对象
        /// </summary>
        /// <returns>实体</returns>
        public static void Alloc<T>(out T entity)
        where T : new()
        {
            entity = PoolSystem<T>.Alloc();
        }
    }

    /// <summary>
    /// 对象池系统
    /// </summary>
    internal partial class PoolSystem<T> : Singleton<PoolSystem<T>>, IDisposable
    where T : new()
    {
        /// <summary>
        /// 卸载系统
        /// </summary>
        public static void UnInstall() { lock (Gate) Inst.Clear(); }

        /// <summary>
        /// 清理缓存数据
        /// </summary>
        public static void ClearCache() { lock (Gate) Inst.Clear(); }

        private static readonly object Gate = new object();

        #region Allocate

        /// <summary>
        /// 分配对象
        /// </summary>
        /// <returns>实体</returns>
        public static T Alloc(params object[] args)
        {
            lock (Gate) return Inst.Checkout(args);
        }

        /// <summary>
        /// 分配对象
        /// </summary>
        /// <returns>实体</returns>
        public static T Alloc()
        {
            lock (Gate) return Inst.Checkout(Array.Empty<object>());
        }

        #endregion

        #region Find

        /// <summary>
        /// 查询正在使用的对象
        /// </summary>
        /// <returns></returns>
        public static IEnumerable<T> FindAll() { lock (Gate) return Inst.busy.Values.SelectMany(bucket => bucket).ToArray(); }

        /// <summary>
        /// 查询正在使用的对象
        /// </summary>
        /// <param name="id">实例ID</param>
        /// <returns>实例单位对象</returns>
        public static T Find(in int id)
        {
            lock (Gate) return Inst.TryFindUnique(id, out var entity) ? entity : default;
        }

        /// <summary>
        /// 查询正在使用的对象
        /// </summary>
        /// <param name="ids">实例ID列表</param>
        /// <returns>实例单位对象</returns>
        public static IEnumerable<T> Find(IEnumerable<int> ids)
        {
            foreach (int id in ids)
            {
                T entity;
                lock (Gate) { if (!Inst.TryFindUnique(id, out entity)) continue; }
                yield return entity;
            }
        }

        #endregion

        #region Recycle

        /// <summary>
        /// 回收对象
        /// </summary>
        /// <param name="entity">实体</param>
        public static void Recycle(T entity) { lock (Gate) Inst.Return(entity); }

        /// <summary>
        /// 回收对象
        /// </summary>
        /// <param name="eid">实体ID</param>
        public static void Recycle(int eid)
        {
            lock (Gate)
                if (Inst.TryFindUnique(eid, out var entity)) Inst.Return(entity);
        }

        /// <summary>
        /// 回收所有正在使用的对象
        /// </summary>
        public static void RecycleAll()
        {
            lock (Gate)
            {
                var pool = Inst;
                foreach (var bucket in pool.busy.Values)
                {
                    foreach (var entity in bucket) pool.free.Enqueue(entity);
                    bucket.Clear();
                    pool.emptyBuckets.Push(bucket);
                }
                pool.busy.Clear();
                pool.referenceIds?.Clear();
            }
        }

        #endregion
    }
}