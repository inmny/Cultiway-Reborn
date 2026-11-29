using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.DroppedBellCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>把翻转的铜铎、脚下投影和一次短回响交给原版相机。</summary>
internal sealed class DroppedBellDrawing : IDisposable
{
    /// <summary>以原版人物比例画出实色边缘，短回响在一格内散尽。</summary>
    private const int Size = 56, Density = 24, Sides = 12;

    /// <summary>高处回声逐节合拢的时间。</summary>
    internal const float GrandEchoTime = .58f;

    /// <summary>从铃口内壁、厚沿收进铃肩，最后合在提钮顶端。</summary>
    private static readonly Vector2[] Profile =
    [
        new(0f, -.11f), new(.82f, -.23f), new(1f, -.25f), new(1f, -.175f),
        new(.82f, -.13f), new(.65f, .04f), new(.43f, .178f),
        new(.24f, .19f), new(.22f, .266f), new(0f, .278f)
    ];

    /// <summary>暗孔、陈铜本色与铃沿的短亮处。</summary>
    private static readonly string[] Bronze =
        ["#312521", "#4B3027", "#705039", "#95623D", "#B57D47", "#D59D58", "#F0BD70"];

    /// <summary>按照原版的高度投影取可见面，并固定左上方环境光。</summary>
    private static readonly Vector3 View = new(0f, -.7071f, .7071f);
    private static readonly Vector3 Light = new Vector3(-.59f, -.40f, .70f).normalized;
    private readonly Vector2 middle;

    /// <summary>人物前后分别放整枚铃身，地影与回响留在地图平面。</summary>
    private readonly PixelWorldCanvas ground, behind, front;

    /// <summary>重画用的小块面与四个角，按远近依次提交不透明铜面。</summary>
    private readonly (int Row, int Side, float Depth, float Light)[] faces = new (int, int, float, float)[(Profile.Length - 1) * Sides];
    private readonly Vector3[,] shell = new Vector3[Profile.Length, Sides];
    private readonly Vector2[] quad = new Vector2[4];

    /// <summary>建立本次铜铎的三个短寿命画层。</summary>
    /// <param name="root">当前世界的法术画层根。</param>
    /// <param name="targetScale">铜铎最终外观倍率。</param>
    internal DroppedBellDrawing(Transform root, float targetScale)
    {
        int size = targetScale > 1f ? Mathf.Clamp(Mathf.CeilToInt(targetScale * 25f + 24f), Size, 480) : Size;
        middle = Vector2.one * (size * .5f);
        ground = new PixelWorldCanvas(root, "落铎 · 贴地", RenderSortingLayerNames.Objects_4, -108, size, size, Density);
        behind = new PixelWorldCanvas(root, "落铎 · 身后", RenderSortingLayerNames.Objects_4, -62, size, size, Density);
        front = new PixelWorldCanvas(root, "落铎 · 铃身", RenderSortingLayerNames.EffectsTop_5, 1, size, size, Density);
    }

    /// <summary>把本帧的铜面、影子和确实触地才有的双侧回响画到原版位置。</summary>
    /// <param name="bell">碰撞用的真实铃心。</param>
    /// <param name="floor">铃心正下方实际地表高度。</param>
    /// <param name="contact">首次实际触点。</param>
    /// <param name="direction">出手方向。</param>
    /// <param name="flight">接触前完成的飞行进度。</param>
    /// <param name="form">手边成形比例。</param>
    /// <param name="age">接触后经过的世界秒，未触及表面时为负。</param>
    /// <param name="landed">是否由干地接住铃身。</param>
    /// <param name="back">是否从人物背面出手。</param>
    /// <param name="look">本帧铃身的外观倍率。</param>
    internal void Draw(Vector3 bell, float floor, Vector3 contact, Vector2 direction, float flight, float form,
        float age, bool landed, bool back, float look)
    {
        float height = Mathf.Max(0f, bell.z - floor);
        Vector2 view = (Vector2)bell + Vector2.up * height;
        ground.Place(landed ? (Vector2)contact : (Vector2)bell, false);
        behind.Place(view, false);
        front.Place(view, false);
        ground.Clear();
        behind.Clear();
        front.Clear();

        float bodyLife = landed ? Mathf.Lerp(.10f, .33f, Mathf.InverseLerp(1f, 5f, look)) : .071f;
        float fade = age < 0f ? form : 1f - Mathf.InverseLerp(bodyLife * .61f, bodyLife, age);
        if (fade > 0f)
        {
            float press = age < 0f ? 0f : .31f * Mathf.Sin(Mathf.PI * Mathf.InverseLerp(-.008f, .067f, age));
            float shadow = (1f - Mathf.Clamp01(height / 1.4f) * .64f) * fade;
            ground.Disc(middle, Mathf.Lerp(5.6f, 7.9f, shadow) * look,
                Mathf.Lerp(2.4f, 3.5f, shadow) * look, "#302822", .62f * shadow);
            Turn(back ? behind : front, direction, flight, form, press, fade, landed && age >= 0f && age < .047f, look);
        }
        if (landed)
        {
            Echo(age);
            if (look > 1f) TowerEcho(age, direction, look);
        }

        ground.Publish();
        behind.Publish();
        front.Publish();
    }

