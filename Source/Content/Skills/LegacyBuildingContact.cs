using System;
using System.Collections.Generic;
using Cultiway.Content.KnightCombat;
using Cultiway.Core.Skills;
using Cultiway.Core.Skills.Blueprints;
using Cultiway.Core.Skills.Components;
using Cultiway.Core.Skills.Impacts;
using Cultiway.Core.Skills.Settings;
using Cultiway.Core.Skills.Utils;
using Cultiway.Core.Performance;
using Cultiway.Core.Visuals;
using Cultiway.Utils.Extension;
using UnityEngine;

namespace Cultiway.Content.Skills;

/// <summary>原攻击发出时确定的建筑关系、伤害和目标。</summary>
internal sealed class LegacyBuildingContact
{
    private readonly ColliderConfig collider;
    /// <summary>本次明确指定的建筑，普通地点为零。</summary>
    internal readonly long SelectedBuilding;

    /// <summary>范围攻击由已确认的爆发统一处理伤害。</summary>
    internal readonly bool Area;
    /// <summary>该攻击原先会对普通接触对象造成基础伤害。</summary>
    internal readonly bool DealsBaseDamage;
    /// <summary>有高度限制的原轨迹，按同一目标的高度保留允许接触的末段。</summary>
    internal readonly float HeightAllowance;
    /// <summary>链雷首跳在指定地点寻找对象时使用原检测半径；零代表普通接触。</summary>
    internal readonly float ChainStartRadius;
    /// <summary>原攻击实际使用的命中声音。</summary>
    internal readonly string ImpactSound;
    /// <summary>点名建筑使用真实手持兵器接触和原版兵器结算。</summary>
    internal readonly bool BodyWeapon;
    internal bool SweepsBuildings => !collider.ExplicitTargetOnly;

    private LegacyBuildingContact(ColliderConfig collider, long selectedBuilding, bool area, bool dealsBaseDamage,
        float heightAllowance, float chainStartRadius, string impactSound, bool bodyWeapon = false)
    {
        this.collider = collider;
        SelectedBuilding = selectedBuilding;
        Area = area;
        DealsBaseDamage = dealsBaseDamage;
        HeightAllowance = heightAllowance;
        ChainStartRadius = chainStartRadius;
        ImpactSound = impactSound;
        BodyWeapon = bodyWeapon;
    }

    /// <summary>近身战技允许点名建筑，明确扫掠时才查找沿途敌方建筑。</summary>
    /// <param name="building">原入口已经核对的建筑，人物施放时为空。</param>
    /// <param name="sweep">资料是否允许作用于沿途建筑。</param>
    internal static LegacyBuildingContact ForWeapon(Building building, bool sweep = false) => building == null && !sweep ? null :
        new LegacyBuildingContact(new ColliderConfig { ExplicitTargetOnly = !sweep, Enemy = sweep }, building?.getID() ?? 0,
            false, true, float.PositiveInfinity, 0f, null, bodyWeapon: true);

    /// <summary>沿用原发射是否允许扫描建筑的规则。</summary>
    /// <param name="emission">原入口已经接受的实际施放。</param>
    internal static LegacyBuildingContact From(in SkillEmission emission)
    {
        var skill = emission.SkillContainer;
        SkillEntityAsset asset = skill.GetComponent<SkillContainer>().Asset;
        if (emission.RuntimeData.WorldScope != null || !asset.PrefabEntity.TryGetComponent(out ColliderConfig collider) ||
            !collider.Enabled || !collider.Building) return null;
        if (skill.TryGetComponent(out SkillSettings settings) && !settings.ContactEnabled) return null;
        if (asset.ImpactProfile.IsBarrier && !(asset.ImpactProfile.ContactDamage || asset.ImpactTuning.ContactDamage))
            return null;
        long selected = emission.Target?.isBuilding() == true ? emission.Target.getID() : 0;
        string trajectory = SkillBlueprintTrajectory.ResolveEffectiveId(skill);
        float heightAllowance = trajectory == SkillTrajectories.ArcToPosition.id ? SkillTrajectories.ArcCollisionHeight :
            trajectory == SkillTrajectories.FallingStrike.id || trajectory == SkillTrajectories.RainFall.id
                ? SkillTrajectories.SkyfallCollisionHeight : float.PositiveInfinity;
        float chainStartRadius = asset.ImpactProfile.Kind == SkillImpactKind.Chain
            ? SkillEffectRadius.ResolveForCaster(emission.Source.a.GetExtend(), skill, asset.ImpactProfile.CollisionRadius)
            : 0f;
        string sound = ModClass.I.SkillServices.ResolveGroundEffectElement(skill, emission.RuntimeData)?.ImpactSound;
        return new LegacyBuildingContact(collider, selected, asset.ImpactProfile.CanResolveAtPosition,
            asset.DealsBaseDamage, heightAllowance, chainStartRadius, sound);
    }

