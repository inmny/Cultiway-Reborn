using Cultiway.Core.SubWorlds.Runtime;
using System;
using System.Collections.Generic;
using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static class GroundCoverageV4
{
    /// <summary>单个有效地格及轮廓在格内实际经过的位置。薄扫痕可能只占地格的一小部分。</summary>
    internal readonly struct Site(Vector2Int cell, Vector2 point)
    {
        internal readonly Vector2Int Cell = cell;
        internal readonly Vector2 Point = point;
    }

    internal enum Surface { Ground, OpenAir, ThroughWalls }

    /// <summary>瞬时作用先裁出有效地格，伤害、地表反应和继承都使用同一份快照。</summary>
    internal static SpellGroundFootprint Resolve(WorldSpellCast world, in SpellGroundFootprint area,
        string permission = null, Surface surface = Surface.OpenAir, Predicate<Vector2> accepts = null)
    {
        if (area.Cells != null || area.Pieces != null) return area;
        var field = new Field(area, tile => world.Allows(tile, permission), surface, world.Local,
            includeRim: true, accepts: accepts);
        field.Refresh();
        return field.Footprint;
    }

    /// <summary>短命地面术共用的一份覆盖。只在准备和逻辑拍读地形，画面和脚点直接查询当前结果。</summary>
    internal sealed class Field
    {
        private readonly SpellGroundFootprint footprint;
        private readonly Func<WorldTile, bool> allows;
        private readonly Surface surface;
        internal readonly IReadOnlyList<Field> Pieces;
        private readonly HashSet<Vector2Int> inheritedCells;
        private HashSet<Vector2Int> activeSnapshot;
        // 行进范围逐格增加，整片地面的原有刷新仍然可以反复调整范围。
        private int nextSite;
        private bool orderedByDistance;
        private readonly List<Site> sites = new();
        private readonly Dictionary<Vector2Int, int> live = new();
        private readonly Dictionary<Vector2Int, Vector2> walls = new();
        private readonly List<Vector2> wallAngles = new();
        private readonly Dictionary<Vector2Int, byte> accessibility = new();
        private readonly Vector2[] tips = new Vector2[GroundCadenceV4.BeatsPerSweep * GroundCadenceV4.Branches];
        private readonly float[] weights = new float[GroundCadenceV4.BeatsPerSweep * GroundCadenceV4.Branches];

        internal readonly List<Site> Active = new();
        internal readonly List<(Vector2 Point, int Section)> Stops = new();
        internal SpellVolume Volume { get; private set; }
        /// <summary>可能覆盖的地格只用于划分查询范围，是否生效仍由本拍覆盖决定。</summary>
        internal IReadOnlyList<Site> Candidates => sites;
        internal float Inner => footprint.Inner;
        internal SpellGroundFootprint Footprint
        {
            get
            {
                if (Pieces == null)
                    return new(Volume, footprint.Source, Inner, footprint.Arc,
                        activeSnapshot ??= new HashSet<Vector2Int>(live.Keys));
                return combinedSnapshot ??= CombineActive();
            }
        }
        private SpellGroundFootprint? combinedSnapshot;

        private SpellGroundFootprint CombineActive()
        {
            var areas = new List<SpellGroundFootprint>();
            foreach (Field piece in Pieces)
                if (piece.Active.Count != 0) areas.Add(piece.Footprint);
            return areas.Count != 0 ? SpellGroundFootprint.Combine(areas) : footprint;
        }

        internal Field AtPiece(Vector2 point)
        {
            if (Pieces == null) return this;
            foreach (var piece in Pieces)
                if (piece.HasCellAt(point)) return piece;
            return null;
        }

        /// <summary>阵位要完整容纳在有效扇角内。</summary>
        internal bool WithinArc(Vector2 point, float radius = 0f)
        {
            if (footprint.Arc >= 360f) return true;
            Vector2 delta = point - footprint.Source;
            if (delta.sqrMagnitude < 1e-6f) return radius == 0f;
            if (radius > delta.magnitude) return false;
            float clearance = radius > 0f ? Mathf.Asin(radius / delta.magnitude) * Mathf.Rad2Deg : 0f;
            return Vector2.Angle(footprint.Volume.Forward, delta) + clearance <= footprint.Arc * .5f;
        }

        internal Field(WorldSpellCast world, in SpellGroundFootprint footprint, string permission = null)
            : this(footprint, tile => world.Allows(tile, permission), Surface.Ground, world.Local) { }

        internal Field(in SpellGroundFootprint footprint, Func<WorldTile, bool> allows, Surface surface, SubWorldCombat local = null,
            bool includeRim = false, Predicate<Vector2> accepts = null)
        {
            this.local = local;
            this.allows = allows;
            this.footprint = footprint;
            this.surface = surface;
            if (footprint.Pieces is { } pieces)
            {
                var fields = new List<Field>(pieces.Count);
                foreach (var piece in pieces) fields.Add(new Field(piece, allows, surface, local, includeRim, accepts));
                Pieces = fields;
                return;
            }
            if (footprint.Cells != null) inheritedCells = footprint.Cells as HashSet<Vector2Int> ?? new(footprint.Cells);
            SpellVolume area = footprint.Volume;
            bool narrow = !area.Round && Mathf.Min(area.Half.x, area.Half.y) < .71f;
            Vector2 centre = area.Centre;
            Vector2Int low = Vector2Int.FloorToInt(centre - Vector2.one * (area.Reach + .5f));
            Vector2Int high = Vector2Int.FloorToInt(centre + Vector2.one * (area.Reach + .5f));
            int rows = local?.Grid.Height ?? MapBox.height;
            int columns = local?.Grid.Width ?? MapBox.width;
            for (int row = Mathf.Max(low.y, 0); row <= Mathf.Min(high.y, rows - 1); row++)
            for (int column = Mathf.Max(low.x, 0); column <= Mathf.Min(high.x, columns - 1); column++)
            {
                Vector2Int cell = new(column, row);
                if (inheritedCells != null && !inheritedCells.Contains(cell)) continue;
                Vector2 point = (Vector2)cell + Vector2.one * .5f;
                if (!Inside(point))
                {
                    if (footprint.Arc < 360f && (includeRim || surface != Surface.Ground))
                    {
                        if (!SampleSector(area, cell, ref point)) continue;
                    }
                    else if (includeRim)
                    {
                        if (!SampleRim(area, cell, ref point)) continue;
                    }
                    else if (!narrow || !BandSample(area, cell, ref point) || !Inside(point)) continue;
                }
                if (accepts != null && !accepts(point) && !SampleContour(cell, accepts, ref point)) continue;
                sites.Add(new Site(cell, point));
            }
        }

        /// <summary>格心在外侧时把格边变到作用面的局部坐标。长条按两轴裁边，椭圆取归一化后离中心最近的点。</summary>
        private bool SampleRim(in SpellVolume area, Vector2Int cell, ref Vector2 point)
        {
            var low = (Vector2)cell + Vector2.one * .0001f;
            var high = (Vector2)cell + Vector2.one * .9999f;
            Vector2 centre = area.Centre;
            point = new Vector2(Mathf.Clamp(centre.x, low.x, high.x), Mathf.Clamp(centre.y, low.y, high.y));
            if (Inside(point)) return true;
            if (area.Round && area.Half.x == area.Half.y && Inner <= 0) return false;
            var side = Vector2.Perpendicular(area.Forward);
            for (int edge = 0; edge < 4; edge++)
            {
                Vector2 a = edge switch { 0 => low, 1 => new(high.x, low.y), 2 => high, _ => new(low.x, high.y) };
                Vector2 step = edge switch { 0 => Vector2.right, 1 => Vector2.up, 2 => Vector2.left, _ => Vector2.down } * .9998f;
                if (!area.Round)
                {
                    Vector3 start3 = new(a.x, a.y, area.Centre.z);
                    if (area.SweepPoint(start3, start3 + (Vector3)step, 0f, out float at))
                    {
                        point = a + step * at;
                        return true;
                    }
                    continue;
                }
                var start = new Vector2(Vector2.Dot(a - centre, side) / area.Half.x,
                    Vector2.Dot(a - centre, area.Forward) / area.Half.y);
                var offset = new Vector2(Vector2.Dot(step, side) / area.Half.x,
                    Vector2.Dot(step, area.Forward) / area.Half.y);
                point = a + step * Mathf.Clamp01(-Vector2.Dot(start, offset) / offset.sqrMagnitude);
                if (Inside(point)) return true;
            }
            return false;
        }

        /// <summary>弯月、折扇等曲边可与格心错开，按原形体的包含判断核对格内采样点。</summary>
        private bool SampleContour(Vector2Int cell, Predicate<Vector2> accepts, ref Vector2 point)
        {
            for (int y = 0; y <= 4; y++)
            for (int x = 0; x <= 4; x++)
            {
                Vector2 sample = (Vector2)cell + new Vector2(.001f + .2495f * x, .001f + .2495f * y);
                if (!Inside(sample) || !accepts(sample)) continue;
                point = sample;
                return true;
            }
            return false;
        }

        private bool Inside(Vector2 point) => WithinArc(point) && Contains(footprint.Volume, point, Inner);

        /// <summary>扇边没有压到格心时，保留实际擦过的格内部分。</summary>
        private bool SampleSector(in SpellVolume area, Vector2Int cell, ref Vector2 point)
        {
            Vector2 low = (Vector2)cell + Vector2.one * .001f;
            Vector2 high = (Vector2)cell + Vector2.one * .999f;
            Vector2 origin = area.Centre;
            Vector2 closest = new(Mathf.Clamp(origin.x, low.x, high.x), Mathf.Clamp(origin.y, low.y, high.y));
            if (Inside(closest)) { point = closest; return true; }
            for (int corner = 0; corner < 4; corner++)
            {
                Vector2 sample = new((corner & 1) == 0 ? low.x : high.x, (corner & 2) == 0 ? low.y : high.y);
                if (!Inside(sample)) continue;
                point = sample;
                return true;
            }
            for (int side = -1; side <= 1; side++)
            {
                Vector2 span = Quaternion.AngleAxis(side * footprint.Arc * .4999f, Vector3.forward) * area.Forward * area.Reach;
                float from = Inner / area.Reach, to = area.Half.x / area.Reach;
                if (!Clip(origin.x, span.x, cell.x, ref from, ref to) ||
                    !Clip(origin.y, span.y, cell.y, ref from, ref to)) continue;
                point = origin + span * ((from + to) * .5f);
                if (Inside(point)) return true;
            }
            return false;
        }

        /// <summary>按当前扩张范围收集实际可到达的地面，并顺手记录挡住边沿的墙。</summary>
        internal void Refresh(float scale = 1f, bool collectWalls = false, bool traceStops = false)
        {
            if (Pieces != null)
            {
                Volume = footprint.Volume;
                combinedSnapshot = null;
                Active.Clear();
                live.Clear();
                foreach (Field piece in Pieces)
                {
                    piece.Refresh(scale, collectWalls, traceStops);
                    foreach (Site site in piece.Active)
                    {
                        if (live.ContainsKey(site.Cell)) continue;
                        live.Add(site.Cell, piece.live[site.Cell]);
                        Active.Add(site);
                    }
                }
                return;
            }
            SpellVolume full = footprint.Volume;
            Volume = new SpellVolume(full.Centre, new Vector3(full.Half.x * scale, full.Half.y * scale, .04f),
                full.Forward, full.Round);
            activeSnapshot = null;
            Active.Clear();
            live.Clear();
            Stops.Clear();
            walls.Clear();
            accessibility.Clear();
            System.Array.Clear(weights, 0, weights.Length);
            foreach (Site site in sites)
            {
                if (scale < 1f && !Contains(Volume, site.Point, Inner)) continue;
                if (!Trace(footprint.Source, site.Point, out Vector2 last, out Vector2Int? wall))
                {
                    if ((collectWalls || traceStops) && wall.HasValue)
                        walls[wall.Value] = last;
                    continue;
                }
                Active.Add(site);
                int section = collectWalls ? GroundCadenceV4.Section(Volume, site.Point) : 0;
                live.Add(site.Cell, section);
                if (collectWalls && Volume.Round) SetBranch(site, section);
            }
            foreach (Vector2 point in walls.Values)
                if (live.ContainsKey(Vector2Int.FloorToInt(point)))
                    Stops.Add((point, GroundCadenceV4.Section(Volume, point)));
        }

        /// <summary>只检查这一拍刚到达的地格，先前经过的落区保留供结算和接续使用。</summary>
        internal void AdvanceFront(float distance)
        {
            if (!orderedByDistance)
            {
                sites.Sort((a, b) => (a.Point - footprint.Source).sqrMagnitude.CompareTo(
                    (b.Point - footprint.Source).sqrMagnitude));
                orderedByDistance = true;
                Volume = footprint.Volume;
            }
            float squared = distance * distance + .0001f;
            accessibility.Clear();
            while (nextSite < sites.Count && (sites[nextSite].Point - footprint.Source).sqrMagnitude <= squared)
            {
                Site site = sites[nextSite++];
                if (Trace(footprint.Source, site.Point, out Vector2 stop, out Vector2Int? wall))
                    RecordFrontCell(site);
                else if (wall.HasValue && !walls.ContainsKey(wall.Value))
                {
                    walls.Add(wall.Value, stop);
                    Stops.Add((stop, 0));
                }
            }
        }

        /// <summary>只有已撞到的墙盖住整个开角，且前沿已越过墙格最远的拐角，才可以提前收束。</summary>
        internal bool StopsAcrossFront(float distance)
        {
            if (walls.Count == 0) return false;
            Vector2 source = footprint.Source;
            Vector2 forward = footprint.Volume.Forward, sideways = Vector2.Perpendicular(forward);
            float half = footprint.Arc * .5f;
            float reach = distance * distance;
            wallAngles.Clear();
            foreach (Vector2Int cell in walls.Keys)
            {
                if (cell == Vector2Int.FloorToInt(source)) return true;
                Vector2 offset = (Vector2)cell - source;
                Vector2 mid = offset + Vector2.one * .5f;
                float facing = Bearing(mid);
                float low = 180f, high = -180f, far = 0f;
                for (int corner = 0; corner < 4; corner++)
                {
                    Vector2 point = offset + new Vector2(corner & 1, corner >> 1);
                    far = Mathf.Max(far, point.sqrMagnitude);
                    if (point.sqrMagnitude < .000001f) continue;
                    float angle = facing + Mathf.DeltaAngle(facing, Bearing(point));
                    low = Mathf.Min(low, angle);
                    high = Mathf.Max(high, angle);
                }
                if (far > reach) continue;
                for (int turn = -1; turn <= 1; turn++)
                {
                    Vector2 span = new(low + turn * 360f, high + turn * 360f);
                    if (span.x <= half && span.y >= -half) wallAngles.Add(span);
                }
            }

            wallAngles.Sort((left, right) => left.x.CompareTo(right.x));
            float covered = -half;
            foreach (Vector2 span in wallAngles)
            {
                if (span.x > covered + .0001f) return false;
                covered = Mathf.Max(covered, span.y);
                if (covered >= half) return true;
            }
            return false;

            float Bearing(Vector2 point) => Mathf.Atan2(Vector2.Dot(sideways, point), Vector2.Dot(forward, point))
                                            * Mathf.Rad2Deg;
        }

        /// <summary>人物可以在前沿擦到格子边缘时先于格内取样点收到接触。</summary>
        internal void RecordFrontContact(Vector2 point) => RecordFrontCell(new Site(Vector2Int.FloorToInt(point), point));

        private void RecordFrontCell(in Site site)
        {
            if (live.ContainsKey(site.Cell)) return;
            live.Add(site.Cell, 0);
            Active.Add(site);
            activeSnapshot = null;
        }

        /// <summary>预测和确认在本步共用地块判定，下一步重新检查新增或拆除的墙。</summary>
        internal void BeginFrontCheck() => accessibility.Clear();

        internal bool CanReachFront(Vector2 point) => Inside(point) && Trace(footprint.Source, point, out _, out _);

        internal int SectionAt(Vector2 point) => live.TryGetValue(Vector2Int.FloorToInt(point), out int section) ? section : -1;

        /// <summary>人物与画面使用同一批地格。细刃再按格内真实扫过的小片判定。</summary>
        /// <summary>圆形雷面在每一拍最多取固定数量的可导通分支，优先保留湿地上的支路。</summary>
        private void SetBranch(in Site site, int section)
        {
            Vector2 offset = site.Point - (Vector2)Volume.Centre;
            float distance = offset.sqrMagnitude;
            if (distance < .035f) return;
            float turn = Mathf.Repeat(Mathf.Atan2(offset.y, offset.x) / (2f * Mathf.PI) + .5f / GroundCadenceV4.Branches, 1f);
            int arm = Mathf.FloorToInt(turn * GroundCadenceV4.Branches) % GroundCadenceV4.Branches;
            int index = section * GroundCadenceV4.Branches + arm;
            bool wet = local?.Wet(site.Cell) ?? WetSurface.Contains(World.world, World.world.GetTileSimple(site.Cell.x, site.Cell.y));
            float weight = distance + (wet ? 1f : 0f);
            if (weight <= weights[index]) return;
            weights[index] = weight;
            tips[index] = site.Point;
        }

        internal bool TryBranch(int section, int arm, out Vector2 point)
        {
            int index = section * GroundCadenceV4.Branches + arm;
            point = tips[index];
            return weights[index] > 0f;
        }

        /// <summary>复查原域仍覆盖该格，并从实际分片的起点重走一次，避开两拍间新建的墙。</summary>
        /// <param name="point">本次借用的真实地格取样点。</param>
        internal bool StillCovers(Vector2 point)
        {
            if (!HasCellAt(point)) return false;
            if (Pieces == null) return Trace(footprint.Source, point, out _, out _, fresh: true);
            for (int i = 0; i < Pieces.Count; i++)
                if (Pieces[i].StillCovers(point)) return true;
            return false;
        }

        /// <summary>沿实际穿过的格子检查传播，所有支路在同一拍复用查到的墙和地面。</summary>
        private bool Trace(Vector2 start, Vector2 end, out Vector2 last, out Vector2Int? wall, bool fresh = false)
        {
            last = start;
            wall = null;
            Vector2Int cell = Vector2Int.FloorToInt(start), target = Vector2Int.FloorToInt(end);
            Vector2 offset = end - start;
            int x = offset.x >= 0f ? 1 : -1, y = offset.y >= 0f ? 1 : -1;
            float stepX = Mathf.Abs(offset.x) > .00001f ? 1f / Mathf.Abs(offset.x) : float.PositiveInfinity;
            float stepY = Mathf.Abs(offset.y) > .00001f ? 1f / Mathf.Abs(offset.y) : float.PositiveInfinity;
            float crossX = float.IsPositiveInfinity(stepX) ? stepX : (x > 0 ? cell.x + 1f - start.x : start.x - cell.x) * stepX;
            float crossY = float.IsPositiveInfinity(stepY) ? stepY : (y > 0 ? cell.y + 1f - start.y : start.y - cell.y) * stepY;
            while (CanCross(cell, out wall, fresh))
            {
                if (cell == target) return true;
                if (cell.x == target.x) crossX = float.PositiveInfinity;
                if (cell.y == target.y) crossY = float.PositiveInfinity;
                float cross = Mathf.Min(crossX, crossY);
                last = Vector2.Lerp(start, end, Mathf.Max(0f, cross - .003f));
                if (Mathf.Abs(crossX - crossY) <= .00001f &&
                    (!CanCross(cell + new Vector2Int(x, 0), out wall, fresh) || !CanCross(cell + new Vector2Int(0, y), out wall, fresh)))
                    return false;
                if (crossX <= cross + .00001f)
                {
                    cell.x += x;
                    crossX += stepX;
                }
                if (crossY <= cross + .00001f)
                {
                    cell.y += y;
                    crossY += stepY;
                }
            }
            return false;
        }

        private readonly SubWorldCombat local;

        private bool CanCross(Vector2Int cell, out Vector2Int? wall, bool fresh)
        {
            if (local != null)
            {
                wall = local.Wall(cell) ? cell : null;
                return (surface == Surface.ThroughWalls || !wall.HasValue) && (surface != Surface.Ground || !local.Wet(cell));
            }
            if (fresh || !accessibility.TryGetValue(cell, out byte pass))
            {
                WorldTile tile = World.world.GetTile(cell.x, cell.y);
                bool wallTile = tile?.top_type?.wall == true || tile?.Type?.wall == true;
                pass = tile == null || !allows(tile) ? (byte)0 :
                    surface == Surface.ThroughWalls ? (byte)1 : wallTile ? (byte)2 :
                    surface == Surface.OpenAir || OpenGround(tile) ? (byte)1 : (byte)0;
                if (!fresh) accessibility.Add(cell, pass);
            }
            wall = pass == 2 ? cell : (Vector2Int?)null;
            return pass == 1;
        }

        /// <summary>画面和脚点共用同一批生效地格。窄带经过的格子也以整格生效。</summary>
        internal bool HasCellAt(Vector2 point) => HasCell(Vector2Int.FloorToInt(point));
        internal bool HasCell(Vector2Int cell) => live.ContainsKey(cell);

        /// <summary>为一格中错过格心的窄条找一个确实位于两者内部的点。</summary>
        private static bool BandSample(in SpellVolume area, Vector2Int cell, ref Vector2 point)
        {
            bool alongForward = area.Half.y >= area.Half.x;
            Vector2 axis = alongForward ? area.Forward : Vector2.Perpendicular(area.Forward);
            Vector2 side = Vector2.Perpendicular(axis);
            float length = alongForward ? area.Half.y : area.Half.x;
            float width = alongForward ? area.Half.x : area.Half.y;
            Vector2 step = axis * (2f * length);
            for (int row = -1; row <= 1; row++)
            {
                Vector2 start = (Vector2)area.Centre - axis * length + side * (width * .94f * row);
                float from = 0f, to = 1f;
                if (!Clip(start.x, step.x, cell.x, ref from, ref to) ||
                    !Clip(start.y, step.y, cell.y, ref from, ref to)) continue;
                point = start + step * ((from + to) * .5f);
                return true;
            }
            return false;
        }

        private static bool Clip(float start, float step, int cell, ref float from, ref float to)
        {
            if (Mathf.Abs(step) < .00001f) return start >= cell && start < cell + 1;
            float a = (cell - start) / step, b = (cell + 1f - start) / step;
            from = Mathf.Max(from, Mathf.Min(a, b));
            to = Mathf.Min(to, Mathf.Max(a, b));
            return from < to;
        }
    }

    internal static Vector3 Centre(WorldTile tile) => new(tile.x + .5f, tile.y + .5f, 0f);

    internal static WorldTile At(Vector2 point) =>
        World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

    /// <summary>核对实际地表是否可以承接地面法术。</summary>
    internal static bool OpenGround(WorldTile tile) => tile?.Type is { ground: true, liquid: false, lava: false, block: false } &&
        tile.top_type?.wall != true;

    internal static bool Contains(SpellVolume volume, Vector3 point, float inner)
    {
        point.z = volume.Centre.z;
        return (inner <= 0f || (point - volume.Centre).sqrMagnitude >= inner * inner) &&
            volume.SweepPoint(point, point, 0f, out _);
    }

    /// <summary>地面传导可沿坡面蔓延。需要直通的波锋另查山壁和带墙标记的主地块。</summary>
    internal static bool Clear(WorldSpellCast world, Vector2 start, Vector2 end, bool direct = false)
    {
        if (world?.Local != null) return world.Local.ClearPath(start, end);
        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(start, end) * 3f));
        for (int index = 0; index <= steps; index++)
        {
            WorldTile tile = At(Vector2.Lerp(start, end, index / (float)steps));
            if (world?.Allows(tile) == false || !OpenGround(tile) ||
                direct && (tile.Type.wall || tile.Type.mountains || tile.main_type == TileLibrary.mountains)) return false;
        }
        return true;
    }
}
