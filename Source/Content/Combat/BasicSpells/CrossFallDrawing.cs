using System;
using System.Collections.Generic;
using System.Linq;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>贴地短影、折线水膜和一次水脚从同一条折带取形。</summary>
internal sealed class CrossFallDrawing : IDisposable
{
    /// <summary>每格像素数、画布大小和实际水脚在两张画布上的位置。</summary>
    private const int Density = 16;
    private readonly int airHeight;
    private readonly Vector2 groundOrigin, airOrigin;

    /// <summary>深水、湿润的折面、短水棱，以及仅在触面时可见的白沫。</summary>
    private const string Ink = "#183540", Deep = "#214E60", Fold = "#316C7E", Water = "#438D9B",
        Edge = "#7CBBC2", Drop = "#B4DAD5", Foam = "#F1F7EB";

    /// <summary>按原版墙贴图缓存各列最高的实色像素。</summary>
    private static readonly Dictionary<Sprite, int[]> WallTopRows = new();

    /// <summary>实际作用折带、从后到前的绘制次序及同次水滴的种子。</summary>
    private CrossFallFootprint band;
    private int[] panels;
    private readonly int seed;
    private readonly SpellAppearance appearance;
    private readonly float size;
    private readonly int curtainLane;

    /// <summary>贴地影与水沫留在人物脚边，离地水膜另用一个画层。</summary>
    private readonly PixelWorldCanvas ground, air;

    /// <summary>把原版相机的画布与实际折带绑定。</summary>
    /// <param name="root">本次施放的显示根。</param>
    /// <param name="footprint">从施术方向横开的折线。</param>
    /// <param name="seed">本次施放编号产生的水滴种子。</param>
    /// <param name="appearance">水幕的外观大小和展开时长。</param>
    /// <param name="curtainLane">水冠在画面上从左到右的错列位置。</param>
    internal CrossFallDrawing(Transform root, CrossFallFootprint footprint, int seed,
        SpellAppearance appearance, int curtainLane)
    {
        this.seed = seed;
        this.appearance = appearance;
        this.curtainLane = curtainLane;
        size = Clamp(appearance.Target, 1f, 6f);
        int width = (size > 1f ? 56 + CeilToInt(5.8f * size * Density) : 56) +
            CeilToInt(Max(0f, footprint.Scale - 1f) * 56f);
        int groundHeight = (size > 1f ? 56 + CeilToInt(3.0f * size * Density) : 48) +
            CeilToInt(Max(0f, footprint.Scale - 1f) * 32f);
        airHeight = size > 1f ? 56 + CeilToInt(3.5f * size * Density) : 48;
        groundOrigin = new Vector2(width * .5f, groundHeight * .5f);
        airOrigin = new Vector2(width * .5f, size > 1f ? airHeight - 25f : 30f);
        ground = new PixelWorldCanvas(root, "横瀑 · 水影和水脚", RenderSortingLayerNames.Objects_4, -104,
            width, groundHeight, Density);
        air = new PixelWorldCanvas(root, "横瀑 · 下落水膜", RenderSortingLayerNames.Objects_4, -103,
            width, airHeight, Density);
        Place(footprint);
    }

    internal void Place(CrossFallFootprint footprint)
    {
        bool turn = panels == null || band.Forward != footprint.Forward;
        band = footprint;
        if (turn)
            panels = Enumerable.Range(1, CrossFallFootprint.FoldCount - 1)
                .OrderByDescending(end => (band.Point(end - 1, 0f).y + band.Point(end, 0f).y) * .5f).ToArray();
        ground.Place(band.Centre, false);
    }

    /// <summary>先显出水脚短影，实色水膜从中间张开，再顺着高度变化下拍。</summary>
    /// <param name="time">实际施放时间。</param>
    /// <param name="height">水幕下沿实际离地高度。</param>
    internal void Fall(float time, float height)
    {
        ground.Clear();
        air.Clear();
        PlaceAir(height);
        float form = InverseLerp(.055f, CrossFallCast.ReleaseAt, time);
        float fall = InverseLerp(CrossFallCast.ReleaseAt, CrossFallCast.ReleaseAt + CrossFallCast.DropFor, time);
        Shadow(Lerp(.35f, .72f, fall));
        if (size > 1f) GrandGather(form, fall);
        if (form > 0f)
        {
            float open = PixelMotion.EaseOut(form);
            if (size > 1f)
                GrandMembrane(time, open, fall, 0f);
            else
                Membrane(open, fall, 0f);
        }
        ground.Publish();
        air.Publish();
    }

