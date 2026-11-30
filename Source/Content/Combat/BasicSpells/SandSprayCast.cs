using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>抛出的砂扇完全张开时，对无遮挡的敌人各结算一次土伤。</summary>
/// <param name="order">正式受理的目标、伤害倍率和任务范围。</param>
/// <param name="spread">砂扇的张角倍率，越向两侧铺开，落点越靠近脚下。</param>
/// <param name="appearance">砂浪离地卷起的高度和增长时间。</param>
internal sealed class SandSprayCast(ActiveAbilityTarget order, float spread = 1f, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SandSpray", "element_root/earth",
        Cost, Range, 0f, target => new SandSprayCast(target))
    {
        Pattern = new("#D6A46B")
        {
            Release = Windup,
            Effect = Windup + Travel,
            Power = true,
            Sequential = true,
            Scale = true,
            VisualScale = true,
            VisualGrowth = true,
            AimAtEnemies = true,
            Results = [SpellResultKind.Damage],
            Create = (_, aim, part, shape, _) => new SandSprayCast(aim, part.Slot.Scale, shape),
        },
    };

    /// <summary>技能栏登记、任务许可和录制共用的编号。</summary>
    internal const string AbilityId = "basic.sand_spray";

    /// <summary>由基础法术入口支付的灵力与接受的瞄准距离。</summary>
    internal const float Cost = 5f, Range = 4f;

    /// <summary>作用扇面从脚前开始，左右各张开三十六度。</summary>
    internal const float InnerRange = .45f, HalfAngle = 36f;

    /// <summary>交给抗性、减伤和护盾处理的基础土伤。</summary>
    internal const float BaseDamage = 14f;

    /// <summary>砂扇从出手到到达的世界秒数，主体和粗砂共用。</summary>
    internal const float Travel = .18f, CrestTravel = .36f;

    /// <summary>蓄势、命中后回正和收完余砂的世界秒数。</summary>
    internal const float Windup = .11f, RecoverAfter = .09f, FinishAfter = .31f;

    /// <summary>宽扇铺近，收窄则送远，伤害、墙格扫描和砂层共用落距。</summary>
    private readonly float reachScale = appearance.Target > 1f ? 4.6f :
        spread < 1f ? 1f + (1f - spread) * 1.8f : 1f / Mathf.Sqrt(spread);

    /// <summary>作用区的侧边与正前方之间夹角的余弦。</summary>
    private readonly float fanCos = Mathf.Cos(HalfAngle * FanSpread(spread, appearance) * Mathf.Deg2Rad);

    /// <summary>巨相用较宽的砂脊横扫，画面和命中共用同一张角。</summary>
    /// <param name="spread">普通砂扇张角倍率。</param>
    /// <param name="appearance">巨相配置。</param>
    private static float FanSpread(float spread, SpellAppearance appearance) => appearance.Target > 1f ? .8f : spread;

    /// <summary>巨相先蓄足砂势，抵达后留下完整的翻卷与落砂时间。</summary>
    private readonly float travelTime = appearance.Target > 1f ? CrestTravel : Travel;
    private readonly float finishTime = appearance.Target > 1f ? .48f : FinishAfter;

    /// <summary>同一张图上供伤害和画面遮挡共用的墙格。</summary>
    private readonly List<Vector2Int> walls = new();

    /// <summary>起手时固定的脚下位置、朝向和原版贴图翻面。</summary>
    private Vector2 origin, forward;
    private bool facingRight;

    /// <summary>共用站姿控制、本次独立画层和敌我判断。</summary>
    private BodyControlLease stance;
    private SandSprayDrawing drawing;
    private CombatTargeting.CastEnemies enemies;

    /// <summary>实际推进、出手和到达时点。负值表示该阶段尚未开始。</summary>
    private float time, releasedAt = -1f, arrivedAt = -1f;

    /// <summary>已入队的伤害回执以及本次施放是否已经回收。</summary>
    private int pending;
    private bool retired;

    /// <summary>已经落到作用区的砂可以自行散尽。</summary>
    protected override bool SurvivesSource => arrivedAt >= 0f;

    /// <summary>锁定实际出手的方向，短暂占用原版站姿。</summary>
    /// <param name="input">正式受理的瞄准点与交战阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = Source.current_position;
        forward = (input.Target - origin).normalized;
        if (forward == Vector2.zero) forward = Source.flip ? Vector2.right : Vector2.left;
        facingRight = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : Source.flip;
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward);
        if (stance == null) return;
        Own(stance);
        Source.stopMovement();

        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        Report("扬砂收身", origin, 0f, forward, kind: EffectEventKind.Preparing);
    }

    /// <summary>先出手，再在主层到达时结算一次，最后还原站姿并收完画面。</summary>
    /// <param name="elapsed">从受理起实际经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (arrivedAt < 0f && (order.WorldScope?.IsValid() == false ||
            stance?.IsHeld != true || ((Vector2)Source.current_position - origin).sqrMagnitude > .15f * .15f))
        {
            Cancel();
            return;
        }
        if (elapsed <= time) return;
        time = elapsed;

        if (releasedAt < 0f && time >= Windup)
        {
            releasedAt = time;
            ReadWalls();
            drawing = Own(new SandSprayDrawing(Root, origin, forward, unchecked((int)Id),
                FanSpread(spread, appearance), reachScale, appearance));
            Report("扬砂出手", origin + forward * InnerRange, releasedAt, forward, kind: EffectEventKind.Released);
        }

        if (releasedAt < 0f) return;
        if (arrivedAt < 0f && time >= releasedAt + travelTime)
        {
            arrivedAt = time;
            ReadWalls();
            LandFan();
        }

        float after = arrivedAt < 0f ? -1f : time - arrivedAt;
        if (after >= RecoverAfter && stance != null)
        {
            stance.Dispose();
            stance = null;
            Report("扬砂回正", origin, time, forward, kind: EffectEventKind.Recovering);
        }
        if (after >= finishTime && pending == 0)
        {
            Report("扬砂散尽", origin, time, forward, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        drawing.Draw(Mathf.Clamp01((time - releasedAt) / travelTime), after, walls, IsExposed);
    }

    /// <summary>在到达当拍读敌人脚下位置与墙格，每个敌人最多提交一次普通土伤。</summary>
    private void LandFan()
    {
        float reach = Range * reachScale;
        Vector2 tip = origin + forward * reach;
        float obstruction = FirstObstruction(tip);
        Vector2 centre = Vector2.Lerp(origin, tip, obstruction);
        Report("扬砂主层到达", centre, arrivedAt, forward, kind: EffectEventKind.Active);
        if (obstruction <= 1f)
            Report("扬砂碰壁", centre, arrivedAt, forward, kind: EffectEventKind.Clash);

        GetHitEvent hit = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Earth, damageOrigin: order.RuntimeData.DamageOrigin);
        foreach (Actor actor in CombatTargeting.EnemiesAround(origin, reach, enemies).ToArray())
        {
            Vector2 point = actor.current_position;
            Vector2 offset = point - origin;
            float distance = offset.magnitude;
            if (distance < InnerRange || Vector2.Dot(offset, forward) < distance * fanCos || !IsExposed(point))
                continue;

            long target = actor.id;
            if (!CombatDamageEffects.QueueContact(hit, target, point, 1f, result =>
            {
                pending--;
                if (retired || result.SettledCount == 0) return;
                if (result.HealthLost > 0)
                {
                    Report("扬砂受伤", point, arrivedAt, forward, target, result.HealthLost, result.ShieldAbsorbed,
                        EffectEventKind.Damage);
                    ReportResult(SpellResultKind.Damage, point, forward, target, result.HealthLost);
                }
                else if (result.ShieldAbsorbed > 0f)
                    Report("扬砂护盾吸收", point, arrivedAt, forward, target, shield: result.ShieldAbsorbed,
                        kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed);
            })) continue;

            pending++;
            Report("扬砂接触", point, arrivedAt, forward, target, kind: EffectEventKind.Contact);
        }
    }

    /// <summary>在出手和到达时读取实际墙格，地图外和任务禁止格也挡住该方向。</summary>
    private void ReadWalls() => ReadWalls(Map, origin, Range * reachScale, order.WorldScope, walls);

    internal static void ReadWalls(MapBox map, Vector2 origin, float reach, ConstructionWorldScope scope,
        List<Vector2Int> walls)
    {
        float scan = reach + .5f;
        walls.Clear();
        for (int row = Mathf.CeilToInt(origin.y - scan) - 1; row <= Mathf.FloorToInt(origin.y + scan); row++)
        for (int column = Mathf.CeilToInt(origin.x - scan) - 1; column <= Mathf.FloorToInt(origin.x + scan); column++)
        {
            WorldTile tile = map.GetTile(column, row);
            if (tile?.Type is { block: false, wall: false } && tile.top_type?.wall != true &&
                scope?.Allows(AbilityId, tile) != false) continue;
            walls.Add(new Vector2Int(column, row));
        }
    }

    /// <summary>墙遮住它之后的方向，扇面两侧仍可以命中无遮拦的敌人。</summary>
    /// <param name="point">敌人脚下或画布像素的地图位置。</param>
    private bool IsExposed(Vector2 point) => FirstObstruction(point) > 1f;

    /// <summary>找从脚下到该点最早经过的墙格。碰到格角也算遮挡。</summary>
    /// <param name="point">要检查的实际位置。</param>
    private float FirstObstruction(Vector2 point) => FirstObstruction(origin, point, walls);

    internal static float FirstObstruction(Vector2 origin, Vector2 point, IReadOnlyList<Vector2Int> walls)
    {
        Vector2 delta = point - origin;
        float first = float.PositiveInfinity;
        foreach (Vector2Int wall in walls)
        {
            float enter = 0f, leave = 1f;
            if (!ClipAxis(origin.x, delta.x, wall.x, ref enter, ref leave) ||
                !ClipAxis(origin.y, delta.y, wall.y, ref enter, ref leave) || leave <= 0f) continue;
            first = Mathf.Min(first, enter);
            if (first == 0f) break;
        }
        return first;
    }

    /// <summary>把线段经过格子一轴的起止比例并入当前交集。</summary>
    /// <param name="start">射线起点在这一轴的位置。</param>
    /// <param name="delta">终点相对起点的偏移。</param>
    /// <param name="cell">格子在这一轴的较小边。</param>
    /// <param name="enter">当前最晚的进入比例。</param>
    /// <param name="leave">当前最早的离开比例。</param>
    private static bool ClipAxis(float start, float delta, int cell, ref float enter, ref float leave)
    {
        if (delta == 0f) return start >= cell && start <= cell + 1f;
        float near = (cell - start) / delta, far = (cell + 1f - start) / delta;
        enter = Mathf.Max(enter, Mathf.Min(near, far));
        leave = Mathf.Min(leave, Mathf.Max(near, far));
        return enter <= leave;
    }

    /// <summary>用原版整身贴图表现收身、低抛和回正。</summary>
    /// <param name="actor">当前正在绘制的人物。</param>
    /// <param name="renderer">该人物的原版贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        return actor == Source && SourceAlive && stance?.IsHeld == true && PaintPose(actor, renderer, forward, time,
            releasedAt < 0f ? -1f : time - releasedAt, travelTime, facingRight);
    }

    internal static bool PaintPose(Actor actor, SpriteRenderer renderer, Vector2 forward, float elapsed, float sinceRelease,
        float travel, bool? face = null)
    {
        if (renderer.sprite == null) return false;
        float load = sinceRelease < 0f ? Mathf.Sin(Mathf.PI * .5f * Mathf.Clamp01(elapsed / Windup)) : 0f;
        float push = sinceRelease < 0f ? 0f : 1f - Mathf.InverseLerp(.035f, travel + RecoverAfter, sinceRelease);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        Vector3 lean = (Vector3)(forward * (.17f * push - .10f * load)) - Vector3.forward * (.08f * load + .05f * push);
        bool right = face ?? (Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip);
        FormNativeSpriteDeformation.SetAction(renderer, lean, renderer.sprite.bounds.size.y * scale * .65f,
            renderer.transform.position, scale, null, Vector2.zero, flipX: right);
        return true;
    }

    /// <summary>同一世界中途离场时记录中断，由共用入口回收本次图层和站姿。</summary>
    protected override void OnCancel()
    {
        retired = true;
        if (!Finished && Map == World.world)
            Report("扬砂中断", origin, time, forward, kind: EffectEventKind.Interrupted);
    }
}
