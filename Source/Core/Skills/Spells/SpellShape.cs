using System.Collections.Generic;
using UnityEngine;

namespace Cultiway.Core.Skills.Spells;

/// <summary>形态在某个时刻的值。Z 是离地高度，尺寸沿本地三个方向分别增长。</summary>
public readonly struct SpellFrame(Vector3 position, Vector2 forward, Vector3 size, float age, float progress, int seed,
    Vector3 velocity = default, Vector3 aim = default, float landedAge = -1f, Vector3? contactSize = null,
    bool movingPreparation = false, bool behind = false, bool inRing = false, int tension = 0)
{
    /// <summary>短促、平常或蓄力的姿态。</summary>
    internal int Tension { get; } = tension;
    public Vector3 Position { get; } = position;
    public Vector2 Forward { get; } = forward;
    public Vector3 Size { get; } = size;
    public Vector3 ContactSize { get; } = contactSize ?? size;
    public float Age { get; } = age;
    public float Progress { get; } = progress;
    public int Seed { get; } = seed;
    public Vector3 Velocity { get; } = velocity;
    public Vector3 Aim { get; } = aim;
    public float LandedAge { get; } = landedAge;
    internal bool MovingPreparation { get; } = movingPreparation;
    internal bool Behind { get; } = behind;
    internal bool InRing { get; } = inRing;
    /// <summary>以真实横截面折算落点作用，投射体与爆发可使用不同原始半径。</summary>
    public float ImpactRadius(float basis) => basis * SpellScale.Horizontal(ContactSize);

    /// <summary>画稿沿实际最大轴选择纹路密度。已经缩小的部分不重复乘原始倍率。</summary>
    public float DetailScale => Mathf.Max(Size.x, Mathf.Max(Size.y, Size.z));

    public Vector2 Side => new(-Forward.y, Forward.x);

    /// <summary>将局部的横向、前向和竖向位置放入世界。</summary>
    public Vector3 Point(Vector3 local) =>
        Position + (Vector3)(Side * local.x + Forward * local.y) + Vector3.forward * local.z;
}

/// <summary>按形态实际轮廓绘图所需的世界坐标画笔。</summary>
public interface ISpellBrush
{
    void Disc(Vector3 centre, Vector2 radius, string color, float alpha = 1f);
    void Line(Vector3 from, Vector3 to, float width, string color, float alpha = 1f);
}

/// <summary>在原有主体上按当前轮廓绘制材质细节。</summary>
internal interface ISpellDetailBrush
{
    /// <summary>以本拍法体姿态投影。预备期的显形比例与飞行进度相互独立。</summary>
    void PaintShadow(in SpellFrame frame, SpellRecipe recipe, float formed);

    /// <summary>共用当前帧的真实姿态、结构和材质。</summary>
    void PaintMaterial(in SpellFrame frame, SpellRecipe recipe, bool preparing);
}

/// <summary>基础法术只定义空间形状以及各尺寸各阶段的画法。</summary>
public abstract class SpellShape
{
    /// <summary>作用带中心相对阵位的前向距离。自动瞄准与演武布景共用，主动点地时保留原坐标。</summary>
    public virtual float ContactOffset(Vector3 size) => 0f;
    public abstract SpellVolume Measure(in SpellFrame frame);

    /// <summary>后招元素依附在本拍承力的部位。普通飞行物沿原轮廓取样，暂时没有落脚点时停画。</summary>
    internal virtual SpellVolume? Ornament(in SpellFrame frame, ISpellBrush brush) => Measure(frame);

    public abstract void Draw(in SpellFrame frame, ISpellBrush brush);
    public virtual void DrawPreparation(in SpellFrame frame, ISpellBrush brush) { }
    public virtual void DrawFeedback(in SpellFrame frame, in SpellEvent result, ISpellBrush brush) { }
}