    /// <summary>两股水纹从来向的两侧合向真正水脚，给远景交代水从何处聚起。</summary>
    /// <param name="form">卷边展开的程度。</param>
    /// <param name="fall">水幕接近地面的程度。</param>
    private void GrandGather(float form, float fall)
    {
        float span = size * Lerp(.64f, .20f, form);
        float tail = size * Lerp(.47f, .13f, form);
        float opacity = Lerp(.48f, .82f, form) * (1f - fall);
        for (int wing = -1; wing <= 1; wing += 2)
        {
            Vector2 point = band.Centre + band.Side * (wing * .42f);
            Vector2 shoulder = point + band.Side * (wing * span * .55f) - band.Forward * tail * .35f;
            Vector2 end = point + band.Side * (wing * span) - band.Forward * tail;
            Vector2 toe = Pixel(point, groundOrigin), bend = Pixel(shoulder, groundOrigin);
            Vector2 tip = Pixel(end, groundOrigin), rim = Pixel(shoulder - band.Forward * .28f, groundOrigin);
            ground.Poly(Deep, opacity, toe, bend, tip, rim);
            ground.Bar(bend, Vector2.Lerp(bend, tip, .85f), 1.35f, Drop, opacity);
        }
    }

    /// <summary>触地压扁水膜，把水沫从落点拍开。撞墙时水沫沿实际挡面散开。</summary>
    /// <param name="age">首次接触后经过的世界秒数。</param>
    /// <param name="impactAt">从起势到真正接触的世界秒数。</param>
    /// <param name="contact">水脚或墙面实际接触点。</param>
    /// <param name="height">整幕停住时下沿的实际高度。</param>
    /// <param name="blocked">是否被挡面提前接住。</param>
    internal void Impact(float age, float impactAt, Vector2 contact, float height, bool blocked)
    {
        ground.Clear();
        air.Clear();
        PlaceAir(height);
        float pressFor = size <= 1f ? .047f : blocked ? .085f : .21f;
        float crush = InverseLerp(0f, pressFor, age);
        if (size > 1f && crush < 1f)
            GrandMembrane(impactAt, 1f, InverseLerp(CrossFallCast.ReleaseAt,
                CrossFallCast.ReleaseAt + CrossFallCast.DropFor, impactAt), crush);
        if (blocked)
        {
            WallBeads(contact, age);
        }
        else
        {
            if (size <= 1f && crush < 1f) Membrane(1f, 1f, crush);
            if (size > 1f) GrandSplash(contact, age);
            Fan(contact, age);
        }
        ground.Publish();
        air.Publish();
    }