    /// <summary>原来可点名的建筑能直接接触，其他建筑沿用当前控制者阵营。</summary>
    /// <param name="building">当前仍在地图中的原对象。</param>
    /// <param name="kingdom">本次实际控制者的阵营。</param>
    /// <param name="reflections">反射后放弃原来点名的建筑。</param>
    internal bool Allows(Building building, Kingdom kingdom, int reflections)
    {
        if (building == null || building.isRekt()) return false;
        if (reflections == 0 && SelectedBuilding != 0 && building.getID() == SelectedBuilding) return true;
        return !collider.ExplicitTargetOnly && ((kingdom?.isEnemy(building.kingdom) ?? true) ? collider.Enemy : collider.Alias);
    }
}

public sealed partial class ConstructedAbilityService
{
    /// <summary>同一轮接触查询内，一列八格共用一份实际占地记录。</summary>
    private const int BuildingColumnHeight = 8;
    private const int BuildingColumnMask = (1 << BuildingColumnHeight) - 1;
    // 每项的低八位保存占地，其余位记录采集轮次。地图没有建筑查询时无需分配。
    private int[] buildingColumns = Array.Empty<int>();
    private int buildingColumnRound;

    /// <summary>一座建筑可占多格，同一作用面只查询一次其实际边界。</summary>
    private readonly HashSet<long> checkedLegacyBuildings = new();

    private void BeginBuildingColumns()
    {
        buildingColumnRound = unchecked(buildingColumnRound + BuildingColumnMask + 1);
        if (buildingColumnRound != 0) return;
        Array.Clear(buildingColumns, 0, buildingColumns.Length);
        buildingColumnRound = BuildingColumnMask + 1;
    }

    /// <summary>各形体共用已读取的占地格；真实地块变化后，下一次查询重新采集。</summary>
    private int BuildingColumn(int x, int firstY)
    {
        int width = MapBox.width;
        int key = firstY / BuildingColumnHeight * width + x;
        if (buildingColumns.Length <= key)
            Array.Resize(ref buildingColumns, width * ((MapBox.height + BuildingColumnHeight - 1) / BuildingColumnHeight));
        int recorded = buildingColumns[key];
        if ((recorded & ~BuildingColumnMask) == buildingColumnRound) return recorded & BuildingColumnMask;

        int occupied = 0;
        int end = Mathf.Min(MapBox.height, firstY + BuildingColumnHeight);
        for (int y = firstY; y < end; y++)
            if (World.world.GetTileSimple(x, y).building != null) occupied |= 1 << (y - firstY);
        buildingColumns[key] = buildingColumnRound | occupied;
        return occupied;
    }

