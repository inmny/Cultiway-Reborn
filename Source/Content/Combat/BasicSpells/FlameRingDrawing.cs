using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.FlameRingCast;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>固定脚线托住错时翻起的火簇，收势时各簇向内塌落。</summary>
internal sealed class FlameRingDrawing : IDisposable
{
    /// <summary>每格像素数、画布尺寸、墙面取样数和每簇占用的截面数。</summary>
    private const int Density = 10, Width = 84, Height = 100, Sections = 96, ClusterSpan = 4;

    /// <summary>为抬火预留的世界偏移。</summary>
    private const float LiftOffset = .65f;

    /// <summary>三层共用的画布圆心。</summary>
    private static readonly Vector2 CanvasFoot = new(Width * .5f, Height * .5f + LiftOffset * Density);

    /// <summary>从焦红火根、背光折面到橙色火身与白黄火芯的颜色。</summary>
    internal const string Crust = "#49242A", Red = "#C93D25", Orange = "#FF7927", Yellow = "#FFDA72";
    private const string Throat = "#78232C", Oxide = "#A32D2B", Vermilion = "#EC5125", Amber = "#FFAC39",
        Hot = "#FFF2B4";

    /// <summary>从左侧开始，先走过靠近镜头的半圈。</summary>
    private static readonly Vector2[] Outward = MakeDirections();

    /// <summary>各方向到第一处真实墙面的距离，贴地火根和离地火簇共用。</summary>
    private readonly float[] stops = new float[Sections];

    /// <summary>每个截面的地图方向，已计入本帧环带的尺寸和朝向。</summary>
    private readonly Vector2[] fitted = new Vector2[Sections];

    /// <summary>贴地和背面的火在人身后，靠近镜头的高火在人身前。</summary>
    private readonly PixelWorldCanvas ground, rear, front;

    /// <summary>本份焰环的火簇种子，以及当前时点、火簇高度和画布跨度倍率。</summary>
    private readonly int seed;
    private float time, liftScale;
    private Vector2 canvasScale;

    /// <summary>创建可随环心移动的地面、后侧和前侧三层。</summary>
    /// <param name="root">本次施放的画根。</param>
    /// <param name="seed">这份焰环在不同帧沿用的种子。</param>
    internal FlameRingDrawing(Transform root, int seed)
    {
        this.seed = seed;
        ground = new PixelWorldCanvas(root, "焰环 · 压火", RenderSortingLayerNames.Objects_4, -109, Width, Height, Density);
        rear = new PixelWorldCanvas(root, "焰环 · 后唇", RenderSortingLayerNames.Objects_4, -108, Width, Height, Density);
        front = new PixelWorldCanvas(root, "焰环 · 前唇", RenderSortingLayerNames.EffectsTop_5, 1, Width, Height, Density);
    }

