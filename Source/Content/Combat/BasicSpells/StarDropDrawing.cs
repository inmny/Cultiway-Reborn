using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;
using static Cultiway.Content.Combat.BasicSpells.StarDropCast;

namespace Cultiway.Content.Combat.BasicSpells;

internal static partial class StarDropCast
{

    internal static float FallDistance(float progress) => progress * (.18f + .82f * progress);
}

internal sealed class StarDropDrawing : IDisposable
{
    /// <summary>地面画布容纳真实的落击圆，星体画布容纳整个剪影和抛开的碎片。</summary>
    private const int Density = 10, GroundSize = 48, AirSize = 64, GrandAirSize = 80;

    /// <summary>把画布中心作为地面点和星体的尖端来绘制。</summary>
    private Vector2 AirOrigin => Vector2.one * (AirSide * .5f);

    /// <summary>为增长形态展开的晶翼预留画布边缘。</summary>
    private int AirSide => OpensRidges ? GrandAirSize : AirSize;

    /// <summary>宽落区保留原像素密度，允许裁边按真实地格计算。</summary>
    private int GroundSide => CeilToInt(GroundSize * Max(1f, radiusScale));

    /// <summary>贴地画布的中心，也是触地位置。</summary>
    private Vector2 GroundOrigin => Vector2.one * (GroundSide * .5f);

    private readonly bool OpensRidges;
    private readonly float radiusScale;
    private readonly Func<Vector2, bool> allows;
    private float ImpactRadius => Radius * radiusScale;

    /// <summary>黑紫薄缘、深亮相间的紫红断面，以及短促的暖白反光。</summary>
    private const string Ink = "#29152D", Dark = "#502746", Body = "#9C4777",
        Face = "#DA76A2", Edge = "#F6B9C1", Flash = "#FFF0DC";

    /// <summary>前三块断片撑开中心的剪影，小屑沿它们之间的空隙散开。</summary>
    private static readonly float[] ShardAngles = [-.22f, 3.48f, 4.60f, .75f, 2.54f, 5.66f, 1.62f, 3.98f];

    /// <summary>影子和预警在人物脚下，坠下的星体和抛起的碎屑在人物前方。</summary>
    private readonly PixelWorldCanvas ground, air;

    /// <summary>给每次碎星不同的碎屑分布，同次施放的图案保持连贯。</summary>
    private readonly int Seed;

    /// <summary>建立贴地与离地两张原版画布，交给本次施放回收。</summary>
    internal StarDropDrawing(Transform root, int seed, float radiusScale = 1f, bool opensRidges = false,
        Func<Vector2, bool> allows = null)
    {
        this.radiusScale = radiusScale;
        this.allows = allows;
        OpensRidges = opensRidges;
        Seed = seed;
        ground = new PixelWorldCanvas(root, "碎星 · 地面", RenderSortingLayerNames.Objects_4, -104,
            GroundSide, GroundSide, Density);
        air = new PixelWorldCanvas(root, "碎星 · 星体", RenderSortingLayerNames.EffectsTop_5, 1,
            AirSide, AirSide, Density);
    }

    /// <summary>分别推进地面预警、离地实色和触地后的短冲击。</summary>
    internal void Travel(Vector2 aim, Vector3 tip, float gather, float fall, bool released,
        Vector2 footprint, Vector3 size)
    {
        ground.Clear();
        air.Clear();
        ground.SetWorldScale(footprint.x, footprint.y);
        ground.Place(aim, false);
        float warning = Lerp(.64f, 1f, gather);
        DrawWarningRim(warning, aim, released ? Lerp(WarnFor, WarnFor + FallFor, fall) : WarnFor * gather);
        float weight = Lerp(.32f, .75f, fall);
        ground.Disc(GroundOrigin, Lerp(7.4f, 4.7f, fall), Lerp(3.4f, 2.3f, fall), Ink, weight);
        ground.Disc(GroundOrigin, Lerp(4.8f, 2.8f, fall), Lerp(1.9f, 1.1f, fall), Ink, weight);
        if (released)
        {
            air.SetWorldScale(Sqrt(size.x * size.y), size.z);
            air.Place((Vector2)tip + Vector2.up * tip.z, false);
            DrawStar(fall);
        }
        ground.Publish();
        air.Publish();
    }

