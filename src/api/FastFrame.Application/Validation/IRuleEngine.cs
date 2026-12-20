using System.Collections.Generic;

namespace FastFrame.Application.Validation
{
    /// <summary>
    /// 校验阶段
    /// </summary>
    public enum RulePhase
    {
        Create,
        Update,
        Delete,
        Submit
    }

    /// <summary>
    /// 单字段校验错误
    /// </summary>
    public class ValidationError
    {
        public ValidationError(string field, string message)
        {
            Field = field;
            Message = message;
        }

        /// <summary>
        /// 字段名
        /// </summary>
        public string Field { get; }

        /// <summary>
        /// 错误提示
        /// </summary>
        public string Message { get; }
    }

    /// <summary>
    /// 校验失败异常(由ExceptionMiddleware转为400 + Errors)
    /// </summary>
    public class ValidationException : System.Exception
    {
        public ValidationException(IEnumerable<ValidationError> errors) : base(BuildMessage(errors))
        {
            Errors = new List<ValidationError>(errors);
        }

        /// <summary>
        /// 字段级错误
        /// </summary>
        public IReadOnlyList<ValidationError> Errors { get; }

        private static string BuildMessage(IEnumerable<ValidationError> errors)
        {
            var list = new List<string>();
            foreach (var item in errors)
                list.Add($"{item.Field}:{item.Message}");

            return list.Count == 0 ? "数据校验未通过" : $"数据校验未通过({string.Join(";", list)})";
        }
    }

    /// <summary>
    /// 规则执行引擎
    /// </summary>
    public interface IRuleEngine
    {
        /// <summary>
        /// 模块是否开启服务端校验
        /// </summary>
        bool IsEnabled(string module);

        /// <summary>
        /// 校验入参，失败抛ValidationException
        /// </summary>
        System.Threading.Tasks.Task ValidateAsync(string module, object values, RulePhase phase);
    }
}
