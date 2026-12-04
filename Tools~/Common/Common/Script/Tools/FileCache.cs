#region

using System;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Text.RegularExpressions;

#endregion

namespace AIO
{
    /// <summary>
    /// File cache is used to cache files in memory with optional timeouts.
    /// FileSystemWatcher is used to monitor file system changes in cached
    /// directories.
    /// </summary>
    /// <remarks>Thread-safe.</remarks>
    public class FileCache : IDisposable
    {
        #region Delegates

        /// <summary>
        /// Processes a file synchronously during registration, reload, or maintenance.
        /// </summary>
        /// <remarks>Different registrations can invoke a shared handler concurrently.
        /// Call Add on the supplied cache before returning so the write is associated with this registration.</remarks>
        public delegate bool InsertHandler(FileCache cache, string key, byte[] value, TimeSpan timeout);

        #endregion

        private readonly ReaderWriterLockSlim                _lockEx;
        private          Dictionary<string, MemCacheEntry>   EntriesByKey;
        // InsertHandler is synchronous and may call Add on the supplied cache.
        // Bind writes on this thread to the registration that initiated the callback.
        [ThreadStatic] private static PendingInsert pendingInsert;

        private sealed class PendingInsert
        {
            internal FileCacheEntry Entry;
            internal string Key, Path;
            internal bool RequireOwner, Published;
        }

        private readonly object watchLock = new object();
        private static readonly bool IgnorePathCase = Path.DirectorySeparatorChar == '\\';
        private static readonly StringComparer PathComparer = IgnorePathCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        private readonly Dictionary<string, FileCacheEntry> owners = new Dictionary<string, FileCacheEntry>();
        private          Dictionary<string, FileCacheEntry>  PathsByKey;

        /// <summary>
        /// 
        /// </summary>
        public FileCache() : this(CreateClock()) { }

        private static Func<TimeSpan> CreateClock()
        {
            var clock = Stopwatch.StartNew();
            return () => clock.Elapsed;
        }

        private readonly Func<TimeSpan> elapsed;

        /// <summary>Create a cache with a monotonic elapsed-time source.</summary>
        public FileCache(Func<TimeSpan> elapsed)
        {
            this.elapsed = elapsed ?? throw new ArgumentNullException(nameof(elapsed));
            _lockEx       = new ReaderWriterLockSlim();
            EntriesByKey  = new Dictionary<string, MemCacheEntry>();
            PathsByKey    = new Dictionary<string, FileCacheEntry>(PathComparer);
        }

        /// <summary>
        /// Is the file cache empty?
        /// </summary>
        public bool Empty => Size == 0;

        /// <summary>
        /// Get the file cache size
        /// </summary>
        public int Size
        {
            get
            {
                using (new LockWrite(_lockEx))
                {
                    var now = elapsed();
                    List<string> expired = null;
                    foreach (var entry in EntriesByKey)
                        if (entry.Value.Expired(now))
                            (expired ??= new List<string>()).Add(entry.Key);
                    if (expired != null)
                        foreach (var key in expired) EntriesByKey.Remove(key);
                    return EntriesByKey.Count;
                }
            }
        }

        /// <summary>
        /// Add a new cache value with the given timeout into the file cache
        /// </summary>
        /// <param name="key">Key to add</param>
        /// <param name="value">Value to add</param>
        /// <param name="timeout">Cache timeout (default is 0 - no timeout)</param>
        /// <returns>'true' if the cache value was added, 'false' if the given key was not added</returns>
        public bool Add(string key, byte[] value, TimeSpan timeout = new TimeSpan())
        {
            var pending = pendingInsert;
            if (pending != null && ReferenceEquals(pending.Entry.Cache, this))
            {
                lock (watchLock)
                {
                    if (!pending.Entry.CanPublish(pending.Key, pending.RequireOwner)) return false;
                    Store(key, value, timeout);
                    if (key == pending.Key)
                    {
                        pending.Entry.Claim(key, pending.Path);
                        pending.Published = true;
                    }
                    return true;
                }
            }
            Store(key, value, timeout);
            return true;
        }

        private void Store(string key, byte[] value, TimeSpan timeout)
        {
            using (new LockWrite(_lockEx))
                EntriesByKey[key] = new MemCacheEntry(value, timeout, elapsed());
        }

