using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using AIO.FMach;
using UnityEngine;

public sealed class FMachRuntimeProbe : MonoBehaviour
{
    private static ulong hash = 14695981039346656037UL;
    private static readonly TSMatrix Dense3 = new TSMatrix((FP)1.125m,(FP)0.25m,(FP)(-0.125m), (FP)0.375m,(FP)1.5m,(FP)0.0625m, (FP)(-0.25m),(FP)0.125m,(FP)1.25m);
    private static readonly TSMatrix4x4 Dense4 = new TSMatrix4x4((FP)1.125m,(FP)0.25m,(FP)(-0.125m),(FP)0.5m, (FP)0.375m,(FP)1.5m,(FP)0.0625m,(FP)0.25m, (FP)(-0.25m),(FP)0.125m,(FP)1.25m,(FP)(-0.5m), (FP)0.0625m,(FP)0.125m,(FP)0.25m,(FP)1.5m);
    private static long sink;
    private static readonly StringBuilder values = new StringBuilder();
    private static void Mix(long value)
    {
        unchecked { hash = (hash ^ (ulong)value) * 1099511628211UL; }
        values.AppendLine(value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
    private static void Check(bool ok, string description) { if (!ok) throw new Exception(description); }
    private static void Add(TSMatrix4x4 m)
    {
        Mix(m.M11.RawValue); Mix(m.M12.RawValue); Mix(m.M13.RawValue); Mix(m.M14.RawValue);
        Mix(m.M21.RawValue); Mix(m.M22.RawValue); Mix(m.M23.RawValue); Mix(m.M24.RawValue);
        Mix(m.M31.RawValue); Mix(m.M32.RawValue); Mix(m.M33.RawValue); Mix(m.M34.RawValue);
        Mix(m.M41.RawValue); Mix(m.M42.RawValue); Mix(m.M43.RawValue); Mix(m.M44.RawValue);
    }
    private static uint Next(ref uint state) { unchecked { state = state * 1664525U + 1013904223U; return state; } }
    private static long Timed(string name, int count, Func<int,long> operation, StringBuilder report)
    {
        for (int i = 0; i < 1000; i++) sink ^= operation(i);
        GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
        int collections = GC.CollectionCount(0);
        var clock = Stopwatch.StartNew();
        for (int i = 0; i < count; i++) sink ^= operation(i);
        clock.Stop();
        report.AppendLine(name + " ns_per_op=" + (clock.Elapsed.TotalMilliseconds * 1000000.0 / count).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " gen0=" + (GC.CollectionCount(0)-collections));
        return sink;
    }
    private void Start()
    {
        string path = null;
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-fmachOut") path = args[i+1];
        if (string.IsNullOrEmpty(path)) { UnityEngine.Debug.LogError("Missing -fmachOut"); Application.Quit(2); return; }
        try
        {
            var identity = TSMatrix4x4.Inverse(TSMatrix4x4.Identity);
            Check(identity == TSMatrix4x4.Identity, "identity inverse");
            Check(!TSMatrix4x4.TryInverse(TSMatrix4x4.Zero, out identity), "singular inverse");
            var tiny = TSMatrix4x4.Identity; tiny.M11 = FP.FromRaw(4);
            Check(TSMatrix4x4.TryInverse(tiny, out identity) && identity.M11.RawValue == ((long)1073741824 << 32), "near-singular inverse");
            tiny.M11 = FP.FromRaw(1);
            Check(!TSMatrix4x4.TryInverse(tiny, out identity), "unrepresentable inverse");
            Check(FP.IsNaN(FP.Zero / FP.Zero), "zero/zero");
            Check(TSVector2.Distance(new TSVector2(FP.FromRaw(3),FP.FromRaw(4)), TSVector2.zero).RawValue == 5, "tiny distance");
            Check(TSVector.Distance(new TSVector(FP.MaxValue,0,0),new TSVector(FP.MinValue,0,0)) == FP.MaxValue, "distance saturation");
            uint state = 123456789;
            for (int i = 0; i < 2000; i++)
            {
                int a = (int)(Next(ref state)%9)-4, b = (int)(Next(ref state)%9)-4;
                int c = (int)(Next(ref state)%9)-4, d = (int)(Next(ref state)%9)-4;
                var m = new TSMatrix4x4(a,b,c,d, 1,2,-1,0, 0,1,3,1, 2,0,1,1);
                bool ok = TSMatrix4x4.TryInverse(m, out var inverse); Mix(ok ? 1 : 0); if (ok) Add(inverse);
                var v1 = new TSVector(FP.FromRaw(((long)(int)Next(ref state)) << (i%23)), FP.FromRaw((int)Next(ref state)), FP.FromRaw((int)Next(ref state)));
                var v2 = new TSVector(FP.FromRaw((int)Next(ref state)), FP.FromRaw((int)Next(ref state)), FP.FromRaw((int)Next(ref state)));
                Mix(TSVector.Distance(v1,v2).RawValue);
                var m3 = new TSMatrix((FP)0.001m, FP.FromRaw(i+1), 0, 0, 1, 0, 0, 0, 1);
                Check(TSMatrix.TryInverse(m3, out var inverse3), "fractional inverse");
                Mix(inverse3.M11.RawValue); Mix(inverse3.M12.RawValue);
            }
            Check(TSMatrix.TryInverse(Dense3, out var denseInverse3), "dense3 inverse");
            Mix(denseInverse3.M11.RawValue); Mix(denseInverse3.M12.RawValue); Mix(denseInverse3.M13.RawValue);
            Mix(denseInverse3.M21.RawValue); Mix(denseInverse3.M22.RawValue); Mix(denseInverse3.M23.RawValue);
            Mix(denseInverse3.M31.RawValue); Mix(denseInverse3.M32.RawValue); Mix(denseInverse3.M33.RawValue);
            Check(TSMatrix4x4.TryInverse(Dense4, out var denseInverse4), "dense4 inverse"); Add(denseInverse4);
            string result = "status=ok\ncases=2000\nhash=" + hash.ToString("X16") + "\n";
            File.WriteAllText(path, result);
            File.WriteAllText(path + ".values", values.ToString());
            var perf = new StringBuilder();
            Timed("matrix3_integer", 20000, i => TSMatrix.Inverse(new TSMatrix(i%3+1,1,0,0,2,1,1,0,2)).M11.RawValue, perf);
            Timed("matrix3_fractional", 20000, i => TSMatrix.Inverse(new TSMatrix((FP)0.001m,0,0,0,1,0,0,0,1)).M11.RawValue, perf);
            Timed("matrix3_fractional_generic", 20000, i => TSMatrix.Inverse(new TSMatrix((FP)0.001m,FP.FromRaw(1),0,0,1,0,0,0,1)).M11.RawValue, perf);
            Timed("matrix3_fractional_dense", 20000, i => TSMatrix.Inverse(Dense3).M11.RawValue, perf);
            Timed("matrix4_fractional_dense", 20000, i => TSMatrix4x4.Inverse(Dense4).M11.RawValue, perf);
            Timed("matrix4_integer", 20000, i => TSMatrix4x4.Inverse(TSMatrix4x4.Identity).M11.RawValue, perf);
            Timed("distance3", 200000, i => TSVector.Distance(new TSVector(i%7,3,4),new TSVector(1,2,3)).RawValue, perf);
            File.WriteAllText(path + ".perf", perf.ToString());
            UnityEngine.Debug.Log(result + perf);
            Application.Quit(0);
        }
        catch (Exception ex)
        {
            File.WriteAllText(path, "status=failed\n" + ex);
            UnityEngine.Debug.LogException(ex);
            Application.Quit(1);
        }
    }
}
