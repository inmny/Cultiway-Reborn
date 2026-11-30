using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using HarmonyLib;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>让点中的原版果灌木提前完成一次结果。</summary>
internal sealed class RipenBerriesCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.RipenBerries", "element_root/wood",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#d291bc")
        {
            DistinctTiles = true, Sequential = true, Power = true, VisualScale = true, VisualGrowth = true,
            Effect = RipenBerriesDrawing.ContactTime,
            Results = [SpellResultKind.GroundContact],
            Create = (input, target, part, appearance, _) => Create(input, target, part.Slot.Power, appearance),
        },
    };

    /// <summary>共用登记编号、灵力消耗及点选距离。</summary>
    internal const string AbilityId = "basic.ripen_berries";
    internal const float Cost = 4f, Range = 5f;

    /// <summary>原版采摘后等待再次结果的时间。</summary>
    private static readonly AccessTools.FieldRef<BuildingFruitGrowth, float> GrowthDelay =
        AccessTools.FieldRefAccess<BuildingFruitGrowth, float>("_resource_reset_time");

    /// <summary>点中的格、主格和本次行动许可。</summary>
    private readonly WorldTile pickedTile, rootTile;
    private readonly ConstructionWorldScope scope;
    /// <summary>加付的灵力用于结果后修复枝干。</summary>
    private readonly int tendingLimit;
    /// <summary>分位约定的果枝巨相，只控制画面。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>同时锁定原株、资料和生长部件，以免原版回收后重用对象。</summary>
    private readonly Building bush;
    private readonly BuildingData bushData;
    private readonly BuildingFruitGrowth growth;
    private readonly long bushId;

    /// <summary>上次看到的倒计时、结算时点和本次绘制。</summary>
    private float lastDelay, resolvedAt = -1f;
    private RipenBerriesDrawing drawing;
    /// <summary>原版生命接口确认的实际补量。</summary>
    private int healed;
    /// <summary>从原株根部展开的巨相画层。</summary>
    private RipenBerriesCrown crown;
    /// <summary>从人物脚点到原株根部的地面方向。</summary>
    private Vector2 approach;

    /// <summary>由原版入口确认这次确实长出了可采果实。</summary>
    internal bool Ripened { get; private set; }

    /// <summary>保存已经通过受理检查的那株灌木。</summary>
    /// <param name="tile">玩家点中的占地格。</param>
    /// <param name="scope">本次世界行动许可。</param>
    /// <param name="tendingLimit">本次结果后可补回的生命上限。</param>
    /// <param name="appearance">本次分位的外观参数。</param>
    private RipenBerriesCast(WorldTile tile, ConstructionWorldScope scope, int tendingLimit, SpellAppearance appearance)
    {
        pickedTile = tile;
        bush = tile.building;
        bushData = bush.data;
        bushId = bushData.id;
        rootTile = bush.current_tile;
        growth = bush.component_fruit_growth;
        lastDelay = GrowthDelay(growth);
        this.scope = scope;
        this.tendingLimit = tendingLimit;
        this.appearance = appearance;
    }

    /// <summary>供正式点选入口在支付前验证。</summary>
    /// <param name="source">准备施术的人物。</param>
    /// <param name="target">点选坐标和许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => FindTile(source, target) != null;

    internal static bool CanChooseBush(Actor source, in ActiveAbilityTarget target) => FindTile(source, target, false) != null;

    /// <summary>正式施放时再次检查，并锁定原株。</summary>
    /// <param name="input">共用施放入口给出的人物和朝向。</param>
    /// <param name="target">点选坐标和许可。</param>
    internal static RipenBerriesCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Create(input, target, 1f, default);

    /// <summary>保留普通催熟的付费，额外出力最多补回两点生命。</summary>
    /// <param name="input">共用施放入口给出的人物和朝向。</param>
    /// <param name="target">点选坐标和许可。</param>
    /// <param name="power">用于实际付费的阵位倍率。</param>
    /// <param name="appearance">本次分位的外观参数。</param>
    private static RipenBerriesCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, float power,
        SpellAppearance appearance) =>
        FindTile(input.Source, target) is { } tile
            ? new RipenBerriesCast(tile, target.WorldScope, Mathf.FloorToInt(Mathf.Clamp01(power - 1f) * 2f), appearance)
            : null;

    /// <summary>只取点中的原株，成熟灌木在原版生成时有果，采空后才进入待结果状态。</summary>
    /// <param name="source">用当前位置判断点选距离的人物。</param>
    /// <param name="target">地块点选和世界许可。</param>
    private static WorldTile FindTile(Actor source, in ActiveAbilityTarget target, bool needsEmpty = true)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return null;

        Vector2 point = target.Position;
        if (!((point - source.current_position).sqrMagnitude <= Range * Range)) return null;
        WorldTile tile = World.world?.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
        Building candidate = tile?.building;
        if (!IsRipeBush(candidate) || needsEmpty && candidate.hasResourcesToCollect()) return null;

        WorldTile root = candidate.current_tile;
        return root?.building == candidate && ((Vector2)root.posV3 - source.current_position).sqrMagnitude <= Range * Range &&
               IsAllowed(target.WorldScope, tile, root) ? tile : null;
    }

    /// <summary>判断原版果灌木仍活着、成熟且采空。</summary>
    /// <param name="candidate">当前占据目标格的灌木。</param>
    private static bool IsEmptyBush(Building candidate) =>
        IsRipeBush(candidate) && !candidate.hasResourcesToCollect();

    private static bool IsRipeBush(Building candidate) =>
        candidate?.data != null && candidate.asset.id == "fruit_bush" && candidate.component_fruit_growth != null &&
        candidate.isNormal() && candidate.isUsable() && candidate.getHealth() > 0 &&
        candidate.isAnimationState(BuildingAnimationState.Normal) && !candidate.isUnderConstruction() &&
        candidate.isFullyGrown();

    /// <summary>复核点中格和主格的行动许可。</summary>
    /// <param name="scope">任务给出的动态许可，手动点选时可为空。</param>
    /// <param name="picked">玩家点中的占地格。</param>
    /// <param name="root">该株的主格。</param>
    private static bool IsAllowed(ConstructionWorldScope scope, WorldTile picked, WorldTile root) =>
        scope == null || scope.IsValid() && scope.Allows(AbilityId, picked) &&
        (picked == root || scope.Allows(AbilityId, root));

    /// <summary>取得由出手位置到原株枝缘的飞行轨迹。</summary>
    /// <param name="input">正式受理时的朝向。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        Vector2 foot = rootTile.posV3;
        approach = (foot - Source.current_position).normalized;
        if (approach == Vector2.zero) approach = input.Right ? Vector2.right : Vector2.left;
        float side = Source.current_position.x - foot.x;
        side = Mathf.Abs(side) > .05f ? Mathf.Sign(side) : input.Right ? -1f : 1f;
        Vector3 scale = bush.getCurrentScale();
        Vector2 contact = foot + new Vector2(side * scale.x * 2.8f, scale.y * 2.5f);
        Vector2 hand = Source.current_position + new Vector2(-side * .23f, .62f);
        drawing = Own(new RipenBerriesDrawing(Root, hand, contact, side));
        if (appearance.NeedsScaleDrawing)
        {
            crown = Own(new RipenBerriesCrown(Root, foot, approach, appearance));
            Report("催实巨枝起势", foot, 0f, approach, bushId, kind: EffectEventKind.Preparing);
        }
        Report("催实起枝", foot, 0f, drawing.Direction, bushId, kind: EffectEventKind.Preparing);
    }

    /// <summary>途中持续复核目标，到枝缘后借原版生长更新结算一次，再按实得结果收势。</summary>
    /// <param name="elapsed">从受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        bool sameBush = ReferenceEquals(rootTile.building, bush) && ReferenceEquals(bush.current_tile, rootTile) &&
                        ReferenceEquals(bush.data, bushData) && bushData.id == bushId &&
                        ReferenceEquals(bush.component_fruit_growth, growth);
        if (resolvedAt < 0f)
        {
            bool stillEmpty = sameBush && ReferenceEquals(pickedTile.building, bush) && IsEmptyBush(bush) &&
                              IsAllowed(scope, pickedTile, rootTile);
            float delay = stillEmpty ? GrowthDelay(growth) : 0f;
            if (!stillEmpty || delay > lastDelay)
                Resolve(elapsed, false);
            else if (elapsed >= RipenBerriesDrawing.ContactTime)
                Resolve(elapsed, true);
            lastDelay = delay;
        }

        float age = elapsed - resolvedAt;
        float settle = Ripened ? crown?.SettleTime ?? RipenBerriesDrawing.SettleTime : RipenBerriesDrawing.FoldTime;
        if (resolvedAt >= 0f && age >= settle)
        {
            Report("催实收尽", rootTile.posV3, elapsed, drawing.Direction, bushId, kind: EffectEventKind.Completed);
            Complete();
            return;
        }

        Building bearingBush = Ripened && sameBush && bush.isUsable() && bush.isNormal() &&
                               bush.hasResourcesToCollect() ? bush : null;
        drawing.Draw(elapsed, resolvedAt, Ripened, bearingBush,
            healed > 0 && sameBush && bush.isUsable() && bush.isNormal());
        crown?.Draw(elapsed, resolvedAt, Ripened, bearingBush != null);
    }

    /// <summary>确认生效时清掉倒计时，把结果标记和微抖交给原版的这一拍更新。</summary>
    /// <param name="elapsed">这次成功或落空的实际时点。</param>
    /// <param name="canRipen">是否仍为原来采空的那株且一直许可。</param>
    private void Resolve(float elapsed, bool canRipen)
    {
        resolvedAt = elapsed;
        if (canRipen) Ripened = TryRipen(bush, lastDelay);
        Vector2 foot = rootTile.posV3;
        Vector2 contact = drawing.BranchPoint(elapsed);
        Report(Ripened ? "催实结果" : "催实空收", new Vector2(contact.x, foot.y), elapsed,
            drawing.Direction, bushId, kind: EffectEventKind.WorldResult, strength: Ripened ? 1f : 0f,
            height: Mathf.Max(0f, contact.y - foot.y));
        if (!Ripened) return;

        TendBranch(elapsed, contact, foot);
        ReportResult(SpellResultKind.GroundContact, (Vector2)rootTile.pos + Vector2.one * .5f, approach, bushId,
            amount: 1f);
    }

    internal static float ReadDelay(Building plant) => GrowthDelay(plant.component_fruit_growth);

    internal static bool TryRipen(Building plant, float startDelay)
    {
        if (!IsEmptyBush(plant) || ReadDelay(plant) > startDelay) return false;
        BuildingFruitGrowth state = plant.component_fruit_growth;
        GrowthDelay(state) = 0f;
        state.update(0f);
        return plant.hasResourcesToCollect();
    }

    /// <summary>有额外付费时补养仍可用、未燃烧的原株。实补后才留下枝干亮纹。</summary>
    /// <param name="elapsed">结果的实际时点。</param>
    /// <param name="contact">卷叶抵达的位置。</param>
    /// <param name="foot">原株脚点。</param>
    private void TendBranch(float elapsed, Vector2 contact, Vector2 foot)
    {
        if (tendingLimit <= 0 || bush.chopped || !bush.hasHealth() || bush.hasStatus("burning") || rootTile.isOnFire() ||
            scope != null && !scope.Allows(VerdantBalmCast.AbilityId, rootTile)) return;
        int before = bush.getHealth();
        int restored = Mathf.Min(tendingLimit, bush.getMaxHealth() - before);
        if (restored <= 0) return;

        bush.changeHealth(restored);
        healed = bush.getHealth() - before;
        if (healed > 0)
            Report("催实补枝", new Vector2(contact.x, foot.y), elapsed, drawing.Direction, bushId,
                kind: EffectEventKind.WorldResult, strength: healed, height: Mathf.Max(0f, contact.y - foot.y));
    }
}