        /// <summary>
        /// Add a new cache value with the given timeout into the file cache
        /// </summary>
        /// <param name="key">Key to add</param>
        /// <param name="value">Value to add</param>
        /// <param name="timeout">Cache timeout (default is 0 - no timeout)</param>
        /// <returns>'true' if the cache value was added, 'false' if the given key was not added</returns>
        public bool Add<T>(string key, T value, TimeSpan timeout = new TimeSpan())
        {
            if (timeout < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(timeout));
            return Add(key, AHelper.Binary.Serialize(value), timeout);
        }

        /// <summary>
        /// Try to find the cache value by the given key
        /// </summary>
        /// <param name="key">Key to find</param>
        /// <returns>'true' and cache value if the cache value was found, 'false' if the given key was not found</returns>
        public Tuple<bool, byte[]> Get(string key)
        {
            MemCacheEntry entry;
            using (new LockRead(_lockEx))
            {
                if (!EntriesByKey.TryGetValue(key, out entry)) return Tuple.Create(false, Array.Empty<byte>());
                if (!entry.Expired(elapsed())) return Tuple.Create(true, entry.Value);
            }
            using (new LockWrite(_lockEx))
            {
                // A writer may have replaced this key while we changed locks.
                if (EntriesByKey.TryGetValue(key, out var current) && ReferenceEquals(entry, current))
                    EntriesByKey.Remove(key);
            }
            return Tuple.Create(false, Array.Empty<byte>());
        }

        // Only an exact key previously indexed by a watcher can trigger a disk read.
        internal Tuple<bool, byte[]> GetRegisteredFile(string key)
        {
            var hit = Get(key);
            if (hit.Item1) return hit;
            FileCacheEntry owner;
            lock (watchLock)
                if (!owners.TryGetValue(key, out owner)) return Get(key);
            lock (owner.Work)
            {
                hit = Get(key);
                if (hit.Item1) return hit;
                if (!owner.Reload(key)) return Get(key);
                // Return the freshly published value even for an extremely short TTL.
                using (new LockRead(_lockEx))
                    return EntriesByKey.TryGetValue(key, out var fresh) ? Tuple.Create(true, fresh.Value) : hit;
            }
        }

        /// <summary>
        /// Try to find the cache value by the given key
        /// </summary>
        /// <param name="key">Key to find</param>
        /// <returns>'true' and cache value if the cache value was found, 'false' if the given key was not found</returns>
        public Tuple<bool, T> Get<T>(string key)
        {
            var result = Get(key);
            return result.Item1 ? Tuple.Create(true, AHelper.Binary.Deserialize<T>(result.Item2))
                                : Tuple.Create(false, default(T));
        }

        /// <summary>
        /// Remove the cache value with the given key from the file cache
        /// </summary>
        /// <param name="key">Key to remove</param>
        /// <returns>'true' if the cache value was removed, 'false' if the given key was not found</returns>
        public bool Remove(string key)
        {
            using (new LockWrite(_lockEx))
            {
                return EntriesByKey.Remove(key);
            }
        }

        #region Nested type: FileCacheEntry

        private sealed class FileCacheEntry : IDisposable
        {
            private readonly FileCache cache;
            private readonly string root;
            private readonly string rootPrefix;
            private string physicalRootPrefix;
            private readonly string prefix;
            private readonly Regex filter;
            private readonly TimeSpan timeout;
            private readonly InsertHandler handler;
            private readonly FileSystemWatcher watcher;
            // One maintenance timer per registration, including during event storms.
            private const int PeriodMs = 300000;
            private const int MaxRetries = 5;
            private readonly Timer maintenance;
            private bool scheduled, forceScan, rescan;
            private int attempts;
            internal readonly Dictionary<string, string> Files = new Dictionary<string, string>();
            // Includes shadowed files whose stamps are still local to this registration.
            // Work serializes updates and allows a directory's descendants to be found by prefix.
            private readonly SortedSet<string> indexedKeys = new SortedSet<string>(StringComparer.Ordinal);
            private readonly Dictionary<string, (long Length, DateTime Written)> stamps =
                new Dictionary<string, (long, DateTime)>();

