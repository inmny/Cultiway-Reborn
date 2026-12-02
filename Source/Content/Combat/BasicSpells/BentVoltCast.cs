using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>先亮出侧弯的走向，再沿同一条折线送出只触碰一次的雷头。</summary>
/// <param name="order">本次正式点选、伤害倍率与场内许可。</param>
/// <param name="appearance">本阵位的外观大小和生长时长。</param>
internal static partial class BentVoltCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.BentVolt", "artifact_atoms/thunder_pattern",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
    };

    /// <summary>基础法术编号。</summary>
    internal const string AbilityId = "basic.bent_volt";

    /// <summary>灵力消耗、点选距离与减伤前的雷伤。</summary>
    internal const float Cost = 5f, Range = 4.5f, BaseDamage = 13f;

    /// <summary>预告、飞行、收光和人物回正所用的时间与速度。</summary>
    internal const float Windup = .25f, Speed = 11.5f, Fade = .26f, Recovery = .17f;

    /// <summary>推进雷头真实参与接触的半径。</summary>
    internal const float Radius = .16f;

    /// <summary>区别空走末端、挡面和首个触到的人物。</summary>
    internal enum Ending { Empty, Blocked, Enemy }

    /// <summary>核对点选在地图内、施放距离内且有作用许可。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">地面点选和场内许可。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target)
    {
        if (World.world is not { } map || source?.isAlive() != true ||
            target.Object != null || target.WorldScope?.IsValid() == false)
            return false;

        Vector2 point = target.Position;
        float squared = (point - source.current_position).sqrMagnitude;
        if (!(squared > .0001f && squared <= Range * Range)) return false;
        return WallSparkContact.TileAt(map, point) is { } tile &&
            target.WorldScope?.Allows(AbilityId, tile) != false;
    }

}
