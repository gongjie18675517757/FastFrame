namespace FastFrame.Infrastructure.Module
{
    /// <summary>
    /// 模块字段验证规则
    /// </summary>
    public class ModuleFieldRule
    {
        public ModuleFieldRule(string ruleName, params string[] rulePars)
        {
            RuleName = ruleName;
            RulePars = rulePars;
        }

        public string RuleName { get; }

        public string[] RulePars { get; }

        /// <summary>
        /// 自定义错误信息(为空时使用内置提示)
        /// </summary>
        public string Message { get; set; }
    } 
}
