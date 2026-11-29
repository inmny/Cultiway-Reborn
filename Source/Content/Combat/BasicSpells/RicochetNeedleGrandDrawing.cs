using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>将回针已经走过的直段展开成地面钢脊，折点的镜棱从实际墙面拔起。</summary>
/// <param name="root">本次回针的画层根节点。</param>
/// <param name="appearance">巨相尺寸及生长时长。</param>
internal sealed class RicochetNeedleGrandDrawing(Transform root, SpellAppearance appearance) : IDisposable
{
    /// <summary>停针后，末端和已经展开的钢脊收尽所需时间。</summary>
    internal const float ContactLife = 1.18f;

    /// <summary>固定地面与空中的像素网，每格绘制十二像素。</summary>
    private const int Density = 12, CanvasSize = 448;
    private static readonly Vector2 Middle = Vector2.one * (CanvasSize * .5f);

    /// <summary>暗钢轮廓、错落的钢脊折面，以及墙面摩擦后的铜白色棱边。</summary>
    private const string Ink = "#202c35", Dark = "#374e60", Steel = "#688798", Bright = "#abcbd2",
        Edge = "#e9fbef", Brass = "#e8b57e", Hot = "#fff1d0";

    /// <summary>贴地钢纹画在地表装饰上，针身和镜棱再盖在钢纹上方。</summary>
    private readonly PixelWorldCanvas ground = new(root, "回针 · 钢脊地纹", RenderSortingLayerNames.EffectsTop_5, 0,
        CanvasSize, CanvasSize, Density);
    private readonly PixelWorldCanvas air = new(root, "回针 · 折壁巨相", RenderSortingLayerNames.EffectsTop_5, 2,
        CanvasSize, CanvasSize, Density);

    /// <summary>两次反弹最多给出两个真实折点，命中另存末端触点。</summary>
    private readonly List<WallTurn> turns = new(2);
    private (Vector3 Point, float At)? hit;

    /// <summary>墙面反弹和实际针心改向的位置。</summary>
    /// <param name="Knee">确认反弹时的针心。</param>
    /// <param name="Point">墙面上确认的接触点。</param>
    /// <param name="Normal">墙面的朝外方向。</param>
    /// <param name="At">反弹发生的时点。</param>
    private readonly struct WallTurn(Vector2 knee, Vector3 point, Vector2 normal, float at)
    {
        internal readonly Vector2 Knee = knee, Normal = normal;
        internal readonly Vector3 Point = point;
        internal readonly float At = at;
    }

    /// <summary>直段在碰撞结果确认后分折。</summary>
    /// <param name="knee">改向前后的实际针心。</param>
    /// <param name="point">实际墙面接触点。</param>
    /// <param name="normal">墙面的朝外方向。</param>
    /// <param name="at">实际反弹时点。</param>
    internal void Turn(Vector2 knee, Vector3 point, Vector2 normal, float at) => turns.Add(new(knee, point, normal, at));

    /// <summary>将末端钢片的展开点钉在实际触身处。</summary>
    /// <param name="point">碰撞算出的触身点。</param>
    /// <param name="at">实际触身时点。</param>
    internal void Touch(Vector3 point, float at) => hit = (point, at);

