using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Const;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Usage;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在一名快速下落的友方脚下撑开半片风羽，接续一次向下的真实速度。</summary>
internal sealed class FeatherBrakeCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FeatherBrake", "skills/purification_wave",
        Cost, Range, 0f,
        Create, ActiveAbilityTargetMode.Object)
    {
        Relation = SkillUseTargetRelation.Friendly,
        PrepareWithAim = true,
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Support,
        Pattern = new("#B9CDCB")
        {
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Effect = GatherTime,
            Results = [SpellResultKind.GroundContact],
            Create = (input, request, part, appearance, _) => CanTarget(input.Source, request)
                ? new FeatherBrakeCast(request, (Actor)request.Object, part.Slot.Primary, appearance)
                : null,
        },
    };

    /// <summary>公共施放表使用的编号、灵力消耗和水平点选距离。</summary>
    internal const string AbilityId = "basic.feather_brake";
    internal const float Cost = 4f, Range = 3.8f;

    /// <summary>起势、实羽收尽、空收和观察落地所用的世界秒数。</summary>
    internal const float GatherTime = .14f, FeatherTime = .26f, EmptyTime = .14f, LandingWatch = .65f;

    /// <summary>实羽巨相的回折时间，仍沿用原术的真实落地观察时限。</summary>
    internal const float GrandFeatherTime = .88f;

    /// <summary>受理所需的最小下落速度，以及默认作用量下保留的下落比例。</summary>
    private const float MinFallSpeed = 2f, RetainedFall = .45f;

    /// <summary>主阵位同时刹住横漂，保留少量原来的水平速度。</summary>
    private const float RetainedDrift = .25f;
    private readonly bool holdDrift;

    /// <summary>点选时的请求和受术者身份。</summary>
    private readonly ActiveAbilityTarget order;
    private readonly Actor recipient;
    private readonly ActorData recipientData;
    private readonly long recipientId;

    /// <summary>当前脚点、风羽尺度和虚边伸出的方向。</summary>
    private Vector3 foot;
    private float width;
    private bool mirror;
    private FeatherBrakeDrawing drawing;

    /// <summary>当前阵位的巨相资料和画层，普通缓羽只绘制原来的小羽。</summary>
    private readonly SpellAppearance appearance;
    private FeatherBrakeGrandDrawing grand;

    /// <summary>施放时钟、单次结算时刻和已经确认的结算结果。</summary>
    private float time, resolvedAt = -1f, landedAt = -1f;
    private bool braked, landed;

    /// <summary>结算后的风羽可以自行收尽。</summary>
    protected override bool SurvivesSource => resolvedAt >= 0f;

    /// <summary>固定点选身份，防止收势时对象池换人。</summary>
    /// <param name="order">正式受理的点选请求。</param>
    /// <param name="recipient">通过受理检查的友方人物。</param>
    /// <param name="holdDrift">是否同时减轻横向滑行。</param>
    /// <param name="appearance">巨相的最大尺寸和生长时长。</param>
    private FeatherBrakeCast(in ActiveAbilityTarget order, Actor recipient, bool holdDrift = false,
        SpellAppearance appearance = default)
    {
        this.order = order;
        this.recipient = recipient;
        this.holdDrift = holdDrift;
        this.appearance = appearance;
        recipientData = recipient.data;
        recipientId = recipient.id;
    }

    /// <summary>支付前核对友方、当前水平距离和真实离地下落。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="request">人物、阵营及本次地块许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request) =>
        source?.data != null && source.isAlive() && request.Object is Actor { data: not null } actor &&
        actor != source && actor.isAlive() && InRange(source, actor) &&
        SkillTargetRelationResolver.IsFriendly(source, actor, request.AttackKingdom) &&
        Allowed(World.world, actor.current_position, request) && TryFallingVelocity(actor, out _);

    /// <summary>供基础法术登记使用，只有当前仍能受理才建立施放。</summary>
    /// <param name="input">共用入口交付的施术者与瞄准资料。</param>
    /// <param name="request">本次实际点选。</param>
    internal static FeatherBrakeCast Create(PixelWorldCastInput input, ActiveAbilityTarget request) =>
        CanTarget(input.Source, request) ? new FeatherBrakeCast(request, (Actor)request.Object) : null;

    /// <summary>把未展开的羽梗放在受术者原版脚下。</summary>
    /// <param name="input">共用入口交付的施放资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        foot = SpatialActorPose.Foot(recipient);
        width = Mathf.Clamp(SpatialActorPose.Height(recipient) * .86f, .66f, 1.12f);
        if (holdDrift) width *= 1.18f;
        mirror = foot.x < Source.current_position.x;
        drawing = Own(new FeatherBrakeDrawing(Root));
        if (appearance.Target > 1f)
            grand = Own(new FeatherBrakeGrandDrawing(Root, appearance));
        Note("缓羽起势", EffectEventKind.Preparing);
        drawing.Gather(foot, width, mirror, 0f);
        grand?.Draw(foot, mirror, 0f, 0f, false, -1f);
    }

    /// <summary>用当前脚点和速度逐帧核对目标，到时只交接一次受力。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (resolvedAt >= 0f)
        {
            Recover();
            return;
        }

        if (!SameRecipient || !SkillTargetRelationResolver.IsFriendly(Source, recipient, order.AttackKingdom))
        {
            Resolve("缓羽目标失效空收");
            return;
        }
        if (!InRange(Source, recipient))
        {
            Resolve("缓羽出界空收");
            return;
        }

        foot = SpatialActorPose.Foot(recipient);
        if (OnGround(recipient))
            Resolve("缓羽提前落地空收");
        else if (!Allowed(Map, foot, order) || !TryFallingVelocity(recipient, out Vector3 before))
            Resolve("缓羽下落失效空收");
        else
        {
            if (Mathf.Abs(before.x) > .05f) mirror = before.x > 0f;
            if (time >= GatherTime) Brake(before);
            else
            {
                drawing.Gather(foot, width, mirror, time / GatherTime);
                grand?.Draw(foot, mirror, time, 0f, false, -1f);
            }
        }
    }

    /// <summary>减轻下落。主阵位还约束侧滑，按读回的实际速度分别记下两项结果。</summary>
    /// <param name="before">目标当前的世界速度。</param>
    private void Brake(Vector3 before)
    {
        Vector3 after = Brake(recipient, before, order.RuntimeData.ResolveEffectScale(), holdDrift);
        braked = after.z < 0f && after.z > before.z;
        if (braked && holdDrift)
        {
            float reduced = ((Vector2)before).magnitude - ((Vector2)after).magnitude;
            if (reduced > .05f) Note("缓羽止漂", EffectEventKind.Contact, reduced);
        }
        Resolve(braked ? "缓羽命中" : "缓羽受力未成空收", braked ? after.z - before.z : null);
    }

    internal static Vector3 Brake(Actor actor, Vector3 before, float strength, bool holdDrift = false)
    {
        float retained = Mathf.Pow(RetainedFall, strength);
        float drift = holdDrift ? RetainedDrift : 1f;
        Vector3 next = new(before.x * drift, before.y * drift, before.z * retained);
        ConstructedActorImpulse.BeginDirected(actor, next, 0f, ConstructedAbilityService.BodyTerrain);
        ConstructedAbilityService.NotifyActorChanged(actor);
        return ConstructedActorImpulse.Velocity(actor);
    }

    /// <summary>从此只收势，命中事件记录实际减掉的下落速度。</summary>
    /// <param name="phase">命中或空收的实际结果。</param>
    /// <param name="change">命中时读回的竖直速度差。</param>
    private void Resolve(string phase, float? change = null)
    {
        resolvedAt = time;
        Note(phase, braked ? EffectEventKind.Contact : EffectEventKind.Recovering, change);
        drawing.Fold(foot, width, mirror, braked, 0f);
        grand?.Draw(foot, mirror, time, 0f, braked, -1f);
    }

    /// <summary>让实羽随脚收拢，命中后只观察受术者的真实落地。</summary>
    private void Recover()
    {
        float age = time - resolvedAt;
        float duration = braked ? (grand == null ? FeatherTime : GrandFeatherTime) : EmptyTime;
        bool same = SameRecipient;
        if (braked && !landed && same)
        {
            foot = SpatialActorPose.Foot(recipient);
            if (OnGround(recipient))
            {
                landed = true;
                landedAt = time;
                Note("缓羽落地", EffectEventKind.WorldResult);
                if (foot.z <= .04f && Allowed(Map, foot, order))
                    ReportResult(SpellResultKind.GroundContact, foot, mirror ? Vector2.left : Vector2.right, recipientId);
            }
        }
        if (age >= duration && (!braked || landed || !same || age >= LandingWatch))
        {
            Note("缓羽散尽", EffectEventKind.Completed);
            Complete();
            return;
        }

        float nativeAge = age / (braked ? FeatherTime : EmptyTime);
        drawing.Fold(foot, width, mirror, braked, landed ? Mathf.Max(.65f, nativeAge) : nativeAge);
        grand?.Draw(foot, mirror, time, age / duration, braked, landed ? time - landedAt : -1f);
    }

    /// <summary>仍可追踪同一名活着的受术者。</summary>
    private bool SameRecipient => recipient.data == recipientData && recipient.data.id == recipientId &&
        recipient.isAlive() && !recipient.isRekt();

    /// <summary>人物停在原版地面或已由共用运动确认承托时，视为落地。</summary>
    /// <param name="actor">实际受术者。</param>
    internal static bool OnGround(Actor actor) =>
        actor.position_height <= 0f || ConstructedActorImpulse.TryGetSurface(actor, out _);

    /// <summary>取得真实下落速度。原版额外下落仅在共用受力尚未接管时计入。</summary>
    /// <param name="actor">实际受术者。</param>
    /// <param name="velocity">同一世界坐标下的横向和竖直速度。</param>
    internal static bool TryFallingVelocity(Actor actor, out Vector3 velocity)
    {
        velocity = default;
        if (World.world is not { } map || actor.asset is not { can_be_moved_by_powers: true } ||
            OnGround(actor) || actor.isImmovable() || actor.isInAir() || actor.is_inside_boat ||
            actor.data.hasFlag(ContentActorDataKeys.IsFlying_flag) || BodyControlState.ControlsHeight(actor.id) ||
            ConstructedActorImpulse.TryBody(actor.id, out _) ||
            ConstructedActorImpulse.TryRadialFoot(actor.id, map.getCurWorldTime(), out _)) return false;

        float massGravity = actor.stats["mass"] * SimGlobals.m.gravity;
        if (!(massGravity > 0f)) return false;
        velocity = ConstructedActorImpulse.Velocity(actor);
        if (actor.asset.update_z && !ConstructedActorImpulse.Owns(actor)) velocity.z -= massGravity;
        return velocity.z <= -MinFallSpeed;
    }

    /// <summary>施放距离采用两人的当前水平位置。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="actor">实际受术者。</param>
    private static bool InRange(Actor source, Actor actor) =>
        (actor.current_position - source.current_position).sqrMagnitude <= Range * Range;

    /// <summary>按脚下实际地块核对本次世界许可。</summary>
    /// <param name="map">施放所属世界。</param>
    /// <param name="point">受术者的水平位置。</param>
    /// <param name="request">携带本次许可的请求。</param>
    private static bool Allowed(MapBox map, Vector2 point, in ActiveAbilityTarget request) =>
        map?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)) is { } tile &&
        (request.WorldScope == null || request.WorldScope.IsValid() && request.WorldScope.Allows(AbilityId, tile));

    /// <summary>记录最后的脚点高度及实际结果，供原版录像对时。</summary>
    /// <param name="phase">实际发生的阶段。</param>
    /// <param name="kind">阶段的事件类别。</param>
    /// <param name="change">命中时实际减掉的竖直速度。</param>
    private void Note(string phase, EffectEventKind kind, float? change = null) =>
        Report(phase, foot, time, mirror ? Vector2.left : Vector2.right, recipientId,
            kind: kind, strength: change, height: foot.z);
}