    /// <summary>从真实水脚向上展成三张卷水折面，上沿向两侧借势，独立水槽沿各面泄下。</summary>
    /// <param name="time">展开经过的世界秒数。</param>
    /// <param name="open">从中心打开的程度。</param>
    /// <param name="fall">本次下落的进度。</param>
    /// <param name="crush">接触后卷面缩回水脚的程度。</param>
    private void GrandMembrane(float time, float open, float fall, float crush)
    {
        const string Basin = "#25617D", Sheet = "#59AFC4", BrightWater = "#ACE7ED";
        float growth = Clamp(appearance.At(time, appearance.Seconds), 1f, size);
        float body = open * (1f - crush * crush);
        float flow = time * 5f;
        float width = (14f + 14.6f * growth) * body;
        float height = (24f + (18f + 5f * fall) * growth) * body * (1f - crush * .64f);
        float drift = curtainLane * growth * 15f * body;
        float front = CrossFallFootprint.HalfDepth * (band.Forward.y <= 0f ? 1f : -1f);
        Vector2 leftFoot = Pixel(band.Point(0, front), airOrigin);
        Vector2 rightFoot = Pixel(band.Point(CrossFallFootprint.FoldCount - 1, front), airOrigin);
        if (leftFoot.x > rightFoot.x) (leftFoot, rightFoot) = (rightFoot, leftFoot);

        /// <summary>取厚水帘上的一点，前两段保留宽腹，最后一段收拢到真实水脚。</summary>
        /// <param name="across">由左至右的比例。</param>
        /// <param name="down">由卷边至水脚的比例。</param>
        /// <returns>水帘表面的像素位置。</returns>
        Vector2 Face(float across, float down)
        {
            float crown = Sin(across * 3f * PI);
            float lean = 1f - down * down * down * down * down;
            float shoulders = Lerp(1f, .92f, down);
            Vector2 foot = Vector2.Lerp(leftFoot, rightFoot, across);
            float shoulderStep = curtainLane * growth * 3f;
            return foot + new Vector2((drift + (across * 2f - 1f) * width * shoulders) * lean,
                (-height + shoulderStep) * (1f - down) + (crown * (2.6f + growth * .52f) +
                    1.8f * Sin(flow + across * 7f)) * body * lean);
        }

        Vector2 lipLeft = Face(0f, 0f), lipRight = Face(1f, 0f);
        Vector2 roll = new Vector2(-body * (4f + growth * 2.5f), -body * (5f + growth * 2f));
        air.Poly(Ink, 1f, lipLeft + roll, lipRight + roll, lipRight, Face(1f, .50f),
            Face(1f, .74f), Face(1f, .89f), rightFoot, leftFoot, Face(0f, .91f),
            Face(0f, .74f), Face(0f, .52f), lipLeft);
        air.Poly(Fold, 1f, lipLeft + roll, Face(.36f, 0f) + roll, Face(.66f, 0f) + roll,
            lipRight + roll, lipRight, Face(.66f, 0f), Face(.36f, 0f), lipLeft);
        air.Poly(Basin, 1f, lipLeft, Face(.16f, 0f), Face(.49f, 0f), Face(.82f, 0f), lipRight,
            Face(.98f, .48f), Face(.91f, .75f), Face(.71f, .88f), Face(.47f, .94f),
            Face(.24f, .87f), Face(.08f, .65f), Face(.02f, .39f));

        // 先铺几股宽水，再沿其形状叠短亮纹。保留水面之间的暗槽。
        const int streams = 5;
        for (int stream = 0; stream < streams; stream++)
        {
            float from = (stream + .04f) / streams, to = (stream + .91f) / streams;
            float middle = (from + to) * .5f;
            float noise = PixelMotion.Noise(seed, stream + 11);
            float pulse = Repeat(flow * Lerp(.78f, 1.13f, noise) + noise, 1f);
            float end = Lerp(.79f, .98f, noise);
            air.Poly(stream % 2 == 0 ? Sheet : Water, 1f, Face(from, .05f), Face(middle, .025f),
                Face(to, .065f), Face(to, .50f), Face(middle + .04f, end - .13f), Face(middle, end),
                Face(from, .65f));
            float high = Lerp(.04f, .55f, pulse), low = Min(end, high + .21f + noise * .16f);
            air.Poly(BrightWater, .95f, Face(from + .018f, high), Face(to - .02f, high + .09f),
                Face(middle + .025f, low), Face(middle - .04f, low - .04f));
            air.Poly(stream % 2 == 0 ? Drop : Edge, .94f, Face(from, .012f),
                Face(middle, -.035f), Face(to, .025f), Face(to - .024f, .105f),
                Face(middle, .145f), Face(from + .028f, .08f));
        }
    }

