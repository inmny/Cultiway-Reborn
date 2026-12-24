using System.Collections.Generic;
using Cultiway.Core.Persistence;
using Cultiway.Core.Skills.Wanfa.Persistence;
using Cultiway.Core.Skills;

namespace Cultiway.Core.Skills.Wanfa;

/// <summary>
/// 管理万法阁领域数据，物理读写和版本迁移由通用持久化文档负责。
/// </summary>
internal sealed class WanfaPavilionLibraryStore
{
    private readonly SaveDocument<SkillBookmarks> _bookmarks;

    public WanfaPavilionLibraryStore(ModSaveManager saveManager)
    {
        _bookmarks = saveManager.Register(SkillBookmarks.Create());
    }


    /// <summary>只存术式编号，点击书签不会向当前世界登记任何构造。</summary>
    internal bool Marked(string key) => _bookmarks.Data.Bookmarks.Contains(key);

    /// <summary>切换标记时使用原子写回。</summary>
    internal void ToggleBookmark(string key)
    {
        var previous = _bookmarks.Data;
        var marks = new HashSet<string>(previous.Bookmarks);
        if (!marks.Add(key)) marks.Remove(key);
        Save(new SkillBookmarks { Bookmarks = marks });
    }

    /// <summary>持久化失败时恢复上一份完整资料。</summary>
    private void Save(SkillBookmarks document)
    {
        var previous = _bookmarks.Data;
        _bookmarks.Data = document;
        bool saved = false;
        try { _bookmarks.Save(); saved = true; }
        finally { if (!saved) _bookmarks.Data = previous; }
    }
}
