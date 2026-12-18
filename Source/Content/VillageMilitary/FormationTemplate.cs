using System;
using System.Collections.Generic;
using System.Linq;

namespace Cultiway.Content.VillageMilitary;

/// <summary>同一套阵图的三个层级，每层独立设置间距和位置。</summary>
public sealed class FormationTemplate
{
    /// <summary>同一国家内按名称保存。</summary>
    public string Name = "";
    /// <summary>依次放置士兵、小队和营。</summary>
    public FormationLayer[] Layers = [new(), new(), new()];

    /// <summary>按最高的非空层识别保存的是队、营还是团。</summary>
    internal int Rank => Array.FindLastIndex(Layers, l => l.Slots.Count > 0);

    /// <summary>从前到后、从左到右关联下级，通用格使用本图的公共下层。</summary>
    internal FormationTemplate[] Children(int level) => Layers[level].Ordered().Select(s => s.Unit ?? this).ToArray();

    /// <summary>按实际军籍编号绑定阵位。单独接管某队也保留原来所属营的图。</summary>
    internal IEnumerable<(VillageSquad squad, int b, int s, FormationTemplate camp, FormationTemplate team)>
        Bind(IEnumerable<VillageSquad> squads)
    {
        var camps = Children(2);
        int b = 0;
        foreach (var group in squads.GroupBy(s => s.BattalionId).OrderBy(g => g.Key))
        {
            var camp = b < camps.Length ? camps[b] : this;
            var teams = camp.Children(1);
            int s = 0;
            foreach (var squad in group.OrderBy(t => t.Id))
            {
                yield return (squad, b, s, camp, s < teams.Length ? teams[s] : camp);
                s++;
            }
            b++;
        }
    }

    /// <summary>只取指定层及以下，防止把父阵图嵌进自己。</summary>
    internal FormationTemplate Below(int level, string name)
    {
        var result = new FormationTemplate { Name = name };
        for (int i = 0; i <= level; i++) result.Layers[i] = Layers[i].Copy();
        return result;
    }

    /// <summary>列出一份阵图需要的士兵，空层按一份下层计算。</summary>
    internal IEnumerable<int> Demand(int level)
    {
        if (level == 0) return Layers[0].Ordered().Select(s => s.Kind);
        return Children(level).DefaultIfEmpty(this).SelectMany(t => t.Demand(level - 1));
    }

    /// <summary>重复使用同一份公共下层时按数量相乘，不展开大量重复格。</summary>
    internal int[] Counts(int level)
    {
        var counts = new int[FormationSlot.Group];
        if (level == 0)
        {
            foreach (var slot in Layers[0].Slots) counts[slot.Kind]++;
            return counts;
        }
        foreach (var group in Children(level).DefaultIfEmpty(this).GroupBy(t => t))
        {
            var child = group.Key.Counts(level - 1);
            for (int i = 1; i < counts.Length; i++) counts[i] += child[i] * group.Count();
        }
        return counts;
    }

    /// <summary>以人数最多的兵种给上级色块着色。</summary>
    internal int ColorKind(int level)
    {
        var counts = Counts(level);
        int main = Array.IndexOf(counts, counts.Max());
        return main == 0 ? FormationSlot.Group : main;
    }

    /// <summary>按国家每级人数上限列出需要补齐的队。未绘制的上级按军制重复下级。</summary>
    internal IEnumerable<(int camp, int team, int[] kinds)> Targets(KingdomMilitaryPolicy policy)
    {
        var camps = Children(2);
        int campCount = camps.Length == 0 ? policy.BattalionsPerArmy : Math.Min(policy.BattalionsPerArmy, camps.Length);
        for (int b = 0; b < campCount; b++)
        {
            var camp = camps.Length == 0 ? this : camps[b];
            var teams = camp.Children(1);
            int count = teams.Length == 0 ? policy.SquadsPerBattalion : Math.Min(policy.SquadsPerBattalion, teams.Length);
            for (int s = 0; s < count; s++)
            {
                var team = teams.Length == 0 ? camp : teams[s];
                var kinds = team.Demand(0).Take(policy.SquadSize).ToArray();
                yield return (b, s, kinds);
            }
        }
    }

    /// <summary>编辑时只修改副本。</summary>
    internal FormationTemplate Copy() => new() { Name = Name, Layers = Layers.Select(l => l.Copy()).ToArray() };

    /// <summary>避免模板名称插入富文本。</summary>
    internal bool Named() => !string.IsNullOrWhiteSpace(Name) && Name.Length <= 24 &&
        !Name.Any(c => char.IsControl(c) || c == '<' || c == '>');

    /// <summary>允许部分层级自动排列，拒绝整套空图。</summary>
    internal bool Valid() => Named() && Layers?.Length == 3 &&
        Layers.Select((layer, i) => layer != null && layer.Valid(i)).All(v => v) &&
        Rank >= 0;
}

/// <summary>一块完整阵位，只存左上角，骑兵可横放。</summary>
public struct FormationSlot
{
    /// <summary>步行人员沿用兵种编号，另设两种特殊占地和上层单位。</summary>
    internal const int Horse = 9, Cart = 10, Group = 11;
    /// <summary>横纵坐标和类型。</summary>
    public int X, Y, Kind;
    /// <summary>是否为横向骑兵。</summary>
    public bool Across;
    /// <summary>只属于当前格子的下级阵图。</summary>
    public FormationTemplate Unit;