    /// <summary>水脚翻出块状白沫，一层较暗的湿水沿来路后掠后退尽。</summary>
    /// <param name="contact">水脚实际接触地面的点。</param>
    /// <param name="age">接触后的世界秒数。</param>
    private void GrandSplash(Vector2 contact, float age)
    {
        float spread = PixelMotion.EaseOut(age / .18f);
        float wet = 1f - InverseLerp(.12f, .25f, age);
        float reach = size * Lerp(.23f, 1.12f, spread);
        float halfWidth = .62f + size * .40f * spread;
        Vector2 back = -band.Forward;

        /// <summary>取湿带或水花上的点，零点固定在实际触地处。</summary>
        /// <param name="side">沿水幕两翼的距离。</param>
        /// <param name="behind">向来路掠过的距离。</param>
        /// <param name="rise">高出地面的像素数。</param>
        /// <returns>当前画布中的实际像素位置。</returns>
        Vector2 At(float side, float behind, float rise = 0f) =>
            Pixel(contact + band.Side * side + back * behind, groundOrigin, rise);

        ground.Poly(Ink, wet * .77f, At(-.55f, -.22f), At(.52f, -.20f),
            At(halfWidth, reach * .38f), At(halfWidth * .67f, reach * .81f), At(.35f, reach),
            At(-.55f, reach * .91f), At(-halfWidth * .78f, reach * .72f), At(-halfWidth, reach * .43f));
        ground.Poly(Fold, wet * .76f, At(-.38f, -.12f), At(.38f, -.1f), At(halfWidth * .73f, reach * .39f),
            At(halfWidth * .47f, reach * .77f), At(.05f, reach * .87f), At(-halfWidth * .50f, reach * .72f));

        DrawBankEdge(contact, age);

        for (int index = 0; index < 9; index++)
        {
            float travel = (age - .008f * (index % 3)) / .21f;
            if (travel < 0f || travel >= 1f) continue;
            float wing = (index - 4f) / 4f;
            float noise = PixelMotion.Noise(seed, index + 40);
            float side = wing * Lerp(.34f, halfWidth, spread);
            float behind = reach * travel * Lerp(.25f, .73f, noise);
            float height = (10f + size * 4f) * Sin(PI * travel) * Lerp(.58f, 1f, noise);
            float alpha = 1f - InverseLerp(.45f, 1f, travel);
            ground.Poly(Edge, alpha, At(side - .25f, behind), At(side - .19f, behind + .18f, height * .55f),
                At(side + wing * .24f, behind + .30f, height), At(side + .31f, behind + .12f),
                At(side + .17f, behind - .10f));
            ground.Poly(Foam, alpha, At(side - .14f, behind + .16f, height * .62f),
                At(side + wing * .24f, behind + .30f, height), At(side + .21f, behind + .20f, height * .44f),
                At(side + .045f, behind + .12f, height * .33f));
        }
    }

    /// <summary>真实触地后，扇形水片贴着地面向可见两端铺开，边缘先碎成短浪再退暗。</summary>
    /// <param name="contact">水脚实际接触地面的点。</param>
    /// <param name="age">接触后的世界秒数。</param>
    private void DrawBankEdge(Vector2 contact, float age)
    {
        float run = PixelMotion.EaseOut(age / .14f);
        float fade = 1f - InverseLerp(.13f, .25f, age);
        float halfSpan = size * Lerp(.15f, 1.38f, run);
        float lean = curtainLane * halfSpan * .24f;
        Vector2 toe = Pixel(contact, groundOrigin);
        Vector2 back = band.Forward;
        back.y = -back.y;
        Vector2 swell = new Vector2(-back.x, -back.y + .78f) * (Density * size * .43f * run);
        Vector2 across = Vector2.right * (halfSpan * Density);
        Vector2 centre = toe + Vector2.right * (lean * Density);
        Vector2 left = centre - across + swell * .46f, right = centre + across + swell * .24f;
        Vector2 outer = centre + swell;
        ground.Poly(Ink, fade * .81f, toe, left, Vector2.Lerp(left, outer, .59f),
            outer, Vector2.Lerp(outer, right, .59f), right);
        ground.Poly(Water, fade * .87f, Vector2.Lerp(toe, outer, .21f),
            Vector2.Lerp(toe, left, .86f), outer, Vector2.Lerp(toe, right, .90f));

        for (int segment = 0; segment < 7; segment++)
        {
            float t = (segment + .5f) / 7f;
            float noise = PixelMotion.Noise(seed + 21, segment);
            Vector2 edge = Vector2.Lerp(left, right, t) + swell * (.53f * Sin(t * PI));
            Vector2 tuft = (across * .095f + new Vector2(0f, -Density * .26f)) * Lerp(.58f, 1.2f, noise);
            ground.Poly(segment % 2 == 0 ? Foam : Drop, fade * (1f - InverseLerp(.055f, .21f, age)),
                edge - tuft, edge + tuft, edge + tuft * .72f + Vector2.down * 4f, edge + Vector2.down * 5f);
        }
    }

    /// <summary>把空中画布的下沿基准送到实际接触高度。</summary>
    /// <param name="height">高出点选地面的世界高度。</param>
    private void PlaceAir(float height) =>
        air.Place(band.Centre + Vector2.up * (height + (airOrigin.y - airHeight * .5f) / Density), false);

