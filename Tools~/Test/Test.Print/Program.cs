using System;
using System.IO;
using System.Text;

namespace AIO
{
    // class MyClass : IPoolable
    // {
    //     public int _data;
    //
    //     public void Dispose() => this.Free();
    //
    //     public void Initialize()
    //     {
    //         _data = 0;
    //         Console.WriteLine($"MyClass Initialized ");
    //     }
    //
    //     public void Reset()
    //     {
    //         _data = 0;
    //         Console.WriteLine($"MyClass Reset");
    //     }
    // }

    class Program
    {
        static void Main(string[] args)
        {
            var bytes = File.ReadAllBytes(@"C:\Users\xinan\Desktop\Lua3.lua");
            // 转化为文本
            var text = Encoding.UTF8.GetString(bytes);

            Console.Read();
        }
    }
}