    internal void Impact(Vector2 centre, float age, Vector2 footprint, Vector3 size)
    {
        ground.Clear();
        air.Clear();
        float plane = Sqrt(size.x * size.y);
        ground.SetWorldScale(footprint.x, footprint.y);
        air.SetWorldScale(plane, size.z);
        ground.Place(centre, false);
        air.Place(centre, false);
        DrawImpact(age, centre, ImpactRadius * Max(footprint.x, footprint.y) / plane);
        ground.Publish();
        air.Publish();
    }

    /// <summary>沿真实地面圆画出断续边缘，亮面集中在每段的尖端，并服从任务边界。</summary>
    /// <param name="opacity">边缘的可见程度。</param>
    private void DrawWarningRim(float opacity, Vector2 centre, float time)
    {
        float phase = (PixelMotion.Noise(Seed, 3) - .5f) * .6f;
        float extent = ImpactRadius * Density;
        ground.SpellInk(PixelSpellInk.StarRim, new Rect(GroundOrigin - Vector2.one * extent, Vector2.one * (extent * 2f)),
                new Vector4(GroundOrigin.x, GroundOrigin.y, Density, ImpactRadius), new Vector4(phase, opacity));
        SinkingLights(phase,extent,time,opacity);
        if (OpensRidges)
        {
            float spread = Lerp(.58f, 1f, InverseLerp(0f, WarnFor + FallFor, time));
            for (int index = 0; index < 8; index++)
            {
                float angle = phase + index * (PI / 4f);
                Vector2 outward = new(Cos(angle), Sin(angle));
                Vector2 side = new(-outward.y, outward.x);
                Vector2 tip = GroundOrigin + outward * (extent * spread);
                Vector2 root = GroundOrigin + outward * (extent * (spread - .23f));
                ground.Poly(Dark, opacity, root - side * 2f, tip - side * 3f, tip, root + side * 4f);
                ground.Poly(Face, opacity, root + side, tip, root + side * 3f);
            }
        }
        if (allows != null) ground.CutTiles(centre, allows);
    }

    /// <summary>星屑从缺口里浮出，向落点卷回。晶片有朝光面和背面，先投下影子再升起。</summary>
    private void SinkingLights(float phase,float extent,float time,float opacity)
    {
        float t=Clamp01(time/(WarnFor+FallFor));
        for(int i=0;i<8;i++)
        {
            float key=PixelMotion.Noise(Seed,i+26);
            float u=SmoothStep(0,1,InverseLerp(.19f*key,.85f+.14f*key,t));
            float theta=phase+PI*.25f*i+.23f*key+(1.24f-u)*u*1.76f;
            var outward=new Vector2(Cos(theta),Sin(theta));
            var tangent=new Vector2(-outward.y,outward.x);
            float rise=Sin(PI*u);
            float a=opacity*(.31f+.69f*rise)*(1-InverseLerp(.81f,1,u));
            var root=GroundOrigin+outward*extent*(.85f-.67f*u);
            float r=(.58f+.64f*key)*(.91f+.64f*rise);
            var tip=root-Vector2.up*(.73f+(2.51f+key*1.39f)*rise);
            var longSide=Vector2.Lerp(tangent,outward,u)*r*(1.5f+.77f*rise);
            var cross=new Vector2(-longSide.y,longSide.x)*(.48f+.19f*Cos(PI*(u+key)));
            ground.Disc(root,r*1.26f,r*.47f,Ink,a*.73f);
            ground.Poly(Dark,a,tip-longSide,tip-cross,tip+longSide,tip+cross);
            ground.Poly(Face,a,tip-longSide,tip-cross,tip+longSide);
            ground.Box(tip.x,tip.y,1.04f,1.2f,rise>.67f?Flash:Edge,a);
            if(rise>.63f)
            {
                var dust=tip-tangent*r*2.41f;
                ground.Box(dust.x,dust.y,1,1,Edge,a*.81f);
            }
        }
    }