            internal FileCacheEntry(FileCache cache, string root, string prefix, string pattern, TimeSpan timeout, InsertHandler handler)
            {
                this.cache = cache;
                this.root = root;
                rootPrefix = root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                this.prefix = (prefix ?? "").TrimEnd('/') + "/";
                this.timeout = timeout;
                this.handler = handler;
                // Match the basename in both scans and events. Observe directories even
                // when their names do not match, so moving a subtree updates its files.
                pattern = string.IsNullOrEmpty(pattern) || pattern == "*.*" ? "*" : pattern;
                string expression = Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".");
                filter = new Regex("\\A" + expression + "\\z", RegexOptions.Singleline | RegexOptions.CultureInvariant |
                    (IgnorePathCase ? RegexOptions.IgnoreCase : RegexOptions.None), TimeSpan.FromSeconds(1));
                watcher = new FileSystemWatcher(root, "*")
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size
                };
                maintenance = new Timer(_ => Maintain(), null, Timeout.Infinite, Timeout.Infinite);
                watcher.Error += (sender, e) =>
                {
                    lock (Work)
                        if (Current) Schedule(true);
                };
                watcher.Created += (sender, e) => Changed(e.FullPath);
                watcher.Changed += (sender, e) => Changed(e.FullPath);
                watcher.Deleted += (sender, e) => Changed(e.FullPath);
                watcher.Renamed += (sender, e) => Changed(e.FullPath, e.OldFullPath);
            }

            internal readonly object Work = new object();
            internal FileCache Cache => cache;

            // Registration and key ownership are protected by watchLock. Inventory,
            // stamps and timer scheduling are serialized only within this registration.
            private bool Current
            {
                get { lock (cache.watchLock) return IsCurrent(); }
            }

            private bool IsCurrent() => cache.PathsByKey.TryGetValue(root, out var entry) && ReferenceEquals(this, entry);

            internal bool CanPublish(string key, bool requireOwner) =>
                IsCurrent() && (!requireOwner || (cache.owners.TryGetValue(key, out var owner) && ReferenceEquals(owner, this)));

            internal void Claim(string key, string path)
            {
                if (cache.owners.TryGetValue(key, out var previous) && !ReferenceEquals(previous, this))
                    previous.Files.Remove(key);
                cache.owners[key] = this;
                Files[key] = path;
                indexedKeys.Add(key);
            }

