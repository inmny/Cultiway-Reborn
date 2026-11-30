using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把真实飞行路段画成一枚亮芯木芽、离地窄影和分拍留下的卷叶。</summary>
internal sealed class WoodWispDrawing : IDisposable
{
    /// <summary>飞行停下之后，按照实际原因选择收尾。</summary>
    internal enum Ending
    {
        /// <summary>身体接触，在触点短促散开。</summary>
        Contact,
        /// <summary>格面挡住飞行，碎叶向来路退散。</summary>
        Blocked,
        /// <summary>飞空或失去目标，叶壳就地折暗。</summary>
        Faded
    }

    /// <summary>木萤与人物同镜头下使用的每格像素数，以及小型透明画布的边长。</summary>
    private const int Density = 14, CanvasSize = 88;

    /// <summary>尾叶按世界时间依次脱离，先翻薄再回暗。</summary>
    private const float LeafBeat = .046f, LeafLife = .235f;

    /// <summary>深绿暗缘、木背和苔绿叶面托住暖白芽芯。</summary>
    private const string Ink = "#203421", Bark = "#52432B", Wood = "#957043", Moss = "#64823D",
        Leaf = "#A8CF53", Light = "#DFF395", Glint = "#FFF9DC", Shield = "#A8D4AF";

    /// <summary>本次画布中心以及只画在地面、空中的两个画层。</summary>
    private readonly Vector2 Middle;
    private readonly PixelWorldCanvas shadow, air;

    /// <summary>巨相叶冠按实际世界时间生长。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>每枚尾叶保留飞行当时的坐标、方向和时点。</summary>
    private readonly Queue<TrailLeaf> trail = new();
    private readonly int seed;
    private float nextLeaf = -1f, confirmedAt = -1f;
    private bool shielded;
    private int leafCount;

    /// <summary>已经脱离木萤的尾叶。</summary>
    /// <param name="point">脱离处的真实空中位置。</param><param name="axis">脱离时在画面中的飞行朝向。</param>
    /// <param name="at">脱离的世界时点。</param><param name="index">固定这一枚细叶的翻转和偏移。</param>
    private readonly struct TrailLeaf(Vector3 point, Vector2 axis, float at, int index)
    {
        /// <summary>脱离处的实际位置和飞行朝向。</summary>
        internal readonly Vector3 Point = point;
        internal readonly Vector2 Axis = axis;

        /// <summary>脱离的世界时点和用来稳定翻转的序号。</summary>
        internal readonly float At = at;
        internal readonly int Index = index;
    }

    /// <summary>建立随同一次施放回收的影子与主体画层。</summary>
    /// <param name="root">本次施放在原版画面中的根。</param><param name="seed">每次施放的稳定种子。</param>
    /// <param name="appearance">巨相的最终尺寸与生长时间。</param>
    internal WoodWispDrawing(Transform root, int seed, SpellAppearance appearance)
    {
        this.seed = seed;
        this.appearance = appearance;
        int size = appearance.Target > 1f ? 288 : CanvasSize;
        Middle = Vector2.one * (size * .5f);
        shadow = new PixelWorldCanvas(root, "木萤 · 地影", RenderSortingLayerNames.Objects_4, -108,
            size, size, Density);
        air = new PixelWorldCanvas(root, "木萤 · 叶壳", RenderSortingLayerNames.EffectsTop_5, 1,
            size, size, Density);
    }

    /// <summary>在实际走过的小段内按拍留下尾叶，接触之后的路径不再采样。</summary>
    /// <param name="from">本段木萤起点。</param><param name="to">本段真正到达的位置。</param>
    /// <param name="direction">本段的飞行方向。</param><param name="start">本段开始时点。</param>
    /// <param name="end">本段真正停止的时点。</param>
    internal void LeaveTrail(Vector3 from, Vector3 to, Vector2 direction, float start, float end)
    {
        if (nextLeaf < 0f) nextLeaf = start + LeafBeat * .65f;
        Vector2 segment = Offset(to, from);
        Vector2 axis = segment.sqrMagnitude > .0001f ? segment.normalized : new Vector2(direction.x, -direction.y);
        while (nextLeaf <= end)
        {
            if (nextLeaf >= start && (to - from).sqrMagnitude > .000001f)
            {
                Vector3 point = Vector3.Lerp(from, to, Mathf.InverseLerp(start, end, nextLeaf));
                trail.Enqueue(new TrailLeaf(point, axis, nextLeaf, leafCount++));
            }
            nextLeaf += LeafBeat;
        }
    }

