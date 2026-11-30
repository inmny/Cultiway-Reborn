using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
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
internal sealed class RebuffTideCast(ActiveAbilityTarget order, float size = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.RebuffTide", "element_root/water",
        Cost, Range, 0f, Create)
    {
        AimRule = (caster, _) => CanStart(caster),
        AlsoCheckDefaultAim = true,
        Role = BasicSpellRole.Control,
        Pattern = new("#80D6E4")
        {
            Release = Windup,
            Sequential = true,
            Power = true,
            Scale = true,
            Once = true,
            VisualScale = true,
            VisualGrowth = true,
            AimAtEnemies = true,
            Results = [SpellResultKind.GroundContact],
            CanPlace = (caster, target, _) => CanAimFrom(caster, (Vector2)target.Position, target) &&
                (target.Object is not Actor enemy || CanAimAtEnemy(caster, enemy, target)),
            Create = (input, aim, part, look, shared) => CanAimFrom(input.Source, input.Target, aim)
                ? new RebuffTideCast(aim, part.Slot.Scale, look, shared) : null,
        },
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

    /// <summary>地面范围的起点、实际施放方向及横向。</summary>
    private Vector2 origin, forward, side;
    private bool facingRight;

    /// <summary>施术者的站姿凭据、敌对关系和负责画浪的画层。</summary>
    private BodyControlLease stance;
    private CombatTargeting.CastEnemies enemies;
    private RebuffTideDrawing drawing;

    /// <summary>出手前后共用的世界计时，负值表示还未压下。</summary>
    private double started;
    private float releasedAt = -1f;

    /// <summary>每个横向位置实际能到的外缘，压下时重查并交给画层。</summary>
    private readonly float[] fronts = new float[Lanes];

    /// <summary>等待共用受力的结果，保留触点、原定推距、发出的速度和画层索引。</summary>
    private readonly List<(Actor Actor, ActorData Data, Vector2 Start, float Requested, Vector2 Velocity, int Mark)> pushes = new();

    /// <summary>已经压下的水与受力各自收尾。</summary>
    protected override bool SurvivesSource => releasedAt >= 0f;

    /// <summary>让共用施放入口拒绝没有合法站位或方向的请求并退回灵力。</summary>
    /// <param name="input">正式入口核对后的来源与方向选点。</param>
    /// <param name="target">本次地块许可。</param>
    internal static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanAimFrom(input.Source, input.Target, target) ? new RebuffTideCast(target) : null;

    /// <summary>单发与法阵共用同一套站位、方向和脚下地块检查。</summary>
    /// <param name="actor">实际施术者。</param>
    /// <param name="point">用来确定出手方向的瞄准点。</param>
    /// <param name="target">本次地块许可。</param>
    private static bool CanAimFrom(Actor actor, Vector2 point, ActiveAbilityTarget target)
    {
        if (!CanStart(actor) || target.WorldScope?.IsValid() == false) return false;
        Vector2 offset = point - actor.current_position;
        return offset.sqrMagnitude > StopGap * StopGap && offset.sqrMagnitude <= Range * Range &&
            WindStepCast.GroundStepPathIsOpen(actor, World.world, actor.current_position, actor.current_position,
                target.WorldScope, AbilityId);
    }

    /// <summary>找人词条只从短浪中线实际可压到的地面敌人处取方向。</summary>
    /// <param name="caster">实际施术者。</param>
    /// <param name="enemy">共用选敌找到的候选人物。</param>
    /// <param name="target">本次地块许可。</param>
    private static bool CanAimAtEnemy(Actor caster, Actor enemy, ActiveAbilityTarget target)
    {
        Vector2 foot = enemy.current_position;
        Vector2 origin = caster.current_position;
        float distance = (foot - origin).sqrMagnitude;
        return distance >= Near * Near && distance <= Far * Far && Grounded(enemy) &&
            enemy.asset.can_be_moved_by_powers && !enemy.isImmovable() &&
            WindStepCast.GroundStepPathIsOpen(caster, World.world, origin, foot, target.WorldScope, AbilityId);
    }

    /// <summary>施术者身体空闲，可以从地面原地发力。</summary>
    /// <param name="actor">本次实际施术者。</param>
    internal static bool CanStart(Actor actor) =>
        WindStepCast.CanStartGroundStep(actor) && !ConstructedActorImpulse.Owns(actor) &&
        !BodyControlState.IsBusy(actor.id, BodyOccupancy.Stance);

    /// <summary>固定脚下和方向，从贴地的暗水开始收身。</summary>
    /// <param name="input">共用入口确认的来源、方向和阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        started = Map.getCurWorldTime();
        origin = Source.current_position;
        forward = (input.Target - origin).normalized;
        side = new Vector2(-forward.y, forward.x);
        facingRight = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : Source.flip;
        stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward);
        if (stance == null) return;
        Own(stance);
        Source.stopMovement();
        if (Source.asset.can_flip) Source.setFlip(facingRight);
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? order.AttackKingdom ?? Source.kingdom);
        ReadFronts();
        drawing = Own(new RebuffTideDrawing(Root, origin, forward, side, fronts, unchecked((int)Id), size, appearance));
        drawing.Draw(0f, -1f, 0f);
        Report("斥潮蓄水", origin, 0f, forward, kind: EffectEventKind.Preparing, strength: Far * size);
    }

    /// <summary>只选敌一次，回读每人的实际停点后让余水散完。</summary>
    /// <param name="elapsed">本次施放经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (releasedAt < 0f)
        {
            if (!CanRelease())
            {
                Cancel();
                return;
            }
            if (elapsed >= Windup) Release(elapsed);
        }

        float after = releasedAt < 0f ? -1f : elapsed - releasedAt;
        if (after > 0f) ReadPushes(elapsed);
        if (after >= RecoverAfter) stance.Dispose();
        if (after >= FinishAfter)
        {
            Report("斥潮散尽", origin + forward * fronts[Lanes / 2], elapsed, forward, kind: EffectEventKind.Completed);
            Complete();
            return;
        }
        drawing.Draw(Mathf.Clamp01(elapsed / Windup), after, elapsed);
    }

    /// <summary>读压落这一拍的真实范围和脚点后，才向共用入口送出一次受力。</summary>
    /// <param name="elapsed">这一拍实际发生的时刻。</param>
    private void Release(float elapsed)
    {
        releasedAt = elapsed;
        ReadFronts();
        float front = fronts[Lanes / 2];
        Vector2 crest = origin + forward * front;
        Report("斥潮压浪", crest, elapsed, forward, kind: EffectEventKind.Released, strength: front);
        // 中线真正铺满时，才从浪唇触地的地方交给后续。被挡回的浪仍照原样推人。
        if (Mathf.Approximately(front, Far * size))
        {
            Report("斥潮浪唇触地", crest, elapsed, forward, kind: EffectEventKind.Contact, strength: front);
            ReportResult(SpellResultKind.GroundContact, crest, forward, amount: front);
        }
        foreach (Actor actor in CombatTargeting.EnemiesAround(origin, Range * size, enemies).Distinct().OrderBy(actor => actor.id).ToArray())
            Push(actor);
    }

    /// <summary>以真实脚点判接触，按抗力和地面截短同方向的贴地推力。</summary>
    /// <param name="actor">压浪瞬间位于身前的敌对人物。</param>
    private void Push(Actor actor)
    {
        Vector2 start = actor.current_position;
        Vector2 offset = start - origin;
        float depth = Vector2.Dot(offset, forward);
        float lane = Vector2.Dot(offset, side) / (HalfWidth * size);
        if (!Grounded(actor) || depth < Near || Mathf.Abs(lane) > 1f || depth > LaneFront(lane) ||
            targets?.CanAffect(actor.id) == false) return;

        float requested = Mathf.Lerp(.83f, .66f, Mathf.Abs(lane)) * order.RuntimeData.ResolveEffectScale() *
            Mathf.Clamp01(actor.GetExtend().ForceResponseScale(Source));
        int mark = drawing.Touch(start, actor.id);
        Report("斥潮触身", start, releasedAt, forward, actor.id, kind: EffectEventKind.Contact, strength: requested);
        if (requested < StopGap || !CanPush(actor))
        {
            Report("斥潮推不动", start, releasedAt, forward, actor.id, kind: EffectEventKind.Clash);
            return;
        }

        float distance = OpenDistance(actor, start, requested, checkSupport: true);
        if (distance < StopGap)
        {
            Report("斥潮受阻", start, releasedAt, forward, actor.id, kind: EffectEventKind.Clash);
            return;
        }

        Vector2 velocity = forward * (distance / SlideTime);
        ConstructedActorImpulse.BeginDirected(actor, velocity, SlideTime, ConstructedAbilityService.BodyTerrain);
        pushes.Add((actor, actor.data, start, requested, velocity, mark));
    }

    /// <summary>只回读这次受力。离地时让已有受力停止横移，收尾泡沫使用已到达的脚点。</summary>
    /// <param name="elapsed">当前实际采样时刻。</param>
    private void ReadPushes(float elapsed)
    {
        for (int index = pushes.Count - 1; index >= 0; index--)
        {
            var push = pushes[index];
            Actor actor = push.Actor;
            if (actor.data != push.Data || actor.isRekt() || !actor.isAlive())
            {
                pushes.RemoveAt(index);
                continue;
            }

            bool ground = Grounded(actor);
            if (actor.under_forces)
            {
                Vector3 velocity = ConstructedActorImpulse.Velocity(actor);
                if (!ConstructedActorImpulse.Owns(actor) ||
                    ((Vector2)velocity - push.Velocity).sqrMagnitude > .0001f)
                {
                    pushes.RemoveAt(index);
                    Report("斥潮受力中断", actor.current_position, elapsed, forward, actor.id, kind: EffectEventKind.Interrupted);
                    continue;
                }
                if (ground && elapsed - releasedAt < FinishAfter) continue;
                ConstructedActorImpulse.HoldHorizontal(actor);
            }

            pushes.RemoveAt(index);
            Vector2 stop = actor.current_position;
            float moved = Vector2.Dot(stop - push.Start, forward);
            drawing.Stop(push.Mark, stop);
            if (moved >= StopGap)
            {
                targets?.Mark(actor.id);
                Report("斥潮推开", stop, elapsed, forward, actor.id, kind: EffectEventKind.WorldResult, strength: moved);
            }
            if (moved < push.Requested - StopGap || !ground)
                Report("斥潮受阻", stop, elapsed, forward, actor.id, kind: EffectEventKind.Clash);
        }
    }

    /// <summary>在蓄水与压浪开始时读取分段外缘，画面沿真实挡点收住。</summary>
    private void ReadFronts()
    {
        for (int index = 0; index < fronts.Length; index++)
            fronts[index] = LaneFront(Mathf.Lerp(-1f, 1f, index / (fronts.Length - 1f)));
    }

    /// <summary>从人物前方探测这一道浪能到的最远位置，边缘能略早收住。</summary>
    /// <param name="lane">横向比例，负一和一是两侧。</param>
    private float LaneFront(float lane) => LaneFront(Source, origin, forward, lane, size, order.WorldScope, AbilityId);

    internal static float LaneFront(Actor caster, Vector2 origin, Vector2 forward, float lane, float size,
        ConstructionWorldScope scope, string ability)
    {
        Vector2 side = new(-forward.y, forward.x);
        Vector2 start = origin + side * (lane * HalfWidth * size) + forward * Near;
        return WindStepCast.GroundStepPathIsOpen(caster, World.world, origin, start, scope, ability)
            ? Near + OpenDistance(caster, start, forward, (Far - .34f * lane * lane) * size - Near, scope, ability)
            : Near;
    }

    /// <summary>用引风步的逐格和屏障检查截取路径，再在所需的情况下查可承托的脚位。</summary>
    /// <param name="actor">要沿这段路移动的人物或浪的来源。</param>
    /// <param name="start">路径实际起点。</param>
    /// <param name="requested">完整路线长度。</param>
    /// <param name="checkSupport">是否还须核对人物在此高度能踏实。</param>
    private float OpenDistance(Actor actor, Vector2 start, float requested, bool checkSupport = false) =>
        OpenDistance(actor, start, forward, requested, order.WorldScope, AbilityId, checkSupport);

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

    /// <summary>用已有步法规则核对经过的每一格、真实模型和屏障。</summary>
    /// <param name="actor">路径所用的体型和阵营。</param>
    /// <param name="from">已经确认的起点。</param>
    /// <param name="to">预计到达的位置。</param>
    private bool GroundPath(Actor actor, Vector2 from, Vector2 to) =>
        WindStepCast.GroundStepPathIsOpen(actor, Map, from, to, order.WorldScope, AbilityId);

    /// <summary>鞋底必须贴在原版地面，划船、飘浮及搭乘中的人物不参与。</summary>
    /// <param name="actor">浪内实际人物。</param>
    internal static bool Grounded(Actor actor) => actor.position_height == 0f && !actor.isInAir() &&
        !actor.isInsideSomething() && !actor.asset.is_boat && !actor.mustAvoidGround();

    internal static bool CanPush(Actor actor) => !actor.under_forces && !ConstructedActorImpulse.Owns(actor) &&
        actor.asset.can_be_moved_by_powers && !actor.isImmovable() && !BodyControlState.IsBusy(actor.id, BodyOccupancy.Stance);

    /// <summary>出手前失去站位或许可时，按同一时钟取消压浪。</summary>
    private bool CanRelease() => stance?.IsHeld == true && WindStepCast.CanStartGroundStep(Source) &&
        (Source.current_position - origin).sqrMagnitude <= StopGap * StopGap &&
        order.WorldScope?.IsValid() != false && GroundPath(Source, origin, origin);

    /// <summary>原版整身贴图先收身，再顺着水面压低，回到原站姿。</summary>
    /// <param name="actor">这一帧绘制的人物。</param>
    /// <param name="renderer">该人物的整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || stance?.IsHeld != true || renderer.sprite == null) return false;
        float now = (float)(Map.getCurWorldTime() - started);
        bool pressing = releasedAt >= 0f || now >= Windup && CanRelease();
        float after = releasedAt >= 0f ? Mathf.Max(0f, now - releasedAt) : pressing ? 0f : -1f;
        return PaintPose(renderer, forward, facingRight, now, after);
    }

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

    /// <summary>未出手的中断在原世界留下观测记录，站姿和画布由共用入口归还。</summary>
    protected override void OnCancel()
    {
        if (releasedAt < 0f && Map == World.world)
            Report("斥潮中断", origin, (float)(Map.getCurWorldTime() - started), forward, kind: EffectEventKind.Interrupted);
    }
}
