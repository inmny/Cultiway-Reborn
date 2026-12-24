using System.Collections.Generic;
using Cultiway.Core.Persistence;
using Cultiway.Core.Skills;

namespace Cultiway.Core.Skills.Wanfa.Persistence;

/// <summary>本机万法阁的技能收藏，与世界内实际掌握关系分别保存。</summary>
internal sealed class SkillBookmarks
{

    /// <summary>术式书签按稳定编号保存。换世界时只展示本界可解析的条目。</summary>
    public HashSet<string> Bookmarks = new();

    internal static SaveDocumentDefinition<SkillBookmarks> Create() => new(
        "skill_bookmarks", "Saves/global/skill_bookmarks", 1,
        () => new SkillBookmarks(), null,
        validate: data => data.Bookmarks == null ? "技能收藏缺少条目" : null);
}
