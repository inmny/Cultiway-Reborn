using System;
using System.Collections.Generic;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static System.Math;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>同一份原画只提取一次亮面与暗边，缩小后的副体仍然使用自己的材质。</summary>
internal sealed class PoseInk
{
    internal const int Side = 96;
    internal readonly Color32[] Pixels;
    internal readonly Color32 Light, Shadow;

    internal PoseInk(Color32[] pixels)
    {
        Pixels = pixels;
        int peak = -1;
        foreach (var c in pixels)
        {
            int rank = (c.r+c.g+c.b+3*(Max(c.r,Max(c.g,c.b))-Min(c.r,Min(c.g,c.b))))*c.a;
            if (rank <= peak) continue;
            peak = rank;
            Light = new Color32(c.r,c.g,c.b,216);
        }
        Shadow = new Color32((byte)(12+Light.r/10),(byte)(15+Light.g/10),(byte)(24+Light.b/10),236);
    }
}

/// <summary>只对正式阵位做镜头和取舍，绘图线程不访问世界、材质或本地化。</summary>
internal sealed class EmblemPainter(IReadOnlyDictionary<string,PoseInk> art, SkillEmblem plan, int size, int phase)
{
    private readonly Color32[] canvas = new Color32[size*size];
    private const double Turn = 2*PI;
    private Color32 light;
    private static readonly Color32 Highlight = new(255,247,212,255);

    internal Color32[] Paint()
    {
        var pose = art[plan.Basis];
        light = pose.Light;
        bool blade = plan.Gesture == SpellGesture.Blade;
        bool flight = blade || plan.Gesture is SpellGesture.Orb or SpellGesture.Needle or SpellGesture.Bolt;
        if (plan.Source.HasValue) Origin(plan.Source.Value);
        if (plan.Return || plan.Bond == SwarmBond.Wheel) Curve(.5,.5,.44,.4,.04,.93,.2);

        if (plan.Copies > 1) Group(pose,flight);
        else
        {
            double angle = flight ? .68 : 0;
            if (plan.Trail != null) angle = Trail(plan.Trail);
            if (flight)
            {
                Ray(.5,.5,angle,.79,.102);
                Ray(.5,.5,angle,.70,-.12);
            }
            bool inset = plan.Child != null || plan.Source.HasValue || plan.Trail != null;
            Stamp(pose,plan.Child != null ? .43 : .5,plan.Child != null ? .58 : .5,
                inset ? .77 : flight ? 1.1 : .94,angle,blade,1);
        }
        if (plan.Child != null && art.TryGetValue(plan.Child,out var child))
        {
            Curve(.75,.166,.21,.075,.12,.84,.16);
            Stamp(child,.767,.239,.43,0,false,1);
        }
        return Outline(pose.Shadow);
    }

    private struct Point
    {
        internal double X,Y;
        internal int Index;
    }

