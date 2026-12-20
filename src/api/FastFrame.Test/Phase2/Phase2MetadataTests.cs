using FastFrame.Infrastructure.Module;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;

namespace FastFrame.Test
{
    /// <summary>
    /// 阶段二可离线验证的修复回归(M1)
    /// </summary>
    [TestClass]
    public class Phase2MetadataTests
    {
        /// <summary>
        /// P-05：规则变化必须改变元数据版本(ETag)
        /// </summary>
        [TestMethod]
        public void MetadataVersion_ChangesWhenRulesChange()
        {
            var fields = new List<ModuleFieldStrut>
            {
                new()
                {
                    Name = "Name",
                    Type = "String",
                    Rules = [new ModuleFieldRule("required")]
                }
            };

            var before = MetadataVersion.Compute("dept", fields);

            fields[0].Rules = [new ModuleFieldRule("stringLength", "1", "20")];

            var after = MetadataVersion.Compute("dept", fields);

            Assert.AreNotEqual(before, after);
        }

        /// <summary>
        /// P-08：If-None-Match 单头多值/弱标签/星号/大小写
        /// </summary>
        [TestMethod]
        public void ETagMatcher_MatchesMultiValueWeakTagAndStar()
        {
            Assert.IsTrue(ETagMatcher.Matches("\"other\", W/\"v1\"", "v1"));
            Assert.IsTrue(ETagMatcher.Matches("*", "v1"));
            Assert.IsTrue(ETagMatcher.Matches("\"V1\"", "v1"));
            Assert.IsFalse(ETagMatcher.Matches("\"other\", \"v2\"", "v1"));
        }
    }
}
