using System;
using System.Collections.Generic;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Core.Performance;
using Cultiway.Core.Visuals.WorldEffects;
using UnityEngine;
using PixelFx;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>由暗边、本色、亮面、高光、亮芯和离体碎屑组成的色阶。不参与元素结算。</summary>
internal readonly struct Pigment(string edge, string basis, string mid, string lit, string core, string fleck)
{
    /// <summary>依次为暗边、底色、主体、亮面、亮芯、离体碎屑。</summary>
    internal readonly string Edge = edge;
    internal readonly string Base = basis;
    internal readonly string Mid = mid;
    internal readonly string Lit = lit;
    internal readonly string Core = core;
    internal readonly string Fleck = fleck;

    /// <summary>同一色阶可用于实体、表面、流线和接触。</summary>
    internal static readonly Pigment
        WildBough = new("#22343a","#27543f","#659854","#c7df77","#faffd7","#91d38a"),
        Rain = new("#153356", "#194980", "#237eaa", "#5dd0d7", "#eefff5", "#b7eee1"),
        Moon = new("#121b38", "#282446", "#484377", "#817ed9", "#dcfaff", "#bea2ec"),
        Steel = new("#242041", "#413a89", "#7973ec", "#b8ccff", "#fffdf2", "#9be3ff"),
        Jade = new("#103256", "#105589", "#169cbd", "#5ff4e0", "#f2fff9", "#a3ffff"),
        Rock = new("#362a33", "#55404a", "#896051", "#b9845b", "#f2c58b", "#d7a678"),
        Bronze = new("#39243a", "#763f35", "#ad622d", "#f6b642", "#fff5b0", "#ffda62"),
        Glass = new("#174259", "#176683", "#3597aa", "#81ede5", "#edfff8", "#cefff8"),
        Arc = new("#39215e", "#593ab4", "#6a70e6", "#6bdeff", "#f1ffff", "#a4a2ff"),
        Flame = new("#832434", "#c03122", "#f66317", "#ffb522", "#fff6a3", "#ffda42"),
        Spirit = new("#153f54", "#227e8e", "#40c3bd", "#90ffde", "#ffffca", "#cefff8");
}

/// <summary>手中原件在世界里的像素和长轴。采样后不再保存物品、人物或贴图对象。</summary>
internal readonly struct InkToken(PixelImage image,float angle,int parts=0,InkPattern edge=null)
{
    internal readonly PixelImage Image=image;
    internal readonly float Angle=angle;
    internal readonly int Parts=parts;
    /// <summary>器物分件可把自己的笔法交给另一副握点。只允许登记时确定的笔画，不能捕获当事人。</summary>
    internal readonly InkPattern Edge=edge;
}