    /// <summary>沿已预测的实际部位扫掠原建筑平面边界，共同选择最早接触。</summary>
    /// <param name="shape">实际作用面的前后态。</param>
    /// <param name="owner">当前部位控制者。</param>
    /// <param name="step">本次共同预测的世界时长。</param>
    /// <param name="include">加入共同接触候选。</param>
    /// <param name="touchFrom">实际身体接触时段进入当前形状的起点。</param>
    /// <param name="latest">仍有机会参与共同接触选择的最后时点。</param>
    private void FindLegacyBuildingContacts(ShapeMotion shape, CastAuthority owner, float step,
        Action<ContactChoice> include, float touchFrom, float latest)
    {
        using var observation = FrameWorkTrace.Measure("combat", "find.building");
        RunningCast running = shape.Running;
        int node = shape.To.Node, stage = running.Cast.BodyStage;
        LegacyBuildingContact rule = running.BuildingContact;
        if (rule.BodyWeapon && node >= 0)
        {
            FindSelectedGroundBuilding(shape, step, include);
            return;
        }
        bool chain = rule.ChainStartRadius > 0f;
        long chosen = 0;
        if (node < 0) chosen = rule.SweepsBuildings ? 0 : rule.SelectedBuilding;
        else if (node != 0)
        {
            if (running.ChainBuildings == null || !running.ChainBuildings.TryGetValue(node, out chosen)) return;
        }
        else if (chain)
        {
            if (owner.TargetId != 0) return;
            if (running.Cast.Reflections(node) == 0) chosen = rule.SelectedBuilding;
        }
        if (!running.Cast.ContactInterval(node, stage, out float from, out float until)) return;
        from = shape.Continuous ? Mathf.Max(from, touchFrom) : 1f;
        if (!LimitLegacyBuildingHeight(shape, running.LastTargetFoot.z + running.BuildingContact.HeightAllowance,
                ref from, ref until)) return;
        if (latest < until) until = latest;
        if (from > until) return;
        Bounds bounds = shape.Bounds;
        Vector3 lower = bounds.min, upper = bounds.max;
        // 原扫掠范围已经保留转动与接触容差。再为坐标换算和截段的浮点取整留出余量。
        float paddingForRounding = .000001f * Mathf.Max(1f, Mathf.Max(Mathf.Max(Mathf.Abs(lower.x), Mathf.Abs(upper.x)),
            Mathf.Max(Mathf.Abs(lower.y), Mathf.Abs(upper.y))));
        // 原建筑通过占地格登记，沿用原查询留给建筑中心的余量。
        const float padding = 3f;
        int minX = Mathf.Max(0, Mathf.FloorToInt(bounds.min.x - padding));
        int maxX = Mathf.Min(MapBox.width - 1, Mathf.CeilToInt(bounds.max.x + padding));
        int minY = Mathf.Max(0, Mathf.FloorToInt(bounds.min.y - padding));
        int maxY = Mathf.Min(MapBox.height - 1, Mathf.CeilToInt(bounds.max.y + padding));
        Kingdom kingdom = owner.AttackKingdom();
        int reflections = running.Cast.Reflections(node);
        checkedLegacyBuildings.Clear();
        for (int x = minX; x <= maxX; x++)
        for (int firstY = minY / BuildingColumnHeight * BuildingColumnHeight; firstY <= maxY; firstY += BuildingColumnHeight)
        {
            int occupied = BuildingColumn(x, firstY);
            if (occupied == 0) continue;
            int end = Mathf.Min(maxY + 1, firstY + BuildingColumnHeight);
            for (int y = Mathf.Max(minY, firstY); y < end; y++)
            {
                if ((occupied & (1 << (y - firstY))) == 0) continue;
                Building building = World.world.GetTileSimple(x, y).building;
                if (!rule.Allows(building, kingdom, reflections)) continue;
                long id = building.getID();
                if (chosen != 0 && id != chosen || !checkedLegacyBuildings.Add(id)) continue;
                float radius = Mathf.Max(1f, building.stats[strings.S.size]);
                Vector2 center = building.current_position;
                if (BuildingOutsideSweep(lower, upper, center, radius, paddingForRounding)) continue;
                if (chain && node == 0 && chosen == 0 &&
                    Vector2.Distance(running.LastTargetFoot, center) > rule.ChainStartRadius + radius) continue;
                // 建筑用负编号保留独立次数，仍消耗同组的总接触预算。
                var key = running.HitKeyAtStage(node, -id, stage);
                running.Hits.TryGetValue(key, out ContactMemory memory);
                CompiledContactPolicy policy = running.Cast.Plan.ContactPolicies[key.Item1];
                if (memory != null && (policy.Mode == ConstructionContactMode.Once ||
                    policy.MaximumPerTarget > 0 && memory.Count >= policy.MaximumPerTarget)) continue;
                float earliest = from;
                if (memory != null && policy.Mode == ConstructionContactMode.Interval)
                    earliest = Mathf.Max(from, (memory.Age + policy.Interval - (running.Cast.Age - step)) / step);
                if (earliest > 1f || earliest > until) continue;
                // 原建筑边界是平面的，垂直轴覆盖本段扫掠，保留真实作用面而非扩大投射本体。
                var target = new AbilityCapsule(0, new Vector3(center.x, center.y, bounds.min.z),
                    new Vector3(center.x, center.y, bounds.max.z), radius, null);
                AbilityCapsule start = Slice(shape.From, shape.To, earliest);
                if (!AbilityPairSweep.FindWithin(start, shape.To, target, target, earliest, until, float.PositiveInfinity,
                        out float at, out Vector3 point, out Vector3 normal))
                    continue;
                float fraction = Mathf.Lerp(earliest, 1f, at);
                if (fraction <= until)
                    include(new ContactChoice(shape, default, null, fraction, point, normal, step,
                        worldShape: target, building: building));
            }
        }
    }