    /// <summary>用原版绘墙的贴图和缩放取实际触点对应的墙顶实色。</summary>
    /// <param name="map">当前世界的建筑显示比例。</param>
    /// <param name="wall">实际接住水幕的挡格。</param>
    /// <param name="contact">已确认的原版格内触点。</param>
    /// <returns>水滴要画在触点平面之上的距离。</returns>
    internal static float WallRoofHeight(MapBox map, WorldTile wall, Vector2 contact)
    {
        if (wall.top_type is not { wall: true } type) return 0f;
        Sprite sprite = WallHelper.getSprite(wall, type);
        if (!WallTopRows.TryGetValue(sprite, out int[] top))
            WallTopRows.Add(sprite, top = ReadWallTop(sprite));

        float pixel = map.quality_changer.getTweenBuildingsValue() * .25f / sprite.pixelsPerUnit;
        Vector2 pivot = sprite.pivot - sprite.textureRectOffset;
        int column = Clamp(FloorToInt((contact.x - wall.posV3.x) / pixel + pivot.x), 0, top.Length - 1);
        int row = top[column] >= 0 ? top[column] : top.Max();
        return wall.posV3.y - contact.y + (row + .5f - pivot.y) * pixel;
    }

    /// <summary>逐列跳过墙顶的透明留边。</summary>
    /// <param name="sprite">原版正在绘制的墙贴图。</param>
    /// <returns>每列最高的实色像素行，空列记为负一。</returns>
    private static int[] ReadWallTop(Sprite sprite)
    {
        Rect rect = sprite.textureRect;
        int width = RoundToInt(rect.width), height = RoundToInt(rect.height);
        Color32[] pixels = SpatialSpriteMesh.ReadPixels(sprite, width, height);
        var top = new int[width];
        for (int column = 0; column < width; column++)
        {
            int row = height - 1;
            while (row >= 0 && pixels[row * width + column].a < 128) row--;
            top[column] = row;
        }
        return top;
    }

    /// <summary>把一个地图点交给原版俯视像素坐标。</summary>
    /// <param name="point">地图上的平面位置。</param>
    /// <param name="origin">该画层内点选位置。</param>
    /// <param name="rise">相对该层基准向上抬起的像素数。</param>
    /// <returns>原版镜头下的画布坐标。</returns>
    private Vector2 Pixel(Vector2 point, Vector2 origin, float rise = 0f)
    {
        Vector2 offset = point - band.Centre;
        return origin + new Vector2(offset.x * Density, -offset.y * Density - rise);
    }

    /// <summary>地影是实带，宽厚在出手时就交代出来。</summary>
    /// <param name="opacity">将落地时影子更深。</param>
    private void Shadow(float opacity)
    {
        const float depth = CrossFallFootprint.HalfDepth;
        foreach (int end in panels)
        {
            ground.Poly(Ink, opacity, Pixel(band.Point(end - 1, -depth), groundOrigin),
                Pixel(band.Point(end, -depth), groundOrigin), Pixel(band.Point(end, depth), groundOrigin),
                Pixel(band.Point(end - 1, depth), groundOrigin));
        }
    }

