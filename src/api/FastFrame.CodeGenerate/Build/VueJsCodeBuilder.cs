using FastFrame.CodeGenerate.Info;
using FastFrame.Infrastructure;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace FastFrame.CodeGenerate.Build
{
    /// <summary>
    /// 生成VUE页面
    /// </summary>
    public class VueJsCodeBuilder(string solutionDir, Type baseEntityType) : BaseJsCodeBuilder(solutionDir, baseEntityType)
    {
        public override string BuildName => "Vue页面";

        public override string TargetPath => Path.Combine(Directory.GetParent(this.SolutionDir).Parent.FullName, "admin", "vue-admin", "src", "views");

        public override IEnumerable<BuildTarget> Build(params string[] targetNames)
        {
            var types = this.GetTypes();

            var listVueContent = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), "List.vue"));
            var addVueContent = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), "Add.vue"));
            foreach (var type in types)
            { 
                if (targetNames.Length > 0 && !targetNames.Any(v => type.Name.StartsWith(v)))
                    continue;

                var exportAttr = type.GetCustomAttribute<Entity.ExportAttribute>();

                if (exportAttr == null || !exportAttr.ExportMarks.Contains(Entity.ExportMark.VuePage))
                    continue;

                var areaName = T4Help.GenerateNameSpace(type, null);
                var path = Path.Combine(TargetPath, areaName, type.Name);
                
                yield return new BuildTarget
                {
                    CodeBlock = ReplacePlaceholder(listVueContent, type),
                    TargetPath = Path.Combine(path, "List.vue"),
                    Forcibly = this.Forcibly
                };

                yield return new BuildTarget
                {
                    CodeBlock = ReplacePlaceholder(addVueContent, type),
                    TargetPath = Path.Combine(path, "Add.vue"),
                    Forcibly = this.Forcibly
                };
            }
        }

        private static string ReplacePlaceholder(string line, Type type)
        {
            return line.Replace("{{AreaName}}", T4Help.GenerateNameSpace(type, ""))
                .Replace("{{ModuleName}}", type.Name)
                .Replace("{{Description}}", T4Help.GetClassSummary(type, XmlDocDir));
        }
    }
}
