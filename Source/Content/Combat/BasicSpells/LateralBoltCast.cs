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

/// <summary>在原版人物的身高上横送一道短雷，只向先接触的敌人结算一次。</summary>
/// <param name="order">这次正式点选、伤害倍率与作用许可。</param>
/// <param name="appearance">阵位指定的巨相外观与增长时长。</param>
internal sealed partial class LateralBoltCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.LateralBolt", "artifact_atoms/thunder_pattern",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
        Pattern = new("#90bbff")
        {
            Release = Windup, Sequential = true, Power = true,
            TransferReach = Range, CanTransfer = CanSelectEnemy,
            VisualScale = true, VisualGrowth = true,
            Create = (_, aim, _, look, _) => new LateralBoltCast(aim, look),
            Results = [SpellResultKind.Damage, SpellResultKind.Arrived],
        },
    };

    /// <summary>基础法术的登记编号。</summary>
    internal const string AbilityId = "basic.lateral_bolt";

    /// <summary>灵力消耗、点选距离和进入正式减伤前的雷伤。</summary>
    internal const float Cost = 4f, Range = 4.8f, BaseDamage = 9f;

    /// <summary>蓄电、飞行、收光及人物贴图回正所用的世界时间。</summary>
    internal const float Windup = .14f, Speed = 18f, Fade = .27f;
    private const float Recovery = .16f;

    /// <summary>雷头实际参与接触的半径。</summary>
    internal const float Radius = .12f;

    /// <summary>点选位置、出手方向、离手后的固定路线及真正停止的位置。</summary>
    private Vector2 aim, forward;
    private Vector3 launch, head, destination, stop;

    /// <summary>一次施放使用的归属、伤害及范围许可。</summary>
    private Kingdom kingdom;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;
    private ConstructionWorldScope wallScope;

    /// <summary>本次像素画层、世界时点与实际停止的原因。</summary>
    private LateralBoltDrawing drawing;
    private LateralBoltThunderRibs thunderRibs;
    private float time, stoppedAt = -1f, endAt;
    private bool released, pendingDamage, grandOpened;
    private Ending ending;

    /// <summary>区分首个身体、实际挡面及走到点选位置后的退场。</summary>
    internal enum Ending { Empty, Blocked, Contact }

    /// <summary>验证正式点选是否有近处的地图方向。</summary>
    /// <param name="source">原版施术者。</param>
    /// <param name="target">地面点选和本次作用许可。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target) =>
        target.Object == null && CanAimAtPoint(source, target);

    /// <summary>选敌阵位只锁定活敌脚下的方向，沿途仍按首触结算。</summary>
    /// <param name="source">原版施术者。</param>
    /// <param name="enemy">阵位附近候选的人物。</param>
    /// <param name="target">候选人物脚下的地点与作用许可。</param>
    private static bool CanSelectEnemy(Actor source, Actor enemy, ActiveAbilityTarget target) =>
        CanAimAtPoint(source, target) &&
        new CombatTargeting.CastEnemies(source.id, target.AttackKingdom ?? source.kingdom).Matches(enemy);

    /// <summary>核对瞄准点能从施术者脚位到达，且处于本次允许的地图范围。</summary>
    /// <param name="source">原版施术者。</param>
    /// <param name="target">点选位置和本次作用许可。</param>
    private static bool CanAimAtPoint(Actor source, in ActiveAbilityTarget target)
    {
        if (World.world is not { } map || source?.isAlive() != true ||
            target.WorldScope?.IsValid() == false)
            return false;

        Vector2 point = target.Position;
        float distanceSquared = (point - source.current_position).sqrMagnitude;
        if (!(distanceSquared > .0001f && distanceSquared <= Range * Range)) return false;
        WorldTile tile = WallSparkContact.TileAt(map, point);
        return tile != null && target.WorldScope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>给基础法术表建立一次点选施放。</summary>
    /// <param name="input">共用施放入口交付的原版来源。</param>
    /// <param name="target">正式点选和作用请求。</param>
    internal static LateralBoltCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanAim(input.Source, target) ? new LateralBoltCast(target) : null;

    /// <summary>用实际脚位和体高画身前的窄蓄电。</summary>
    /// <param name="input">本次实际施放的位置和归属。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        aim = input.Target;
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Lightning, damageOrigin: order.RuntimeData.DamageOrigin);
        if (order.WorldScope is { } scope)
            wallScope = new ConstructionWorldScope(scope.IsValid, (_, tile) => scope.Allows(AbilityId, tile));
        drawing = Own(new LateralBoltDrawing(Root, unchecked((int)Id)));
        if (appearance.Target > 1f)
            thunderRibs = Own(new LateralBoltThunderRibs(Root, appearance, unchecked((int)Id)));
        ReadLaunch();
        CaptureBodies();
        RememberBodies();
        Note("横弧蓄电", launch, 0f, EffectEventKind.Preparing);
        drawing.Gather(launch, forward, 0f);
    }

    /// <summary>依次推进蓄电、水平扫掠和收光，停下后不再检查接触。</summary>
    /// <param name="elapsed">受理后经过的实际世界秒数。</param>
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
                ReadLaunch();
                if (elapsed >= Windup)
                {
                    released = true;
                    head = launch;
                    endAt = Windup + Vector3.Distance(launch, destination) / Speed;
                    Note("横弧出手", launch, Windup, EffectEventKind.Released);
                }
            }

            CaptureBodies();
            if (released) Sweep(elapsed);
            RememberBodies();
        }

        time = elapsed;
        if (stoppedAt >= 0f)
        {
            float age = time - stoppedAt;
            if (age < (thunderRibs == null ? Fade : LateralBoltThunderRibs.Fade))
                drawing.Finish(launch, stop, forward, stoppedAt - Windup, age, ending);
            else if (!pendingDamage)
            {
                Note("横弧收尽", stop, time, EffectEventKind.Completed);
                Complete();
                return;
            }
        }
        else if (released)
            drawing.Travel(launch, head, forward, time - Windup);
        else
            drawing.Gather(launch, forward, time / Windup);

        DrawThunderRibs();
    }

    /// <summary>从已飞过的真雷路长出巨相，在实际停点收束。</summary>
    private void DrawThunderRibs()
    {
        if (thunderRibs == null) return;
        if (!released)
        {
            thunderRibs.Gather(launch, forward, Mathf.Clamp01(time / Windup));
            return;
        }

        Vector3 tip = stoppedAt >= 0f ? stop : head;
        float settling = stoppedAt >= 0f ? time - stoppedAt : 0f;
        var (width, height) = thunderRibs.Draw(launch, tip, forward, time - Windup, settling);
        if (!grandOpened && stoppedAt >= 0f && settling >= LateralBoltThunderRibs.Hold &&
            width > 0f && Vector3.Distance(launch, tip) >= .75f)
        {
            grandOpened = true;
            Report("横弧雷脊张开", tip, time, forward, kind: EffectEventKind.Active, strength: width, height: height);
        }
    }

    /// <summary>蓄势跟随人物，出手时锁住同一高度的发射点与目标点。</summary>
    private void ReadLaunch()
    {
        var line = ReadLine(Source, aim, forward);
        launch = line.Start;
        destination = line.End;
        forward = line.Direction;
    }

    internal static (Vector3 Start, Vector3 End, Vector2 Direction) ReadLine(Actor caster, Vector2 aim, Vector2 forward)
    {
        Vector3 foot = SpatialActorPose.Foot(caster);
        Vector2 offset = aim - (Vector2)foot;
        float distance = Mathf.Min(offset.magnitude, Range);
        if (offset.sqrMagnitude > .0001f) forward = offset.normalized;
        float lift = Mathf.Clamp(SpatialActorPose.Height(caster) * .58f, .38f, .86f);
        Vector3 axis = forward;
        Vector3 centre = foot + Vector3.forward * lift;
        return (centre + axis * Mathf.Min(.28f, distance * .5f), centre + axis * distance, forward);
    }

    /// <summary>只用原版整身贴图做短促后收、送出和回正。</summary>
    /// <param name="actor">正在绘制的原版人物。</param>
    /// <param name="renderer">人物完整贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        return actor == Source && SourceAlive && PaintSend(actor, renderer, forward, time, released);
    }

    internal static bool PaintSend(Actor actor, SpriteRenderer renderer, Vector2 forward, float time, bool released)
    {
        if (time < 0f || renderer.sprite == null || released && time >= Windup + Recovery) return false;
        float lean = released ? .18f * (1f - PixelMotion.EaseOut((time - Windup) / Recovery))
            : -.09f * Mathf.SmoothStep(0f, 1f, time / Windup);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        bool right = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip;
        FormNativeSpriteDeformation.SetAction(renderer, (Vector3)forward * lean,
            renderer.sprite.bounds.size.y * scale * .58f, renderer.transform.position, scale, null,
            Vector2.zero, flipX: right);
        return true;
    }

    /// <summary>冻结真正停点，触点余光从这里自行退场。</summary>
    /// <param name="point">实际接触面或空走的终点。</param>
    /// <param name="at">在前后两帧中求得的真实时点。</param>
    /// <param name="reason">身体、挡面或空收。</param>
    private void Stop(Vector3 point, float at, Ending reason)
    {
        stop = point;
        stoppedAt = at;
        ending = reason;
    }

    /// <summary>退出时关闭尚未送回的画面反馈。</summary>
    protected override void OnCancel()
    {
        pendingDamage = false;
        if (!Finished && Map == World.world)
            Note("横弧中止", stoppedAt >= 0f ? stop : released ? head : launch, time, EffectEventKind.Interrupted);
    }

    /// <summary>记录包含原版地图位置和高度的施放事实。</summary>
    /// <param name="phase">实录使用的事件名。</param>
    /// <param name="point">实际地图点及其高度。</param>
    /// <param name="at">本次施放中的世界秒数。</param>
    /// <param name="kind">此次发生的事实类别。</param>
    /// <param name="target">实际人物或挡格编号。</param>
    private void Note(string phase, Vector3 point, float at, EffectEventKind kind, long target = 0) =>
        Report(phase, point, at, forward, target, kind: kind, height: point.z);
}
