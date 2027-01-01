using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class SectInk
{
    internal static readonly InkPattern SpringBud=ThreadInk.Flight(T.Bud,3,1.72f,true);
    internal static readonly InkPattern Snow=ThreadInk.Eddy(T.Glacier,3,-3.2f,.31f);
    internal static readonly InkPattern Jasmine=ThreadInk.Flight(T.Flower,5,2.84f);
    internal static readonly InkPattern Cleaver=ThreadInk.Flight(T.KitchenKnife,2,1.17f);
    internal static readonly InkPattern WokFire=ThreadInk.Court(T.Fire,4,.5f,-3.24f,true);
    internal static readonly InkPattern Taster=ThreadInk.Flight(T.Needle,3,2.4f);
    internal static readonly InkPattern SpiritJet=ThreadInk.Flight(T.Drop,5,2.92f,true);
    internal static readonly InkPattern WineTrail=ThreadInk.Eddy(T.Ferment,3,-3.34f,.27f);
    internal static readonly InkPattern BurningSpirit=ThreadInk.Flight(T.Fire,5,2.49f,true);
    internal static readonly InkPattern Intoxicated=ThreadInk.Court(T.Ferment,3,.64f,5.31f);
    internal static readonly InkPattern Spool=ThreadInk.Flight(T.Spindle,2,2.4f);
    internal static readonly InkPattern Skein=ThreadInk.Eddy(T.Silk,3,3.18f,.34f);
    internal static readonly InkPattern Shuttle=ThreadInk.Flight(T.Spindle,4,2.16f,true);
    internal static readonly InkPattern ThreadCut=ThreadInk.Flight(T.SilkFan,2,2.3f);

    /// <summary>水色铺在杯底，芽尖随水循涡，叶片比水面抬高一层。</summary>
    internal static void TeaOcean(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale,t=p.Time,a=p.Working;
        l.Spot(p.At,.85f*s,"#165455",a*.43f,true,.66f);
        for(int j=0;j<3;j++)
        {
            float turn=Repeat(p.Phase+j*.34f,1);
            Ring(l,p,Pigment.Spirit,.21f+.73f*turn,1-turn);
        }
        for(int j=0;j<9;j++)
        {
            float phi=j*PI*2/9+t*1.62f;
            var at=Rim(p,phi,.56f+.16f*Sin(phi*2.4f+j));
            l.Part(at.y-p.At.y);
            l.Picture(T.FleckLeaf,at,s*.21f,phi+.17f*Sin(t*5-j),a,Sin(phi)>0);
            var leaf=at+new Vector2(.03f,.11f+.038f*Sin(4*t-j))*s;
            l.Picture(T.Bud,leaf,s*.17f,.45f*Cos(phi),a,Sin(phi)>0);
        }
        l.Part(-.26f*s);
        l.Picture(T.TeaCup,p.At+Vector2.up*.24f*s,.59f*s,-.14f*Cos(t*1.43f),a);
        Vapour(l,p,.34f,"#beffd5");
    }

    private static void Vapour(InkLines l,in InkPose p,float width,string color)
    {
        for(int k=-1;k<=1;k++)
        {
            var last=p.At+new Vector2(width*k,.23f)*p.Scale;
            for(int j=1;j<=9;j++)
            {
                float f=j/9f;
                var point=p.At+new Vector2(width*k+.083f*Sin(p.Time*4-f*7+k),.23f+.68f*f)*p.Scale;
                l.Line(last,point,p.Scale*(.032f+.032f*f),color,p.Working*.6f*(1-f));
                last=point;
            }
        }
    }

    /// <summary>竹笼每一候开一层。露出来的是前后错落的蒸膳和锅边的火苗。</summary>
    internal static void Feast(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale,a=p.Working,t=p.Time;
        for(int n=0;n<5;n++)
        {
            float phase=n*PI*.4f+t*.57f;
            var at=Rim(p,phase,.72f);
            float h=SmoothStep(0,1,Clamp01((t-n*.15f)*2.27f));
            l.Part(at.y-p.At.y);
            l.Spot(at,s*.197f,c.Edge,a*.5f,true,.54f);
            l.Picture(T.Steamer,at,.31f*s,.05f*Sin(phase),a);
            l.Picture(n%2==1?T.Fruit:T.Flower,at+Vector2.up*.083f*s,.18f*s,0,h*a);
            var lid=at+new Vector2(Cos(phase)*.17f*h,.033f+.22f*h)*s;
            l.Picture(T.Steamer,lid,s*.304f,-.45f*h*Cos(phase),a*(1-h));
            for(int j=0;j<3;j++)
            {
                float u=Repeat(t*.9f-j*.27f,1);
                var wisp=at+new Vector2(.051f*Sin(t*4-j),.14f+.18f*u)*s;
                l.Spot(wisp,s*(.036f+.03f*u),"#ffefd3",a*h*(1-u)*.66f);
            }
        }
        l.Part(-s*.13f);
        var stove=p.At+Vector2.up*(.12f*s);
        for(int j=-1;j<=1;j++)
        {
            float f=Cos(t*12+j*3.74f);
            l.Picture(T.Fire,stove+new Vector2(j*.13f,-.129f)*s,s*(.144f+.027f*f),.1f*f,a);
        }
        l.Picture(T.Casserole,stove,s*.437f,.021f*Sin(t*6),a);
        for(int j=0;j<5;j++)
        {
            float f=Repeat(t*1.76f-j*.317f,1);
            var bubble=stove+new Vector2(.051f*(j-2),.052f+.076f*f)*s;
            l.Spot(bubble,s*.024f,"#ffedb8",a*Sin(f*PI));
        }
        Vapour(l,p,.087f,"#ffebcd");
    }

    /// <summary>酒液沿坛口的倾斜方向抛落。地上先扩散，蒸气再升起。</summary>
    internal static void WineSea(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale,t=p.Time,a=p.Working;
        for(int j=0;j<4;j++)
        {
            float u=Repeat(j*.25f+.76f*t,1);
            Ring(l,p,Pigment.Bronze,u,(1-u)*.8f);
        }
        var root=p.At+new Vector2(.29f*Sin(t*2),.58f)*s;
        var tap=root+Vector2.left*.23f*s;
        l.Picture(T.Ferment,root,.49f*s,1.29f+.37f*Sin(t*5),a,true);
        var last=tap;
        for(int j=1;j<=16;j++)
        {
            float v=j/16f;
            var next=Vector2.Lerp(tap,p.At,v)+new Vector2(-.17f*Sin(v*PI),.23f*v*(1-v))*s;
            l.Line(last,next,.094f*s,"#db8632",a);
            l.Line(last,next,.037f*s,"#fff8bf",a*.88f);
            if(j%3==1)l.Spot(next+Vector2.right*.076f*s,s*.042f,"#ffedb8",a);
            last=next;
        }
        for(int n=0;n<11;n++)
        {
            float f=Repeat(t*.71f-n*.289f,1);
            var at=Rim(p,n*2.4f+t,f*.76f)+Vector2.up*s*(.07f+.32f*f);
            l.Spot(at,s*.217f,"#ffd394",a*.265f*Sin(f*PI),n%2==1,.65f);
        }
    }

    internal static void Warp(InkLines l,in InkPose p,in Pigment c)
    {
        for(int n=0;n<=12;n++)
        {
            float u=n/6f-1;
            l.Line(p.Point(u,0),p.Point(u,1),.067f,n%3==0?"#b43f58":"#ffe6cd",.81f);
        }
        for(int n=0;n<=6;n++)
        {
            float u=n/6f;
            l.Line(p.Point(-1,u),p.Point(1,u),.086f,n%2==0?"#edd089":"#ff7492",.91f);
        }
        l.Picture(T.Spindle,p.Point(Sin(p.Time*6),.67f),.52f,PI*.5f,Clamp01(p.Y.magnitude));
    }

    /// <summary>经线和纬线都只接已到场且未折断的梭座，断口处留下垂丝。</summary>
    internal static void Brocade(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Time,s=p.Scale;
        for(int i=0;i<4;i++)
        {
            if(i>=p.Extrusion.x||(p.Contents&1<<i)!=0)continue;
            var point=Node(p,i);
            var next=Node(p,(i+1)%4);
            var side=Vector2.Perpendicular((point-p.At).normalized)*(.43f*s);
            l.Part(point.y-p.At.y);
            l.Line(point+side,point-side,.072f*s,"#84403e",a);
            l.Picture(T.Spindle,point+Vector2.up*(.13f*s),.348f*s,.12f*Sin(t*6+i),a);
            bool both=(i+1)%4<p.Extrusion.x && (p.Contents&1<<((i+1)%4))==0;
            for(int n=0;n<6;n++)
            {
                float f=(n+.5f)/6;
                var at=Vector2.Lerp(point,p.At,f);
                var to=both?Vector2.Lerp(next,p.At,1-f):at+new Vector2(.056f*Sin(t*4+n),-.073f)*s;
                l.Line(at,to,s*.025f,n%2==0?"#ffd26e":"#f87eac",a*.93f,true);
            }
        }
    }
}
