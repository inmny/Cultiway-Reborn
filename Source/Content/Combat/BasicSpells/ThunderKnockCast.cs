using System.Collections.Generic;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>向点选方向推出一道低矮的雷面，对碰到的地面敌人施加短硬直。普通雷面遇人即止，窄锋还可再碰一人。</summary>
/// <param name="order">本次点地请求的阵营与地块许可。</param>
/// <param name="spread">雷面展开程度，窄锋可透过一人，宽面在近处止步。</param>
/// <param name="appearance">只控制铜雷巨相的展开与生长。</param>
internal static partial class ThunderKnockCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ThunderKnock", "artifact_atoms/thunder_pattern",
        Cost, Range, 0f,
ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
        Role = BasicSpellRole.Control,
    };

    /// <summary>基础法术的登记编号、灵力消耗和前缘最大行程。</summary>
    internal const string AbilityId = "basic.thunder_knock";
    internal const float Cost = 4f, Range = 3.2f;

    /// <summary>起势、匀速行进、前缘成形与状态的世界时间。</summary>
    internal const float ReleaseAt = .075f, Speed = 18f, FullAt = ReleaseAt + .40f / Speed;
    private const float StaggerTime = .40f;

    /// <summary>前缘横向半长、圆边半径、恒定离地轴高及贴地判定余量。</summary>
    internal const float EdgeSpan = .43f, EdgeRadius = .15f, EdgeHeight = .16f;
    private const float FootTolerance = .03f;

    /// <summary>选点只用于定向，允许瞄向墙格；施术者须站在可通过的地面上。</summary>
    /// <param name="source">原版施术者。</param>
    /// <param name="target">正式入口提交的地图选点。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || !IsGrounded(source) ||
            target.Object != null || target.WorldScope?.IsValid() == false) return false;

        Vector2 point = target.Position;
        float distance = (point - source.current_position).sqrMagnitude;
        if (!(distance > .000001f && distance <= Range * Range)) return false;
        return TileAt(map, point) is { } aimedTile && target.WorldScope?.Allows(AbilityId, aimedTile) != false &&
            IsOpen(TileAt(map, source.current_position), target.WorldScope);
    }

    internal static float ApplyStagger(Actor target, Actor source, float sourcePower, out bool interrupted)
    {
        interrupted = false;
        bool couldCast = target.canUseSpells();
        var stagger = CombatStatusEffects.ApplyConfirmedStatus(target, StatusEffects.Stagger, StaggerTime, source, sourcePower);
        if (stagger.IsNull || stagger.Tags.Has<TagRecycle>()) return 0f;
        target.updateStats();
        interrupted = couldCast && !target.canUseSpells();
        return stagger.GetComponent<AliveTimeLimit>().value;
    }
}