    /// <summary>让同一枚有厚沿、深口和提钮的铜铎露出不同的面。触地时沿高度压紧。</summary>
    /// <param name="layer">本帧实际的铃身画层。</param>
    /// <param name="direction">地面的出手方向。</param>
    /// <param name="flight">离手后实际走过的进度。</param>
    /// <param name="form">手边成形程度。</param>
    /// <param name="press">短促的压低程度。</param>
    /// <param name="fade">铃身的实际可见比例。</param>
    /// <param name="strike">铃沿是否正贴在地面受力。</param>
    /// <param name="look">铜身此拍的外观倍率。</param>
    private void Turn(PixelWorldCanvas layer, Vector2 direction, float flight, float form, float press, float fade, bool strike, float look)
    {
        Vector3 axle = new(-direction.y, direction.x, 0f);
        float angle = Mathf.Lerp(-48f, 0f, flight) + 79f * Mathf.Sin(Mathf.PI * flight);
        Quaternion rotation = Quaternion.AngleAxis(angle, axle) *
            Quaternion.AngleAxis(Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + 12f + 36f * flight,
                Vector3.forward);
        float scale = Mathf.Lerp(.65f, 1f, form);
        for (int row = 0; row < Profile.Length; row++)
        for (int side = 0; side < Sides; side++)
        {
            float around = side * (2f * Mathf.PI / Sides);
            Vector2 profile = Profile[row];
            Vector3 point = rotation * new Vector3(Mathf.Cos(around) * profile.x * .312f,
                Mathf.Sin(around) * profile.x * .225f, profile.y) * scale;
            point.z -= (point.z + BodyRadius) * press;
            point.x *= 1f + press * .60f;
            float girth = Mathf.Lerp(1f, look, row < 4 ? 1f : .72f);
            point.x *= girth;
            point.y *= girth;
            point.z += (point.z + BodyRadius) * ((look - 1f) * .84f);
            shell[row, side] = point;
        }

        int count = 0;
        for (int row = 0; row < Profile.Length - 1; row++)
        for (int side = 0; side < Sides; side++)
        {
            int next = (side + 1) % Sides;
            Vector3 lower = shell[row, side], across = shell[row, next];
            Vector3 upper = shell[row + 1, side], corner = shell[row + 1, next];
            Vector3 normal = Vector3.Cross(across - lower, upper - lower);
            if (normal.sqrMagnitude < 1e-9f) normal = Vector3.Cross(corner - lower, upper - lower);
            if (Vector3.Dot(normal, View) <= 0f) continue;
            faces[count++] = (row, side, Vector3.Dot(lower + across + upper + corner, View),
                Mathf.Max(0f, Vector3.Dot(normal.normalized, Light)));
        }

        Array.Sort(faces, 0, count, Comparer.Instance);
        for (int index = 0; index < count; index++)
        {
            var face = faces[index];
            int next = (face.Side + 1) % Sides;
            quad[0] = Project(shell[face.Row, face.Side]);
            quad[1] = Project(shell[face.Row, next]);
            quad[2] = Project(shell[face.Row + 1, next]);
            quad[3] = Project(shell[face.Row + 1, face.Side]);
            int shade = face.Row switch
            {
                0 => 0,
                1 => 1 + Mathf.FloorToInt(face.Light * 2f),
                2 => 2 + Mathf.FloorToInt(face.Light * 4f) + (strike ? 1 : 0),
                3 => 1 + Mathf.FloorToInt(face.Light * 3f),
                _ => 2 + Mathf.FloorToInt(face.Light * 4f)
            };
            layer.Poly(Bronze[Mathf.Min(shade, Bronze.Length - 1)], fade, quad);
        }
    }

