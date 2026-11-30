using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.SkillLibV3.Effects;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>跟住点选的敌人，短蓄势后尝试冰封一次，成功时随实际状态显示冰棱。</summary>
/// <param name="order">正式入口给出的点选对象、敌我归属和任务范围。</param>
/// <param name="brittleDuration">主阵位通过冰封后附带的破甲秒数，普通阵位为零。</param>
/// <param name="appearance">阵位自己的冰棱形态及生长时间。</param>
internal sealed class IceLockCast(ActiveAbilityTarget order, float brittleDuration = 0f,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.IceLock", "skill_modifiers/freeze",
        Cost, Range, 0f, target => new IceLockCast(target), ActiveAbilityTargetMode.Object)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Role = BasicSpellRole.Control,
        Pattern = new("#b7f1fa")
        {
            Effect = Windup,
            Power = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Frozen],
            Create = (_, target, part, look, _) =>
                new IceLockCast(target, part.Slot.Primary ? BrittleTime * part.Slot.Power : 0f, look)
        },
    };

    /// <summary>登记编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.ice_lock";
    internal const float Cost = 5f, Range = 4.5f;

    /// <summary>蓄势、基础冻结、散霜和碎冰时长，单位为世界秒。</summary>
    internal const float Windup = .18f, FreezeTime = .8f, FadeTime = .10f, ShatterTime = .26f;

    /// <summary>主阵位的基础短破甲时长，可在冰棱碎后短暂保留。</summary>
    private const float BrittleTime = 1.2f;

    /// <summary>受理的人物及其原身份，避免人物被回收后跟错对象。</summary>
    private readonly Actor target = order.Object as Actor;
    private ActorData targetData;

    /// <summary>受理时的来源战力及共享入口返回的本次冰封。</summary>
    private float sourcePower;
    private Entity freeze;

    /// <summary>最近一次有效的脚点、原版显示偏移、身高和结晶朝向。</summary>
    private Vector3 foot;
    private Vector2 bodyOffset;
    private float bodyHeight, side;

    /// <summary>经过的世界时间、暗霜聚拢进度、实效计时和开始收尾的时刻。</summary>
    private float time, charge, freezeAge = -1f, freezeDuration, endingAt = -1f;

    /// <summary>足边和身侧画面由共用施放入口统一回收。</summary>
    private IceLockDrawing drawing;

    /// <summary>巨相阵位拥有独立的霜根、冰脊和碎裂画层。</summary>
    private IceLockGrandDrawing grand;

    /// <summary>巨相地面霜脉从本阵位起手时的施术脚点铺开。</summary>
    private Vector2 grandOrigin;

    /// <summary>成功施加后由目标身上的状态决定余势，来源离场也照常收尾。</summary>
    protected override bool SurvivesSource => freezeAge >= 0f;

    /// <summary>受理和触及都检查同一位敌方人物、距离和任务限制。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="request">点选人物和本次的任务范围。</param>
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

    /// <summary>记下被选中的人物，从其实际脚点开始显示暗霜。</summary>
    /// <param name="input">共用入口交来的真实施放请求。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        if (!CanTarget(Source, order))
        {
            Report("冰封目标无效", input.Target, 0f, Vector2.zero, kind: EffectEventKind.Interrupted);
            return;
        }

        targetData = target.data;
        sourcePower = Source.GetExtend().GetPowerLevel();
        float fromSide = Source.current_position.x - target.current_position.x;
        side = Mathf.Abs(fromSide) > .01f ? Mathf.Sign(fromSide) : input.Right ? 1f : -1f;
        TrackTarget();
        if (appearance.Target > 1f)
        {
            grandOrigin = Source.current_position;
            grand = Own(new IceLockGrandDrawing(Root, unchecked((int)Id), appearance));
        }
        else
            drawing = Own(new IceLockDrawing(Root, unchecked((int)Id)));
        Note("冰封蓄势", EffectEventKind.Accepted);
        Draw();
    }

    /// <summary>蓄势时跟脚并重查目标，触及只结算一次，之后按实效决定何时碎冰。</summary>
    /// <param name="elapsed">本次已经经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (drawing == null && grand == null)
        {
            Complete();
            return;
        }
        if (elapsed <= time) return;
        time = elapsed;

        if (endingAt < 0f)
        {
            if (freezeAge >= 0f)
            {
                if (ReadFreeze()) TrackTarget();
                else StartEnding("冰封碎裂");
            }
            else if (TargetAlive && CanTarget(Source, order))
            {
                TrackTarget();
                charge = Mathf.Clamp01(time / Windup);
                if (time >= Windup) Settle();
            }
            else
            {
                Note("冰封失去目标", EffectEventKind.WorldResult);
                StartEnding("冰封散霜");
            }
        }

        if (endingAt >= 0f && time - endingAt >= EndDuration)
        {
            Note("冰封收尽", EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>成功时碎冰，落空时只散去脚边暗霜。</summary>
    private float EndDuration => freezeAge < 0f ? FadeTime : grand != null ? IceLockGrandDrawing.ShatterTime : ShatterTime;

    /// <summary>仍是受理时点选的那位人物，且尚在场。</summary>
    private bool TargetAlive => target.data == targetData && !target.isRekt() && target.isAlive();

    /// <summary>贴地提醒从真实脚点取坐标，侧棱另跟原版人物显示位置。</summary>
    private void TrackTarget()
    {
        foot = SpatialActorPose.Foot(target);
        bodyOffset = target.move_jump_offset + target.shake_offset;
        bodyHeight = Mathf.Clamp(SpatialActorPose.Height(target), .65f, 2.25f);
    }

    /// <summary>共用战斗入口处理抵抗和刷新，实际持有冻结才亮起冰棱。</summary>
    private void Settle()
    {
        Note("冰封触及", EffectEventKind.Contact);
        freeze = CombatStatusEffects.ApplyConfirmedStatus(target, StatusEffects.Freeze, FreezeTime, Source, sourcePower);
        if (ReadFreeze())
        {
            Note("冰封生效", EffectEventKind.WorldResult, freezeDuration);
            Vector2 direction = ((Vector2)foot - (Vector2)Source.current_position).normalized;
            ReportResult(SpellResultKind.Frozen, foot, direction, targetData.id, freezeDuration - freezeAge,
                height: foot.z);
            if (brittleDuration > 0f)
            {
                Entity brittle = CombatStatusEffects.ApplyConfirmedStatus(
                    target, StatusEffects.ArmorBreak, brittleDuration, Source, sourcePower);
                if (!brittle.IsNull)
                    Note("冰封霜裂破甲", EffectEventKind.WorldResult, brittle.GetComponent<AliveTimeLimit>().value);
            }
            return;
        }

        Note("冰封抵抗", EffectEventKind.WorldResult);
        StartEnding("冰封散霜");
    }

    /// <summary>只追踪本次取得的那份冻结，驱散、到期或后续刷新时收尾。</summary>
    private bool ReadFreeze()
    {
        if (!TargetAlive || freeze.IsNull || freeze.Tags.Has<TagRecycle>()) return false;
        float age = freeze.GetComponent<AliveTimer>().value;
        float duration = freeze.GetComponent<AliveTimeLimit>().value;
        if (age >= duration || age < freezeAge || freezeAge >= 0f && duration != freezeDuration) return false;

        foreach (var relation in target.GetExtend().E.GetRelations<StatusRelation>())
        {
            if (relation.status != freeze) continue;
            freezeAge = age;
            freezeDuration = duration;
            return true;
        }
        return false;
    }

    /// <summary>锁住最后有效的画面位置，让余势留在原地。</summary>
    /// <param name="phase">录制中的收尾事件名。</param>
    private void StartEnding(string phase)
    {
        endingAt = time;
        Note(phase, EffectEventKind.Recovering);
    }

    /// <summary>按这一帧真实进度重画，负的收尾进度代表仍未收尾。</summary>
    private void Draw()
    {
        float ending = endingAt < 0f ? -1f : Mathf.Clamp01((time - endingAt) / EndDuration);
        if (grand != null)
            grand.Draw(foot, grandOrigin, bodyOffset, side, charge, freezeAge, ending);
        else
            drawing.Draw(foot, bodyOffset, bodyHeight, side, charge, freezeAge, ending);
    }

    /// <summary>同世界中途退出时记录原因阶段，共用入口回收画层。</summary>
    protected override void OnCancel()
    {
        if (!Finished && (drawing != null || grand != null) && Map == World.world)
            Note("冰封中断", EffectEventKind.Interrupted);
    }

    /// <summary>把每个阶段记到被选人物的实际脚点。</summary>
    /// <param name="phase">录制事件名。</param>
    /// <param name="kind">事件类别。</param>
    /// <param name="strength">成功时记录规则结算后的冻结时长。</param>
    private void Note(string phase, EffectEventKind kind, float strength = 0f) =>
        Report(phase, foot, time, new Vector2(side, 0f), targetData.id, kind: kind, strength: strength, height: foot.z);
}
