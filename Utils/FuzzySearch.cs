using System;
using System.Collections.Generic;
using System.Linq;

namespace DesktopFrance.Utils
{
    /// <summary>
    /// 提供模糊搜索功能的工具类
    /// </summary>
    public static class FuzzySearch
    {
        /// <summary>
        /// 执行模糊搜索
        /// </summary>
        /// <param name="pattern">搜索模式</param>
        /// <param name="text">要搜索的文本</param>
        /// <returns>匹配得分，越高表示匹配度越高</returns>
        public static double Search(string pattern, string text)
        {
            if (string.IsNullOrEmpty(pattern) || string.IsNullOrEmpty(text))
                return 0.0;

            // 转换为小写以进行不区分大小写的比较
            pattern = pattern.ToLower();
            text = text.ToLower();

            // 精确匹配得分最高
            if (text.Equals(pattern))
                return 1.0;

            // 检查是否包含完整的搜索词
            if (text.Contains(pattern))
                return 0.9;

            // 计算模糊匹配得分
            return CalculateFuzzyScore(pattern, text);
        }

        /// <summary>
        /// 计算模糊匹配得分
        /// </summary>
        /// <param name="pattern">搜索模式</param>
        /// <param name="text">要搜索的文本</param>
        /// <returns>匹配得分</returns>
        private static double CalculateFuzzyScore(string pattern, string text)
        {
            int patternLength = pattern.Length;
            int textLength = text.Length;

            // 创建动态规划表
            int[,] dp = new int[patternLength + 1, textLength + 1];

            // 初始化第一行和第一列
            for (int i = 0; i <= patternLength; i++)
                dp[i, 0] = i;

            for (int j = 0; j <= textLength; j++)
                dp[0, j] = j;

            // 填充动态规划表
            for (int i = 1; i <= patternLength; i++)
            {
                for (int j = 1; j <= textLength; j++)
                {
                    if (pattern[i - 1] == text[j - 1])
                    {
                        dp[i, j] = dp[i - 1, j - 1]; // 字符匹配，无需额外操作
                    }
                    else
                    {
                        // 取三个操作中的最小值：插入、删除、替换
                        dp[i, j] = 1 + Math.Min(Math.Min(dp[i - 1, j], dp[i, j - 1]), dp[i - 1, j - 1]);
                    }
                }
            }

            // 计算相似度得分 (0-1之间)
            int maxLen = Math.Max(patternLength, textLength);
            double similarity = 1.0 - (double)dp[patternLength, textLength] / maxLen;

            // 如果相似度为负数，则返回0
            return Math.Max(0.0, similarity);
        }

        /// <summary>
        /// 对结果进行排序，按匹配度降序排列，并去除重复项
        /// </summary>
        /// <param name="pattern">搜索模式</param>
        /// <param name="items">要搜索的项目列表</param>
        /// <param name="getTextFunc">获取项目文本的函数</param>
        /// <returns>按匹配度排序的去重项目列表</returns>
        public static IEnumerable<T> SearchAndSort<T>(string pattern, IEnumerable<T> items, Func<T, string> getTextFunc)
        {
            if (string.IsNullOrEmpty(pattern))
                return items;

            return items
                .Select(item => new { Item = item, Score = Search(pattern, getTextFunc(item)) })
                .Where(x => x.Score > 0.1) // 只返回得分高于阈值的项目
                .OrderByDescending(x => x.Score)
                .Select(x => x.Item)
                .Distinct(); // 去除重复项
        }
    }
}