using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>锁住一个地面点，预警后在破土的一拍结算圆形范围。</summary>
/// <param name="order">本次瞄准的对象、作用倍率和任务边界。</param>
/// <param name="radiusScale">当前阵位的伤害范围倍率。</param>
/// <param name="appearance">岩层的外观大小和生长时间。</param>
/// <param name="targets">整阵只结算一次时共用的受击人物记录。</param>
internal sealed class EarthSpikeCast(ActiveAbilityTarget order, float radiusScale = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.earth_spike", "Cultiway.BasicSpell.EarthSpike", "element_root/earth",
        7f, Range, Radius, target => new EarthSpikeCast(target))
    {
        Pattern = new("#a9784d")
        {
            Effect = WarningTime,
            Power = true,
            Scale = true,
            Once = true,
            VisualScale = true,
            VisualGrowth = true,
            AimAtEnemies = true,
            Results = [SpellResultKind.Damage],
            Create = (_, aim, part, look, shared) => new EarthSpikeCast(aim, part.Slot.Scale, look, shared),
        },
    };

    /// <summary>瞄准距离与实际伤害半径，单位为地块。</summary>
    internal const float Range = 12f, Radius = 2.5f;

    /// <summary>预警时长，以及破土后开始松裂和画面收完的时间。</summary>
    internal const float WarningTime = .36f, FractureAfter = .25f, SettleAfter = .85f;

    /// <summary>交给正常抗性及护盾处理的土伤害。</summary>
    internal const float BaseDamage = 26f;

    /// <summary>本次实际用于选取敌人和描绘地面预警的半径。</summary>
    private float EffectRadius => Radius * radiusScale;

    /// <summary>锁定后的落点和出招方向。</summary>
    private Vector2 centre, direction;

    /// <summary>按共同敌我规则筛选目标。</summary>
    private CombatTargeting.CastEnemies enemies;

    /// <summary>本次预警和岩块所在的画层。</summary>
    private EarthSpikeDrawing drawing;

    /// <summary>实际经过时间和首次破土时点。负值表示尚未破土。</summary>
    private float time, impactAt = -1f;

    /// <summary>等待返回的受击结果及施放阶段。</summary>
    private int pending;
    private bool fractured, cancelled;

    /// <summary>已破土的碎石继续落完，预警中的施放随来源退出。</summary>
    protected override bool SurvivesSource => impactAt >= 0f;

    /// <summary>从受理入口取得地面点，之后只按这个点计算。</summary>
    /// <param name="input">已受理的实际地面坐标和目标阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = input.Target;
        direction = (centre - Source.current_position).normalized;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        drawing = Own(new EarthSpikeDrawing(Root, centre, direction.x < 0f, unchecked((int)Id),
            EffectRadius, appearance));
        drawing.Draw(0f, -1f);
        Report("岩突锁点", centre, 0f, direction, kind: EffectEventKind.Preparing, strength: EffectRadius);
    }

    /// <summary>先推进预警和一次破土，再让岩块与碎屑按实际破土时间退场。</summary>
    /// <param name="elapsed">从受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (impactAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Cancel();
                return;
            }

            if (time >= WarningTime)
            {
                if (!AllowedAt(centre))
                {
                    Cancel();
                    return;
                }

                impactAt = time;
                BreakGround();
            }
        }

        float age = impactAt < 0f ? -1f : time - impactAt;
        if (!fractured && age >= FractureAfter)
        {
            fractured = true;
            Report("岩突松裂", centre, time, direction, kind: EffectEventKind.Recovering);
        }

        if (age >= SettleAfter && pending == 0)
        {
            Report("岩突回收", centre, time, direction, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        drawing.Draw(time, age);
    }

    /// <summary>落点和范围内的人物都沿用本次任务的地块边界。</summary>
    /// <param name="point">本次要作用的地面位置。</param>
    private bool AllowedAt(Vector2 point)
    {
        WorldTile tile = Map.GetTileSimple(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && order.WorldScope?.Allows(Definition, tile) != false;
    }

    /// <summary>按破土当拍的人物位置筛选，排队一次并记录实际扣血或吸收。</summary>
    private void BreakGround()
    {
        Report("岩突破土", centre, impactAt, direction, kind: EffectEventKind.Active, strength: EffectRadius);
        GetHitEvent damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Earth);
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, EffectRadius, enemies).ToArray())
        {
            Vector2 point = actor.current_position;
            if (order.WorldScope != null && !AllowedAt(point)) continue;
            long target = actor.id;
            if (targets?.CanAffect(target) == false) continue;
            if (!CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
            {
                pending--;
                if (cancelled || result.SettledCount == 0) return;
                if (result.HealthLost > 0)
                {
                    ReportResult(SpellResultKind.Damage, point, direction, target, result.HealthLost);
                    Report("岩突受伤", point, impactAt, direction, target, result.HealthLost, result.ShieldAbsorbed,
                        EffectEventKind.Damage);
                }
                else if (result.ShieldAbsorbed > 0f)
                    Report("岩突护盾吸收", point, impactAt, direction, target, shield: result.ShieldAbsorbed,
                        kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed);
            })) continue;

            pending++;
            targets?.Mark(target);
            Report("岩突接触", point, impactAt, direction, target, kind: EffectEventKind.Contact);
        }

        if (pending == 0)
            Report("岩突落空", centre, impactAt, direction);
    }

    /// <summary>退出时回收画层，仍在同一张地图时记录提前终止。</summary>
    protected override void OnCancel()
    {
        cancelled = true;
        if (!Finished && Map == World.world)
            Report("岩突中止", centre, time, direction, kind: EffectEventKind.Interrupted);
    }
}
