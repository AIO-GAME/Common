using System;
using System.Diagnostics;
using AIO.FMach;
class Program
{
    static long checksum;
    static void Measure(string name, int count, Func<int, long> operation)
    {
        for (int i = 0; i < 2000; i++) checksum ^= operation(i);
        GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
        int collections = GC.CollectionCount(0);
        var samples = new double[3];
        for (int sample = 0; sample < samples.Length; sample++)
        {
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < count; i++) checksum ^= operation(i);
            watch.Stop();
            samples[sample] = watch.Elapsed.TotalMilliseconds * 1000000 / count;
        }
        Array.Sort(samples);
        Console.WriteLine("{0}: {1:F1} ns/op median ({2} iterations x 3, Gen0 collections {3})", name, samples[1], count, GC.CollectionCount(0) - collections);
    }
    static void Main()
    {
        const int n = 200000;
        Console.WriteLine("Runtime: " + Environment.Version + "; 64-bit: " + Environment.Is64BitProcess);
        Measure("FP multiply", n, i => (((FP)(i % 13 + 1)) * (FP)0.3m).RawValue);
        Measure("FP saturating multiply", n, i => FP.OverflowMul((FP)(i % 13 + 1), (FP)0.3m).RawValue);
        Measure("Vector3 normalize", n, i => TSVector.Normalize(new TSVector(i % 7 + 1, 3, 4)).x.RawValue);
        Measure("Tan regular", n, i => FP.Tan((FP)(i % 100) / 100).RawValue);
        Measure("Matrix3 inverse", 20000, i => TSMatrix.Inverse(new TSMatrix(i % 3 + 1, 1, 0, 0, 2, 1, 1, 0, 2)).M11.RawValue);
        Measure("Vector3 normalize extreme", n, i => TSVector.Normalize(new TSVector(FP.MaxValue, FP.FromRaw(i % 2 + 1), 0)).x.RawValue);
        Measure("Vector3 distance", 20000, i => TSVector.Distance(new TSVector(i % 7, 3, 4), new TSVector(1, 2, 3)).RawValue);
        Measure("Tan near pole", n, i => FP.Tan(FP.PiOver2 - FP.FromRaw(1000 + i % 10)).RawValue);
        Measure("Matrix3 inverse diagonal fractional", 20000, i => TSMatrix.Inverse(new TSMatrix((FP)0.001m, 0, 0, 0, 1, 0, 0, 0, 1)).M11.RawValue);
        Measure("Matrix3 inverse fractional generic", 20000, i => TSMatrix.Inverse(new TSMatrix((FP)0.001m, FP.FromRaw(1), 0, 0, 1, 0, 0, 0, 1)).M11.RawValue);
        var dense3 = new TSMatrix((FP)1.125m,(FP)0.25m,(FP)(-0.125m),(FP)0.375m,(FP)1.5m,(FP)0.0625m,(FP)(-0.25m),(FP)0.125m,(FP)1.25m);
        var dense4 = new TSMatrix4x4((FP)1.125m,(FP)0.25m,(FP)(-0.125m),(FP)0.5m,(FP)0.375m,(FP)1.5m,(FP)0.0625m,(FP)0.25m,(FP)(-0.25m),(FP)0.125m,(FP)1.25m,(FP)(-0.5m),(FP)0.0625m,(FP)0.125m,(FP)0.25m,(FP)1.5m);
        Measure("Matrix3 fractional dense", 20000, i => TSMatrix.Inverse(dense3).M11.RawValue);
        Measure("Matrix4 fractional dense", 20000, i => TSMatrix4x4.Inverse(dense4).M11.RawValue);
        Measure("Matrix4 inverse", 20000, i => TSMatrix4x4.Inverse(TSMatrix4x4.Identity).M11.RawValue);
        Measure("Matrix4 inverse integer general", 20000, i => TSMatrix4x4.Inverse(new TSMatrix4x4(1,2,3,0, 0,1,4,0, 5,6,0,0, 3,1,2,1)).M11.RawValue);
        Console.WriteLine("Checksum: " + checksum);
    }
}
