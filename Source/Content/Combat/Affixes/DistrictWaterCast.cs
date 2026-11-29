using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Skills;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.EventSystem;
using Cultiway.Core.EventSystem.Events;
using Cultiway.Core.Skills;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.Affixes;

/// <summary>沿开阔街面铺浅水，或只改变已有水层的局部物态。</summary>
internal sealed class DistrictWaterCast(SpellPatternPlan plan, SpellPatternSlot slot) : PixelWorldCast
{
    internal const string Water = "district.water_lane", Freeze = "district.freeze_lane", Thaw = "district.thaw_lane";
    internal const float ReleaseAt = .39f;
    private const int Side = 16;
    private static readonly Vector2Int[] Neighbours = [Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down];
    private readonly bool laysWater = plan.Recipe.Spell == Water;
    private readonly Vector2 tangent = new(-plan.Forward.y, plan.Forward.x);
    private bool queued;
    private float landedAt = -1f, time;
    private PixelWorldCanvas art;

    internal static bool IsWaterSpell(string spell) => spell is Water or Freeze or Thaw;

    internal static bool Allows(WorldTile tile) => DistrictSpellCast.OpenGround(tile) &&
        tile.building?.isAlive() != true && !tile.isTemporaryFrozen();

    protected override void Begin(PixelWorldCastInput input)
    {
        art = Own(new PixelWorldCanvas(Root, "城区水路", RenderSortingLayerNames.Objects_4, -56, 144, 144, 8f));
        art.Place(slot.Point, false);
        Report(laysWater ? "水渠聚势" : "水层变势", slot.Point, 0f, plan.Forward, kind: EffectEventKind.Preparing);
    }

    protected override void Advance(float elapsed)
    {
        time = elapsed;
        if (plan.Target.WorldScope?.IsValid() == false) { Cancel(); return; }
        if (landedAt >= 0f && time - landedAt >= .29f) { Complete(); return; }
        if (!queued && time >= ReleaseAt) queued = EventSystemHub.TryPublish(new DistrictWaterLanding(this));
        float amount = landedAt < 0f ? Mathf.SmoothStep(0f, 1f, time / ReleaseAt) :
            1f - Mathf.Clamp01((time - landedAt) / .29f);
        Vector2 middle = new(72f, 72f);
        Vector2 axis = laysWater ? plan.Forward : tangent;
        string edge = plan.Recipe.Spell == Freeze ? "#a7e0f5" : "#82dbd0";
        art.Clear();
        art.Bar(middle - axis * 42f * amount, middle + axis * 42f * amount, 1.15f, edge, .52f * amount);
        art.Publish();
    }

    /// <summary>在世界队列中确认本拍的地形和材料，再留下水或转换物态。</summary>
    internal void Land()
    {
        if (Ended || !SourceAlive || Map != World.world || plan.Target.WorldScope?.IsValid() == false) return;
        Vector2Int centre = Vector2Int.FloorToInt(slot.Point);
        double now = Map.getCurWorldTime();
        var eligible = new List<Vector2Int>();
        if (laysWater)
        {
            eligible = WaterPath(centre);
            bool placed = WorldMaterialService.PlaceSpellWater(Map, centre - Vector2Int.one * (Side / 2), eligible,
                Side, Source.id, now, Id, Definition, out int quenched);
            Report(placed ? "水渠铺开" : "水渠落空", slot.Point, time, plan.Forward,
                kind: EffectEventKind.WorldResult, strength: placed ? eligible.Count : 0);
            if (quenched > 0)
                Report("水熄余火", slot.Point, time, plan.Forward, kind: EffectEventKind.WorldResult, strength: quenched);
        }
        else
        {
            var selection = new List<AbilityCapsule>();
            int extent = Mathf.CeilToInt(3.52f * slot.Scale + .71f);
            for (int y = centre.y - extent; y <= centre.y + extent; y++)
            for (int x = centre.x - extent; x <= centre.x + extent; x++)
            {
                var cell = new Vector2Int(x, y);
                Vector2 point = (Vector2)cell + Vector2.one * .5f;
                Vector2 offset = point - slot.Point;
                if (Mathf.Abs(Vector2.Dot(offset, plan.Forward)) > 1.05f * slot.Scale ||
                    Mathf.Abs(Vector2.Dot(offset, tangent)) > 3.35f * slot.Scale || !Permitted(cell)) continue;
                selection.Add(new AbilityCapsule(0, point, point, 0f, null, halfExtents: new Vector3(.44f, .44f, 1f)));
            }
            bool freeze = plan.Recipe.Spell == Freeze;
            bool changed = WorldMaterialService.ChangeSpellWater(Source.id, selection, freeze, now, Id, Definition);
            Report(changed ? freeze ? "水渠封冻" : "水渠融通" : "水渠物态未变", slot.Point, time, plan.Forward,
                kind: EffectEventKind.WorldResult, strength: changed ? 1f : 0f);
        }
        landedAt = time;
    }

    /// <summary>只铺能从落点连通的窄街。墙、建筑和未获许可的格子会切断水路。</summary>
    private List<Vector2Int> WaterPath(Vector2Int centre)
    {
        var ordered = new List<Vector2Int>();
        if (!Permitted(centre)) return ordered;
        var visited = new HashSet<Vector2Int> { centre };
        ordered.Add(centre);
        for (int index = 0; index < ordered.Count; index++)
        foreach (Vector2Int direction in Neighbours)
        {
            Vector2Int cell = ordered[index] + direction;
            Vector2Int delta = cell - centre;
            if (Mathf.Abs(delta.x) >= Side / 2 || Mathf.Abs(delta.y) >= Side / 2 ||
                Mathf.Abs(Vector2.Dot(delta, plan.Forward)) > 7f ||
                Mathf.Abs(Vector2.Dot(delta, tangent)) > 1.35f * slot.Scale ||
                !visited.Add(cell) || !Permitted(cell)) continue;
            ordered.Add(cell);
        }
        return ordered;
    }

    private bool Permitted(Vector2Int cell)
    {
        WorldTile tile = Map.GetTileSimple(cell.x, cell.y);
        return Allows(tile) && plan.Target.WorldScope?.Allows(plan.Recipe.Spell, tile) != false;
    }
}

/// <summary>把留水与换材放进现有世界事件队列。</summary>
internal readonly struct DistrictWaterLanding(DistrictWaterCast cast)
{
    internal readonly DistrictWaterCast Cast = cast;
}

internal sealed class DistrictWaterLandingSystem : GenericEventSystem<DistrictWaterLanding>
{
    protected override void HandleEvent(DistrictWaterLanding evt) => evt.Cast.Land();
}