    /// <summary>用遮挡最少的正投影。先覆盖不同成员，再选分布最远的实际阵位。</summary>
    private void Group(PoseInk primary,bool flying)
    {
        var formation = plan.Formation;
        var slots = formation.Slots;
        int count = Min(slots.Length,size <= 16 ? 3 : size <= 24 ? 4 : size <= 32 ? 5 : 7);
        var points = new Point[count];
        var trial = new Point[count];
        double best = -1;
        for (int camera = 0; camera < 4; camera++)
        {
            int represented = 0;
            double score = 0;
            for (int i=0;i<count;i++)
            {
                double far = -1;
                for (int k=0;k<slots.Length;k++)
                {
                    // 离阵位置决定主体，起阵位置提供动势。高度按世界画笔的投影比例折算。
                    var p = slots[k];
                    double z = camera switch { 0 => WorldSpellBrush.HeightProjection, 1 => .23, 2 => 1.32, _ => .64 };
                    double x = p.End.x*.83+p.Start.x*.17;
                    double y = (p.End.y+p.End.z*z)*.83+(p.Start.y+p.Start.z*z)*.17;
                    if (camera == 3) (x,y) = (y,-x);
                    double distance = i==0 ? (p.Member==0 ? 3 : 1) : double.MaxValue;
                    for (int j=0;j<i;j++)
                    {
                        if (trial[j].Index==k) { distance = -1; break; }
                        double dx=x-trial[j].X, dy=y-trial[j].Y;
                        distance = Min(distance,dx*dx+dy*dy);
                    }
                    if (distance < 0) continue;
                    if ((represented & (1<<p.Member)) == 0) distance += 100;
                    if (distance <= far) continue;
                    far = distance;
                    trial[i] = new Point { X=x,Y=y,Index=k };
                }
                represented |= 1<<slots[trial[i].Index].Member;
            }
            double x0=trial[0].X,x1=x0,y0=trial[0].Y,y1=y0;
            for (int i=1;i<count;i++)
            {
                x0=Min(trial[i].X,x0); x1=Max(trial[i].X,x1);
                y0=Min(trial[i].Y,y0); y1=Max(trial[i].Y,y1);
            }
            double extent = Max(x1-x0,y1-y0);
            double span = plan.Child==null ? .59 : .49;
            for (int i=0;i<count;i++)
            {
                ref var p = ref trial[i];
                double row = i/(count-1.0)-.5;
                p.X = (plan.Child==null?.5:.424)+span*(extent<.001 ? row : (p.X-(x0+x1)*.5)/extent);
                p.Y = (plan.Child==null?.5:.59)+span*(extent<.001 ? -row : (p.Y-(y0+y1)*.5)/extent);
                for (int j=0;j<i;j++)
                {
                    double dx=p.X-trial[j].X,dy=p.Y-trial[j].Y;
                    score += Min(.22,dx*dx+dy*dy);
                }
            }
            if (score>best) { best=score; (trial,points)=(points,trial); }
        }

        double width = count<=3 ? .48 : count<=5 ? .40 : .32;
        // 用实际出手顺序连起阵脉，不把起阵和离阵画成同一批法体。
        if (size>=24)
            for (int i=1;i<count;i++) Line(points[i-1].X,points[i-1].Y,points[i].X,points[i].Y,105);
        for (int i=count-1;i>=0;i--)
        {
            var p = points[i];
            var slot = slots[p.Index];
            var member = primary;
            if (slot.Member>0 && plan.Members!=null && slot.Member<=plan.Members.Length &&
                art.TryGetValue(plan.Members[slot.Member-1],out var other)) member = other;
            var gesture = slot.Member==0 ? plan.Gesture : formation.Gestures[slot.Member];
            double radial=Atan2(p.Y-.5,p.X-.5);
            double angle = plan.Bond switch
            {
                SwarmBond.Converge => radial+PI, SwarmBond.Enclose => radial-.7,
                SwarmBond.Wheel => radial+PI*.5, SwarmBond.Train => .65,
                _ => .61 + slot.Turn*PI/180 + (p.Y-.5)*1.1
            };
            bool horizontal = slot.Member==0 ? flying : gesture is SpellGesture.Blade or SpellGesture.Orb or SpellGesture.Needle;
            if (!horizontal) angle=0;
            var scale = width*(i==0?1.28:.94);
            double half = scale*.48;
            double cx = Max(half,Min(1-half,p.X)),cy = Max(half,Min(1-half,p.Y));
            if (slot.Delay>0) Ray(cx,cy,angle,scale*.84,-.043);
            Stamp(member,cx,cy,scale,angle,gesture==SpellGesture.Blade,i==0 ? 1 : slot.Delay>0 ? .77 : .9);
        }
        if (size>=32) Shine(.49,.51);
    }

    /// <summary>绘出实际路线的投影，切线决定主体朝向。</summary>
    private double Trail(Vector3[] path)
    {
        double l=0,r=0,b=0,t=0;
        foreach (var p in path)
        {
            l=Min(l,p.x); r=Max(r,p.x); b=Min(b,p.y+p.z*.83); t=Max(t,p.y+p.z*.83);
        }
        double X(Vector3 p)=>.1+.8*(p.x-l)/Max(1,r-l);
        double Y(Vector3 p)=>.16+.68*(p.y+p.z*.83-b)/Max(1,t-b);
        for (int i=1;i<path.Length;i++)
            Line(X(path[i-1]),Y(path[i-1]),X(path[i]),Y(path[i]),190);
        var a=path[path.Length*3/4];
        var d=path[path.Length-1];
        return Atan2(Y(d)-Y(a),X(d)-X(a));
    }

    private void Line(double x,double y,double u,double v,byte opacity)
    {
        int ticks=(int)(Max(Abs(x-u),Abs(y-v))*size)+1;
        var tint=light;
        tint.a=opacity;
        for (int i=0;i<=ticks;i++)
        {
            double f=i/(double)ticks;
            Dot(x+(u-x)*f,y+(v-y)*f,Abs(f-.2*(phase+1))<.045 ? Highlight : tint);
        }
    }

    /// <summary>只补外边缘，内部的空隙和亮线保持透明。</summary>
    private Color32[] Outline(Color32 edge)
    {
        var result=(Color32[])canvas.Clone();
        for (int i=0;i<canvas.Length;i++)
        {
            if (canvas[i].a>=80) continue;
            if (i>=size && canvas[i-size].a>158 || i+size<canvas.Length && canvas[i+size].a>158 ||
                i%size>0 && canvas[i-1].a>158 || i%size+1<size && canvas[i+1].a>158) result[i]=edge;
        }
        return result;
    }