/// <summary>当前形态的有向长方体或椭球。绘制和接触使用同一份尺寸和朝向。</summary>
public readonly struct SpellVolume(Vector3 centre, Vector3 half, Vector2 forward, bool round)
{
    public Vector3 Centre { get; } = centre;
    public Vector3 Half { get; } = half;
    public Vector2 Forward { get; } = forward;
    public bool Round { get; } = round;
    public float Reach => Mathf.Sqrt(Half.x * Half.x + Half.y * Half.y);
    public float Bottom => Centre.z - Half.z;

    /// <summary>根据作用体的实际朝向取地图外包，给地面分片和空中扫掠共用。</summary>
    internal Vector2 Extent(float extra)
    {
        float x = Mathf.Abs(Forward.x), y = Mathf.Abs(Forward.y);
        return new Vector2(y * (Half.x + extra) + x * (Half.y + extra),
            x * (Half.x + extra) + y * (Half.y + extra));
    }

    internal static Rect SweepBounds(in SpellVolume first, in SpellVolume last, Vector3 travel, float extra)
    {
        if (first.Forward.sqrMagnitude < .99999f || last.Forward.sqrMagnitude < .99999f)
            return Rect.MinMaxRect(-1e15f, -1e15f, 1e15f, 1e15f);
        Vector2 a = first.Centre, b = first.Centre + travel, c = last.Centre;
        Vector2 left = first.Extent(extra + .001f), right = last.Extent(extra + .001f);
        Vector2 low = Vector2.Min(Vector2.Min(a, b) - left, c - right);
        Vector2 high = Vector2.Max(Vector2.Max(a, b) + left, c + right);
        return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
    }

    /// <summary>用一致的局部坐标给装饰取环绕位置。长方体在边线上取样。</summary>
    public Vector3 Rim(float angle, float height, float padding = 1f)
    {
        float side = Mathf.Cos(angle), ahead = Mathf.Sin(angle);
        float norm = Round ? Mathf.Sqrt(Mathf.Max(0f, 1f - height * height)) :
            1f / Mathf.Max(Mathf.Abs(side), Mathf.Abs(ahead));
        return Centre + (Vector3)(new Vector2(-Forward.y, Forward.x) * (side * Half.x * norm * padding) +
            Forward * (ahead * Half.y * norm * padding)) + Vector3.forward * (Half.z * height);
    }

    /// <summary>求沿线移动的小物体与扩展轮廓的首次接触。</summary>
    public bool SweepPoint(Vector3 from, Vector3 to, float radius, out float at)
    {
        Vector3 start = Local(from - Centre), end = Local(to - Centre);
        Vector3 extent = Half + Vector3.one * radius;
        if (Round)
        {
            Vector3 position = Divide(start, extent), delta = Divide(end - start, extent);
            float offset = position.sqrMagnitude - 1f;
            at = 0f;
            if (offset <= 0f) return true;
            float length = delta.sqrMagnitude, projection = Vector3.Dot(position, delta);
            float discriminant = projection * projection - length * offset;
            if (length <= 1e-8f || discriminant < 0f) return false;
            at = (-projection - Mathf.Sqrt(discriminant)) / length;
            return at >= 0f && at <= 1f;
        }

        at = 0f;
        float until = 1f;
        return Clip(start.x, end.x, extent.x, ref at, ref until) &&
               Clip(start.y, end.y, extent.y, ref at, ref until) &&
               Clip(start.z, end.z, extent.z, ref at, ref until);
    }

    private Vector3 Local(Vector3 value) => new(Vector2.Dot(value, new Vector2(-Forward.y, Forward.x)),
        Vector2.Dot(value, Forward), value.z);

    private static Vector3 Divide(Vector3 value, Vector3 extent) =>
        new(value.x / extent.x, value.y / extent.y, value.z / extent.z);

    private static bool Clip(float from, float to, float extent, ref float enter, ref float exit)
    {
        float delta = to - from;
        if (Mathf.Abs(delta) < 1e-6f) return Mathf.Abs(from) <= extent;
        float first = (-extent - from) / delta, second = (extent - from) / delta;
        enter = Mathf.Max(enter, Mathf.Min(first, second));
        exit = Mathf.Min(exit, Mathf.Max(first, second));
        return enter <= exit;
    }
}

