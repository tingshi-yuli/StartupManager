using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Security.Cryptography;

namespace Morning
{
    public sealed class AppRequest
    {
        public string 名称 = "";
        public string 自启状态 = "开启自启";
        public string 启动方式 = "保持软件默认行为";
        public string 备注 = "";
    }

    public sealed class Group
    {
        public string 名称 = "";
        public string 启动条件 = "由 AI 自行判断";
        public int 延迟秒数;
        public bool 允许并行 = true;
        public List<AppRequest> 应用 = new List<AppRequest>();

        public string Description()
        {
            return 启动条件 == Choices.Delay ? "延迟 " + 延迟秒数 + " 秒" : 启动条件;
        }
    }

    public sealed class WorkspaceRequest
    {
        public bool 启用;
        public string 执行时机 = "主要应用启动完成后";
        public int 额外等待秒数;
        public bool 仅处理已打开应用 = true;
    }

    public static class Choices
    {
        public const string Delay = "延迟指定秒数";
        public static readonly string[] Conditions = {
            "优先启动", "上一组启动后", "上一组准备完成后", "网络可用后",
            "系统负载降低后", Delay, "由 AI 自行判断"
        };
        public static readonly string[] States = { "开启自启", "关闭自启", "保持现状" };
        public static readonly string[] Modes = {
            "后台静默运行", "最小化运行", "显示主窗口", "保持软件默认行为"
        };

        public static string Key(string label)
        {
            var value = (label ?? "").Normalize(NormalizationForm.FormKC).Trim();
            if (value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                value = value.Substring(0, value.Length - 4);
            return new string(value.Where(c => !Char.IsWhiteSpace(c) && c != '-' && c != '_').ToArray()).ToLowerInvariant();
        }
    }

    public sealed class Checklist
    {
        public string 配置版本 = "3.0";
        public string 总体目标 = "";
        public List<Group> 启动分组 = new List<Group>();
        public WorkspaceRequest 工作区联动 = new WorkspaceRequest();
        public string 其他要求 = "";

        public static Checklist Empty()
        {
            var data = new Checklist();
            data.启动分组.Add(new Group { 名称 = "常用应用", 启动条件 = "优先启动" });
            return data;
        }

        public IEnumerable<AppRequest> All() { return 启动分组.SelectMany(g => g.应用); }
        public bool Has(string name) { return All().Any(a => Choices.Key(a.名称) == Choices.Key(name)); }

        // Insertion slots belong to the target group, including an empty group.
        public void MoveApp(AppRequest item, Group target, int slot)
        {
            var from = 启动分组.FirstOrDefault(g => g.应用.Contains(item));
            if (from == null || !启动分组.Contains(target)) return;
            int index = from.应用.IndexOf(item);
            if (from == target && index < slot) slot--;
            from.应用.Remove(item);
            target.应用.Insert(Math.Max(0, Math.Min(slot, target.应用.Count)), item);
        }

        public void MoveGroup(Group group, int slot)
        {
            int i = 启动分组.IndexOf(group);
            if (i < 0) return;
            if (i < slot) slot--;
            启动分组.RemoveAt(i);
            启动分组.Insert(Math.Max(0, Math.Min(slot, 启动分组.Count)), group);
        }

        public void RemoveGroup(Group from, Group target)
        {
            if (from == target || !启动分组.Contains(from)) return;
            if (target != null && 启动分组.Contains(target)) target.应用.AddRange(from.应用);
            启动分组.Remove(from);
        }

        static bool ValidName(string s, int max)
        {
            return !String.IsNullOrWhiteSpace(s) && s.Length <= max &&
                !s.Any(Char.IsControl) && Choices.Key(s).Length > 0;
        }

        public void Validate()
        {
            if (配置版本 != "3.0" || 启动分组 == null || 工作区联动 == null)
                throw new InvalidDataException("请检查配置版本、启动分组和工作区联动。");
            if (!工作区联动.仅处理已打开应用)
                throw new InvalidDataException("工作区联动仅支持整理已打开的应用。");
            if (工作区联动.额外等待秒数 < 0 || 工作区联动.额外等待秒数 > 86400 ||
                String.IsNullOrWhiteSpace(工作区联动.执行时机))
                throw new InvalidDataException("请检查工作区联动的执行时机与等待秒数。");
            if (总体目标 == null || 其他要求 == null || 总体目标.Length > 12000 || 其他要求.Length > 12000)
                throw new InvalidDataException("总体目标和其他要求分别最多 12000 字。");
            var names = new HashSet<string>();
            var groups = new HashSet<string>();
            foreach (var g in 启动分组)
            {
                if (g == null || !ValidName(g.名称, 60) || g.应用 == null)
                    throw new InvalidDataException("请为每个分组填写 1–60 字的组名。");
                if (!groups.Add(Choices.Key(g.名称)))
                    throw new InvalidDataException("分组名称重复，请修改「" + g.名称 + "」。");
                if (!Choices.Conditions.Contains(g.启动条件) || g.延迟秒数 < 0 || g.延迟秒数 > 86400)
                    throw new InvalidDataException("请检查「" + g.名称 + "」的启动条件和等待时间。");
                foreach (var a in g.应用)
                {
                    if (a == null || !ValidName(a.名称, 120))
                        throw new InvalidDataException("「" + g.名称 + "」中有无效的应用名称。");
                    if (!names.Add(Choices.Key(a.名称)))
                        throw new InvalidDataException("「" + a.名称 + "」出现多次。请仅保留一个要求。");
                    if (!Choices.States.Contains(a.自启状态) || !Choices.Modes.Contains(a.启动方式) ||
                        a.备注 == null || a.备注.Length > 4000)
                        throw new InvalidDataException("请检查「" + a.名称 + "」的状态、方式或备注。");
                }
            }
        }
    }