    /// <summary>在真实回执到达时开始扣血或护盾的短闪。</summary>
    /// <param name="at">回执的世界时点。</param><param name="shield">是否仅有护盾吸收。</param>
    internal void Confirm(float at, bool shield)
    {
        confirmedAt = at;
        shielded = shield;
    }

    /// <summary>影子对准实际脚下位置，依次叠加旧尾叶、叶壳和结局反馈。</summary>
    /// <param name="position">木萤的当前位置。</param><param name="direction">木萤的真实来向。</param>
    /// <param name="time">本次施放已经过去的世界秒数。</param><param name="gather">聚光进度。</param>
    /// <param name="endAt">实际停飞时点，尚未停飞时为负。</param><param name="point">真实接触点或停飞处。</param>
    /// <param name="ending">本次停飞的实际原因。</param>
    internal void Draw(Vector3 position, Vector2 direction, float time, float gather, float endAt, Vector3 point,
        Ending ending, float? visibleSize = null)
    {
        shadow.Place(position, false);
        air.Place(Project(position), false);
        shadow.Clear();
        air.Clear();
        bool canopy = (visibleSize ?? appearance.Target) > 1f;
        float trailLife = canopy ? .46f : LeafLife;
        while (trail.Count > 0 && time - trail.Peek().At >= trailLife) trail.Dequeue();
        foreach (TrailLeaf leaf in trail)
        {
            if (time - leaf.At < LeafLife) DrawTrail(leaf, position, time);
            if (canopy && leaf.Index % 2 == 0)
                DrawCanopyTrail(leaf, position, time, trailLife);
        }

        Vector2 axis = new(direction.x, -direction.y);
        float age = endAt < 0f ? 0f : time - endAt;
        float form = Mathf.SmoothStep(0f, 1f, gather);
        if (canopy)
        {
            float growth = visibleSize.HasValue ? (visibleSize.Value - 1f) * .38f :
                Mathf.Min(1.7f, (appearance.At(endAt < 0f ? time : endAt, appearance.Seconds) - 1f) * .38f);
            DrawCrown(axis, time, growth * form, endAt < 0f ? -1f : age,
                Middle + Offset(point, position), ending);
        }
        if (endAt < 0f || ending == Ending.Faded)
        {
            float fold = endAt < 0f ? 1f : 1f - Mathf.Clamp01(age / .13f);
            DrawShell(axis, time, form * fold, fold);
        }
        else DrawContact(Middle + Offset(point, position), axis, age, time, ending == Ending.Blocked);

        float shadowStrength = form * (1f - Mathf.Clamp01(age / .12f)) / (1f + position.z * .52f);
        if (shadowStrength > 0f)
        {
            shadow.Disc(Middle, 4.2f, 1.6f, Ink, .38f * shadowStrength);
            shadow.Bar(Middle - axis * 2f, Middle + axis * 2f, .65f, Ink, .61f * shadowStrength);
        }
        shadow.Publish();
        air.Publish();
    }

    /// <summary>沿真实走过的路线留下翻落的阔叶，源自不同节拍的叶片逐片变薄。</summary>
    /// <param name="leaf">尾叶脱离时的坐标和朝向。</param>
    /// <param name="position">当前画布的世界位置。</param>
    /// <param name="time">本次施放已过的时间。</param>
    /// <param name="life">巨相尾叶保留时间。</param>
    private void DrawCanopyTrail(TrailLeaf leaf, Vector3 position, float time, float life)
    {
        float age = Mathf.Clamp01((time - leaf.At) / life);
        float spread = leaf.Index % 4 == 0 ? -1f : 1f;
        Vector2 across = new(-leaf.Axis.y, leaf.Axis.x);
        Vector2 direction = (leaf.Axis * .34f + across * spread).normalized;
        Vector2 basePoint = Middle + Offset(leaf.Point, position);
        Vector2 tip = basePoint + direction * (9f + 14f * age) + Vector2.up * (14f * Mathf.Sin(age * Mathf.PI));
        float length = (15f + 4f * PixelMotion.Noise(seed, leaf.Index)) * (1f - age);
        float width = length * (.10f + .18f * Mathf.Abs(Mathf.Cos(age * 6f)));
        DrawLeaf(tip, direction, length, width, age < .48f ? Leaf : Wood);
    }

