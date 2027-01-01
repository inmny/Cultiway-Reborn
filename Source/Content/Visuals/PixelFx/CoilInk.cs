using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>头、颈、躯干与尾共用一条脊线。每一节保留自己的地图纵坐标，离地高度只投一次。</summary>
internal static class CoilInk
{
    /// <summary>已投影的一节，地面深度相对法体中心。</summary>
    private readonly struct Knot(Vector2 point, float foot)
    {
        internal readonly Vector2 At = point;
        internal readonly float Foot = foot;
    }

    /// <summary>蛟首探向发声点，颈部稍后扬起，长尾从人后盘到人前。</summary>
    private static Knot Coil(in InkPose p, float u)
    {
        float t = p.Phase;
        float raise = SmoothStep(0, 1, (t - u * .33f) * 2);
        float spring = SmoothStep(0, 1, (t - .61f - .16f * u) * 3.3f);
        float angle = u * 6.14f - .96f * raise + .55f * spring;
        float radius = Sin(PI * u * .94f);
        float reach = (.1f - .31f * raise + 1.02f * spring) * (1 - u);
        float along = reach - 1.69f * Sin(angle) * radius;
        float across = .41f * (1 - u) + 1.43f * radius * Cos(angle);
        float lift = (1 - u) * (1.21f + 1.04f * raise - .91f * spring) + .27f * Sin(PI * 2 * u);
        var d = (p.X * along + p.Y.normalized * across) * p.Scale;
        // 近圈低掠，后颈挺起。俯冲方向留出吻部与尾梢之间的空处。
        d.y *= .74f;
        lift += Max(0, -p.X.y) * (1 - u) * .08f;
        return new Knot(p.At + d + Vector2.up * (lift * p.Scale), d.y);
    }

    /// <summary>离手前尾段蓄在出口，离手后逐节展开到已经走过的位置。读档缺段不补画旧路。</summary>
    private static Knot Trail(in InkPose p, float u)
    {
        float s = p.Scale;
        float clock = p.ActionAge < 0 ? (p.Phase - 1) * .38f : p.Time;
        float rest = 3.6f * u * s;
        Vector2 at = p.At;
        float foot = 0;
        if (p.Path != null)
        {
            Vector3 point = p.Path.Behind(rest, out rest);
            at = InkPose.Project(point);
            foot = point.y - p.Ground;
        }
        float tail = rest / s;
        float loose = clock <= 0 ? 1 : Clamp01(1 - clock * 1.8f);
        var folded = (-p.X * (.51f * Sin(tail * 1.65f) + .15f * tail)
            + p.Y.normalized * (.48f * (Cos(tail * 1.98f) - 1))) * (s * loose);
        float ripple = Sin(u * 9.4f - 12 * clock + p.Seed) * u;
        var drift = folded + p.Y * (.28f * ripple);
        return new Knot(at + drift + Vector2.up * (s * (.21f * ripple + loose * .22f * tail)), foot + drift.y);
    }

    /// <summary>沿节间方向扣鳞。轮廓不断，远景只舍背鳍和零星鳞光。</summary>
    private static void Spine(InkLines lines, in InkPose p, in Pigment ink, bool coiled)
    {
        PixelImage mail = coiled ? ArtTiles.ScaleMail : ArtTiles.CinderMail;
        float size = p.Scale, a = p.Working;
        int n = coiled ? 28 : 21;
        Knot last = coiled ? Coil(p, 1) : Trail(p, 1);
        for (int i = n - 1; i >= 0; i--)
        {
            float u = i / (float)n;
            Knot here = coiled ? Coil(p, u) : Trail(p, u);
            Vector2 d = here.At - last.At;
            float width = size * (coiled ? .52f : .51f) * (1 - .86f * u * u);
            float angle = Atan2(d.y, d.x);
            if (angle > PI / 2) angle -= PI;
            if (angle < -PI / 2) angle += PI;
            lines.Part(here.Foot);
            lines.Line(last.At, here.At, width * .94f, ink.Edge, a, p.Behind);
            lines.Line(last.At, here.At, width * .69f, ink.Base, a, p.Behind);
            lines.Picture(mail, here.At, width * 1.11f, angle, a, p.Behind);
            if (lines.Detail > .28f && i % 3 == 1)
            {
                var vane = Vector2.up * (.81f + .17f * Sin(p.Time * 16 - u * 11)) - d.normalized * .42f;
                lines.Between(coiled ? ArtTiles.Fin : ArtTiles.Fire, here.At + Vector2.up * (.2f * width),
                    here.At + vane * width, width * .69f, a, rear:p.Behind);
            }
            last = here;
        }
        lines.Part(0);
    }