    /// <summary>先取实墙裁口与贴地脚线，再画各自起落的火簇和最后的零星火屑。</summary>
    /// <param name="world">用于截断地面火环的地图。</param>
    /// <param name="position">环心的地图位置和离地高度。</param>
    /// <param name="forward">决定环带长短轴的前向。</param>
    /// <param name="size">横向、前向和高度倍率。</param>
    /// <param name="elapsed">用于变化火光的世界秒数。</param>
    /// <param name="press">压红的进度。</param>
    /// <param name="rise">上折的进度。</param>
    /// <param name="after">峰值之后经过的世界秒数。</param>
    internal void Draw(SkillV4.WorldSpellCast world, Vector3 position, Vector2 forward, Vector3 size, float elapsed,
        float press, float rise, float after)
    {
        time = elapsed;
        liftScale = size.z;
        float horizontal = Max(size.x, size.y);
        canvasScale = new Vector2(horizontal, Max(horizontal, liftScale));
        Vector2 midpoint = (Vector2)position + Vector2.up * (position.z + LiftOffset * canvasScale.y);
        Reset(ground, midpoint);
        Reset(rear, midpoint);
        Reset(front, midpoint);
        if (after < FinishAfter)
        {
            var ring = new FlameRingFootprint(position, forward, size);
            for (int index = 0; index < Sections; index++)
            {
                Vector2 direction = Outward[index];
                float scale = ring.ScaleAlong(direction);
                fitted[index] = direction * scale;
                stops[index] = position.z <= .0001f && ring.FindWall(world, direction, OuterRadius * scale, out float stop)
                    ? stop / scale : OuterRadius;
            }

            if (press < 1f || rise < .65f)
            {
                float spark = (1f - InverseLerp(.05f, .65f, rise)) * Lerp(.62f, 1f, press);
                Vector2 foot = CanvasFoot + Vector2.down * .55f;
                ground.Disc(foot, 3.1f * spark, 1.65f * spark, Crust, spark);
                ground.Disc(foot, 1.8f * spark, .8f, press > .62f ? Yellow : Vermilion, spark);
            }

            float bank = InverseLerp(.166f, .099f, after);
            if (bank > 0f)
                for (int index = 0; index < Sections; index++)
                    DrawFoot(index, press, after, bank);

            if (rise < .67f)
                for (int index = 0; index < Sections; index += ClusterSpan) DrawKindling(index,press,rise);

            if (rise > 0f)
                for (int index = 0; index < Sections; index += ClusterSpan)
                    DrawCluster(index, rise, after);
        }

        ground.Publish();
        rear.Publish();
        front.Publish();
    }

    /// <summary>把一层画布对齐到本帧环心并清空上一帧的火焰。</summary>
    /// <param name="canvas">要准备的画层。</param>
    /// <param name="midpoint">本帧画布在地图上的中心。</param>
    private void Reset(PixelWorldCanvas canvas, Vector2 midpoint)
    {
        canvas.Place(midpoint, false);
        canvas.SetWorldScale(canvasScale.x, canvasScale.y);
        canvas.Clear();
    }

