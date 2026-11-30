using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>点地落下一根折枝，触地的一拍对圆内敌人结算一次木伤。</summary>
/// <param name="order">受理时交来的倍率、来源归属和世界边界。</param>
/// <param name="scale">本次折枝的落击半径倍率。</param>
/// <param name="appearance">枝身的巨相和成形速度。</param>
/// <param name="targets">同组落击已经碰到的敌人。</param>
internal sealed class FallingBoughCast(ActiveAbilityTarget order, float scale = 1f,
    SpellAppearance? appearance = null, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FallingBough", "element_root/wood",
        Cost, Range, Radius,
        Create, ActiveAbilityTargetMode.Point)
    {
        Pattern = new("#b5a16c")
        {
            Release = FallAt, Effect = LandAt, Scale = true, Power = true, GroundContact = true,
            Once = true, VisualScale = true, VisualGrowth = true, AimAtEnemies = true,
            Results = [SpellResultKind.GroundContact, SpellResultKind.Damage],
            Create = (_, aim, part, look, targets) => new FallingBoughCast(aim, part.Slot.Scale, look, targets),
        },
    };

    /// <summary>用于基础法术登记的编号。</summary>
    internal const string AbilityId = "basic.falling_bough";

    /// <summary>灵力消耗、射程与落击半径，距离以地块为单位。</summary>
    internal const float Cost = 5f, Range = 4f, Radius = 1.1f;

    /// <summary>从预告到起坠、触地的时点，以及触地后压碎、收尽的时长，单位为世界秒。</summary>
    internal const float FallAt = .15f, LandAt = .50f, CrushFor = .105f, ScatterFor = .39f;

    /// <summary>枝条起坠的离地高度、来向距离和触地时能碰到的脚点高度，单位为地块。</summary>
    internal const float StartHeight = 3.15f, StartDistance = 1.85f;
    internal const float GroundReach = .26f;

    /// <summary>进入常规防御结算的基础木伤。</summary>
    internal const float BaseDamage = 20f;

    /// <summary>固定落点、本次斜落的地图方向和施术者朝向。</summary>
    private Vector2 centre, fallDirection, aimDirection;

    /// <summary>本次施放沿用的敌我规则和独立画布。</summary>
    private CombatTargeting.CastEnemies enemies;
    private FallingBoughDrawing drawing;

    /// <summary>当前世界时间、实际触地时点和等待中的受击回报数。</summary>
    private float time, impactAt = -1f;
    private int pending;

    /// <summary>记录散屑阶段是否已报告，以及是否已回收本次施放。</summary>
    private bool scattered, stopped;

    /// <summary>已经触地的碎屑可以在施术者离场后散完。</summary>
    protected override bool SurvivesSource => impactAt >= 0f;

    /// <summary>供基础法术登记接入的创建入口。</summary>
    /// <param name="target">本次施放的参数。</param>
    internal static FallingBoughCast Create(ActiveAbilityTarget target) => new(target);

    /// <summary>固定点地位置，立即在脚下图层铺出落点的短影。</summary>
    /// <param name="input">正式入口提供的点地位置和敌我资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = input.Target;
        aimDirection = (centre - (Vector2)Source.current_position).normalized;
        float side = Mathf.Abs(aimDirection.x) > .01f ? Mathf.Sign(aimDirection.x) : Source.flip ? 1f : -1f;
        fallDirection = new Vector2(side, -.46f).normalized;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom);
        drawing = Own(new FallingBoughDrawing(Root, centre, fallDirection, unchecked((int)Id), scale, appearance));
        Report("坠枝预告", centre, 0f, fallDirection, kind: EffectEventKind.Preparing, strength: Radius * scale);
        drawing.Draw(0f, -1f);
    }

    /// <summary>按世界时间推进下坠，触地只取一次敌人，画面和受击回报收完后退出。</summary>
    /// <param name="elapsed">从受理开始经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        float previous = time;
        time = elapsed;
        if (impactAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false || !Allows(centre))
            {
                Cancel();
                return;
            }

            if (previous < FallAt && time >= FallAt)
                Report("坠枝起坠", centre - fallDirection * drawing.FallDistance, time, fallDirection,
                    kind: EffectEventKind.Released, height: drawing.FallHeight);

            if (time >= LandAt)
            {
                impactAt = time;
                Land();
            }
        }

        float age = impactAt < 0f ? -1f : time - impactAt;
        if (age >= CrushFor && !scattered)
        {
            scattered = true;
            Report("坠枝散屑", centre, time, fallDirection, kind: EffectEventKind.Recovering);
        }
        if (age >= drawing.SettleAfter && pending == 0)
        {
            Report("坠枝收尽", centre, time, fallDirection, kind: EffectEventKind.Completed);
            Complete();
            return;
        }
        drawing.Draw(time, age);
    }

    /// <summary>以枝条触地的坐标取圆内敌人，确认受击结果后写入实录。</summary>
    private void Land()
    {
        ReportResult(SpellResultKind.GroundContact, centre, fallDirection);
        float radius = Radius * scale;
        Report("坠枝触地", centre, impactAt, fallDirection, kind: EffectEventKind.Active, strength: radius);
        GetHitEvent hit = CombatDamageEffects.PrepareDamage(Source,
            BaseDamage * order.RuntimeData.ResolveEffectScale(), ElementComposition.Static.Wood,
            damageOrigin: order.RuntimeData.DamageOrigin);
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, radius, enemies).Where(CanHit).ToArray())
        {
            Vector3 foot = SpatialActorPose.Foot(actor);
            long target = actor.id;
            if (targets?.CanAffect(target) == false) continue;
            if (!CombatDamageEffects.QueueContact(hit, target, foot, 1f, result =>
            {
                pending--;
                if (stopped || Map != World.world || result.SettledCount == 0) return;
                if (result.HealthLost > 0)
                {
                    ReportResult(SpellResultKind.Damage, foot, fallDirection, target, result.HealthLost, height: foot.z);
                    Report("坠枝受伤", foot, impactAt, fallDirection, target, result.HealthLost,
                        result.ShieldAbsorbed, EffectEventKind.Damage, height: foot.z);
                }
                else if (result.ShieldAbsorbed > 0f)
                    Report("坠枝护盾吸收", foot, impactAt, fallDirection, target,
                        shield: result.ShieldAbsorbed, kind: EffectEventKind.Clash,
                        strength: result.ShieldAbsorbed, height: foot.z);
            })) continue;

            targets?.Mark(target);
            pending++;
            Report("坠枝触敌", foot, impactAt, fallDirection, target, kind: EffectEventKind.Contact, height: foot.z);
        }
        if (pending == 0)
            Report("坠枝落空", centre, impactAt, fallDirection);
    }

    /// <summary>落击只接触贴近地面的实际脚点，并遵守本次施法范围许可。</summary>
    /// <param name="actor">通过敌我和距离筛选的人物。</param>
    private bool CanHit(Actor actor) =>
        actor.position_height <= GroundReach && !actor.isAffectedByLiquid() && Allows(actor.current_position);

    /// <summary>确认当前点所在地图格仍允许这次施法。</summary>
    /// <param name="point">落点或角色脚下的平面坐标。</param>
    private bool Allows(Vector2 point)
    {
        WorldTile tile = Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && order.WorldScope?.Allows(Definition, tile) != false;
    }

    /// <summary>施术者收身、引枝下压再回正，动作施加在原版整张人物贴图上。</summary>
    /// <param name="actor">原版本轮正在绘制的人物。</param>
    /// <param name="renderer">原版整身贴图的绘制对象。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        const float returnAt = .40f;
        if (actor != Source || !SourceAlive || time >= returnAt || renderer.sprite == null) return false;
        float gather = Mathf.Sin(Mathf.PI * Mathf.Clamp01(time / FallAt));
        float press = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(FallAt, returnAt, time));
        Vector2 lean = aimDirection * (.16f * press - .09f * gather);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        bool right = Mathf.Abs(aimDirection.x) > .01f ? aimDirection.x > 0f : actor.flip;
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(lean.x, lean.y, .06f * gather - .07f * press),
            renderer.sprite.bounds.size.y * scale * .62f, renderer.transform.position, scale,
            null, Vector2.zero, flipX: right);
        return true;
    }

    /// <summary>离场回收画布，只有同一世界里的非自然结束写入中止事件。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && Map == World.world)
            Report("坠枝中止", centre, time, fallDirection, kind: EffectEventKind.Interrupted);
    }
}