    /// <summary>火蛇沿来路游动。舌信探向实际行进方向，两叉交错收回。</summary>
    internal static void Serpent(InkLines l, in InkPose p, in Pigment ink)
    {
        Spine(l, p, ink, false);
        float s = p.Scale;
        Vector2 tongue = p.At + p.X * (s * (.59f + .11f * Sin(27 * p.Time)));
        for (int j = -1; j <= 1; j += 2)
            l.Line(p.At, tongue + p.Y * (j * .073f), .068f * s, ink.Lit, p.Working, p.Behind);
        l.Between(ArtTiles.Viper, p.At - p.X * (s * .45f), p.At + p.X * (s * .52f), s * .92f,
            p.Working, rear:p.Behind);
    }

    /// <summary>蛟首抬颌蓄气。近纵向露出双眉与角根，横向从耳后开颌，龙须逐节滞后。</summary>
    internal static void Wyrm(InkLines l, in InkPose p, in Pigment ink)
    {
        Spine(l, p, ink, true);
        var head = Coil(p, 0);
        l.Part(head.Foot - .05f);
        float s = p.Scale, a = p.Working, t = p.Phase;
        float open = SmoothStep(0, 1, (t - .49f) * 2.8f);
        float sign = p.X.x < 0 ? -1 : 1;
        bool top = Abs(p.X.y) > .79f;
        float pitch = p.X.y * .69f + .22f - .42f * open;
        Vector2 dir = top ? p.X : new Vector2(sign * Cos(pitch), Sin(pitch));
        Vector2 normal = Vector2.Perpendicular(dir) * (top ? 1 : sign);
        Vector2 center = head.At;
        for (int j = -1; j <= 1; j += 2)
        {
            Vector2 root = center + (normal * (top ? .31f * j : .31f) - dir * (.22f + .2f * j)) * s;
            Vector2 tip = root + (normal * (top ? j * .44f : .48f + .13f * j) - dir * .54f) * s;
            l.Between(ArtTiles.Antler, root, tip, (top ? j : sign) * .44f * s, a, rear:p.Behind);
        }
        if (top)
            l.Between(ArtTiles.AzureCrown, center - dir * (.73f * s), center + dir * ((.76f + .13f * open) * s),
                1.17f * s, a, rear:p.Behind);
        else
        {
            Vector2 hinge = center - (dir * .35f + normal * .12f) * s;
            float jawPitch = pitch - .07f - .37f * open;
            Vector2 jaw = new(sign * Cos(jawPitch), Sin(jawPitch));
            l.Picture(ArtTiles.Jowl, hinge + jaw * (.55f * s) - normal * (.15f * s), 1.21f * s * sign,
                jawPitch * sign, a, p.Behind);
            l.Picture(ArtTiles.AzureHead, center, 1.86f * s * sign, sign * pitch, a, p.Behind);
        }
        for (int j = -1; j <= 1; j += 2)
        {
            var basePoint = center + (dir * .62f + normal * (top ? .23f * j : -.15f + .07f * j)) * s;
            var prev = basePoint;
            for (int i = 1; i <= 10; i++)
            {
                float u = i * .1f;
                float flick = Sin(9 * u - t * 6 + j);
                var next = basePoint + (dir * (u * (.84f - 2.25f * u)) +
                    normal * (j * u * (.89f + .24f * flick))) * s;
                l.Line(prev, next, s * (.065f - u * .036f), "#ffd480", a, p.Behind);
                prev = next;
            }
        }
        l.Part(0);
    }
}
