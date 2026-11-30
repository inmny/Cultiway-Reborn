using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把正式施放的手势、岩心位置和首次触点交给飞岩的画层。</summary>
internal sealed partial class LobStoneCast
{
    /// <summary>本次施放单独持有的像素画布。</summary>
    private LobStoneDrawing drawing;

    /// <summary>用原版整身贴图表现收肩、前上方送力和回正。</summary>
    /// <param name="actor">当前绘制的人物。</param>
    /// <param name="renderer">原版整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        return actor == Source && SourceAlive && PaintThrow(actor, renderer, forward, time);
    }

    internal static bool PaintThrow(Actor actor, SpriteRenderer renderer, Vector2 forward, float time)
    {
        if (time < 0f || time >= RecoverAt || renderer.sprite == null) return false;
        float pull = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .075f, time)) *
            (1f - Mathf.InverseLerp(.075f, ReleaseAt, time));
        float push = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.075f, ReleaseAt, time)) *
            (1f - PixelMotion.EaseOut(Mathf.InverseLerp(ReleaseAt, RecoverAt, time)));
        Vector3 shift = (Vector3)forward * (.24f * push - .15f * pull) +
            Vector3.forward * (.12f * push - .09f * pull);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .58f;
        bool right = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip;
        FormNativeSpriteDeformation.SetAction(renderer, shift, shoulder, renderer.transform.position, scale,
            null, new Vector2(.11f * push, -.10f * pull), flipX: right);
        return true;
    }

    /// <summary>依实际抛物线或已经发生的接触作画，地面投影始终使用地图坐标。</summary>
    private void Draw()
    {
        if (impactAt >= 0f)
        {
            drawing.Breaking(impactCentre, impact.Point, impact.Normal, flightDirection,
                Mathf.InverseLerp(ReleaseAt, ReleaseAt + flightTime, impactAt),
                time - impactAt, impactAt, impact.Kind == Ending.Ground, GroundAt);
            return;
        }

        float travel = released ? Mathf.InverseLerp(ReleaseAt, ReleaseAt + flightTime, time) : 0f;
        Vector3 centre = released ? CentreAt(time) : launch;
        Vector3 trail = released && appearance.Target > 1f ? CentreAt(Mathf.Max(ReleaseAt, time - .11f)) : centre;
        float form = released ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.012f, .095f, time));
        drawing.Airborne(centre, GroundAt(centre), trail, GroundAt(trail), released ? flightDirection : forward,
            travel, form, time, forward.y > .24f && (!released || time < ReleaseAt + .055f));
    }
}

/// <summary>飞岩的实色石面、贴地影子和从真实触点散开的石屑。</summary>
internal sealed partial class LobStoneDrawing : IDisposable
{
    /// <summary>岩块按直径不到一格绘制。碎片局限在触点周围，不铺开地表特效。</summary>
    private const int Size = 56, GrandSize = 288, Density = 16;
    private const float RockRadius = LobStoneCast.Radius, CrushTime = .055f;

    /// <summary>石色从深褐到浅赭。亮面与暗面都保持实色。</summary>
    private static readonly string[] Stone =
        { "#352A25", "#4B3930", "#664C3A", "#8F6B4D", "#B88D60", "#D8B484", "#E8CCA0" };

    /// <summary>不规则厚岩的顶脊、底脊和六条腰棱；轮廓和照明使用这些随身转动的面。</summary>
    private static readonly Vector3[] Corners =
    {
        new(-.31f, .13f, .89f), new(.21f, -.04f, -.95f),
        new(.97f, .11f, .11f), new(.46f, .78f, .27f), new(-.51f, .79f, -.06f),
        new(-.91f, -.07f, -.29f), new(-.48f, -.75f, .19f), new(.45f, -.81f, .07f)
    };

    /// <summary>先沿腰棱围出上半块，再围出下半块。</summary>
    private static readonly int[] Faces =
    {
        0, 2, 3, 0, 3, 4, 0, 4, 5, 0, 5, 6, 0, 6, 7, 0, 7, 2,
        1, 3, 2, 1, 4, 3, 1, 5, 4, 1, 6, 5, 1, 7, 6, 1, 2, 7
    };

    /// <summary>地图视角斜看石面，环境光固定在画面左上。</summary>
    private static readonly Vector3 View = new(0f, -.86f, .52f);
    private static readonly Vector3 Light = new Vector3(-.58f, -.47f, .66f).normalized;

