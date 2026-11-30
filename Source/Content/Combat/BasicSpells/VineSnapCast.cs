using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>先标定脚前的一条地带，在藤梢甩直的一拍结算其中的敌人。</summary>
/// <param name="order">正式受理的目标、作用倍率与任务边界。</param>
/// <param name="spread">横向展开倍率。展开越宽，藤梢向前甩得越短。</param>
/// <param name="appearance">藤架的外观倍率和长成时间。</param>
internal sealed class VineSnapCast(ActiveAbilityTarget order, float spread = 1f,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.vine_snap", "Cultiway.BasicSpell.VineSnap", "element_root/wood",
        5f, Range, 0f, target => new VineSnapCast(target))
    {
        Pattern = new("#79bd53")
        {
            Release = WarningTime,
            Effect = WarningTime + LashTime,
            Power = true,
            Scale = true,
            VisualScale = true,
            VisualGrowth = true,
            AimAtEnemies = true,
            HalfWidth = VineSnapCast.HalfWidth,
            Create = (_, aim, part, look, _) => new VineSnapCast(aim, part.Slot.Scale, look),
            Results = [SpellResultKind.Damage],
        },
    };

    /// <summary>正式瞄准距离，也是条带末端到施术者的距离，单位为地块。</summary>
    internal const float Range = 6f;

    /// <summary>条带起点、半宽和可触及的脚部高度，单位为地块。</summary>
    internal const float RootAt = .5f, HalfWidth = .9f, ReachHeight = .45f, StrikeTipHeight = .16f;

    /// <summary>预警、甩直、回卷和收尽的时长。回卷和收尽都从甩直起算。</summary>
    internal const float WarningTime = .24f, LashTime = .14f, RecoilAfter = .10f, FinishAfter = .40f;

    /// <summary>交给正式受击队列的基础木伤害。</summary>
    internal const float BaseDamage = 22f;

    /// <summary>预警、藤身和实际结算共用的前伸距离与半宽。</summary>
    private float Reach => RootAt + (Range - RootAt) / Mathf.Max(1f, spread);
    private float Width => HalfWidth * spread;

    /// <summary>巨藤成形后多停一拍，再让高处枝叶随根脚卷下。</summary>
    private float RecoilDelay => appearance.Target > 1f ? .26f : RecoilAfter;
    private float FinishDelay => appearance.Target > 1f ? .75f : FinishAfter;

    /// <summary>条带的起算位置、长轴和横轴。</summary>
    private Vector2 origin, forward, side;

    /// <summary>本次施放的敌我关系与画层。</summary>
    private CombatTargeting.CastEnemies enemies;
    private VineSnapDrawing drawing;

    /// <summary>当前世界秒数、首次抬藤和甩直时点。负值表示尚未进入该段。</summary>
    private float time, liftedAt = -1f, struckAt = -1f;

    /// <summary>受理时的世界钟读数，用于给延后返回的受击结果计时。</summary>
    private double startedAt;

    /// <summary>是否已经回卷，以及仍在等待的受击结果数量。</summary>
    private bool recoiling;
    private int pending;

    /// <summary>已经扫出的藤蔓随本轮动作收回。</summary>
    protected override bool SurvivesSource => struckAt >= 0f;

    /// <summary>锁定地面方向，显示整个作用条带。</summary>
    /// <param name="input">受理时确认的目标坐标与敌对阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        startedAt = Map.getCurWorldTime();
        origin = Source.current_position;
        forward = (input.Target - origin).normalized;
        if (forward == Vector2.zero) forward = Source.flip ? Vector2.right : Vector2.left;
        side = new Vector2(-forward.y, forward.x);
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        drawing = Own(new VineSnapDrawing(Root, origin, forward, side, Reach, Width,
            RecoilDelay, FinishDelay, appearance, AllowedAt));
        drawing.Draw(0f, 0f, -1f, 0f);
        Report("伏藤预警", origin + forward * RootAt, 0f, forward, kind: EffectEventKind.Preparing,
            strength: Width * 2f);
    }

    /// <summary>先预警再抬藤，藤梢甩直时结算一次，随后回卷入地。</summary>
    /// <param name="elapsed">从受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (struckAt < 0f && (order.WorldScope?.IsValid() == false || !AllowedAt(origin + forward * RootAt)))
        {
            Cancel();
            return;
        }

        if (liftedAt < 0f && time >= WarningTime)
        {
            liftedAt = time;
            Report("伏藤抬梢", origin + forward * RootAt, time, forward, kind: EffectEventKind.Released);
        }
        if (liftedAt >= 0f && struckAt < 0f && time - liftedAt >= LashTime)
        {
            struckAt = time;
            Sweep();
        }

        float age = struckAt < 0f ? -1f : time - struckAt;
        if (!recoiling && age >= RecoilDelay)
        {
            recoiling = true;
            Report("伏藤回卷", origin + forward * RootAt, time, forward, kind: EffectEventKind.Recovering);
        }
        if (age >= FinishDelay && pending == 0)
        {
            Report("伏藤收尽", origin + forward * RootAt, time, forward, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        float warning = Mathf.Clamp01(time / WarningTime);
        float lift = liftedAt < 0f ? 0f : Mathf.Clamp01((time - liftedAt) / LashTime);
        drawing.Draw(warning, lift, age, liftedAt < 0f ? 0f : time - liftedAt);
    }

    /// <summary>地面预警和受击都使用这一处地图与任务许可。</summary>
    /// <param name="point">实际地面位置。</param>
    private bool AllowedAt(Vector2 point)
    {
        WorldTile tile = Map.GetTileSimple(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && order.WorldScope?.Allows(Definition, tile) != false;
    }

    /// <summary>在同一拍取敌人脚下位置，只将条带内、贴近地面的敌人交给受击队列。</summary>
    private void Sweep()
    {
        Vector2 tip = origin + forward * Reach;
        Report("伏藤扫击", tip, struckAt, forward, kind: EffectEventKind.Active,
            strength: Width * 2f, height: StrikeTipHeight);
        var damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Wood, damageOrigin: order.RuntimeData.DamageOrigin);
        float middle = (Reach + RootAt) * .5f;
        Vector2 centre = origin + forward * middle;
        foreach (Actor actor in CombatTargeting.EnemiesAround(origin, Reach + Width, enemies).ToArray())
        {
            Vector2 point = actor.current_position;
            Vector2 offset = point - centre;
            float height = actor.position_height;
            if (height > ReachHeight || Mathf.Abs(Vector2.Dot(offset, forward)) > Reach - middle ||
                Mathf.Abs(Vector2.Dot(offset, side)) > Width || !AllowedAt(point)) continue;

            long target = actor.id;
            if (!CombatDamageEffects.QueueContact(damage, target, new Vector3(point.x, point.y, height), 1f, result =>
            {
                pending--;
                if (Map != World.world || result.SettledCount == 0) return;
                float settledAt = (float)(Map.getCurWorldTime() - startedAt);
                if (result.HealthLost > 0)
                {
                    drawing.NoteHit(point, height, settledAt - struckAt);
                    Report("伏藤受伤", point, settledAt, forward, target, result.HealthLost, result.ShieldAbsorbed,
                        EffectEventKind.Damage, height: height);
                    ReportResult(SpellResultKind.Damage, point, forward, target, result.HealthLost, height: height);
                }
                else if (result.ShieldAbsorbed > 0f)
                    Report("伏藤护盾吸收", point, settledAt, forward, target, shield: result.ShieldAbsorbed,
                        kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: height);
            })) continue;

            pending++;
            Report("伏藤接触", point, struckAt, forward, target, kind: EffectEventKind.Contact, height: height);
        }

        if (pending == 0) Report("伏藤落空", tip, struckAt, forward);
    }

    /// <summary>同一世界内的提前结束留一条记录，画层由共用入口回收。</summary>
    protected override void OnCancel()
    {
        if (!Finished && drawing != null && Map == World.world)
            Report("伏藤中止", origin + forward * RootAt, time, forward, kind: EffectEventKind.Interrupted);
    }
}
