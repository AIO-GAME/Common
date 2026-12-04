using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using Newtonsoft.Json;
using AIO.PY4N;

namespace AIO
{
    class MyClass<T>
        where T : class, new()
    {
    }

    class MyClass1<T>
        where T : struct
    {
    }

    public class Message
    {
        public string message;
        public int code;

        public Data data;
        public long serverTime;

        public class Data
        {
            public string request_id;
            public string conversation_id;
        }
    }

    public class Message2
    {
        public string message;
        public int code;
        public Data data;
        public long serverTime;

        public class Data
        {
            public string answer;
        }
    }

    class Program
    {
        private static void Main(string[] args)
        {
            Test();
            Console.Read();
        }

        [AttributeUsage(AttributeTargets.Parameter)]
        private class PAttribute : Attribute
        {
        }

        public class TA
        {
            public int a;

            public TA(int b = 0)
            {
                a = b;
            }

            public sealed override string ToString()
            {
                return a.ToString();
            }

            public sealed override int GetHashCode()
            {
                return a.GetHashCode();
            }

            public sealed override bool Equals(object obj)
            {
                if (obj is TA v)
                {
                    return a == v.a;
                }

                return false;
            }
        }

        private static void LoadAsset()
        {
            Console.WriteLine("11111111111111111".GetHashCode());
        }

        private static void LoadAsset1()
        {
            Console.WriteLine("222222222222222");
        }

        private class MyClass
        {
            /// <summary>
            ///  领奖状态(0-待领奖 1-已领奖)
            /// </summary>
            public int DrawState;

            /// <summary>
            /// 任务状态(0-待完成 1-已完成)
            /// </summary>
            public int FinishState;

            public int TaskId;
        }

        private static async void Test1()
        {
            var handle = AHandle.Http.Create("http://172.16.0.135:21203/chat/create-conversation");
            handle.TimeOut = 10000;
            var stop = new System.Diagnostics.Stopwatch();
            stop.Start();
            var temp = await handle.GetAsync();
            stop.Stop();
            Console.WriteLine("请求耗时:" + stop.ElapsedMilliseconds);
            var data = JsonConvert.DeserializeObject<Message>(temp);

            var question = "怎么养成良好的学习习惯";
            var url = "http://172.16.0.135:21203/chat/query?cId=" + data.data.conversation_id + "&question=" + question;
            var handle2 = AHandle.Http.Create(url);
            handle2.TimeOut = 10000;
            var stop2 = new System.Diagnostics.Stopwatch();
            stop2.Start();
            var temp2 = await handle2.GetAsync();
            stop2.Stop();
            var data2 = AHelper.Json.Deserialize<Message2>(temp2);

            var index2 = 0;
            foreach (var VARIABLE in data2.data.answer)
            {
                index2++;
            }

            Console.WriteLine("请求耗时:" + stop2.ElapsedMilliseconds + "文本长度:" + index2);
            Console.WriteLine(data2.data.answer);
        }

        /// <summary>
        /// 常见女性名字字（可扩展）
        /// </summary>
        public static readonly List<char> ChineseFemaleNames = new List<char>
        {
            '芳', '娜', '静', '丽', '敏', '燕', '娟', '雪', '艳', '梅',
            '婷', '慧', '琳', '欣', '佳', '玉', '彤', '怡', '诗', '露',
            "宝", "璐", "璇", "珊", "莹", "瑶", "晴", "倩", '璇', '珊',
            '蓉', '晴', '婧', '妍'
        };

        /// <summary>
        /// 生僻字名字库（适用于男女）
        /// </summary>
        public static readonly List<char> ChineseRareNameChars = new List<char>
        {
            '昉', '珧', '颉', '祎', '潞', '泷', '沣', '骐', '珺', '琛',
            '峤', '飏', '忻', '杼', '晗', '卿', '煦', '翊', '嵘', '濡',
            '槿', '荻', '澹', '蓁', '忪', '郗', '茈', '暄', '翎', '羲'
        };

        private static void Test()
        {
        }

        public class ComparerA : IComparer<int>
        {
            public int Compare(int x, int y)
            {
                return x.CompareTo(y);
            }
        }

        public class ComparerB : IComparer<int>
        {
            public int Compare(int x, int y)
            {
                return y.CompareTo(x);
            }
        }
    }
}