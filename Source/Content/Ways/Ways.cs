using System;
using System.Collections.Generic;
using Cultiway.Content.Components;
using Cultiway.Core;
using Cultiway.Core.Libraries;
using Cultiway.Core.Progression;
using Cultiway.Content.Skills;

namespace Cultiway.Content;

/// <summary>修行的主次用本人所学判定。出手、破境和师承仍认实际来源。</summary>
internal static partial class Ways
{
    /// <summary>四个体系加上本人练过的功法方向，仅为实修者按需分配。</summary>
    internal const int StudyLimit = 64;

    /// <summary>记满以后仍可修行和突破。</summary>
    internal const float TimeLimit = 100000;

    /// <summary>只读，不令普通人或只看过界面的角色生出记录。</summary>
    internal static WayLedger Read(ActorExtend owner) =>
        owner != null && owner.TryGetComponent(out ParallelPractice entry) ? entry.Ledger : null;

    /// <summary>在正式交付时取本人账册。</summary>
    internal static WayLedger Write(ActorExtend owner) =>
        owner.GetOrAddComponent<ParallelPractice>().Ledger ??= new WayLedger();

    /// <summary>用实际开通的进阶路径归一，预留的空境界不参加比较。</summary>
    private static readonly Dictionary<BaseCultisysAsset, int> heights = new();

    /// <summary>四系登记完毕后取一次上界。</summary>
    internal static void Initialize()
    {
        heights.Clear();
        RegisterAscent();
        Sect.Changed += Found;
        foreach (var path in ProgressionService.RegisteredCultisyses)
            heights[path] = Math.Max(1, path.GetHighestGrantableRealm(0));
    }

    /// <summary>按解锁进度与本人实际投入比较。平局保留登记顺序，不能直接拿九阶与五境的序号相比。</summary>
    internal static BaseCultisysAsset Primary(ActorExtend owner)
    {
        if (owner == null) return null;
        var book = Read(owner);
        BaseCultisysAsset best = null;
        float score = -1;
        var all = ProgressionService.RegisteredCultisyses;
        for (int i = 0; i < all.Count; i++)
        {
            var path = all[i];
            int level = path.GetCurrentLevel(owner);
            if (level < 0) continue;
            if (book?.Main == path.id) return path;
            float months = book?.Find(path.id)?.Months ?? 0;
            float candidate =
                level / (float)(heights.TryGetValue(path, out int top) ? top : Math.Max(1, path.MaxUnlockedLevel)) +
                .35f * months / (months + 36);
            if (candidate <= score) continue;
            best = path;
            score = candidate;
        }

        return best;
    }

    /// <summary>确定主路不改写别的境界，也不会领到修为。传空值恢复自主取舍。</summary>
    internal static bool Choose(ActorExtend owner, BaseCultisysAsset path)
    {
        if (owner == null || path != null && !path.IsOwnedBy(owner)) return false;
        if (path == null && Read(owner) == null) return true;
        Write(owner).Main = path?.id;
        return true;
    }

    /// <summary>实际支付者提供的力量。旧封存资料、物件和普通体力仍由原入口处理。</summary>
    internal static BaseCultisysAsset Source(string resource) =>
        ConstructionResources.Resolve(resource)?.Discipline?.Invoke();

    /// <summary>只认本次出手的体系，未指定时保留原生战力。</summary>
    internal static float Power(ActorExtend owner, BaseCultisysAsset path)
    {
        if (path == null) return owner.GetPowerLevel();
        int level = path.GetCurrentLevel(owner);
        return level >= 0 ? path.GetLevelPower(level) : 0;
    }
}