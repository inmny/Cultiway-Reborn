using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class SectInk
{
    /// <summary>一弦拔响后由弯到直，泛音向两端走。</summary>
    internal static void SoundBlade(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Time, a=p.Working;
        Vector2 last=p.Point(-.33f,-1.4f);
        for(int j=1;j<=16;j++)
        {
            float v=j/8f-1;
            var next=p.Point(.9f-.97f*v*v+.09f*Sin(15*t-7*v),1.4f*v);
            l.Line(last,next,(.27f-.15f*Abs(v))*p.Scale,c.Base,a,p.Behind);
            l.Line(last,next,p.Scale*.097f,c.Core,a,p.Behind);
            if ((j+p.Seed)%4==0)l.Spot(next,p.Scale*.123f,c.Lit,a,p.Behind);
            last=next;
        }
    }

    internal static readonly InkPattern Tuning=ThreadInk.Eddy(T.Cord,3,-4.2f,.27f);
    internal static void SplitChord(InkLines l,in InkPose p,in Pigment c)
    {
        SoundBlade(l,p,Pigment.Arc);
        for(int i=-1;i<=1;i+=2)
        {
            var cord=p.Point(-.11f,1.19f*i);
            for(int j=1;j<=7;j++)
            {
                var tip=p.Point(-.1f-.23f*j,(1.2f+.45f*Sin(.74f*j-p.Time*14))*i);
                l.Line(cord,tip,.084f*p.Scale,c.Lit,p.Working*(1-j*.11f),p.Behind);
                cord=tip;
            }
        }
    }

    /// <summary>七弦横陈，低弦先沉，高弦后颤。琴身在阵前后分层。</summary>
    internal static void SoundHall(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale,a=p.Working, q=p.Time;
        for (int end=-1;end<=1;end+=2)
        {
            var foot=p.At+new Vector2(.83f,.14f)*(s*end);
            l.Picture(T.Lacquer,foot,.97f*s,1.79f,a,end>0);
        }
        for(int j=-3;j<=3;j++)
        {
            float v=.116f*j;
            float amp=Sin(15*q-j*.82f)*.063f;
            Vector2 last=p.At+new Vector2(-.83f,-.14f+v)*s;
            for(int i=1;i<=16;i++)
            {
                float h=i/8f-1;
                var at=p.At+new Vector2(.83f*h,.14f*h+v+amp*Cos(h*PI*1.5f)*(1-h*h))*s;
                l.Line(last,at,s*.066f,"#473453",a*.64f,j>0);
                l.Line(last,at,s*.032f,c.Lit,a*.92f,j>0);
                if (i==1+FloorToInt(Repeat(q*15+3*j,16)))l.Spot(at,s*.052f,c.Core,a,j>0);
                last=at;
            }
        }
        Ring(l,p,c,.34f+p.Phase*.71f,(1-p.Phase)*.89f);
    }

    internal static readonly InkPattern Stone=ThreadInk.Flight(T.Obsidian,2,1.13f);
    internal static readonly InkPattern Fight=ThreadInk.Court(T.Ivory,3,.47f,4.3f);
    internal static readonly InkPattern Closing=ThreadInk.Flight(T.Ivory,3,2.42f,true);

    /// <summary>山水屏风依挡面升起。</summary>
    internal static void FoldedHills(InkLines l,in InkPose p,in Pigment c)
    {
        float span=p.X.magnitude, high=p.Y.magnitude;
        if (high<.04f) return;
        var axis=p.X.normalized;
        for(int i=-4;i<=4;i++)
        {
            var origin=p.At+p.X*(.23f*i)+Vector2.Perpendicular(axis)*((i&1)*.17f);
            var tip=origin+p.Y*(.71f+.17f*Cos(1.7f*i+.93f*p.Time));
            bool back=origin.y>=p.At.y;
            float fade=Clamp01(high*3);
            l.Line(origin,tip,.19f,"#633b35",fade,back);
            l.Picture(T.InkBluff,(origin+tip)*.5f,Min(.57f*span,high),.08f*Sin(i+p.Time),fade,back);
            l.Picture(T.EndCap,tip,.32f,0,fade,back);
        }
    }

    internal static readonly InkPattern InkDrop=ThreadInk.Flight(T.Brush,4,2.63f);
    internal static readonly InkPattern EyeDot=ThreadInk.Flight(T.RedPearl,3,2.23f,true);
    internal static readonly InkPattern MountainInk=ThreadInk.Flight(T.InkBluff,4,2.14f);
    internal static void Ruling(InkLines l,in InkPose p,in Pigment c)
    {
        l.Line(p.Point(0,-1.35f),p.Point(0,1.2f),.39f*p.Scale,"#212138",p.Working,p.Behind);
        for(int j=-4;j<=4;j++)
        {
            float dz=.096f*Sin(p.Time*13+j);
            l.Line(p.Point(-.24f+dz,j*.27f),p.Point(.12f,j*.26f),.077f,c.Lit,p.Working*.74f,p.Behind);
        }
        l.Picture(T.Brush,p.Point(.1f,1.12f),.86f*p.Scale,.89f,p.Working,p.Behind);
    }
    internal static void RedWord(InkLines l,in InkPose p,in Pigment c)
    {
        float h=1-SmoothStep(0,1,Clamp01(p.Time*2.4f));
        l.Spot(p.At,p.Scale*.69f,c.Edge,.45f*p.Working,true,.66f);
        l.Picture(T.Cinnabar,p.At+Vector2.up*(.32f+1.19f*h)*p.Scale,1.19f*p.Scale,-.26f*h,p.Working);
    }

    /// <summary>脚点先落影，山肩或碑身各自拔起。近处错开留出阵心。</summary>
    internal static void Forest(InkLines l,in InkPose p,in Pigment c)=>Range(l,p,false);
    internal static void Panorama(InkLines l,in InkPose p,in Pigment c)=>Range(l,p,true);
    private static void Range(InkLines l,in InkPose p,bool water)
    {
        float s=p.Scale;
        for(int i=0;i<9;i++)
        {
            float r=2*PI*i/9+.14f;
            float h=SmoothStep(0,1,Clamp01((p.Time-.097f*((3*i+2)%7))*3.1f));
            var foot=Rim(p,r,.68f+.17f*Cos(i*2.7f));
            bool back=Sin(r)>0;
            float w=s*(.405f+.134f*Cos(4*i))*(back?1.12f:.77f);
            if(water)w*=1.61f;
            float a=p.Working*h;
            l.Spot(foot,w*.61f,"#25243a",a*.58f,true,.52f);
            var top=foot+Vector2.up*w*(water?.22f:.58f)*h;
            if(!water)
            {
                l.Line(foot+Vector2.right*w*.08f,foot+new Vector2(.53f,-.22f)*w,w*.32f,"#272236",a*.46f,true);
                l.Picture(T.Stela,top+new Vector2(.085f,.1f)*w,w,.12f*(1-h)*Sin(i*3),a,back);
            }
            l.Picture(water?T.InkBluff:T.Stela,top,w,.12f*(1-h)*Sin(i*3),a,back);
            if(!water)l.Picture(T.Cinnabar,top,w*.4f,0,a*(.74f+.26f*Sin(6*p.Time-i)),back);
        }
        if(!water)return;
        var last=Rim(p,p.Time,.51f);
        for(int j=1;j<=26;j++)
        {
            float k=j/26f;
            var at=Rim(p,p.Time-k*6.2f,.51f+.09f*Sin(k*11+p.Time));
            l.Line(last,at,.153f*s,"#5eacba",.73f*p.Working,true);
            l.Line(last,at,.068f*s,"#cdebd5",.9f*p.Working,true);
            last=at;
        }
        l.Picture(T.Skiff,last,.41f*s,p.Time+.22f,p.Working);
    }

    internal static readonly InkPattern FootCloud=ThreadInk.Eddy(T.Breeze,3,2.76f,.19f,true);
    internal static readonly InkPattern Compass=ThreadInk.Court(T.JadeKnot,3,.51f,2.6f);
    internal static readonly InkPattern Track=ThreadInk.Flight(T.StrawHat,3,2.14f);
    internal static readonly InkPattern Sail=ThreadInk.Court(T.Skiff,2,.74f,-3.8f);
    internal static readonly InkPattern SeedWind=ThreadInk.Flight(T.Fruit,2,1.74f);
    internal static readonly InkPattern Pruning=ThreadInk.Flight(T.FleckLeaf,5,2.69f,true);
    internal static readonly InkPattern BrokenBranch=ThreadInk.Court(T.Briar,3,.8f,3.46f);

    internal static void Milepost(InkLines l,in InkPose p,in Pigment c)
    {
        float speed=p.Time*1.53f;
        var prev=p.At;
        for(int i=0;i<17;i++)
        {
            float f=i/16f;
            var foot=Rim(p,f*4.5f+.24f,f);
            l.Line(prev,foot,.06f*p.Scale,c.Lit,.68f*p.Working,true);
            if(i%4==0)
            {
                var hat=foot+Vector2.up*p.Scale*(.23f+.047f*Sin(i+speed*4));
                l.Line(foot,hat,p.Scale*.075f,"#724438",p.Working,foot.y>p.At.y);
                l.Picture(T.StrawHat,hat,.36f*p.Scale,.16f*Sin(i+speed),p.Working,foot.y>p.At.y);
            }
            prev=foot;
        }
    }

    /// <summary>一枝枯折，另一枝从折处重新发芽。果实摆动比枝头慢半拍。</summary>
    internal static void LiveBranch(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale,a=p.Working;
        for(int i=0;i<6;i++)
        {
            float r=i*PI/3+.31f;
            var prev=p.At;
            for(int j=1;j<=6;j++)
            {
                float f=j/6f;
                float grow=SmoothStep(0,1,Clamp01((p.Time-.12f*j)*2.7f));
                float turn=r+.47f*Sin(3.3f*f+.33f*i)+.13f*Sin(p.Time*3-f);
                var at=Rim(p,turn,f*grow);
                if(i==0 && j==4)break;
                bool back=at.y>p.At.y;
                l.Line(prev,at,s*(.16f-.12f*f),"#522c31",a,back);
                l.Line(prev,at,s*(.07f-.06f*f),"#be8050",a,back);
                if(j>=3)l.Picture(j==6 && i%2==1?T.Fruit:T.FleckLeaf,at,s*.33f,turn+1.21f*j,a*grow,back);
                prev=at;
            }
        }
    }
}
