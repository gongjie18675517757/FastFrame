using FastFrame.Infrastructure.Module;
using System.Collections.Generic;

namespace FastFrame.Application.Validation
{
    /// <summary>
    /// 规则上下文
    /// </summary>
    public class RuleContext
    {
        public string Module { get; set; }

        public ModuleFieldStrut Field { get; set; }

        public ModuleFieldRule Rule { get; set; }

        public object Value { get; set; }
    }

    /// <summary>
    /// 业务自定义规则扩展点
    /// </summary>
    public interface IRuleHandler
    {
        /// <summary>
        /// 规则名(不区分大小写)
        /// </summary>
        string RuleName { get; }

        /// <summary>
        /// 执行校验，通过返回null
        /// </summary>
        ValidationError Validate(RuleContext context);
    }

    /// <summary>
    /// 内置规则处理器(Required/StringLength/Range)
    /// </summary>
    public class BuiltInRuleHandlers
    {
        /// <summary>
        /// 默认启用的规则集合
        /// </summary>
        public static readonly IReadOnlyCollection<string> DefaultRuleNames =
            new HashSet<string>(System.StringComparer.OrdinalIgnoreCase) { "required", "stringlength", "range" };
    }
}
