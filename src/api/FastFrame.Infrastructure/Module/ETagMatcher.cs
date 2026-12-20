namespace FastFrame.Infrastructure.Module
{
    /// <summary>
    /// ETag / If-None-Match 匹配(纯函数，便于单测)
    /// </summary>
    public static class ETagMatcher
    {
        /// <summary>
        /// 判断If-None-Match头是否与当前版本匹配
        /// 支持：逗号分隔的多值、W/弱标签、*、大小写不敏感、带/不带双引号
        /// </summary>
        /// <param name="ifNoneMatchValue">单个If-None-Match头值</param>
        /// <param name="version">当前版本</param>
        /// <returns></returns>
        public static bool Matches(string ifNoneMatchValue, string version)
        {
            if (string.IsNullOrWhiteSpace(ifNoneMatchValue) || string.IsNullOrWhiteSpace(version))
                return false;

            foreach (var item in ifNoneMatchValue.Split(','))
            {
                var tag = item.Trim();
                if (tag.Length == 0)
                    continue;

                if (tag == "*")
                    return true;

                if (tag.StartsWith("W/", System.StringComparison.OrdinalIgnoreCase))
                    tag = tag[2..].Trim();

                tag = tag.Trim('"');
                if (tag.Equals(version, System.StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }
    }
}