    public static class Format
    {
        static JavaScriptSerializer Codec()
        {
            return new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024, RecursionLimit = 32 };
        }

        public static string Json(Checklist plan) { return Codec().Serialize(plan); }

        public static Checklist Parse(string text)
        {
            var obj = Codec().DeserializeObject(text) as Dictionary<string, object>;
            if (obj == null || !obj.ContainsKey("配置版本") || !obj.ContainsKey("启动分组") ||
                !obj.ContainsKey("工作区联动"))
                throw new InvalidDataException("无法识别此清单，请检查 JSON 字段。");
            var groups = obj["启动分组"] as object[];
            if (groups == null) throw new InvalidDataException("启动分组应为列表。");
            foreach(var value in groups)
            {
                var group = value as Dictionary<string,object>;
                if (group == null || !group.ContainsKey("启动条件") || !group.ContainsKey("应用") || !(group["应用"] is object[]))
                    throw new InvalidDataException("分组中缺少启动条件或应用列表。");
                foreach(var app in (object[])group["应用"])
                {
                    var entry = app as Dictionary<string,object>;
                    if(entry == null || !entry.ContainsKey("自启状态") || !entry.ContainsKey("启动方式"))
                        throw new InvalidDataException("应用必须明确填写自启状态和启动方式。");
                }
            }
            var plan = Codec().Deserialize<Checklist>(text);
            plan.Validate();
            return plan;
        }

        public static string Indent(Checklist plan)
        {
            var result = new StringBuilder();
            int level = 0;
            bool inText = false, escaped = false;
            string raw = Json(plan);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (inText)
                {
                    result.Append(c);
                    if (escaped) escaped = false;
                    else if (c == '\\') escaped = true;
                    else if (c == '"') inText = false;
                    continue;
                }
                if (c == '"') inText = true;
                if (c == '[' && raw[i+1] == ']') { result.Append("[]"); i++; continue; }
                if (c == '}' || c == ']') result.AppendLine().Append(' ', 2 * --level);
                result.Append(c);
                if (c == ':') result.Append(' ');
                if (c == '[' || c == '{') level++;
                if (c == '[' || c == '{' || c == ',') result.AppendLine().Append(' ', level * 2);
            }
            return result.AppendLine().ToString();
        }

