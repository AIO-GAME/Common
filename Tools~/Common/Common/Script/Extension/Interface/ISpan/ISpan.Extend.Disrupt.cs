namespace AIO
{
    partial class ExtendISpan
    {
        /// <summary>
        /// 随机打乱数组
        /// </summary>
        /// <typeparam name="T">数组类型</typeparam>
        /// <param name="array">数组</param>
        /// <remarks>
        /// 不重新分配内存 source.<see cref="MRandom{T}"/>
        /// </remarks>
        public static T[] MRandom<T>(this T[] array)
        {
            if (array == null) throw new System.ArgumentNullException(nameof(array));
            for (int i = array.Length - 1; i > 0; i--)
            {
                int index = AHelper.Random.RandInt32(0, i + 1);
                if (index == i) continue;
                (array[i], array[index]) = (array[index], array[i]);
            }

            return array;
        }

        /// <summary>
        /// 随机打乱数组
        /// </summary>
        /// <typeparam name="T">数组类型</typeparam>
        /// <param name="array">数组</param>
        /// <remarks>
        /// 并重新分配内存 source = source.<see cref="Random{T}(T[])"/>
        /// </remarks>
        public static T[] Random<T>(this T[] array)
        {
            if (array == null) throw new System.ArgumentNullException(nameof(array));
            return MRandom((T[])array.Clone());
        }
    }
}