    /// <summary>先从实际路段展开地脊，再绘飞行针身与各自独立退去的折壁和命中钢片。</summary>
    /// <param name="foot">施术者的出手脚点。</param>
    /// <param name="needle">当前针心的实际世界坐标。</param>
    /// <param name="direction">针身这一刻的方向。</param>
    /// <param name="time">本次施放已推进的世界时间。</param>
    /// <param name="release">实际出手时点。</param>
    /// <param name="flying">针是否尚未停止。</param>
    /// <param name="endAt">实际停止的时点。</param>
    internal void Draw(Vector2 foot, Vector2 needle, Vector2 direction, float time, float release, bool flying, float endAt)
    {
        ground.Place(foot, false);
        air.Place(foot, false);
        ground.Clear();
        air.Clear();

        float form = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, release, time));
        float fullExtent = Mathf.Clamp(appearance.Target, 1f, 14f);
        float extent = Mathf.Clamp(Mathf.Max(appearance.At(time, appearance.Seconds), fullExtent * .54f * form),
            1f, fullExtent) * Density;
        float fade = flying ? 1f : 1f - Mathf.InverseLerp(.06f, ContactLife, time - endAt);
        Vector2 axis = Downwards(direction);
        Vector2 head = ToPixel(needle, foot);
        if (time < release)
            DrawHeel(Middle, axis, extent * form, form);
        else
        {
            Vector2 start = Middle;
            float stepAt = release;
            foreach (var turn in turns)
            {
                Vector2 knee = ToPixel(turn.Knee, foot);
                DrawLeg(start, knee, extent, fade, time - stepAt);
                DrawMirror(ToPixel(turn.Point, foot), Downwards(turn.Normal), extent, time - turn.At);
                start = knee;
                stepAt = turn.At;
            }
            DrawLeg(start, head, extent, fade, time - stepAt);
        }

        if (flying && form > 0f)
            DrawBlade(head, axis, extent * form, form);
        if (hit is { } contact)
            DrawCrown(ToPixel(contact.Point, foot), axis, extent, time - contact.At);

        ground.Publish();
        air.Publish();
    }

    /// <summary>脚下两片钢尾向相反侧打开，指出第一段出手方向。</summary>
    private void DrawHeel(Vector2 point, Vector2 axis, float extent, float alpha)
    {
        Vector2 cross = Side(axis);
        Vector2 nose = point + axis * (.36f * extent);
        for (int bank = -1; bank <= 1; bank += 2)
        {
            Vector2 edge = cross * (bank * extent);
            ground.Poly(Ink, alpha * .86f, nose, point - axis * (.34f * extent) + edge * .68f,
                point - axis * (.26f * extent) + edge * .31f, point);
            ground.Bar(nose, point - axis * (.34f * extent) + edge * .68f, 1.65f, Bright, alpha);
        }
        ground.Bar(point - axis * (.18f * extent), point + axis * (.32f * extent),
            1f, Brass, alpha);
    }

    /// <summary>按已走过的路铺一段带箭纹的钢脊，长度由实针逐帧给出。</summary>
    /// <param name="from">已确认的直段起点。</param>
    /// <param name="to">本帧针头或已确认的折点。</param>
    /// <param name="extent">当前巨相尺度。</param>
    /// <param name="alpha">整段从停针到收尽的淡出程度。</param>
    /// <param name="age">从这段真实起点开始经过的时间。</param>
    private void DrawLeg(Vector2 from, Vector2 to, float extent, float alpha, float age)
    {
        Vector2 line = to - from;
        if (line.sqrMagnitude < 4f || alpha <= 0f) return;
        Vector2 axis = line.normalized, wing = Side(axis) * (.22f * extent);
        ground.Poly(Ink, alpha * .8f, from - wing * .46f, to - wing, to + wing, from + wing * .46f);
        ground.Poly(Dark, alpha * .86f, from, to, to + wing, from + wing * .46f);
        ground.Bar(from, to, 1.25f, Bright, alpha * .88f);
        int ribs = Mathf.Clamp(Mathf.CeilToInt(line.magnitude / (Density * .45f)), 1, 14);
        for (int rib = 0; rib < ribs; rib++)
        {
            float along = (rib + .5f) / ribs;
            Vector2 joint = Vector2.Lerp(from, to, along), tip = joint + axis * 3f;
            Vector2 edge = wing * Mathf.Lerp(.46f, 1f, along);
            ground.Poly(Steel, alpha * .9f, joint - edge, tip, joint + edge, joint + axis);
        }

        float spread = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.04f, .30f, age));
        float reach = extent * Mathf.Min(.61f, line.magnitude / Density * .23f) * spread;
        if (reach < 2f) return;
        Vector2 cross = Side(axis);
        for (int bank = -1; bank <= 1; bank += 2)
        for (int plate = 0; plate < 3; plate++)
        {
            float along = .26f + plate * .27f;
            Vector2 seam = Vector2.Lerp(from, to, along) + wing * (.46f * bank);
            Vector2 outer = seam + (cross * bank - axis * .44f) * (reach * (1f - .16f * plate));
            Vector2 notch = Vector2.Lerp(seam, outer, .52f) + axis * (.06f * extent);
            ground.Poly(Ink, alpha * .74f, seam + axis * 4f, outer, notch, seam - axis * 3f);
            ground.Poly(Steel, alpha * .85f, seam + axis * 4f, outer, notch);
            ground.Bar(seam + axis * 4f, outer, 2f, Bright, alpha * .9f);
        }
    }

    /// <summary>巨针以实际针心作尖端参照，厚钢侧面向上托起，钢尾分棱。</summary>
    private void DrawBlade(Vector2 point, Vector2 axis, float extent, float alpha)
    {
        Vector2 lift = Vector2.up * (.73f * extent), cross = Side(axis) * (.16f * extent);
        Vector2 tip = point + axis * (.32f * extent) - lift * .20f;
        Vector2 ridge = point - axis * (.26f * extent) - lift;
        Vector2 heel = point - axis * (.60f * extent) - lift * .81f;
        air.Poly(Ink, alpha, tip, point + cross, heel + cross, heel - cross, ridge - cross);
        air.Poly(Steel, alpha, tip, ridge, heel - cross, ridge - cross);
        air.Poly(Dark, alpha, tip, point + cross, heel + cross, ridge);
        air.Bar(tip, ridge, 1.1f, Edge, alpha);
        int ridges = Mathf.Clamp(Mathf.RoundToInt(extent / Density), 2, 9);
        for (int rib = 1; rib <= ridges; rib++)
        {
            float along = rib / (ridges + 1f);
            Vector2 crossing = Vector2.Lerp(tip, ridge, along);
            air.Bar(crossing, Vector2.Lerp(tip, point + cross, along), .63f, Bright, alpha * .82f);
        }
    }

    /// <summary>折点在墙脚排开几簇逐节拔高的错面镜棱，然后由高到低收回墙脚。</summary>
    private void DrawMirror(Vector2 point, Vector2 normal, float extent, float age)
    {
        DrawMirrorBlade(point, normal, extent, age);
        Vector2 tangent = Side(normal);
        int shards = Mathf.Clamp(Mathf.RoundToInt(extent / Density), 3, 13);
        for (int shard = 0; shard < shards; shard++)
        {
            float offset = 2f * shard / (shards - 1f) - 1f;
            float travel = Mathf.Abs(offset) * .12f;
            float open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(travel, travel + .13f, age));
            float close = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.51f + travel, ContactLife, age));
            if (open <= 0f || close <= 0f) continue;
            float taper = 1f - Mathf.Abs(offset) * .60f;
            Vector2 socket = point + (tangent * (offset * .47f) + normal * (travel * 1.8f)) * (extent * open * close);
            Vector2 crown = socket + (normal * .32f - Vector2.up * .85f) * (extent * taper * open * close);
            Vector2 edge = tangent * Mathf.Max(2f, extent * .060f);
            Vector2 depth = (normal * .12f + Vector2.right * .045f) * (extent * open * close);
            Vector2 shoulder = Vector2.Lerp(socket, crown, .72f) + edge * .65f;
            Vector2 keel = socket + depth;
            Vector2 ridge = Vector2.Lerp(shoulder, crown, .58f) + depth * .52f;
            air.Poly(Ink, close, socket - edge, crown, ridge, keel + edge, keel - edge);
            air.Poly(shard % 2 == 0 ? Bright : Steel, close, socket - edge, crown, shoulder, socket + edge);
            air.Poly(Dark, close, socket + edge, shoulder, ridge, keel + edge);
            air.Poly(Steel, close, socket - edge, socket + edge, keel + edge, keel - edge);
            air.Bar(keel + edge, ridge, 1.65f, shard % 2 == 0 ? Hot : Brass, close);
            air.Bar(Vector2.Lerp(socket + edge, shoulder, .28f), Vector2.Lerp(keel + edge, ridge, .28f),
                1.15f, Bright, close);
        }
    }

    /// <summary>从真实撞点向场地一翼抬起整片折刃，亮面和钢腹在高位停一拍。</summary>
    /// <param name="point">墙上的实际碰点。</param>
    /// <param name="normal">屏幕中朝墙外的方向。</param>
    /// <param name="extent">本次巨相的像素尺度。</param>
    /// <param name="age">从撞墙起算的秒数。</param>
    private void DrawMirrorBlade(Vector2 point, Vector2 normal, float extent, float age)
    {
        float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.025f, .23f, age));
        float retract = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.56f, ContactLife, age));
        float size = extent * rise * retract;
        if (size < 2f) return;

        // 东墙向西翻刃，北墙沿墙向东展翼，两根刃脚仍钉在各自的触点。
        float side = Mathf.Abs(normal.x) > .5f ? Mathf.Sign(normal.x) : Mathf.Sign(normal.y);
        Vector2 outward = Vector2.right * side;
        Vector2 crest = point + (outward * .36f - Vector2.up * .70f) * size;
        Vector2 tip = point + (outward * .99f - Vector2.up * .48f) * size;
        Vector2 shoulder = point + (outward * .53f - Vector2.up * .16f) * size;
        Vector2 keel = point + (outward * .21f + Vector2.up * .13f) * size;
        Vector2 spine = point + (outward * .42f - Vector2.up * .40f) * size;

        air.Poly(Ink, retract, point, crest, tip, shoulder, keel);
        air.Poly(Bright, retract, point, crest, tip, spine);
        air.Poly(Steel, retract, point, spine, tip, shoulder);
        air.Poly(Dark, retract, point, shoulder, keel);
        air.Bar(crest, tip, 1.65f, Edge, retract);
        air.Bar(point, spine, 1.1f, Brass, retract);
        for (int seam = 1; seam <= 4; seam++)
        {
            float along = seam / 5f;
            Vector2 top = Vector2.Lerp(crest, tip, along);
            Vector2 bevel = Vector2.Lerp(spine, tip, along * .84f);
            air.Bar(top, bevel, 1f, Steel, retract * .8f);
        }
    }

    /// <summary>触身后沿来向向两侧飞出分开的短钢片，起点固定在真实接触处。</summary>
    private void DrawCrown(Vector2 point, Vector2 axis, float extent, float age)
    {
        float spread = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .18f, age));
        float fade = 1f - Mathf.InverseLerp(.14f, ContactLife, age);
        if (fade <= 0f) return;
        Vector2 cross = Side(axis);
        for (int tooth = -3; tooth <= 3; tooth++)
        {
            Vector2 tip = point + (axis * .28f + cross * (.12f * tooth) - Vector2.up * (.54f - .08f * Mathf.Abs(tooth))) *
                (spread * extent);
            air.Poly(Ink, fade, point + cross * (2f * tooth), tip, Vector2.Lerp(tip, point, .57f) + axis * 4f);
            air.Bar(Vector2.Lerp(tip, point, .65f), tip, 1.1f, tooth % 2 == 0 ? Edge : Bright, fade);
        }
    }

    /// <summary>地图纵坐标向北增长，像素行号向下增长。</summary>
    private static Vector2 Downwards(Vector2 axis) => new(axis.x, -axis.y);

    /// <summary>计算该方向的横向配对轴。</summary>
    private static Vector2 Side(Vector2 axis) => new(-axis.y, axis.x);

    /// <summary>把真实世界的位置换成以出手脚点为中心的画布行列。</summary>
    private static Vector2 ToPixel(Vector2 point, Vector2 foot) => Middle + Downwards(point - foot) * Density;

    /// <summary>施放自然收势或中断时释放两个画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        air.Dispose();
    }
}