/// <summary>按真实投影给出局部原点和两条半轴或路径。时长用本场秒数，进度由动作给出。</summary>
internal readonly struct InkPose(Vector2 at, Vector2 x, Vector2 y, float time, float phase, float scale, int seed, Vector2 extrusion = default, OutletMotion motion = default, bool behind = false, float actionAge = -1, InkMotion flow = default, float? ground = null, float working = 0, bool night = false, Vector2 section = default, InkPath path = null, int contents = 0, int tension = 0, InkToken token = default, Vector2 stroke = default, InkFormation formation = null, int removed = 0,
    AspectState aspect = default, bool invoked = false)
{
    /// <summary>随身凭据刚刚确实生效。</summary>
    internal readonly bool Invoked = invoked;
    /// <summary>当前常驻形体的阶段和归属。施法本身不靠画面判定资格。</summary>
    internal readonly AspectState Aspect = aspect;
    /// <summary>这次实作所凭的原件。</summary>
    internal readonly InkToken Token=token;
    /// <summary>力点相对施术者脚点的位移。近身取掌、尾或锋端，交割取实际出让处。</summary>
    internal readonly Vector2 Stroke=stroke;
    /// <summary>本次动作的张力。</summary>
    internal readonly int Tension=tension;
    /// <summary>落阵时实收的成分标志。沿用本阵的冻结值，工作线程不查人物。</summary>
    internal readonly int Contents = contents;
    /// <summary>这一拍实际解除的层数。持续时间和供养余量不能拿来充作层数。</summary>
    internal readonly int Removed = removed;
    /// <summary>本拍冻结的来路，只有带长尾的法体提供。</summary>
    internal readonly InkPath Path = path;
    /// <summary>本次主阵的在场快照。只交给同一拍的合相，不带入尾迹。</summary>
    internal readonly InkFormation Formation = formation;
    /// <summary>实体在地面的纵深半径与投影后的高度半径，横向半径由侧轴提供。</summary>
    internal readonly Vector2 Section = section;
    /// <summary>已经投影的画稿仍保留真实落脚点。</summary>
    internal readonly float Ground = ground ?? at.y;
    /// <summary>本命物交给实作的比例。</summary>
    internal readonly float Working = working;
    /// <summary>由所属场景采集的夜幕标记。</summary>
    internal readonly bool Night = night;
    /// <summary>投影中心或首端。</summary>
    internal readonly Vector2 At = at;
    /// <summary>横向半轴或首尾位移。</summary>
    internal readonly Vector2 X = x;
    /// <summary>纵向半轴或流体横截面。</summary>
    internal readonly Vector2 Y = y;
    /// <summary>自本阶段开始的本场秒数。</summary>
    internal readonly float Time = time;
    /// <summary>由真实动作决定的角度或进度。</summary>
    internal readonly float Phase = phase;
    /// <summary>近景发力后经过的本场秒数。负数表示没有动作。</summary>
    internal readonly float ActionAge = actionAge;
    /// <summary>近景姿态由本场人物提供。普通法术保持零值。</summary>
    internal readonly InkMotion Flow = flow;
    /// <summary>材质细节的参照尺度。</summary>
    internal readonly float Scale = scale;
    /// <summary>跨帧不变的实例种子。</summary>
    internal readonly int Seed = seed;
    /// <summary>有厚度的立体端面从背面到正面的投影位移。</summary>
    internal readonly Vector2 Extrusion = extrusion;
    /// <summary>出口运动由载体给出，不从术名推测。</summary>
    internal readonly OutletMotion Motion = motion;
    /// <summary>绕身法体经过人物背面时，主体与尾迹一起退到后层。</summary>
    internal readonly bool Behind = behind;

    /// <summary>地面与离地部分共用原版高度投影。</summary>
    internal static Vector2 Project(Vector3 point) => new(point.x, point.y + point.z * WorldSpellBrush.HeightProjection);

    /// <summary>沿主轴和侧轴取点。形体已经包含尺寸，纹理不能再扩大边界。</summary>
    internal Vector2 Point(float along, float side) => At + X * along + Y * side;
}

/// <summary>每种笔法只读取数值，按顺序写入自有缓冲。不得捕获世界、相机、人物或画布。</summary>
internal delegate void InkPattern(InkLines lines, in InkPose pose, in Pigment pigment);

/// <summary>一次形体采样的笔画，位置和大小均使用地块。</summary>
internal sealed class InkLines
{
    /// <summary>点、线或三角切面。地面笔画进入人物后的画层。</summary>
    internal readonly struct Mark(Vector2 a, Vector2 b, Vector2 c, string color, float alpha, float width, bool rear, PixelImage image = null)
    {
        /// <summary>整片图案与线面共用原笔序，工作线程只传递已冻结的图案。</summary>
        internal readonly PixelImage Image = image;
        internal readonly Vector2 A = a;
        internal readonly Vector2 B = b;
        internal readonly Vector2 C = c;
        internal readonly string Color = color;
        internal readonly float Alpha = alpha;
        internal readonly float Width = width;
        internal readonly bool Rear = rear;

        /// <summary>在游戏线程将世界笔画投到指定画布，法术和兵器共用同一像素尺度。</summary>
        /// <param name="layer">所属场地的前景或背层。</param>
        /// <param name="corner">画布左上角在场内的位置。</param>
        /// <param name="density">每格像素数。</param>
        internal void Draw(PixelWorldCanvas layer, Vector2 corner, float density)
        {
            Vector2 Pixel(Vector2 point) => new((point.x - corner.x) * density, (corner.y - point.y) * density);
            if (Image != null) layer.Picture(Image, Pixel(A), B * density, C.x, Alpha, C.y);
            else if (Width == 0) layer.Disc(Pixel(A), B.x * density, B.y * density, Color, Alpha);
            else if (Width > 0) layer.Bar(Pixel(A), Pixel(B), Width * density * .5f, Color, Alpha);
            else layer.Triangle(Pixel(A), Pixel(B), Pixel(C), Color, Alpha);
        }
    }

