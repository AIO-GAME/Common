#region

using System.Collections.Generic;

#endregion

namespace AIO
{
    partial class ExtendIList
    {
        /// <summary>
        /// 随机打乱集合
        /// </summary>
        /// <typeparam name="T">集合类型</typeparam>
        /// <param name="array">集合</param>
        public static void Disrupt<T>(this IList<T> array)
        {
            if (array == null) throw new System.ArgumentNullException(nameof(array));
            for (int i = array.Count - 1; i > 0; i--)
            {
                int index = AHelper.Random.RandInt32(0, i + 1);
                if (index == i) continue;
                T tmp        = array[i];
                array[i]     = array[index];
                array[index] = tmp;
            }
        }
    }
}
