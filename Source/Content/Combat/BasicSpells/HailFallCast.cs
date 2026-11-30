using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>点地预告一簇雹粒，整簇触地时只结算一次范围冰伤。</summary>
/// <param name="order">正式施放入口提供的倍率和任务边界。</param>
/// <param name="radiusScale">本阵位实际作用的范围倍率。</param>
/// <param name="appearance">本阵位的巨相尺寸及成形时间。</param>
/// <param name="sharedTargets">启用整阵去重时记录已作用的人物。</param>
internal sealed class HailFallCast(ActiveAbilityTarget order, float radiusScale = 1f,
    SpellAppearance appearance = default, SpellPatternTargets sharedTargets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.HailFall", "skill_modifiers/freeze",
        Cost, Range, Radius, target => new HailFallCast(target), ActiveAbilityTargetMode.Point)
    {
        Pattern = new("#ace3f5")
        {
            Release = FallAt,
            Effect = LandAt,
            Power = true,
            Scale = true,
            Once = true,
            Jump = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Damage],
            Create = (_, aim, part, look, targets) => new HailFallCast(aim, part.Slot.Scale, look, targets),
        },
    };

    /// <summary>正式登记使用的法术编号。</summary>
    internal const string AbilityId = "basic.hail_fall";

    /// <summary>灵力消耗、射程和落击半径，距离以地块为单位。</summary>
    internal const float Cost = 6f, Range = 5f, Radius = 1.45f;

    /// <summary>预警和地面伤害共用的实际落击圆。</summary>
    private float ImpactRadius => Radius * radiusScale;

    /// <summary>首枚起坠、整簇触地、触地亮面退去和余粒收尽的时点，单位为世界秒。</summary>
    internal const float FallAt = .16f, LandAt = .48f;
    internal const float FlashFor = .10f, ScatterFor = .44f;

    /// <summary>经过通常抗性和护盾处理的基础冰伤。</summary>
    internal const float BaseDamage = 22f;

    /// <summary>受理时固定的地面圆心和本次选敌规则。</summary>
    private Vector2 centre;
    private CombatTargeting.CastEnemies enemies;
    private HailFallDrawing drawing;

    /// <summary>本帧时点、实际触地时点及尚未回报的结算数。</summary>
    private float time, impactAt = -1f;
    private int pending;

    /// <summary>退出后不再记录迟到的受击回报。</summary>
    private bool stopped;

    /// <summary>已触地的冰屑可以在施术者离场后散完。</summary>
    protected override bool SurvivesSource => impactAt >= 0f;

    /// <summary>固定落点与敌我规则，在第一帧画出最先显出的地标。</summary>
    /// <param name="input">正式受理交来的位置、来源和敌我资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = input.Target;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom);
        drawing = Own(new HailFallDrawing(Root, unchecked((int)Id), ImpactRadius, appearance));
        Report("雹落预告", centre, 0f, Vector2.zero, kind: EffectEventKind.Preparing, strength: ImpactRadius);
        DrawCurrent();
    }

    /// <summary>推进地标与坠落，整簇触地只取一次敌人，最后等余粒和结算回报收完。</summary>
    /// <param name="elapsed">自受理经过的实际世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        float previous = time;
        time = elapsed;
        if (impactAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false || !Allows(TileAt(centre)))
            {
                Cancel();
                return;
            }

            if (previous < FallAt && time >= FallAt)
                Report("雹落起坠", centre + drawing.Pellets[0].Offset, FallAt, Vector2.zero,
                    kind: EffectEventKind.Released, height: drawing.Pellets[0].Height);

            if (time >= LandAt)
            {
                impactAt = time;
                Land();
            }
        }

        if (impactAt >= 0f && previous < impactAt + FlashFor && time >= impactAt + FlashFor)
            Report("雹落散屑", centre, time, Vector2.zero, kind: EffectEventKind.Recovering);

        if (impactAt >= 0f && time >= impactAt + ScatterFor && pending == 0)
        {
            Report("雹落收尽", centre, time, Vector2.zero, kind: EffectEventKind.Completed);
            Complete();
            return;
        }
        DrawCurrent();
    }

    /// <summary>按配方选择原雹粒或巨晶冰冠的画法。</summary>
    private void DrawCurrent() => drawing.Draw(centre, time, impactAt < 0f ? -1f : time - impactAt);

    /// <summary>整簇共享一个结算圆。雹粒各自的触地点只用于画面和实录。</summary>
    private void Land()
    {
        Report("雹落触地", centre, impactAt, Vector2.zero, kind: EffectEventKind.Active, strength: ImpactRadius);
        if (appearance.Target > 1f)
            Report("雹落巨冠崩裂", centre, impactAt, Vector2.zero, strength: ImpactRadius);
        foreach (HailFallDrawing.Pellet pellet in drawing.Pellets)
            Report("雹粒触地", centre + pellet.Offset, impactAt, Vector2.zero);

        GetHitEvent damage = CombatDamageEffects.PrepareDamage(Source,
            BaseDamage * order.RuntimeData.ResolveEffectScale(), ElementComposition.Static.Ice,
            damageOrigin: order.RuntimeData.DamageOrigin);
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, ImpactRadius, enemies).Where(IsGrounded).ToArray())
        {
            Vector2 point = actor.current_position;
            long target = actor.id;
            if (sharedTargets?.CanAffect(target) == false) continue;
            Vector2 outward = (point - centre).normalized;
            if (!CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
            {
                pending--;
                if (stopped || Map != World.world || result.SettledCount == 0) return;
                if (result.HealthLost > 0)
                {
                    Report("雹落受伤", point, impactAt, outward, target, result.HealthLost, result.ShieldAbsorbed,
                        EffectEventKind.Damage);
                    ReportResult(SpellResultKind.Damage, point, outward, target, result.HealthLost);
                }
                else if (result.ShieldAbsorbed > 0f)
                    Report("雹落护盾吸收", point, impactAt, outward, target, shield: result.ShieldAbsorbed,
                        kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed);
            })) continue;

            sharedTargets?.Mark(target);
            pending++;
            Report("雹落触敌", point, impactAt, outward, target, kind: EffectEventKind.Contact);
        }

        if (pending == 0)
            Report("雹落落空", centre, impactAt, Vector2.zero);
    }

    /// <summary>沿用贴地作用的脚点限制及任务对该地块的许可。</summary>
    /// <param name="actor">已通过圆形范围和敌我筛选的人物。</param>
    private bool IsGrounded(Actor actor)
    {
        return HasGroundedFoot(actor) && Allows(TileAt(actor.current_position));
    }

    /// <summary>只有未悬空、没有被抛起且脚下是坚实地面的人物在原雹落作用内。</summary>
    internal static bool HasGroundedFoot(Actor actor) =>
        !actor.isInAir() && !actor.under_forces && actor.position_height <= .0001f && !actor.isAffectedByLiquid() &&
        actor.current_tile?.Type.ground == true;

    /// <summary>从实际世界平面坐标取地块。</summary>
    /// <param name="point">落点或人物脚下的世界坐标。</param>
    private WorldTile TileAt(Vector2 point) => Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>地块存在且符合本次施放的世界边界。</summary>
    /// <param name="tile">选中的地块。</param>
    private bool Allows(WorldTile tile) => tile != null && order.WorldScope?.Allows(Definition, tile) != false;

    /// <summary>退出时由共用施放入口回收画布，同一世界内的中止留下实录标记。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && Map == World.world)
            Report("雹落中止", centre, time, Vector2.zero, kind: EffectEventKind.Interrupted);
    }
}
