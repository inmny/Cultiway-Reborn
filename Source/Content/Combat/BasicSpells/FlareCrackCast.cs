using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在近处干地翻开一条横向火缝，只在翻到峰值时结算一次。</summary>
/// <param name="order">本次点选的地块许可和伤害倍率。</param>
/// <param name="scale">裂口实际长度和宽度的倍率。</param>
/// <param name="appearance">高焰的增长倍率和时间。</param>
/// <param name="targets">整阵选择单次作用时共用的目标名单。</param>
/// <param name="selected">选敌词条实际锁定的人物编号，普通地点术为零。</param>
internal sealed class FlareCrackCast(ActiveAbilityTarget order, float scale = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null, long selected = 0) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.FlareCrack", "element_root/fire",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
        Pattern = new("#ff8c4d")
        {
            Release = WarningTime, Effect = WarningTime + RiseTime, Power = true,
            Scale = true, Once = true, VisualScale = true, VisualGrowth = true, AimAtEnemies = true,
            Results = [SpellResultKind.Damage],
            Create = (input, aim, part, look, shared) => Create(input, aim, part.Slot.Scale, look, shared, part.Selected),
        },
    };

    /// <summary>基础法术登记编号、灵力消耗和点选距离。</summary>
    internal const string AbilityId = "basic.flare_crack";
    internal const float Cost = 5f, Range = 4.5f;

    /// <summary>暗缝、翻开和收拢各自所需的世界秒数。</summary>
    internal const float WarningTime = .24f, RiseTime = .08f, CloseTime = .18f;

    /// <summary>巨相翻开和回落留出足够的时间供远景阅读。</summary>
    private float Opening => appearance.NeedsScaleDrawing ? Mathf.Max(.55f, appearance.Seconds) : RiseTime;
    private float Closing => appearance.NeedsScaleDrawing ? .62f : CloseTime;

    /// <summary>交给普通减伤和护盾处理的基础火伤。</summary>
    internal const float BaseDamage = 14f;

    /// <summary>画面和受击共用同一条实际火缝。</summary>
    private FlareCrackBand band;
    private FlareCrackDrawing drawing;

    /// <summary>受理时确定的敌我关系。</summary>
    private CombatTargeting.CastEnemies enemies;

    /// <summary>已推进的时间、实际起翻和结算时点。</summary>
    private float time, risingAt = -1f, struckAt = -1f;

    /// <summary>还未收到普通伤害系统回报的人数。</summary>
    private int pending;

    /// <summary>标记提前结束，供迟到的回报判断。</summary>
    private bool interrupted;

    /// <summary>已经翻到峰值后，裂缝可自行闭合。</summary>
    protected override bool SurvivesSource => struckAt >= 0f;

    /// <summary>支付之前检查点选距离、干地和地块许可。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">本次点选。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) =>
        source != null && target.Object == null && target.WorldScope?.IsValid() != false &&
        CanPlace(source, target.Position, target);

    /// <summary>正式登记的工厂，按本次实际落点受理。</summary>
    /// <param name="input">正式入口交给施放的实际站位和落点。</param>
    /// <param name="target">负责范围许可和伤害倍率的原请求。</param>
    internal static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Create(input, target, 1f, default, null, 0);

    /// <summary>编排和基础术都保留相同的点选许可。</summary>
    private static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, float scale,
        SpellAppearance appearance, SpellPatternTargets targets, long selected) =>
        target.Object == null && target.WorldScope?.IsValid() != false &&
        CanPlace(input.Source, input.Target, target) ? new FlareCrackCast(target, scale, appearance, targets, selected) : null;

    /// <summary>判断实际点选位置是否可用。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">实际落点。</param>
    /// <param name="target">本次点选的许可。</param>
    private static bool CanPlace(Actor source, Vector2 point, in ActiveAbilityTarget target) =>
        (point - source.current_position).sqrMagnitude <= Range * Range &&
        FlareCrackBand.IsDry(World.world, point, target.WorldScope);

    /// <summary>锁定来向和横缝，马上在干地上画出首道暗线。</summary>
    /// <param name="input">本次实际获准的点选。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        Vector2 centre = input.Target;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? order.AttackKingdom ?? Source.kingdom);
        long aimedAt = selected;
        if (aimedAt == 0 && (appearance.NeedsScaleDrawing || scale > 1f && targets != null))
        {
            Actor nearest = CombatTargeting.EnemiesAround(centre, .7f, enemies)
                .Where(actor => Grounded(actor) && targets?.CanAffect(actor.id) != false &&
                    CanPlace(Source, actor.current_position, order))
                .OrderBy(actor => ((Vector2)actor.current_position - centre).sqrMagnitude)
                .ThenBy(actor => actor.id).FirstOrDefault();
            if (nearest != null)
            {
                centre = nearest.current_position;
                aimedAt = nearest.id;
            }
        }
        Vector2 aim = centre - Source.current_position;
        Vector2 facing = aim.sqrMagnitude > .000001f ? aim.normalized : Source.flip ? Vector2.right : Vector2.left;
        if (Source.asset.can_flip && Mathf.Abs(facing.x) > .01f) Source.setFlip(facing.x > 0f);
        if (aimedAt != 0)
            Report("火裂择敌", centre, time, facing, target: aimedAt, kind: EffectEventKind.Preparing);
        band = new FlareCrackBand(Map, centre, facing, Source, order.WorldScope, scale);
        band.Clip();
        drawing = Own(new FlareCrackDrawing(Root, band.Centre, unchecked((int)Id), scale, appearance));
        Report("火裂压缝", band.Centre, time, band.Facing, kind: EffectEventKind.Preparing);
        drawing.Draw(band, 0f, 0f, 0f);
    }

    /// <summary>重新读取墙和干地，依次推进短等、翻开、接地结算和闭合。</summary>
    /// <param name="elapsed">受理后实际经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (struckAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false || !band.IsDryAt(band.Centre))
            {
                Cancel();
                return;
            }

            band.Clip();
            if (risingAt < 0f && time >= WarningTime)
            {
                risingAt = time;
                Report("火裂起翻", band.Centre, time, band.Axis, kind: EffectEventKind.Released);
            }
            if (risingAt >= 0f && time - risingAt >= Opening)
            {
                struckAt = time;
                Strike();
            }
        }

        float after = struckAt < 0f ? 0f : time - struckAt;
        if (after >= Closing && pending == 0)
        {
            Report("火裂收尽", band.Centre, time, band.Axis, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        float rise = risingAt < 0f ? 0f : Mathf.Clamp01((time - risingAt) / Opening);
        drawing.Draw(band, Mathf.Clamp01(time / WarningTime), rise, after, Closing);
    }

    /// <summary>按当拍的实际端点和脚点取敌，每人仅向普通伤害系统提交一次。</summary>
    private void Strike()
    {
        if (band.NegativeEnd > -band.Length)
            Report("火裂负端截断", band.At(band.NegativeEnd), time, -band.Axis, kind: EffectEventKind.Clash);
        if (band.PositiveEnd < band.Length)
            Report("火裂正端截断", band.At(band.PositiveEnd), time, band.Axis, kind: EffectEventKind.Clash);
        Report("火裂翻开", band.Centre, time, band.Axis, kind: EffectEventKind.Active,
            strength: band.PositiveEnd - band.NegativeEnd);

        var damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Fire, damageOrigin: order.RuntimeData.DamageOrigin);
        if (!(damage.Damage > 0f) || band.NegativeEnd >= band.PositiveEnd) return;

        foreach (Actor actor in CombatTargeting.EnemiesAround(band.Centre, band.Radius, enemies)
                     .Distinct().ToArray())
        {
            Vector3 foot = SpatialActorPose.Foot(actor);
            if (!Grounded(actor) || targets?.CanAffect(actor.id) == false ||
                !band.Contains(foot) || !band.IsDryAt(foot)) continue;

            long target = actor.id;
            if (!CombatDamageEffects.QueueContact(damage, target, foot, 1f, result =>
                {
                    pending--;
                    if (interrupted || Map != World.world || result.SettledCount == 0) return;
                    if (result.HealthLost > 0)
                    {
                        ReportResult(SpellResultKind.Damage, foot, band.Axis, target, result.HealthLost, height: foot.z);
                        Report("火裂受伤", foot, struckAt, band.Axis, target, result.HealthLost, result.ShieldAbsorbed,
                            EffectEventKind.Damage);
                    }
                    else if (result.ShieldAbsorbed > 0f)
                        Report("火裂护盾吸收", foot, struckAt, band.Axis, target, shield: result.ShieldAbsorbed,
                            kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed);
                })) continue;

            targets?.Mark(target);
            pending++;
            Report("火裂触敌", foot, struckAt, band.Axis, target, kind: EffectEventKind.Contact);
        }
    }

    /// <summary>贴地的火唇只遮断实际在干地上的人物。</summary>
    internal static bool Grounded(Actor actor) => !actor.isInAir() && SpatialActorPose.Foot(actor).z <= .0001f &&
        !actor.asset.is_boat && !actor.isAffectedByLiquid();

    /// <summary>同一世界内提前中止时记下实际时点，共用入口会回收画层。</summary>
    protected override void OnCancel()
    {
        interrupted = !Finished;
        if (interrupted && band != null && Map == World.world)
            Report("火裂中止", band.Centre, time, band.Axis, kind: EffectEventKind.Interrupted);
    }
}
