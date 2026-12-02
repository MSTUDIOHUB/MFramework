using System;
using System.Collections.Generic;

namespace MFramework
{
    /// <summary>
    /// 为 <see cref="IMRandomSource"/> 提供独立游戏常用的单精度浮点、概率判定、列表抽取与洗牌扩展。
    /// </summary>
    /// <remarks>
    /// 这些方法完全构建在 <see cref="IMRandomSource"/> 已有基础抽样之上，不改变 <see cref="MRandom"/> 的底层算法与状态格式版本。
    /// </remarks>
    public static class MRandomExtensions
    {
        private const float FloatUnit = 1f / 16777216f; // 1 / 2^24

        /// <summary>取得 [0, 1) 区间内均匀分布的单精度浮点数，不会返回 1。</summary>
        /// <param name="random">随机源实例。</param>
        /// <returns>范围为 [0, 1) 的单精度浮点数。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="random"/> 为 null。</exception>
        public static float NextFloat(this IMRandomSource random)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            return (random.NextUInt() >> 8) * FloatUnit;
        }

        /// <summary>取得指定区间内的单精度浮点数。</summary>
        /// <param name="random">随机源实例。</param>
        /// <param name="minInclusive">包含的下界，必须为有限数值。</param>
        /// <param name="maxExclusive">上界，必须为有限数值且大于或等于下界。</param>
        /// <returns>插值得到的单精度浮点数。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="random"/> 为 null。</exception>
        /// <exception cref="ArgumentOutOfRangeException">边界为非有限数值，或上界小于下界。</exception>
        public static float NextFloat(this IMRandomSource random, float minInclusive, float maxExclusive)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            if (float.IsNaN(minInclusive) || float.IsInfinity(minInclusive))
            {
                throw new ArgumentOutOfRangeException(nameof(minInclusive), "浮点数下界必须为有限数值。");
            }

            if (float.IsNaN(maxExclusive) || float.IsInfinity(maxExclusive) || maxExclusive < minInclusive)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "浮点数上界必须为有限数值，且不能小于下界。");
            }

            if (minInclusive == maxExclusive)
            {
                random.NextUInt();
                return minInclusive;
            }

            float t = random.NextFloat();
            return (float)(minInclusive + ((double)maxExclusive - minInclusive) * t);
        }

        /// <summary>以 50% 概率返回布尔值。</summary>
        /// <param name="random">随机源实例。</param>
        /// <returns>均匀随机布尔值。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="random"/> 为 null。</exception>
        public static bool NextBool(this IMRandomSource random)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            return (random.NextUInt() & 1U) != 0U;
        }

        /// <summary>按给定概率判定事件是否命中（适合暴击、掉落等百分比判定）。</summary>
        /// <param name="random">随机源实例。</param>
        /// <param name="probability">命中概率：小于等于 0 必定不命中，大于等于 1 必定命中；为保持确定性流步进，始终消耗一次抽样。</param>
        /// <returns>命中时返回 <see langword="true"/>。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="random"/> 为 null。</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="probability"/> 为 NaN。</exception>
        public static bool Chance(this IMRandomSource random, float probability)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            if (float.IsNaN(probability))
            {
                throw new ArgumentOutOfRangeException(nameof(probability), "概率参数不能为 NaN。");
            }

            float sample = random.NextFloat();
            if (probability <= 0f)
            {
                return false;
            }

            if (probability >= 1f)
            {
                return true;
            }

            return sample < probability;
        }

        /// <summary>从非空只读列表中均匀随机抽取一个元素。</summary>
        /// <typeparam name="T">元素类型。</typeparam>
        /// <param name="random">随机源实例。</param>
        /// <param name="items">候选元素列表，不能为 null 或空列表。</param>
        /// <returns>抽中的元素。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="random"/> 或 <paramref name="items"/> 为 null。</exception>
        /// <exception cref="ArgumentException"><paramref name="items"/> 为空列表。</exception>
        public static T Pick<T>(this IMRandomSource random, IReadOnlyList<T> items)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            if (items == null)
            {
                throw new ArgumentNullException(nameof(items));
            }

            if (items.Count == 0)
            {
                throw new ArgumentException("候选列表不能为空。", nameof(items));
            }

            return items[random.NextInt(items.Count)];
        }

        /// <summary>使用 Fisher-Yates 洗牌算法对列表进行原地均匀打乱。</summary>
        /// <typeparam name="T">元素类型。</typeparam>
        /// <param name="random">随机源实例。</param>
        /// <param name="list">要原地打乱的列表。</param>
        /// <exception cref="ArgumentNullException"><paramref name="random"/> 或 <paramref name="list"/> 为 null。</exception>
        public static void Shuffle<T>(this IMRandomSource random, IList<T> list)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            if (list == null)
            {
                throw new ArgumentNullException(nameof(list));
            }

            for (int i = list.Count - 1; i > 0; i--)
            {
                int swapIndex = random.NextInt(i + 1);
                T temp = list[i];
                list[i] = list[swapIndex];
                list[swapIndex] = temp;
            }
        }
    }
}