    /// <summary>先画深水底和回卷的上沿，再让每一段水纹沿自己的折面下滑。</summary>
    /// <param name="form">折带从中间展开的程度。</param>
    /// <param name="fall">向下拉出水棱的进度。</param>
    /// <param name="crush">接地后把膜压回水脚的程度。</param>
    private void Membrane(float form, float fall, float crush)
    {
        float front = CrossFallFootprint.HalfDepth * (band.Forward.y <= 0f ? 1f : -1f);
        float spread = Lerp(.28f, 1f, form);
        float depth = Lerp(.60f, 1f, form);
        float tall = Lerp(3.6f, 8.4f, form) + 4.7f * fall;
        float squash = 1f - crush;
        float flow = form * .24f + fall + crush * .22f;

        /// <summary>在当前展开程度下取折点的屏幕位置。</summary>
        /// <param name="index">折点编号。</param>
        /// <param name="side">折带前后偏移。</param>
        /// <param name="lift">折点抬高的像素数。</param>
        /// <returns>位于空中画布上的折点。</returns>
        Vector2 At(int index, float side, float lift) =>
            Pixel(band.Point(index, side * depth, spread), airOrigin, lift);

        foreach (int end in panels)
        {
            int left = end - 1;
            float startHeight = (tall + 1.45f * Sin(flow * 7f + left * 2.3f)) * squash;
            float endHeight = (tall + 1.45f * Sin(flow * 7f + end * 2.3f)) * squash;
            float bulge = (.7f + .8f * Sin(flow * 8f + end * 2f)) * squash;
            float curl = .47f + .12f * Sin(flow * 5.5f + end * 2f);
            Vector2 toeA = At(left, front, 0f), toeB = At(end, front, 0f);
            Vector2 lipA = At(left, front, startHeight), lipB = At(end, front, endHeight);
            Vector2 lip = Vector2.Lerp(lipA, lipB, curl) + Vector2.down * bulge;
            Vector2 farA = At(left, -front, startHeight - squash * 2.1f);
            Vector2 farB = At(end, -front, endHeight - squash * 2.1f);
            Vector2 foot = Vector2.Lerp(toeA, toeB, curl) + Vector2.down * (squash * (1.2f + fall));

            /// <summary>在卷边和水脚之间取这一拍的水纹位置。</summary>
            /// <param name="across">这条水纹在折面上的横向位置。</param>
            /// <param name="down">从水棱到水脚的比例。</param>
            /// <returns>位于折面上的水纹位置。</returns>
            Vector2 OnFace(float across, float down)
            {
                float shoulder = across < curl ? across / curl : (1f - across) / (1f - curl);
                Vector2 crest = Vector2.Lerp(lipA, lipB, across) + Vector2.down * (bulge * shoulder);
                Vector2 tail = Vector2.Lerp(toeA, toeB, across) +
                    Vector2.down * (squash * (1.2f + fall) * shoulder);
                return Vector2.Lerp(crest, tail, down);
            }

            int edge = end == panels.Length ? end : left;
            if (end == 1 || end == panels.Length)
                air.Poly(Deep, 1f, At(edge, -front, 0f), edge == end ? toeB : toeA,
                    edge == end ? lipB : lipA, edge == end ? farB : farA);
            air.Poly(end == 2 ? Fold : Deep, 1f, lipA, lip, lipB, farB, farA);
            air.Poly(Ink, 1f, lipA, lip, lipB, toeB, foot, toeA);
            air.Poly(end == 2 ? Deep : Fold, 1f, lipA, lip, lipB, OnFace(.90f, .71f),
                OnFace(.65f, .80f), OnFace(.38f, .60f), OnFace(.16f, .87f));

            for (int strand = 0; strand < 2; strand++)
            {
                float across = strand == 0 ? .21f : .62f;
                float wave = flow * (strand == 0 ? 1.08f : .91f) + end * .19f + strand * .44f;
                float slide = Repeat(wave, 1f);
                float taper = 1f - InverseLerp(.79f, 1f, slide);
                float start = Max(0f, slide - Lerp(.08f, .46f, slide) * taper);
                float tip = Min(1f, slide + .17f * taper);
                float width = Lerp(.08f, .25f, Sin(slide * PI));
                air.Poly(Water, 1f, OnFace(across - width * .7f, start), OnFace(across + width, Lerp(start, tip, .16f)),
                    OnFace(across + width * .34f, tip), OnFace(across - width * .47f, Lerp(start, tip, .92f)));
                if (strand == 0 || end == 2)
                    air.Bar(OnFace(across - .08f, Lerp(start, tip, .28f)),
                        OnFace(across - .04f, Lerp(start, tip, .73f)), .53f, Edge);
            }
            if (end != 2)
                air.Bar(OnFace(curl - .23f, .06f), OnFace(curl + .09f, .09f), .62f, Edge);
        }
    }

