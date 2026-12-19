using FastFrame.Infrastructure;
using FastFrame.Infrastructure.Module;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace FastFrame.Application.Validation
{
    /// <summary>
    /// 服务端规则引擎：合并特性规则与FieldRuleMeta规则，默认只执行Required/StringLength/Range
    /// </summary>
    public class RuleEngine(IServiceProvider loader) : IRuleEngine
    {
        private static readonly BindingFlags propertyFlags =
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase;

        public bool IsEnabled(string module)
        {
            if (string.IsNullOrWhiteSpace(module))
                return false;

            var configuration = loader.GetService<IConfiguration>();
            if (configuration == null)
                return false;

            /*白名单默认为空=全关*/
            return configuration
                .GetSection("Feature:ServerValidation:Modules")
                .GetChildren()
                .Select(v => v.Value)
                .Any(v => string.Equals(v, module, StringComparison.OrdinalIgnoreCase));
        }

        public async Task ValidateAsync(string module, object values, RulePhase phase)
        {
            await Task.CompletedTask;

            if (values == null || !IsEnabled(module))
                return;

            var moduleExportProvider = loader.GetService<IModuleExportProvider>();
            var moduleStruct = moduleExportProvider?.GetModuleStruts(module);
            if (moduleStruct?.FieldInfoStruts == null)
                return;

            var customHandlers = loader.GetServices<IRuleHandler>()
                ?.ToDictionary(v => v.RuleName, StringComparer.OrdinalIgnoreCase)
                ?? new Dictionary<string, IRuleHandler>();

            var errors = new List<ValidationError>();

            foreach (var field in moduleStruct.FieldInfoStruts)
            {
                var rules = field.Rules?.ToList();
                if (rules == null || rules.Count == 0)
                    continue;

                var property = values.GetType().GetProperty(field.Name, propertyFlags);
                if (property == null)
                    continue;

                var value = property.GetValue(values);

                foreach (var rule in rules)
                {
                    if (string.IsNullOrWhiteSpace(rule.RuleName))
                        continue;

                    ValidationError error;
                    if (BuiltInRuleHandlers.DefaultRuleNames.Contains(rule.RuleName))
                    {
                        error = ValidateBuiltIn(field, rule, value);

                        /*覆盖层可自定义提示，未配置时保留内置文案*/
                        if (error != null && !string.IsNullOrWhiteSpace(rule.Message))
                            error = new ValidationError(error.Field, rule.Message);
                    }
                    else if (customHandlers.TryGetValue(rule.RuleName, out var handler))
                        error = handler.Validate(new RuleContext
                        {
                            Module = module,
                            Field = field,
                            Rule = rule,
                            Value = value
                        });
                    else
                        continue;

                    if (error != null)
                        errors.Add(error);
                }
            }

            if (errors.Count > 0)
                throw new ValidationException(errors);
        }

        private static ValidationError ValidateBuiltIn(ModuleFieldStrut field, ModuleFieldRule rule, object value)
        {
            var display = field.Description.IsNullOrWhiteSpace() ? field.Name : field.Description;
            var pars = rule.RulePars ?? Array.Empty<string>();

            switch (rule.RuleName.ToLowerInvariant())
            {
                case "required":
                    if (IsEmpty(value))
                        return new ValidationError(field.Name, $"{display}不能为空");
                    break;

                case "stringlength":
                    if (value is not string str || string.IsNullOrEmpty(str))
                        break;

                    var min = ParseInt(pars, 0);
                    var max = ParseInt(pars, 1);

                    if (max > 0 && str.Length > max)
                        return new ValidationError(field.Name, $"{display}长度不能超过{max}");

                    if (min > 0 && str.Length < min)
                        return new ValidationError(field.Name, $"{display}长度不能少于{min}");
                    break;

                case "range":
                    if (IsEmpty(value))
                        break;

                    var minText = pars.ElementAtOrDefault(0);
                    var maxText = pars.ElementAtOrDefault(1);

                    decimal decimalValue;
                    try
                    {
                        decimalValue = Convert.ToDecimal(value);
                    }
                    catch
                    {
                        return new ValidationError(field.Name, $"{display}不是有效的数值");
                    }

                    if (decimal.TryParse(minText, out var minValue) && decimalValue < minValue)
                        return new ValidationError(field.Name, $"{display}不能小于{minValue}");

                    if (decimal.TryParse(maxText, out var maxValue) && decimalValue > maxValue)
                        return new ValidationError(field.Name, $"{display}不能大于{maxValue}");
                    break;
            }

            return null;
        }

        private static bool IsEmpty(object value)
        {
            if (value == null)
                return true;

            if (value is string str)
                return string.IsNullOrWhiteSpace(str);

            return false;
        }

        private static int ParseInt(string[] pars, int index)
        {
            var text = pars.ElementAtOrDefault(index);
            return int.TryParse(text, out var value) ? value : 0;
        }
    }
}
