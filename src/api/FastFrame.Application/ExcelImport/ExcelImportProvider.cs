using FastFrame.Application.ExcelExport;
using FastFrame.Application.Validation;
using FastFrame.Database;
using FastFrame.Entity;
using FastFrame.Entity.Basis;
using FastFrame.Infrastructure;
using FastFrame.Infrastructure.Module;
using FastFrame.Repository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OfficeOpenXml;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading.Tasks;

namespace FastFrame.Application.ExcelImport
{
    /// <summary>
    /// Excel导入：复用导出列定义，逐行校验，批量事务写入
    /// </summary>
    public class ExcelImportProvider(IServiceProvider loader,
                                     IModuleExportProvider moduleExportProvider,
                                     IExcelExportProvider excelExportProvider,
                                     IEnumItemProvider enumItemProvider,
                                     IConfiguration configuration) : IImportProvider
    {
        /// <summary>
        /// 单次导入最大行数
        /// </summary>
        private const int MaxImportRows = 5000;

        /// <summary>
        /// 每批写入行数
        /// </summary>
        private const int BatchSize = 500;

        /// <summary>
        /// 最多返回的错误条数
        /// </summary>
        private const int MaxErrorCount = 200;

        private static readonly BindingFlags propertyFlags =
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase;

        public async Task<byte[]> GenerateTemplateAsync(string module)
        {
            var context = Resolve(module, requireEnabled: true);
            var method = GetCoreMethod(nameof(GenerateTemplateCoreAsync), context.DtoType);
            return await (Task<byte[]>)method.Invoke(this, [context.ModuleStruct])!;
        }

        public async Task<ImportResult> ImportAsync(string module, Stream stream, bool skipErrorRows)
        {
            var context = Resolve(module, requireEnabled: true);
            var method = GetCoreMethod(nameof(ImportCoreAsync), context.DtoType);
            return await (Task<ImportResult>)method.Invoke(this, [context.ModuleStruct, stream, skipErrorRows])!;
        }

        private static MethodInfo GetCoreMethod(string name, Type dtoType)
        {
            return typeof(ExcelImportProvider)
                .GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!
                .MakeGenericMethod(dtoType);
        }

        private (Type EntityType, Type DtoType, ModuleStruct ModuleStruct) Resolve(string module, bool requireEnabled)
        {
            if (string.IsNullOrWhiteSpace(module))
                throw new MsgException("模块不能为空");

            if (!TypeManger.TryGetType(module, out var entityType))
                throw new MsgException($"模块{module}不存在");

            var moduleStruct = moduleExportProvider.GetModuleStruts(entityType.Name);
            if (moduleStruct == null)
                throw new MsgException($"模块{module}缺少元数据");

            if (requireEnabled && !IsEnabled(entityType.Name))
                throw new MsgException($"模块{moduleStruct.Name}未开启Excel导入");

            var dtoType = ResolveDtoType(entityType);
            if (dtoType == null)
                throw new MsgException($"模块{moduleStruct.Name}缺少DTO定义，不支持导入");

            return (entityType, dtoType, moduleStruct);
        }

        private bool IsEnabled(string moduleName)
        {
            if (!string.Equals(configuration?["Feature:ExcelImport:Enabled"], "true", StringComparison.OrdinalIgnoreCase))
                return false;

            return configuration
                .GetSection("Feature:ExcelImport:Modules")
                .GetChildren()
                .Select(v => v.Value)
                .Any(v => string.Equals(v, moduleName, StringComparison.OrdinalIgnoreCase));
        }

        private static Type ResolveDtoType(Type entityType)
        {
            var dtoInterface = typeof(IDto<>).MakeGenericType(entityType);
            var candidates = typeof(IDto).Assembly
                .GetTypes()
                .Where(v => v.IsClass && !v.IsAbstract && dtoInterface.IsAssignableFrom(v))
                .ToList();

            return candidates.FirstOrDefault(v => v.Name.Equals($"{entityType.Name}Dto", StringComparison.Ordinal))
                ?? candidates.FirstOrDefault();
        }

        private async Task<byte[]> GenerateTemplateCoreAsync<TDto>(ModuleStruct moduleStruct) where TDto : class, IDto, new()
        {
            var columns = await GetColumnsAsync<TDto>();
            var fields = moduleStruct.FieldInfoStruts.ToDictionary(v => v.Name, StringComparer.OrdinalIgnoreCase);

            using var package = new ExcelPackage();

            var sheet = package.Workbook.Worksheets.Add("数据");
            for (var i = 0; i < columns.Count; i++)
            {
                var cell = sheet.Cells[1, i + 1];
                cell.Value = columns[i].Title;
                cell.Style.Font.Bold = true;

                if (fields.TryGetValue(columns[i].Name, out var field) && field.IsRequired)
                    cell.Style.Font.Color.SetColor(System.Drawing.Color.Red);

                sheet.Column(i + 1).Width = Math.Min(30, Math.Max(12, (columns[i].Title?.Length ?? 8) * 2));
            }

            if (columns.Count > 0)
            {
                sheet.Cells[1, 1, 1, columns.Count].AutoFilter = true;
                sheet.View.FreezePanes(2, 1);
            }

            /*示例页：避免示例行被当成数据导入*/
            var sampleSheet = package.Workbook.Worksheets.Add("示例");
            var descSheet = package.Workbook.Worksheets.Add("说明");
            descSheet.Cells[1, 1].Value = "字段名";
            descSheet.Cells[1, 2].Value = "列标题";
            descSheet.Cells[1, 3].Value = "必填";
            descSheet.Cells[1, 4].Value = "类型";
            descSheet.Cells[1, 5].Value = "说明";

            var rowIndex = 2;
            foreach (var column in columns)
            {
                sampleSheet.Cells[1, rowIndex - 1].Value = column.Title;
                sampleSheet.Cells[2, rowIndex - 1].Value = "示例";

                fields.TryGetValue(column.Name, out var field);
                descSheet.Cells[rowIndex, 1].Value = column.Name;
                descSheet.Cells[rowIndex, 2].Value = column.Title;
                descSheet.Cells[rowIndex, 3].Value = field?.IsRequired == true ? "是" : "否";
                descSheet.Cells[rowIndex, 4].Value = field?.Type;
                descSheet.Cells[rowIndex, 5].Value = field?.Description;
                rowIndex++;
            }

            descSheet.Cells[1, 1, 1, 5].Style.Font.Bold = true;
            descSheet.Column(1).Width = 24;
            descSheet.Column(2).Width = 20;
            descSheet.Column(5).Width = 40;

            return package.GetAsByteArray();
        }

        private async Task<ImportResult> ImportCoreAsync<TDto>(ModuleStruct moduleStruct, Stream stream, bool skipErrorRows)
            where TDto : class, IDto, new()
        {
            var columns = await GetColumnsAsync<TDto>();
            if (columns.Count == 0)
                throw new MsgException("该模块没有可导入的列");

            EnsureUniqueTitles(columns);

            using var package = new ExcelPackage(stream);
            var sheet = package.Workbook.Worksheets.FirstOrDefault();
            if (sheet?.Dimension == null)
                throw new MsgException("Excel内容为空");

            var headerMap = ReadHeader(sheet, columns);
            var fields = moduleStruct.FieldInfoStruts.ToDictionary(v => v.Name, StringComparer.OrdinalIgnoreCase);

            var enumItemCache = new Dictionary<int, IReadOnlyDictionary<int, string>>();
            var relateCache = new Dictionary<string, RelatedLookup>(StringComparer.OrdinalIgnoreCase);

            var result = new ImportResult();
            var dtoItems = new List<(TDto Dto, int Row)>();
            var ruleEngine = loader.GetService<IRuleEngine>();

            for (var row = 2; row <= sheet.Dimension.End.Row; row++)
            {
                var rowCells = new Dictionary<string, (string Text, object Raw)>(StringComparer.OrdinalIgnoreCase);
                var hasValue = false;

                foreach (var column in columns)
                {
                    var cell = sheet.Cells[row, headerMap[column.Title]];
                    var text = cell.Text?.Trim();
                    if (!string.IsNullOrEmpty(text))
                        hasValue = true;

                    rowCells[column.Name] = (text, cell.Value);
                }

                /*整行为空则跳过*/
                if (!hasValue)
                    continue;

                result.Total++;

                if (result.Total > MaxImportRows)
                    throw new MsgException($"一次最多导入 {MaxImportRows} 行");

                var dto = new TDto();
                var rowErrors = new List<ImportError>();

                foreach (var column in columns)
                {
                    fields.TryGetValue(column.Name, out var field);
                    var (text, raw) = rowCells[column.Name];

                    if (string.IsNullOrEmpty(text))
                    {
                        if (field?.IsRequired == true)
                            AddError(rowErrors, row, column.Name, "不能为空");
                        continue;
                    }

                    try
                    {
                        await SetFieldValueAsync(dto, column, field, text, raw, enumItemCache, relateCache);
                    }
                    catch (Exception ex)
                    {
                        AddError(rowErrors, row, column.Name, ex.Message);
                    }
                }

                if (rowErrors.Count == 0 && ruleEngine != null)
                {
                    try
                    {
                        await ruleEngine.ValidateAsync(moduleStruct.Name, dto, RulePhase.Create);
                    }
                    catch (ValidationException ex)
                    {
                        foreach (var item in ex.Errors)
                            AddError(rowErrors, row, item.Field, item.Message);
                    }
                }

                if (rowErrors.Count > 0)
                {
                    result.Failed++;
                    foreach (var item in rowErrors)
                        if (result.Errors.Count < MaxErrorCount)
                            result.Errors.Add(item);
                }
                else
                {
                    dtoItems.Add((dto, row));
                }
            }

            result.Success = dtoItems.Count;

            /*默认任一行有错则整单不写入，Success统一报0避免误导*/
            if (result.Failed > 0 && !skipErrorRows)
            {
                result.Success = 0;
                if (result.Errors.Count < MaxErrorCount)
                    result.Errors.Add(new ImportError
                    {
                        Row = 0,
                        Field = string.Empty,
                        Message = "存在错误行，整单未写入"
                    });
                return result;
            }

            if (dtoItems.Count > 0)
                await SaveAsync(dtoItems, skipErrorRows, result);

            return result;
        }

        private static void AddError(List<ImportError> errors, int row, string field, string message)
        {
            errors.Add(new ImportError { Row = row, Field = field, Message = message });
        }

        private async Task SaveAsync<TDto>(List<(TDto Dto, int Row)> dtoItems, bool skipErrorRows, ImportResult result)
        {
            var serviceType = typeof(ICURDService<>).MakeGenericType(typeof(TDto));
            var service = loader.GetService(serviceType)
                ?? throw new MsgException($"模块{typeof(TDto).Name}没有可用的保存服务");

            var addMethod = serviceType.GetMethod("AddAsync")
                ?? throw new MsgException("保存服务缺少AddAsync方法");

            var dataBase = loader.GetService<DataBase>()
                ?? throw new MsgException("无法获取数据库上下文");

            /*默认整单一个事务，任一批失败全部回滚*/
            if (!skipErrorRows)
            {
                await using var transaction = await dataBase.Database.BeginTransactionAsync();
                try
                {
                    for (var offset = 0; offset < dtoItems.Count; offset += BatchSize)
                    {
                        var batch = dtoItems.Skip(offset).Take(BatchSize).ToList();
                        foreach (var item in batch)
                            await (Task<string>)addMethod.Invoke(service, [item.Dto])!;
                    }

                    await transaction.CommitAsync();
                    result.Success = dtoItems.Count;
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();

                    result.Success = 0;
                    result.Failed = result.Total;
                    if (result.Errors.Count < MaxErrorCount)
                        result.Errors.Add(new ImportError
                        {
                            Row = 0,
                            Field = string.Empty,
                            Message = $"保存失败，整单已回滚：{ex.GetBaseException().Message}"
                        });
                }
                finally
                {
                    /*清理跟踪的实体，避免影响后续操作*/
                    dataBase.ChangeTracker.Clear();
                }

                return;
            }

            /*跳过错误行：按批事务，失败批次不影响已成功批次*/
            var successCount = 0;

            for (var offset = 0; offset < dtoItems.Count; offset += BatchSize)
            {
                var batch = dtoItems.Skip(offset).Take(BatchSize).ToList();

                await using var transaction = await dataBase.Database.BeginTransactionAsync();
                try
                {
                    foreach (var item in batch)
                        await (Task<string>)addMethod.Invoke(service, [item.Dto])!;

                    await transaction.CommitAsync();
                    successCount += batch.Count;
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();

                    result.Failed += batch.Count;
                    if (result.Errors.Count < MaxErrorCount)
                        result.Errors.Add(new ImportError
                        {
                            Row = batch.First().Row,
                            Field = string.Empty,
                            Message = $"本批保存失败：{ex.GetBaseException().Message}"
                        });
                }
                finally
                {
                    dataBase.ChangeTracker.Clear();
                }
            }

            result.Success = successCount;
        }

        private async Task<List<ExcelColumn<TDto>>> GetColumnsAsync<TDto>()
        {
            var columns = new List<ExcelColumn<TDto>>();
            await foreach (var column in excelExportProvider.GenerateExcelColumns<TDto>())
                columns.Add(column);
            return columns;
        }

        private static void EnsureUniqueTitles<TDto>(List<ExcelColumn<TDto>> columns)
        {
            var duplicate = columns
                .GroupBy(v => v.Title, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault(v => v.Count() > 1);

            if (duplicate != null)
                throw new MsgException($"模板列标题重复：{duplicate.Key}");
        }

        private static Dictionary<string, int> ReadHeader<TDto>(ExcelWorksheet sheet, List<ExcelColumn<TDto>> columns)
        {
            var headerMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (var col = 1; col <= sheet.Dimension.End.Column; col++)
            {
                var title = sheet.Cells[1, col].Text?.Trim();
                if (string.IsNullOrEmpty(title))
                    continue;

                if (headerMap.ContainsKey(title))
                    throw new MsgException($"表头重复：{title}");

                headerMap[title] = col;
            }

            var expected = new HashSet<string>(columns.Select(v => v.Title), StringComparer.OrdinalIgnoreCase);
            var missing = columns.Where(v => !headerMap.ContainsKey(v.Title)).Select(v => v.Title).ToList();
            var extra = headerMap.Keys.Where(v => !expected.Contains(v)).ToList();

            if (missing.Count > 0 || extra.Count > 0)
            {
                var message = new List<string>();
                if (missing.Count > 0)
                    message.Add($"缺少列：{string.Join(",", missing)}");
                if (extra.Count > 0)
                    message.Add($"多余列：{string.Join(",", extra)}");
                throw new MsgException($"表头与模板不一致，{string.Join("；", message)}");
            }

            return headerMap;
        }

        private async Task SetFieldValueAsync<TDto>(TDto dto,
                                                    ExcelColumn<TDto> column,
                                                    ModuleFieldStrut field,
                                                    string text,
                                                    object raw,
                                                    Dictionary<int, IReadOnlyDictionary<int, string>> enumItemCache,
                                                    Dictionary<string, RelatedLookup> relateCache)
        {
            /*关联字段：按显示名解析为Id*/
            if (field?.Relate != null)
            {
                if (string.Equals(field.Relate, nameof(Resource), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("文件字段不支持导入");

                var relatedModule = field.Relate.ToLowerInvariant();
                if (!relateCache.TryGetValue(relatedModule, out var lookup))
                {
                    lookup = await BuildRelatedLookupAsync(field.Relate);
                    relateCache[relatedModule] = lookup;
                }

                var id = lookup.Resolve(text);
                SetPropertyValue(dto, field.RelateKeyFieldName, id);
                return;
            }

            /*数据字典*/
            if (field?.EnumItemInfo != null)
            {
                if (!enumItemCache.TryGetValue(field.EnumItemInfo.Value, out var values))
                {
                    values = await enumItemProvider.EnumValues(field.EnumItemInfo.Value);
                    enumItemCache[field.EnumItemInfo.Value] = values;
                }

                var matched = values.Where(v => string.Equals(v.Value, text, StringComparison.OrdinalIgnoreCase)).Select(v => (int?)v.Key).Distinct().ToList();
                if (matched.Count == 0)
                    throw new InvalidOperationException($"数据字典中找不到[{text}]");
                if (matched.Count > 1)
                    throw new InvalidOperationException($"数据字典值[{text}]不唯一");

                SetPropertyValue(dto, column.Name, matched[0]);
                return;
            }

            /*预定义枚举*/
            if (field?.EnumValues != null && field.EnumValues.Any())
            {
                var matched = field.EnumValues
                    .Where(v => string.Equals(v.Value, text, StringComparison.OrdinalIgnoreCase))
                    .Select(v => v.Key)
                    .Distinct()
                    .ToList();

                if (matched.Count == 0 && field.EnumValues.Any(v => string.Equals(v.Key, text, StringComparison.OrdinalIgnoreCase)))
                    matched.Add(field.EnumValues.First(v => string.Equals(v.Key, text, StringComparison.OrdinalIgnoreCase)).Key);

                if (matched.Count == 0)
                    throw new InvalidOperationException($"枚举中找不到[{text}]");
                if (matched.Count > 1)
                    throw new InvalidOperationException($"枚举值[{text}]不唯一");

                SetPropertyValue(dto, column.Name, matched[0]);
                return;
            }

            SetPropertyValue(dto, column.Name, ConvertValue(raw, text, column.Name, dto));
        }

        private async Task<RelatedLookup> BuildRelatedLookupAsync(string relatedModule)
        {
            if (!TypeManger.TryGetType(relatedModule, out var entityType))
                throw new MsgException($"关联模块{relatedModule}不存在");

            var instance = Activator.CreateInstance(entityType)
                ?? throw new MsgException($"关联模块{relatedModule}无法实例化");

            var expression = entityType
                .GetMethod("GetBuildExpression", Type.EmptyTypes)?
                .Invoke(instance, null) as LambdaExpression
                ?? throw new MsgException($"关联模块{relatedModule}不支持按名称解析");

            var repositoryType = typeof(IRepository<>).MakeGenericType(entityType);
            var repository = loader.GetService(repositoryType)
                ?? throw new MsgException($"关联模块{relatedModule}没有仓储");

            var queryable = repositoryType.GetProperty("Queryable")!.GetValue(repository) as IQueryable
                ?? throw new MsgException($"关联模块{relatedModule}无法查询");

            var selectMethod = typeof(Queryable)
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(v => v.Name == nameof(Queryable.Select) && v.GetParameters().Length == 2)
                .Single(v => v.GetParameters()[1].ParameterType.GetGenericArguments()[0].GetGenericArguments().Length == 2)
                .MakeGenericMethod(entityType, typeof(IViewModel));

            var projected = (IQueryable<IViewModel>)selectMethod.Invoke(null, [queryable, expression])!;
            var list = await projected.ToListAsync();

            return new RelatedLookup(list);
        }

        private static object ConvertValue(object raw, string text, string columnName, object dto)
        {
            var property = dto.GetType().GetProperty(columnName, propertyFlags)
                ?? throw new InvalidOperationException($"DTO缺少字段[{columnName}]");

            return ConvertValue(raw, text, property.PropertyType);
        }

        private static object ConvertValue(object raw, string text, Type propertyType)
        {
            var targetType = Nullable.GetUnderlyingType(propertyType) ?? propertyType;

            /*数组：按逗号/分号拆分*/
            if (targetType.IsArray || (targetType.IsGenericType && targetType.GetGenericTypeDefinition() == typeof(IEnumerable<>)))
            {
                var elementType = targetType.IsArray
                    ? targetType.GetElementType()!
                    : targetType.GetGenericArguments()[0];

                var parts = text.Split([',', ';', '，', '；'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var array = Array.CreateInstance(elementType, parts.Length);
                for (var i = 0; i < parts.Length; i++)
                    array.SetValue(ConvertScalar(parts[i], elementType), i);
                return array;
            }

            return ConvertScalar(raw, text, targetType);
        }

        private static object ConvertScalar(string text, Type targetType)
        {
            return ConvertScalar(null, text, targetType);
        }

        private static object ConvertScalar(object raw, string text, Type targetType)
        {
            if (targetType == typeof(string))
                return text;

            if (targetType == typeof(bool))
            {
                if (raw is bool booleanRaw)
                    return booleanRaw;

                return text switch
                {
                    "是" or "true" or "True" or "TRUE" or "1" or "Y" or "y" => true,
                    "否" or "false" or "False" or "FALSE" or "0" or "N" or "n" => false,
                    _ => throw new InvalidOperationException($"值[{text}]不是有效的布尔值")
                };
            }

            if (targetType.IsEnum)
            {
                if (Enum.TryParse(targetType, text, true, out var enumValue))
                    return enumValue;
                throw new InvalidOperationException($"值[{text}]不是有效的枚举值");
            }

            if (targetType == typeof(DateTime))
            {
                if (raw is DateTime dateTimeRaw)
                    return dateTimeRaw;
                if (DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, out var dateTime))
                    return dateTime;
                throw new InvalidOperationException($"值[{text}]不是有效的日期时间");
            }

            if (targetType == typeof(DateOnly))
            {
                if (DateOnly.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, out var dateOnly))
                    return dateOnly;
                throw new InvalidOperationException($"值[{text}]不是有效的日期");
            }

            if (targetType == typeof(TimeOnly))
            {
                if (TimeOnly.TryParse(text, CultureInfo.CurrentCulture, out var timeOnly))
                    return timeOnly;
                throw new InvalidOperationException($"值[{text}]不是有效的时间");
            }

            try
            {
                var rawValue = raw != null && !(raw is string) ? raw : text;
                return Convert.ChangeType(rawValue, targetType, CultureInfo.InvariantCulture);
            }
            catch
            {
                throw new InvalidOperationException($"值[{text}]无法转换为{targetType.Name}");
            }
        }

        private static void SetPropertyValue(object target, string propertyName, object value)
        {
            var property = target.GetType().GetProperty(propertyName, propertyFlags)
                ?? throw new InvalidOperationException($"DTO缺少字段[{propertyName}]");

            if (!property.CanWrite)
                throw new InvalidOperationException($"DTO字段[{propertyName}]不可写");

            if (value == null)
            {
                property.SetValue(target, null);
                return;
            }

            var targetType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            if (value.GetType() == targetType || property.PropertyType.IsInstanceOfType(value))
            {
                property.SetValue(target, value);
                return;
            }

            property.SetValue(target, Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// 关联名称 → Id 查找(重名视为歧义)
        /// </summary>
        private sealed class RelatedLookup
        {
            private readonly Dictionary<string, string> map = new(StringComparer.OrdinalIgnoreCase);
            private readonly HashSet<string> ambiguous = new(StringComparer.OrdinalIgnoreCase);

            public RelatedLookup(IEnumerable<IViewModel> items)
            {
                foreach (var group in items.Where(v => !string.IsNullOrWhiteSpace(v.Value)).GroupBy(v => v.Value, StringComparer.OrdinalIgnoreCase))
                {
                    if (group.Select(v => v.Id).Distinct().Count() > 1)
                    {
                        ambiguous.Add(group.Key);
                        continue;
                    }

                    map[group.Key] = group.First().Id;
                }
            }

            public string Resolve(string name)
            {
                if (ambiguous.Contains(name))
                    throw new InvalidOperationException($"名称[{name}]匹配到多条记录，无法导入");

                if (map.TryGetValue(name, out var id))
                    return id;

                throw new InvalidOperationException($"找不到名称为[{name}]的记录");
            }
        }
    }
}
