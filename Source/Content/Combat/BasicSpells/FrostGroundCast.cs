using System.Collections.Generic;
using System.Linq;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Components;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using PixelFx;
using strings;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>固定一个地面点，霜纹铺开后只结算一次贴地减速。</summary>
/// <param name="order">正式施放提供的落点和任务边界。</param>
/// <param name="appearance">霜枝和冰脊的外观倍率与生长时间。</param>
/// <param name="radiusScale">本阵位的真实作用半径倍率。</param>
/// <param name="targets">选择整阵只减速一次时，共用的受术人物记录。</param>
internal sealed class FrostGroundCast(ActiveAbilityTarget order, SpellAppearance appearance = default,
    float radiusScale = 1f, SpellPatternTargets targets = null) : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new("basic.frost_ground", "Cultiway.BasicSpell.FrostGround", "skill_modifiers/freeze",
        5f, Range, Radius, target => new FrostGroundCast(target))
    {
        Role = BasicSpellRole.Control,
        Pattern = new("#BAE8F0")
        {
            Effect = WarningTime,
            Scale = true,
            Once = true,
            AimAtEnemies = true,
            CanPlace = (_, aim, _) => aim.Object is not Actor actor ||
                IsGrounded(actor, TileAt(World.world, actor.current_position)),
            VisualScale = true,
            VisualGrowth = true,
            Results = [SpellResultKind.Frozen],
            Create = (_, aim, part, look, shared) => new FrostGroundCast(aim, look, part.Slot.Scale, shared),
        },
    };

    /// <summary>点选距离与作用半径，单位为地块。</summary>
    internal const float Range = 9f, Radius = 2.5f;

    /// <summary>本阵位预警、结算和绘制共用的贴地半径。</summary>
    private float EffectRadius => Radius * radiusScale;

    /// <summary>预告和未受战力压制时的减速时长，单位为世界秒。</summary>
    internal const float WarningTime = .34f, SlowTime = 1.2f;

    /// <summary>巨相从开始起棱到长成时取四次画面。</summary>
    private const int GrowthSamples = 4;

    /// <summary>这次施加的移动速度倍率修正。</summary>
    internal const float SpeedChange = -.35f;

    /// <summary>真正获得减速的目标和各自跟随的脚霜。</summary>
    private readonly List<FrostedTarget> frosted = new();

    /// <summary>固定落点、敌我判定和受理时的来源战力。</summary>
    private Vector2 centre;
    private CombatTargeting.CastEnemies enemies;
    private float sourcePower;

    /// <summary>地面霜纹与实际结算时点。负值表示仍在预告。</summary>
    private FrostGroundDrawing ground;
    private float impactAt = -1f;

    /// <summary>长节拍冰原的画层、推进记录与朝向。</summary>
    private FrostGroundIcefield icefield;
    private Vector2 icefieldForward;
    private int nextIcefieldStage = 1, lastFrozenCount;
    private bool icefieldCrest;

    /// <summary>下一个需要记录的巨相画面时点。</summary>
    private int nextGrowthSample;

    /// <summary>结算后让已经施加的脚霜跟随目标到期。</summary>
    protected override bool SurvivesSource => impactAt >= 0f;

    /// <summary>锁定正式入口交来的落点，先画出贴地霜心。</summary>
    /// <param name="input">已受理的实际落点和敌我资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        centre = input.Target;
        enemies = new CombatTargeting.CastEnemies(Source.id, input.Opponents ?? Source.kingdom);
        sourcePower = Source.GetExtend().GetPowerLevel();
        bool longGrowth = FrostGroundIcefield.Uses(appearance);
        int seed = unchecked((int)Id);
        ground = Own(new FrostGroundDrawing(Root, centre, seed, longGrowth ? default : appearance,
            EffectRadius, longGrowth || targets != null));
        if (longGrowth)
        {
            icefieldForward = (centre - (Vector2)Source.current_position).normalized;
            if (icefieldForward == Vector2.zero) icefieldForward = Vector2.right;
            icefield = Own(new FrostGroundIcefield(Map, Root, centre, icefieldForward, seed, appearance, EffectRadius));
            icefield.Draw(-1f, Allows, null);
        }
        ground.Draw(0f, -1f);
        Report("霜地铺霜", centre, 0f, Vector2.zero, kind: EffectEventKind.Preparing, strength: EffectRadius);
    }

    /// <summary>推进预告，结算一次，再按实际状态的时钟回收脚霜。</summary>
    /// <param name="elapsed">受理后经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (icefield != null && (!SourceAlive || order.WorldScope?.IsValid() == false))
        {
            Cancel();
            return;
        }
        if (impactAt < 0f)
        {
            if (order.WorldScope?.IsValid() == false)
            {
                Cancel();
                return;
            }
            if (elapsed >= WarningTime)
            {
                if (!Allows(TileAt(centre)))
                {
                    Cancel();
                    return;
                }
                impactAt = elapsed;
                Settle();
            }
        }

        float after = impactAt < 0f ? -1f : elapsed - impactAt;
        if (ground != null)
        {
            var visible = ground.Draw(Mathf.Clamp01(elapsed / WarningTime), after);
            float firstSample = ground.GrowthTime * .55f;
            if (nextGrowthSample < GrowthSamples && visible.Height > 0f &&
                after >= firstSample && after <= ground.RetreatAt)
            {
                int sample = Mathf.FloorToInt(Mathf.InverseLerp(firstSample, ground.GrowthTime, after) * (GrowthSamples - 1));
                if (sample >= nextGrowthSample)
                {
                    Report("霜地巨相展开", centre, elapsed, Vector2.zero, kind: EffectEventKind.Active,
                        strength: visible.GroundRadius, height: visible.Height);
                    nextGrowthSample = sample + 1;
                }
            }
            if (after >= ground.EndTime) ground = null;
        }

        for (int index = frosted.Count - 1; index >= 0; index--)
        {
            FrostedTarget mark = frosted[index];
            if (mark.Draw(Map)) continue;
            mark.Canvas.Dispose();
            frosted.RemoveAt(index);
        }

        if (icefield != null) AdvanceIcefield(elapsed, after);

        if (ground == null && icefield == null && frosted.Count == 0)
        {
            Report("霜地结束", centre, elapsed, Vector2.zero, kind: EffectEventKind.Completed);
            Complete();
        }
    }

    /// <summary>按实际结冰的节拍记录前缘、最高冰脊和退场后原版仍保留的冻层。</summary>
    private void AdvanceIcefield(float elapsed, float after)
    {
        float height = icefield.Draw(after, Allows,
            ObservesResults ? (point, tileId) => ReportFrozenCell(point, tileId, elapsed) : null);
        if (nextIcefieldStage <= GrowthSamples && after >= nextIcefieldStage * icefield.GrowthTime / GrowthSamples)
        {
            if (icefield.FrozenCount > lastFrozenCount)
            {
                Report("霜地冰原推进", centre, elapsed, icefieldForward, kind: EffectEventKind.WorldResult,
                    strength: icefield.GroundRadius, height: height);
                lastFrozenCount = icefield.FrozenCount;
            }
            nextIcefieldStage = Mathf.FloorToInt(after * GrowthSamples / icefield.GrowthTime) + 1;
        }
        if (!icefieldCrest && after >= icefield.CrestAt && height > 0f)
        {
            icefieldCrest = true;
            Report("霜地冰脊长成", centre, elapsed, icefieldForward, kind: EffectEventKind.Active,
                strength: icefield.FrozenCount, height: height);
        }
        if (after < icefield.EndTime) return;
        int remaining = icefield.CountRemaining();
        Report(remaining > 0 ? "霜地冰原留霜" : "霜地冰原空收", centre, elapsed, icefieldForward,
            kind: EffectEventKind.WorldResult, strength: remaining);
        icefield = null;
    }

    /// <summary>只把成功改变的格心和格号交给接续，候选位置和既有冻土不触发。</summary>
    private void ReportFrozenCell(Vector2 point, int tileId, float elapsed)
    {
        Report("霜地冻格确认", point, elapsed, icefieldForward, tileId, kind: EffectEventKind.WorldResult, strength: 1f);
        ReportResult(SpellResultKind.Frozen, point, icefieldForward, tileId, 1f);
    }

    /// <summary>只采集结算当下在圆内且贴着实地的敌人，沿用共用减速的同类刷新。</summary>
    private void Settle()
    {
        Report("霜地生效", centre, impactAt, Vector2.zero, kind: EffectEventKind.Active, strength: EffectRadius);
        foreach (Actor actor in CombatTargeting.EnemiesAround(centre, EffectRadius, enemies).Where(IsGrounded).ToArray())
        {
            if (targets?.CanAffect(actor.id) == false) continue;
            Vector2 point = actor.current_position;
            Entity status = CombatStatusEffects.ApplyContactStatus(actor, StatusEffects.Slow, SlowTime,
                Source, sourcePower, ConstructionStatusApplication.Refresh,
                new BaseStats { [S.multiplier_speed] = SpeedChange });
            if (status.IsNull || status.Tags.Has<TagRecycle>()) continue;

            targets?.Mark(actor.id);
            frosted.Add(new FrostedTarget(actor.id, Source.id, status, FrostGroundDrawing.CreateFoot(Root)));
            Report("霜地减速", point, impactAt, Vector2.zero, actor.id, kind: EffectEventKind.WorldResult,
                strength: status.GetComponent<AliveTimeLimit>().value);
        }
    }

    /// <summary>确认脚下是允许作用的实地，并排除飞行、悬浮、游泳和被抛起的人物。</summary>
    /// <param name="actor">当前范围内的敌人。</param>
    private bool IsGrounded(Actor actor)
    {
        WorldTile tile = TileAt(actor.current_position);
        return IsGrounded(actor, tile) && Allows(tile);
    }

    /// <summary>只有真正贴地的生物可作为寻脚阵位，命中时沿用同一条件。</summary>
    internal static bool IsGrounded(Actor actor, WorldTile tile) =>
        tile?.Type.ground == true && !actor.isInAir() && !actor.under_forces &&
        actor.position_height <= .0001f && !actor.isAffectedByLiquid();

    /// <summary>以地图坐标取得实际脚下或落点的原版地块。</summary>
    /// <param name="point">世界平面坐标。</param>
    private WorldTile TileAt(Vector2 point) => TileAt(Map, point);

    /// <summary>规划和出手使用同一格换算。</summary>
    private static WorldTile TileAt(MapBox map, Vector2 point) =>
        map.GetTileSimple(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>查询本次施放是否允许作用到该地块。</summary>
    /// <param name="tile">要检查的落点或人物脚下地块。</param>
    private bool Allows(WorldTile tile) => tile != null && order.WorldScope?.Allows(Definition, tile) != false;

    /// <summary>离开当前世界或提前取消时回收仍在跟随的脚霜。</summary>
    protected override void OnCancel()
    {
        foreach (FrostedTarget mark in frosted) mark.Canvas.Dispose();
        frosted.Clear();
    }

    /// <summary>让脚霜只跟随这一次真实的减速，驱散或被其他施加接管时立即退出。</summary>
    /// <param name="actorId">获得状态的人物编号。</param>
    /// <param name="sourceId">这次施加的来源编号。</param>
    /// <param name="status">正式入口返回的共享状态。</param>
    /// <param name="canvas">跟着目标走的脚霜画层。</param>
    internal sealed class FrostedTarget(long actorId, long sourceId, Entity status, PixelWorldCanvas canvas)
    {
        /// <summary>本次实际使用的画层。</summary>
        internal PixelWorldCanvas Canvas => canvas;

        /// <summary>上一帧从状态读到的时间，用于识别同一来源再次刷新。</summary>
        private float previousAge;

        /// <summary>在状态仍有效时，将脚霜绘到人物当前脚下。</summary>
        /// <param name="map">本次施放所属的世界。</param>
        internal bool Draw(MapBox map)
        {
            Actor actor = map.units.get(actorId);
            if (actor?.data == null || !actor.isAlive() ||
                !CombatStatusEffects.TryGetActiveStatus(actor, StatusEffects.Slow, out Entity active) ||
                active != status || active.GetComponent<StatusComponent>().SourceActorId != sourceId)
                return false;

            float age = active.GetComponent<AliveTimer>().value;
            if (age < previousAge) return false;
            previousAge = age;
            FrostGroundDrawing.DrawFoot(canvas, SpatialActorPose.Foot(actor), age,
                active.GetComponent<AliveTimeLimit>().value);
            return true;
        }
    }
}
