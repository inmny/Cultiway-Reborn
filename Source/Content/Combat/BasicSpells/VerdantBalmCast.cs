using System.Collections.Generic;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把一枚薄叶送到点中植被的枝干，按叶片携带的补量恢复生命。</summary>
internal sealed class VerdantBalmCast : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.VerdantBalm", "element_root/wood",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#9fd879")
        {
            DistinctTiles = true, Sequential = true, Release = ReleaseAt, Effect = ContactAt, Power = true,
            VisualScale = true, VisualGrowth = true,
            Results = [SpellResultKind.Healed],
            Create = (input, target, part, appearance, _) => Create(input, target, part.Slot.Power, appearance),
        },
    };

    /// <summary>登记编号、灵力消耗、点选距离及一次最多补回的原版生命。</summary>
    internal const string AbilityId = "basic.verdant_balm";
    internal const float Cost = 3f, Range = 5f;
    internal const int RestoreLimit = 3;

    /// <summary>薄叶成形、贴到枝干、消退所用的世界秒数。</summary>
    internal const float ReleaseAt = .10f, ContactAt = .46f, SettleFor = .34f, EmptyFor = .16f;
    /// <summary>深伤分拍时，第一道绿脉亮起到第二拍复查的间隔。</summary>
    internal const float RecheckAfter = .28f;

    /// <summary>记住植被种类是否有原版游戏内置的图片。</summary>
    private static readonly Dictionary<BuildingAsset, bool> NativePlants = new();

    /// <summary>锁住原格、原株、编号和种类，以辨认换株和回收重用。</summary>
    private readonly WorldTile site;
    private readonly Building plant;
    private BuildingData lastPlantData;
    private readonly BuildingAsset plantAsset;
    private readonly long plantId;
    private readonly ConstructionWorldScope scope;

    /// <summary>本次薄叶画层、出手位置以及刚走过的叶尖和朝向。</summary>
    private VerdantBalmDrawing drawing;
    /// <summary>巨相使用独立画层，从真实根部和叶尖读位置。</summary>
    private VerdantBalmCanopy canopy;
    private readonly SpellAppearance appearance;
    private Vector2 launch, tip, direction, approach;
    private float launchGroundY, groundY;
    private bool released;
    private float resolvedAt = -1f, progress;

    /// <summary>两拍各自的补量上限和最近一次实补的时刻。</summary>
    private readonly int firstPulse;
    private int secondPulse;
    private float pulseAt;

    /// <summary>通过原版生命接口回读的实际增量。</summary>
    internal int RestoredHealth { get; private set; }

    /// <summary>保存通过受理检查的植被和许可。</summary>
    /// <param name="site">原版植被的根部格。</param>
    /// <param name="scope">本次施放的世界作用许可。</param>
    /// <param name="limit">这枚叶两拍合计最多能补的生命。</param>
    /// <param name="appearance">阵位的巨相倍率与长成时间。</param>
    private VerdantBalmCast(WorldTile site, ConstructionWorldScope scope, int limit, SpellAppearance appearance)
    {
        this.site = site;
        this.scope = scope;
        this.appearance = appearance;
        firstPulse = Mathf.Min(RestoreLimit, limit);
        secondPulse = limit - firstPulse;
        plant = site.building;
        lastPlantData = plant.data;
        plantAsset = plant.asset;
        plantId = lastPlantData.id;
    }

    /// <summary>供正式入口在支付前检查点选。</summary>
    /// <param name="source">施术者。</param>
    /// <param name="target">地块点选和可选的世界许可。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => FindSite(source, target) != null;

    /// <summary>正式入口开始施放时锁住原来点中的植被。</summary>
    /// <param name="input">实际施放来源。</param>
    /// <param name="target">正式点选和世界许可。</param>
    internal static VerdantBalmCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        Create(input, target, 1f, default);

    /// <summary>按阵位付费强度分配首拍及余量，普通施放仍只补一拍。</summary>
    /// <param name="input">实际施放来源。</param>
    /// <param name="target">正式点选和世界许可。</param>
    /// <param name="power">该阵位实际支付所用的作用量倍率。</param>
    /// <param name="appearance">阵位的巨相倍率与长成时间。</param>
    private static VerdantBalmCast Create(PixelWorldCastInput input, ActiveAbilityTarget target, float power,
        SpellAppearance appearance) =>
        FindSite(input.Source, target) is { } tile
            ? new VerdantBalmCast(tile, target.WorldScope, Mathf.RoundToInt(RestoreLimit * power), appearance)
            : null;

    /// <summary>原来的点选入口另查世界许可。</summary>
    /// <param name="source">用于量点选距离的施术者。</param>
    /// <param name="target">只接受地图点选。</param>
    private static WorldTile FindSite(Actor source, in ActiveAbilityTarget target) =>
        target.Object == null && FindSite(source, (Vector2)target.Position) is { } site &&
        Permits(target.WorldScope, site) ? site : null;

    /// <summary>原版每格只有一个建筑栏位，此处只选根部在该格的植被。</summary>
    /// <param name="source">用于量点选距离的施术者。</param>
    /// <param name="point">地图或阵位上的点选位置。</param>
    internal static WorldTile FindSite(Actor source, Vector2 point)
    {
        if (source?.data == null || !source.isAlive()) return null;
        if (!((point - source.current_position).sqrMagnitude <= Range * Range)) return null;
        Vector2Int cell = Vector2Int.FloorToInt(point);
        WorldTile tile = World.world?.GetTile(cell.x, cell.y);
        return tile?.building is { } candidate && candidate.current_tile == tile && CanRestore(candidate, tile) &&
               IsNativePlant(candidate.asset) ? tile : null;
    }

    /// <summary>按原版植被标记和内置资源辨认植被，其他模组的同类物件也需通过本检查。</summary>
    /// <param name="asset">植被的种类资料。</param>
    private static bool IsNativePlant(BuildingAsset asset)
    {
        if (!NativePlants.TryGetValue(asset, out bool native))
        {
            native = asset is { flora: true, is_vegetation: true, city_building: false } &&
                     !asset.isTemplateAsset() &&
                     Resources.LoadAll<Sprite>(asset.main_path + asset.id).Length > 0;
            NativePlants.Add(asset, native);
        }
        return native;
    }

    /// <summary>只补仍活着、尚有缺口且未在燃烧的植被。</summary>
    /// <param name="candidate">将要接触的原版植被。</param>
    /// <param name="tile">植被的根部格。</param>
    internal static bool CanRestore(Building candidate, WorldTile tile) =>
        candidate.data != null && candidate.isUsable() && candidate.isNormal() && !candidate.chopped &&
        !candidate.isUnderConstruction() && !candidate.hasStatus("burning") && !tile.isOnFire() &&
        candidate.hasHealth() && candidate.getHealth() < candidate.getMaxHealth();

    /// <summary>确认本次世界许可仍有效，且允许作用于根部格。</summary>
    /// <param name="scope">可选的世界许可。</param>
    /// <param name="tile">将要接触的根部格。</param>
    private static bool Permits(ConstructionWorldScope scope, WorldTile tile) =>
        scope == null || scope.IsValid() && scope.Allows(AbilityId, tile);

    /// <summary>复核活对象、根格和编号。原版更新同株资料时仍可继续。</summary>
    /// <param name="site">受理时的根部格。</param>
    /// <param name="plant">受理时的原株。</param>
    /// <param name="plantId">受理时的原株编号。</param>
    /// <param name="plantAsset">受理时的原株种类。</param>
    internal static string PlantIdentityFailure(WorldTile site, Building plant, long plantId, BuildingAsset plantAsset)
    {
        if (!ReferenceEquals(plant.current_tile, site)) return "养枝原株根格改变";
        if (!ReferenceEquals(site.building, plant)) return "养枝原格已换株";
        if (plant.data == null || plant.data.id != plantId) return "养枝原株编号失效";
        if (plant.asset != plantAsset) return "养枝原株种类改变";
        return null;
    }

    /// <summary>从出手时的手边开始，读取树干上的原版像素位置。</summary>
    /// <param name="input">正式入口传来的备用朝向。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        direction = (plant.current_position - Source.current_position).normalized;
        if (direction == Vector2.zero) direction = input.Right ? Vector2.right : Vector2.left;
        Vector2 rootCentre = (Vector2)site.pos + Vector2.one * .5f;
        approach = (rootCentre - Source.current_position).normalized;
        if (approach == Vector2.zero) approach = direction;
        Vector3 hand = SpatialActorPose.Hand(Source, direction, .15f);
        launchGroundY = groundY = hand.y;
        launch = tip = (Vector2)hand + Vector2.up * hand.z;
        drawing = Own(new VerdantBalmDrawing(Root));
        if (appearance.Target > 1f) canopy = Own(new VerdantBalmCanopy(Root, rootCentre, approach, appearance));
        drawing.Track(plant);
        Note("养枝卷叶", 0f, EffectEventKind.Preparing);
    }

    /// <summary>飞行中遇到失效原地合叶。叶尖抵达时回读实补，再画出短暂的贴树绿脉。</summary>
    /// <param name="elapsed">从受理起经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        string identityFailure = PlantIdentityFailure(site, plant, plantId, plantAsset);
        bool same = identityFailure == null;
        if (resolvedAt < 0f)
        {
            if (same && !ReferenceEquals(lastPlantData, plant.data))
            {
                lastPlantData = plant.data;
                Note("养枝原株资料刷新", elapsed, EffectEventKind.Active, plant.getHealth());
            }
            string stopped = identityFailure ?? (
                !Permits(scope, site) ? "养枝许可失效" :
                plant.hasStatus("burning") || site.isOnFire() ? "养枝遇火" :
                plant.getHealth() >= plant.getMaxHealth() ? "养枝原株已满" :
                !CanRestore(plant, site) ? "养枝原株不可恢复" : null);
            if (stopped != null)
            {
                resolvedAt = elapsed;
                Note(stopped, elapsed, EffectEventKind.Interrupted);
                Note("养枝空收", elapsed, EffectEventKind.WorldResult);
            }
            else
            {
                drawing.Track(plant);
                MoveLeaf(elapsed);
                if (elapsed >= ContactAt)
                {
                    resolvedAt = elapsed;
                    Note("养枝触干", elapsed, EffectEventKind.Contact);
                    Restore(firstPulse, elapsed, "养枝实补");
                    if (RestoredHealth <= 0) Note("养枝空收", elapsed, EffectEventKind.WorldResult);
                }
            }
        }

        if (RestoredHealth > 0 && secondPulse > 0 && elapsed - resolvedAt >= RecheckAfter)
        {
            int remaining = secondPulse;
            secondPulse = 0;
            if (same && Permits(scope, site) && CanRestore(plant, site))
            {
                drawing.Track(plant);
                Restore(remaining, elapsed, "养枝续补");
            }
        }

        bool restored = RestoredHealth > 0;
        float age = elapsed - (restored ? pulseAt : resolvedAt);
        float linger = restored ? (canopy == null ? SettleFor : VerdantBalmCanopy.SettleFor) : EmptyFor;
        if (resolvedAt < 0f)
            drawing.DrawLeaf(tip, direction, progress, elapsed, 1f);
        else if (age >= linger || restored && (!same || !plant.isUsable() || !plant.isNormal() || plant.chopped))
        {
            Note("养枝收尽", elapsed, EffectEventKind.Completed);
            Complete();
        }
        else if (restored)
        {
            drawing.Track(plant);
            if (age < SettleFor) drawing.DrawContact(direction, age, SettleFor);
            else drawing.Hide();
        }
        else
            drawing.DrawLeaf(tip, direction, Mathf.Lerp(progress, 0f, age / EmptyFor), elapsed - age,
                1f - age / EmptyFor);

        if (Ended) return;
        if (resolvedAt < 0f)
            canopy?.PaintLeaf(tip, progress, 1f);
        else if (restored)
            canopy?.PaintBough(drawing.Contact, age);
        else
            canopy?.PaintLeaf(tip, progress, 1f - age / EmptyFor);
    }

    /// <summary>经原版入口结算并回读一拍，把实际增量交给实录及配方接续。</summary>
    /// <param name="limit">这一拍的补量上限。</param>
    /// <param name="elapsed">实际经过的世界秒数。</param>
    /// <param name="phase">这一拍补到生命时的实录名称。</param>
    private void Restore(int limit, float elapsed, string phase)
    {
        int restored = RestoreHealth(plant, limit);
        if (restored <= 0) return;

        RestoredHealth += restored;
        pulseAt = elapsed;
        tip = drawing.Contact;
        groundY = drawing.GroundY;
        Note(phase, elapsed, EffectEventKind.WorldResult, restored);
        ReportResult(SpellResultKind.Healed, (Vector2)site.pos + Vector2.one * .5f, approach, plantId, restored);
    }

    /// <summary>只补到生命上限，返回原版接口确认的增量。</summary>
    /// <param name="plant">已经复查的原株。</param>
    /// <param name="limit">这一拍的最高补量。</param>
    internal static int RestoreHealth(Building plant, int limit)
    {
        int before = plant.getHealth();
        plant.changeHealth(Mathf.Min(limit, plant.getMaxHealth() - before));
        return plant.getHealth() - before;
    }

    /// <summary>推到枝干表面时使弧线收平，叶尖在最后一拍与触点重合。</summary>
    /// <param name="elapsed">经过的世界秒数。</param>
    private void MoveLeaf(float elapsed)
    {
        progress = Mathf.InverseLerp(ReleaseAt, ContactAt, elapsed);
        Vector2 contact = drawing.Contact;
        Vector2 aim = (contact - launch).normalized;
        if (aim != Vector2.zero) direction = aim;
        float slide = Mathf.SmoothStep(0f, 1f, progress);
        tip = Vector2.Lerp(launch, contact, slide) + Vector2.up * (.18f * Mathf.Sin(Mathf.PI * progress));
        groundY = Mathf.Lerp(launchGroundY, drawing.GroundY, slide);
        if (!released && elapsed >= ReleaseAt)
        {
            released = true;
            Note("养枝送叶", elapsed, EffectEventKind.Released);
        }
    }

    /// <summary>记录同一株、实际叶尖位置和原版接口回读的补量。</summary>
    /// <param name="phase">供实录定位的阶段。</param>
    /// <param name="elapsed">实际经过的世界秒数。</param>
    /// <param name="kind">记录类型。</param>
    /// <param name="strength">这一拍实际补回的生命。</param>
    private void Note(string phase, float elapsed, EffectEventKind kind, float strength = 0f) =>
        Report(phase, new Vector2(tip.x, groundY), elapsed, direction, plantId, kind: kind,
            strength: strength, height: Mathf.Max(0f, tip.y - groundY));
}
