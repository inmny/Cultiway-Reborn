using System;
using System.Collections.Generic;
using Cultiway.Abstract;
using Friflo.Engine.ECS.Systems;

namespace Cultiway.Core.Skills.Wanfa;

/// <summary>万法阁保存构造收藏，并通知窗口释放上一个世界的选项。</summary>
public sealed class WanfaPavilionService
{
    private WanfaPavilionLibraryStore library;
    public static WanfaPavilionService Instance { get; private set; }
    public event Action WorldStateClearing;

    internal IReadOnlyList<AbilityDefinition> ConstructionFavorites => library.ConstructionFavorites;

    internal bool SetConstructionFavorite(AbilityDefinition definition, bool favorite) =>
        library.SetConstructionFavorite(definition, favorite);

    /// <summary>本机术式书签与构造收藏共用一份收藏册。</summary>
    internal bool Marked(string key) => library.Marked(key);
    /// <summary>切换一个法术或战技的本机标记。</summary>
    internal void ToggleBookmark(string key) => library.ToggleBookmark(key);

    public void Init()
    {
        library = new WanfaPavilionLibraryStore(ModClass.I.Persistence);
        Instance = this;
        ModClass.I.GeneralLogicSystems.Add(new WorldStateListener(this));
    }

    private sealed class WorldStateListener(WanfaPavilionService service) : BaseSystem, IWorldStateClearable
    {
        void IWorldStateClearable.ClearWorldState() => service.WorldStateClearing?.Invoke();
    }
}