    /// <summary>只排除与原扫掠范围水平分离的建筑；边缘接触仍走原求交。</summary>
    /// <param name="lower">实际扫掠的下边界。</param><param name="upper">实际扫掠的上边界。</param>
    /// <param name="center">建筑中心。</param><param name="radius">建筑原有碰撞半径。</param>
    /// <param name="rounding">按实际坐标大小保留的取整余量。</param>
    private static bool BuildingOutsideSweep(Vector3 lower, Vector3 upper, Vector2 center, float radius, float rounding)
    {
        double reach = (double)radius + rounding;
        return center.x + reach < lower.x || center.x - reach > upper.x ||
               center.y + reach < lower.y || center.y - reach > upper.y;
    }

    /// <summary>点名圆面沿同一实际地面边界作用于原选定建筑。</summary>
    private static void FindSelectedGroundBuilding(ShapeMotion shape, float step, Action<ContactChoice> include)
    {
        RunningCast running = shape.Running;
        int node = shape.To.Node, stage = running.Cast.BodyStage;
        CompiledForm form = running.Cast.Plan.Nodes[node];
        long id = running.BuildingContact.SelectedBuilding;
        if (id == 0 || shape.To.Shape != 0 || !form.BorrowedWeaponDamage ||
            form.GroundCircleRadius <= 0f || form.Impact?.SelectedTargetOnly != true) return;
        Building building = World.world.buildings.get(id);
        if (building == null || building.isRekt() ||
            !running.Cast.ContactInterval(node, stage, out float from, out float until)) return;
        if (!shape.Continuous) from = 1f;
        var key = running.HitKeyAtStage(node, -id, stage);
        CompiledContactPolicy policy = running.Cast.Plan.ContactPolicies[key.Item1];
        running.Hits.TryGetValue(key, out ContactMemory memory);
        if (policy.MaximumPerTarget > 0 && memory?.Count >= policy.MaximumPerTarget) return;
        float fraction = PulseFraction(policy, memory, running.Cast.Age - step, step, from);
        if (fraction > 1f || fraction > until) return;
        AbilityCapsule circle = Slice(shape.From, shape.To, fraction);
        Vector2 offset = building.current_position - (Vector2)circle.A;
        float radius = form.GroundCircleRadius * circle.Prism.OutlineScale +
                       (form.GroundCircleAddsTargetSize ? building.stats[strings.S.size] : 0f);
        if (offset.sqrMagnitude > radius * radius) return;
        Vector3 point = new(building.current_position.x, building.current_position.y, circle.A.z);
        include(new ContactChoice(shape, default, null, fraction, point, offset.normalized, step, building: building));
    }

    /// <summary>弧线和坠落沿用原来接近目标高度后才可碰到建筑的规则。</summary>
    /// <param name="shape">本段的实际形状和转动中心。</param>
    /// <param name="height">原高度上限，普通平飞不限。</param>
    /// <param name="from">允许接触的起始进度。</param><param name="until">允许接触的结束进度。</param>
    private static bool LimitLegacyBuildingHeight(in ShapeMotion shape, float height, ref float from, ref float until)
    {
        if (float.IsPositiveInfinity(height)) return true;
        float before = shape.From.SweepPose?.Pivot.z ?? (shape.From.A.z + shape.From.B.z) * .5f;
        float after = shape.To.SweepPose?.Pivot.z ?? (shape.To.A.z + shape.To.B.z) * .5f;
        if (!shape.Continuous) return after <= height;
        if (before > height && after > height) return false;
        if (before > height) from = Mathf.Max(from, (height - before) / (after - before));
        else if (after > height) until = Mathf.Min(until, (height - before) / (after - before));
        return from <= until;
    }

