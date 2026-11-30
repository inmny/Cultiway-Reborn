using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从原版持物挂点抛出一个雪球，在第一处实际触点碎开。</summary>
/// <param name="order">正式施放交来的目标和地图许可。</param>
/// <param name="targets">分层点将时记录本次施放已减速的人物。</param>
/// <param name="appearance">可选的翻卷外层及增长曲线。</param>
internal static partial class SnowballCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.Snowball", "element_root/water",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        Role = BasicSpellRole.Control,
    };

    /// <summary>正式登记用的编号。</summary>
    internal const string AbilityId = "basic.snowball";

    /// <summary>灵力消耗、点选上限及实际球半径。距离以地块为单位。</summary>
    internal const float Cost = 3f, Range = 4.2f, Radius = .38f;

    /// <summary>出手、分段扫掠、碎雪收尾及减速的世界秒数。</summary>
    internal const float ReleaseAt = .14f, ScatterTime = .36f, SlowTime = .85f;
}