    /// <summary>省去单兵的空字段。</summary>
    public bool ShouldSerializeUnit() => Unit != null;

    /// <summary>复制时解除与原阵位的关联。</summary>
    internal FormationSlot Copy()
    {
        var slot = this;
        slot.Unit = Unit?.Copy();
        return slot;
    }

    /// <summary>实际列数。</summary>
    internal int Width => Kind == Cart || Across ? 2 : 1;
    /// <summary>实际行数。</summary>
    internal int Height => Kind == Cart || Kind == Horse && !Across ? 2 : 1;

    /// <summary>根据真实占地优先判断骑兵、战车。</summary>
    internal static int TypeOf(SoldierPost post) => post?.Cells switch
    {
        4 => Cart, 2 => Horse, _ => (int)(post?.Branch ?? SoldierBranch.Militia)
    };

    /// <summary>检查与选框是否相交。</summary>
    internal bool Hits(int x, int y, int w, int h) => X < x + w && Y < y + h && X + Width > x && Y + Height > y;
}

/// <summary>阵位整体编辑的操作。</summary>
internal enum FormationEdit { Move, Copy, Mirror, Rotate }

/// <summary>一张最多二十四行、二十四列的阵图。</summary>
public sealed class FormationLayer
{
    /// <summary>可见范围与额外留空的格数。</summary>
    public int Columns = 12, Rows = 8, Gap;
    /// <summary>同一个人的多个格子只记录一次。</summary>
    public List<FormationSlot> Slots = new();

    /// <summary>保存、复制到另一支部队时深拷贝。</summary>
    internal FormationLayer Copy() => new() { Columns = Columns, Rows = Rows, Gap = Gap, Slots = Slots.Select(s => s.Copy()).ToList() };

    /// <summary>编辑下级只替换整个阵位，撤销记录可以复用未变的子图。</summary>
    internal FormationLayer Snapshot() => new() { Columns = Columns, Rows = Rows, Gap = Gap, Slots = new(Slots) };

    /// <summary>军籍与地图统一使用的阵位顺序。</summary>
    internal IEnumerable<FormationSlot> Ordered() => Slots.OrderBy(s => s.Y).ThenBy(s => s.X);

    /// <summary>在读档、落笔和整块变换时检查所有占格。</summary>
    internal bool Valid(int level)
    {
        if (Columns < 1 || Columns > 24 || Rows < 1 || Rows > 24 || Gap < 0 || Gap > 4 ||
            Slots == null || Slots.Count > Columns * Rows) return false;
        var occupied = new bool[Rows * Columns];
        foreach (var slot in Slots)
        {
            if (slot.Unit != null && (level == 0 || !slot.Unit.Valid() || slot.Unit.Rank != level - 1)) return false;
            if ((level == 0 ? slot.Kind < 1 || slot.Kind > FormationSlot.Cart : slot.Kind != FormationSlot.Group) ||
                slot.Across && slot.Kind != FormationSlot.Horse || slot.X < 0 || slot.Y < 0 ||
                slot.X > Columns - slot.Width || slot.Y > Rows - slot.Height) return false;
            for (int row = slot.Y; row < slot.Y + slot.Height; row++)
            for (int col = slot.X; col < slot.X + slot.Width; col++)
            {
                int index = row * Columns + col;
                if (occupied[index]) return false;
                occupied[index] = true;
            }
        }
        return true;
    }

    /// <summary>整块擦除。绘制时不可覆盖相邻的完整阵位。</summary>
    internal bool Paint(int level, int x, int y, int kind, FormationTemplate unit = null)
    {
        if (kind == 0) return Slots.RemoveAll(s => s.Hits(x, y, 1, 1)) > 0;
        if (unit != null && (level == 0 || unit.Rank != level - 1)) return false;
        Slots.Add(new FormationSlot { X = x, Y = y, Kind = kind, Unit = unit?.Copy() });
        if (Valid(level)) return true;
        Slots.RemoveAt(Slots.Count - 1);
        return false;
    }

    /// <summary>框选触及的整块阵位，围绕实际外框变换，全部合法才替换。</summary>
    internal bool Transform(int level, FormationEdit edit, int x, int y, int w, int h, int destX, int destY)
    {
        var selected = Slots.Where(s => s.Hits(x, y, w, h)).ToList();
        if (selected.Count == 0) return false;
        int left = selected.Min(s => s.X), top = selected.Min(s => s.Y);
        int right = selected.Max(s => s.X + s.Width), bottom = selected.Max(s => s.Y + s.Height);
        var next = Snapshot();
        if (edit != FormationEdit.Copy) next.Slots.RemoveAll(s => s.Hits(x, y, w, h));
        foreach (var original in selected)
        {
            var slot = edit == FormationEdit.Copy ? original.Copy() : original;
            if (edit == FormationEdit.Mirror) slot.X = left + right - original.X - original.Width;
            else if (edit == FormationEdit.Rotate)
            {
                slot.X = left + bottom - original.Y - original.Height;
                slot.Y = top + original.X - left;
                if (slot.Kind == FormationSlot.Horse) slot.Across = !original.Across;
            }
            else
            {
                slot.X += destX - left;
                slot.Y += destY - top;
            }
            next.Slots.Add(slot);
        }
        if (!next.Valid(level)) return false;
        Slots = next.Slots;
        return true;
    }
}