    /// <summary>短促的笔锋与碎光沿法体来路运动，画稿本身不挪动。</summary>
    private void Ray(double x,double y,double a,double width,double offset)
    {
        double ca = Cos(a), sa = Sin(a);
        for (int i = 0; i < width*size; i++)
        {
            double u = i/(width*size);
            double dx = (u-.57)*width, dy = offset*(.74+u*.26);
            if (u < .27 && (i+phase)%4 != 0) continue;
            var hue = light;
            hue.a = (byte)(90+105*u);
            if (Abs(u-.22-phase*.18)<.052) hue = new Color32(255,252,218,255);
            Dot(x+dx*ca-dy*sa,y+dx*sa+dy*ca,hue);
        }
    }

    private void Shine(double x,double y)
    {
        if (size < 24) return;
        var white = new Color32(255,254,228,255);
        int radius = size/16+(phase==1?1:0);
        for (int i = -radius; i <= radius; i++)
        {
            var tint = Abs(i) <= 1 ? white : light;
            Dot(x+i/(double)size,y,tint);
            Dot(x,y+i/(double)size,tint);
        }
    }

    private void Dot(double x,double y,Color32 color)
    {
        if (x >= 0 && y >= 0 && x < 1 && y < 1) canvas[(int)(x*size)+(int)(y*size)*size] = color;
    }

    private void Curve(double x,double y,double w,double h,double from,double to,double a)
    {
        double ca = Cos(a), sa = Sin(a);
        for (int i = 0; i < size*3; i++)
        {
            double u = i/(3.0*size), t = Turn*(from+(to-from)*u);
            double dx = w*Cos(t), dy = h*Sin(t);
            var c = light;
            if (Abs(u-(phase+1)*.2) < .064) c = new Color32(255,245,203,255);
            else c.a = (byte)(85+u*146);
            Dot(x+dx*ca-dy*sa,y+dx*sa+dy*ca,c);
        }
    }

    private void Origin(SpellSourceKind source)
    {
        bool high = source is SpellSourceKind.Cloud or SpellSourceKind.Avatar or SpellSourceKind.Dharma;
        double y = high ? .8 : .17;
        if (source == SpellSourceKind.Gate)
        {
            Curve(.18,.46,.12,.35,0,1,0);
            Curve(.23,.46,.12,.35,.22,.78,0);
        }
        else if (source == SpellSourceKind.Cloud)
        {
            for (int i = 0; i < 3; i++) Curve(.19+i*.18,y,.14,i==1?.13:.08,0,.64,0);
        }
        else
        {
            Curve(.39,y,.32,.107,0,1,0);
            if (source is SpellSourceKind.Array or SpellSourceKind.Imprint) Curve(.39,y,.23,.062,0,1,0);
        }
    }

    /// <summary>在目标网格取覆盖率和亮面，细线取高光、实心区域混合平均色，避免全图发白。</summary>
    private void Stamp(PoseInk tile,double cx,double cy,double width,double angle,bool blade,double strength)
    {
        const int side = PoseInk.Side;
        var pixels = tile.Pixels;
        double ca = Cos(angle), sa = Sin(angle), scale = side/(width*size);
        double breadth = blade ? Max(1.38,Min(2.8,46/(width*size))) : 1;
        int extent = (int)Ceiling(width*size*.73);
        int samples = width*size<16 ? 3 : 2;
        double div = 1.0/(samples*samples);
        for (int y=Max(0,(int)(cy*size)-extent);y<Min(size,cy*size+extent);y++)
        for (int x=Max(0,(int)(cx*size)-extent);x<Min(size,cx*size+extent);x++)
        {
            Color32 best = default;
            int score=0,weight=0,red=0,green=0,blue=0;
            for (int j=0;j<samples;j++)
            for (int i=0;i<samples;i++)
            {
                double dx=(x+(i+.5)/samples-cx*size)*scale, dy=(y+(j+.5)/samples-cy*size)*scale;
                int px=(int)(side*.5+dx*ca+dy*sa),py=(int)(side*.5+(dy*ca-dx*sa)/breadth);
                if ((uint)px>=side || (uint)py>=side) continue;
                var c=pixels[py*side+px];
                if (c.a<25) continue;
                weight+=c.a;
                red+=c.a*c.r; green+=c.a*c.g; blue+=c.a*c.b;
                int rank=c.a*(280+c.r+c.g+c.b);
                if (rank<=score) continue;
                best=c;
                score=rank;
            }
            if (best.a<40) continue;
            int at=y*size+x;
            double cover=weight*div;
            double glint=size>=32 && Abs(x+y-size*(.48+phase*.265))<1.15 ? .25 : 0;
            double body=strength*(1-glint);
            double mix=cover>190?.42:.75;
            double avg=(1-mix)/weight;
            best.r=(byte)Min(255,(red*avg+best.r*mix)*body+glint*255);
            best.g=(byte)Min(255,(green*avg+best.g*mix)*body+glint*252);
            best.b=(byte)Min(255,(blue*avg+best.b*mix)*body+glint*224);
            best.a=(byte)Min(255,best.a*.53+cover*.86);
            if (best.a>115 || canvas[at].a<best.a) canvas[at]=best;
        }
    }
}