    /// <summary>通常一份短笔不需要在工作线程上扩容。</summary>
    internal const int InitialMarks = 64;
    /// <summary>仅当前工作片段可写。</summary>
    internal readonly List<Mark> Marks = new(InitialMarks);
    /// <summary>只淡出本次绘制的部分。保留各片的先后、分层与原有透明度。</summary>
    internal void FadeFrom(int start, float opacity)
    {
        for (int i = start; i < Marks.Count; i++)
        {
            var m = Marks[i];
            Marks[i] = new Mark(m.A, m.B, m.C, m.Color, m.Alpha * opacity, m.Width, m.Rear, m.Image);
        }
    }

    /// <summary>零到一的纹理密度，主体和碰撞位置不随它改变。</summary>
    internal float Detail;
    /// <summary>同组笔画的落脚位置。</summary>
    internal float Ground;

    /// <summary>只为需要交错的画稿记落脚线，普通笔画不扩容。</summary>
    private List<(int First, float Offset, int Plane)> parts;
    private List<WorldPlane> surfaces;

    /// <summary>后续前景笔画共用这个支点。偏移取地图纵坐标，抬高的部分不参与。</summary>
    internal void Part(float offset)=>Part(offset,0);

    /// <summary>平行地面的器面按本笔所在位置判断前后。传入画面相对地脚的抬高量，器面本身再宽也不取远沿或近沿代替整面。</summary>
    internal void Deck(float lift)
    {
        surfaces??=new(4);
        surfaces.Add(WorldPlane.Floor.Closer(lift));
        Part(0,surfaces.Count);
    }

    /// <summary>同一整片及其花纹沿两根真实半轴恢复深度。只在需要斜面时保存平面，普通落脚点不另建表。</summary>
    internal void Sheet(Vector3 centre,Vector3 across,Vector3 rise,float nearer=0)
    {
        surfaces??=new(4);
        surfaces.Add(WorldPlane.Panel(centre,across,rise,WorldSpellBrush.HeightProjection).Closer(nearer));
        Part(0,surfaces.Count);
    }

    private void Part(float offset,int plane)
    {
        parts ??= new(16);
        int last = parts.Count - 1;
        if (last >= 0 && parts[last].First == Marks.Count) parts[last] = (Marks.Count, offset,plane);
        else parts.Add((Marks.Count, offset,plane));
    }

    /// <summary>按顺序切换部件，一片内部只留笔锋所需的极薄间隔。</summary>
    internal void BindPart(PixelWorldCanvas layer, int index, ref int next, float bias = 0)
    {
        if (parts == null || next >= parts.Count || parts[next].First != index) return;
        var part=parts[next++];
        int end = next < parts.Count ? parts[next].First : Marks.Count;
        WorldPlane plane=part.Plane>0?surfaces[part.Plane-1].Closer(-bias):WorldPlane.Upright(Ground+part.Offset+bias);
        layer.Bind(plane,end-index);
    }

    /// <summary>按同一地脚追加前后两组笔触，已有的贴地笔画仍使用自己的落点。</summary>
    internal void Append(PixelWorldCanvas front,PixelWorldCanvas back,Vector2 corner,float density,float foot)
    {
        // 以前后两侧的脚点形成极薄的绕身空间，仍能被附近人物和建筑逐处挡住。
        back.Bind(WorldPlane.Upright(foot + .08f), Marks.Count);
        front.Bind(WorldPlane.Upright(foot - .08f), Marks.Count);
        int next = 0;
        for (int i = 0; i < Marks.Count; i++)
        {
            BindPart(front, i, ref next, foot-Ground-.08f);
            var mark = Marks[i];
            mark.Draw(mark.Rear ? back : front, corner, density);
        }
    }

    /// <summary>单独持有的门、器物画布以自身落点为原点。统一转换地格和像素，保留分件落脚线。</summary>
    internal void Submit(PixelWorldCanvas canvas, Vector2 centre, float density)
    {
        int part = 0;
        canvas.Clear();
        for (int i = 0; i < Marks.Count; i++)
        {
            BindPart(canvas, i, ref part);
            Marks[i].Draw(canvas, centre, density);
        }
        canvas.Publish();
    }

