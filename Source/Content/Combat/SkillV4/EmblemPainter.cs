using System;
using System.Collections.Generic;
using Cultiway.Core.Skills.Spells;
using UnityEngine;
using static System.Math;

namespace Cultiway.Content.Combat.SkillV4;

/// <summary>归一化画幅上按实际阵位排开姿态，最后在目标像素网格保护轮廓。无场景、随机数或共享写入。</summary>
internal sealed class EmblemPainter(IReadOnlyDictionary<string,Color32[]> art, SkillEmblem plan, int size, int phase)
{
    private readonly Color32[] canvas = new Color32[size * size];
    private Color32 light;
    private static readonly Color32 Edge = new(18,26,39,238);
    private const double Turn = 2*PI;

    internal Color32[] Paint()
    {
        var pose = art[plan.Basis];
        int peak = 0;
        foreach (var c in pose)
        {
            int rank = (c.r+c.g+c.b + 3*(Max(c.r,Max(c.g,c.b))-Min(c.r,Min(c.g,c.b))))*c.a;
            if (rank <= peak) continue;
            peak = rank;
            light = c;
        }
        // 取亮部色相做背光。过亮的火焰对浅纸也要留出墨边。
        light.a = 228;
        int warm = 0, cool = 0;
        foreach (var c in pose)
            if (c.a >= 130) { warm += c.r; cool += c.b; }
        if (warm > cool*1.3) light = new Color32(255,155,62,234);
        else if (cool > warm*1.15) light = new Color32(110,215,248,234);
        bool blade = plan.Gesture == SpellGesture.Blade;
        bool flying = blade || plan.Gesture is SpellGesture.Orb or SpellGesture.Bolt or SpellGesture.Needle;
        if (plan.Return || plan.Bond == SwarmBond.Wheel)
            Curve(.5,.49,.43,.39,.29,.93,0);
        if (plan.Source.HasValue) Origin(plan.Source.Value);

        int count = Min(plan.Copies, size <= 16 ? 3 : size <= 24 ? 4 : 6);
        double angle = !flying ? 0 : plan.Route switch
        {
            SpellFlightRoute.Dive => -1.35, SpellFlightRoute.Flank => 1.02, SpellFlightRoute.Return => 2.55,
            _ => .64
        };
        if (count <= 1)
        {
            if (flying)
            {
                Ray(.50,.5,angle,.84,.165);
                Ray(.50,.5,angle,.7,-.138);
                Curve(.27,.29,.19,.025,.4,.7,angle);
                Curve(.42,.29,.22,.018,.5,.87,angle);
            }
            Stamp(pose,.5,.5,flying ? 1.08 : .96,angle,blade,1);
            if (blade) Shine(.50+.28*Cos(angle),.50+.28*Sin(angle));
        }
        else
        {
            if (plan.To != null)
            {
                // 每个变化点使用离阵位置。远处断开，不让背面笔触压住主体。
                double axis = (int)plan.To.Value*PI/8;
                if (size >= 24)
                {
                    Curve(.5,.5,.345,.196,.08,.41,axis);
                    Curve(.5,.5,.345,.196,.58,.88,axis);
                }
                else Curve(.5,.5,.31,.14,.19,.56,axis);
                Ray(.5,.5,axis,.49,.025);
            }
            // 起阵看外轮廓，离阵看朝向。密阵留出中心关系，缩小时先减去重复成员。
            for (int i = count-1; i >= 0; i--)
            {
                double u = i/(count-1.0), t = Turn*i/count, x, y, a, width;
                switch (plan.Layout)
                {
                    case "Wings": case "Fan": case "Spread":
                        x = .46 - .16*Abs(2*u-1); y = .19 + .62*u;
                        a = .28 + .85*(u-.5); width = .59; break;
                    case "Ranks": case "Column": case "Line": case "Tempo":
                        x = .24+.49*u; y = .74-.49*u; a = .78; width = .59; break;
                    case "Dome": case "Arc":
                        t = .18+u*(PI-.36); x = .5+.34*Cos(t); y = .26+.39*Sin(t);
                        a = plan.Layout == "Arc" ? t+.56 : t-PI; width = .42; break;
                    case "Spiral": case "Funnel":
                        double radius = .13+.245*u;
                        x = .5+radius*Cos(t); y = .5+radius*Sin(t);
                        a = t+(plan.Layout=="Funnel" ? 2.8 : 1.14); width = .45; break;
                    default:
                        x = .5+.326*Cos(t); y = .5+.326*Sin(t);
                        a = t + (plan.Layout == "Halo" ? PI/2 : 0); width = .405; break;
                }
                a = plan.Bond switch
                {
                    SwarmBond.Converge => Atan2(.5-y,.5-x), SwarmBond.Train => .65,
                    SwarmBond.Wheel => t+PI/2, SwarmBond.Enclose => t+PI, _ => a
                };
                if (count <= 3 && plan.Layout is not ("Wings" or "Ranks")) width *= 1.24;
                if (plan.Child != null) { x = x*.83+.025; y = y*.86+.124; }
                if (i == 0) width *= 1.13;
                if (plan.Layout == "Halo") { x = .5+.84*(x-.5); y = .56+.84*(y-.5); }
                if (plan.Layout == "Funnel") { x = .5+(x-.5)*1.17; y = .54+(y-.5)*.72; }
                if (plan.Layout == "Dome") y += .055;
                if (plan.Waves > 1 && i > 0)
                {
                    double lag = .034 * (i % Min(plan.Waves,4));
                    x -= Cos(a)*lag;
                    y -= Sin(a)*lag;
                }
                // 给斜向的刃尖、护手留一圈余白。
                double margin = Min(.44,width*.5);
                x = Max(margin,Min(1-margin,x));
                y = Max(margin,Min(1-margin,y));
                if (flying) Ray(x,y,a,width*.78,.033);
                bool other = i%2 == 1 && plan.Other != null && art.ContainsKey(plan.Other);
                Stamp(other ? art[plan.Other] : pose,x,y,width, flying || other ? a : 0,
                    blade && !other, i == 0 ? 1 : .8);
            }
            if (plan.To != null)
            {
                Shine(.5,.5);
                int spokes = plan.To is SwarmLayout.Ranks or SwarmLayout.Wings ? 4 : 6;
                for (int j = 0; j < spokes; j++)
                {
                    double t = Turn*j/spokes;
                    Dot(.5+.117*Cos(t),.5+.117*Sin(t),light);
                }
            }
        }
        if (plan.Child != null && art.TryGetValue(plan.Child,out var child))
        {
            Curve(.756,.175,.21,.083,.14,.87,.14);
            Stamp(child,.773,.235,.44,0,false,1);
        }

        // 内缘保留原色，透明处按一像素补墨线。细线直接采最亮的有效样点。
        var result = (Color32[])canvas.Clone();
        for (int i = 0; i < canvas.Length; i++)
        {
            if (canvas[i].a > 55) continue;
            bool border = i >= size && canvas[i-size].a > 148 || i+size < canvas.Length && canvas[i+size].a > 148 ||
                i%size > 0 && canvas[i-1].a > 148 || i%size+1 < size && canvas[i+1].a > 148;
            if (border) result[i] = Edge;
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

    private void Stamp(Color32[] pixels,double cx,double cy,double width,double angle,bool blade,double strength)
    {
        double ca = Cos(angle), sa = Sin(angle), scale = 64/(width*size);
        double breadth = blade ? Max(1.55,Min(2.8,52/(width*size))) : 1;
        int extent = (int)Ceiling(width*size*.78);
        int samples = size < 32 || width < .7 ? 3 : 2;
        for (int y = Max(0,(int)(cy*size)-extent); y < Min(size,cy*size+extent); y++)
        for (int x = Max(0,(int)(cx*size)-extent); x < Min(size,cx*size+extent); x++)
        {
            Color32 best = default;
            int score = 0, weight = 0;
            for (int j = 0; j < samples; j++)
            for (int i = 0; i < samples; i++)
            {
                double dx = (x+(i+.5)/samples-cx*size)*scale, dy = (y+(j+.5)/samples-cy*size)*scale;
                int px = (int)(32+dx*ca+dy*sa), py = (int)(32+(dy*ca-dx*sa)/breadth);
                if ((uint)px >= 64 || (uint)py >= 64) continue;
                var c = pixels[py*64+px];
                weight += c.a;
                int rank = c.a*(400+c.r+c.g+c.b);
                if (rank <= score) continue;
                best = c;
                score = rank;
            }
            if (best.a < 45) continue;
            best.a = (byte)Min(255, best.a*.53 + .85*weight/(samples*samples));
            best.r = (byte)(best.r*strength);
            best.g = (byte)(best.g*strength);
            best.b = (byte)(best.b*strength);
            int at = y*size+x;
            if (best.a > 116 || canvas[at].a < best.a) canvas[at] = best;
        }
    }
}
