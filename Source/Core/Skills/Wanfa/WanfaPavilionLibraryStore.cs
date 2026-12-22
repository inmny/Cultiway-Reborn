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
    private readonly SaveDocument<WanfaConstructionFavorites> _constructions;

    public WanfaPavilionLibraryStore(ModSaveManager saveManager)
    {
        _constructions = saveManager.Register(WanfaConstructionFavorites.Create());
    }


    /// <summary>收藏以一份确认的修订为单位；返回供窗口读取的条目。</summary>
    internal IReadOnlyList<AbilityDefinition> ConstructionFavorites => _constructions.Data.Entries;

    /// <summary>只存术式编号，点击书签不会向当前世界登记任何构造。</summary>
    internal bool Marked(string key) => _constructions.Data.Bookmarks.Contains(key);

    /// <summary>切换标记时与已收藏的设计共用原子写回。</summary>
    internal void ToggleBookmark(string key)
    {
        var previous = _constructions.Data;
        var marks = new HashSet<string>(previous.Bookmarks);
        if (!marks.Add(key)) marks.Remove(key);
        Save(new WanfaConstructionFavorites { Entries = previous.Entries, Bookmarks = marks });
    }

    /// <summary>同时保留旧收藏和世界目录，直到本机文件确实保存。</summary>
    internal bool SetConstructionFavorite(AbilityDefinition definition, bool favorite)
    {
        var previous = _constructions.Data;
        var entries = new List<AbilityDefinition>(previous.Entries);
        int index = entries.FindIndex(item => item.Id == definition.Id && item.Revision == definition.Revision);
        if (favorite)
        {
            if (index >= 0)
            {
                if (!ConstructionShare.Matches(entries[index], definition)) throw new ConstructionShareException("ShareConflictingId");
                return false;
            }
            entries.Add(ConstructionEditing.Copy(definition));
        }
        else
        {
            if (index < 0) return false;
            entries.RemoveAt(index);
        }
        Save(new WanfaConstructionFavorites { Entries = entries, Bookmarks = previous.Bookmarks });
        return true;
    }

    /// <summary>持久化失败时恢复上一份完整资料。</summary>
    private void Save(WanfaConstructionFavorites document)
    {
        var previous = _constructions.Data;
        _constructions.Data = document;
        bool saved = false;
        try { _constructions.Save(); saved = true; }
        finally { if (!saved) _constructions.Data = previous; }
    }
}