    /// <summary>串行复核时，挂点也必须相同。</summary>
    internal bool SameParts(InkLines other)
    {
        int count = parts?.Count ?? 0;
        if (count != (other.parts?.Count ?? 0)) return false;
        for (int i = 0; i < count; i++) if (parts[i] != other.parts[i]) return false;
        int sheets=surfaces?.Count??0;
        if(sheets!=(other.surfaces?.Count??0))return false;
        for(int i=0;i<sheets;i++)if(!surfaces[i].Equals(other.surfaces[i]))return false;
        return true;
    }

    /// <summary>只记这次真正用过的空间。分层和斜面也会在工人落笔时扩容。</summary>
    internal (int Marks, int Parts, int Planes) Usage => (Marks.Count, parts?.Count ?? 0, surfaces?.Count ?? 0);

    /// <summary>在派工前为上一拍已经出现过的笔势留出空间。超过预计的部分仍照常画完。</summary>
    internal void Reserve(int strokes, int layers, int planes)
    {
        if (strokes > Marks.Capacity) Marks.Capacity = Mathf.NextPowerOfTwo(strokes);
        if (layers > 0)
        {
            parts ??= new(16);
            if (layers > parts.Capacity) parts.Capacity = Mathf.NextPowerOfTwo(layers);
        }
        if (planes > 0)
        {
            surfaces ??= new(4);
            if (planes > surfaces.Capacity) surfaces.Capacity = Mathf.NextPowerOfTwo(planes);
        }
    }

    /// <summary>复用画稿前一并撤去上次的落脚点。</summary>
    internal void Clear()
    {
        Marks.Clear();
        parts?.Clear();
        surfaces?.Clear();
    }

    /// <summary>有暗边、纹理和镂空的一个活动部件只占一笔。负宽表示横向翻面。落脚偏移只改变遮挡，单位是地格，向北为正。</summary>
    internal void Picture(PixelImage image, Vector2 at, float width, float turn, float alpha, bool rear = false, float footOffset = 0)
    {
        if (alpha <= .01f || Mathf.Abs(width) < .01f) return;
        Vector2 size = new(width, Mathf.Abs(width) * image.Height / image.Width);
        Marks.Add(new Mark(at, size, new Vector2(turn, footOffset), null, alpha, 0, rear, image));
    }

    /// <summary>原画朝上，从根到梢装配。投影缩短时仍保留横截面和真实落脚位置。</summary>
    internal void Between(PixelImage piece, Vector2 root, Vector2 tip, float width, float alpha,
        float footOffset = 0, bool rear = false)
    {
        Vector2 axis = tip - root;
        float length = axis.magnitude;
        if (length < .016f || Mathf.Abs(width) < .016f || alpha <= .01f) return;
        Marks.Add(new((root + tip) * .5f, new(width, length), new(Mathf.Atan2(-axis.x, axis.y), footOffset),
            null, alpha, 0, rear, piece));
    }

    /// <summary>画椭圆，宽高为半径。</summary>
    internal void Spot(Vector2 at, float radius, string color, float alpha = 1f, bool rear = false, float flat = 1f)
    {
        if (radius > 0 && alpha > .01f)
            Marks.Add(new(at, new(radius, radius * flat), default, color, alpha, 0, rear));
    }

    /// <summary>只在绘制时保证亮芯至少有一个可辨认的像素。</summary>
    internal void Line(Vector2 a, Vector2 b, float width, string color, float alpha = 1f, bool rear = false)
    {
        if (alpha > .01f && width > 0) Marks.Add(new(a, b, default, color, alpha, Math.Max(.075f, width), rear));
    }

    /// <summary>实色或透光切面。</summary>
    internal void Face(Vector2 a, Vector2 b, Vector2 c, string color, float alpha = 1f, bool rear = false)
    {
        if (alpha > .01f) Marks.Add(new(a, b, c, color, alpha, -1f, rear));
    }
}

/// <summary>画层归各自的施放，取景和提交只在游戏线程执行。</summary>
internal interface IInkTarget
{
    /// <summary>取本场画框内的细节比例。</summary>
    bool Visible(SpellInkBatch batch, in InkPose pose, float margin, out float detail);
    /// <summary>按原提交顺序画出已经汇合的笔画。</summary>
    void Apply(InkLines lines);
}

