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
        _constructions.Data = new WanfaConstructionFavorites { Entries = entries };
        bool saved = false;
        try { _constructions.Save(); saved = true; }
        finally { if (!saved) _constructions.Data = previous; }
        return true;
    }
}
