using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>从身前近地送出一颗炭块，只在这次跳跃落到干地时结算一次火伤。</summary>
/// <param name="order">正式受理给出的倍率、攻击归属和地图许可。</param>
/// <param name="appearance">可选的远景炭壳画法。</param>
/// <param name="targets">整阵只伤每人一次时的受伤名单。</param>
internal sealed class HoppingCoalCast(ActiveAbilityTarget order, SpellAppearance appearance = default,
    SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.HoppingCoal", "element_root/fire",
        Cost, Range, Radius, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#ff9855")
        {
            Release = ReleaseAt, Sequential = true, Power = true, GroundContact = true,
            VisualScale = true, VisualGrowth = true, Once = true,
            Create = (_, aim, _, look, shared) => new HoppingCoalCast(aim, look, shared),
            Results = [SpellResultKind.GroundContact, SpellResultKind.Damage],
        },
    };

    /// <summary>能力登记编号、灵力费用、最大点选距离和落地作用半径。</summary>
    internal const string AbilityId = "basic.hopping_coal";
    internal const float Cost = 4f, Range = 3.8f, Radius = .56f;

    /// <summary>炭心半径、拱高与减伤前的火伤。</summary>
    internal const float CoalRadius = .29f;
    private const float Lift = .88f, BaseDamage = 12f;

    /// <summary>出手、落地、回正、碎屑寿命和墙面扫掠步长，均为世界秒数。</summary>
    private const float ReleaseAt = .13f, LandAt = .61f, RecoverAt = .30f, Fade = .34f, GrandFade = .68f,
        SweepStep = .02f;

    /// <summary>点选和送炭方向，以及离手时锁定的拱线两端。</summary>
    private Vector2 aim, forward;
    private Vector3 launch, landing;
    private float apexAt;

    /// <summary>受理时确定的交战关系、一次受击请求和本次专用画层。</summary>
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;
    private HoppingCoalDrawing drawing;

    /// <summary>本帧经过时间、实际停点、停下的炭心及触面法线。</summary>
    private float time, stoppedAt = -1f;
    private Vector3 point, centre, away;
    private bool released, quenched, waitingForDamage;
    private bool Grand => appearance.Target > 1f;
    private float VisualSize(float at) => Grand ? Mathf.Min(24f, appearance.At(at, appearance.Seconds)) : 1f;

    /// <summary>炭块离手后沿原来的拱线自行结束。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>受理来源附近的干地点选，允许空地，无需选中人物。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">点选和本次地图许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) =>
        CanAimAt(source, target.Position, target);

    /// <summary>用正式入口交付的位置建立施放。</summary>
    /// <param name="input">原版人物与本次实际瞄准点。</param>
    /// <param name="target">原点选和伤害资料。</param>
    internal static HoppingCoalCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanAimAt(input.Source, input.Target, target) ? new HoppingCoalCast(target) : null;

    /// <summary>检查脚下、点选类型、距离和地图许可。水面可以在拱线下方。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">将要落下炭块的地图位置。</param>
    /// <param name="target">请求的点选类型和地图许可。</param>
    private static bool CanAimAt(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        World.world is { } map && source?.data != null && source.isAlive() && target.Object == null &&
        (point - source.current_position).sqrMagnitude <= Range * Range &&
        target.WorldScope?.IsValid() != false && WallSparkContact.IsGrounded(map, source) &&
        HoppingCoalContact.IsDry(map, point, target.WorldScope);

    /// <summary>保留瞄准点和敌我关系，在原版人物脚前露出炭芯。</summary>
    /// <param name="input">实际人物、点选和攻击归属。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        aim = input.Target;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? order.AttackKingdom ?? Source.kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Fire, damageOrigin: order.RuntimeData.DamageOrigin);
        drawing = Own(new HoppingCoalDrawing(Root, unchecked((int)Id), Grand));
        ReadLaunch(0f);
        Note("跳炭起手", launch, 0f, EffectEventKind.Preparing);
        Draw();
    }

    /// <summary>推进唯一的一跳。首次挡面或预定终点收住炭心，此后只播放余势。</summary>
    /// <param name="elapsed">经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (stoppedAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Cancel();
                return;
            }

            if (!released)
            {
                ReadLaunch(elapsed);
                if (elapsed >= ReleaseAt)
                {
                    if (!WallSparkContact.IsGrounded(Map, Source) ||
                        (aim - Source.current_position).sqrMagnitude > Range * Range)
                    {
                        Cancel();
                        return;
                    }

                    released = true;
                    landing = new Vector3(aim.x, aim.y, HoppingCoalContact.GroundAt(aim) + CoalRadius);
                    apexAt = Mathf.Lerp(ReleaseAt, LandAt, .5f + (landing.z - launch.z) / (8f * Lift));
                    Note("跳炭离手", launch, ReleaseAt, EffectEventKind.Released);
                }
            }

            if (released) Travel(elapsed);
        }

        time = elapsed;
        if (stoppedAt >= 0f && time >= stoppedAt + (Grand ? GrandFade : Fade) && !waitingForDamage)
        {
            if (Grand && stoppedAt == LandAt && !quenched && order.WorldScope?.IsValid() != false)
                HoppingCoalAfterglow.Keep(Root, Map, point, forward, VisualSize(LandAt), order.WorldScope);
            Note("跳炭散尽", point, time, EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>出手前从实时脚点取发射位置。紧贴点选时也留给炭块一段前进的空间。</summary>
    /// <param name="at">施放内时点。</param>
    private void ReadLaunch(float at)
    {
        Vector2 foot = Source.current_position;
        Vector2 offset = aim - foot;
        float distance = offset.magnitude;
        forward = distance > .001f ? offset / distance : Source.flip ? Vector2.right : Vector2.left;
        float reach = Mathf.SmoothStep(.08f, .31f, Mathf.InverseLerp(.035f, ReleaseAt, at));
        Vector2 horizontal = foot + forward * Mathf.Min(reach, distance * .46f);
        launch = new Vector3(horizontal.x, horizontal.y, HoppingCoalContact.GroundAt(horizontal) + .43f);
    }

    /// <summary>沿固定拱线取炭心。平地落点与最后一拍的炭心底部对齐。</summary>
    /// <param name="at">施放内时点。</param>
    private Vector3 CoalAt(float at)
    {
        float travel = Mathf.InverseLerp(ReleaseAt, LandAt, at);
        return Vector3.Lerp(launch, landing, travel) + Vector3.forward * (4f * Lift * travel * (1f - travel));
    }

    /// <summary>按小段扫过实际墙高，只有完整到点才查询脚下的干地。</summary>
    /// <param name="elapsed">原版当前帧的施放时点。</param>
    private void Travel(float elapsed)
    {
        float until = Mathf.Min(elapsed, LandAt);
        for (float fromTime = Mathf.Max(time, ReleaseAt); fromTime < until && stoppedAt < 0f;)
        {
            float toTime = Mathf.Min(fromTime + SweepStep, until);
            Vector3 from = CoalAt(fromTime), to = CoalAt(toTime);
            bool blocked = HoppingCoalContact.FirstBlock(Map, from, to, CoalRadius, order.WorldScope,
                out float fraction, out Vector3 surface, out Vector3 normal, out WorldTile tile);
            float reached = blocked ? Mathf.Lerp(fromTime, toTime, fraction) : toTime;
            if (apexAt > fromTime && apexAt <= reached)
                Note("跳炭过顶", CoalAt(apexAt), apexAt, EffectEventKind.Active);
            if (blocked)
            {
                stoppedAt = reached;
                centre = Vector3.Lerp(from, to, fraction);
                point = surface;
                away = normal;
                quenched = tile == null || order.WorldScope?.Allows(AbilityId, tile) == false;
                Note(quenched ? "跳炭遇边" : "跳炭撞墙", point, stoppedAt, EffectEventKind.Clash, tile?.tile_id ?? 0);
            }
            fromTime = toTime;
        }

        if (stoppedAt < 0f && elapsed >= LandAt) Land();
    }

    /// <summary>在当拍确认脚下材质和敌人，只交付最近的一份接触伤害。</summary>
    private void Land()
    {
        stoppedAt = LandAt;
        point = new Vector3(landing.x, landing.y, HoppingCoalContact.GroundAt(landing));
        centre = point + Vector3.forward * CoalRadius;
        away = Vector3.forward;
        quenched = !HoppingCoalContact.IsDry(Map, point, order.WorldScope);
        Note(quenched ? "跳炭熄灭" : "跳炭落地", point, stoppedAt, EffectEventKind.Contact);
        if (quenched) return;
        ReportResult(SpellResultKind.GroundContact, point, forward);

        Actor victim = null;
        float nearest = float.PositiveInfinity;
        foreach (Actor actor in CombatTargeting.EnemiesAround(point, Radius, enemies))
        {
            if (targets?.CanAffect(actor.id) == false) continue;
            Vector2 foot = actor.current_position;
            float distance = (foot - (Vector2)point).sqrMagnitude;
            if (distance > nearest || distance == nearest && actor.id >= victim.id ||
                !WallSparkContact.IsGrounded(Map, actor) || !HoppingCoalContact.IsDry(Map, foot, order.WorldScope) ||
                HoppingCoalContact.FirstBlock(Map, point, new Vector3(foot.x, foot.y, HoppingCoalContact.GroundAt(foot)),
                    0f, order.WorldScope, out _, out _, out _, out _)) continue;
            victim = actor;
            nearest = distance;
        }

        if (victim == null) return;
        Vector2 chosen = victim.current_position;
        Vector3 contact = new(chosen.x, chosen.y, HoppingCoalContact.GroundAt(chosen));
        long target = victim.id;
        Note("跳炭触脚", contact, stoppedAt, EffectEventKind.Contact, target);
        waitingForDamage = CombatDamageEffects.QueueContact(damage, target, contact, 1f, result =>
        {
            if (!waitingForDamage || Map != World.world) return;
            waitingForDamage = false;
            bool hurt = result.HealthLost > 0, shielded = result.ShieldAbsorbed > 0f;
            if (hurt)
            {
                targets?.Mark(target);
                ReportResult(SpellResultKind.Damage, contact, forward, target, result.HealthLost, height: contact.z);
            }
            Report(hurt ? "跳炭火伤" : shielded ? "跳炭护盾吸收" : "跳炭触而未伤",
                contact, stoppedAt, forward, target, result.HealthLost, result.ShieldAbsorbed,
                hurt ? EffectEventKind.Damage : shielded ? EffectEventKind.Clash : EffectEventKind.WorldResult);
        });
    }

    /// <summary>原版整身微收、送力和回正。人物的脚位由原版负责。</summary>
    /// <param name="actor">当前绘制的原版人物。</param>
    /// <param name="renderer">原版整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive || time >= RecoverAt || renderer.sprite == null) return false;
        float pull = Mathf.InverseLerp(0f, .055f, time) * (1f - Mathf.InverseLerp(.055f, .105f, time));
        float push = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.07f, ReleaseAt, time)) *
            (1f - Mathf.InverseLerp(ReleaseAt, RecoverAt, time));
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        FormNativeSpriteDeformation.SetAction(renderer, (Vector3)forward * (.17f * push - .10f * pull),
            renderer.sprite.bounds.size.y * scale * .55f, renderer.transform.position, scale, null,
            new Vector2(.08f * push, -.10f * pull), flipX: Mathf.Abs(forward.x) > .02f ? forward.x > 0f : Source.flip);
        return true;
    }

    /// <summary>把炭心高度、实际触点和进度交给画法。</summary>
    private void Draw()
    {
        float size = VisualSize(stoppedAt >= 0f ? stoppedAt : time);
        if (stoppedAt >= 0f)
            drawing.Break(centre, point, away, forward, Mathf.InverseLerp(ReleaseAt, LandAt, stoppedAt),
                time - stoppedAt, quenched, size);
        else
        {
            Vector3 current = released ? CoalAt(time) : launch;
            Vector3 previous = released ? CoalAt(Mathf.Max(ReleaseAt, time - .16f)) : launch;
            drawing.Flight(current, forward, Mathf.InverseLerp(ReleaseAt, LandAt, time),
                Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.025f, .103f, time)),
                forward.y > .28f && time < ReleaseAt + .045f, size, launch, aim, previous);
        }
    }

    /// <summary>退场时不再接收受击回执，画层交给共用生命周期清理。</summary>
    protected override void OnCancel() => waitingForDamage = false;

    /// <summary>记录实际世界平面点和相对该处地表的离地高度。</summary>
    /// <param name="phase">实录事件名。</param>
    /// <param name="position">事件的实际位置。</param>
    /// <param name="at">施放内时点。</param>
    /// <param name="kind">实录事件类别。</param>
    /// <param name="target">人物或格子编号。</param>
    private void Note(string phase, Vector3 position, float at, EffectEventKind kind, long target = 0) =>
        Report(phase, position, at, forward, target, kind: kind, height: position.z - HoppingCoalContact.GroundAt(position));
}