    /// <summary>从实际落点拍出湿水和一瞬白沫，再让矮短水舌向两侧断开。</summary>
    /// <param name="contact">实际落点。</param>
    /// <param name="age">触地后世界秒数。</param>
    private void Fan(Vector2 contact, float age)
    {
        /// <summary>沿落点所在的地面取水脚和飞沫的位置。</summary>
        /// <param name="side">沿水幕的横向偏移。</param>
        /// <param name="forward">沿施法来向的偏移。</param>
        /// <param name="rise">飞离地面的像素数。</param>
        /// <returns>位于地面画布上的位置。</returns>
        Vector2 At(float side, float forward, float rise = 0f) =>
            Pixel(contact + band.Side * side + band.Forward * forward, groundOrigin, rise);
        float open = PixelMotion.EaseOut(age / .105f);
        float fade = 1f - InverseLerp(.06f, .16f, age);
        if (fade > 0f)
        {
            ground.Poly(Deep, fade, At(-.46f, -.08f), At(.45f, -.08f), At(.71f * open, .17f + .36f * open),
                At(.29f, .25f + .40f * open), At(-.06f, .15f + .43f * open), At(-.54f, .11f + .37f * open));
            ground.Poly(Water, fade, At(-.33f, -.04f), At(.37f, .04f), At(.56f, .14f + .36f * open),
                At(.20f, .16f + .35f * open), At(-.01f, .095f), At(-.36f, .15f + .3f * open));
        }
        if (age < .075f)
        {
            float peak = 1f - InverseLerp(0f, .075f, age);
            string crest = age < .06f ? Foam : Drop;
            ground.Poly(crest, 1f, At(-.08f - .23f * open, .02f + .16f * open),
                At(-.31f - .18f * open, .09f + .15f * open, 2.8f * peak),
                At(-.56f - .16f * open, .13f + .18f * open, .6f),
                At(-.45f - .16f * open, .21f + .18f * open), At(-.18f - .22f * open, .14f + .16f * open));
            ground.Poly(crest, 1f, At(.02f + .18f * open, .01f + .14f * open),
                At(.16f + .21f * open, .05f + .17f * open, 2.2f * peak),
                At(.37f + .24f * open, .02f + .16f * open, .9f * peak),
                At(.52f + .20f * open, .06f + .14f * open), At(.19f + .23f * open, .17f + .18f * open));
        }

        for (int index = 0; index < 8; index++)
        {
            float noise = PixelMotion.Noise(seed, index);
            float travel = (age - .012f - .004f * (index % 3)) / Lerp(.12f, .218f, noise);
            if (travel < 0f || travel >= 1f) continue;
            float spread = (index - 3.5f) / 3.5f;
            float lift = 4f * travel * (1f - travel) * Lerp(1.2f, 4.1f, noise);
            Vector2 bead = At(spread * (.22f + travel * .60f), .10f + travel * Lerp(.38f, .81f, noise), lift);
            ground.Box(bead.x, bead.y, travel < .35f && index % 2 == 0 ? 2f : 1f, 1f,
                age < .047f ? Foam : travel < .63f ? Drop : Water, 1f - InverseLerp(.63f, 1f, travel));
        }
    }

    /// <summary>墙顶触点先压出白沫，再沿墙顶的短边退暗散开。</summary>
    /// <param name="point">墙顶实际接触点。</param>
    /// <param name="age">接住水幕后的世界秒数。</param>
    private void WallBeads(Vector2 point, float age)
    {
        Vector2 touch = Pixel(point, airOrigin);
        if (age < .085f)
        {
            float open = PixelMotion.EaseOut(age / .085f);
            float crest = Lerp(3.8f, .6f, open);
            float slip = 2.5f * open;
            air.Poly(Deep, 1f - InverseLerp(.047f, .085f, age),
                touch + new Vector2(-3f - slip, 0f), touch + new Vector2(-1.5f, -crest),
                touch + new Vector2(1.2f, -crest), touch + new Vector2(3f + slip, -.4f),
                touch + new Vector2(2.8f + slip, .9f), touch + new Vector2(-2f - slip, 1.1f));
            string foam = age < .047f ? Foam : Drop;
            air.Poly(foam, 1f, touch + new Vector2(-.2f - slip, .6f), touch + new Vector2(-1.5f - slip, -crest),
                touch + new Vector2(-3.4f - slip, -.6f), touch + new Vector2(-2.4f - slip, .6f));
            air.Poly(foam, 1f, touch + new Vector2(slip, .4f), touch + new Vector2(1.1f + slip, -crest * .8f),
                touch + new Vector2(3.4f + slip, -.8f), touch + new Vector2(2.5f + slip, .4f));
        }
        for (int index = 0; index < 4; index++)
        {
            float noise = PixelMotion.Noise(seed, index + 8);
            float travel = (age - .013f * index) / Lerp(.105f, .16f, noise);
            if (travel < 0f || travel >= 1f) continue;
            Vector2 bead = touch + new Vector2((index - 1.5f) * 3.5f * travel,
                -.5f - travel * (1f - travel) * Lerp(6f, 13f, noise));
            air.Box(bead.x, bead.y, travel < .33f ? 2f : 1f, 1f, age < .047f ? Drop : travel < .62f ? Edge : Water,
                1f - InverseLerp(.60f, 1f, travel));
        }
    }

    /// <summary>自然结束和中止时一同归还两张画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
