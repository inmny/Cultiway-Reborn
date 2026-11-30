using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.Shared.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在脚前压下一片短浪，只在压落的一拍向外推动实际触及的敌人。</summary>
/// <param name="order">正式施放的瞄准与地块许可。</param>
/// <param name="size">阵位实际覆盖的大小。</param>
/// <param name="appearance">浪冠升起的高度和时间。</param>
/// <param name="targets">整阵只推同一人一次时，共用的成功名单。</param>
internal static class RebuffTideCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.RebuffTide", "element_root/water",
        Cost, Range, 0f)
    {
        AimRule = (caster, _) => CanStart(caster),
        AlsoCheckDefaultAim = true,
        Role = BasicSpellRole.Control,
    };

    /// <summary>基础法术登记编号、灵力花费与最远瞄准距离。</summary>
    internal const string AbilityId = "basic.rebuff_tide";
    internal const float Cost = 5f, Range = 3f;

    /// <summary>浪面离脚的近边、最远外缘及横向半宽，单位为格。</summary>
    internal const float Near = .40f, Far = 2.20f, HalfWidth = 1.45f;

    /// <summary>蓄起、贴地滑动、回正及散尽使用的世界秒数。</summary>
    internal const float Windup = .20f, SlideTime = .11f, RecoverAfter = .16f, FinishAfter = .40f;

    /// <summary>对照脚位与真实停点所用的小间距，单位为格。</summary>
    internal const float StopGap = .016f;

    /// <summary>浪面绘制和挡路采样使用的横向格数。</summary>
    internal const int Lanes = 17;

    /// <summary>施术者身体空闲，可以从地面原地发力。</summary>
    /// <param name="actor">本次实际施术者。</param>
    internal static bool CanStart(Actor actor) =>
        WindStepCast.CanStartGroundStep(actor) && !ConstructedActorImpulse.Owns(actor) &&
        !BodyControlState.IsBusy(actor.id, BodyOccupancy.Stance);

    internal static float LaneFront(Actor caster, Vector2 origin, Vector2 forward, float lane, float size,
        ConstructionWorldScope scope, string ability)
    {
        Vector2 side = new(-forward.y, forward.x);
        Vector2 start = origin + side * (lane * HalfWidth * size) + forward * Near;
        return WindStepCast.GroundStepPathIsOpen(caster, World.world, origin, start, scope, ability)
            ? Near + OpenDistance(caster, start, forward, (Far - .34f * lane * lane) * size - Near, scope, ability)
            : Near;
    }

    internal static float OpenDistance(Actor actor, Vector2 start, Vector2 forward, float requested,
        ConstructionWorldScope scope, string ability, bool checkSupport = false)
    {
        if (checkSupport)
        {
            var terrain = ConstructedAbilityService.BodyTerrain;
            float height = SpatialActorPose.Height(actor);
            float baseHeight = terrain?.Sample(start.x, start.y) ?? 0f;
            float lastOpen = 0f;
            for (float distance = Mathf.Min(.10f, requested); ; distance = Mathf.Min(distance + .10f, requested))
            {
                Vector3 foot = start + forward * distance;
                float floor = BodyLocomotion.Floor(terrain, foot, baseHeight + height * .2f, height * .16f, height * 1.04f);
                if (Mathf.Abs(floor - baseHeight) > .0001f)
                {
                    requested = lastOpen;
                    break;
                }
                lastOpen = distance;
                if (distance >= requested) break;
            }
        }

        if (Open(requested)) return requested;
        float open = 0f, closed = requested;
        for (int check = 0; check < 8; check++)
        {
            float middle = (open + closed) * .5f;
            if (Open(middle)) open = middle;
            else closed = middle;
        }
        return Mathf.Max(0f, open - StopGap);

        bool Open(float distance) => WindStepCast.GroundStepPathIsOpen(actor, World.world,
            start, start + forward * distance, scope, ability);
    }

    /// <summary>鞋底必须贴在原版地面，划船、飘浮及搭乘中的人物不参与。</summary>
    /// <param name="actor">浪内实际人物。</param>
    internal static bool Grounded(Actor actor) => actor.position_height == 0f && !actor.isInAir() &&
        !actor.isInsideSomething() && !actor.asset.is_boat && !actor.mustAvoidGround();

    internal static bool CanPush(Actor actor) => !actor.under_forces && !ConstructedActorImpulse.Owns(actor) &&
        actor.asset.can_be_moved_by_powers && !actor.isImmovable() && !BodyControlState.IsBusy(actor.id, BodyOccupancy.Stance);

    internal static bool PaintPose(SpriteRenderer renderer, Vector2 forward, bool facingRight, float elapsed, float after)
    {
        if (renderer.sprite == null) return false;
        float load = after >= 0f ? 0f : Mathf.SmoothStep(0f, 1f, elapsed / Windup);
        float press = after >= 0f ? Mathf.SmoothStep(1f, 0f, after / RecoverAfter) : 0f;
        Vector2 lean = forward * (.21f * press - .12f * load);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(lean.x, lean.y, -.12f * press),
            renderer.sprite.bounds.size.y * scale * .64f, renderer.transform.position, scale, null, Vector2.zero, flipX: facingRight);
        return true;
    }
}