    /// <summary>归还三层画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        rear.Dispose();
        front.Dispose();
    }

    /// <summary>暗红火根沿真实脚线连起来，内侧暗面和局部热面给根部留出厚度。</summary>
    /// <param name="index">这段地火起点的截面。</param>
    /// <param name="press">贴地红边合拢的程度。</param>
    /// <param name="after">峰值后的世界秒数。</param>
    /// <param name="bank">火根整体消退的程度。</param>
    private void DrawFoot(int index, float press, float after, float bank)
    {
        int next = (index + 1) % Sections;
        float ripple = index * (2f * PI * 11f / Sections) + (seed % 23) * .31f;
        float heat = .5f + .5f * Sin(ripple - time * 28f);
        float shrink = InverseLerp(.053f, .16f, after);
        float outside = OuterRadius - .10f - .38f * shrink;
        float inside = InnerRadius + Lerp(.39f, .28f, press) + .06f * shrink;
        if (Min(stops[index], stops[next]) <= inside) return;

        float alpha = bank * Lerp(.80f, 1f, press);
        Vector2 innerA = Project(index, inside, 0f), innerB = Project(next, inside, 0f);
        Vector2 outerA = Project(index, Min(stops[index], outside), 0f);
        Vector2 outerB = Project(next, Min(stops[next], outside), 0f);
        ground.Poly(Crust, alpha, innerA, outerA, outerB, innerB);
        Layer(ground, Throat, alpha, innerA, innerB, outerA, outerB, .19f, .86f);
        Layer(ground, heat > .64f && shrink < .4f ? Red : Oxide, alpha,
            innerA, innerB, outerA, outerB, .46f, Lerp(.66f, .84f, heat));
    }

    /// <summary>引火沿已探明的火根走。小火先压低，遇到堵住的截面就断，随后才让位给直起的火墙。</summary>
    private void DrawKindling(int index,float press,float rise)
    {
        float key=PixelMotion.Noise(seed,index+139);
        float step=Repeat(.32f+press*1.38f+index/24f,1);
        float heat=Sin(PI*step);
        float edge=Min(OuterRadius-.17f,stops[index]-.05f);
        for(int j=1;j<=ClusterSpan;j++)
            edge=Min(edge,stops[(index+j)%Sections]-.07f);
        float baseAt=InnerRadius+.29f;
        if(edge<=baseAt)return;
        float a=(1-SmoothStep(0,1,InverseLerp(.03f,.67f,rise)))*(.32f+.68f*heat);
        float front=index+.71f+step*2.46f;
        var root=Project(front,edge,0);
        var tail=Project(Max(index,front-1.82f),baseAt+.16f*(edge-baseAt),0);
        var knot=Project(front,Lerp(baseAt,edge,.39f),.12f*heat);
        var tongue=Project(front+.48f,edge,.095f+(.18f+.36f*key)*heat);
        ground.Poly(Throat,a,tail,knot,tongue,root);
        ground.Poly(Orange,a,tail,Vector2.Lerp(knot,tongue,.69f),root);
        if(heat>.39f)
        {
            ground.Disc(knot,1.31f,.87f,key>.38f?Yellow:Amber,a);
            if(key>.61f)ground.Box(tongue.x,tongue.y-1.4f,1,1,Hot,a);
        }
    }

    /// <summary>在墙前画出单簇的遮光背面、弯折火身和局部亮芯，再让少量火屑接过尾拍。</summary>
    /// <param name="index">该簇占用的第一个截面，也用来区分前后半圈。</param>
    /// <param name="rise">实际向上翻起的进度。</param>
    /// <param name="after">峰值后的世界秒数。</param>
    private void DrawCluster(int index, float rise, float after)
    {
        float stop = OuterRadius;
        for (int offset = 0; offset <= ClusterSpan; offset++)
            stop = Min(stop, stops[(index + offset) % Sections]);
        if (stop <= InnerRadius + .10f) return;

        float timing = PixelMotion.Noise(seed, index);
        float size = PixelMotion.Noise(seed, index + 1);
        float twist = PixelMotion.Noise(seed, index + 2);
        float phase = timing * 2f * PI + time * Lerp(25f, 40f, twist);
        float pulse = .5f + .5f * Sin(phase);
        float lift = SmoothStep(0f, 1f, InverseLerp(.32f * timing, Lerp(.72f, .98f, timing), rise));
        float foldAt = Lerp(.04f, .09f, timing);
        float fold = SmoothStep(0f, 1f, InverseLerp(foldAt, foldAt + .058f, after));
        float life = InverseLerp(foldAt + .072f, foldAt + .038f, after);

        PixelWorldCanvas canvas = index < Sections / 2 ? front : rear;
        float section = index + ClusterSpan * .5f + Lerp(-.21f, .21f, twist);
        float root = Min(stop - .035f, OuterRadius - Lerp(.14f, .27f, size));
        float room = Clamp01((root - InnerRadius) * 1.5f);
        float spread = Lerp(1.08f, 1.56f, size);
        float bend = .77f * Sin(phase - 1.1f);
        float shoulder = Lerp(.30f, .61f, pulse);
        float height = lift * room * Lerp(.82f, 1.38f, size) * Lerp(.58f, 1.08f, pulse) * (1f - .83f * fold);
        if (height > .09f && life > 0f)
        {
            Vector2 Point(float across, float inset, float level) =>
                Project(section + (across + bend * level * level) * spread,
                    Max(InnerRadius, root - (inset + .48f * fold * level) * room), height * level);

            canvas.Poly(Throat, life, Point(-1f, .08f, 0f), Point(-.80f, .18f, shoulder),
                Point(-.52f, .13f, shoulder + .14f), Point(-.30f, .24f, .32f),
                Point(-.24f, .08f, .72f), Point(.10f, .13f, 1f), Point(.31f, .32f, .68f),
                Point(.53f, .40f, .43f), Point(.94f, .36f, .14f), Point(.74f, .58f, 0f),
                Point(-.38f, .64f, 0f));
            canvas.Poly(fold > .60f ? Oxide : Red, life, Point(-.88f, .09f, .03f),
                Point(-.62f, .10f, shoulder), Point(-.36f, .22f, .26f), Point(-.17f, .10f, .65f),
                Point(.10f, .13f, 1f), Point(.20f, .20f, .57f), Point(.53f, .25f, .24f),
                Point(.73f, .29f, .04f), Point(-.13f, .43f, .03f));
            canvas.Poly(fold > .45f ? Red : Vermilion, life, Point(-.70f, .16f, .09f),
                Point(-.47f, .17f, shoulder * .76f), Point(-.28f, .20f, .19f),
                Point(-.06f, .13f, .59f), Point(.12f, .16f, .86f), Point(.11f, .23f, .49f),
                Point(.48f, .25f, .17f), Point(.18f, .37f, .06f));
            if (fold < .71f)
                canvas.Poly(pulse > .48f ? Amber : Orange, life, Point(-.66f, .16f, .10f),
                    Point(-.53f, .16f, shoulder * .69f), Point(-.32f, .21f, .20f),
                    Point(-.08f, .15f, .48f), Point(.12f, .17f, .75f),
                    Point(.12f, .23f, .46f), Point(.41f, .27f, .15f), Point(-.02f, .32f, .08f));
            if (pulse > .34f && fold < .47f)
                canvas.Poly(pulse > .68f ? Hot : Yellow, life, Point(-.38f, .21f, .12f),
                    Point(-.15f, .18f, .26f), Point(.04f, .18f, Lerp(.42f, .65f, pulse)),
                    Point(.10f, .25f, .26f), Point(.21f, .29f, .13f));
        }

        if (twist < .44f)
        {
            float age = InverseLerp(foldAt + .036f, Lerp(.193f, .225f, size), after);
            if (age is > 0f and < 1f)
            {
                float emberRadius = Max(InnerRadius, root - Lerp(.12f, .59f, age) * room);
                Vector2 ember = Project(section + (twist - .22f) * age * 3f, emberRadius,
                    Lerp(.28f, .43f, size) * room + .28f * Sin(PI * age));
                canvas.Box(ember.x, ember.y, 1f, age < .30f ? 2f : 1f, age < .34f ? Orange : Red,
                    1f - age * age);
            }
        }
    }

    /// <summary>在相邻两条边之间画一段有宽度的像素色面。</summary>
    /// <param name="canvas">所属前、后或地面画层。</param>
    /// <param name="color">像素面的颜色。</param>
    /// <param name="alpha">像素面的透明度。</param>
    /// <param name="lowerA">下边起点。</param>
    /// <param name="lowerB">下边终点。</param>
    /// <param name="upperA">上边起点。</param>
    /// <param name="upperB">上边终点。</param>
    /// <param name="from">从下边算起的开始比例。</param>
    /// <param name="to">从下边算起的结束比例。</param>
    private static void Layer(PixelWorldCanvas canvas, string color, float alpha, Vector2 lowerA, Vector2 lowerB,
        Vector2 upperA, Vector2 upperB, float from, float to) =>
        canvas.Poly(color, alpha, Vector2.Lerp(lowerA, upperA, from), Vector2.Lerp(lowerA, upperA, to),
            Vector2.Lerp(lowerB, upperB, to), Vector2.Lerp(lowerB, upperB, from));

    /// <summary>平面位置留在原版地图坐标，离地部分沿屏幕向上。</summary>
    /// <param name="index">圆周方向的编号。</param>
    /// <param name="radius">以格为单位的实际半径。</param>
    /// <param name="height">以格为单位的实际离地高度。</param>
    private Vector2 Project(float index, float radius, float height)
    {
        int section = FloorToInt(index);
        Vector2 direction = Vector2.Lerp(fitted[section], fitted[(section + 1) % Sections], index - section) * radius;
        return CanvasFoot + new Vector2(direction.x / canvasScale.x,
            (-direction.y - height * liftScale) / canvasScale.y) * Density;
    }

    /// <summary>围绕圆心取等角方向，从靠近镜头的一半开始。</summary>
    private static Vector2[] MakeDirections()
    {
        var directions = new Vector2[Sections];
        for (int index = 0; index < directions.Length; index++)
        {
            float angle = PI + index * (2f * PI / Sections);
            directions[index] = new Vector2(Cos(angle), Sin(angle));
        }
        return directions;
    }
}