/// <summary>每个战场各自收集可见画稿。小批直接算，大批用现有工作池。提交前已汇合，禁止跨世界留队。</summary>
internal sealed partial class SpellInkBatch
{
    /// <summary>工作线程只接收这份输入和独占的输出。</summary>
    private readonly struct Sample(InkPattern pattern, InkPose pose, Pigment color, bool decoration)
    {
        internal readonly bool Decoration = decoration;
        internal readonly InkPattern Pattern = pattern;
        internal readonly InkPose Pose = pose;
        internal readonly Pigment Color = color;
    }
    /// <summary>输入、输出和仅主线程使用的归属分开保存。</summary>
    private readonly List<Sample> samples = new();
    /// <summary>前一拍已提交的笔画空间，按同场峰值复用。</summary>
    private readonly List<InkLines> results = new();
    /// <summary>只有主线程合并时才读取画层。</summary>
    private readonly List<IInkTarget> targets = new();

    /// <summary>只统计同一世界、同一步、同一小区内的附加纹理。主体和真实预警不占用此额度。</summary>
    private readonly Dictionary<Vector2Int, int> density = new();
    /// <summary>可裁减的纹理独立计数，镜头和细节等级不能改变接触余势的登记。</summary>
    private readonly Dictionary<Vector2Int, int> textures = new();

    /// <summary>减少人群密处的装饰。结果不回写施放或人物。</summary>
    internal bool Crowded(Vector3 point, int limit) => Crowded(density, point, limit);

    private static bool Crowded(Dictionary<Vector2Int, int> counts, Vector3 point, int limit)
    {
        var cell = Vector2Int.FloorToInt((Vector2)point / 5f);
        counts.TryGetValue(cell, out int load);
        counts[cell] = load + 1;
        return load >= limit;
    }

    /// <summary>只有当前场地的画面可关闭，演武、主图和其它场地互不影响。</summary>
    internal bool Enabled = true;

    private SpellInkView view;
    private int work, extras, omitted;

    /// <summary>本场所有笔画共用同一拍的相机。</summary>
    internal bool InView(in InkPose p, Vector2 offset, float margin, out float detail) =>
        view.InView(p, offset, margin, out detail);

    /// <summary>附加纹理按本场独立限额提交，主体、预警和已确认的接触永不走此限额。</summary>
    internal const int ExtraLimit = 64, ExtraMarks = 1536;
    /// <summary>场次忙时最多保留的空画稿数，超过的照常绘制并随本拍回收。</summary>
    private const int MaxReuse = 2048;
    internal bool Add(IInkTarget target, InkPattern pattern, in InkPose pose, in Pigment color, float padding, bool decoration)
    {
        if (!Enabled || !target.Visible(this, pose, padding, out float detail) ||
            decoration && (detail <= .04f || extras >= ExtraLimit || Crowded(textures, pose.At, 10)))
        {
            omitted++;
            return false;
        }
        if (decoration) extras++;
        int slot = samples.Count;
        if (results.Count == slot) results.Add(new InkLines());
        results[slot].Detail = detail;
        // 大面积和多层交叠更早减掉碎屑。固定上限避免单个远射使全场失去纹理。
        work += 1 + Mathf.Min(4, (int)((pose.X.sqrMagnitude + pose.Y.sqrMagnitude) * .16f));
        samples.Add(new(pattern, pose, color, decoration));
        targets.Add(target);
        return true;
    }

    /// <summary>每场独立的上一步计数。演武核对时才额外进行一次串行采样。</summary>
    internal int LastSamples, LastMarks, LastExtras, LastSkipped, Compared;
    internal bool Verify { get; set; }
    internal bool Mismatch { get; private set; }
    private InkLines check;

    /// <summary>按原始施放顺序归并。整组裁减装饰，不能只剩一半弧线。</summary>
    internal void Draw()
    {
        LastSamples = samples.Count;
        LastMarks = LastExtras = 0;
        LastSkipped = omitted;
        if (samples.Count == 0) return;
        reuse?.Prepare(samples, results);
        PlaceSilhouettes();
        float detail = Mathf.Clamp01(1.25f - work / 176f);
        for (int i = 0; i < samples.Count; i++) results[i].Detail *= detail;
        SimulationRange.Run(samples.Count, 8, SampleAt);
        for (int i = 0; i < samples.Count; i++)
        {
            if (samples[i].Pattern == null) continue;
            var lines = results[i];
            if (Verify && !Mismatch) Compare(samples[i], lines);
            int count = lines.Marks.Count;
            if (samples[i].Decoration)
            {
                if (LastExtras + count > ExtraMarks) { LastSkipped++; continue; }
                LastExtras += count;
            }
            LastMarks += count;
            targets[i].Apply(lines);
        }
    }