        public static string Digest(string text)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "");
        }

        static string Plain(string s)
        {
            return s.Replace("&","&amp;").Replace("<","&lt;").Replace(">","&gt;")
                .Replace("\\","&#92;").Replace("|","&#124;").Replace("*","&#42;")
                .Replace("_","&#95;").Replace(((char)96).ToString(),"&#96;")
                .Replace("[","&#91;").Replace("]","&#93;").Replace("\r\n","\n").Replace('\r','\n');
        }

        static string Cell(string text)
        {
            return String.IsNullOrWhiteSpace(text) ? "—" : Plain(text).Replace("\n","<br>");
        }

        static void Notes(StringBuilder md, string value)
        {
            if (String.IsNullOrWhiteSpace(value)) md.AppendLine("未填写。");
            else foreach (string line in Plain(value.Trim()).Split('\n'))
                md.AppendLine("> " + line);
            md.AppendLine();
        }

        public static string Markdown(Checklist plan)
        {
            plan.Validate();
            var b = new StringBuilder();
            b.AppendLine("# 开机自启配置").AppendLine();
            b.AppendLine("由 [配置源](配置/开机自启配置.json) 生成 · v3.0 · " +
                plan.启动分组.Count + " 个分组 · " + plan.All().Count() + " 个应用").AppendLine();
            b.AppendLine("> 本清单表达用户意愿，不代表已实施，也不授予修改权限。");
            b.AppendLine("> 未列出、已移除或选择“保持现状”的应用维持原状。关闭自启只针对指定应用的登录启动。").AppendLine();
            b.AppendLine("## 总体目标").AppendLine();
            Notes(b, plan.总体目标);
            int index = 0;
            foreach (var g in plan.启动分组)
            {
                b.AppendLine("## 第 " + (++index) + " 组 · " + Plain(g.名称)).AppendLine();
                b.AppendLine(Plain(g.Description()) + "，" +
                    (g.允许并行 ? "组内允许并行。" : "组内按清单顺序启动。")).AppendLine();
                if (g.应用.Count == 0) { b.AppendLine("本组暂无应用。").AppendLine(); continue; }
                b.AppendLine("| 应用 | 自启状态 | 启动方式 | 特殊要求 |");
                b.AppendLine("| --- | --- | --- | --- |");
                foreach (var a in g.应用)
                    b.AppendLine("| " + Cell(a.名称) + " | " + a.自启状态 + " | " +
                        (a.自启状态 == Choices.States[0] ? a.启动方式 : "—") + " | " + Cell(a.备注) + " |");
                b.AppendLine();
            }
            b.AppendLine("## 工作区联动").AppendLine();
            var ws = plan.工作区联动;
            if (ws.启用)
            {
                b.Append(Plain(ws.执行时机));
                if (ws.额外等待秒数 > 0) b.Append("，额外等待 " + ws.额外等待秒数 + " 秒");
                b.AppendLine("，恢复当前显示器对应的桌面方案。仅整理已打开的窗口，不补开缺失应用。");
            }
            else b.AppendLine("不要求工作区联动。");
            b.AppendLine().AppendLine("## 其他要求").AppendLine();
            Notes(b, plan.其他要求);
            return b.ToString();
        }
    }

    // Only the JSON file is authoritative. The Markdown view can be rebuilt.
    public sealed class Files
    {
        public readonly string Root, Source, View, History, Icons;
        public string Revision { get; private set; }

        public Files(string root)
        {
            Root = Path.GetFullPath(root);
            Source = Path.Combine(Root, "配置", "开机自启配置.json");
            View = Path.Combine(Root, "开机自启配置.md");
            History = Path.Combine(Root, "历史清单");
            Icons = Path.Combine(Root,"配置","图标");
            Revision = "";
        }

        static string Read(string path)
        {
            if (new FileInfo(path).Length > 4 * 1024 * 1024)
                throw new InvalidDataException("文件超过 4 MB，已停止读取。");
            return File.ReadAllText(path, new UTF8Encoding(false,true));
        }

        public Checklist Load()
        {
            if (!File.Exists(Source))
            {
                Revision = "";
                return Checklist.Empty();
            }
            var raw = Read(Source);
            var plan = Format.Parse(raw);
            Revision = Format.Digest(raw);
            return plan;
        }

        static void Write(string path, string data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, data, new UTF8Encoding(false));
                if (Read(temp) != data) throw new IOException("临时文件验证失败。");
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        void Guard()
        {
            string current = File.Exists(Source) ? Format.Digest(Read(Source)) : "";
            if (current != Revision)
                throw new IOException("配置已被其他程序修改。请先复制需要保留的内容，再重新加载。");
        }

        public void SyncMarkdown()
        {
            if (!File.Exists(Source)) return;
            Guard();
            string md = Format.Markdown(Format.Parse(Read(Source)));
            if (!File.Exists(View) || Read(View) != md) Write(View, md);
        }

        public void Save(Checklist plan)
        {
            plan.Validate();
            string next = Format.Indent(plan);
            var verified = Format.Parse(next);
            string projection = Format.Markdown(verified);
            Guard();
            if (File.Exists(Source))
            {
                var old = Read(Source);
                var prev = Format.Parse(old);
                if (Format.Json(prev) == Format.Json(verified)) { SyncMarkdown(); return; }
                var folder = Path.Combine(History, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") +
                    "-" + Format.Digest(old).Substring(0,6));
                Write(Path.Combine(folder,"配置","开机自启配置.json"), old);
                Write(Path.Combine(folder,"开机自启配置.md"), Format.Markdown(prev));
            }
            Guard();
            Write(Source, next);
            Revision = Format.Digest(next);
            Guard();
            try
            {
                Write(View, projection);
                if (Read(View) != projection) throw new IOException("文件校验失败。");
            }
            catch (Exception ex)
            {
                throw new IOException("JSON 已保存，Markdown 尚未更新。请解除文件占用后重试保存。\n"+ex.Message);
            }
        }

        public IEnumerable<string> Snapshots()
        {
            if (!Directory.Exists(History)) return Enumerable.Empty<string>();
            return Directory.GetDirectories(History).OrderByDescending(x=>x)
                .Select(d=>Path.Combine(d,"配置","开机自启配置.json")).Where(File.Exists);
        }
        public Checklist ReadHistory(string file) { return Format.Parse(Read(file)); }
    }
}
