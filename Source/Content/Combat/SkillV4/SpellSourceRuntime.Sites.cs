using System.Collections.Generic;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class SpellSourceRuntime
{
    /// <summary>仅在受理和三阶换拍时找出口。有效法域优先，真实环境用局部格查询，绝不扫描整个地图。</summary>
    private void FindSites(Group group, float now)
    {
        Binding b = group.Binding;
        bool imprint = group.Source.Kind == SpellSourceKind.Imprint;
        Vector2 focus = group.Aim.Target;
        float radius = imprint ? 1.1f : Min(7.5f, Max(3f, group.Source.Reach));
        var areas = new List<SpellFieldIndex.Site>();
        world.Fields.Collect(world, focus, radius, imprint ? null : group.Material, group.Source.Adaptive, areas);
        var candidates = new List<SiteCandidate>();
        var used = new HashSet<Vector2Int>();
        foreach (var site in areas)
        {
            Vector2 point = site.Point;
            Vector2Int cell = Vector2Int.FloorToInt(point);
            if (!world.Allows(point, b.Permission) || !used.Add(cell)) continue;
            candidates.Add(new SiteCandidate(point, site.Material, site, null));
        }
        if (world.Local is { } scene && !imprint)
        {
            foreach (var pair in scene.Materials)
            {
                var cell = new Vector2Int(scene.Grid.GetX(pair.Key), scene.Grid.GetY(pair.Key));
                if (pair.Value != group.Material || scene.Wall(cell) || !used.Add(cell)) continue;
                var point = new Vector2(cell.x + .5f, cell.y + .5f);
                if ((point - focus).sqrMagnitude <= radius * radius)
                    candidates.Add(new SiteCandidate(point, pair.Value, null, null));
            }
        }
        if (world.Local == null && !imprint && BorrowedMatter.Supports(group.Material))
        {
            int reach = CeilToInt(radius);
            var origin = Vector2Int.FloorToInt(focus);
            for (int y = origin.y - reach; y <= origin.y + reach; y++)
            for (int x = origin.x - reach; x <= origin.x + reach; x++)
            {
                Vector2 point = new(x + .5f, y + .5f);
                if ((point - focus).sqrMagnitude > radius * radius || used.Contains(new Vector2Int(x, y))) continue;
                WorldTile tile = World.world.GetTile(x, y);
                if (!world.Allows(tile, b.Permission) || tile.Type.block || tile.top_type?.wall == true) continue;
                string material = BorrowedMatter.Medium(tile, group.Material);
                if (material != null) candidates.Add(new SiteCandidate(point, material, null, tile));
            }
        }

        // 第一口取近处，随后尽量从相隔最远的实格取样。复查时保留仍在使用的口和原拍序。
        for (int i = 0; i < b.Capacity; i++)
        {
            if (i < b.Marks.Count && b.Marks[i].Valid) continue;
            int index = -1;
            float highest = float.NegativeInfinity;
            for (int j = 0; j < candidates.Count; j++)
            {
                var candidate = candidates[j];
                float nearest = float.PositiveInfinity;
                foreach (var existing in b.Marks)
                    if (existing.Valid) nearest = Min(nearest, ((Vector2)existing.Point - candidate.Point).sqrMagnitude);
                if (nearest < .20f) continue;
                float score = float.IsInfinity(nearest) ? -(candidate.Point - focus).sqrMagnitude : nearest;
                if (candidate.Field.HasValue) score += 300f;
                if (score <= highest) continue;
                index = j;
                highest = score;
            }
            if (index < 0) break;
            var selected = candidates[index];
            var mark = new BindingMark
            {
                Point = (Vector3)selected.Point + Vector3.forward * (imprint ? 1.35f : .48f),
                Site = selected.Field, Material = selected.Material, Tile = selected.Tile, Opened = now,
            };
            if (i == b.Marks.Count) b.Marks.Add(mark);
            else b.Marks[i] = mark;
        }
    }

    /// <summary>只为最终选中的少量格子分配长寿命出口。</summary>
    private readonly struct SiteCandidate(Vector2 point, string material, SpellFieldIndex.Site? field, WorldTile tile)
    {
        internal readonly Vector2 Point = point;
        internal readonly string Material = material;
        internal readonly SpellFieldIndex.Site? Field = field;
        internal readonly WorldTile Tile = tile;
    }
}
