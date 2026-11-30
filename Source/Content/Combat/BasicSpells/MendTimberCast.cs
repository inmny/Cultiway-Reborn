using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>点选同国的原版木造建筑，在木楔嵌入时修补一次。</summary>
internal sealed class MendTimberCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.MendTimber", "element_root/wood",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#a8d879")
        {
            DistinctTiles = true,
            Sequential = true,
            VisualScale = true,
            VisualGrowth = true,
            Effect = MendTimberDrawing.ContactTime,
            Results = [SpellResultKind.Healed],
            Create = (input, aim, part, appearance, _) => RepairTile(input.Source, aim) is { } tile
                ? new MendTimberCast(tile, aim.WorldScope, part.Slot.Primary, appearance) : null,
        },
    };

    /// <summary>基础法术登记及实录共用的编号。</summary>
    internal const string AbilityId = "basic.mend_timber";

    /// <summary>灵力消耗、点选距离及每次最多修回的建筑血量。</summary>
    internal const float Cost = 4f, Range = 5f;
    internal const int RepairLimit = 30;

    /// <summary>守楔保留一半修补量，等首次修补后的新损伤，最多等一秒。</summary>
    private const int GuardRepairLimit = RepairLimit / 2;
    private const float GuardTime = 1f;
    private readonly bool guard;
    private int healthAfterFirstRepair;
    private float guardHitAt = -1f;

    /// <summary>记录点选格及建筑原始身份，原版对象被回收或原地换屋时仍能辨认。</summary>
    private readonly Vector2Int cell;
    private readonly ConstructionWorldScope scope;
    private readonly Building building;
    private readonly BuildingData buildingData;
    private readonly long buildingId;

    /// <summary>以实际接触时点计算收势，画层由施放生命周期回收。</summary>
    private float resolvedAt = -1f;
    private MendTimberDrawing drawing;
    /// <summary>巨相的长短、高度和展开速度。原术保留贴墙的小木楔。</summary>
    private readonly SpellAppearance appearance;
    private MendTimberGrandDrawing grand;
    internal const float GrandSettleTime = .94f;

    /// <summary>实际修回的血量，空收时为零。</summary>
    internal int RestoredHealth { get; private set; }

    /// <summary>锁定通过受理检查的建筑。</summary>
    /// <param name="tile">点中的建筑占地格。</param>
    /// <param name="scope">本次行动的世界许可。</param>
    /// <param name="guard">是否保留一半修补量来应对短时间内的新损伤。</param>
    /// <param name="appearance">本阵位木构的巨相倍率和增长时长。</param>
    private MendTimberCast(WorldTile tile, ConstructionWorldScope scope, bool guard = false,
        SpellAppearance appearance = default)
    {
        cell = tile.pos;
        this.scope = scope;
        this.guard = guard;
        this.appearance = appearance;
        building = tile.building;
        buildingData = building.data;
        buildingId = buildingData.id;
    }

    /// <summary>正式入口在支付前调用，供点选预览和实际受理共用。</summary>
    /// <param name="source">正在点选的施术者。</param>
    /// <param name="target">地图点及本次行动许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => RepairTile(source, target) != null;

    /// <summary>共用施放入口在同一拍创建实例并锁住建筑。</summary>
    /// <param name="input">由施放入口提供的来源和方向。</param>
    /// <param name="target">正式点选的坐标和许可。</param>
    internal static MendTimberCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        RepairTile(input.Source, target) is { } tile ? new MendTimberCast(tile, target.WorldScope) : null;

    /// <summary>从点中的占地格取现有建筑，屋子的主格与边缘格都可点选。</summary>
    /// <param name="source">要求在场且存活的施术者。</param>
    /// <param name="target">只接受地块点选。</param>
    private static WorldTile RepairTile(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return null;

        Vector2 point = target.Position;
        WorldTile tile = World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        return CanRepair(source, tile, target.WorldScope) ? tile : null;
    }

    /// <summary>支付前和嵌入时共用同一套建筑、阵营、距离及世界许可检查。</summary>
    /// <param name="source">用当前位置量距离的施术者。</param>
    /// <param name="tile">本次点中的建筑占地格。</param>
    /// <param name="scope">本次行动的动态许可。</param>
    internal static bool CanRepair(Actor source, WorldTile tile, ConstructionWorldScope scope) =>
        CanReachTimber(source, tile, scope) && tile.building.getHealth() < tile.building.getMaxHealth();

    internal static bool CanReachTimber(Actor source, WorldTile tile, ConstructionWorldScope scope)
    {
        Building candidate = tile?.building;
        if (candidate?.data == null || candidate.kingdom == null || candidate.kingdom != source.kingdom ||
            !candidate.isCiv() || !candidate.isUsable() || !candidate.isNormal() ||
            !candidate.isAnimationState(BuildingAnimationState.Normal) || candidate.isUnderConstruction())
            return false;

        return IsWoodenBuilding(candidate.asset) &&
               candidate.getHealth() > 0 &&
               ((Vector2)tile.posV3 - source.current_position).sqrMagnitude <= Range * Range &&
               (scope == null || scope.IsValid() && scope.Allows(AbilityId, tile) &&
                   (candidate.current_tile == tile || scope.Allows(AbilityId, candidate.current_tile)));
    }

    /// <summary>按原版造价和音效认木造。部分原版住宅和大厅换了材质贴图，仍沿用人类木屋的造价和音效。</summary>
    /// <param name="asset">建筑当前的原版类型资料。</param>
    private static bool IsWoodenBuilding(BuildingAsset asset) =>
        asset.city_building && asset.cost?.wood > 0 &&
        asset.sound_built == "event:/SFX/BUILDINGS/SpawnBuildingWood" &&
        asset.sound_destroyed == "event:/SFX/BUILDINGS/DestroyBuildingWood" &&
        asset.id is not (
            "house_civ_crystal_golem_0" or "hall_civ_crystal_golem_0" or
            "house_civ_snowman_0" or "hall_civ_snowman_0" or
            "house_civ_cold_one_0" or "hall_civ_cold_one_0" or
            "house_civ_ghost_0" or "hall_civ_ghost_0" or
            "house_civ_bee_0" or "hall_civ_bee_0" or
            "house_civ_candy_man_0" or "hall_civ_candy_man_0" or
            "house_civ_demon_0" or "hall_civ_demon_0" or
            "house_civ_alien_0" or "hall_civ_alien_0");

    /// <summary>读取原版屋身和落点，起片时登记建筑编号。</summary>
    /// <param name="input">受理入口传来的施放方向。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        float side = Source.current_position.x - building.current_position.x;
        if (Mathf.Abs(side) < .15f) side = input.Right ? -1f : 1f;
        drawing = Own(new MendTimberDrawing(Root, Mathf.Sign(side)));
        drawing.Track(building);
        if (appearance.Target > 1f)
        {
            Vector2 foundation = building.current_tile.posV3;
            Vector2 approach = (foundation - Source.current_position).normalized;
            if (approach == Vector2.zero) approach = side < 0f ? Vector2.right : Vector2.left;
            grand = Own(new MendTimberGrandDrawing(Root, foundation, approach));
        }
        Note("缮木起片", 0f, EffectEventKind.Preparing);
    }

    /// <summary>沿屋身送出木片，复核后只修一次，再按实得结果收势。</summary>
    /// <param name="elapsed">受理以来经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        WorldTile tile = Map.GetTile(cell.x, cell.y);
        bool same = ReferenceEquals(tile?.building, building) && ReferenceEquals(building.data, buildingData) &&
            buildingData.id == buildingId && building.isUsable() && building.isNormal();
        if (same && !building.isUnderConstruction()) drawing.Track(building);

        if (resolvedAt < 0f && elapsed >= MendTimberDrawing.ContactTime)
        {
            resolvedAt = elapsed;
            if (same && CanRepair(Source, tile, scope))
            {
                RestoredHealth = Repair(building, guard ? GuardRepairLimit : RepairLimit);
                healthAfterFirstRepair = building.getHealth();
            }
            Note(RestoredHealth > 0 ? "缮木嵌合" : "缮木空收", elapsed, EffectEventKind.WorldResult, RestoredHealth);
            if (RestoredHealth > 0)
            {
                Vector2 foundation = building.current_tile.posV3;
                ReportResult(SpellResultKind.Healed, foundation, (foundation - Source.current_position).normalized,
                    buildingId, RestoredHealth);
            }
        }

        bool empty = resolvedAt >= 0f && RestoredHealth == 0;
        float age = elapsed - resolvedAt;
        bool waitingForDamage = guard && !empty && same && guardHitAt < 0f && age < GuardTime &&
            SourceAlive && scope?.IsValid() != false;
        if (resolvedAt >= 0f && waitingForDamage && age >= MendTimberDrawing.SettleTime &&
            building.getHealth() < healthAfterFirstRepair && CanRepair(Source, tile, scope))
        {
            int restored = Repair(building, Mathf.Min(GuardRepairLimit, healthAfterFirstRepair - building.getHealth()));
            guardHitAt = elapsed;
            RestoredHealth += restored;
            Note(restored > 0 ? "缮木余楔补伤" : "缮木余楔空收", elapsed, EffectEventKind.WorldResult, restored);
            waitingForDamage = false;
        }

        if (guardHitAt >= 0f) age = elapsed - guardHitAt;
        float settleTime = grand == null ? MendTimberDrawing.SettleTime : GrandSettleTime;
        if (resolvedAt >= 0f && (!same && !empty ||
            !waitingForDamage && age >= (empty ? MendTimberDrawing.EmptyTime : settleTime)))
        {
            Note("缮木收尽", elapsed, EffectEventKind.Completed);
            Complete();
            return;
        }

        if (guardHitAt >= 0f)
            drawing.DrawHeldWedge(0f, age);
        else if (waitingForDamage && resolvedAt >= 0f && age >= MendTimberDrawing.SettleTime)
            drawing.DrawHeldWedge(age / GuardTime);
        else
            drawing.Draw(resolvedAt < 0f ? elapsed : MendTimberDrawing.ContactTime + age, empty ? age : -1f);

        grand?.Draw(drawing.Contact, elapsed, resolvedAt, RestoredHealth > 0,
            appearance.At(elapsed, appearance.Seconds), GrandSettleTime);
    }

    /// <summary>从原版建筑回读本次实际修回的生命。</summary>
    /// <param name="limit">本次最多修回的生命。</param>
    internal static int Repair(Building building, int limit)
    {
        int before = building.getHealth();
        building.changeHealth(Mathf.Min(limit, building.getMaxHealth() - before));
        return building.getHealth() - before;
    }

    /// <summary>用真实屋面落点报告阶段，修补事件强度是回读出的增量。</summary>
    /// <param name="phase">供实录定位的阶段名称。</param>
    /// <param name="elapsed">该阶段的实际施放时间。</param>
    /// <param name="kind">阶段的事件类别。</param>
    /// <param name="restored">本次结算的实际血量增量。</param>
    private void Note(string phase, float elapsed, EffectEventKind kind, int restored = 0)
    {
        Vector2 point = drawing.Contact;
        float height = Mathf.Max(0f, point.y - drawing.Foot.y);
        Vector2 ground = point - Vector2.up * height;
        Report(phase, ground, elapsed, (point - Source.current_position).normalized, buildingId,
            kind: kind, strength: restored, height: height);
    }
}
