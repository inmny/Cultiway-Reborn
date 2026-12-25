using System;
using System.Collections.Generic;
using System.Linq;
using Friflo.Engine.ECS;

namespace Cultiway.Core.Knowledge;

/// <summary>定稿的出处。只保存直接来源，术式与做法仍由原玩法和书册保存。</summary>
internal sealed class KnowledgeRevision
{
    /// <summary>全世界按实际内容查重。同一做法只登记首位有记录的作者。</summary>
    public string Key, Title, Author;
    public long AuthorId;
    /// <summary>实际用于定稿的指点者，只记身份，不添加知识父子关系。</summary>
    public long InspiredBy;
    public int Year;
    public string[] Sources;
    /// <summary>来源按先后登记，读回时一次算出代数和分支，不保存重复资料。</summary>
    internal int Generation;
    internal string Branch;
    internal string Kind => Key.Split('/')[0];
}

/// <summary>只在世界线程定稿和读回。按登记顺序保存，来源必须先于成果，不能成环。</summary>
internal static class KnowledgeRegistry
{
    private static readonly Dictionary<string, KnowledgeRevision> index = new(StringComparer.Ordinal);
    private static readonly List<KnowledgeRevision> ordered = new();

    private static readonly Dictionary<string, List<KnowledgeRevision>> children = new();
    internal static IEnumerable<KnowledgeRevision> Children(string key) =>
        key != null && children.TryGetValue(key, out var rows) ? rows : Enumerable.Empty<KnowledgeRevision>();

    internal static KnowledgeRevision Find(string key) => key != null && index.TryGetValue(key, out var row) ? row : null;
    internal static KnowledgeRevision[] Capture() => ordered.ToArray();

    internal static void Clear()
    {
        children.Clear();
        ordered.Clear();
        index.Clear();
    }

    internal static bool Restore(KnowledgeRevision row)
    {
        if (row == null || string.IsNullOrEmpty(row.Key) || index.ContainsKey(row.Key) ||
            row.Sources == null || row.Sources.Any(k => Find(k) == null) ||
            row.Sources.Distinct().Count() != row.Sources.Length) return false;
        var primary = row.Sources.Select(Find).FirstOrDefault(parent => parent.Kind == row.Kind);
        row.Generation = (primary?.Generation ?? 0) + 1;
        row.Branch = primary?.Branch ?? (row.Sources.Length > 0 ? row.Key : null);
        foreach (string key in row.Sources)
        {
            if (!children.TryGetValue(key, out var links)) children[key] = links = new();
            links.Add(row);
        }
        index.Add(row.Key, row);
        ordered.Add(row);
        return true;
    }

    /// <summary>出处不明的旧知识保留空署名，避免把传抄者登记为发明者。</summary>
    internal static bool Register(Chapter page, Actor author, params string[] sources)
    {
        if (page == null || index.ContainsKey(page.Key)) return false;
        return Restore(new KnowledgeRevision
        {
            Key = page.Key, Title = page.Title, Author = author?.getName(), AuthorId = author?.id ?? 0,
            Year = WorldCalendar.Year(World.world.getCurWorldTime()), Sources = sources.Distinct().ToArray()
        });
    }
}

/// <summary>以本人所学或实物为参考，等对应生产过程交付后才有结果。</summary>
internal struct ResearchProject : IComponent
{
    public string Reference;
    public string Title;
    public int Year;
}

/// <summary>一本增订本保留上册题名、署名和目录，即使上册散佚也能辨别新增篇章。</summary>
internal sealed class BookEdition
{
    public long Parent, Root, Editor;
    public string Title, Author, Note;
    public int Year;
    public string[] Original;
    public bool Commentary;
    /// <summary>改动所在篇次、方面和方向。旧书没有此项，仍能按底本目录区分改订与增补。</summary>
    public RevisionChange[] Changes;
    internal string CommentKey => string.IsNullOrEmpty(Note) ? null : "note/" + Root + "/" + Note;
    internal bool Valid => Parent > 0 && Root > 0 && Editor > 0 && Original is { Length: > 0 } &&
        Original.All(k => !string.IsNullOrEmpty(k)) &&
        (Changes == null || Changes.Length <= Original.Length * 32 && Changes.All(c => c.Index >= 0 &&
            c.Index < Original.Length && c.Aspect is { Length: > 0 and <= 32 } && c.Action is { Length: > 0 and <= 16 })) && (!Commentary || CommentKey != null) &&
        (Note == null || Note.Length <= 60 && !Note.Any(ch => char.IsControl(ch) || ch is '<' or '>'));
}

/// <summary>只保存改动的类别，不保存翻译、实体或整份旧稿。</summary>
internal struct RevisionChange
{
    /// <summary>从零起算的篇次。</summary>
    public int Index;
    /// <summary>由门类提供的可比较项目。</summary>
    public string Aspect;
    /// <summary>新增、移除、升降或改换。</summary>
    public string Action;
}
