using System;
using System.Collections.Generic;

namespace FastFrame.Infrastructure.Audit
{
    /// <summary>
    /// 审计配置约定
    /// </summary>
    public static class AuditOptions
    {
        /// <summary>
        /// 敏感字段黑名单(包含即脱敏)
        /// </summary>
        private static readonly string[] sensitiveKeywords =
        [
            "password",
            "encryptionkey",
            "secret",
            "token",
            "privatekey"
        ];

        /// <summary>
        /// 是否敏感字段
        /// </summary>
        public static bool IsSensitive(string fieldName)
        {
            if (string.IsNullOrWhiteSpace(fieldName))
                return false;

            foreach (var keyword in sensitiveKeywords)
                if (fieldName.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                    return true;

            return false;
        }

        /// <summary>
        /// 敏感值脱敏
        /// </summary>
        public static string MaskIfSensitive(string fieldName, string value)
        {
            return IsSensitive(fieldName) ? "***" : value;
        }

        /// <summary>
        /// 值转字符串(限制长度)
        /// </summary>
        public static string ToText(object value, int maxLength = 4000)
        {
            if (value == null)
                return null;

            var text = value switch
            {
                DateTime dateTime => dateTime.ToString("yyyy-MM-dd HH:mm:ss"),
                DateTimeOffset dateTimeOffset => dateTimeOffset.ToString("yyyy-MM-dd HH:mm:ss"),
                bool boolean => boolean ? "true" : "false",
                _ => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)
            };

            if (text != null && text.Length > maxLength)
                text = text[..maxLength];

            return text;
        }
    }
}