            private string Key(string path) => prefix + path.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar)
                                                               .Replace(Path.DirectorySeparatorChar, '/');

            // Inspect components from the registration root towards the leaf, so an
            // already excluded directory is never traversed to inspect a child.
            private bool TryInspect(string path, out FileAttributes attributes)
            {
                attributes = default;
                var comparison = IgnorePathCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
                if (!PathComparer.Equals(path, Path.GetFullPath(path)) ||
                    (!PathComparer.Equals(path, root) && !path.StartsWith(rootPrefix, comparison))) return false;
                string component = root;
                while (true)
                {
                    attributes = File.GetAttributes(component);
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        RemoveTree(Key(component));
                        return false;
                    }
                    if (component.Length == path.Length) return true;
                    int next = path.IndexOf(Path.DirectorySeparatorChar, component.Length + 1);
                    component = next < 0 ? path : path.Substring(0, next);
                }
            }

            private sealed class Inventory : IDisposable
            {
                private string first;
                private readonly Stack<IEnumerator<string>> directories = new Stack<IEnumerator<string>>();
                internal readonly HashSet<string> Seen = new HashSet<string>();
                internal bool Complete = true, Readable = true, Accepted = true;

                internal Inventory(string root) { first = root; }
                internal bool HasWork => first != null || directories.Count > 0;
                internal void Enter(string path) => directories.Push(Directory.EnumerateFileSystemEntries(path).GetEnumerator());

                internal string Next()
                {
                    if (first != null)
                    {
                        var path = first;
                        first = null;
                        return path;
                    }
                    var children = directories.Peek();
                    try
                    {
                        if (children.MoveNext()) return children.Current;
                    }
                    catch (IOException) { Complete = Readable = false; }
                    catch (UnauthorizedAccessException) { Complete = Readable = false; }
                    directories.Pop().Dispose();
                    return null;
                }

                public void Dispose()
                {
                    while (directories.Count > 0) directories.Pop().Dispose();
                }
            }

            private Inventory inventory;
            private const int BatchSize = 64;

            internal bool Start()
            {
                if (!TryInspect(root, out var attr) || (attr & FileAttributes.Directory) == 0) return false;
                if (IgnorePathCase) physicalRootPrefix = WindowsFilePath.DirectoryPrefix(root);
                lock (cache.watchLock)
                {
                    if (!IsCurrent()) return false;
                    watcher.EnableRaisingEvents = true;
                    maintenance.Change(PeriodMs, Timeout.Infinite);
                }
                using (var scan = new Inventory(root))
                {
                    while (Current && scan.HasWork) VisitBatch(scan);
                    if (!Current) return false;
                    Finish(scan);
                    if (!scan.Readable) Schedule(false);
                    return scan.Accepted;
                }
            }

            private void VisitBatch(Inventory scan)
            {
                for (int n = 0; n < BatchSize && scan.HasWork && Current; n++)
                {
                    var path = scan.Next();
                    if (path == null) continue;
                    try
                    {
                        if (!TryInspect(path, out var attr)) continue;
                        if ((attr & FileAttributes.Directory) != 0)
                        {
                            scan.Enter(path);
                            continue;
                        }
                        if (!filter.IsMatch(Path.GetFileName(path))) continue;
                        scan.Seen.Add(Key(path));
                        try { if (!ReadFile(path, false)) scan.Accepted = false; }
                        catch (IOException) { scan.Readable = false; }
                        catch (UnauthorizedAccessException) { scan.Readable = false; }
                    }
                    catch (FileNotFoundException) { }
                    catch (DirectoryNotFoundException) { }
                    catch (IOException) { scan.Complete = scan.Readable = false; }
                    catch (UnauthorizedAccessException) { scan.Complete = scan.Readable = false; }
                }
            }

            private void Finish(Inventory scan)
            {
                if (!scan.Complete) return;
                var missing = new List<string>();
                foreach (var key in indexedKeys)
                    if (!scan.Seen.Contains(key)) missing.Add(key);
                RemoveIndexed(missing);
            }

            private void Arm(int milliseconds)
            {
                lock (cache.watchLock)
                    if (IsCurrent()) maintenance.Change(milliseconds, Timeout.Infinite);
            }

            private void Schedule(bool force)
            {
                forceScan |= force;
                if (inventory != null) rescan = true;
                if (scheduled) return;
                scheduled = true;
                Arm(100);
            }

            private void Maintain()
            {
                lock (Work)
                {
                    if (!Current) return;
                    bool recovered = false;
                    try
                    {
                        if (inventory == null && forceScan) { stamps.Clear(); forceScan = false; }
                        var scan = inventory ??= new Inventory(root);
                        VisitBatch(scan);
                        if (!Current) return;
                        if (scan.HasWork)
                        {
                            scheduled = true;
                            Arm(1);
                            return;
                        }
                        Finish(scan);
                        recovered = scan.Readable && scan.Accepted;
                    }
                    catch (Exception e) { CS.WriteLine(e); }
                    inventory?.Dispose();
                    inventory = null;
                    if (rescan)
                    {
                        rescan = false;
                        scheduled = true;
                        Arm(100);
                        return;
                    }
                    if (!recovered && attempts < MaxRetries)
                    {
                        scheduled = true;
                        Arm(200 << attempts++);
                        return;
                    }
                    attempts = 0;
                    scheduled = false;
                    Arm(PeriodMs);
                }
            }

            private bool Refresh(string path)
            {
                if (!Current) return false;
                if (!TryInspect(path, out var attr)) return true;
                if ((attr & FileAttributes.Directory) != 0)
                {
                    // A file at the same path may have been replaced by this directory.
                    RemoveExact(Key(path));
                    // Directory moves can represent an entire subtree.
                    Schedule(false);
                    return true;
                }
                // A queued delete may already see a file in place of the old directory.
                RemoveDescendants(Key(path));
                return !filter.IsMatch(Path.GetFileName(path)) || ReadFile(path, true);
            }

            private bool IsRegisteredFile(string path, string key)
            {
                if (!TryInspect(path, out var attr)) return false;
                if ((attr & FileAttributes.Directory) == 0) return true;
                RemoveExact(key);
                return false;
            }

            private bool ReadFile(string path, bool force, bool requireOwner = false)
            {
                var key = Key(path);
                if (force) stamps.Remove(key);
                var info = new FileInfo(path);
                var stamp = (info.Length, info.LastWriteTimeUtc);
                if (!force && stamps.TryGetValue(key, out var saved) && stamp.Equals(saved)) return true;
                stamps.Remove(key);
                byte[] content;
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var output = new MemoryStream())
                {
                    if (!IsRegisteredFile(path, key)) return !requireOwner;
                    if (physicalRootPrefix != null)
                    {
                        var resolved = WindowsFilePath.Resolve(stream.SafeFileHandle);
                        if (!resolved.StartsWith(physicalRootPrefix, StringComparison.Ordinal) ||
                            !PathComparer.Equals(resolved.Substring(physicalRootPrefix.Length), path.Substring(rootPrefix.Length)))
                        {
                            RemoveTree(key);
                            return !requireOwner;
                        }
                    }
                    stream.CopyTo(output);
                    content = output.ToArray();
                }
                if (!IsRegisteredFile(path, key)) return !requireOwner;
                var pending = new PendingInsert { Entry = this, Key = key, Path = path, RequireOwner = requireOwner };
                var outer = pendingInsert;
                pendingInsert = pending;
                try
                {
                    if (!Current || !handler(cache, key, content, timeout)) return false;
                }
                finally { pendingInsert = outer; }

                lock (cache.watchLock)
                {
                    if (!CanPublish(key, requireOwner)) return false;
                    if (!pending.Published) Claim(key, path);
                }
                stamps[key] = stamp;
                inventory?.Seen.Add(key);
                return true;
            }

            internal bool Reload(string key)
            {
                string path;
                lock (cache.watchLock)
                    if (!CanPublish(key, true) || !Files.TryGetValue(key, out path)) return false;
                try
                {
                    if (!IsRegisteredFile(path, key)) return false;
                    return ReadFile(path, true, true);
                }
                catch (FileNotFoundException) { RemoveTree(key); }
                catch (DirectoryNotFoundException) { RemoveTree(key); }
                catch (IOException) { Schedule(false); }
                catch (UnauthorizedAccessException) { Schedule(false); }
                return false;
            }

            private void Changed(string path, string oldPath = null)
            {
                lock (Work)
                {
                    if (!Current) return;
                    if (oldPath != null) RemoveTree(Key(oldPath));
                    try { if (!Refresh(path) && Current) Schedule(false); }
                    catch (FileNotFoundException) { RemoveTree(Key(path)); }
                    catch (DirectoryNotFoundException) { RemoveTree(Key(path)); }
                    catch (IOException) { Schedule(false); }
                    catch (UnauthorizedAccessException) { Schedule(false); }
                    catch (Exception e) { CS.WriteLine(e); }
                }
            }

            private void RemoveTree(string key)
            {
                RemoveExact(key);
                RemoveDescendants(key);
            }

            private void RemoveDescendants(string key)
            {
                var stem = key.TrimEnd('/');
                // Ordinal '/' is immediately followed by '0'. Exclude that upper endpoint.
                var upper = stem + "0";
                var descendants = indexedKeys.GetViewBetween(stem + "/", upper);
                var first = descendants.Min;
                if (first == null || first == upper) return;
                var keys = new List<string>(descendants);
                if (keys.Count > 0 && keys[keys.Count - 1] == upper) keys.RemoveAt(keys.Count - 1);
                RemoveIndexed(keys);
            }

            private void RemoveExact(string key)
            {
                if (!indexedKeys.Remove(key)) return;
                stamps.Remove(key);
                lock (cache.watchLock)
                using (new LockWrite(cache._lockEx))
                    cache.RemoveOwned(this, key);
            }

            private void RemoveIndexed(List<string> keys)
            {
                foreach (var key in keys)
                {
                    indexedKeys.Remove(key);
                    stamps.Remove(key);
                }
                cache.RemoveKeys(this, keys);
            }

            public void Dispose()
            {
                maintenance.Dispose();
                watcher.Dispose();
                lock (Work)
                {
                    inventory?.Dispose();
                    inventory = null;
                }
            }
        }

        #endregion

        #region Nested type: MemCacheEntry

        private class MemCacheEntry
        {
            private readonly TimeSpan created;
            private readonly TimeSpan timeout;
            public byte[] Value { get; }

            public MemCacheEntry(byte[] value, TimeSpan timeout, TimeSpan created)
            {
                if (timeout < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(timeout));
                Value = value;
                this.timeout = timeout;
                this.created = created;
            }

            public bool Expired(TimeSpan now) => timeout != TimeSpan.Zero && now - created >= timeout;
        }

        #endregion

        #region Cache management methods

        /// <summary>
        /// Insert a new cache path with the given timeout into the file cache
        /// </summary>
        /// <param name="path">Path to insert</param>
        /// <param name="prefix">Cache prefix (default is "/")</param>
        /// <param name="filter">Cache filter (default is "*.*")</param>
        /// <param name="timeout">Cache timeout (default is 0 - no timeout)</param>
        /// <param name="handler">Cache insert handler (default is 'return cache.Add(key, value, timeout)')</param>
        /// <returns>'true' if the cache path was setup, 'false' if failed to setup the cache path</returns>
        public bool InsertPath(string        path,
                               string        prefix  = "/",
                               string        filter  = "*.*",
                               TimeSpan      timeout = new TimeSpan(),
                               InsertHandler handler = null)
        {
            if (timeout < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(timeout));
            path = NormalizeRoot(path);
            handler ??= (cache, key, value, timespan) => cache.Add(key, value, timespan);
            FileCacheEntry previous = null, failed = null;
            var entry = new FileCacheEntry(this, path, prefix, filter, timeout, handler);
            try
            {
                lock (entry.Work)
                {
                    lock (watchLock)
                    {
                        if (_disposed) { failed = entry; throw new ObjectDisposedException(nameof(FileCache)); }
                        previous = Detach(path);
                        PathsByKey.Add(path, entry);
                    }
                    if (previous != null) Prune(previous);
                    try { if (entry.Start()) return true; }
                    catch (Exception e) { CS.WriteLine(e); }
                    lock (watchLock)
                        if (PathsByKey.TryGetValue(path, out var current) && ReferenceEquals(current, entry))
                            failed = Detach(path);
                    return false;
                }
            }
            finally
            {
                if (failed != null) Prune(failed);
                Release(previous);
                Release(failed);
            }
        }

        private static string NormalizeRoot(string path)
        {
            var full = Path.GetFullPath(path);
            return full.Length == Path.GetPathRoot(full).Length ? full : full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }

        public bool ContainPath(string path)
        {
            lock (watchLock) return PathsByKey.ContainsKey(NormalizeRoot(path));
        }

        private void Prune(FileCacheEntry entry)
        {
            List<string> keys;
            lock (watchLock) keys = new List<string>(entry.Files.Keys);
            RemoveKeys(entry, keys);
        }

        // Caller holds both watchLock and the value write lock.
        private void RemoveOwned(FileCacheEntry entry, string key)
        {
            if (!owners.TryGetValue(key, out var owner) || !ReferenceEquals(owner, entry)) return;
            owners.Remove(key);
            entry.Files.Remove(key);
            EntriesByKey.Remove(key);
        }

        private void RemoveKeys(FileCacheEntry entry, List<string> keys)
        {
            const int batchSize = 64;
            for (int start = 0; start < keys.Count; start += batchSize)
            {
                int end = Math.Min(keys.Count, start + batchSize);
                lock (watchLock)
                using (new LockWrite(_lockEx))
                {
                    for (int i = start; i < end; i++)
                        RemoveOwned(entry, keys[i]);
                }
                if (end < keys.Count) Thread.Yield();
            }
        }

        private FileCacheEntry Detach(string path)
        {
            if (!PathsByKey.TryGetValue(path, out var entry)) return null;
            PathsByKey.Remove(path);
            return entry;
        }

        private void Release(FileCacheEntry entry)
        {
            if (entry == null) return;
            // Framework watcher disposal can wait for an event handler. A custom
            // insert callback can itself call Clear/RemovePath while holding its registration lock.
            if (Monitor.IsEntered(entry.Work) || !Monitor.TryEnter(entry.Work))
            {
                ThreadPool.QueueUserWorkItem(_ => entry.Dispose());
                return;
            }
            Monitor.Exit(entry.Work);
            entry.Dispose();
        }

        public bool RemovePath(string path)
        {
            FileCacheEntry entry;
            lock (watchLock) entry = Detach(NormalizeRoot(path));
            if (entry != null) Prune(entry);
            Release(entry);
            return entry != null;
        }

        public void Clear() => ClearRegistrations(false);

        private void ClearRegistrations(bool disposing)
        {
            List<FileCacheEntry> detached;
            lock (watchLock)
            {
                if (disposing) _disposed = true;
                detached = new List<FileCacheEntry>(PathsByKey.Values);
                PathsByKey.Clear();
                owners.Clear();
                using (new LockWrite(_lockEx)) EntriesByKey.Clear();
            }
            foreach (var entry in detached) Release(entry);
        }

        #endregion

        #region IDisposable implementation

        // Disposed flag.
        private bool _disposed;

        // Implement IDisposable.
        /// <inheritdoc />
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="disposingManagedResources"></param>
        protected virtual void Dispose(bool disposingManagedResources)
        {
            if (disposingManagedResources) ClearRegistrations(true);
        }

        #endregion
    }
}
