using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.SkillLibV3.ActiveAbilities;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>在附近的一格普通裸低土上卷开短叶，触地时铺一层原版草皮。</summary>
/// <param name="site">起手时选中的唯一地格。</param>
/// <param name="scope">本次施放的改地许可。</param>
/// <param name="needsGrassEdge">这份卷叶是否要从施术者一侧的草边接力。</param>
/// <param name="appearance">阵位的外观倍率和连续生长时间。</param>
internal sealed class LeafCoverCast(WorldTile site, ConstructionWorldScope scope, bool needsGrassEdge = false,
    SpellAppearance appearance = default)
    : PixelWorldCast
{
    /// <summary>本术的技能栏资料与施放规则。</summary>
    internal static BasicSpellDefinition Registration => new(AbilityId, "Cultiway.BasicSpell.LeafCover", "element_root/wood",
        Cost, Range, 0f, Create, ActiveAbilityTargetMode.Point)
    {
        AimRule = (caster, target) => CanTarget(caster, target),
        Pattern = new("#8ac973")
        {
            DistinctTiles = true,
            VisualScale = true,
            VisualGrowth = true,
            Release = UnfurlAt,
            Effect = ContactAt,
            Results = [SpellResultKind.GroundContact],
            Create = (input, aim, part, look, _) => SelectTile(input.Source, aim) is { } tile
                ? new LeafCoverCast(tile, aim.WorldScope, part.Slot.Primary, look) : null,
        },
    };

    /// <summary>能力登记和改地许可使用的同一个编号。</summary>
    internal const string AbilityId = "basic.leaf_cover";

    /// <summary>一次施放的灵力代价和距格心的上限。</summary>
    internal const float Cost = 3f, Range = 3.5f;

    /// <summary>初展、触地、落叶收尽与空收所用的世界秒数。</summary>
    internal const float UnfurlAt = .16f, ContactAt = .46f, SettleFor = .19f, FoldFor = .14f;

    /// <summary>确认添草后，仍能看见高叶压回格心的世界秒数。</summary>
    private const float CrownSettleFor = .72f;

    /// <summary>选中格的编号、坐标和中心。</summary>
    private readonly int tileId = site.tile_id;
    private readonly Vector2Int cell = site.pos;
    private readonly Vector2 centre = (Vector2)site.pos + Actor.sprite_offset;

    /// <summary>从施术者指向格心的方向和这次施放的画层。</summary>
    private Vector2 direction;
    private LeafCoverDrawing drawing;
    private LeafCoverCrownDrawing crown;

    /// <summary>接力时锁定的入叶边，普通铺叶使用零向量。</summary>
    private Vector2Int grassEdge;

    /// <summary>是否报过初展、上一次画出的时间及结算时点。</summary>
    private bool unfurled;
    private float drawnAt, resolvedAt = -1f;

    /// <summary>只有从原版读到了新铺的草皮，才留下这一格的结果。</summary>
    internal TileReceipt? Receipt { get; private set; }

    /// <summary>实际铺草的格子及读回的底层、表层。</summary>
    /// <param name="tile">刚完成铺草的原版地格。</param>
    internal readonly struct TileReceipt(WorldTile tile)
    {
        /// <summary>原版格号和坐标。</summary>
        public readonly int TileId = tile.tile_id;
        public readonly Vector2Int Cell = tile.pos;

        /// <summary>铺草后的底层和表层编号。</summary>
        public readonly string MainType = tile.main_type.id;
        public readonly string TopType = tile.top_type.id;
    }

    /// <summary>付费前只读检查点选、距离、地面和改地许可。</summary>
    /// <param name="source">准备施放的原版人物。</param>
    /// <param name="target">正式入口收到的点选。</param>
    internal static bool CanTarget(Actor source, in ActiveAbilityTarget target) => SelectTile(source, target) != null;

    /// <summary>用正式入口给定的点锁定同一格，供本次施放使用。</summary>
    /// <param name="input">正式入口交来的施术者。</param>
    /// <param name="target">点选和改地许可。</param>
    internal static PixelWorldCast Create(PixelWorldCastInput input, ActiveAbilityTarget target) =>
        SelectTile(input.Source, target) is { } tile ? new LeafCoverCast(tile, target.WorldScope) : null;

    /// <summary>取得鼠标点所在格，以人物到格心的距离判断够不够近。</summary>
    /// <param name="source">用当前位置量距离的人物。</param>
    /// <param name="target">原版点选和改地许可。</param>
    private static WorldTile SelectTile(Actor source, in ActiveAbilityTarget target)
    {
        if (source?.data == null || !source.isAlive() || target.Object != null) return null;
        Vector2Int pos = Vector2Int.FloorToInt(target.Position);
        Vector2 centre = (Vector2)pos + Actor.sprite_offset;
        if ((centre - source.current_position).sqrMagnitude > Range * Range) return null;
        WorldTile tile = World.world?.GetTile(pos.x, pos.y);
        return CanCover(tile, target.WorldScope) ? tile : null;
    }

    /// <summary>只认普通裸低土，同时遵守原版地形保护和本次的改地许可。</summary>
    /// <param name="tile">点选格在这一拍的原版资料。</param>
    /// <param name="scope">本次施放的改地许可。</param>
    internal static bool CanCover(WorldTile tile, ConstructionWorldScope scope) =>
        tile != null && tile.main_type == TileLibrary.soil_low && tile.top_type == null &&
        tile.Type == TileLibrary.soil_low && !tile.isFrozen() && !tile.hasBuilding() &&
        tile.burned_stages == 0 && !tile.isOnFire() &&
        MapAction.checkTileDamageGaiaCovenant(tile, pDamage: true) &&
        (scope == null || scope.IsValid() && scope.Allows(AbilityId, tile));

    /// <summary>把卷叶的画布钉在格心，借来向决定左右先后。</summary>
    /// <param name="input">正式入口给定的起手资料。</param>
    protected override void Begin(PixelWorldCastInput input)
    {
        direction = (centre - Source.current_position).normalized;
        if (needsGrassEdge)
        {
            grassEdge = Mathf.Abs(direction.x) >= Mathf.Abs(direction.y)
                ? direction.x < 0f ? Vector2Int.right : Vector2Int.left
                : direction.y < 0f ? Vector2Int.up : Vector2Int.down;
        }
        if (appearance.Target > 1f)
            crown = Own(new LeafCoverCrownDrawing(Root, centre, direction, cell));
        else
            drawing = Own(new LeafCoverDrawing(Root, centre, direction.x < 0f, grassEdge));
        Note("铺叶抱卷", 0f, EffectEventKind.Preparing);
    }

    /// <summary>接力需要从锁定的相邻草皮入叶，草边被盖住或者冻住时空收。</summary>
    private bool HasGrassEdge()
    {
        if (!needsGrassEdge) return true;
        WorldTile grass = Map.GetTile(cell.x + grassEdge.x, cell.y + grassEdge.y);
        return grass?.Type == TopTileLibrary.grass_low && !grass.isFrozen() &&
            !grass.hasBuilding() && !grass.isOnFire();
    }

    /// <summary>展开时逐拍复核，触地只尝试一次，随后按实际结果贴落或空收。</summary>
    /// <param name="elapsed">本次施放经过的世界秒数。</param>
    protected override void Advance(float elapsed)
    {
        if (resolvedAt < 0f)
        {
            WorldTile tile = Map.GetTile(cell.x, cell.y);
            if (!CanCover(tile, scope) || !HasGrassEdge())
            {
                resolvedAt = elapsed;
                Note("铺叶空收", elapsed, EffectEventKind.WorldResult);
            }
            else
            {
                if (!unfurled && elapsed >= UnfurlAt)
                {
                    unfurled = true;
                    Note("铺叶初展", elapsed, EffectEventKind.Released);
                }

                if (elapsed < ContactAt)
                {
                    drawnAt = elapsed;
                    Unfurl(drawnAt, 1f);
                    return;
                }

                Cover(tile, elapsed);
            }
        }

        float age = elapsed - resolvedAt;
        float settleFor = crown != null ? CrownSettleFor : SettleFor;
        if (age >= (Receipt.HasValue ? settleFor : FoldFor))
        {
            Note("铺叶收尽", elapsed, EffectEventKind.Completed);
            Complete();
        }
        else if (Receipt.HasValue)
        {
            float progress = age / settleFor;
            if (crown != null)
                crown.Draw(SizeAt(ContactAt), 1f, progress, 1f - progress);
            else
                drawing.Settle(progress);
        }
        else
        {
            float retreat = 1f - age / FoldFor;
            Unfurl(drawnAt * retreat, retreat);
        }
    }

    /// <summary>根据增长曲线取得本拍的冠幅。画面在十三倍以内保留完整叶边。</summary>
    /// <param name="time">从起手到此刻的时间。</param>
    private float SizeAt(float time) => Mathf.Min(13f, appearance.At(time, appearance.Seconds));

    /// <summary>用当前真实展开时间画普通短叶或远景巨冠。</summary>
    /// <param name="time">本次展开已经持续的世界秒数。</param>
    /// <param name="opacity">叶片空收时降低的可见程度。</param>
    private void Unfurl(float time, float opacity)
    {
        if (crown != null)
            crown.Draw(SizeAt(time), time / ContactAt, 0f, opacity);
        else
            drawing.Unfurl(time, opacity);
    }

    /// <summary>借原版改地入口的只换表层分支铺草，回读确认表层和有效地表均已更新。</summary>
    /// <param name="tile">触地时复核过的同一格裸低土。</param>
    /// <param name="elapsed">触地经过的世界秒数。</param>
    private void Cover(WorldTile tile, float elapsed)
    {
        resolvedAt = elapsed;
        Note("铺叶触地", elapsed, EffectEventKind.Contact);
        MapAction.terraformTile(tile, null, TopTileLibrary.grass_low, TerraformLibrary.nothing);
        if (tile.main_type == TileLibrary.soil_low && tile.top_type == TopTileLibrary.grass_low &&
            tile.Type == TopTileLibrary.grass_low)
        {
            Receipt = new TileReceipt(tile);
            Note("铺叶添草", elapsed, EffectEventKind.WorldResult, 1f);
            if (crown != null)
                Note("铺叶巨冠伏地", elapsed, EffectEventKind.WorldResult, 1f);
            ReportResult(SpellResultKind.GroundContact, centre, direction, tile.tile_id, 1f);
        }
        else
        {
            Note("铺叶空收", elapsed, EffectEventKind.WorldResult);
        }
    }

    /// <summary>把格号、格心和确认的改动格数交给实录。</summary>
    /// <param name="phase">可观察的动作或结算。</param>
    /// <param name="elapsed">实际发生的世界秒数。</param>
    /// <param name="kind">原版实录中的事件阶段。</param>
    /// <param name="changed">确实铺上草皮的格数。</param>
    private void Note(string phase, float elapsed, EffectEventKind kind, float changed = 0f) =>
        Report(phase, centre, elapsed, direction, target: tileId, kind: kind, strength: changed);
}
