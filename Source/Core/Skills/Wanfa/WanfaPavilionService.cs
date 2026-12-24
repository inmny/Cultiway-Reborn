using System;
using System.Collections.Generic;
using Cultiway.Abstract;
using Friflo.Engine.ECS.Systems;

namespace Cultiway.Core.Skills.Wanfa;

/// <summary>万法阁按正式技能编号保存本机收藏。</summary>
public sealed class WanfaPavilionService
{
    private WanfaPavilionLibraryStore library;
    public static WanfaPavilionService Instance { get; private set; }
    internal bool Marked(string key) => library.Marked(key);
    /// <summary>切换一个法术或战技的本机标记。</summary>
    internal void ToggleBookmark(string key) => library.ToggleBookmark(key);

    public void Init()
    {
        library = new WanfaPavilionLibraryStore(ModClass.I.Persistence);
        Instance = this;
    }
}