    /// <summary>只在检查场启用。用同一输入逐笔核对坐标、色阶、粗细、透明度和画层。</summary>
    private void Compare(in Sample sample, InkLines actual)
    {
        Mismatch = true;
        check ??= new InkLines();
        check.Clear();
        check.Detail = actual.Detail;
        check.Ground = sample.Pose.Ground;
        sample.Pattern(check, sample.Pose, sample.Color);
        if (!check.SameParts(actual)) throw new InvalidOperationException("部件落脚位置不同");
        if (check.Marks.Count != actual.Marks.Count) throw new InvalidOperationException("笔画数量不同");
        for (int i = 0; i < check.Marks.Count; i++)
            if (!check.Marks[i].Equals(actual.Marks[i])) throw new InvalidOperationException("笔画顺序或内容不同");
        Mismatch = false;
        Compared++;
    }

    /// <summary>工作池内不读取场地和画层。</summary>
    private void SampleAt(int slot)
    {
        var sample = samples[slot];
        if (sample.Pattern == null) return;
        // 须先绑定这一拍的地脚。复用笔画列表时不能让上一人的落点进入下一人的分层。
        results[slot].Ground=sample.Pose.Ground;
        sample.Pattern(results[slot], sample.Pose, sample.Color);
    }

    /// <summary>正常返回、取消或异常均释放所有场地引用，超大齐射不长留峰值缓冲。</summary>
    internal void Reset(bool closing = false)
    {
        // 密集齐射中相邻拍通常会用到同一批格子。过早丢掉它们会在下一拍重建成百上千份笔画列表。
        // 只复用空列表。忙时跟着实际用量回落，空闲后仍限于 128 份，关场全部归零。
        int keep = samples.Count <= 128 ? 128 : Math.Min(samples.Count + samples.Count / 4, MaxReuse);
        if (closing) reuse = null;
        else if (samples.Count >= 32) (reuse ??= new()).Remember(samples, results);
        else reuse?.Forget();
        for (int i = 0; i < samples.Count; i++) results[i].Clear();
        density.Clear();
        silhouettes?.Clear();
        neighbours?.Clear();
        leading?.Clear();
        textures.Clear();
        view = default;
        work = extras = omitted = 0;
        targets.Clear();
        samples.Clear();
        if (closing)
        {
            results.Clear();
            check = null;
            Verify = Mismatch = false;
            LastSamples = LastMarks = LastExtras = LastSkipped = Compared = 0;
        }
        else if (results.Count > keep) results.RemoveRange(keep, results.Count - keep);
    }
}

/// <summary>一场一拍内的画面范围，随本拍结束释放。独立地表也按同样规则裁减细节。</summary>
internal struct SpellInkView
{
    private Vector2 centre, half;
    private float pixels;
    private bool measured;

    /// <summary>在主线程读取一次相机，按投影范围和像素尺寸决定可见程度。</summary>
    /// <param name="p">画面中心和三条投影轴。</param>
    /// <param name="offset">场地在主图的偏移。</param>
    /// <param name="margin">额外覆盖的范围。</param>
    /// <param name="detail">本次纹理密度。</param>
    internal bool InView(in InkPose p, Vector2 offset, float margin, out float detail)
    {
        detail = 0;
        if (!measured)
        {
            measured = true;
            var camera = World.world.camera;
            if (camera != null && camera.orthographicSize > 0)
            {
                centre = camera.transform.position;
                half = new Vector2(camera.aspect, 1) * camera.orthographicSize;
                pixels = camera.pixelHeight / (2 * half.y);
            }
            else pixels = 0;
        }
        Vector2 d = p.At + offset - centre;
        float x = Mathf.Abs(p.X.x) + Mathf.Abs(p.Y.x) + Mathf.Abs(p.Extrusion.x);
        float y = Mathf.Abs(p.X.y) + Mathf.Abs(p.Y.y) + Mathf.Abs(p.Extrusion.y);
        if (pixels <= 0 || Mathf.Abs(d.x) > half.x + x + margin || Mathf.Abs(d.y) > half.y + y + margin) return false;
        float density = pixels * Mathf.Clamp(Mathf.Max(x, y), .35f, 1.4f);
        detail = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3, 18, density));
        return true;
    }
}
