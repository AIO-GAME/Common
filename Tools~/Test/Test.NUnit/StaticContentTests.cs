using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using AIO;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using AIO.Net;
using NUnit.Framework;

namespace ALL.Test
{
    public class StaticContentTests
    {
        private static byte[] Get(NetworkStream stream, string target, out Dictionary<string, string> headers)
        {
            var request = Encoding.ASCII.GetBytes($"GET {target} HTTP/1.1\r\nHost: localhost\r\n\r\n");
            stream.Write(request, 0, request.Length);
            return ReadBody(stream, out headers);
        }

        internal static byte[] ReadBody(NetworkStream stream, out Dictionary<string, string> headers)
        {
            var text = new StringBuilder();
            while (text.Length < 4096)
            {
                int b = stream.ReadByte();
                if (b < 0) throw new EndOfStreamException();
                text.Append((char)b);
                if (b == 10 && text.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal)) break;
            }
            var lines = text.ToString().Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            Assert.That(lines[0], Does.StartWith("HTTP/1.1 200 "));
            headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 1; i < lines.Length; i++)
            {
                int split = lines[i].IndexOf(':');
                headers.Add(lines[i].Substring(0, split), lines[i].Substring(split + 1).Trim());
            }
            var body = new byte[int.Parse(headers["Content-Length"], CultureInfo.InvariantCulture)];
            for (int offset = 0; offset < body.Length;)
            {
                int n = stream.Read(body, offset, body.Length - offset);
                if (n == 0) throw new EndOfStreamException();
                offset += n;
            }
            return body;
        }

        // Inject the OS error deterministically rather than relying on machine-specific overflow thresholds.
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private static object Registration(FileCache cache, string path) =>
            ((IDictionary)typeof(FileCache).GetField("PathsByKey", PrivateInstance).GetValue(cache))[path];
        private static FileSystemWatcher Watcher(object entry) =>
            (FileSystemWatcher)entry.GetType().GetField("watcher", PrivateInstance).GetValue(entry);

        private static void SignalOverflow(FileSystemWatcher watcher) =>
            typeof(FileSystemWatcher).GetMethod("OnError", PrivateInstance).Invoke(watcher,
                new object[] { new ErrorEventArgs(new InternalBufferOverflowException()) });

        [Test]
        public void OverflowReconcilesAddChangeAndDeleteAndRetriesLockedFile()
        {
            var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            string changed = Path.Combine(root, "updated"), deleted = Path.Combine(root, "deleted");
            string added = Path.Combine(root, "added"), busy = Path.Combine(root, "busy");
            try
            {
                foreach (var path in new[] { changed, deleted, busy }) File.WriteAllBytes(path, new byte[] { 1 });
                using (var cache = new FileCache())
                {
                    Assert.IsTrue(cache.InsertPath(root));
                    var watcher = Watcher(Registration(cache, root));
                    watcher.EnableRaisingEvents = false;
                    var stamp = File.GetLastWriteTimeUtc(changed);
                    File.WriteAllBytes(changed, new byte[] { 2 });
                    File.SetLastWriteTimeUtc(changed, stamp);
                    File.Delete(deleted);
                    File.WriteAllBytes(added, new byte[] { 3 });
                    byte Value(string key)
                    {
                        var hit = cache.Get("/" + key);
                        return hit.Item1 ? hit.Item2[0] : (byte)0;
                    }
                    using (var locked = new FileStream(busy, FileMode.Open, FileAccess.Write, FileShare.None))
                    {
                        locked.WriteByte(4);
                        locked.Flush();
                        SignalOverflow(watcher);
                        Assert.IsTrue(SpinWait.SpinUntil(() => Value("updated") == 2 && Value("added") == 3 &&
                                                           Value("deleted") == 0, 5000));
                        Assert.AreEqual(1, Value("busy"));
                    }
                    Assert.IsTrue(SpinWait.SpinUntil(() => Value("busy") == 4, 5000),
                                  "The retry must succeed without another filesystem event.");
                    var retired = Registration(cache, root);
                    SignalOverflow(watcher);
                    Assert.IsTrue(cache.RemovePath(root));
                    Assert.IsTrue(cache.InsertPath(root, "/new"));
                    retired.GetType().GetMethod("Maintain", PrivateInstance).Invoke(retired, null);
                    Assert.AreEqual(4, cache.Get("/new/busy").Item2[0]);
                    Assert.IsFalse(cache.Get("/busy").Item1);
                }
            }
            finally
            {
                foreach (var path in new[] { added, deleted, changed, busy }) File.Delete(path);
                Directory.Delete(root);
            }
        }

        [Test]
        public void RegistrationRetriesInitiallyLockedFilesWithoutAnotherEvent()
        {
            string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            string file = Path.Combine(root, "data.bin");
            try
            {
                using (var cache = new FileCache())
                {
                    using (var locked = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        locked.WriteByte(123);
                        locked.Flush();
                        Assert.IsTrue(cache.InsertPath(root));
                        Watcher(Registration(cache, root)).EnableRaisingEvents = false;
                        Assert.IsFalse(cache.Get("/data.bin").Item1);
                    }
                    Assert.IsTrue(SpinWait.SpinUntil(() => cache.Get("/data.bin").Item1, 5000));
                    CollectionAssert.AreEqual(new byte[] { 123 }, cache.Get("/data.bin").Item2);
                }
            }
            finally
            {
                File.Delete(file);
                Directory.Delete(root);
            }
        }

        [Test]
        public void PeriodicInventoryRecoversSilentChangesWithoutRereadingUnchangedFiles()
        {
            string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            string stable = Path.Combine(root, "stable"), added = Path.Combine(root, "added");
            int reads = 0;
            try
            {
                File.WriteAllBytes(stable, new byte[] { 1 });
                using (var cache = new FileCache())
                {
                    Assert.IsTrue(cache.InsertPath(root, handler: (c, key, bytes, ttl) =>
                    {
                        Interlocked.Increment(ref reads);
                        return c.Add(key, bytes, ttl);
                    }));
                    var entry = Registration(cache, root);
                    Watcher(entry).EnableRaisingEvents = false;
                    File.WriteAllBytes(added, new byte[] { 2 });
                    var timer = (Timer)entry.GetType().GetField("maintenance", PrivateInstance).GetValue(entry);
                    timer.Change(0, Timeout.Infinite);
                    Assert.IsTrue(SpinWait.SpinUntil(() => cache.Get("/added").Item1, 5000));
                    Assert.AreEqual(2, reads);
                }
            }
            finally
            {
                File.Delete(stable);
                File.Delete(added);
                Directory.Delete(root);
            }
        }

        [Test]
        public void SlowRescanDoesNotBlockExpiredGetInAnotherDirectory()
        {
            string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            string small = Directory.CreateDirectory(Path.Combine(root, "small")).FullName;
            string slow = Directory.CreateDirectory(Path.Combine(root, "slow")).FullName;
            string smallFile = Path.Combine(small, "asset"), slowFile = Path.Combine(slow, "asset");
            using (var entered = new ManualResetEventSlim())
            using (var release = new ManualResetEventSlim())
            using (var cache = new FileCache(() => File.Exists(smallFile + ".expired") ? TimeSpan.FromHours(2) : TimeSpan.Zero))
            {
                try
                {
                    File.WriteAllText(smallFile, "old");
                    File.WriteAllText(slowFile, "A");
                    Assert.IsTrue(cache.InsertPath(small, "/small", "asset", TimeSpan.FromHours(1)));
                    Watcher(Registration(cache, small)).EnableRaisingEvents = false;
                    int calls = 0;
                    Assert.IsTrue(cache.InsertPath(slow, "/slow", handler: (c, key, bytes, ttl) =>
                    {
                        if (Interlocked.Increment(ref calls) > 1)
                        {
                            entered.Set();
                            release.Wait(5000);
                        }
                        return c.Add(key, bytes, ttl);
                    }));
                    var watcher = Watcher(Registration(cache, slow));
                    watcher.EnableRaisingEvents = false;
                    File.WriteAllText(smallFile, "fresh");
                    File.WriteAllText(smallFile + ".expired", "");
                    SignalOverflow(watcher);
                    Assert.IsTrue(entered.Wait(3000));
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    var reload = System.Threading.Tasks.Task.Run(() => (Tuple<bool, byte[]>)typeof(FileCache)
                        .GetMethod("GetRegisteredFile", PrivateInstance).Invoke(cache, new object[] { "/small/asset" }));
                    bool independent = reload.Wait(1500);
                    watch.Stop();
                    release.Set();
                    Assert.IsTrue(reload.Wait(3000));
                    TestContext.WriteLine("Unrelated expired GET wait: {0} ms; completed while slow handler paused: {1}",
                                          watch.ElapsedMilliseconds, independent);
                    Assert.IsTrue(independent);
                    Assert.AreEqual("fresh", Encoding.UTF8.GetString(reload.Result.Item2));
                }
                finally
                {
                    release.Set();
                    File.Delete(smallFile + ".expired");
                    File.Delete(smallFile);
                    File.Delete(slowFile);
                    Directory.Delete(small);
                    Directory.Delete(slow);
                    Directory.Delete(root);
                }
            }
        }

        // Both names refer to fixtures inside the same registration. The cache should
        // expose only the direct name, regardless of when the directory alias appears.
        [TestCase("scan")]
        [TestCase("notification")]
        [TestCase("reload")]
        [Platform("Win")]
        public void DirectoryAliasIsExcludedAcrossFileCacheEntries(string phase)
        {
            string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            string source = Directory.CreateDirectory(Path.Combine(root, "source")).FullName;
            string alias = Path.Combine(root, "alias");
            void MakeAlias()
            {
                var start = new System.Diagnostics.ProcessStartInfo("powershell.exe",
                    "-NoProfile -NonInteractive -Command \"New-Item -ItemType Junction -Path $env:AIO_ALIAS -Target $env:AIO_SOURCE -ErrorAction Stop | Out-Null\"")
                { UseShellExecute = false, CreateNoWindow = true, WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden };
                start.EnvironmentVariables["AIO_ALIAS"] = alias;
                start.EnvironmentVariables["AIO_SOURCE"] = source;
                using (var process = System.Diagnostics.Process.Start(start))
                {
                    Assert.IsTrue(process.WaitForExit(15000));
                    Assert.AreEqual(0, process.ExitCode);
                }
            }
            try
            {
                File.WriteAllText(Path.Combine(source, "sample"), "sample");
                if (phase == "scan") MakeAlias();
                else File.WriteAllText(Path.Combine(Directory.CreateDirectory(alias).FullName, "sample"), "previous");

                using (var cache = new FileCache())
                {
                    Assert.IsTrue(cache.InsertPath(root));
                    var entry = Registration(cache, root);
                    var watcher = Watcher(entry);
                    watcher.EnableRaisingEvents = false;
                    if (phase != "scan")
                    {
                        Assert.IsTrue(cache.Get("/alias/sample").Item1);
                        File.Delete(Path.Combine(alias, "sample"));
                        Directory.Delete(alias);
                        MakeAlias();
                        if (phase == "notification")
                        {
                            var changed = new FileSystemEventArgs(WatcherChangeTypes.Changed, alias, "sample");
                            typeof(FileSystemWatcher).GetMethod("OnChanged", PrivateInstance).Invoke(watcher, new object[] { changed });
                        }
                        else
                        {
                            cache.Remove("/alias/sample");
                            var hit = (Tuple<bool, byte[]>)typeof(FileCache).GetMethod("GetRegisteredFile", PrivateInstance)
                                .Invoke(cache, new object[] { "/alias/sample" });
                            Assert.IsFalse(hit.Item1);
                        }
                    }
                    Assert.IsFalse(cache.Get("/alias/sample").Item1);
                    Assert.AreEqual("sample", Encoding.UTF8.GetString(cache.Get("/source/sample").Item2));
                }
            }
            finally
            {
                if (Directory.Exists(alias))
                {
                    if ((File.GetAttributes(alias) & FileAttributes.ReparsePoint) == 0) File.Delete(Path.Combine(alias, "sample"));
                    Directory.Delete(alias);
                }
                File.Delete(Path.Combine(source, "sample"));
                Directory.Delete(source);
                Directory.Delete(root);
            }
        }

        [Test]
        public void FileDirectoryReplacementAndRenameKeepSiblingKeys()
        {
            var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            string node = Path.Combine(root, "node"), moved = Path.Combine(root, "moved");
            string sibling = Path.Combine(root, "node0");
            try
            {
                File.WriteAllText(node, "first");
                File.WriteAllText(sibling, "sibling");
                using (var cache = new FileCache())
                {
                    Assert.IsTrue(cache.InsertPath(root));
                    bool Has(string name, string value)
                    {
                        var hit = cache.Get("/" + name);
                        return hit.Item1 && Encoding.UTF8.GetString(hit.Item2) == value;
                    }
                    File.Delete(node);
                    Directory.CreateDirectory(node);
                    File.WriteAllText(Path.Combine(node, "x"), "nested");
                    Assert.IsTrue(SpinWait.SpinUntil(() => !cache.Get("/node").Item1 && Has("node/x", "nested"), 5000));
                    Directory.Move(node, moved);
                    Assert.IsTrue(SpinWait.SpinUntil(() => !cache.Get("/node/x").Item1 && Has("moved/x", "nested"), 5000));
                    File.Delete(Path.Combine(moved, "x"));
                    Directory.Delete(moved);
                    File.WriteAllText(moved, "last");
                    Assert.IsTrue(SpinWait.SpinUntil(() => !cache.Get("/moved/x").Item1 && Has("moved", "last"), 5000));
                    Assert.IsTrue(Has("node0", "sibling"));
                }
            }
            finally
            {
                foreach (string path in new[] { node, moved })
                {
                    if (Directory.Exists(path))
                    {
                        File.Delete(Path.Combine(path, "x"));
                        Directory.Delete(path);
                    }
                    else File.Delete(path);
                }
                File.Delete(sibling);
                Directory.Delete(root);
            }
        }

        [Test]
        public void BulkRemovalKeepsKeysClaimedByAnotherDirectory()
        {
            string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            string first = Directory.CreateDirectory(Path.Combine(root, "first")).FullName;
            string second = Directory.CreateDirectory(Path.Combine(root, "second")).FullName;
            try
            {
                for (int i = 0; i < 160; i++)
                {
                    File.WriteAllBytes(Path.Combine(first, i.ToString()), new byte[] { 1 });
                    if (i % 4 == 0) File.WriteAllBytes(Path.Combine(second, i.ToString()), new byte[] { 2 });
                }
                using (var cache = new FileCache())
                {
                    Assert.IsTrue(cache.InsertPath(first));
                    Assert.IsTrue(cache.InsertPath(second));
                    Assert.IsTrue(cache.RemovePath(first));
                    Assert.AreEqual(40, cache.Size);
                    for (int i = 0; i < 160; i += 4)
                        CollectionAssert.AreEqual(new byte[] { 2 }, cache.Get("/" + i).Item2);
                }
            }
            finally
            {
                foreach (var folder in new[] { first, second })
                {
                    foreach (var file in Directory.GetFiles(folder)) File.Delete(file);
                    Directory.Delete(folder);
                }
                Directory.Delete(root);
            }
        }

        [Test]
        public void ReplacementDuringCallbackRejectsOldWrite()
        {
            var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            var file = Path.Combine(root, "x");
            using (var entered = new ManualResetEventSlim())
            using (var release = new ManualResetEventSlim())
            using (var ended = new ManualResetEventSlim())
            using (var cache = new FileCache())
            {
                try
                {
                    File.WriteAllText(file, "old");
                    int reads = 0;
                    bool staleWrite = true;
                    Assert.IsTrue(cache.InsertPath(root, handler: (c, key, bytes, ttl) =>
                    {
                        if (Interlocked.Increment(ref reads) == 1) return c.Add(key, bytes, ttl);
                        entered.Set();
                        release.Wait(5000);
                        staleWrite = c.Add(key, bytes, ttl);
                        ended.Set();
                        return staleWrite;
                    }));
                    var watcher = Watcher(Registration(cache, root));
                    watcher.EnableRaisingEvents = false;
                    SignalOverflow(watcher);
                    Assert.IsTrue(entered.Wait(3000));
                    File.WriteAllText(file, "replacement");
                    Assert.IsTrue(cache.InsertPath(root));
                    release.Set();
                    Assert.IsTrue(ended.Wait(3000));
                    Assert.IsFalse(staleWrite);
                    Assert.AreEqual("replacement", Encoding.UTF8.GetString(cache.Get("/x").Item2));
                }
                finally
                {
                    release.Set();
                    File.Delete(file);
                    Directory.Delete(root);
                }
            }
        }

        [Test]
        public void OverflowInventoryContinuesAcrossBatches()
        {
            var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            try
            {
                using (var cache = new FileCache())
                {
                    File.WriteAllText(Path.Combine(root, "gone"), "");
                    Assert.IsTrue(cache.InsertPath(root));
                    var watcher = Watcher(Registration(cache, root));
                    watcher.EnableRaisingEvents = false;
                    File.Delete(Path.Combine(root, "gone"));
                    for (int i = 0; i < 145; i++) File.WriteAllBytes(Path.Combine(root, i.ToString()), new[] { (byte)i });
                    SignalOverflow(watcher);
                    Assert.IsTrue(SpinWait.SpinUntil(() => cache.Size == 145 && !cache.Get("/gone").Item1, 5000));
                    for (int i = 0; i < 145; i++) Assert.AreEqual(i, cache.Get("/" + i).Item2[0]);
                }
            }
            finally
            {
                foreach (var file in Directory.GetFiles(root)) File.Delete(file);
                Directory.Delete(root);
            }
        }

        [Test]
        public void StaticGetUsesExactBodyAndReloadsExpiredRegisteredFile()
        {
            string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            string file = Path.Combine(root, "binary.dat");
            string empty = Path.Combine(root, "empty.dat");
            var content = new byte[] { 0, 255, 17, 0, 13, 10 };
            try
            {
                File.WriteAllBytes(file, content);
                File.WriteAllBytes(empty, Array.Empty<byte>());
                using (var server = new AIO.Net.HttpServer(IPAddress.Loopback, 0))
                using (var client = new System.Net.Sockets.TcpClient())
                {
                    server.AddStaticContent(root, "/files");
                    Assert.IsTrue(server.Start());
                    client.Connect((IPEndPoint)server.Endpoint);
                    using (var stream = client.GetStream())
                    {
                        stream.ReadTimeout = 3000;
                        CollectionAssert.AreEqual(content, Get(stream, "/files/binary.dat?q=1", out var h));
                        Assert.AreEqual("max-age=3600", h["Cache-Control"]);
                        Assert.IsEmpty(Get(stream, "/files/empty.dat", out _));
                        server.AddStaticContent(root, "/files", timeout: TimeSpan.FromMilliseconds(80));
                        // Suppress live events to verify expiry reads the file, not a stale response.
                        Watcher(Registration(server.Cache, root)).EnableRaisingEvents = false;
                        content = new byte[] { 91, 0, 255 };
                        File.WriteAllBytes(file, content);
                        Assert.IsTrue(SpinWait.SpinUntil(() => !server.Cache.Get("/files/binary.dat").Item1, 3000));
                        CollectionAssert.AreEqual(content, Get(stream, "/files/binary.dat", out h));
                        Assert.AreEqual("max-age=0", h["Cache-Control"]);
                    }
                }
            }
            finally
            {
                File.Delete(file);
                File.Delete(empty);
                Directory.Delete(root);
            }
        }
    }
}
