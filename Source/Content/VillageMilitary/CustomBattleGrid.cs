using System;
using System.Collections.Generic;
using System.Linq;

namespace Cultiway.Content.VillageMilitary;

/// <summary>按军籍逐层展开阵图。坐标在内部从左上向右下增长，最后一次性转向地图。</summary>
internal static class CustomBattleGrid
{
    /// <summary>一个可整体平移的士兵、小队或营。</summary>
    private sealed class Block
    {
        /// <summary>个人兵种或上级整组标记。</summary>
        internal int Kind;
        /// <summary>在上级阵图中的序号，其他单位被接管后保持不变。</summary>
        internal int Index;
        /// <summary>实际占地外框。</summary>
        internal int Width, Height;
        /// <summary>成员的全部占格。</summary>
        internal readonly Dictionary<long, (int x, int y)[]> Cells = new();

        /// <summary>移动子阵，避免不同大小的单位互相覆盖。</summary>
        internal void Place(Block child, int x, int y)
        {
            foreach (var pair in child.Cells)
            {
                var cells = pair.Value;
                for (int i = 0; i < cells.Length; i++) cells[i] = (x + cells[i].x, y + cells[i].y);
                Cells.Add(pair.Key, cells);
            }
            Width = Math.Max(Width, x + child.Width);
            Height = Math.Max(Height, y + child.Height);
        }
    }

    /// <summary>只按真实兵种和文化占地生成个人方块。</summary>
    private static Block Person(VillageMilitaryData data, long id)
    {
        data.Posts.TryGetValue(id, out var post);
        var slot = new FormationSlot { Kind = FormationSlot.TypeOf(post) };
        var person = new Block { Kind = slot.Kind, Width = slot.Width, Height = slot.Height };
        var cells = new (int, int)[slot.Width * slot.Height];
        for (int i = 0; i < cells.Length; i++) cells[i] = (i % slot.Width, i / slot.Width);
        person.Cells.Add(id, cells);
        return person;
    }

    /// <summary>先按兵种与稳定顺序填入，再收去缺员留下的整行整列，余员在后方排齐。</summary>
    private static Block Assemble(FormationLayer layer, List<Block> children, bool groups)
    {
        var result = new Block { Kind = FormationSlot.Group };
        int width = groups ? children.Max(c => c.Width) : 1;
        int height = groups ? children.Max(c => c.Height) : 1;
        var buckets = children.GroupBy(c => groups ? c.Index : c.Kind).ToDictionary(g => g.Key, g => new Queue<Block>(g));
        var filled = new List<(FormationSlot slot, Block child)>();
        int index = 0;
        foreach (var slot in layer.Ordered())
        {
            if (!buckets.TryGetValue(groups ? index++ : slot.Kind, out var pool) || pool.Count == 0) continue;
            var child = pool.Dequeue();
            if (slot.Across)
            {
                child.Width = 2;
                child.Height = 1;
                child.Cells.Values.First()[1] = (1, 0);
            }
            filled.Add((slot, child));
        }

        // 去掉空白边界，保留玩家刻意留出的间隔。
        if (filled.Count > 0)
        {
            int left = filled.Min(p => p.slot.X), top = filled.Min(p => p.slot.Y);
            int[] Compact(int count, bool horizontal)
            {
                var offsets = new int[count];
                if (filled.Count == layer.Slots.Count) return offsets;
                for (int i = 0; i < count - 1; i++)
                {
                    bool Covers(FormationSlot s) => horizontal ? i >= s.X && i < s.X + s.Width : i >= s.Y && i < s.Y + s.Height;
                    offsets[i + 1] = offsets[i] + (layer.Slots.Any(Covers) && !filled.Any(p => Covers(p.slot)) ? 1 : 0);
                }
                return offsets;
            }
            var xs = Compact(layer.Columns, true);
            var ys = Compact(layer.Rows, false);
            foreach (var (slot, child) in filled)
                result.Place(child, (slot.X - left - xs[slot.X] + xs[left]) * (width + layer.Gap),
                    (slot.Y - top - ys[slot.Y] + ys[top]) * (height + layer.Gap));
        }

        // 未指定的层级也按实有人数自动成行，未匹配的士兵仍随队行动。
        var rest = children.Where(c => !result.Cells.ContainsKey(c.Cells.Keys.First())).ToList();
        int limit = Math.Max(result.Width, (int)Math.Ceiling(Math.Sqrt(rest.Sum(c => (double)c.Width * c.Height) * 2)));
        int x = 0, y = result.Height == 0 ? 0 : result.Height + layer.Gap;
        foreach (var child in rest)
        {
            if (x > 0 && x + child.Width > limit)
            {
                x = 0;
                y = result.Height + layer.Gap;
            }
            result.Place(child, x, y);
            x += child.Width + layer.Gap;
        }
        return result;
    }

    /// <summary>按队、营、整军依次拼合，统一输出面朝地图上方的相对坐标。</summary>
    internal static bool Pack(VillageMilitaryData data, IEnumerable<VillageSquad> teams, FormationTemplate template,
        int level, Dictionary<long, (int x, int y)[]> grid)
    {
        grid.Clear();
        var battalions = new List<Block>();
        var selected = new HashSet<VillageSquad>(teams.Where(s => s.Members.Count > 0));
        foreach (var group in template.Bind(data.Squads).Where(t => selected.Contains(t.squad)).GroupBy(t => t.b))
        {
            var squads = new List<Block>();
            foreach (var entry in group)
            {
                var people = entry.squad.Members.OrderBy(m => m.Value).ThenBy(m => m.Key).Select(m => Person(data, m.Key)).ToList();
                var block = Assemble(entry.team.Layers[0], people, false);
                block.Index = entry.s;
                squads.Add(block);
            }
            var battalion = level == 0 ? squads.Single() : Assemble(group.First().camp.Layers[1], squads, true);
            battalion.Index = group.Key;
            battalions.Add(battalion);
        }
        if (battalions.Count == 0) return false;
        var army = level < 2 ? battalions.Single() : Assemble(template.Layers[2], battalions, true);
        foreach (var pair in army.Cells)
        {
            var cells = pair.Value;
            for (int i = 0; i < cells.Length; i++) cells[i].y = -cells[i].y;
            grid.Add(pair.Key, cells);
        }
        return true;
    }
}