    /// <summary>画两片错开的四尖星断面。坠落时暗面掀转，裂口张开，亮面偏向接地尖端。</summary>
    /// <param name="fall">起坠到触地的进度。</param>
    private void DrawStar(float fall)
    {
        float opened = SmoothStep(0f, 1f, InverseLerp(.06f, .84f, fall));
        float turn = Sin(Lerp(-1.1f, 1.02f, fall));
        float width = Lerp(.73f, 1.01f, opened);
        float tilt = Lerp(-.32f, .18f, fall);
        float split = Lerp(.25f, 1.65f, opened);

        Vector2 Left(float across, float up) =>
            AirOrigin + new Vector2(across * width + up * tilt - split, -up);
        Vector2 Right(float across, float up) =>
            AirOrigin + new Vector2(across * width + up * tilt + split, -up - turn);

        if (OpensRidges)
            DrawStarRidges(opened);

        if (fall > .22f)
        {
            float wake = InverseLerp(.22f, .81f, fall);
            Vector2 fleck = Left(-4f, 17f + 5f * wake);
            air.Poly(Dark, .7f * wake, fleck, fleck + new Vector2(-3f, -5f),
                fleck + new Vector2(1f, -3f));
            Vector2 chip = Right(8f, 13f + 6f * wake);
            air.Box(chip.x, chip.y, 2f, 2f, Face, .64f * wake);
        }

        air.Poly(Ink, 1f, Left(1f, 1f), Left(-6f, 7f), Left(-12f, 10f), Left(-6f, 11f),
            Left(-3f, 19f), Left(0f, 13f), Left(-2f, 9f), Left(2f, 5f));
        air.Poly(Body, 1f, Left(-5f, 8f), Left(-10f, 10f), Left(-5f, 10f), Left(-3f, 17f),
            Left(-1f, 13f), Left(-3f, 9f), Left(0f, 5f));
        air.Poly(Face, 1f, Left(-5f, 10f), Left(-3f, 16f), Left(-2f, 13f), Left(-4f, 8f), Left(-8f, 10f));
        air.Poly(Dark, 1f, Left(-5f, 8f), Left(-3f, 9f), Left(1f, 4f), Left(-1f, 4f));

        air.Poly(Ink, 1f, AirOrigin, Right(0f, 5f), Right(-2f, 8f), Right(1f, 13f),
            Right(4f, 16f - turn), Right(4f, 10f), Right(11f, 12f), Right(8f, 7f), Right(4f, 6f));
        air.Poly(Body, 1f, Right(-1f, 2f + turn), Right(1f, 5f), Right(-1f, 8f), Right(3f, 13f - turn),
            Right(3f, 9f), Right(9f, 11f), Right(7f, 8f), Right(3f, 7f));
        air.Poly(Dark, 1f, Right(3f, 7f), Right(3f, 9f), Right(9f, 11f), Right(7f, 8f));
        air.Poly(Face, 1f, Right(-1f, 3f + turn), Right(2f, 6f), Right(0f, 8f),
            Right(3f, 12f - turn), Right(4f, 8f), Right(6f, 9f), Right(3f, 6f));
        air.Poly(Edge, Lerp(.80f, 1f, opened), Right(-1f, 3f + turn), Right(1f, 7f), Right(3f, 8f), Right(2f, 6f));
    }

