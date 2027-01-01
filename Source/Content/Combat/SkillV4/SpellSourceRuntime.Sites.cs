using System.Collections.Generic;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.SkillV4;

internal sealed partial class SpellSourceRuntime
{
    /// <summary>预检只问能否借到第一口。和正式施放共用取点、墙面、阵营与当地物质，不收费或持有出口。</summary>
    internal static bool CanDrawFrom(SpellRecipe recipe, Vector2 aim, SpellFieldIndex fields, in SpellFieldIndex.Search search)
        => recipe.Source?.Kind != SpellSourceKind.Borrow ||
            Candidates(search, fields, aim, recipe.Source, recipe.Material, null);

    /// <summary>有效法域优先，再查指向附近的实地。主图与洞天都只访问局部格。</summary>
    private static bool Candidates(in SpellFieldIndex.Search search, SpellFieldIndex fields, Vector2 focus,
        SpellSource source, string requested, List<SiteCandidate> output)
    {
        if (!search.Open) return false;
        bool imprint = source.Kind == SpellSourceKind.Imprint;
        float radius = imprint ? 1.1f : Min(7.5f, Max(3f, source.Reach));
        var areas = output == null ? null : new List<SpellFieldIndex.Site>();
        HashSet<Vector2Int> used = null;
        if (fields.Collect(search, focus, radius, imprint ? null : requested, source.Adaptive, areas))
        {
            if (output == null) return true;
            used = new();
            foreach (var site in areas)
                if (used.Add(Vector2Int.FloorToInt(site.Point)))
                    output.Add(new SiteCandidate(site.Point, site.Material, site, null));
        }
        if (imprint || search.Local == null && !BorrowedMatter.Supports(requested)) return output?.Count > 0;
        int reach = CeilToInt(radius);
        var origin = Vector2Int.FloorToInt(focus);
        for (int y = origin.y - reach; y <= origin.y + reach; y++)
        for (int x = origin.x - reach; x <= origin.x + reach; x++)
        {
            Vector2 point = new(x + .5f, y + .5f);
            var cell = new Vector2Int(x, y);
            if ((point - focus).sqrMagnitude > radius * radius || used?.Contains(cell) == true) continue;
            WorldTile tile = null;
            string material;
            if (search.Local is { } scene)
            {
                material = BorrowedMatter.Medium(scene, cell, requested);
                if (material == null) continue;
            }
            else
            {
                tile = World.world.GetTile(x, y);
                if (!search.Allows(tile) || tile.Type.block || tile.top_type?.wall == true) continue;
                material = BorrowedMatter.Medium(tile, requested);
                if (material == null) continue;
            }
            if (output == null) return true;
            output.Add(new SiteCandidate(point, material, null, tile));
        }
        return output?.Count > 0;
    }

    /// <summary>仅受理和换拍时分配出口，不缓存上一次预检的地形。</summary>
    private void FindSites(Group group, float now)
    {
        Binding b = group.Binding;
        bool imprint = group.Source.Kind == SpellSourceKind.Imprint;
        Vector2 focus = group.Aim.Target;
        var candidates = new List<SiteCandidate>();
        if (!Candidates(new SpellFieldIndex.Search(world, b.Permission), world.Fields, focus, group.Source, group.Material, candidates))
            return;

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
