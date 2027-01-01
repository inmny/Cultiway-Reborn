using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>横梁沿门宽，门柱朝上，门轴随脚点转向。门楼与飞门分别使用自己的基座和门扉。</summary>
internal static class GateInk
{
    /// <summary>飞门从两扇窄门合拢处向外翻开。沿行进方向看去，两道铜边始终相隔一个门厚。</summary>
    internal static void Fold(InkLines l, in InkPose p, in Pigment c)
    {
        float form = p.Working;
        float angle = p.ActionAge < 0 ? .34f * p.Phase : .34f + .91f * SmoothStep(0, 1, p.Phase * 2);
        Frame(l, p.At - Vector2.up * p.Section.y, p.Y * .89f, p.X * p.Section.x,
            p.Section.y * 2.18f, p.Scale, angle, form, false, p.Behind);
    }

    /// <summary>通行门共享梁柱与透空门扇。脚盘随启闭伸缩，只有通行回执会激起门光。</summary>
    internal static void Passage(InkLines l, in InkPose p, in Pigment c)
    {
        float s = p.Scale, a = p.Working;
        float flash = p.Phase;
        var foot = p.At;
        var axis = new Vector2(1, .18f*p.X.y*p.X.x);
        l.Part(.22f*s);
        l.Spot(foot,s,c.Edge,.65f*a,false,.41f);
        var at = foot + Vector2.up*(.86f*s);
        l.Spot(at,.68f*s,c.Base,(.49f+.26f*flash)*a,false,1.31f);
        for (int i = 0; i < 13; i++)
        {
            float t = Repeat(p.Time*.85f + i*.381f,1);
            float angle = i*2.4f + 3.1f*p.Time;
            var wave = new Vector2(Cos(angle)*.52f,Sin(angle)*.79f);
            var q = at + wave * (s*(1-t));
            l.Line(q,q+wave*(s*.19f),s*.086f,c.Lit,a*Sin(t*PI));
        }
        Frame(l,foot,axis*(.83f*s),new Vector2(.08f,.24f)*s,1.77f*s,
            s,1.02f+.25f*flash+.06f*Sin(2.1f*p.Time),a,true,false);
        for (int j = -1; j <= 1; j += 2)
        {
            Vector2 hanging = foot + axis*(s*j*.98f) + Vector2.up*(s*1.72f);
            var tassel = hanging + new Vector2(.094f*Sin(p.Time*5+j),-.5f-flash*.22f)*s;
            l.Between(ArtTiles.Lamp,tassel,hanging,.27f*s+.12f*flash,a);
        }
        if (flash <= 0) return;
        l.Spot(at,s*.62f,c.Core,flash*.47f,false,1.3f);
        for(int j=0;j<2;j++)
        {
            float u=j==0?p.Extrusion.x:p.Extrusion.y;
            if(u<=0)continue;
            float gap=j==0?u:1-u;
            for(int i=-1;i<=1;i+=2)
            {
                var rim=foot+axis*(s*i*(.29f+.71f*gap));
                var high=at+Vector2.up*(s*.53f*gap);
                var cap=Vector2.Lerp(high,rim,gap);
                l.Line(cap,cap+axis*i*.31f*s,.097f,j==0?c.Core:"#ffda74",u);
                l.Spot(cap,.14f*s,j==0?c.Lit:"#ffec98",u);
            }
        }
    }