    /// <summary>三张原版图层及可复用的小型绘制缓冲。</summary>
    private readonly PixelWorldCanvas ground, back, front;
    private readonly Vector3[] turned = new Vector3[Corners.Length];
    private readonly Vector2[] triangle = new Vector2[3];
    private readonly int seed;
    private readonly Vector2 middle;
    private readonly SpellAppearance appearance;

    /// <summary>影子放在人物脚下层，出手时按朝向选用人物前层或后层。</summary>
    /// <param name="root">本次施放的游戏画层根。</param>
    /// <param name="seed">本次施放固定的碎屑种子。</param>
    /// <param name="appearance">巨相随每份飞岩独立增长的尺度。</param>
    internal LobStoneDrawing(Transform root, int seed, SpellAppearance appearance)
    {
        this.seed = seed;
        this.appearance = appearance;
        int size = appearance.Target > 1f ? GrandSize : Size;
        middle = Vector2.one * (size * .5f);
        ground = new PixelWorldCanvas(root, "飞岩 · 地影", RenderSortingLayerNames.Objects_4, -108, size, size, Density);
        back = new PixelWorldCanvas(root, "飞岩 · 背手", RenderSortingLayerNames.Objects_4, -62, size, size, Density);
        front = new PixelWorldCanvas(root, "飞岩 · 岩身", RenderSortingLayerNames.EffectsTop_5, 1, size, size, Density);
    }

    /// <summary>地影跟随岩心的平面位置，石身按同一时刻的实际高度抬起。</summary>
    /// <param name="centre">当前真实岩心。</param>
    /// <param name="floor">岩心正下方的实际地表高度。</param>
    /// <param name="trail">较早一拍的真实岩心。</param>
    /// <param name="trailFloor">较早岩心下方的实际地表高度。</param>
    /// <param name="forward">投掷方向。</param>
    /// <param name="travel">真实飞行进度。</param>
    /// <param name="form">手边岩身的成形比例。</param>
    /// <param name="time">本份飞岩自起手起经过的时间。</param>
    /// <param name="behind">是否尚在人物背向一侧出手。</param>
    internal void Airborne(Vector3 centre, float floor, Vector3 trail, float trailFloor, Vector2 forward,
        float travel, float form, float time, bool behind)
    {
        float height = Mathf.Max(0f, centre.z - floor);
        float radius = RockRadius * Mathf.Lerp(.70f, 1f, form);
        StartFrame(centre, (Vector2)centre + Vector2.up * height);
        Shadow(middle, radius, height, form);
        PixelWorldCanvas layer = behind ? back : front;
        float spread = GrandSpread(time);
        if (spread > 0f)
        {
            Vector2 wake = (Vector2)(trail - centre) + Vector2.up * (trail.z - trailFloor - height);
            DrawShaleWake(layer, forward, travel, spread, height, form);
            DrawGrandMass(layer, middle, wake, forward, travel, spread, height, form, 0f);
        }
        if (form > 0f)
            DrawRock(layer, middle, Turning(forward, travel), radius, form, Vector2.zero, 0f);
        PublishFrame();
    }

