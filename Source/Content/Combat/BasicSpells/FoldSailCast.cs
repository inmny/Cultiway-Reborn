using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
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
internal sealed class FoldSailCast(ActiveAbilityTarget order, float paymentPower = 1f, bool trimSide = false,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FoldSail", "skills/haste_blessing",
        Cost, 0f, 0f, Create, ActiveAbilityTargetMode.Self)
    {
        Channel = ActiveAbilityChannel.World,
        Mobility = ActiveAbilityCastMobility.Mobile,
        Ready = CanStart,
        AimRule = (caster, target) => CanUse(caster, target),
        PayOnEffect = true,
        Pattern = new("#A9DACC")
        {
            RepeatSelf = true,
            PayOnEffect = true,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.GroundContact],
            Release = FoldTime,
            Effect = FoldTime,
            Create = (input, aim, part, look, _) =>
                CanUse(input.Source, aim) ? new FoldSailCast(aim, part.Slot.Power, part.Slot.Primary, look) : null,
        },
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

    /// <summary>本次的画布、最近一次实际滑行的方向和人物画面尺度。</summary>
    private FoldSailDrawing drawing;
    private FoldSailGrandDrawing grand;
    private Vector2 direction;
    private float size;

    /// <summary>画面分别读原版地影和整身的实际位置，接地时固定最后的收势点。</summary>
    private Vector3 foot;
    private Vector2 shadowAnchor, bodyAnchor;
    private bool atGround;

    /// <summary>本次时钟、结束起势的时点及那一刻帆片折到的程度。</summary>
    private float time, settledAt = -1f, folded;

    /// <summary>只有实际减速且有人等接续时才观察后续落地。</summary>
    private bool watchLanding;

    /// <summary>实际付费减速后，巨帆才绷紧受风的帆边。</summary>
    private bool braked;

    /// <summary>巨帆有足够时间逐帆退场，实际制动的时点仍由原术决定。</summary>
    private float SettleDuration => appearance.Target > 1f ? .96f : SettleTime;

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

    /// <summary>由基础法术登记创建。灵力在收拢实际生效时支付。</summary>
    /// <param name="input">共用入口确认的施术者。</param>
    /// <param name="request">实际自身请求。</param>
    internal static FoldSailCast Create(PixelWorldCastInput input, ActiveAbilityTarget request) =>
        CanUse(input.Source, request) ? new FoldSailCast(request) : null;

    /// <summary>以出招时的实际横速决定帆片朝哪边压折，整身与原版地影照常绘制。</summary>
    /// <param name="input">共用入口交付的施放资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        direction = Horizontal(Source).normalized;
        size = Mathf.Clamp(SpatialActorPose.Height(Source), .66f, 1.4f);
        if (appearance.Target > 1f) grand = Own(new FoldSailGrandDrawing(Root));
        else drawing = Own(new FoldSailDrawing(Root));
        ReadPose();
        Note("收帆起势", EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>原版走完当前拍后先查落地，再检查权限和滑速，最后决定是否付费减速。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (!atGround) ReadPose();
        if (!Allows(Map, order, foot))
        {
            Cancel();
            return;
        }

        if (settledAt >= 0f)
        {
            CheckLanding();
            if (time - settledAt >= SettleDuration && !watchLanding)
            {
                Note("收帆散尽", EffectEventKind.Completed);
                Complete();
            }
            else Draw();
            return;
        }

        folded = Mathf.Clamp01(time / FoldTime);
        if (atGround)
            Settle("收帆提前落地", EffectEventKind.Recovering);
        else if (!HasNativeSlide(Source))
            Settle("收帆滑势中断", EffectEventKind.Recovering);
        else
        {
            direction = Horizontal(Source).normalized;
            if (time >= FoldTime) Brake();
        }
        Draw();
    }

    /// <summary>付款后只改变原版水平滑速，侧帆在斜滑时再收掉较弱的侧向分量。</summary>
    private void Brake()
    {
        using var payment = ConstructionResources.TryBegin(Source.GetExtend(), "wakan", Cost * paymentPower);
        if (payment == null)
        {
            Settle("收帆灵力不足", EffectEventKind.Recovering);
            return;
        }

        float reduction = ReduceSlide(Source, order.RuntimeData.ResolveEffectScale(), trimSide, out bool turned);
        if (turned) direction = Horizontal(Source).normalized;
        payment.Commit();
        braked = true;
        watchLanding = ObservesResults;
        Settle(turned ? "收帆截侧风" : "收帆减速", EffectEventKind.WorldResult,
            reduction);
    }

    internal static float ReduceSlide(Actor actor, float effectScale, bool trimSide, out bool turned)
    {
        float before = Horizontal(actor).magnitude;
        float kept = 1f - Mathf.Clamp01((1f - SpeedKept) * effectScale);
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

    /// <summary>原版脚点落地才交出落点。其他招式接管高度或超过观察时限即停止等待。</summary>
    private void CheckLanding()
    {
        if (!watchLanding) return;
        if (time - settledAt > LandingWindow || ConstructedActorImpulse.Owns(Source) ||
            BodyControlState.ControlsHeight(Source.id) || Source.isInAir() || Source.isInsideSomething())
        {
            watchLanding = false;
            return;
        }
        if (Source.position_height > 0f && !atGround && Source.under_forces) return;
        watchLanding = false;
        if (Source.position_height > 0f) return;

        Note("收帆确认落地", EffectEventKind.WorldResult);
        ReportResult(SpellResultKind.GroundContact, (Vector2)foot, direction, Source.id, amount: 1f);
    }

    /// <summary>在本次读到的实际位置进入收尾，保证只结算一次。</summary>
    /// <param name="phase">本次结果的事件名称。</param>
    /// <param name="kind">本次结果的事件类别。</param>
    /// <param name="strength">实际减少的每世界秒水平格数。</param>
    private void Settle(string phase, EffectEventKind kind, float? strength = null)
    {
        settledAt = time;
        Note(phase, kind, strength);
    }

    /// <summary>读取当前足点及原版绘图使用的跳动、抖动偏移。</summary>
    private void ReadPose()
    {
        foot = SpatialActorPose.Foot(Source);
        atGround = OnGround(Source);
        shadowAnchor = (Vector2)foot + Source.shake_offset;
        bodyAnchor = shadowAnchor + Source.move_jump_offset + Vector2.up * foot.z;
    }

    /// <summary>将实际离地位置和当前折叠时点传给画布。</summary>
    private void Draw()
    {
        float settle = settledAt < 0f ? 0f : Mathf.Clamp01((time - settledAt) / SettleDuration);
        if (grand != null)
        {
            float growth = Mathf.InverseLerp(1f, appearance.Target, appearance.At(time, appearance.Seconds));
            float span = Mathf.Lerp(Mathf.Lerp(1f, appearance.Target, .58f), appearance.Target, growth);
            grand.Draw(shadowAnchor, bodyAnchor, direction, span, folded, settle, braked);
            return;
        }
        drawing.Draw(shadowAnchor, bodyAnchor, foot.z, direction, size, folded, settle);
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
        !ConstructedActorImpulse.Owns(actor) && !BodyControlState.ControlsHeight(actor.id) &&
        Horizontal(actor).sqrMagnitude >= MinimumSpeed * MinimumSpeed;

    /// <summary>确认人物所在的实际格子仍在本次施放许可内。</summary>
    /// <param name="map">本次所属的世界。</param>
    /// <param name="request">本次请求携带的许可。</param>
    /// <param name="point">人物实际所在的地图位置。</param>
    private static bool Allows(MapBox map, in ActiveAbilityTarget request, Vector2 point) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)) is { } tile &&
        request.WorldScope?.IsValid() != false && request.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>中断时用最后一次实际画过的足点记录收尾。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world && SourceAlive)
            Note("收帆中止", EffectEventKind.Interrupted);
    }

    /// <summary>将事件和实际脚高交给原版实录。</summary>
    /// <param name="phase">发生的阶段。</param>
    /// <param name="kind">事件类别。</param>
    /// <param name="strength">实际减少的每世界秒水平格数。</param>
    private void Note(string phase, EffectEventKind kind, float? strength = null) =>
        Report(phase, foot, time, direction, Source.id, kind: kind, strength: strength, height: foot.z);
}
