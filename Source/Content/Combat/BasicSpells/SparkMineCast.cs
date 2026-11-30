using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Visuals;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在指定地面上方短聚一颗电珠，到时只结算一次脚边放电。</summary>
/// <param name="order">正式施放提供的伤害倍率和任务边界。</param>
/// <param name="radius">实际放电和地面预警共用的半径。</param>
/// <param name="appearance">悬珠外壳的大小与成形时长。</param>
internal sealed class SparkMineCast(ActiveAbilityTarget order, float radius = SparkMineCast.Radius,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.SparkMine", "artifact_atoms/thunder_pattern",
        Cost, Range, Radius, target => new SparkMineCast(target), ActiveAbilityTargetMode.Point)
    {
        Pattern = new("#67cefa")
        {
            Effect = ChargeFor,
            Power = true,
            Scale = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Create = (_, aim, part, look, _) => new SparkMineCast(aim, Radius * part.Slot.Scale, look),
            Results = [SpellResultKind.Damage],
        },
    };

    /// <summary>登记和实录共用的编号。</summary>
    internal const string AbilityId = "basic.spark_mine";

    /// <summary>受理灵力、瞄准距离和伤害圆半径，距离以地块计。</summary>
    internal const float Cost = 6f, Range = 5f, Radius = 1.25f;

    /// <summary>聚电时间和放电后画面收净的时长，单位为世界秒。</summary>
    internal const float ChargeFor = .42f, FadeFor = .14f;

    /// <summary>普通雷伤量和贴地放电能够碰到的脚点高度。</summary>
    internal const float BaseDamage = 16f, GroundReach = .20f;

    /// <summary>放电、预警和放电余光共用的半径。</summary>
    private readonly float pulseRadius = radius;

    /// <summary>巨相的开壳余势留在原落点，普通鸣珠沿用原有的收尽时长。</summary>
    private float DischargeDrawingTime => appearance.Target > 1f ? .34f : FadeFor;

    /// <summary>受理时锁定的地面点与本次敌我规则。</summary>
    private Vector2 centre;
    private CombatTargeting.CastEnemies enemies;
    private SparkMineDrawing drawing;

    /// <summary>施放已经经过的时间与实际放电时点。负值表示尚在聚电。</summary>
    private float time, pulseAt = -1f;

    /// <summary>还未返回的受击结果数，以及本次是否已经退出。</summary>
    private int pending;
    private bool stopped;

    /// <summary>放电后的余光可以自行收完。</summary>
    protected override bool SurvivesSource => pulseAt >= 0f;

    /// <summary>在同一个实际地面点建立投影、预警和离地电珠。</summary>
    /// <param name="input">受理时提供的实际地图点与敌我约束。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = input.Target;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom);
        drawing = Own(new SparkMineDrawing(Root, unchecked((int)Id), pulseRadius, appearance));
        Report("鸣珠锁点", centre, 0f, Vector2.zero, kind: EffectEventKind.Preparing, strength: pulseRadius,
            height: appearance.Target > 1f ? drawing.GrandHeight(0f) : SparkMineDrawing.HoverHeight(0f));
        drawing.Draw(centre, 0f, -1f);
    }

    /// <summary>到点才读取圈内站位并放电，接着收回余光和画层。</summary>
    /// <param name="elapsed">施放已经经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (pulseAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Cancel();
                return;
            }

            if (time >= ChargeFor)
            {
                if (!Allows(centre))
                {
                    Cancel();
                    return;
                }

                pulseAt = time;
                Discharge();
            }
        }

        if (pulseAt >= 0f && time - pulseAt >= DischargeDrawingTime && pending == 0)
        {
            Report("鸣珠收尽", centre, time, Vector2.zero, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        drawing.Draw(centre, time, pulseAt < 0f ? -1f : time - pulseAt);
    }

    /// <summary>锁点和受击脚点必须在本次任务允许的地图内。</summary>
    /// <param name="point">实际地面位置。</param>
    private bool Allows(Vector2 point)
    {
        WorldTile tile = Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && order.WorldScope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>以地面为中心放电，只对当拍在圈内的贴地敌人各排一次普通雷伤。</summary>
    private void Discharge()
    {
        Report("鸣珠放电", centre, pulseAt, Vector2.zero, kind: EffectEventKind.Active, strength: pulseRadius);
        SpatialCombatFeedback.Sound(CombatContactFeedback.Lightning, centre);
        GetHitEvent damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Lightning, damageOrigin: order.RuntimeData.DamageOrigin);
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, pulseRadius, enemies).ToArray())
        {
            Vector3 foot = SpatialActorPose.Foot(actor);
            if (foot.z > GroundReach || !Allows(foot)) continue;
            long target = actor.id;
            Vector2 outward = ((Vector2)foot - centre).normalized;
            if (!CombatDamageEffects.QueueContact(damage, target, foot, 1f, result =>
            {
                pending--;
                if (stopped || Map != World.world || result.SettledCount == 0) return;
                if (result.HealthLost > 0)
                {
                    ReportResult(SpellResultKind.Damage, foot, outward, target, result.HealthLost, height: foot.z);
                    Report("鸣珠受伤", foot, pulseAt, outward, target, result.HealthLost, result.ShieldAbsorbed,
                        EffectEventKind.Damage, height: foot.z);
                }
                else if (result.ShieldAbsorbed > 0f)
                    Report("鸣珠护盾吸收", foot, pulseAt, outward, target, shield: result.ShieldAbsorbed,
                        kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: foot.z);
            })) continue;

            pending++;
            Report("鸣珠触敌", foot, pulseAt, outward, target, kind: EffectEventKind.Contact, height: foot.z);
        }

        if (pending == 0) Report("鸣珠落空", centre, pulseAt, Vector2.zero);
    }

    /// <summary>退出时停止接收迟到的结果，并记录同一世界内的提前中止。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && Map == World.world)
            Report("鸣珠中止", centre, time, Vector2.zero, kind: EffectEventKind.Interrupted);
    }
}
