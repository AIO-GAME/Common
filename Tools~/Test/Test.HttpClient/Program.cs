using System;
using System.Threading.Tasks;
using AIO;

public class Program
{
    public static DateTime TimestampStart = DateTime.UtcNow;
    public static DateTime TimestampStop = DateTime.UtcNow;
    public static long TotalErrors;
    public static long TotalBytes;
    public static long TotalMessages;

    static async Task<int> Main(string[] args)
    {
        if (args.Length != 2)
        {
            Console.Error.WriteLine("Usage: Test.HttpClient <url> <output-file>");
            return 2;
        }

        await AHelper.Http.DownloadAsync(args[0], args[1]);
        return 0;
    }
}
