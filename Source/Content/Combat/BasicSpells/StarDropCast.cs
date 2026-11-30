using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>点选地面，警示后落下一颗混沌碎星，只在触地的一拍结算伤害。</summary>
/// <param name="order">正式施放入口提供的倍率和任务边界。</param>
/// <param name="radiusScale">落击圆的大小倍率。</param>
/// <param name="appearance">坠落星体的最终大小和增长时间。</param>
internal sealed partial class StarDropCast(ActiveAbilityTarget order, float radiusScale = 1f,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.star_drop", "Cultiway.BasicSpell.StarDrop", "element_root/entropy",
        7f, Range, Radius, target => new StarDropCast(target))
    {
        Pattern = new("#cf9bf0")
        {
            Release = WarnFor,
            Effect = WarnFor + FallFor,
            Power = true,
            Scale = true,
            VisualScale = true,
            VisualGrowth = true,
            AimAtEnemies = true,
            Results = [SpellResultKind.Damage],
            Create = (_, aim, part, look, _) => new StarDropCast(aim, part.Slot.Scale, look),
        },
    };

    /// <summary>瞄准距离和落击圆半径，单位为地块。</summary>
    internal const float Range = 12f, Radius = 2.2f;

    /// <summary>预警与伤害共用的落击圆半径。</summary>
    private float ImpactRadius => Radius * radiusScale;

    /// <summary>从受理到起坠、从起坠到触地，以及触地后的短闪和余屑时长。</summary>
    internal const float WarnFor = .24f, FallFor = .32f, FlashFor = .10f, SettleAfter = .37f;

    /// <summary>星体出现时的高度，以及地面冲击能够触及的脚点高度。</summary>
    internal const float StartHeight = 4.6f, GroundReach = .55f;

    /// <summary>交给通常的抗性和护盾处理的混沌伤害。</summary>
    internal const float BaseDamage = 25f;

    /// <summary>全程固定的地面落点。</summary>
    private Vector2 centre;

    /// <summary>用于筛选落击圆里的敌对人物。</summary>
    private CombatTargeting.CastEnemies enemies;

    /// <summary>实际经过时间和第一次触地时间。负值表示仍在触地前。</summary>
    private float time, impactAt = -1f;

    /// <summary>还未收到的受击结果数。</summary>
    private int pending;

    /// <summary>是否已经记过余势，以及本次施放是否已退出。</summary>
    private bool recovering, stopped;

    /// <summary>触地前随施术者退出，触地后让已经抛开的碎片自己落完。</summary>
    protected override bool SurvivesSource => impactAt >= 0f;

    /// <summary>固定受理时的地图点，铺出第一帧地面预警。</summary>
    /// <param name="input">受理后的地面坐标及敌我约束。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = input.Target;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom);
        CreateDrawing();
        Draw();
        Report("碎星锁点", centre, 0f, Vector2.zero, kind: EffectEventKind.Preparing, strength: ImpactRadius);
    }

    /// <summary>先检查落点和出手时点，触地时结算一次，随后让余屑退出。</summary>
    /// <param name="elapsed">从受理起经过的世界秒数。</param>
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

            if (previous < WarnFor && time >= WarnFor)
                Report("碎星起坠", centre, WarnFor, Vector2.zero, kind: EffectEventKind.Released, height: DropHeight);

            if (time >= WarnFor + FallFor)
            {
                impactAt = time;
                Land();
            }
        }

        if (impactAt >= 0f && time - impactAt >= FlashFor && !recovering)
        {
            recovering = true;
            Report("碎星散屑", centre, time, Vector2.zero, kind: EffectEventKind.Recovering);
        }

        if (impactAt >= 0f && time - impactAt >= SettleAfter && pending == 0)
        {
            Report("碎星收尽", centre, time, Vector2.zero, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        Draw();
    }

    /// <summary>核对实际地块是否仍在本次任务允许的范围内。</summary>
    /// <param name="point">要预告或作用的地面点。</param>
    private bool Allows(Vector2 point)
    {
        WorldTile tile = Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && order.WorldScope?.Allows(Definition, tile) != false;
    }

    /// <summary>快照触地当拍的圆内敌人，每人只交一份伤害，并记下返回的实际结果。</summary>
    private void Land()
    {
        Report("碎星触地", centre, impactAt, Vector2.zero, kind: EffectEventKind.Active, strength: ImpactRadius);
        GetHitEvent damage = CombatDamageEffects.PrepareDamage(Source,
            BaseDamage * order.RuntimeData.ResolveEffectScale(), new ElementComposition(entropy: 1f),
            damageOrigin: order.RuntimeData.DamageOrigin);
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, ImpactRadius, enemies).ToArray())
        {
            Vector2 point = actor.current_position;
            float height = actor.position_height;
            if (height > GroundReach || !Allows(point)) continue;
            long target = actor.id;
            Vector2 outward = (point - centre).normalized;
            if (!CombatDamageEffects.QueueContact(damage, target, new Vector3(point.x, point.y, height), 1f, result =>
            {
                pending--;
                if (stopped || Map != World.world || result.SettledCount == 0) return;
                if (result.HealthLost > 0)
                {
                    Report("碎星受伤", point, impactAt, outward, target, result.HealthLost, result.ShieldAbsorbed,
                        EffectEventKind.Damage, height: height);
                    ReportResult(SpellResultKind.Damage, point, outward, target, result.HealthLost, height: height);
                }
                else if (result.ShieldAbsorbed > 0f)
                    Report("碎星护盾吸收", point, impactAt, outward, target, shield: result.ShieldAbsorbed,
                        kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: height);
            })) continue;

            pending++;
            Report("碎星触敌", point, impactAt, outward, target, kind: EffectEventKind.Contact, height: height);
        }

        if (pending == 0)
            Report("碎星落空", centre, impactAt, Vector2.zero);
    }

    /// <summary>中断时停止记录迟到的结果，画层由共用施放入口回收。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && Map == World.world)
            Report("碎星中止", centre, time, Vector2.zero, kind: EffectEventKind.Interrupted);
    }
}