    /// <summary>魂道门楼不随灯穗摇摆。原有动作牵动门扉和悬灯，门后保留人物。</summary>
    internal static void Pavilion(InkLines l, in InkPose p, in Pigment c)
    {
        float s = p.Scale;
        float open = .74f + .21f * Sin(p.Time * 1.6f) + p.Flow.Drive * .51f - .39f * p.Flow.Gather;
        Vector2 axis = new Vector2(1, -.13f + .19f * p.Flow.Reach.x).normalized;
        var foot = p.At + p.X * .19f + Vector2.up * (.22f * s);
        Frame(l, foot, axis * (s * 1.23f), Vector2.Perpendicular(axis) * (.29f * s), 1.83f * s,
            s, open, .94f, true, true);
        for (int j = -1; j <= 1; j += 2)
        {
            var top = foot + (Vector2.up * 1.89f + axis * (j * 1.39f)) * s;
            float swing = .13f * Sin(3.9f * p.Time - j) + .18f * p.Flow.Follow.x + p.Flow.Train.x * .31f;
            var end = top + new Vector2(swing, -.72f + .06f * Abs(swing)) * s;
            l.Between(ArtTiles.Lamp, end, top, .37f * s, .96f, rear:true);
        }
    }

    /// <summary>梁、柱、门扉都有自己的前后关系，门心留空。</summary>
    private static void Frame(InkLines l, Vector2 foot, Vector2 axis, Vector2 depth, float height,
        float s, float turn, float alpha, bool roof, bool rear)
    {
        var up = Vector2.up * height;
        // 与门柱垂直的楣板即使沿视线缩短，也能看见压在上面的顶面。
        Vector2 cap = foot + up;
        float tilt = Atan2(axis.y, axis.x);
        if (tilt > PI / 2) tilt -= PI;
        if (tilt < -PI / 2) tilt += PI;
        Vector2 near = depth.y > 0 ? -depth : depth;
        for (int j = -1; j <= 1; j += 2)
        {
            Vector2 hinge = axis * j;
            Vector2 post = foot + hinge;
            Vector2 leaf = -hinge * (.79f * Cos(turn)) + depth * ((roof ? 1 : j) * 1.27f * Sin(turn));
            Vector2 end = post + leaf;
            l.Part(hinge.y + .5f * leaf.y);
            l.Face(post, end, end + up, "#2a2257", .69f * alpha, rear);
            l.Face(post, end + up, post + up, "#514291", .76f * alpha, rear);
            l.Line(end, end + up, .075f * s, "#b6adfc", alpha, rear);
            l.Between(ArtTiles.RiftPanel, end, end + up, .38f * j * s, alpha, rear:rear);
            l.Part(hinge.y + near.y);
            l.Between(ArtTiles.Pillar, post - near, post - near + up, .33f * s, alpha, -2 * near.y, rear);
            l.Between(ArtTiles.Pillar, post + near, post + near + up, .43f * s, alpha, rear:rear);
            l.Line(post - near, post + near, .138f * s, "#c39258", alpha, rear);
        }
        l.Part(0);
        l.Picture(ArtTiles.Lintel, foot, 2.11f * axis.magnitude, tilt, alpha, rear);
        if (roof)
        {
            l.Picture(ArtTiles.Eave, cap + up * .26f, s * 3.46f, tilt, alpha, rear, near.y);
            return;
        }
        // 飞门顶面沿真实进深铺瓦，近端露出两角，侧看时不会把横梁拉成柱子。
        Vector2 farCorner = cap - axis;
        for (int k = 0; k < 8; k++)
        {
            Vector2 next = cap + axis * ((k + 1) * .25f - 1);
            Vector2 ridge = Vector2.up * (.13f * s);
            l.Part((farCorner.y + next.y) * .5f - cap.y);
            l.Face(farCorner - near, next - near, next + ridge, "#6c82a4", alpha);
            l.Face(farCorner - near, next + ridge, farCorner + ridge, "#476684", alpha);
            l.Face(farCorner + near, next + near, next + ridge, "#293450", alpha);
            l.Face(farCorner + near, next + ridge, farCorner + ridge, "#3f526d", alpha);
            l.Line(farCorner + ridge, next + ridge, .096f * s, "#ffe090", alpha);
            l.Line(next - near, next + near, .071f * s, "#69c3c3", alpha * .81f);
            l.Spot(next + near, .078f * s, "#c48952", alpha);
            farCorner = next;
        }
        l.Part(0);
    }
}
