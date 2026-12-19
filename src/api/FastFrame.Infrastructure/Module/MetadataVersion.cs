using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace FastFrame.Infrastructure.Module
{
    /// <summary>
    /// 元数据版本计算(纯函数，无IO/DI)
    /// </summary>
    public static class MetadataVersion
    {
        /// <summary>
        /// 版本号长度
        /// </summary>
        private const int VersionLength = 16;

        /// <summary>
        /// 计算模块元数据版本：对"模块名 + 字段稳定序列化"做SHA256取前16位
        /// </summary>
        /// <param name="name">模块名</param>
        /// <param name="fields">字段列表</param>
        /// <returns></returns>
        public static string Compute(string name, IEnumerable<ModuleFieldStrut> fields)
        {
            var builder = new StringBuilder();
            builder.Append(name ?? string.Empty).Append('\n');

            foreach (var field in (fields ?? Enumerable.Empty<ModuleFieldStrut>())
                                    .Where(v => v != null)
                                    .OrderBy(v => v.Name, StringComparer.Ordinal))
            {
                builder
                    .Append(field.Name).Append('\u001f')
                    .Append(field.Type).Append('\u001f')
                    .Append(field.DataType).Append('\u001f')
                    .Append(field.Description).Append('\u001f')
                    .Append(field.Hide).Append('\u001f')
                    .Append(field.Readonly).Append('\u001f')
                    .Append(field.Widget).Append('\u001f')
                    .Append(field.OrderVal).Append('\u001f')
                    .Append(field.Permission).Append('\u001f')
                    .Append(field.Relate).Append('\u001f')
                    .Append(field.RelateKeyFieldName).Append('\u001f')
                    .Append(field.RelateIsTree).Append('\u001f')
                    .Append(field.IsRequired).Append('\u001f')
                    .Append(field.Length).Append('\u001f')
                    .Append(field.IsLink).Append('\u001f')
                    .Append(field.EnumItemInfo).Append('\u001f')
                    .Append(string.Join(",", field.GroupNames ?? Array.Empty<string>())).Append('\u001f')
                    .Append(string.Join(",", (field.EnumValues ?? Enumerable.Empty<KeyValuePair<string, string>>())
                                              .Select(v => $"{v.Key}={v.Value}")))
                    .Append('\u001f')
                    /*规则必须参与版本计算，否则只改规则时ETag不变*/
                    .Append(string.Join(",", (field.Rules ?? Enumerable.Empty<ModuleFieldRule>())
                                              .Where(v => v != null)
                                              .OrderBy(v => v.RuleName, StringComparer.Ordinal)
                                              .ThenBy(v => string.Join("|", v.RulePars ?? Array.Empty<string>()), StringComparer.Ordinal)
                                              .Select(v => $"{v.RuleName}={string.Join("|", v.RulePars ?? Array.Empty<string>())}@{v.Message}")))
                    .Append('\n');
            }

            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString()));
            return Convert.ToHexString(hash)[..VersionLength].ToLowerInvariant();
        }
    }
}