    /// <summary>巨相将内芽包进错拍翻转的木背与阔叶，叶冠退场由飞行结果决定。</summary>
    /// <param name="axis">真实行进方向投到画布上的轴。</param>
    /// <param name="time">本次施放的经过时间。</param>
    /// <param name="growth">目前叶冠生长的程度。</param>
    /// <param name="age">停飞后的时间，仍在飞行时为负。</param>
    /// <param name="touch">触点相对当前空中画布的位置。</param>
    /// <param name="ending">区分命中、撞墙与自然折叶。</param>
    private void DrawCrown(Vector2 axis, float time, float growth, float age, Vector2 touch, Ending ending)
    {
        if (growth <= .015f) return;
        Vector2 cross = new(-axis.y, axis.x);
        if (age >= 0f && ending != Ending.Faded)
        {
            for (int index = 0; index < 7; index++)
            {
                float progress = (age - index * .021f) / (.27f + index * .012f);
                if (progress is < 0f or >= 1f) continue;
                float spread = (index - 3f) * .48f;
                float forward = ending == Ending.Blocked ? -1f : (index % 2 == 0 ? .64f : -.52f);
                Vector2 drift = (axis * forward + cross * spread).normalized;
                float length = (12f + 10f * PixelMotion.Noise(seed, index)) * growth * (1f - progress);
                float lift = Mathf.Sin(progress * Mathf.PI) * (index % 2 == 0 ? 27f : 13f);
                Vector2 tip = touch + drift * (length + growth * 33f * PixelMotion.EaseOut(progress)) +
                    Vector2.up * (growth * (lift - progress * progress * 14f));
                DrawLeaf(tip, drift, length, length * .28f, progress < .38f && ending == Ending.Contact ? Light : Wood);
            }
            return;
        }

        float fold = age < 0f ? 1f : 1f - Mathf.Clamp01(age / .18f);
        float size = growth * fold;
        if (size <= .015f) return;
        Vector2 nose = Middle + axis * (7f * size);
        Vector2 tail = Middle - axis * (22f * size);
        shadow.Disc(Middle - axis * (11f * size), 19f * size, 8f * size, Ink, .55f * fold);

        // 叶根由同一条木背分出，脚下的扇影和上举的叶尖分别绘制。
        air.Bar(tail, nose, 3.2f * size, Bark, fold);
        for (int index = 0; index < 6; index++)
        {
            int side = index % 2 == 0 ? 1 : -1;
            int tier = index / 2;
            float turn = Mathf.Sin(time * 19f - tier * 1.1f + side * .65f);
            float width = (4f + 2f * Mathf.Abs(turn)) * size;
            Vector2 root = Vector2.Lerp(nose, tail, .18f + tier * .28f);
            Vector2 spread = (-axis * (15f + tier * 7f) + cross * (side * (18f + tier * 7f))) * size;
            Vector2 lift = Vector2.up * ((12f + tier * 4f) + turn * (7f + tier * 2f)) * size;
            Vector2 tip = root + spread + lift;
            Vector2 blade = (tip - root).normalized;
            Vector2 rim = new Vector2(-blade.y, blade.x) * width;
            Vector2 shoulder = Vector2.Lerp(root, tip, .58f);
            shadow.Bar(root, root + spread, width * .42f, Ink, .46f * fold);
            air.Poly(Ink, fold, root, shoulder + rim, tip, shoulder - rim * .74f);
            air.Poly(turn > -.15f ? Leaf : Wood, fold, root, shoulder + rim * .72f,
                Vector2.Lerp(shoulder, tip, .86f), shoulder - rim * .46f);
            air.Bar(Vector2.Lerp(root, shoulder, .3f), Vector2.Lerp(shoulder, tip, .59f),
                .92f * size, turn > -.15f ? Light : Bark, fold);

            for (int vein = 1; vein <= tier + 2; vein++)
            {
                float at = .29f + vein * .12f;
                Vector2 joint = Vector2.Lerp(root, tip, at);
                air.Bar(joint, joint + rim * (.66f - vein * .1f) + blade * (4f * size),
                    .55f * size, turn > -.15f ? Moss : Bark, fold);
            }
        }
    }

