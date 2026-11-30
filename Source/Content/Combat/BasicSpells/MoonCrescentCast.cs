using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在近处地面压出一道固定的暗月弯，只在合亮时伤到弯带内的敌人脚边。</summary>
/// <param name="order">正式点选、伤害倍率和世界许可。</param>
/// <param name="scale">实际弯带尺寸。</param>
/// <param name="appearance">空中弯面的尺寸和增长时间。</param>
internal sealed class MoonCrescentCast(ActiveAbilityTarget order, float scale = 1f, SpellAppearance appearance = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.MoonCrescent", "element_root/neg",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanPlace(caster, target),
        Pattern = new("#c1b5e9")
        {
            Release = PulseAt, Effect = PulseAt, Power = true,
            Scale = true, VisualScale = true, VisualGrowth = true, AimAtEnemies = true,
            Create = (_, aim, part, look, _) => new MoonCrescentCast(aim, part.Slot.Scale, look),
            Results = [SpellResultKind.Damage, SpellResultKind.GroundContact]
        },
    };

    /// <summary>基础法术登记使用的编号。</summary>
    internal const string AbilityId = "basic.moon_crescent";

    /// <summary>施放消耗、最远点选距离、从受理到合亮的世界秒数。</summary>
    internal const float Cost = 6f, Range = 4f, PulseAt = .30f;

    /// <summary>弯面够到的脚点高度和交给普通结算的单次阴伤。</summary>
    internal const float GroundReach = .20f, BaseDamage = 18f;

    /// <summary>固定的出手脚点、弯带与它对应的画层。</summary>
    private Vector2 origin;
    private MoonCrescentShape shape;
    private MoonCrescentDrawing drawing;
    private MoonCrescentGrandDrawing grandDrawing;

    /// <summary>敌我判断使用的本次阵营和来源。</summary>
    private Kingdom kingdom;
    private CombatTargeting.CastEnemies enemies;

    /// <summary>实际施放时钟与合亮时点，负值表示还没合亮。</summary>
    private float time, litAt = -1f;

    /// <summary>待回的标准受击结果，以及本次画面是否已经退出。</summary>
    private int pending;
    private bool stopped;

    /// <summary>合亮后余形可以自行退尽。</summary>
    protected override bool SurvivesSource => litAt >= 0f;

    /// <summary>支付前检查点选处是否是近处可到达的实地。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="target">正式地面点选及许可。</param>
    internal static bool CanPlace(Actor source, in ActiveAbilityTarget target) =>
        CanPlaceAt(source, target.Position, target.AttackKingdom, target);

    /// <summary>正式登记使用的工厂，在实际受理位置通过同一项检查后创建施放。</summary>
    /// <param name="input">实际施术者与世界点选。</param>
    /// <param name="target">正式地面点选及许可。</param>
    internal static MoonCrescentCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        CanPlaceAt(input.Source, input.Target, input.Opponents ?? target.AttackKingdom, target)
            ? new MoonCrescentCast(target) : null;

    /// <summary>检查点选距离、实地、任务许可及施术者到落点的通路。</summary>
    /// <param name="source">实际施术者。</param>
    /// <param name="point">准备定为圆心的位置。</param>
    /// <param name="attackKingdom">本次攻击使用的阵营。</param>
    /// <param name="target">正式点选及许可。</param>
    private static bool CanPlaceAt(Actor source, Vector2 point, Kingdom attackKingdom, in ActiveAbilityTarget target)
    {
        MapBox map = World.world;
        return map != null && source?.data != null && source.isAlive() && target.Object == null &&
            (point - source.current_position).sqrMagnitude <= Range * Range &&
            target.WorldScope?.IsValid() != false && IsLand(TileAt(map, point), target) &&
            ClearPath(map, source.current_position, point, attackKingdom ?? source.kingdom, source.id, target);
    }

    /// <summary>锁定圆心和朝向，画出两端开始压亮的贴地暗弯。</summary>
    /// <param name="input">实际点选与敌我阵营。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        origin = Source.current_position;
        Vector2 direction = (input.Target - origin).normalized;
        if (direction == Vector2.zero) direction = Source.flip ? Vector2.right : Vector2.left;
        shape = new MoonCrescentShape(input.Target, direction, scale);
        kingdom = input.Opponents ?? order.AttackKingdom ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(Source.id, kingdom);
        if (scale == 1f && appearance.Target <= 1f)
            drawing = Own(new MoonCrescentDrawing(Root, shape));
        else
            grandDrawing = Own(new MoonCrescentGrandDrawing(Root, shape, appearance, IsExposed));
        RefreshDrawing();
        Draw(0f, -1f);
        Report("伏月压弯", shape.Centre, 0f, shape.Forward, kind: EffectEventKind.Preparing);
    }

    /// <summary>先收拢弯面，两端合亮时结算一次，随后只收回画层并等待受击回执。</summary>
    /// <param name="elapsed">本次施放经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        time = elapsed;
        if (litAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false || !IsLand(TileAt(Map, shape.Centre), order))
            {
                Cancel();
                return;
            }

            RefreshDrawing();
            if (time >= PulseAt)
            {
                if (!ClearPath(Map, origin, shape.Centre, kingdom, Source.id, order))
                {
                    Cancel();
                    return;
                }

                litAt = time;
                Report("伏月合亮", shape.Centre, litAt, shape.Forward, kind: EffectEventKind.Released);
                ReportSpineContact();
                Strike();
            }
        }

        float age = litAt < 0f ? -1f : time - litAt;
        float fadeFor = grandDrawing == null ? MoonCrescentDrawing.FadeFor : MoonCrescentGrandDrawing.FadeFor;
        if (age >= fadeFor && pending == 0)
        {
            Report("伏月收尽", shape.Centre, time, shape.Forward, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        Draw(Mathf.Clamp01(time / PulseAt), age);
    }

    /// <summary>准备期间重新检查地面的遮挡。</summary>
    private void RefreshDrawing()
    {
        drawing?.Refresh(IsExposed);
        grandDrawing?.Refresh();
    }

    /// <summary>按当前收拢和退场时刻描画实际弯带。</summary>
    /// <param name="gather">从弯尖收向中央的进度。</param>
    /// <param name="age">合亮后的秒数，负值为起势。</param>
    private void Draw(float gather, float age)
    {
        drawing?.Draw(gather, age);
        grandDrawing?.Draw(gather, age);
    }

    /// <summary>弯脊中点确实压到未被挡住的实地，才从同一点交出接续。</summary>
    private void ReportSpineContact()
    {
        Vector2 spine = shape.Edge(0f, 0f);
        if (!IsExposed(spine)) return;

        ReportResult(SpellResultKind.GroundContact, spine, shape.Forward, TileAt(Map, spine).tile_id);
        Report("伏月弯脊着地", spine, litAt, shape.Forward, kind: EffectEventKind.Contact);
    }

    /// <summary>取合亮这一拍的脚点，将每名实际接触的敌人送入普通受击队列。</summary>
    private void Strike()
    {
        GetHitEvent damage = CombatDamageEffects.PrepareDamage(Source, BaseDamage * order.RuntimeData.ResolveEffectScale(),
            ElementComposition.Static.Neg, damageOrigin: order.RuntimeData.DamageOrigin);
        foreach (Actor actor in CombatTargeting.EnemiesAround(shape.Centre, MoonCrescentShape.Reach * scale, enemies).ToArray())
        {
            Vector3 foot = SpatialActorPose.Foot(actor);
            if (foot.z > GroundReach || actor.isInAir() ||
                !shape.TrySample(foot, out _, out _) || !IsExposed(foot)) continue;

            long target = actor.id;
            if (!CombatDamageEffects.QueueContact(damage, target, foot, 1f, result =>
                {
                    pending--;
                    if (stopped || Map != World.world || result.SettledCount == 0) return;
                    if (result.HealthLost > 0)
                    {
                        grandDrawing?.MarkHit(foot);
                        ReportResult(SpellResultKind.Damage, foot, shape.Forward, target, result.HealthLost, height: foot.z);
                        Report("伏月受伤", foot, litAt, shape.Forward, target, result.HealthLost, result.ShieldAbsorbed,
                            EffectEventKind.Damage, height: foot.z);
                    }
                    else if (result.ShieldAbsorbed > 0f)
                        Report("伏月护盾吸收", foot, litAt, shape.Forward, target, shield: result.ShieldAbsorbed,
                            kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: foot.z);
                })) continue;

            pending++;
            Report("伏月触敌", foot, litAt, shape.Forward, target, kind: EffectEventKind.Contact, height: foot.z);
        }
    }

    /// <summary>从点选处向外检查通路。脚点和贴地像素都按同一条通路截在墙前。</summary>
    /// <param name="point">弯带内的像素或实地脚点。</param>
    private bool IsExposed(Vector2 point) =>
        IsLand(TileAt(Map, point), order) && ClearPath(Map, shape.Centre, point, kingdom, Source.id, order);

    /// <summary>沿用共用扫掠检查原版实心地块，再检查同一条线上的敌方屏障。</summary>
    /// <param name="map">本次施放所在的世界。</param>
    /// <param name="from">通路起点。</param>
    /// <param name="to">通路终点。</param>
    /// <param name="kingdom">本次攻击的阵营。</param>
    /// <param name="source">施术者编号。</param>
    /// <param name="target">本次施放的任务边界。</param>
    internal static bool ClearPath(MapBox map, Vector2 from, Vector2 to, Kingdom kingdom, long source,
        in ActiveAbilityTarget target)
    {
        int left = Mathf.CeilToInt(Mathf.Min(from.x, to.x)) - 1, right = Mathf.FloorToInt(Mathf.Max(from.x, to.x));
        int bottom = Mathf.CeilToInt(Mathf.Min(from.y, to.y)) - 1, top = Mathf.FloorToInt(Mathf.Max(from.y, to.y));
        var start = new AbilityCapsule(0, from, from, 0f, null);
        var end = new AbilityCapsule(0, to, to, 0f, null);
        for (int row = bottom; row <= top; row++)
        for (int column = left; column <= right; column++)
        {
            if (Passes(map.GetTile(column, row), target)) continue;
            Vector3 centre = new(column + .5f, row + .5f, 0f);
            var wall = new AbilityCapsule(0, centre, centre, 0f, null, halfExtents: Vector3.one * .5f);
            if (AbilityPairSweep.Find(start, end, wall, wall, out _, out _, out _)) return false;
        }

        return !ConstructedAbilityService.TryClipSweepRay(from, to, kingdom, source, out _);
    }

    /// <summary>原版墙、山和任务禁止的地块会截断弯带外展。</summary>
    /// <param name="tile">通路经过的地图格。</param>
    /// <param name="target">本次施放的任务边界。</param>
    private static bool Passes(WorldTile tile, in ActiveAbilityTarget target) =>
        tile?.Type is { block: false, wall: false, mountains: false } &&
        tile.top_type is not ({ wall: true } or { block: true }) &&
        target.WorldScope?.Allows(AbilityId, tile) != false;

    /// <summary>弯带只能压在实际地面上。</summary>
    /// <param name="tile">准备承接弯带的地图格。</param>
    /// <param name="target">本次施放的任务边界。</param>
    internal static bool IsLand(WorldTile tile, in ActiveAbilityTarget target) =>
        Passes(tile, target) && tile.Type is { ground: true, liquid: false, lava: false };

    /// <summary>在原版地图上找到准确坐标所落的格子。</summary>
    /// <param name="map">本次施放所在的世界。</param>
    /// <param name="point">待查的地面坐标。</param>
    internal static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>退出后停止记录旧回执，画层由共用施放入口回收。</summary>
    protected override void OnCancel()
    {
        stopped = true;
        if (!Finished && (drawing != null || grandDrawing != null) && Map == World.world)
            Report("伏月中止", shape.Centre, time, shape.Forward, kind: EffectEventKind.Interrupted);
    }
}
