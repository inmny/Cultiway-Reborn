using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>随施术者聚起一股短旋风，到点以实际脚下为中心结算一次。</summary>
/// <param name="order">正式施放提供的伤害倍率和任务许可。</param>
/// <param name="radiusScale">本阵位的真实作用范围倍率。</param>
/// <param name="appearance">巨相风卷的生长设定。</param>
/// <param name="targets">整阵只作用一次时共用的对象记录。</param>
internal sealed class WindSpiralCast(ActiveAbilityTarget order, float radiusScale = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WindSpiral", "skills/purification_wave",
        Cost, 0f, Radius, target => new WindSpiralCast(target), ActiveAbilityTargetMode.Self)
    {
        Mobility = ActiveAbilityCastMobility.Mobile,
        AiWeight = BasicSpellDefinition.NearbyWeight(Radius),
        Pattern = new("#B5F3D8")
        {
            RepeatSelf = true,
            Power = true,
            Scale = true,
            Once = true,
            VisualScale = true,
            VisualGrowth = true,
            Release = Windup,
            Effect = Windup,
            Results = [SpellResultKind.Damage, SpellResultKind.GroundContact],
            Create = (_, aim, part, look, shared) => new WindSpiralCast(aim, part.Slot.Scale, look, shared),
        },
    };

    /// <summary>技能栏使用的编号、灵力消耗和作用半径。</summary>
    internal const string AbilityId = "basic.wind_spiral";
    internal const float Cost = 6f, Radius = 1.85f;

    /// <summary>绘制与结算共用的起势时长。</summary>
    internal const float Windup = .26f;

    /// <summary>可触及的脚点高度差和基础风伤。</summary>
    internal const float HeightReach = .40f, BaseDamage = 20f;

    /// <summary>当前一拍用于绘制与结算的地面半径。</summary>
    private float EffectRadius => Radius * radiusScale;

    /// <summary>结算前实时采集的脚点，结算后保留在原处。</summary>
    private Vector3 foot;

    /// <summary>实际经过时间、出手时间和等待队列回报的数量。</summary>
    private float time, releasedAt = -1f;
    private int pending;

    /// <summary>本次施放沿用的敌我判断、画层和取消状态。</summary>
    private CombatTargeting.CastEnemies enemies;
    private WindSpiralDrawing drawing;
    private bool cancelled;

    /// <summary>已经拆开的气流在出手处收完。</summary>
    protected override bool SurvivesSource => releasedAt >= 0f;

    /// <summary>从原版人物的脚边起势，保留人物原有的动作和移动。</summary>
    /// <param name="input">正式入口提供的来源阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        foot = SpatialActorPose.Foot(Source);
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom);
        drawing = Own(new WindSpiralDrawing(Root, Id, EffectRadius, appearance));
        drawing.Gather(foot, 0f);
        Report("旋风起势", foot, 0f, Vector2.zero, kind: EffectEventKind.Preparing, strength: EffectRadius, height: foot.z);
    }

    /// <summary>跟脚到出手帧，随即把气流拆成留在世界里的短余势。</summary>
    /// <param name="elapsed">正式受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        time = elapsed;
        if (releasedAt < 0f) foot = SpatialActorPose.Foot(Source);
        if (order.WorldScope?.IsValid() == false || (releasedAt < 0f && !Allows(foot)))
        {
            Cancel();
            return;
        }

        if (releasedAt < 0f)
        {
            if (elapsed < Windup) drawing.Gather(foot, elapsed / Windup);
            else Release();
            return;
        }

        float age = elapsed - releasedAt;
        if (age >= drawing.Duration && pending == 0)
        {
            Report("旋风收尽", foot, elapsed, Vector2.zero, kind: EffectEventKind.Completed, height: foot.z);
            Complete();
        }
        else if (age > 0f)
        {
            drawing.Scatter(age);
        }
    }

    /// <summary>同一拍确定亮峰和真实圆心，各个合格目标只提交一次受击。</summary>
    private void Release()
    {
        releasedAt = time;
        drawing.Pulse(foot);
        Report("旋风生效", foot, releasedAt, Vector2.zero, kind: EffectEventKind.Released,
            strength: EffectRadius, height: foot.z);
        ReportGroundContact();

        var damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Wind, damageOrigin: order.RuntimeData.DamageOrigin);
        if (damage.Damage > 0f)
        {
            foreach (Actor actor in CombatTargeting.EnemiesAround(foot, EffectRadius, enemies).Distinct().OrderBy(actor => actor.id))
            {
                Vector3 target = SpatialActorPose.Foot(actor);
                if (Mathf.Abs(target.z - foot.z) > HeightReach || !Allows(target)) continue;
                long id = actor.id;
                if (targets?.CanAffect(id) == false) continue;
                Vector2 outward = ((Vector2)(target - foot)).normalized;
                if (!CombatDamageEffects.QueueContact(damage, id, target, 1f, result =>
                {
                    pending--;
                    if (cancelled || Map != World.world) return;
                    if (result.HealthLost > 0)
                    {
                        Report("旋风受伤", target, releasedAt, outward, id, result.HealthLost, result.ShieldAbsorbed,
                            EffectEventKind.Damage, height: target.z);
                        ReportResult(SpellResultKind.Damage, target, outward, id, result.HealthLost, height: target.z);
                    }
                    else if (result.ShieldAbsorbed > 0f)
                        Report("旋风护盾吸收", target, releasedAt, outward, id, shield: result.ShieldAbsorbed,
                            kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: target.z);
                })) continue;

                pending++;
                targets?.Mark(id);
                Report("旋风触敌", target, releasedAt, outward, id, kind: EffectEventKind.Contact, height: target.z);
            }
        }
        if (pending == 0) Report("旋风落空", foot, releasedAt, Vector2.zero, height: foot.z);
        Report("旋风拆流", foot, releasedAt, Vector2.zero, kind: EffectEventKind.Recovering, height: foot.z);
    }

    /// <summary>贴地散风时才把真实脚点交给地面接续。</summary>
    private void ReportGroundContact()
    {
        if (Source.isInAir() || Source.isFlying() || Source.isInsideSomething() ||
            Source.asset.is_boat || foot.z > .01f) return;

        WorldTile tile = Map.GetTile(Mathf.FloorToInt(foot.x), Mathf.FloorToInt(foot.y));
        if (!DistrictSpellCast.OpenGround(tile)) return;

        Report("旋风贴地", foot, releasedAt, Vector2.zero, kind: EffectEventKind.Contact, height: foot.z);
        ReportResult(SpellResultKind.GroundContact, foot, Vector2.zero, height: foot.z);
    }

    /// <summary>作用中心和各个实际受击点都须在任务准许的地图内。</summary>
    /// <param name="point">要核对的真实脚点。</param>
    private bool Allows(Vector2 point)
    {
        WorldTile tile = Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && order.WorldScope?.Allows(Definition, tile) != false;
    }

    /// <summary>提前退出时收回画层并停止报告旧世界的受击结果。</summary>
    protected override void OnCancel()
    {
        cancelled = true;
        if (!Finished && Map == World.world)
            Report("旋风中止", foot, time, Vector2.zero, kind: EffectEventKind.Interrupted, height: foot.z);
    }
}
