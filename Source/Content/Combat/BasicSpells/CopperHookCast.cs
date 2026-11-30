using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>甩出一枚低飞铜钩，首触接地敌人后只结算一次短拉。</summary>
/// <param name="order">点地请求和本次施放的地块许可。</param>
/// <param name="anchor">城区术的实际发钩位置。</param>
/// <param name="drawInAt">同拍钩索一起收线的时刻。</param>
/// <param name="shared">本阵已扣中的人物。</param>
/// <param name="appearance">城区巨相的外观大小和生长时间。</param>
internal sealed partial class CopperHookCast(ActiveAbilityTarget order, Vector2? anchor = null,
    float drawInAt = 0f, HashSet<long> shared = null, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.CopperHook", "element_root/iron",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
    };

    /// <summary>登记编号、点地距离和施放灵力。</summary>
    internal const string AbilityId = "basic.copper_hook";
    internal const float Range = 4f, Cost = 5f;

    /// <summary>收腕、勾扣、贴地拉动和收钩的世界秒数。</summary>
    internal const float Windup = .115f, CaughtBeat = .055f;
    internal const float SlideTime = .12f, ReturnTime = .165f;

    /// <summary>钩头的低飞高度、最大半径和每秒飞过的格数。</summary>
    internal const float HookHeight = .36f, MaxRadius = .235f, Speed = 15f;
    internal const float DistrictSpeed = 25f;

    /// <summary>畅通时的拉距，以及停在格边前和区分有效位移所留的余量。</summary>
    internal const float PullDistance = .52f, StopGap = .015f;

    /// <summary>本次固定出手脚点、瞄准方向、钩头的实际位置和最远到达时间。</summary>
    private Vector2 foot, forward;
    private Vector3 head, impact, caughtHead;
    private float radius, flightDistance, reachAt, time, stoppedAt, pullAt, returnAt;
    private float FlightSpeed => anchor.HasValue ? DistrictSpeed : Speed;
    private float PullReach => anchor.HasValue ? 4f : PullDistance;
    private float PullTime => anchor.HasValue ? .26f : SlideTime;

    /// <summary>原版整身站姿、敌我归属和本次收钩的原因。</summary>
    private BodyControlLease stance;
    private CopperHookDrawing drawing;
    private CombatTargeting.CastEnemies enemies;
    private Ending ending;
    private bool released;

    /// <summary>被扣中的原人物及他的真实脚点。等待期间不控制目标。</summary>
    private Actor caught;
    private ActorData caughtData;
    private Vector2 caughtFoot, pullFoot;
    private bool pulling;

    /// <summary>区分铜钩仍在外飞、勾扣、撞到硬面或到点落空。</summary>
    internal enum Ending { Flying, Caught, Wall, Empty }

    /// <summary>离手后沿已确定的方向完成这一次施放。</summary>
    protected override bool SurvivesSource => released;

    /// <summary>支付前检查脚点和选点。可隔墙瞄准，让实际钩头在途中撞墙。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="target">正式入口收到的选点和地块许可。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        if (map == null || target.Object != null || target.WorldScope?.IsValid() == false ||
            !WindStepCast.CanStartGroundStep(source) || BodyControlState.IsBusy(source.id, BodyOccupancy.Stance))
            return false;

        Vector2 start = source.current_position;
        float distance = ((Vector2)target.Position - start).sqrMagnitude;
        return distance > .000001f && distance <= Range * Range &&
            Grounded(map, source) && Allowed(TileAt(map, start), target) &&
            Allowed(TileAt(map, target.Position), target);
    }

    /// <summary>交给基础法术登记的创建入口。</summary>
    /// <param name="input">正式入口给出的来源和瞄准资料。</param>
    /// <param name="target">点地请求和地块许可。</param>
    internal static CopperHookCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanAim(input.Source, target) ? new CopperHookCast(target) : null;

    /// <summary>固定原版脚点与去向，建立站姿和铜钩画层。</summary>
    /// <param name="input">正式入口给出的实际点选和敌我阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        foot = anchor ?? (Vector2)Source.current_position;
        Vector2 aim = input.Target - foot;
        flightDistance = aim.magnitude;
        forward = aim / flightDistance;
        radius = Mathf.Min(anchor.HasValue ? .40f : MaxRadius, flightDistance * .45f);
        reachAt = Windup + (flightDistance - radius) / FlightSpeed;
        head = AtHeight(foot, HookHeight);

        if (!anchor.HasValue)
        {
            stance = BodyControlState.TryAcquire(Source.id, BodyOccupancy.Stance, forward);
            if (stance == null) return;
            Own(stance);
            Source.stopMovement();
            if (Source.asset.can_flip && Mathf.Abs(forward.x) > .01f) Source.setFlip(forward.x > 0f);
        }
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? order.AttackKingdom ?? Source.kingdom);
        CaptureBodies();
        drawing = Own(new CopperHookDrawing(Root, AtHeight(foot, HookHeight), forward, flightDistance,
            anchor.HasValue, appearance, (point, crest, breadth) =>
                Report("铜钩巨相张口", point, time, forward, kind: EffectEventKind.Active,
                    height: point.z + crest, strength: breadth)));
        Draw();
        Report("铜钩收腕", foot, 0f, forward, kind: EffectEventKind.Preparing);
    }

    /// <summary>从收腕推进到首次接触，再按实际挡面或受力结果收钩。</summary>
    /// <param name="elapsed">受理以来过去的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        if (order.WorldScope?.IsValid() == false || !anchor.HasValue && (stance == null || !released &&
            (!stance.IsHeld || !WindStepCast.CanStartGroundStep(Source) ||
             (Source.current_position - foot).sqrMagnitude > .06f * .06f)))
        {
            Cancel();
            return;
        }

        if (ending == Ending.Flying)
        {
            CaptureBodies();
            if (elapsed >= Windup)
            {
                if (!released)
                {
                    released = true;
                    Report("铜钩甩出", head, Windup, forward, kind: EffectEventKind.Released, height: head.z);
                }
                Sweep(elapsed);
            }
        }

        time = elapsed;
        if (ending == Ending.Caught)
        {
            if (returnAt < 0f && caught?.data == caughtData && caught?.isAlive() == true)
                head = caughtHead + (Vector3)(caught.current_position - caughtFoot);
            if (returnAt < 0f && time >= Mathf.Max(stoppedAt + CaughtBeat, drawInAt))
            {
                if (pulling) ReadPull();
                else StartPull();
            }
        }

        if (ending != Ending.Flying && returnAt >= 0f && time - returnAt >= ReturnTime)
        {
            Report("铜钩收尽", foot, time, -forward, kind: EffectEventKind.Completed);
            Complete();
            return;
        }
        Draw();
    }

    /// <summary>沿来向交给现有横推一次。如果人物没站稳或前路被挡，只收钩。</summary>
    private void StartPull()
    {
        if (caught?.data != caughtData || !CanPull(caught, Map, enemies, order.WorldScope, AbilityId))
        {
            returnAt = time;
            return;
        }

        pullFoot = caught.current_position;
        float requested = Mathf.Clamp(Vector2.Dot(pullFoot - foot, forward) - .18f, 0f, PullReach);
        float distance = OpenPullDistance(caught, Map, pullFoot, forward, requested, order.WorldScope, AbilityId);
        if (distance < StopGap)
        {
            Report("铜钩拉动受阻", pullFoot, time, -forward, caught.id, kind: EffectEventKind.Clash);
            returnAt = time;
            return;
        }

        pullAt = time;
        pulling = true;
        ConstructedActorImpulse.BeginDirected(caught, -forward * (distance / PullTime), PullTime,
            ConstructedAbilityService.BodyTerrain);
        Report("铜钩拽动", pullFoot, time, -forward, caught.id, kind: EffectEventKind.WorldResult, strength: distance);
    }

    /// <summary>回读现有横推真正走过的脚点，再松开并卷回铜钩。</summary>
    private void ReadPull()
    {
        if (caught?.data == caughtData && caught?.isAlive() == true)
        {
            if (time < pullAt + PullTime + .055f && ConstructedActorImpulse.Owns(caught)) return;

            Vector2 stop = caught.current_position;
            float moved = Vector2.Dot(pullFoot - stop, forward);
            float requested = Mathf.Clamp(Vector2.Dot(pullFoot - foot, forward) - .18f, 0f, PullReach);
            if (moved >= StopGap)
            {
                Report("铜钩拉近", stop, time, -forward, caught.id, kind: EffectEventKind.WorldResult, strength: moved);
                ReportResult(SpellResultKind.PullFinished, stop, stop - pullFoot, caught.id, moved);
            }
            if (moved < requested - StopGap)
                Report("铜钩拉动受阻", stop, time, -forward, caught.id, kind: EffectEventKind.Clash);
        }
        returnAt = time;
    }

    /// <summary>原版人物仍持有本次站姿时，沿用收腕、送身和反向重心的画法。</summary>
    /// <param name="actor">当前绘制的人物。</param>
    /// <param name="renderer">当前人物的整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer) =>
        actor == Source && SourceAlive && stance?.IsHeld == true &&
        CopperHookDrawing.PaintBody(renderer, forward, time, Windup, pulling ? time - pullAt : -1f);

    /// <summary>把已经确认的钩头和脚点交给铜钩画层。</summary>
    private void Draw()
    {
        Vector2? pullEnd = pulling && caught?.data == caughtData && caught?.isAlive() == true
            ? caught.current_position : null;
        drawing.Draw(head, impact, ending, time, Windup, reachAt - Windup, stoppedAt, returnAt, released,
            pullFoot, pullEnd, pullAt, PullTime);
    }
}
