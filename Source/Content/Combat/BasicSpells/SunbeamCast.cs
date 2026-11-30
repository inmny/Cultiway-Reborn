using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>先划出狭长的作用区，再沿同一方向闪通一次，对当拍在光束中的敌人结算阳伤。</summary>
/// <param name="order">正式受理的目标、作用倍率与任务边界。</param>
/// <param name="bandSpread">束光展开的倍率，越宽就越早收在近处。</param>
/// <param name="appearance">巨相的体量与成长时间。</param>
internal sealed class SunbeamCast(ActiveAbilityTarget order, float bandSpread = 1f,
    SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.sunbeam", "Cultiway.BasicSpell.Sunbeam", "element_root/pos",
        6f, Range, 0f, target => new SunbeamCast(target))
    {
        Pattern = new("#ffe0a0")
        {
            Effect = WarningTime,
            Power = true,
            Sequential = true,
            Scale = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Damage],
            Create = (_, aim, part, look, _) => new SunbeamCast(aim, part.Slot.Scale, look),
        },
    };

    /// <summary>从施术者起算的瞄准距离和光束终点，单位为地块。</summary>
    internal const float Range = 9f;

    /// <summary>从脚下到条带起点的距离，以及条带的半宽，单位为地块。</summary>
    internal const float StartAt = .45f, HalfWidth = .5f;

    /// <summary>宽照适合近身横列，普通曦光仍沿原来的窄长条带照射。</summary>
    private float BandReach => Reach(bandSpread);

    internal static float Reach(float widthScale) => Range / Mathf.Lerp(1f, 1.5f, widthScale - 1f);

    /// <summary>实际条带半宽，预告和照射都遵守此边界。</summary>
    private float BandHalfWidth => HalfWidth * bandSpread;

    /// <summary>预告、束光和回正所用的世界秒数。后两项从实际闪通起算。</summary>
    internal const float WarningTime = .24f, BeamTime = .14f;
    private const float FinishAfter = .24f;

    /// <summary>巨相只延长余光，闪通仍在原拍结算。</summary>
    private float VisibleAfter => appearance.Target > 1f ? SunbeamDrawing.GrandAfter : BeamTime;

    /// <summary>交给标准减伤和护盾处理的纯阳伤害。</summary>
    internal const float BaseDamage = 23f;

    /// <summary>脚下的条带起算点、锁定的出手方向和它的横向轴。</summary>
    private Vector2 origin, forward, side;

    /// <summary>实际照射高度、当前经过秒数和闪通时点。时点为负表示还在预告。</summary>
    private float height, time, firedAt = -1f;

    /// <summary>受理时的世界时间，用于记录延后返回的受击结果。</summary>
    private double startedAt;

    /// <summary>本次施放沿用的敌我判定。</summary>
    private CombatTargeting.CastEnemies enemies;

    /// <summary>仍在等待的受击结果，以及本次动作是否已经退出。</summary>
    private int pending;
    private bool stopped;
    private SunbeamDrawing drawing;
    private readonly List<Vector2> contacts = new();

    /// <summary>脚前条带的近端与远端，供预告和事件记录共用。</summary>
    private Vector2 BandStart => origin + forward * StartAt;
    private Vector2 BandEnd => origin + forward * BandReach;

    /// <summary>预告随人物退出；已经亮起的余光继续淡尽。</summary>
    protected override bool SurvivesSource => firedAt >= 0f;

    /// <summary>锁定朝向，用实际站位画出光束将要照过的地带。</summary>
    /// <param name="input">正式入口交来的瞄准点与目标阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        startedAt = Map.getCurWorldTime();
        UpdateAnchor();
        forward = (input.Target - origin).normalized;
        if (forward == Vector2.zero) forward = Source.flip ? Vector2.right : Vector2.left;
        side = new Vector2(-forward.y, forward.x);
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom,
            order.Object?.getID() ?? 0L);
        drawing = Own(new SunbeamDrawing(Root, appearance, unchecked((int)Id), AllowedAt));
        DrawBeam(0f, -1f);
        Report("曦光预告", BandStart, 0f, forward, kind: EffectEventKind.Preparing, strength: BandHalfWidth * 2f);
    }

    /// <summary>先跟随人物的实际站位，预告结束时只结算一拍，随后收光并交回画层。</summary>
    /// <param name="elapsed">从本次受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        float previousAge = firedAt < 0f ? -1f : time - firedAt;
        time = elapsed;
        if (firedAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Cancel();
                return;
            }

            UpdateAnchor();
            if (time >= WarningTime)
            {
                firedAt = time;
                Flash();
            }
        }

        float age = firedAt < 0f ? -1f : time - firedAt;
        if (previousAge < VisibleAfter && age >= VisibleAfter)
            Report("曦光收光", BandEnd, time, forward, kind: EffectEventKind.Recovering, height: height);
        if (age >= Mathf.Max(FinishAfter, VisibleAfter) && pending == 0)
        {
            Report("曦光收尽", BandEnd, time, forward, kind: EffectEventKind.Completed, height: height);
            Complete();
            return;
        }

        if (previousAge < VisibleAfter) DrawBeam(Mathf.Clamp01(time / WarningTime), age);
    }

    /// <summary>光束从人物身前发出，离地高度随施术者站位与体型取值。</summary>
    private void UpdateAnchor()
    {
        origin = Source.current_position;
        height = AnchorHeight(Source);
    }

    internal static float AnchorHeight(Actor actor) =>
        actor.position_height + Mathf.Clamp(SpatialActorPose.Height(actor) * .55f, .24f, .82f);

    private void DrawBeam(float warning, float age) =>
        drawing.Draw(new Vector3(origin.x, origin.y, height), forward, bandSpread, warning, age, contacts);

    protected override bool Paint(Actor actor, SpriteRenderer renderer) =>
        actor == Source && SourceAlive && SunbeamDrawing.PaintPose(actor, renderer, forward, time,
            firedAt < 0f ? -1f : time - firedAt);

    /// <summary>判断该点是否仍在当前地图和实际任务允许的区域。</summary>
    /// <param name="point">要绘制或命中的地面位置。</param>
    private bool AllowedAt(Vector2 point)
    {
        WorldTile tile = Map.GetTileSimple(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return tile != null && order.WorldScope?.Allows(Definition, tile) != false;
    }

    /// <summary>预告、束光和实际选敌共用条带的地面边界。</summary>
    /// <param name="along">从施术者脚下沿照射方向的距离。</param>
    /// <param name="across">离光束中心线的绝对横向距离。</param>
    private bool InsideBand(float along, float across) =>
        along >= StartAt && along <= BandReach && across <= BandHalfWidth;

    /// <summary>取闪通当拍的敌人位置，每个在条带内且身体触及照射高度的敌人只入队一次。</summary>
    private void Flash()
    {
        Report("曦光闪通", BandEnd, firedAt, forward, kind: EffectEventKind.Active, strength: BandHalfWidth * 2f, height: height);
        var damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            new ElementComposition(pos: 1f), damageOrigin: order.RuntimeData.DamageOrigin);
        foreach (Actor actor in CombatTargeting.EnemiesAround(origin, BandReach + BandHalfWidth, enemies).Distinct().ToArray())
        {
            Vector2 point = actor.current_position;
            Vector2 offset = point - origin;
            float along = Vector2.Dot(offset, forward), across = Mathf.Abs(Vector2.Dot(offset, side));
            if (!InsideBand(along, across) ||
                height < actor.position_height || height > actor.position_height + SpatialActorPose.Height(actor) ||
                !AllowedAt(point)) continue;

            long target = actor.id;
            if (!CombatDamageEffects.QueueContact(damage, target, new Vector3(point.x, point.y, height), 1f, result =>
            {
                pending--;
                if (stopped || Map != World.world || result.SettledCount == 0) return;
                float settledAt = (float)(Map.getCurWorldTime() - startedAt);
                if (result.HealthLost > 0)
                {
                    Report("曦光受伤", point, settledAt, forward, target, result.HealthLost, result.ShieldAbsorbed,
                        EffectEventKind.Damage, height: height);
                    ReportResult(SpellResultKind.Damage, point, forward, target, result.HealthLost, height: height);
                }
                else if (result.ShieldAbsorbed > 0f)
                    Report("曦光护盾吸收", point, settledAt, forward, target, shield: result.ShieldAbsorbed,
                        kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: height);
            })) continue;

            pending++;
            contacts.Add(point);
            Report("曦光接触", point, firedAt, forward, target, kind: EffectEventKind.Contact, height: height);
        }

        if (pending == 0) Report("曦光落空", BandEnd, firedAt, forward, height: height);
    }

    /// <summary>停止记录已退出施放的回执，同一世界内的中途退出留一条记录。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && drawing != null && Map == World.world)
            Report("曦光中止", BandStart, time, forward, kind: EffectEventKind.Interrupted);
    }
}
