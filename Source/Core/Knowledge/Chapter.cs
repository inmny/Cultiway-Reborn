using System;
using System.Collections.Generic;
using System.Linq;
using Friflo.Engine.ECS;

namespace Cultiway.Core.Knowledge;

/// <summary>成书后只读的章节。题名不参与查重，技能原件通过世界物件引用保存。</summary>
internal sealed class Chapter
{
    /// <summary>领域登记名、内容标识和成书时的题名。</summary>
    public string Kind, Id, Title;
    /// <summary>与物件分离的定稿。只由登记该知识的玩法解释。</summary>
    public string Data;
    /// <summary>原有技能容器保留完整词条，由原册持有。</summary>
    public Entity Skill;
    /// <summary>成书时的品阶和记录深度。</summary>
    public int Rank;
    public float Depth;
    /// <summary>完整原稿仍用 Id 核验。部署参数不影响传承所用的版本。</summary>
    [Newtonsoft.Json.JsonIgnore] internal string Version;
    internal string Key => Kind + "/" + (Version ?? Id);

    /// <summary>每册各自持有一份技能，作者、另一册和读者不会互相销毁。</summary>
    internal Chapter Copy()
    {
        var copy = (Chapter)MemberwiseClone();
        if (!Skill.IsNull) copy.Skill = Skill.Store.CloneEntity(Skill);
        return copy;
    }
}

/// <summary>成书时留下的署名信息。序文为空串表示作者选择不作序，缺省则按事实生成。</summary>
internal sealed class Imprint
{
    public string Manner, Role, Motive, Preface;
    public int Year;
    internal const int Limit = 96;
    internal static bool Allowed(string text) => text == null || text.Length <= Limit &&
        !text.Any(c => char.IsControl(c) || c is '<' or '>');
}

/// <summary>顺序即目录。同一主题的更完整记录可以补入原有馆藏。</summary>
internal struct Volume : IComponent
{
    public Chapter[] Chapters;
    public BookEdition Edition;
    public Imprint Imprint;

    /// <summary>老书缺署名信息时不能用作者晚年身份补写早年序言。</summary>
    internal static Imprint Signature(Book book) =>
        book != null && !book.isRekt() && ModClass.I.BookExtendManager.Has(book) &&
        ModClass.I.BookExtendManager.Get(book).E.TryGetComponent(out Volume volume) ? volume.Imprint : null;

    internal static BookEdition Printing(Book book) =>
        book != null && !book.isRekt() && ModClass.I.BookExtendManager.Has(book) &&
        ModClass.I.BookExtendManager.Get(book).E.TryGetComponent(out Volume volume) ? volume.Edition : null;

    /// <summary>查重时不展开技能和方案。原版书籍不分配扩展。</summary>
    internal static IEnumerable<Chapter> Contents(Book book)
    {
        if (book == null || book.isRekt() || !ModClass.I.BookExtendManager.Has(book)) return Array.Empty<Chapter>();
        return ModClass.I.BookExtendManager.Get(book).E.TryGetComponent(out Volume volume)
            ? volume.Chapters : Array.Empty<Chapter>();
    }

    /// <summary>一次选题只扫描一次藏书，按章节保留最深的一份。</summary>
    internal static Dictionary<string, float> Index(IEnumerable<long> books)
    {
        var index = new Dictionary<string, float>(StringComparer.Ordinal);
        foreach (long id in books)
        {
            Book book = World.world.books.get(id);
            if (Printing(book)?.CommentKey is { } key) index[key] = 1;
            foreach (var page in Contents(book))
                if (!index.TryGetValue(page.Key, out float depth) || depth < page.Depth) index[page.Key] = page.Depth;
        }
        return index;
    }

    internal static bool Adds(Dictionary<string, float> index, Chapter page) =>
        !index.TryGetValue(page.Key, out float depth) || page.Depth > depth;
}

/// <summary>只存没有既有掌握关系的方案。读者独立保存，书毁后仍能复现。</summary>
internal struct StudyNotes : IComponent
{
    public Chapter[] Entries;
    internal static IEnumerable<Chapter> Read(ActorExtend actor) =>
        actor.E.TryGetComponent(out StudyNotes notes) ? notes.Entries : Array.Empty<Chapter>();

    internal static bool Remember(ActorExtend actor, Chapter entry)
    {
        var entries = Read(actor).ToList();
        if (!entry.Skill.IsNull || entries.Any(p => p.Key == entry.Key)) return false;
        entries.Add(entry);
        actor.E.AddComponent(new StudyNotes { Entries = entries.ToArray() });
        return true;
    }
}