    /// <summary>尖芽有一块持续发亮的内面，前后两片叶壳错拍翻露木背。</summary>
    /// <param name="axis">画布中的飞行方向。</param><param name="time">从受理起经过的时间。</param>
    /// <param name="form">叶壳的成形或收拢程度。</param><param name="fade">收拢时的可见程度。</param>
    private void DrawShell(Vector2 axis, float time, float form, float fade)
    {
        if (form <= .04f) return;
        Vector2 upper = new(axis.y, -axis.x);
        float beat = time * 33f + PixelMotion.Noise(seed, 0) * 3f;
        float curl = Mathf.Sin(beat);
        float lowerCurl = Mathf.Sin(beat + 1.9f);
        float length = Mathf.Lerp(.30f, 1f, form);
        float width = Mathf.Lerp(.45f, 1f, form);
        float opacity = Mathf.Clamp01(fade * 2f);
        float seam = curl * .27f;
        Vector2 At(float along, float across) => Middle + axis * (along * length) + upper * (across * width);

        air.Poly(Ink, opacity, At(4f, .15f), At(1.45f, 2.6f), At(-1.3f, 2.05f), At(-4.15f, .7f),
            At(-3.25f, -.25f), At(-4.9f, -1.1f), At(-1.65f, -2.55f), At(1.6f, -1.85f));
        air.Poly(Bark, opacity, At(3.35f, .12f), At(.35f, .7f), At(-2.7f, .25f),
            At(-3.85f, -.95f), At(-1.6f, -1.95f), At(1.35f, -1.35f));
        air.Poly(Ink, opacity, At(-.55f, .4f), At(-1.55f, 1.2f + curl * 1.2f),
            At(-5.55f, 1.55f + curl * 2f), At(-4.45f, .25f), At(-2.35f, -.12f));
        air.Poly(curl > 0f ? Moss : Bark, opacity, At(-.9f, .48f), At(-2.05f, .92f + curl * .88f),
            At(-4.75f, 1.18f + curl * 1.7f), At(-3.95f, .4f), At(-2.38f, .15f));
        air.Poly(curl > 0f ? Leaf : Wood, opacity, At(-1.55f, .8f + curl * .53f),
            At(-4.55f, 1.08f + curl * 1.63f), At(-3.03f, .71f + curl * .61f));

        air.Poly(Ink, opacity, At(.45f, -.18f), At(-.65f, -1.1f - lowerCurl * .47f),
            At(-2.7f, -1.37f - lowerCurl * 1.04f), At(-5.1f, -.8f - lowerCurl * 1.58f), At(-3.9f, .05f));
        air.Poly(lowerCurl > 0f ? Bark : Moss, opacity, At(-.18f, -.4f), At(-2.5f, -1.18f - lowerCurl * .8f),
            At(-4.45f, -.76f - lowerCurl * 1.37f), At(-3.42f, -.16f));
        air.Poly(lowerCurl > 0f ? Wood : Leaf, opacity, At(-.8f, -.68f),
            At(-4.22f, -.74f - lowerCurl * 1.28f), At(-2.48f, -.92f - lowerCurl * .36f));

        air.Poly(Leaf, opacity, At(3.3f, .19f), At(1.35f, 2.1f + seam), At(-.25f, 1.77f + seam),
            At(-2.75f, .48f), At(-1.13f, -1.22f + seam), At(1.6f, -1.12f));
        air.Poly(Light, opacity, At(3.15f, .29f), At(1.24f, 1.79f + seam), At(-.22f, 1.41f + seam),
            At(-2.1f, .42f), At(-.65f, -.73f + seam), At(1.38f, -.72f));
        if (fade >= .65f)
            air.Poly(Glint, opacity, At(2.72f, .31f), At(.95f, 1.53f + seam),
                At(-.55f, 1.17f + seam), At(-1.58f, .39f), At(-.28f, -.38f + seam), At(1.17f, -.46f));
    }

    /// <summary>尾叶留在脱离处，向两侧交错飘开，逐拍变薄和变暗。</summary>
    /// <param name="leaf">尾叶脱离时的资料。</param><param name="position">当前画布跟随的位置。</param>
    /// <param name="time">当前世界时点。</param>
    private void DrawTrail(TrailLeaf leaf, Vector3 position, float time)
    {
        float age = (time - leaf.At) / LeafLife;
        Vector2 axis = leaf.Axis;
        Vector2 side = new Vector2(-axis.y, axis.x) * (leaf.Index % 2 == 0 ? 1f : -1f);
        float variation = PixelMotion.Noise(seed, leaf.Index + 1);
        Vector2 at = Middle + Offset(leaf.Point, position) +
            (side * Mathf.Lerp(1.7f, 3.4f, variation) + Vector2.down * 1.35f) * age * age;
        Vector2 lean = (axis + side * (.16f + age * 1.05f)).normalized;
        float turn = Mathf.Cos(age * 4.7f + variation * .65f);
        float length = Mathf.Lerp(5.1f, 1.7f, age);
        float width = (.62f + 1.12f * Mathf.Abs(turn)) * (1f - .48f * age);
        string face = age < .32f ? Light : turn > 0f ? Leaf : age < .74f ? Wood : Bark;
        DrawLeaf(at + lean * (length * .5f), lean, length, width, face);
    }

