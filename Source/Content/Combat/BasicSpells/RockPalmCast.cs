using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>收身凝成贴地石掌，推出后在第一个敌人或挡面前停住。</summary>
/// <param name="order">点地请求及本次施放可用的世界范围。</param>
/// <param name="widthScale">石掌横向展开的倍率，宽掌推出得更慢。</param>
/// <param name="appearance">巨相石脊的高度与生长时间。</param>
/// <param name="targets">整阵已经结算过的敌人。</param>
internal static partial class RockPalmCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.RockPalm", "element_root/earth",
        Cost, Range, 0f, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
    };

    /// <summary>登记编号、灵力消耗和最远选点距离。</summary>
    internal const string AbilityId = "basic.rock_palm";
    internal const float Cost = 5f, Range = 4f;

    /// <summary>蓄势、松开站姿及散尽碎角的世界秒数。</summary>
    internal const float Windup = .22f, Recover = .19f, Fade = .28f;

    /// <summary>最长滑行时间及减伤前的土伤。</summary>
    internal const float FullTravel = .30f, BaseDamage = 15f;

    /// <summary>检查脚下地面和选点，可朝墙面瞄准。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="order">提交给正式施放入口的选点。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget order)
    {
        MapBox map = World.world;
        if (map == null || source?.data == null || !source.isAlive() || !Steady(source) ||
            ActorActionControl.IsBusy(source.id) || order.Object != null ||
            order.WorldScope?.IsValid() == false) return false;

        Vector2 foot = source.current_position;
        float squared = ((Vector2)order.Position - foot).sqrMagnitude;
        if (!(squared > .000001f && squared <= Range * Range)) return false;
        WorldTile ground = TileAt(map, foot);
        return Allows(order, ground) && OpenGround(ground) && Allows(order, TileAt(map, order.Position));
    }

    /// <summary>检查施术者仍踩在地上，能够完成固定脚位的准备动作。</summary>
    /// <param name="actor">施术者。</param>
    internal static bool Steady(Actor actor) => actor.position_height <= .03f && !actor.isInAir() &&
        !actor.asset.is_boat && !actor.isInsideSomething() && !actor.under_forces;
}
