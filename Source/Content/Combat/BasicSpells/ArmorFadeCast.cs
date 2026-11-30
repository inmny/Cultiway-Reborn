using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从被选中的敌人脚边折起薄影，只在真实接触时施加一次破甲。</summary>
/// <param name="order">正式入口传来的点选人物和任务边界。</param>
internal sealed class ArmorFadeCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.ArmorFade", "stats/IronArmor",
        Cost, Range, 0f, target => new ArmorFadeCast(target), ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Control,
        Pattern = new("#cf9ee4")
        {
            Release = LiftAt,
            Effect = ContactAt,
            Results = [SpellResultKind.Arrived],
            VisualScale = true,
            VisualGrowth = true,
            Create = (_, aim, _, shape, _) => new ArmorFadeCast(aim, shape),
        },
    };

    /// <summary>登记编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.armor_fade";
    internal const float Cost = 5f, Range = 5f;

    /// <summary>起折、触及、基础状态时长和收影时长，单位为世界秒。</summary>
    internal const float LiftAt = .07f, ContactAt = .22f, Duration = 1f, RetractTime = .14f;

    /// <summary>点选的人物及其原身份，防止对象池换人后演出跟错。</summary>
    private readonly Actor target = order.Object as Actor;
    private ActorData targetData;

    /// <summary>施放时的来源身份、战力、时长倍率，以及本次真正取得的状态。</summary>
    private long sourceId;
    private float sourcePower, requestedDuration;
    private Entity applied;

    /// <summary>上次有效的落点、离地高度、显示偏移及薄影所朝的身体侧面。</summary>
    private Vector3 foot;
    private Vector2 bodyOffset;
    private float bodyHeight, side;

    /// <summary>实录和作画使用的实际阶段时钟。</summary>
    private float time, settledAt = -1f, retractAt = -1f, previousStatusAge, statusDuration;
    private bool lifted;

    /// <summary>从当前折起的位置收回，避免空收时突然抬高影片。</summary>
    private float rise, statusAge = -1f;

    /// <summary>由共用施放管理的三层画面。</summary>
    private ArmorFadeDrawing drawing;

    /// <summary>随同一个蚀甲目标折起和收回的巨相画面。</summary>
    private ArmorFadeGrandDrawing grand;

    /// <summary>只要真实破甲已施加，余势继续由目标身上的状态决定。</summary>
    protected override bool SurvivesSource => statusAge >= 0f;

    /// <summary>受理和触及时采用同一套敌我、射程与任务范围检查。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="request">指定人物与本次任务范围。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget request)
    {
        if (request.Object is not Actor { data: not null } receiver ||
            !SkillTargetRelationResolver.IsHostile(source, receiver, request.AttackKingdom) ||
            !((receiver.current_position - source.current_position).sqrMagnitude <= Range * Range))
            return false;

        Vector2 point = receiver.current_position;
        WorldTile tile = World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && (request.WorldScope is not { } scope ||
            scope.IsValid() && scope.Allows(AbilityId, tile));
    }

    /// <summary>固定受理时的来源、目标和贴身方向，先在实地画出一小块暗影。</summary>
    /// <param name="input">共用施放入口交来的位置。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        if (!CanTarget(Source, order))
        {
            Report("蚀甲目标无效", input.Target, 0f, Vector2.zero, kind: EffectEventKind.Interrupted);
            return;
        }

        targetData = target.data;
        sourceId = Source.id;
        var caster = Source.GetExtend();
        sourcePower = caster.GetPowerLevel();
        requestedDuration = Duration * SkillCasterContextService.Resolve(caster).EffectScale;
        float fromSide = Source.current_position.x - target.current_position.x;
        side = Mathf.Abs(fromSide) > .01f ? Mathf.Sign(fromSide) : target.flip ? 1f : -1f;
        TrackTarget();
        drawing = Own(new ArmorFadeDrawing(Root));
        if (appearance.Target > 1f) grand = Own(new ArmorFadeGrandDrawing(Root));
        Note("蚀甲受理", EffectEventKind.Accepted, foot);
        Draw();
    }

    /// <summary>先跟随选中的敌人，触及时结算一次，之后只读取实际状态并收影。</summary>
    /// <param name="elapsed">本次施放经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (drawing == null)
        {
            Complete();
            return;
        }
        if (elapsed <= time) return;
        time = elapsed;

        if (retractAt < 0f)
        {
            if (settledAt < 0f)
            {
                if (TargetAlive && CanTarget(Source, order))
                {
                    TrackTarget();
                    rise = Mathf.InverseLerp(LiftAt, ContactAt, time);
                    if (!lifted && time >= LiftAt)
                    {
                        lifted = true;
                        Note("蚀甲折起", EffectEventKind.Released, foot);
                    }
                    if (time >= ContactAt) Settle();
                }
                else
                {
                    Note("蚀甲失去目标", EffectEventKind.WorldResult, foot);
                    Retract();
                }
            }
            else if (ReadAppliedStatus())
            {
                TrackTarget();
                statusAge = time - settledAt;
            }
            else Retract();
        }

        if (retractAt >= 0f && time - retractAt >= RetractTime)
        {
            Note("蚀甲收尽", EffectEventKind.Completed, foot);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>施加时锁定的仍是当初被点选的人物。</summary>
    private bool TargetAlive => target.data == targetData && !target.isRekt() && target.isAlive();

    /// <summary>用地面脚点和原版步跳、受击偏移定位亮面，分别保留地面与人物位置。</summary>
    private void TrackTarget()
    {
        foot = SpatialActorPose.Foot(target);
        bodyOffset = target.move_jump_offset + target.shake_offset;
        bodyHeight = Mathf.Clamp(SpatialActorPose.Height(target), .55f, 2.25f);
    }

    /// <summary>由共用状态入口处理战力压制与同源刷新，只用返回的实际状态确认成功。</summary>
    private void Settle()
    {
        settledAt = time;
        Vector3 touch = foot + ArmorFadeDrawing.ContactOffset(side, bodyHeight);
        Note("蚀甲触及", EffectEventKind.Contact, touch);
        applied = CombatStatusEffects.ApplyConfirmedStatus(target, StatusEffects.ArmorBreak, requestedDuration, Source, sourcePower);
        if (ReadAppliedStatus())
        {
            statusAge = 0f;
            Note("蚀甲生效", EffectEventKind.WorldResult, touch, statusDuration);
            // 后招以蚀甲成功时的真实脚点为发端。抵抗或离开射程都不会交出结果。
            Vector2 direction = ((Vector2)foot - (Vector2)Source.current_position).normalized;
            ReportResult(SpellResultKind.Arrived, foot, direction, targetData.id, statusDuration);
            return;
        }

        Note("蚀甲抵抗", EffectEventKind.WorldResult, touch);
        Retract();
    }

    /// <summary>驱散、到期或同一状态被后来动作刷新后，本次画面如实退出。</summary>
    private bool ReadAppliedStatus()
    {
        if (!TargetAlive || applied.IsNull || applied.Tags.Has<TagRecycle>() ||
            !CombatStatusEffects.TryGetStatus(target, StatusEffects.ArmorBreak, Source, out Entity current) ||
            current != applied || current.GetComponent<StatusComponent>().SourceActorId != sourceId)
            return false;

        float age = current.GetComponent<AliveTimer>().value;
        float duration = current.GetComponent<AliveTimeLimit>().value;
        if (age < previousStatusAge || age >= duration || statusAge >= 0f && duration != statusDuration) return false;
        previousStatusAge = age;
        statusDuration = duration;
        return true;
    }

    /// <summary>从最后一次有效画面收回，停止展开亮缺口。</summary>
    private void Retract()
    {
        retractAt = time;
        Note("蚀甲收影", EffectEventKind.Recovering, foot);
    }

    /// <summary>只送入当前真实脚点、动作进度与已确认的破甲时间。</summary>
    private void Draw()
    {
        float close = retractAt < 0f ? 0f : Mathf.InverseLerp(0f, RetractTime, time - retractAt);
        drawing.Draw(foot, bodyOffset, bodyHeight, side, rise, statusAge, close, retractAt < 0f);
        grand?.Draw(foot, side, appearance.At(time, appearance.Seconds), rise, statusAge, close);
    }

    /// <summary>在原世界记录提前结束，交由共用入口归还画层。</summary>
    protected override void OnCancel()
    {
        if (!Finished && drawing != null && Map == World.world)
            Note("蚀甲中止", EffectEventKind.Interrupted, foot);
    }

    /// <summary>用真实地面位置和独立高度记下每个阶段。</summary>
    /// <param name="phase">实录事件名。</param>
    /// <param name="kind">事件类别。</param>
    /// <param name="point">脚点或局部触点。</param>
    /// <param name="value">状态实际持续的世界秒数。</param>
    private void Note(string phase, EffectEventKind kind, Vector3 point, float value = 0f) =>
        Report(phase, point, time, new Vector2(side, 0f), targetData.id, kind: kind, strength: value, height: point.z);
}