    /// <summary>实心岩在接触面上短促压扁，再从原触点甩出几块沉屑和细碎边角。</summary>
    /// <param name="centre">停止飞行那一拍的岩心。</param>
    /// <param name="contact">实际触点。</param>
    /// <param name="normal">从触面朝岩石的法线。</param>
    /// <param name="forward">入射的水平朝向。</param>
    /// <param name="travel">发生接触时的飞行进度。</param>
    /// <param name="age">触点形成后已过去的世界秒数。</param>
    /// <param name="impactAt">触点形成时本份飞岩的施放时间。</param>
    /// <param name="landed">本次接触是否为触地。</param>
    /// <param name="floor">读取当前地面高度的入口。</param>
    internal void Breaking(Vector3 centre, Vector3 contact, Vector3 normal, Vector2 forward, float travel, float age,
        float impactAt, bool landed, Func<Vector2, float> floor)
    {
        float surface = floor(contact);
        Vector2 viewContact = (Vector2)contact + Vector2.up * (contact.z - surface);
        StartFrame(contact, viewContact);
        float spread = GrandSpread(impactAt);
        if (spread > 0f && landed) DrawGroundBreak(contact, forward, spread, age, floor);
        if (age < (spread > 0f ? .11f : CrushTime))
        {
            float press = Mathf.SmoothStep(0f, .57f, Mathf.InverseLerp(0f, .037f, age));
            Vector2 viewCentre = (Vector2)centre + Vector2.up * Mathf.Max(0f, centre.z - floor(centre));
            Vector2 separation = InPixels(viewCentre - viewContact);
            Vector2 against = separation.normalized;
            float fade = 1f - Mathf.InverseLerp(.034f, CrushTime, age);
            if (spread > 0f)
            {
                float massFade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.035f, .11f, age));
                DrawGrandMass(front, middle + separation * (1f - press), Vector2.zero, forward, travel, spread,
                    Mathf.Max(0f, centre.z - floor(centre)), massFade, press);
            }
            DrawRock(front, middle + separation * (1f - press), Turning(forward, travel), RockRadius, fade, against, press);
            Shadow(middle + InPixels(((Vector2)centre - (Vector2)contact) * (1f - press)), RockRadius,
                Mathf.Max(0f, centre.z - floor(centre)), fade);
        }

        if (spread > 0f) DrawShaleFall(centre, contact, normal, forward, travel, age, spread, landed, surface, floor);
        DrawShards(contact, normal, forward, age, landed, surface, floor);
        PublishFrame();
    }

    /// <summary>以触点和入射方向分散岩屑；粗粒先弹起、后落稳，边角稍晚散开。</summary>
    /// <param name="contact">真实碎裂起点。</param>
    /// <param name="normal">远离接触面的方向。</param>
    /// <param name="forward">原水平动势。</param>
    /// <param name="age">触点以来的世界秒数。</param>
    /// <param name="landed">是否因触地而碎开。</param>
    /// <param name="surface">触点下方的地表高度。</param>
    /// <param name="floor">取碎片投影下实际地表高度的入口。</param>
    private void DrawShards(Vector3 contact, Vector3 normal, Vector2 forward, float age, bool landed, float surface,
        Func<Vector2, float> floor)
    {
        Vector2 outward = normal;
        outward = landed || outward.sqrMagnitude < .04f ? forward : outward.normalized;
        Vector2 sideways = new(-outward.y, outward.x);
        for (int index = 0; index < 9; index++)
        {
            bool large = index < 3;
            int key = index * 8;
            float rand = PixelMotion.Noise(seed, key);
            float ageOfShard = age - (large ? .014f + .026f * rand : .050f + .053f * rand);
            float lifetime = large ? .32f + .09f * rand : .20f + .09f * rand;
            if (ageOfShard < 0f || ageOfShard >= lifetime) continue;

            float side = PixelMotion.Noise(seed, key + 1) * 2f - 1f;
            float speed = Mathf.Lerp(1.6f, 3.6f, PixelMotion.Noise(seed, key + 2)) * (large ? .72f : 1f);
            float rise = Mathf.Lerp(1.2f, 2.5f, PixelMotion.Noise(seed, key + 3));
            float startHeight = Mathf.Max(0f, contact.z - surface);
            float fallAt = (rise + Mathf.Sqrt(rise * rise + 42f * startHeight)) / 21f;
            float slide = Mathf.Min(ageOfShard, fallAt + .035f);
            Vector2 shift = (outward * (landed ? .44f : .78f) + sideways * side) *
                (speed * slide * (1f - .76f * slide));
            float floorHere = floor((Vector2)contact + shift);
            float ballistic = contact.z + rise * ageOfShard - 10.5f * ageOfShard * ageOfShard;
            float above = Mathf.Max(0f, ballistic - floorHere);
            float radius = (large ? .115f : .060f) * (.75f + rand * .6f);
            float lowest = Mathf.Max(0f, 1f - ageOfShard / .04f);
            Vector2 screen = middle + InPixels(shift + Vector2.up * (above - startHeight + radius * (1f - lowest)));
            float fade = 1f - Mathf.InverseLerp(lifetime * .64f, lifetime, ageOfShard);
            if (large)
            {
                Vector2 axis = new Vector2(Mathf.Cos(rand * 6f + slide * 17f), Mathf.Sin(rand * 6f + slide * 17f)) *
                    (radius * Density);
                Vector2 across = new(-axis.y, axis.x);
                front.Poly(Stone[2], fade, screen - axis, screen + across * .86f, screen + axis * 1.18f,
                    screen - across * .53f);
                front.Poly(Stone[4 + index % 2], fade, screen - axis, screen + across * .86f, screen + axis * .44f);
                Shadow(middle + InPixels(shift), radius, above, fade * .8f);
            }
            else front.Box(screen.x, screen.y, rand > .7f ? 2f : 1f, 1f, Stone[2 + index % 4], fade);
        }
    }

    /// <summary>由当前岩心的离地高度控制贴地影子的浓淡和大小。</summary>
    /// <param name="at">真实地面投影在画布中的位置。</param>
    /// <param name="radius">当前石身或碎片的尺寸。</param>
    /// <param name="height">当前距地的高度。</param>
    /// <param name="alpha">成形或消退程度。</param>
    private void Shadow(Vector2 at, float radius, float height, float alpha)
    {
        float width = radius * Density * Mathf.Lerp(1f, .70f, Mathf.Clamp01(height / 2.1f));
        float opacity = alpha * .44f / (1f + height * .65f);
        ground.Disc(at, width, Mathf.Max(1f, width * .53f), "#221C19", opacity * .55f);
        ground.Disc(at, width * .77f, Mathf.Max(.65f, width * .33f), "#1A1817", opacity);
    }

    /// <summary>把腰棱往前翻过一周的一部分，让同一块岩的亮暗面连续交换。</summary>
    /// <param name="forward">本次投掷方向。</param>
    /// <param name="travel">当前飞行进度。</param>
    private Quaternion Turning(Vector2 forward, float travel)
    {
        Vector3 axle = new(-forward.y, forward.x, 0f);
        return Quaternion.AngleAxis(22f + travel * 256f, axle) *
            Quaternion.AngleAxis(15f + PixelMotion.Noise(seed, 78) * 90f + travel * 42f, Vector3.forward);
    }

    /// <summary>画可见的实体面。接触时沿撞击轴挤压，背脊向两边略撑开。</summary>
    /// <param name="layer">原版前层或人物后层。</param>
    /// <param name="at">石心在画布的位置。</param>
    /// <param name="rotation">和飞行连续的当前姿态。</param>
    /// <param name="size">世界中的石身半径。</param>
    /// <param name="alpha">成形或碎裂时的可见程度。</param>
    /// <param name="against">画面中的接触轴。</param>
    /// <param name="press">接触后沿该轴的压缩程度。</param>
    private void DrawRock(PixelWorldCanvas layer, Vector2 at, Quaternion rotation, float size, float alpha,
        Vector2 against, float press)
    {
        for (int index = 0; index < Corners.Length; index++) turned[index] = rotation * Corners[index];
        for (int face = 0; face < Faces.Length; face += 3)
        {
            Vector3 first = turned[Faces[face]], second = turned[Faces[face + 1]], third = turned[Faces[face + 2]];
            Vector3 normal = Vector3.Cross(second - first, third - first).normalized;
            if (Vector3.Dot(normal, View) <= 0f) continue;
            float light = Mathf.Clamp01(.35f + Vector3.Dot(normal, Light) * .58f);
            int shade = Mathf.Clamp(Mathf.RoundToInt(light * (Stone.Length - 1)), 0, Stone.Length - 1);
            triangle[0] = Surface(first);
            triangle[1] = Surface(second);
            triangle[2] = Surface(third);
            layer.Poly(Stone[shade], alpha, triangle);
            if (face == 12 || face == 33)
            {
                Vector2 crease = Vector2.Lerp(triangle[0], (triangle[1] + triangle[2]) * .5f, .56f);
                layer.Box(crease.x, crease.y, 1f, 1f, Stone[Mathf.Max(0, shade - 2)], alpha);
            }
        }

        /// <summary>将转过的棱面投向俯视镜头，再施加接触形变。</summary>
        /// <param name="corner">本帧实际转过的石角。</param>
        Vector2 Surface(Vector3 corner)
        {
            Vector2 point = new Vector2(corner.x, -.52f * corner.y - .86f * corner.z) * (size * Density);
            return at + point * (1f + press * .34f) - against * (Vector2.Dot(point, against) * press * 1.34f);
        }
    }

    /// <summary>把地图上的位移转成纵轴向下的画布坐标。</summary>
    /// <param name="offset">以地块为单位的位移。</param>
    private static Vector2 InPixels(Vector2 offset) => new(offset.x * Density, -offset.y * Density);

    /// <summary>地面和空中画层各用自己的真实位置，清掉上一帧的透明画面。</summary>
    /// <param name="groundAt">地面位置。</param>
    /// <param name="airAt">加上原版离地投影后的位置。</param>
    private void StartFrame(Vector2 groundAt, Vector2 airAt)
    {
        ground.Place(groundAt, false);
        back.Place(airAt, false);
        front.Place(airAt, false);
        ground.Clear();
        back.Clear();
        front.Clear();
    }

    internal void SetSize(Vector3 size)
    {
        ground.SetWorldScale(size.x, size.y);
        back.SetWorldScale(size.x, size.y);
        front.SetWorldScale(size.x, size.y);
    }

    /// <summary>把本帧新增的像素交给原版画层。</summary>
    private void PublishFrame()
    {
        ground.Publish();
        back.Publish();
        front.Publish();
    }

    /// <summary>飞岩退出时统一回收画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        back.Dispose();
        front.Dispose();
    }
}