    /// <summary>已到最早接触点后执行原建筑伤害或开启共同范围爆发。</summary>
    /// <param name="hit">已经重新走到该时点的建筑接触。</param>
    private static void ResolveLegacyBuildingContact(in ContactChoice hit)
    {
        RunningCast running = hit.Left.Running;
        LegacyBuildingContact rule = running.BuildingContact;
        int node = hit.Left.To.Node;
        CastAuthority owner = running.Owner(node);
        Building building = hit.Building;
        if ((node < 0 ? !running.BodyControlled || !running.Cast.BodyContactEnabled : !running.Cast.IsNodePresent(node)) ||
            building.getID() != hit.BuildingId ||
            !rule.Allows(building, owner.AttackKingdom(), running.Cast.Reflections(node))) return;
        RememberContact(running, node, -hit.BuildingId);
        if (node < 0 || rule.BodyWeapon && running.Cast.Plan.Nodes[node].BorrowedWeaponDamage)
        {
            ResolveBodyBuildingContact(hit, node, building);
            return;
        }
        long generation = worldGeneration;
        Vector3 foot = building.GetSimPos();
        bool chain = rule.ChainStartRadius > 0f;
        if (!rule.Area)
        {
            if (running.GroundContact != null)
                ConfirmLegacyGroundContact(running.GroundContact, foot, owner, generation);
            if (generation != worldGeneration) return;
            float damage = running.Cast.DamageForce(node) * running.Cast.Impact(node).DamageScale;
            if (rule.DealsBaseDamage && damage > 0f && !building.isRekt() && Combat.SkillV4.WorldInfluence.CanDamage(building, owner.Actor, true))
            {
                int before = building.getHealth();
                building.getHit(damage, pAttacker: owner.IsLive ? owner.Actor : null);
                if (generation != worldGeneration) return;
                if (!building.isRekt() && building.getHealth() < before)
                    SpatialCombatFeedback.Sound(rule.ImpactSound, foot);
            }
        }

        running.Cast.ConfirmBuildingContact(node, hit.Point, hit.BuildingId,
            hit.LeftRayLength >= 0f ? hit.LeftRayLength : null, chain);
        if (chain) simulation.SelectContactTargets(running, node, foot);
        EndExhaustedContactGroup(running, node);
    }

    /// <summary>兵器尖端的真实接触沿用一次原版建筑受击，并使身体进入该次收势。</summary>
    /// <param name="hit">已经确认的真实接触及身体形状。</param>
    /// <param name="node">实际作用部位，负一表示直接持械接触。</param>
    /// <param name="building">本次原入口选定的建筑。</param>
    private static void ResolveBodyBuildingContact(in ContactChoice hit, int node, Building building)
    {
        RunningCast running = hit.Left.Running;
        Actor actor = running.Source;
        CompiledConstructionImpact impact = running.Cast.Impact(node);
        float strength = node < 0 ? running.Cast.BodyStrikeScale(running.Cast.BodyStage) :
            running.Cast.ContactAttenuation(node, hit.Left.To.Shape);
        long generation = worldGeneration;
        bool damaged = Combat.SkillV4.WorldInfluence.CanDamage(building, actor, true) && actor.canAttackTarget(building) && impact.DamageScale > 0f &&
                       KnightWeaponStrikeResolver.StrikeBorrowed(actor.GetExtend(), running.Body.Weapon, building,
                           running.Power * impact.DamageScale * strength).state == ApplyAttackState.Hit;
        if (generation != worldGeneration) return;
        running.Cast.ConfirmBuildingContact(node, hit.Point, hit.BuildingId, null, false);
        ConfirmBodyFeedback(running, hit.Point);
        if (damaged) RespondToBodyResult(running, BodyActionResult.Contact);
        EndExhaustedContactGroup(running, node);
    }
}
