using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>沿出手方向推进一次弧形浪头，以贴地的波前扫过敌人。</summary>
/// <param name="order">正式受理时提供的目标、作用倍率和任务边界。</param>
/// <param name="widthScale">阵位实际横扫宽度的倍率。</param>
/// <param name="appearance">波后水面和离地卷浪的增长。</param>
/// <param name="targets">选择整阵只结算一次时的共用命中记录。</param>
internal sealed class WaterSurgeCast(ActiveAbilityTarget order, float widthScale = 1f,
    SpellAppearance appearance = default, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.water_surge", "Cultiway.BasicSpell.WaterSurge", "element_root/water",
        6f, Range, 0f, target => new WaterSurgeCast(target))
    {
        Pattern = new("#77CBEA")
        {
            Release = Windup,
            Scale = true,
            Power = true,
            Once = true,
            Sequential = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            CanPlace = (_, aim, _) => aim.Object is not Actor target || target.position_height <= CrestHeight,
            Create = (_, aim, part, look, shared) => new WaterSurgeCast(aim, part.Slot.Scale, look, shared),
            Results = [SpellResultKind.Damage, SpellResultKind.WaterReached],
        },
    };

    /// <summary>瞄准距离也是浪头中央最远能到达的距离。</summary>
    internal const float Range = 10f;

    /// <summary>实际波前半宽、浪头可接触的纵深及离地高度。</summary>
    internal const float HalfWidth = 1.8f, ContactDepth = .58f, CrestHeight = .46f;

    /// <summary>蓄势、推移和退水的世界秒数。</summary>
    internal const float Windup = .20f, Travel = .64f, Recovery = .30f;

    /// <summary>交给正常防御结算的基础水伤害。</summary>
    internal const float Damage = 18f;

    /// <summary>任务约束和正式能力共用的编号。</summary>
    private const string Operation = "basic.water_surge";

    /// <summary>单次施放里已经接触的敌人。</summary>
    private readonly HashSet<long> contacted = new();

    /// <summary>蓄势开始时定下的地面位置、瞄准方向和横向。</summary>
    private Vector2 origin, direction, side;

    /// <summary>交由共用入口判断的敌我关系和受击资料。</summary>
    private CombatTargeting.CastEnemies enemies;
    private GetHitEvent damage;

    /// <summary>本次画层及已经推进到的时间和距离。</summary>
    private WaterSurgeDrawing drawing;
    private float time, front;
    private bool released;

    /// <summary>锁定方向，先在脚前显示会抬起的水缘。</summary>
    /// <param name="input">施术者和正式锁定的瞄准点。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = Source.current_position;
        direction = (input.Target - origin).normalized;
        if (direction == Vector2.zero) direction = Source.flip ? Vector2.right : Vector2.left;
        side = new Vector2(-direction.y, direction.x);
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        drawing = Own(new WaterSurgeDrawing(Root, origin, direction, side, unchecked((int)Id),
            HalfWidth * widthScale, appearance));
        drawing.Prepare(0f);
        Report("涌潮蓄势", origin, 0f, direction, kind: EffectEventKind.Preparing, strength: HalfWidth * widthScale * 2f);
    }

    /// <summary>先蓄势，再扫过这帧跨越的地面，最后只画退水。</summary>
    /// <param name="elapsed">自受理以来过去的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }
        if (time < Windup)
        {
            drawing.Prepare(time / Windup);
            return;
        }
        if (!released)
        {
            released = true;
            damage = CombatDamageEffects.PrepareDamage(Source, Damage * order.RuntimeData.ResolveEffectScale(),
                ElementComposition.Static.Water);
            Report("涌潮出手", origin, time, direction, kind: EffectEventKind.Released, strength: Range);
        }
        if (front < Range)
        {
            float next = FrontAt(time);
            Sweep(front, next);
            front = next;
            if (front >= Range)
            {
                Report("涌潮退水", origin + direction * front, time, direction, kind: EffectEventKind.Recovering);
                CheckShallows();
            }
        }

        if (time >= Windup + Travel + Recovery)
        {
            Report("涌潮结束", origin + direction * front, time, direction, kind: EffectEventKind.Completed);
            Complete();
            return;
        }
        drawing.Draw(time, front);
    }

    /// <summary>给绘制和命中提供同一个浪头推移距离。</summary>
    /// <param name="elapsed">自受理以来的世界秒数。</param>
    internal static float FrontAt(float elapsed) => Range * Mathf.InverseLerp(Windup, Windup + Travel, elapsed);

    /// <summary>从波前中央到左右两端的后掠距离。</summary>
    /// <param name="lane">横向位置除以半宽，左右边缘分别为负一和一。</param>
    internal static float FrontInset(float lane) => .56f * lane * lane;

    /// <summary>浪头中央推到极限时，确认它是否真的进入可作用的未冻浅水。</summary>
    private void CheckShallows()
    {
        Vector2 point = origin + direction * front;
        WorldTile tile = Map.GetTileSimple(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        if (tile is not { Type: { liquid: true } } || tile.isTemporaryFrozen() ||
            tile.main_type != TileLibrary.shallow_waters && tile.main_type != TileLibrary.pit_shallow_waters ||
            order.WorldScope?.Allows(Operation, tile) == false) return;

        Report("涌潮触浅水", point, time, direction, kind: EffectEventKind.WorldResult);
        ReportResult(SpellResultKind.WaterReached, point, direction);
    }

    /// <summary>用两帧间扫过的浪头带判断人物脚下位置，避免一帧跨过敌人。</summary>
    /// <param name="from">上一帧的波前距离。</param>
    /// <param name="to">这一帧的波前距离。</param>
    private void Sweep(float from, float to)
    {
        foreach (Actor actor in CombatTargeting.EnemiesAround(origin, Range, enemies))
        {
            if (actor.position_height > CrestHeight || contacted.Contains(actor.id) ||
                targets?.CanAffect(actor.id) == false) continue;
            Vector2 point = actor.current_position;
            Vector2 offset = point - origin;
            float lane = Vector2.Dot(offset, side) / (HalfWidth * widthScale);
            float forward = Vector2.Dot(offset, direction);
            float reach = forward + FrontInset(lane);
            if (Mathf.Abs(lane) > 1f || forward < 0f || reach < from - ContactDepth || reach > to) continue;
            WorldTile tile = Map.GetTileSimple(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
            if (tile != null && order.WorldScope?.Allows(Operation, tile) != false)
                Contact(actor.id, point, actor.position_height, lane);
        }
    }

    /// <summary>确认接触和实际扣血分开记录，水花从真实接触点飞起。</summary>
    /// <param name="target">被扫到的原版人物编号。</param>
    /// <param name="point">接触的地图位置。</param>
    /// <param name="height">人物脚下的离地高度。</param>
    /// <param name="lane">接触点在浪头横向上的位置。</param>
    private void Contact(long target, Vector2 point, float height, float lane)
    {
        float at = time;
        var location = new Vector3(point.x, point.y, height);
        if (!CombatDamageEffects.QueueContact(damage, target, location, 1f, result =>
            {
                if (Map != World.world || result.SettledCount == 0) return;
                var kind = result.HealthLost == 0 && result.ShieldAbsorbed > 0f
                    ? EffectEventKind.Clash : EffectEventKind.Damage;
                Report("涌潮结算", point, at, direction, target, result.HealthLost, result.ShieldAbsorbed, kind,
                    strength: result.HealthLost > 0 ? result.HealthLost : result.ShieldAbsorbed, height: height);
                if (result.HealthLost > 0)
                    ReportResult(SpellResultKind.Damage, point, direction, target, result.HealthLost, height: height);
            })) return;

        contacted.Add(target);
        targets?.Mark(target);
        drawing.Splash(point, height, lane, at);
        Report("涌潮触敌", point, at, direction, target, kind: EffectEventKind.Contact, height: height);
    }

    /// <summary>用原版整身贴图表现收手、送出水浪和回正。</summary>
    /// <param name="actor">正在绘制的原版人物。</param>
    /// <param name="renderer">当前人物贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer) =>
        actor == Source && SourceAlive && PaintGesture(actor, renderer, direction, time);

    /// <summary>按原身法画出收手、推浪和回正，供共用施放入口调用。</summary>
    internal static bool PaintGesture(Actor actor, SpriteRenderer renderer, Vector2 direction, float time)
    {
        const float settle = .21f;
        if (renderer.sprite == null || time >= Windup + settle) return false;

        float load = Mathf.Sin(Mathf.InverseLerp(0f, Windup, time) * Mathf.PI);
        float push = Mathf.InverseLerp(Windup - .06f, Windup, time) *
            (1f - Mathf.InverseLerp(Windup + .04f, Windup + settle, time));
        bool right = Mathf.Abs(direction.x) > .01f ? direction.x > 0f : actor.flip;
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .65f;
        FormNativeSpriteDeformation.SetAction(renderer,
            new Vector3((.18f * push - .11f * load) * (right ? 1f : -1f), 0f, -.10f * load),
            shoulder, renderer.transform.position, scale, null, Vector2.zero, flipX: right);
        return true;
    }

    /// <summary>同一个世界里的提前退出也留下一笔，画层由共用入口回收。</summary>
    protected override void OnCancel()
    {
        if (!Finished && Map == World.world)
            Report("涌潮中断", origin + direction * front, time, direction, kind: EffectEventKind.Interrupted);
    }
}