    /// <summary>每侧只沿同一条扩开的短弧走一次，中央和两端留出地纹。</summary>
    /// <param name="age">真实触地后的世界秒。</param>
    private void Echo(float age)
    {
        for (int side = 0; side < 2; side++)
        {
            float at = age - side * .011f;
            if (at < 0f || at >= .15f) continue;
            float progress = at / .15f;
            float radius = Mathf.Lerp(.25f, EchoRadius, 1f - (1f - progress) * (1f - progress));
            float width = Mathf.Lerp(.79f, .42f, progress);
            float opacity = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.04f, .15f, at))) *
                (side == 0 ? 1f : .82f);
            Vector2 previous = EchoPoint(radius, side * Mathf.PI - width);
            for (int segment = 1; segment <= 6; segment++)
            {
                Vector2 current = EchoPoint(radius, side * Mathf.PI + Mathf.Lerp(-width, width, segment / 6f));
                bool crest = segment is 2 or 3 or 4;
                ground.Bar(previous, current, crest ? 1.08f : .62f, "#523E2A", opacity);
                if (crest)
                    ground.Bar(previous, current, .57f, at < .071f ? "#DEA257" : "#B7864E", opacity);
                previous = current;
            }
        }
    }

    /// <summary>从铜口提起三层带缺口的铜纹，外侧先散，顶部晚一拍折回。</summary>
    /// <param name="age">实际触地后经过的世界秒。</param>
    /// <param name="direction">来向决定铜纹缺口的方向。</param>
    /// <param name="look">触地时铜铎的外观倍率。</param>
    private void TowerEcho(float age, Vector2 direction, float look)
    {
        float heading = Mathf.Atan2(direction.y, direction.x);
        for (int tier = 0; tier < 3; tier++)
        {
            float start = tier * .052f;
            float progress = (age - start) / (GrandEchoTime - start);
            if (progress < 0f || progress >= 1f) continue;
            float arch = Mathf.Sin(Mathf.PI * Mathf.Sqrt(progress));
            float opacity = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress * 12f)) * (1f - progress);
            float radius = Mathf.Lerp(.32f, .24f, tier / 2f) * look * (1f + arch * .34f);
            float crest = (.12f + tier * .17f) * look * arch;
            for (int side = 0; side < 2; side++)
            {
                float centre = heading + (side + .5f) * Mathf.PI;
                for (int segment = 0; segment < 8; segment++)
                {
                    float left = Mathf.Lerp(-1.06f, 1.06f, segment / 8f);
                    float right = left + .265f;
                    Vector2 a = EchoPoint(radius, centre + left);
                    Vector2 b = EchoPoint(radius, centre + right);
                    Vector2 upA = Vector2.up * (crest * Mathf.Cos(left) * Density);
                    Vector2 upB = Vector2.up * (crest * Mathf.Cos(right) * Density);
                    if (tier == 0)
                    {
                        ground.Bar(a, b, 5f, "#493027", opacity);
                        ground.Bar(a, b, 2.2f, "#bb8049", opacity);
                    }
                    quad[0] = a - upA;
                    quad[1] = b - upB;
                    quad[2] = quad[1] + Vector2.down * (4f + (12f - tier * 3f) * arch);
                    quad[3] = quad[0] + Vector2.down * (4f + (12f - tier * 3f) * arch);
                    float bronze = Mathf.Min(1f, opacity * 1.55f);
                    ground.Poly(segment is 2 or 3 or 4 ? "#b87944" : "#725037", bronze, quad);
                    ground.Bar(quad[3], quad[2], 2.4f, "#4b3027", bronze);
                    ground.Bar(quad[0], quad[1], 1.6f, "#edbc73", opacity);
                }
            }
        }
    }

    /// <summary>实际地图点在铜铎画布上的回响位置。</summary>
    /// <param name="radius">本拍真实接触点向外的距离。</param>
    /// <param name="angle">本小段所在方向。</param>
    private Vector2 EchoPoint(float radius, float angle) =>
        middle + new Vector2(Mathf.Cos(angle), -.78f * Mathf.Sin(angle)) * (radius * Density);

    /// <summary>原版画面用地图纵向加实际高度，画布上的纵坐标向下。</summary>
    /// <param name="point">铜面相对真实铃心的世界坐标。</param>
    private Vector2 Project(Vector3 point) => middle + new Vector2(point.x, -point.y - point.z) * Density;

    /// <summary>按原版视线从远面排到近面。</summary>
    private sealed class Comparer : System.Collections.Generic.IComparer<(int Row, int Side, float Depth, float Light)>
    {
        /// <summary>各次落铎共用同一个排序规则。</summary>
        internal static readonly Comparer Instance = new();

        /// <summary>比较两个铜面相对于镜头的远近。</summary>
        /// <param name="left">待绘铜面。</param>
        /// <param name="right">另一块待绘铜面。</param>
        public int Compare((int Row, int Side, float Depth, float Light) left, (int Row, int Side, float Depth, float Light) right) =>
            left.Depth.CompareTo(right.Depth);
    }

    /// <summary>回收本次法术的原版画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        behind.Dispose();
        front.Dispose();
    }
}