    /// <summary>中央高脊先破出，两翼的错层晶棱随下坠向两边翻开。</summary>
    /// <param name="opened">星体的断面展开进度。</param>
    private void DrawStarRidges(float opened)
    {
        Vector2 crown = AirOrigin - Vector2.up * Lerp(17f, 29f, opened);
        Vector2 core = AirOrigin + new Vector2(0f, -9f);
        float shoulder = Lerp(13f, 28f, opened);
        float keel = Lerp(8f, 15f, opened);
        Vector2 Hull(float across, float up) => AirOrigin + new Vector2(across * shoulder, -up);

        air.Poly(Ink, 1f, AirOrigin, Hull(-.55f, 4f), Hull(-1f, 19f), Hull(-.77f, 26f),
            Hull(-.28f, 22f), crown, Hull(.34f, 24f), Hull(.82f, 26f), Hull(1f, 19f), Hull(.59f, 5f));
        air.Poly(Dark, 1f, AirOrigin, Hull(-.53f, 5f), Hull(-.94f, 18f), Hull(-.56f, 14f),
            Hull(0f, keel), Hull(.55f, 15f), Hull(.94f, 19f), Hull(.56f, 6f));
        air.Poly(Body, 1f, Hull(-.94f, 19f), Hull(-.76f, 24f), Hull(-.27f, 21f),
            Hull(0f, keel), Hull(-.56f, 14f));
        air.Poly(Face, 1f, Hull(0f, keel), Hull(.33f, 23f), Hull(.80f, 24f), Hull(.94f, 19f),
            Hull(.55f, 15f));
        air.Poly(Ink, 1f, core, crown + new Vector2(-5f, 13f), crown, crown + new Vector2(6f, 12f));
        air.Poly(Body, 1f, core, crown + new Vector2(-3f, 13f), crown, crown + new Vector2(4f, 12f));
        air.Poly(Edge, 1f, core + Vector2.up * -2f, crown, crown + new Vector2(1.7f, 12f));

        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 tip = AirOrigin + new Vector2(side * Lerp(11f, 28f, opened), -Lerp(11f, 21f, opened));
            Vector2 elbow = Vector2.Lerp(core, tip, .60f);
            air.Poly(Ink, 1f, core, elbow + new Vector2(-side * 3f, -6f), tip,
                elbow + new Vector2(side * 3f, 3f));
            air.Poly(Face, 1f, core, elbow + new Vector2(-side * 2f, -4f), tip, elbow);
            air.Poly(Dark, 1f, core, elbow, tip, elbow + new Vector2(side, 2f));
            air.Poly(Body, 1f, core, elbow + new Vector2(side * 2f, 5f), tip,
                elbow + new Vector2(side * 5f, 1f));
        }
    }

    /// <summary>从实落点劈开薄面，最亮的一拍压在地上，星体断片从中间带着暗面翻出去。</summary>
    /// <param name="age">从实际触地算起的秒数。</param>
    private void DrawImpact(float age, Vector2 centre, float shardReach)
    {
        DrawImpactPlate(age, new Vector2(.98f, -.20f), .96f);
        DrawImpactPlate(age - .014f, new Vector2(-.95f, -.31f), .85f);
        DrawImpactPlate(age - .028f, new Vector2(-.35f, .94f), .62f);
        if (OpensRidges)
        {
            DrawImpactStar(age);
            for (int index = 0; index < 5; index++)
            {
                float angle = .42f + index * (2f * PI / 5f);
                DrawImpactPlate(age - .022f * index, new Vector2(Cos(angle), Sin(angle)),
                    index % 2 == 0 ? .96f : .76f);
            }
            DrawCraterFractures(age);
        }

        float press = 1f - SmoothStep(0f, 1f, InverseLerp(.024f, FlashFor, age));
        if (press > 0f)
        {
            float width = Lerp(.84f, 1.16f, InverseLerp(0f, .045f, age)) * radiusScale;
            float depth = Lerp(.42f, 1f, press) * radiusScale;
            Vector2 PressPoint(float across, float down) =>
                GroundOrigin + new Vector2(across * width, down * depth);

            ground.Poly(Body, .93f * press, PressPoint(-17f, 1f), PressPoint(-10f, -3f), PressPoint(-4f, -3f),
                PressPoint(0f, -6f), PressPoint(6f, -3f), PressPoint(17f, -3f), PressPoint(11f, 2f),
                PressPoint(5f, 2f), PressPoint(1f, 5f), PressPoint(-5f, 3f), PressPoint(-11f, 4f));
            ground.Poly(Edge, press, PressPoint(-15f, 1f), PressPoint(-7f, -2f), PressPoint(-2f, -2f),
                PressPoint(1f, -4f), PressPoint(7f, -2f), PressPoint(15f, -2f), PressPoint(8f, 1f),
                PressPoint(2f, 1f), PressPoint(-1f, 3f), PressPoint(-5f, 1f));
            ground.Poly(Flash, press * (1f - InverseLerp(.033f, .080f, age)),
                PressPoint(-11f, 0f), PressPoint(-3f, -1f), PressPoint(1f, -3f), PressPoint(5f, -1f),
                PressPoint(11f, -1f), PressPoint(3f, 1f), PressPoint(-2f, 1f), PressPoint(-5f, 2f));
        }

        if (allows != null) ground.CutTiles(centre, allows);

        for (int index = 0; index < ShardAngles.Length; index++)
            DrawShard(age, index, shardReach);
    }

    /// <summary>实撞后由中心压出星纹，星臂逐拍折断并向外退场。</summary>
    /// <param name="age">实际触地后经过的世界秒数。</param>
    private void DrawImpactStar(float age)
    {
        float extent = ImpactRadius * Density;
        for (int index = 0; index < 5; index++)
        {
            float local = age - (index % 3) * .012f;
            if (local < 0f || local >= .34f) continue;

            float angle = -.5f * PI + index * (2f * PI / 5f);
            Vector2 axis = new(Cos(angle), Sin(angle));
            Vector2 side = new(-axis.y, axis.x);
            float front = Lerp(.56f, .98f, PixelMotion.EaseOut(local / .10f));
            float retreat = InverseLerp(.12f, .34f, local);
            float root = Lerp(.02f, .82f, retreat);
            float width = Lerp(.25f, .065f, retreat);
            float alpha = 1f - SmoothStep(0f, 1f, retreat);
            Vector2 Arm(float along, float across) =>
                GroundOrigin + (axis * Lerp(root, front, along) + side * (across * width)) * extent;

            ground.Poly(Ink, alpha, Arm(0f, -.50f), Arm(.36f, -1f), Arm(.65f, -.53f),
                Arm(1f, 0f), Arm(.64f, .66f), Arm(.31f, 1f), Arm(0f, .52f));
            ground.Poly(Body, alpha, Arm(.05f, -.24f), Arm(.37f, -.78f), Arm(.93f, 0f),
                Arm(.61f, .42f), Arm(.32f, .73f));
            ground.Poly(Edge, alpha * (1f - InverseLerp(.09f, .24f, local)),
                Arm(.15f, -.13f), Arm(.38f, -.49f), Arm(.90f, 0f), Arm(.42f, .13f));
        }
    }

    /// <summary>触地后沿落击圆推出八片错层断口，到达外缘后逐片崩落收尽。</summary>
    /// <param name="age">触地后经过的世界秒数。</param>
    private void DrawCraterFractures(float age)
    {
        float extent = ImpactRadius * Density;
        float phase = (PixelMotion.Noise(Seed, 3) - .5f) * .6f;
        for (int index = 0; index < 8; index++)
        {
            float local = age - (index % 4) * .014f;
            if (local < 0f || local >= .32f) continue;

            float angle = phase + index * (PI / 4f);
            Vector2 outward = new(Cos(angle), Sin(angle));
            Vector2 side = new(-outward.y, outward.x);
            float front = Lerp(.34f, .95f, PixelMotion.EaseOut(local / .15f));
            float collapse = SmoothStep(0f, 1f, InverseLerp(.16f, .32f, local));
            float spread = Lerp(.24f, .065f, collapse);
            float alpha = 1f - collapse;
            Vector2 EdgeAt(float along, float across) =>
                GroundOrigin + (outward * along + side * (across * spread)) * extent;

            ground.Poly(Ink, alpha, EdgeAt(front - .27f, -.40f), EdgeAt(front - .17f, -1f),
                EdgeAt(front - .03f, -.77f), EdgeAt(front, .42f), EdgeAt(front - .09f, 1f),
                EdgeAt(front - .22f, .58f));
            ground.Poly(Body, alpha, EdgeAt(front - .17f, -.81f), EdgeAt(front - .04f, -.64f),
                EdgeAt(front - .015f, .44f), EdgeAt(front - .09f, .86f), EdgeAt(front - .14f, .15f));
            ground.Poly(Edge, alpha * (1f - InverseLerp(.07f, .19f, local)),
                EdgeAt(front - .05f, -.63f), EdgeAt(front - .02f, .43f), EdgeAt(front - .10f, .10f));
        }
    }

    /// <summary>一片薄面从触点压开，外缘先跑出去，根部随后撕开，留下短暂的暗边。</summary>
    /// <param name="age">这片薄面开始张开后的秒数。</param>
    /// <param name="outward">画布上从触点指向薄面外缘的方向。</param>
    /// <param name="reach">外缘最远能到达落击半径的比例。</param>
    private void DrawImpactPlate(float age, Vector2 outward, float reach)
    {
        if (age < 0f || age >= .22f) return;

        float front = Lerp(.53f, 1f, PixelMotion.EaseOut(age / .15f)) * reach * ImpactRadius * Density;
        float back = Lerp(-2f, front * .69f, SmoothStep(0f, 1f, InverseLerp(.026f, .165f, age)));
        float width = Lerp(1f, .30f, InverseLerp(.052f, .20f, age)) * Lerp(.52f, 1f, reach);
        float opacity = 1f - InverseLerp(.125f, .22f, age);
        float light = 1f - InverseLerp(.058f, .157f, age);
        Vector2 side = new(-outward.y, outward.x);
        Vector2 PlatePoint(float along, float across) =>
            GroundOrigin + outward * Lerp(back, front, along) + side * (across * width);

        ground.Poly(Ink, opacity, PlatePoint(0f, -.5f), PlatePoint(.27f, -2.7f), PlatePoint(.49f, -2.0f),
            PlatePoint(.72f, -4.8f), PlatePoint(1f, -.6f), PlatePoint(.83f, 1.1f), PlatePoint(.74f, 3.0f),
            PlatePoint(.51f, 2.1f), PlatePoint(.27f, 3.7f));
        ground.Poly(Body, opacity, PlatePoint(.08f, -.4f), PlatePoint(.34f, -1.8f), PlatePoint(.50f, -1.2f),
            PlatePoint(.72f, -3.6f), PlatePoint(.96f, -.7f), PlatePoint(.77f, .7f), PlatePoint(.70f, 1.9f),
            PlatePoint(.49f, 1.3f), PlatePoint(.27f, 2.5f));
        ground.Poly(Face, light * opacity, PlatePoint(.31f, -.7f), PlatePoint(.54f, -1.5f),
            PlatePoint(.72f, -3.5f), PlatePoint(.94f, -.7f), PlatePoint(.72f, .5f), PlatePoint(.51f, .3f));
        ground.Poly(Edge, light * light * opacity, PlatePoint(.56f, -1.4f), PlatePoint(.72f, -3.4f),
            PlatePoint(.92f, -.8f), PlatePoint(.71f, -1.9f));
    }

    /// <summary>单个混沌断片从触地点弹开，翻过亮面，回到地面时淡出。</summary>
    /// <param name="age">从触地算起的秒数。</param>
    /// <param name="index">该碎片在本次施放中的固定序号。</param>
    private void DrawShard(float age, int index, float shardReach)
    {
        bool heavy = index < 3;
        int key = index * 6 + 9;
        float angle = ShardAngles[index] + Lerp(-.16f, .16f, PixelMotion.Noise(Seed, key));
        float life = Lerp(heavy ? .28f : .16f, heavy ? .34f : .255f, PixelMotion.Noise(Seed, key + 1));
        float delay = heavy ? Max(0, index - 1) * .024f : Lerp(.028f, .072f, PixelMotion.Noise(Seed, key + 2));
        float elapsed = age - delay;
        if (elapsed < 0f || elapsed >= life) return;

        float progress = elapsed / life;
        float lift = Lerp(.48f, heavy ? .82f : 1.13f, PixelMotion.Noise(Seed, key + 3));
        float reach = shardReach * Lerp(heavy ? .79f : .48f, .99f,
            PixelMotion.Noise(Seed, key + 4));
        float flight = Clamp01(progress / (heavy ? .73f : .87f));
        float falling = 1f - flight;
        float height = 4f * lift * flight * falling + (heavy ? .41f * falling * falling : 0f);
        Vector2 outward = new(Cos(angle), Sin(angle));
        float distance = Lerp(heavy ? 4f : 2f, reach * Density, PixelMotion.EaseOut(progress));
        Vector2 at = AirOrigin + outward * distance - Vector2.up * (height * Density);
        float size = Lerp(heavy ? 7.3f : 2.8f, heavy ? 9.3f : 4.4f, PixelMotion.Noise(Seed, key + 5))
            * Lerp(1f, heavy ? .57f : .44f, InverseLerp(.28f, 1f, progress));
        float spin = angle + Lerp(-.18f, 2.6f, progress) * (index % 2 == 0 ? 1f : -1f);
        Vector2 axis = new(Cos(spin), Sin(spin));
        Vector2 side = new(-axis.y, axis.x);
        float width = size * Lerp(1f, .55f, Sin(flight * PI));
        Vector2 ShardPoint(float along, float across) => at + axis * (along * size) + side * (across * width);

        float opacity = 1f - InverseLerp(heavy ? .65f : .48f, 1f, progress);
        float light = 1f - InverseLerp(.15f, heavy ? .66f : .49f, progress);
        air.Poly(Ink, opacity, ShardPoint(1f, -.06f), ShardPoint(.31f, .31f), ShardPoint(-.07f, .55f),
            ShardPoint(-.68f, .14f), ShardPoint(-.43f, -.42f), ShardPoint(.16f, -.55f));
        air.Poly(Dark, opacity, ShardPoint(.80f, -.07f), ShardPoint(.22f, .22f), ShardPoint(-.08f, .40f),
            ShardPoint(-.50f, .12f), ShardPoint(-.34f, -.31f), ShardPoint(.14f, -.40f));
        air.Poly(Body, opacity, ShardPoint(.78f, -.09f), ShardPoint(.07f, .10f), ShardPoint(-.38f, .09f),
            ShardPoint(-.27f, -.27f), ShardPoint(.16f, -.37f));
        air.Poly(Edge, light * opacity, ShardPoint(.66f, -.10f), ShardPoint(.03f, .06f),
            ShardPoint(-.23f, -.17f), ShardPoint(.16f, -.31f));
    }

    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
