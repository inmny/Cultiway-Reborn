using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在选定的地面蓄起薄影，合拢时只结算一次圆形范围。</summary>
/// <param name="order">本次施放的倍率、敌我关系和任务边界。</param>
/// <param name="targets">选用整阵去重时，共用已经受理的受击对象。</param>
/// <param name="scale">本次薄影占地的倍率。</param>
/// <param name="appearance">影片纵向外观的倍率和生长时长。</param>
internal sealed class ShadowPounceCast(ActiveAbilityTarget order, SpellPatternTargets targets = null, float scale = 1f,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.shadow_pounce", "Cultiway.BasicSpell.ShadowPounce", "element_root/neg",
        6f, Range, Radius, target => new ShadowPounceCast(target))
    {
        Pattern = new("#b389c3")
        {
            Power = true,
            Scale = true,
            VisualScale = true,
            VisualGrowth = true,
            AimAtEnemies = true,
            Once = true,
            Release = RiseAt,
            Effect = CloseAt,
            Results = [SpellResultKind.Damage],
            Create = (_, aim, part, look, sharedTargets) => new ShadowPounceCast(aim, sharedTargets, part.Slot.Scale, look),
        },
    };

    /// <summary>选点距离与实际伤害半径，单位为地块。</summary>
    internal const float Range = 12f, Radius = 2.4f;

    /// <summary>薄影离地和合拢的预定时点，以及实际合拢后散开和回收的时长。</summary>
    internal const float RiseAt = .30f, CloseAt = .54f, PeelAfter = .07f, FadeAfter = .52f;

    /// <summary>交给普通抗性和护盾处理的单次阴伤害。</summary>
    internal const float BaseDamage = 24f;

    /// <summary>本次合拢的实际作用半径。</summary>
    private readonly float radius = Radius * scale;

    /// <summary>受理时锁住的地面位置。</summary>
    private Vector2 centre;

    /// <summary>按共同的敌我规则选取合拢时的目标。</summary>
    private CombatTargeting.CastEnemies enemies;

    /// <summary>跟本次施放一起回收的像素画面。</summary>
    private ShadowPounceDrawing drawing;

    /// <summary>有巨相时，替代普通薄影的立体影幕。</summary>
    private ShadowPounceGrandDrawing grandDrawing;

    /// <summary>已经经过的世界时间和实际合拢时点。负值表示尚未合拢。</summary>
    private float time, closedAt = -1f;

    /// <summary>等待返回的伤害结果数量。</summary>
    private int pending;

    /// <summary>已经退出的施放停止记录伤害结果。</summary>
    private bool stopped;

    /// <summary>伤害已送出后，贴地的余势可以自行散完。</summary>
    protected override bool SurvivesSource => closedAt >= 0f;

    /// <summary>固定地面落点，在同一位置露出第一小片影。</summary>
    /// <param name="input">正式受理时取得的地面坐标和阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = input.Target;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        if (appearance.NeedsScaleDrawing)
            grandDrawing = Own(new ShadowPounceGrandDrawing(Root, centre, radius, appearance));
        else
            drawing = Own(new ShadowPounceDrawing(Root, centre, unchecked((int)Id), radius));
        Draw(-1f);
        Report("蚀影露底", centre, 0f, Vector2.zero, kind: EffectEventKind.Preparing, strength: radius);
    }

    /// <summary>先推进露影和压合，再以实际合拢时点推进回落。结算只发生在第一次合拢。</summary>
    /// <param name="elapsed">从受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        float previous = time;
        time = elapsed;

        if (closedAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Cancel();
                return;
            }

            if (previous < RiseAt && time >= RiseAt)
                Report("蚀影翻起", centre, time, Vector2.zero, kind: EffectEventKind.Released);

            if (time >= CloseAt)
            {
                if (!Allows(centre))
                {
                    Cancel();
                    return;
                }

                closedAt = time;
                Close();
            }
        }

        float age = closedAt < 0f ? -1f : time - closedAt;
        if (age >= PeelAfter && previous - closedAt < PeelAfter)
            Report("蚀影散回", centre, time, Vector2.zero, kind: EffectEventKind.Recovering);

        if (age >= FadeAfter && pending == 0)
        {
            Report("蚀影消尽", centre, time, Vector2.zero, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        Draw(age);
    }

    /// <summary>从同一次施放的时间推进当前影片。</summary>
    /// <param name="age">合拢后经过的时间，尚未合拢时为负。</param>
    private void Draw(float age)
    {
        drawing?.Draw(time, age);
        grandDrawing?.Draw(time, age);
    }

    /// <summary>按实际脚下地块判断任务是否允许本次作用。</summary>
    /// <param name="point">实际地面坐标。</param>
    private bool Allows(Vector2 point)
    {
        WorldTile tile = Map.GetTileSimple(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && order.WorldScope?.Allows(Definition, tile) != false;
    }

    /// <summary>采集合拢当拍的敌人，每人只送一次普通受击。选用整阵去重时也记录跨阵位的受击。</summary>
    private void Close()
    {
        Report("蚀影合拢", centre, closedAt, Vector2.zero, kind: EffectEventKind.Active, strength: radius);
        GetHitEvent damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Neg, damageOrigin: order.RuntimeData.DamageOrigin);
        var seen = new HashSet<long>();
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, radius, enemies).ToArray())
        {
            long target = actor.id;
            Vector2 point = actor.current_position;
            if (!seen.Add(target) || targets?.CanAffect(target) == false ||
                order.WorldScope != null && !Allows(point)) continue;

            Vector2 inward = (centre - point).normalized;
            if (!CombatDamageEffects.QueueContact(damage, target, point, 1f, result =>
            {
                pending--;
                if (stopped || Map != World.world || result.SettledCount == 0) return;
                if (result.HealthLost > 0)
                {
                    Report("蚀影受伤", point, closedAt, inward, target, result.HealthLost, result.ShieldAbsorbed,
                        EffectEventKind.Damage);
                    ReportResult(SpellResultKind.Damage, point, inward, target, result.HealthLost);
                }
                else if (result.ShieldAbsorbed > 0f)
                    Report("蚀影护盾吸收", point, closedAt, inward, target, shield: result.ShieldAbsorbed,
                        kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed);
            })) continue;

            pending++;
            targets?.Mark(target);
            Report("蚀影接触", point, closedAt, inward, target, kind: EffectEventKind.Contact);
        }

        if (pending == 0)
            Report("蚀影落空", centre, closedAt, Vector2.zero);
    }

    /// <summary>提前退出时记录终止，画层交还给共用施放入口。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && Map == World.world)
            Report("蚀影中止", centre, time, Vector2.zero, kind: EffectEventKind.Interrupted);
    }
}
