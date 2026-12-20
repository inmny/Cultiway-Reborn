using Cultiway.Core.Visuals.ActorActions;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在一次原版腾空受力中收帆减速，仍由原版走完余下的起落。</summary>
/// <param name="order">本次自身施放附带的世界许可。</param>
/// <param name="paymentPower">本拍收费使用的主位作用量倍率。</param>
/// <param name="trimSide">折住侧帆，把斜滑收向原本占优的方向。</param>
/// <param name="appearance">帆片外观的生长幅度和时长。</param>
internal static class FoldSailCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FoldSail", "skills/haste_blessing",
        Cost, 0f, 0f, ActiveAbilityTargetMode.Self)
    {
        Channel = ActiveAbilityChannel.World,
        Mobility = ActiveAbilityCastMobility.Mobile,
        Ready = CanStart,
        AimRule = (caster, target) => CanUse(caster, target),
        PayOnEffect = true,
    };

    /// <summary>基础法术登记编号和生效时的灵力费用。</summary>
    internal const string AbilityId = "basic.fold_sail";
    internal const float Cost = 4f;

    /// <summary>只在横速达到每世界秒半格时受理，生效后保留当时的六成横速。</summary>
    private const float MinimumSpeed = .5f, SpeedKept = .6f;

    /// <summary>收拢与退场用的世界秒数。</summary>
    internal const float FoldTime = .10f, SettleTime = .14f;

    /// <summary>成功收帆后，至多等这么多世界秒来确认原版落地。</summary>
    internal const float LandingWindow = 3f;

    /// <summary>让基础法术栏只在原版受力离地且有足够滑速时开放。</summary>
    /// <param name="source">施术者。</param>
    internal static bool CanStart(Actor source) =>
        source?.data != null && source.isAlive() && !OnGround(source) && HasNativeSlide(source);

    /// <summary>受理前核对自身目标、当前受力和实际地块许可。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="request">实际自身请求。</param>
    internal static bool CanUse(Actor source, in ActiveAbilityTarget request) =>
        (request.Object == null || request.Object == source) && CanStart(source) &&
        Allows(World.world, request, source.current_position);

    internal static float ReduceSlide(Actor actor, float effectScale, bool trimSide, out bool turned)
    {
        float before = Horizontal(actor).magnitude;
        float kept = Kept(effectScale);
        actor.velocity.x *= kept;
        actor.velocity.y *= kept;
        turned = trimSide && actor.velocity.x != 0f && actor.velocity.y != 0f;
        if (turned)
        {
            if (Mathf.Abs(actor.velocity.x) >= Mathf.Abs(actor.velocity.y)) actor.velocity.y = 0f;
            else actor.velocity.x = 0f;
        }
        return before - Horizontal(actor).magnitude;
    }

    /// <summary>原版水平位移取速度分量与其倍率的乘积。</summary>
    /// <param name="actor">正在检查的施术者。</param>
    internal static Vector2 Horizontal(Actor actor) => (Vector2)actor.velocity * actor.velocity_speed;

    /// <summary>原版落地及模组已有承托都结束这次空中收势。</summary>
    /// <param name="actor">正在检查的施术者。</param>
    private static bool OnGround(Actor actor) =>
        actor.position_height <= 0f || ConstructedActorImpulse.TryGetSurface(actor, out _);

    /// <summary>只接受仍由原版推进并有足够滑速的受力。</summary>
    /// <param name="actor">正在检查的施术者。</param>
    private static bool HasNativeSlide(Actor actor) =>
        actor.under_forces &&
        actor.asset is { can_be_moved_by_powers: true, is_boat: false } &&
        !actor.isInAir() && !actor.isInsideSomething() &&
        !ConstructedActorImpulse.Owns(actor) && !ActorActionControl.ControlsHeight(actor.id) &&
        Horizontal(actor).sqrMagnitude >= MinimumSpeed * MinimumSpeed;

    /// <summary>确认人物所在的实际格子仍在本次施放许可内。</summary>
    /// <param name="map">本次所属的世界。</param>
    /// <param name="request">本次请求携带的许可。</param>
    /// <param name="point">人物实际所在的地图位置。</param>
    private static bool Allows(MapBox map, in ActiveAbilityTarget request, Vector2 point) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)) is { } tile &&
        request.WorldScope?.IsValid() != false && request.WorldScope?.Allows(AbilityId, tile) != false;

    internal static float Kept(float effectScale) => 1f - Mathf.Clamp01((1f - SpeedKept) * effectScale);
}
