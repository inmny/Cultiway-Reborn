using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cultiway.Content.Organizations;
using Cultiway.Core.Language;
using Newtonsoft.Json;
#if CHINESENAME
using Chinese_Name.Naming;
#endif

namespace Cultiway.Content.ExternalPotions;

/// <summary>密会依创会时的途径取号。中文名模组和独立运行共读一份词库。</summary>
internal static class CircleNames
{
    /// <summary>每条途径的可用词组。</summary>
    private sealed class Lexicon
    {
        /// <summary>供文化编辑器显示的途径名称。</summary>
        public string Label { get; set; }
        /// <summary>改制后保留的名号。</summary>
        public string[] Roots { get; set; }
        /// <summary>密会的组织形式。</summary>
        public string[] Endings { get; set; }
    }

    /// <summary>只保留词库，已使用的名字由当前世界的组织总册提供。</summary>
    private static Dictionary<Pathway, Lexicon> words;
    /// <summary>从长到短剥去会、社、秘社等称谓。</summary>
    private static string[] endings;

    /// <summary>在内容加载时读一次，缺少词组时指出具体途径。</summary>
    internal static void Initialize()
    {
        var file = Path.Combine(ModClass.I.GetDeclaration().FolderPath, "Content", "Naming", "circles.json");
        words = JsonConvert.DeserializeObject<Dictionary<Pathway, Lexicon>>(File.ReadAllText(file));
        foreach (Pathway path in Enum.GetValues(typeof(Pathway)))
            if (!words.TryGetValue(path, out var row) || row?.Roots is not { Length: > 0 } ||
                row.Endings is not { Length: > 0 } || row.Roots.Concat(row.Endings).Any(string.IsNullOrWhiteSpace))
                throw new InvalidDataException("密会词库不完整 " + path);
        endings = words.Values.SelectMany(row => row.Endings).Distinct().OrderByDescending(s => s.Length).ToArray();
#if CHINESENAME
        Register();
#endif
    }

    /// <summary>保留旧会名的主干，改制时不会换用下一任主持的途径。</summary>
    /// <param name="name">密会原先使用的全名。</param>
    internal static string Stem(string name) => NameParts.Stem(name, endings);

    /// <summary>只在创立或旧会首次入册时执行。候选重名时先换词，会号用尽后加上时令。</summary>
    /// <param name="society">正在登记的密会。</param>
    /// <param name="path">创立者的途径。无创立记录的旧名册取现任主持途径。</param>
    internal static string Generate(PotionSociety society, Pathway path)
    {
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var g in Registry.Current.Groups.Values)
        {
            if (!g.Living || g.Id == society.Organization || string.IsNullOrEmpty(g.Name)) continue;
            used.Add(g.Name);
            if (g.Entrusted) used.Add(Stem(NameParts.Stem(g.Name, "教会")));
        }
        bool Free(string name) => !string.IsNullOrWhiteSpace(name) && !used.Contains(name) && !used.Contains(Stem(name));
        string key = FormattableString.Invariant($"{path}/{society.Founder}/{society.FounderName}/{society.HomeCity}/{society.Founded:R}");
#if CHINESENAME
        var founder = Registry.Person(society.Founder);
        for (int i = 0; i < 6; i++)
        {
            string candidate = Propose(path, founder, NameParts.Seed(key + "/" + i));
            if (candidate == null) break;
            if (Free(candidate)) return candidate;
        }
#endif
        var row = words[path];
        int start = NameParts.Seed(key) % row.Roots.Length;
        string suffix = NameParts.Pick(row.Endings, NameParts.Seed(key + "/ending"));
        string prefix = "";
        for (int turn = 0; ; turn++)
        {
            for (int i = 0; i < row.Roots.Length; i++)
            {
                string root = row.Roots[(start + i) % row.Roots.Length];
                string name = NameParts.Join(prefix, root, suffix);
                if (Free(name)) return name;
            }
            // 同途径的词根全被占用时才添加时令，避免以数字区分会名。
            prefix += NameParts.Pick(["寒露", "清明", "立秋", "冬至", "子夜", "暮春", "霜降", "拂晓"], start + turn);
        }
    }

#if CHINESENAME
    /// <summary>中文名的文化与语言方案可以分别重排会号、称谓。</summary>
    private const string Category = "cultiway:circle";

    /// <summary>以稳定途径键选择词库，文化编辑器与实际创会使用同一规则。</summary>
    private static void Register()
    {
        var pack = new NamingPack { Format = 1, Id = "cultiway:circle-defaults", Label = "非凡密会", Supplemental = true };
        const string icon = Systems.Render.PotionDropRenderSystem.Flask;
        var category = new NamingCategory(new NameType(Category, "非凡密会",
            [new("path", InputKind.Text, label: "创会途径", example: "life")], minLength: 2, maxLength: 10))
        {
            Defaults = pack, CultureIcon = icon, Description = "按创会者的途径、文化和语言取名，改换主持不更名。"
        };
        var labels = new Dictionary<string, string>();
        foreach (var pair in words)
        {
            var row = pair.Value;
            string path = pair.Key.ToString().ToLowerInvariant();
            labels.Add(path, row.Label);
            Add("root", row.Roots, "会号");
            Add("ending", row.Endings, "称谓");

            void Add(string part, string[] values, string label)
            {
                string pool = Category + "-" + part + "." + path;
                pack.PoolLabels[pool] = row.Label + "密会" + label;
                var entries = pack.Pools[pool] = new();
                foreach (string value in values)
                {
                    string id = pool + "." + NameParts.Seed(value).ToString("x8");
                    pack.Words.Add(new Word { Id = id, Text = value });
                    entries.Add(id, 1);
                }
            }
        }
        category.Values("path", "创会途径", labels);
        category.InputGlyph(Category + "-root", '\uE242', "path", "会号", icon, Category + "-root");
        category.InputGlyph(Category + "-ending", '\uE243', "path", "称谓", icon, Category + "-ending");
        pack.Rules[Category] = [new() { Id = "circle", Parts = [
            new() { Id = "root", Pool = Category + "-root", PoolInput = "path" },
            new() { Id = "ending", Pool = Category + "-ending", PoolInput = "path" }
        ] }];
        NamingApi.Current.RegisterCategory(category);
    }

    /// <summary>向当前世界请求会名。创始人不在场时不唤醒城册人口。</summary>
    private static string Propose(Pathway path, Actor founder, int seed)
    {
        var inputs = new Dictionary<string, object> { ["path"] = path.ToString().ToLowerInvariant() };
        var result = NamingApi.Current.Generate(new NameRequest(Category, (uint)seed,
            founder?.culture?.data?.id, founder?.language?.data?.id, inputs));
        return result.Success ? result.Text : null;
    }
#endif
}
