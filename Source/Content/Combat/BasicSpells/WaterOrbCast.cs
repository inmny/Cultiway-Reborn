using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把水团抛向锁定的地面点，触地时只结算一次水伤。</summary>
/// <param name="order">正式受理时带入的作用倍率和地块许可。</param>
/// <param name="appearance">水团与落点水冠的外观。</param>
/// <param name="radiusScale">本阵位的实际溅水半径倍率。</param>
/// <param name="targets">整阵对同一敌人至多结算一次时的共用记录。</param>
/// <param name="waveDirection">沿阵位轮廓向前压浪的朝向。</param>
internal sealed partial class WaterOrbCast(ActiveAbilityTarget order, SpellAppearance appearance = default,
    float radiusScale = 1f, SpellPatternTargets targets = null, Vector2 waveDirection = default) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.WaterOrb", "element_root/water",
        5f, Range, Radius, target => new WaterOrbCast(target))
    {
        Pattern = new("#98e5eb")
        {
            Release = GatherTime,
            Effect = GatherTime + FlightTime,
            Scale = true,
            Power = true,
            Once = true,
            AimAtEnemies = true,
            VisualScale = true,
            VisualGrowth = true,
            GroundContact = true,
            Results = [SpellResultKind.GroundContact, SpellResultKind.Damage, SpellResultKind.WaterReached],
            Create = (_, aim, part, look, shared) => new WaterOrbCast(aim, look, part.Slot.Scale, shared, part.Normal),
        },
    };

    /// <summary>登记和地块许可共用的编号。</summary>
    private const string AbilityId = "basic.water_orb";

    /// <summary>最大瞄准距离与落地伤害半径，单位为地块。</summary>
    internal const float Range = 8f, Radius = 1.65f;

    /// <summary>预警、溅水画面与伤害共用的触地半径。</summary>
    private float EffectRadius => Radius * radiusScale;

    /// <summary>聚水、飞行和水花散去各自需要的世界秒数。</summary>
    internal const float GatherTime = .16f, FlightTime = .50f, SplashTime = .44f;

    /// <summary>挡面上的碎水比贴地水花更快散尽。</summary>
    internal const float BlockedTail = .16f;

    /// <summary>起手离脚高度、抛物线额外抬升量和溅水可触及的脚点高度。</summary>
    internal const float ThrowHeight = .78f, GroundReach = .28f;

    /// <summary>抛物线额外抬升量。</summary>
    private const float ArcLift = 3f;

    /// <summary>送入正常抗性与护盾结算的水伤。</summary>
    internal const float Damage = 20f;

    /// <summary>锁定的落点、脚下投影起点以及本次出手方向。</summary>
    private Vector2 landing, origin, direction;

    /// <summary>聚水与出手时的离地高度。</summary>
    private float launchHeight;

    /// <summary>已过的世界时间，以及实际出手和触地时间。负值表示尚未发生。</summary>
    private float time, releasedAt = -1f, landedAt = -1f;

    /// <summary>飞行已经核对到的位置，以及挡下水团的实际点和时刻。</summary>
    private Vector3 flightTip, blockedPoint;
    private float blockedAt = -1f;

    /// <summary>中断后忽略迟来的结算回报。</summary>
    private bool interrupted;

    /// <summary>每发水弹只记录一次实际展开的水冠。</summary>
    private bool crownReported;

    /// <summary>本次施放共用的地面和空中画层。</summary>
    private WaterOrbDrawing drawing;

    /// <summary>筛选触地瞬间的敌人。</summary>
    private CombatTargeting.CastEnemies enemies;
    private Kingdom kingdom;
    private long sourceId;

    /// <summary>只保留出手时的来源身份和作用量，在触地前不提交伤害。</summary>
    private GetHitEvent damage;

    /// <summary>离手的水团沿已经确定的轨迹落下。</summary>
    protected override bool SurvivesSource => releasedAt >= 0f;

    /// <summary>把受理的点固定在地面，同时在施术者身前聚水。</summary>
    /// <param name="input">正式入口交付的落点和敌我约束。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        landing = input.Target;
        sourceId = Source.id;
        kingdom = input.Opponents ?? Source.kingdom;
        enemies = new CombatTargeting.CastEnemies(sourceId, kingdom, order.Object?.getID() ?? 0L);
        AimFromSource();
        drawing = Own(new WaterOrbDrawing(Root, landing, unchecked((int)Id), Allows, EffectRadius, appearance,
            waveDirection));
        drawing.Airborne(origin, launchHeight, direction, 0f, 0f);
        Report("水弹锁点", landing, 0f, direction, kind: EffectEventKind.Preparing, strength: EffectRadius);
    }

    /// <summary>聚水时跟随施术者，离手后推进真实抛物线，触地后仅播放水花。</summary>
    /// <param name="elapsed">从正式受理算起的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (elapsed <= time) return;
        float previous = time;
        time = elapsed;
        if (blockedAt >= 0f)
        {
            float age = elapsed - blockedAt;
            if (age >= BlockedTail) Cancel();
            else drawing.Blocked(blockedPoint, direction, age / BlockedTail);
            return;
        }

        if (landedAt >= 0f)
        {
            float age = time - landedAt;
            if (age >= SplashTime * drawing.SplashDurationScale)
            {
                Report("水弹散尽", landing, time, direction, kind: EffectEventKind.Completed);
                Complete();
            }
            else
            {
                float height = drawing.Landed(age, direction, time);
                if (!crownReported && age >= .10f && height > 0f)
                {
                    crownReported = true;
                    Report("水弹巨相水冠", landing, time, direction, kind: EffectEventKind.Active,
                        strength: EffectRadius, height: height);
                }
            }
            return;
        }

        if (order.WorldScope?.IsValid() == false)
        {
            Cancel();
            return;
        }

        if (releasedAt < 0f)
        {
            AimFromSource();
            if (!Allows(landing))
            {
                Cancel();
                return;
            }
            if (time < GatherTime)
            {
                drawing.Airborne(origin, launchHeight, direction, time / GatherTime, 0f, time);
                return;
            }

            releasedAt = time;
            flightTip = TipAt(0f);
            damage = CombatDamageEffects.PrepareDamage(Source, Damage * order.RuntimeData.ResolveEffectScale(),
                ElementComposition.Static.Water, damageOrigin: order.RuntimeData.DamageOrigin);
            Report("水弹离手", origin, releasedAt, direction, kind: EffectEventKind.Released, height: launchHeight);
        }

        float flight = Mathf.Clamp01((time - releasedAt) / FlightTime);
        if (SweepFlight(Mathf.Clamp01((previous - releasedAt) / FlightTime), flight)) return;
        if (flight >= 1f)
        {
            landedAt = time;
            Land();
            drawing.Landed(0f, direction, time);
            return;
        }

        drawing.Airborne(flightTip, flightTip.z, direction, 1f, flight, time);
    }

    /// <summary>离手前以原版人物脚下为准，近距离施放也不会越过锁定点才起飞。</summary>
    private void AimFromSource()
    {
        Vector2 feet = Source.current_position;
        Vector2 offset = landing - feet;
        direction = offset.sqrMagnitude > .0001f ? offset.normalized :
            Source.flip ? Vector2.right : Vector2.left;
        origin = LaunchFoot(feet, landing);
        launchHeight = Mathf.Max(0f, Source.position_height) + ThrowHeight;
    }

    /// <summary>按落点在脚边求出水团的出手投影。</summary>
    /// <param name="feet">人物脚下的地面位置。</param>
    /// <param name="aim">锁定的地面点。</param>
    internal static Vector2 LaunchFoot(Vector2 feet, Vector2 aim) =>
        feet + Vector2.ClampMagnitude(aim - feet, .30f);

    /// <summary>确认作用点仍是本世界和本次受理允许的地块。</summary>
    /// <param name="point">锁定点或人物脚下的地图坐标。</param>
    private bool Allows(Vector2 point)
    {
        WorldTile tile = TileAt(point);
        return tile != null && order.WorldScope?.Allows(AbilityId, tile) != false;
    }

    /// <summary>取得地图坐标正下方的地格。</summary>
    /// <param name="point">要查询的地图坐标。</param>
    private WorldTile TileAt(Vector2 point) =>
        Map.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>只在触地的一拍采集圆内敌人，每个贴地人物提交一次水伤。</summary>
    private void Land()
    {
        Report("水弹触地", landing, landedAt, direction, kind: EffectEventKind.Active, strength: EffectRadius);
        bool contacted = false;
        foreach (Actor target in CombatTargeting.EnemiesAround(landing, EffectRadius, enemies).Distinct().ToArray())
        {
            float height = target.position_height;
            Vector2 point = target.current_position;
            if (height > GroundReach || target.isInAir() || !Allows(point)) continue;

            long id = target.id;
            if (targets?.CanAffect(id) == false) continue;
            Vector2 outward = (point - landing).normalized;
            if (!CombatDamageEffects.QueueContact(damage, id, new Vector3(point.x, point.y, height), 1f, result =>
            {
                if (interrupted || Map != World.world || result.SettledCount == 0) return;
                if (result.HealthLost > 0)
                {
                    Report("水弹受伤", point, landedAt, outward, id, result.HealthLost, result.ShieldAbsorbed,
                        EffectEventKind.Damage, height: height);
                    ReportResult(SpellResultKind.Damage, point, outward, id, result.HealthLost, height: height);
                }
                else if (result.ShieldAbsorbed > 0f)
                    Report("水弹护盾吸收", point, landedAt, outward, id, shield: result.ShieldAbsorbed,
                        kind: EffectEventKind.Clash, strength: result.ShieldAbsorbed, height: height);
            })) continue;

            targets?.Mark(id);
            contacted = true;
            Report("水弹触敌", point, landedAt, outward, id, kind: EffectEventKind.Contact, height: height);
        }

        if (!contacted)
            Report("水弹落空", landing, landedAt, direction);
        ReportResult(SpellResultKind.GroundContact, landing, direction);
        if (ReachesShallowWater(TileAt(landing)))
        {
            Report("水弹触水", landing, landedAt, direction, kind: EffectEventKind.WorldResult);
            ReportResult(SpellResultKind.WaterReached, landing, direction);
        }
    }

    /// <summary>水弹只把未冻结的浅水认作触水。</summary>
    /// <param name="tile">水团落下的地块。</param>
    internal static bool ReachesShallowWater(WorldTile tile) =>
        tile is { Type: { liquid: true } } && !tile.isTemporaryFrozen() &&
        (tile.main_type == TileLibrary.shallow_waters || tile.main_type == TileLibrary.pit_shallow_waters);

    /// <summary>中断时记录最后的地面投影，共用入口负责销毁画层。</summary>
    protected override void OnCancel()
    {
        if (Finished) return;
        interrupted = true;
        if (Map != World.world || blockedAt >= 0f) return;
        Vector3 point = landedAt >= 0f ? (Vector3)landing :
            releasedAt >= 0f ? flightTip : new Vector3(origin.x, origin.y, launchHeight);
        Report("水弹中止", point, time, direction, kind: EffectEventKind.Interrupted, height: point.z);
    }
}
