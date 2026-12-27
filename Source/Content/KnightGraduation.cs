using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Core;
using strings;

namespace Cultiway.Content;

/// <summary>始祖身体的持久变化由等级决定，重算或读档不会再加一次。</summary>
public static class KnightGraduation
{
    internal static void Apply(in Knight knight, BaseStats stats)
    {
        if (knight.level != KnightSetting.LevelNumber - 1) return;
        // 只改变本人寿限。后裔传承仍由血脉服务按代数裁减。
        stats[S.lifespan] += 60;
    }
}