/// <summary>一次实际作用的地面轮廓、传播起点和可选的中空半径。</summary>
public readonly struct SpellGroundFootprint(SpellVolume volume, Vector2 source, float inner = 0f,
    float arc = 360f, IReadOnlyCollection<Vector2Int> cells = null,
    IReadOnlyList<SpellGroundFootprint> pieces = null)
{
    public SpellVolume Volume { get; } = volume;
    public Vector2 Source { get; } = source;
    public float Inner { get; } = inner;
    /// <summary>从传播起点看过去的有效开角。</summary>
    public float Arc { get; } = arc;
    /// <summary>上一拍已经生效的地格。后招仍须检查当前地形。</summary>
    internal IReadOnlyCollection<Vector2Int> Cells { get; } = cells;

    /// <summary>分片各自保留传播起点和有效地格。总范围只用于粗查。</summary>
    internal IReadOnlyList<SpellGroundFootprint> Pieces { get; } = pieces;

    internal static SpellGroundFootprint Combine(List<SpellGroundFootprint> areas)
    {
        var pieces = new List<SpellGroundFootprint>(areas.Count);
        foreach (var area in areas)
        {
            if (area.Pieces == null) Add(area);
            else foreach (var piece in area.Pieces) Add(piece);
        }
        if (pieces.Count == 1) return pieces[0];
        Vector2 low = Vector2.one * float.PositiveInfinity;
        Vector2 high = Vector2.one * float.NegativeInfinity;
        foreach (var piece in pieces)
        {
            var volume = piece.Volume;
            Vector2 centre = volume.Centre;
            Vector2 extent = volume.Extent(0f);
            low = Vector2.Min(low, centre - extent);
            high = Vector2.Max(high, centre + extent);
        }
        Vector2 half = (high - low) * .5f;
        return new SpellGroundFootprint(new SpellVolume((low + high) * .5f,
            new Vector3(half.y, half.x, .04f), Vector2.right, false), pieces[0].Source,
            pieces: pieces.AsReadOnly());

        void Add(in SpellGroundFootprint area)
        {
            foreach (var piece in pieces)
                if (piece.SameOutline(area) && (ReferenceEquals(piece.Cells, area.Cells) ||
                    piece.Cells is HashSet<Vector2Int> cells && area.Cells != null && cells.SetEquals(area.Cells))) return;
            pieces.Add(area);
        }
    }

    /// <summary>地表实变只传成功格。分片分别取交集，跨片空白不能被总包围框填平。</summary>
    internal SpellGroundFootprint ChangedCells(HashSet<Vector2Int> cells)
    {
        if (Pieces == null) return new(Volume, Source, Inner, Arc, cells);
        var changed = new List<SpellGroundFootprint>();
        foreach (var piece in Pieces)
        {
            var intersection = new HashSet<Vector2Int>();
            if (piece.Cells != null)
            {
                foreach (var cell in piece.Cells)
                    if (cells.Contains(cell)) intersection.Add(cell);
            }
            if (intersection.Count > 0) changed.Add(piece.ChangedCells(intersection));
        }
        return changed.Count > 0 ? Combine(changed) : new(Volume, Source, Inner, Arc, cells);
    }

    internal SpellGroundFootprint WithVolume(in SpellVolume next, float hole) => new(next, Source, hole, Arc, Cells);

    /// <summary>同一记地面作用可以有多笔分别结算的伤害。</summary>
    internal bool SameArea(in SpellGroundFootprint other) => SameOutline(other) &&
        ReferenceEquals(Cells, other.Cells) && ReferenceEquals(Pieces, other.Pieces);

    private bool SameOutline(in SpellGroundFootprint other) => Source == other.Source && Inner == other.Inner &&
        Volume.Centre == other.Volume.Centre && Volume.Half == other.Volume.Half &&
        Volume.Forward == other.Volume.Forward && Volume.Round == other.Volume.Round && Arc == other.Arc;

    /// <summary>把已经确认的圆形落区交给地面后招。</summary>
    public static SpellGroundFootprint Circle(Vector2 centre, float radius, Vector2 forward = default) =>
        new(new SpellVolume(centre, new Vector3(radius, radius, .04f),
            forward.sqrMagnitude > .0001f ? forward.normalized : Vector2.right, true), centre);

    /// <summary>从真实器口和角度交出扇形地面范围。</summary>
    public static SpellGroundFootprint Sector(Vector2 origin, float reach, Vector2 direction, float angle) =>
        new(new SpellVolume(origin, new Vector3(reach, reach, .04f), direction, true), origin, arc: angle);

    /// <summary>保留已经裁短的实际扫击区和传播来向。</summary>
    public static SpellGroundFootprint Strip(Vector2 from, Vector2 to, float halfWidth)
    {
        Vector2 offset = to - from;
        return new SpellGroundFootprint(new SpellVolume(Vector2.Lerp(from, to, .5f),
            new Vector3(halfWidth, offset.magnitude * .5f, .04f), offset.normalized, false), from);
    }
}

/// <summary>一种视觉属性的共同画法。可在任何基础形态的轮廓上绘制。</summary>
public delegate void SpellDecoration(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush);
