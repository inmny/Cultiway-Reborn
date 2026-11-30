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

/// <summary>先亮出侧弯的走向，再沿同一条折线送出只触碰一次的雷头。</summary>
/// <param name="order">本次正式点选、伤害倍率与场内许可。</param>
/// <param name="appearance">本阵位的外观大小和生长时长。</param>
internal sealed partial class BentVoltCast(ActiveAbilityTarget order, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.BentVolt", "artifact_atoms/thunder_pattern",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanAim(caster, target),
        Pattern = new("#a5c5ff")
        {
            Release = Windup, Sequential = true, Power = true,
            VisualScale = true, VisualGrowth = true,
            AimAtEnemies = true,
            Create = (_, aim, _, look, _) => new BentVoltCast(aim, look),
            Results = [SpellResultKind.Damage, SpellResultKind.Arrived]
        },
    };

    /// <summary>基础法术编号。</summary>
    internal const string AbilityId = "basic.bent_volt";

    /// <summary>灵力消耗、点选距离与减伤前的雷伤。</summary>
    internal const float Cost = 5f, Range = 4.5f, BaseDamage = 13f;

    /// <summary>预告、飞行、收光和人物回正所用的时间与速度。</summary>
    internal const float Windup = .25f, Speed = 11.5f, Fade = .26f, Recovery = .17f;

    /// <summary>推进雷头真实参与接触的半径。</summary>
    internal const float Radius = .16f;

    /// <summary>预告和实际飞行共用的路线，以及本次点选与朝向。</summary>
    private readonly BentVoltPath path = new();
    private Vector2 aim, forward;

    /// <summary>正式敌我、伤害来源及地图许可。</summary>
    private Kingdom kingdom;
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;
    private ConstructionWorldScope wallScope;

    /// <summary>实际走过的长度、停点、来向及尚未回报的伤害。</summary>
    private BentVoltDrawing drawing;
    private float time, distance, stoppedAt = -1f;
    private Vector3 stop;
    private Vector2 stopDirection;
    private Ending ending;
    private bool released, pendingDamage;

    /// <summary>区别空走末端、挡面和首个触到的人物。</summary>
    internal enum Ending { Empty, Blocked, Enemy }

    /// <summary>核对点选在地图内、施放距离内且有作用许可。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">地面点选和场内许可。</param>
    internal static bool CanAim(Actor source, in ActiveAbilityTarget target)
    {
        if (World.world is not { } map || source?.isAlive() != true ||
            target.Object != null || target.WorldScope?.IsValid() == false)
            return false;

        Vector2 point = target.Position;
        float squared = (point - source.current_position).sqrMagnitude;
        if (!(squared > .0001f && squared <= Range * Range)) return false;
        return WallSparkContact.TileAt(map, point) is { } tile &&
            target.WorldScope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>为基础法术表建立一次正式点选施放。</summary>
    /// <param name="input">正式入口交付的人物及地图位置。</param>
    /// <param name="target">点选、伤害和场内许可。</param>
    internal static BentVoltCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanAim(input.Source, target) ? new BentVoltCast(target) : null;

    /// <summary>取原版身位与归属，先画裁到首个挡面的地面预告。</summary>
    /// <param name="input">本次施放的位置、来源和阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        aim = input.Target;
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, kingdom);
        damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Lightning, damageOrigin: order.RuntimeData.DamageOrigin);
        if (order.WorldScope is { } scope)
            wallScope = new ConstructionWorldScope(scope.IsValid, (_, tile) => scope.Allows(AbilityId, tile));
        drawing = Own(new BentVoltDrawing(Root, appearance));
        ReadPath();
        CaptureBodies();
        RememberBodies();
        Note("弯雷预告", path.Knots[0], 0f, forward, EffectEventKind.Preparing);
        DrawPreview(0f);
    }

    /// <summary>依次更新预告、扫过折线和收光，真正停下后只等待余光和伤害回报。</summary>
    /// <param name="elapsed">从正式施放起经过的世界秒数。</param>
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
                ReadPath();
                if (elapsed >= Windup)
                {
                    released = true;
                    Note("弯雷出手", path.Knots[0], Windup, path.DirectionAt(0f), EffectEventKind.Released);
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
            drawing.Finish(path, distance, stop, stopDirection, stoppedAt - Windup, age, ending);
            if (age >= (appearance.Target > 1f ? BentVoltDrawing.GrandFade : Fade) && !pendingDamage)
            {
                Note("弯雷收尽", stop, time, stopDirection, EffectEventKind.Completed);
                Complete();
            }
        }
        else if (released)
            drawing.Travel(path, distance, time - Windup);
        else
            DrawPreview(time / Windup);
    }

    /// <summary>在离手前用真实脚位定路线，离手后固定各个折点。</summary>
    private void ReadPath()
    {
        Vector3 foot = SpatialActorPose.Foot(Source);
        Vector2 offset = aim - (Vector2)foot;
        float reach = Mathf.Min(offset.magnitude, Range);
        if (reach > .0001f) forward = offset.normalized;
        float lift = Mathf.Clamp(SpatialActorPose.Height(Source) * .55f, .36f, .82f);
        path.Set(foot + Vector3.forward * lift, forward, reach);
    }

    /// <summary>预告用与真雷头相同的厚度检查折线，每段都从地图读取挡面。</summary>
    /// <param name="progress">预告经过的比例。</param>
    private void DrawPreview(float progress)
    {
        for (int leg = 0; leg < BentVoltPath.LegCount; leg++)
        {
            var block = Block(path.Knots[leg], path.Knots[leg + 1]);
            if (block.Fraction > 1f) continue;
            drawing.Preview(path, Mathf.Lerp(path.Marks[leg], path.Marks[leg + 1], block.Fraction), progress);
            return;
        }
        drawing.Preview(path, path.Length, progress);
    }

    /// <summary>以完整的原版贴图稍微后收、顺着第一折送出并回正。</summary>
    /// <param name="actor">原版绘制中的人物。</param>
    /// <param name="renderer">原版整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        return actor == Source && SourceAlive && PaintLead(actor, renderer, forward, path.DirectionAt(0f), time);
    }

    internal static bool PaintLead(Actor actor, SpriteRenderer renderer, Vector2 forward, Vector2 lead, float elapsed)
    {
        if (renderer.sprite == null || elapsed >= Windup + Recovery) return false;
        float lean = elapsed >= Windup ? .2f * (1f - PixelMotion.EaseOut((elapsed - Windup) / Recovery))
            : -.11f * Mathf.SmoothStep(0f, 1f, elapsed / Windup);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        bool right = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip;
        FormNativeSpriteDeformation.SetAction(renderer, (Vector3)lead * lean,
            renderer.sprite.bounds.size.y * scale * .58f, renderer.transform.position, scale, null,
            Vector2.zero, flipX: right);
        return true;
    }

    /// <summary>冻结真实停点及其沿路位置。</summary>
    /// <param name="point">表面触点或实际终点。</param>
    /// <param name="along">沿折线量出的实际距离。</param>
    /// <param name="direction">停下前一刻的来向。</param>
    /// <param name="reason">空走、挡面或人物。</param>
    private void Stop(Vector3 point, float along, Vector2 direction, Ending reason)
    {
        distance = along;
        stoppedAt = Windup + along / Speed;
        stop = point;
        stopDirection = direction;
        ending = reason;
    }

    /// <summary>退出专属施放并停止等待画面回报。</summary>
    protected override void OnCancel()
    {
        pendingDamage = false;
        if (!Finished && Map == World.world)
            Note("弯雷中止", stoppedAt >= 0f ? stop : path.At(distance), time, forward, EffectEventKind.Interrupted);
    }

    /// <summary>记录世界中实际发生的一拍。</summary>
    /// <param name="phase">实录中的事件名。</param>
    /// <param name="point">地图位置及离地高度。</param>
    /// <param name="at">从受理起算的准确时点。</param>
    /// <param name="direction">此处实际前进的方向。</param>
    /// <param name="kind">这次发生的事实类别。</param>
    /// <param name="target">人物或挡格编号。</param>
    private void Note(string phase, Vector3 point, float at, Vector2 direction, EffectEventKind kind, long target = 0) =>
        Report(phase, point, at, direction, target, kind: kind, height: point.z);
}