    /// <summary>从真实触点敲开芽芯，尖片先分家，再各自翻暗；受阻只往回溅。</summary>
    /// <param name="at">触点所在的像素位置。</param><param name="axis">木萤到达的方向。</param>
    /// <param name="age">接触后经过的时间。</param><param name="time">本次施放的当前世界时点。</param>
    /// <param name="blocked">是否被地形或边界拦下。</param>
    private void DrawContact(Vector2 at, Vector2 axis, float age, float time, bool blocked)
    {
        Vector2 side = new(-axis.y, axis.x);
        float sinceConfirm = time - confirmedAt;
        bool confirmed = confirmedAt >= 0f && sinceConfirm >= 0f && sinceConfirm < .055f;
        float flash = 1f - Mathf.Clamp01(age / .060f);
        if (confirmed) flash = Mathf.Max(flash, (1f - sinceConfirm / .055f) * .76f);
        if (flash > .08f)
        {
            air.Poly(Ink, 1f, at + axis * (1.2f + flash), at + side * (1.5f + flash),
                at - axis * (2.4f + flash * 2.1f), at - side * (1.1f + flash));
            air.Poly(blocked ? Wood : confirmed && shielded ? Shield : Glint, 1f,
                at + axis * (1f + flash * .72f), at + side * (1f + flash * .66f),
                at - axis * (1.55f + flash * 1.95f), at - side * (.75f + flash * .65f));
        }

        for (int index = 0; index < (blocked ? 2 : 3); index++)
        {
            float delay = index * .015f;
            float life = Mathf.InverseLerp(delay, .14f + index * .031f, age);
            if (age < delay || life >= 1f) continue;
            float back = blocked ? -1.15f : index == 0 ? .42f : -.52f;
            float spread = index == 0 ? -.95f : index == 1 ? .74f : -.12f;
            Vector2 drift = (axis * back + side * spread).normalized;
            float travel = PixelMotion.EaseOut(life) * (index == 0 ? 9.8f : 7.4f);
            float length = (index == 2 ? 3.8f : 5f) * (1f - .69f * life);
            float width = (1.42f - life * .78f) * (index == 2 ? .82f : 1f);
            Vector2 tip = at + drift * (travel + length) + Vector2.down * (2.3f * life * life);
            string face = blocked || life > .62f ? Wood : life > .27f ? Leaf : index == 0 ? Glint : Light;
            DrawLeaf(tip, drift, length, width, face);
        }
    }

    /// <summary>一枚尖头薄叶，侧过来时亮面会随叶面一起变窄。</summary>
    /// <param name="tip">叶尖位置。</param><param name="axis">叶尖朝向。</param><param name="length">像素长度。</param>
    /// <param name="width">叶面厚度。</param><param name="color">叶面颜色。</param>
    private void DrawLeaf(Vector2 tip, Vector2 axis, float length, float width, string color)
    {
        Vector2 side = new Vector2(-axis.y, axis.x) * width;
        Vector2 shoulder = tip - axis * (length * .43f);
        air.Poly(Ink, 1f, tip, shoulder + side, tip - axis * length, shoulder - side * .78f);
        air.Poly(color, 1f, tip - axis * (length * .13f), shoulder + side * .68f,
            tip - axis * (length * .83f), shoulder - side * .42f);
    }

    /// <summary>离地高度投到原版俯视画面的竖直方向。</summary>
    /// <param name="point">实际空间坐标。</param>
    private static Vector2 Project(Vector3 point) => new(point.x, point.y + point.z);

    /// <summary>换算成相对画布中心且向下为正的像素位置。</summary>
    /// <param name="point">要绘制的世界点。</param><param name="centre">本帧的画布中心。</param>
    private static Vector2 Offset(Vector3 point, Vector3 centre)
    {
        Vector2 offset = Project(point) - Project(centre);
        return new Vector2(offset.x, -offset.y) * Density;
    }

    /// <summary>回收本招的两个画层。</summary>
    public void Dispose()
    {
        shadow.Dispose();
        air.Dispose();
    }
}
