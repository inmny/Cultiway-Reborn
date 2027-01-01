using PixelFx;
using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>锋、弦与引线都由实际接触给定作用轴和端点，笔画与游戏时钟同步。</summary>
internal static partial class SectInk
{
    /// <summary>震响在全周扩散。</summary>
    internal static void BellWave(InkLines l,in InkPose p,in Pigment c)
    {
        float radius=p.ActionAge<0?.71f:p.Scale*BeatShape.Wave(p.Phase,(p.Contents&4)!=0);
        for(int i=0;i<32;i++)
        {
            var x=i*PI/16;
            var n=new Vector2(Cos(x),Sin(x));
            var left=p.At+n*radius;
            var right=p.At+new Vector2(Cos(x+PI/16),Sin(x+PI/16))*radius;
            float h=.23f+.41f*Abs(Sin(i*PI/8+p.Time*6));
            l.Line(left,right,.112f,c.Lit,p.Working,true);
            if(i%2==0)l.Between(T.Lacquer,left,left+Vector2.up*h,.23f,p.Working,rear:n.y>0);
            l.Line(left+Vector2.up*h,right+Vector2.up*h,.086f,c.Core,p.Working,n.y>0);
        }
        float a=p.Working;
        var q=p.At+Vector2.up*(1.18f+.28f*Sin(p.Phase*PI));
        l.Between(T.Lacquer,q+Vector2.up*.62f,q-Vector2.up*.4f,1.11f,a);
        for(int i=-2;i<=2;i++)
        {
            var end=q+new Vector2(i*.26f,-.84f+.14f*Sin(i+p.Time*18));
            l.Line(q+Vector2.right*i*.19f,end,.073f,c.Core,a);
            l.Spot(end,.13f,c.Lit,a);
        }
        l.Spot(q-Vector2.up*.31f,.46f,"#ffc478",a,false,.33f);
        l.Spot(q-Vector2.up*.31f,.33f,c.Edge,a,false,.28f);
    }

    /// <summary>断裂的弦从琴枕两边弹回。</summary>
    internal static void Rupture(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge>=0)
        {
            // 崩弦后每一截都在自己的波峰上卷回，断端露白。
            float reach=p.Scale*BeatShape.Wave(p.Phase,(p.Contents&4)!=0);
            float angle=Acos(Clamp(p.Section.x,-1,1));
            int ends=angle>2?16:7;
            for(int i=0;i<ends;i++)
            {
                float mid=angle*(2f*(i+.5f)/ends-1);
                var face=p.X*Cos(mid)+p.Y*Sin(mid);
                var b=p.At+face*reach+Vector2.up*.41f;
                var side=Vector2.Perpendicular(face);
                float drag=Min(1.15f,reach*.51f);
                var tip=b-face*drag+side*(Sin(i*4+p.Time*15)*.66f);
                l.Line(b,tip,.18f,c.Mid,p.Working);
                l.Between(T.Ivory,tip,b,.26f,p.Working);
                l.Line(b-side*.41f,b+side*.37f,.11f,c.Core,p.Working);
                l.Spot(tip,.118f,c.Fleck,p.Working);
            }
        }
        var q=p.At+Vector2.up*.5f;
        l.Between(T.Lacquer,q-Vector2.right,q+Vector2.right,.57f,p.Working);
        for(int j=-1;j<=1;j+=2)
        {
            var from=q+Vector2.right*(j*.9f);
            for(int k=0;k<3;k++)
                l.Line(from,from-Vector2.right*(j*.85f)+Vector2.up*(p.ActionAge<0?0:
                    Sin(PI*p.Phase)*(.92f+.42f*k)*j+Sin(p.Time*38+k)*.23f),.068f,c.Core,p.Working);
        }
    }

    /// <summary>贯穿整条实线，越过的每一人由执行器判定。</summary>
    internal static void Through(InkLines l,in InkPose p,in Pigment c)
    {
        var root=p.At+Vector2.up*.53f;
        float a=p.Working;
        var tip=root+p.Section;
        if(p.Section.sqrMagnitude<.01f)
        {
            float t=p.ActionAge<0?p.Phase:1;
            for(int i=0;i<6;i++)
            {
                var tipAt=root+p.X*.61f;
                var tail=tipAt+new Vector2(Cos(i*1.05f),Sin(i*1.05f))*(1.42f*(1-t));
                l.Line(tail,tipAt,.086f,c.Lit,t*a);
                l.Spot(tipAt,.12f+.11f*(1-t),c.Core,t*a);
            }
            return;
        }
        var side=p.Y*((p.Contents&8)!=0?.72f:.44f);
        a*=Clamp01((1-p.Phase)*2);
        float flash=1-SmoothStep(0,1,InverseLerp(.23f,.42f,p.Phase));
        l.Spot(root,.31f+.48f*flash,c.Core,a*flash);
        l.Face(root+side*flash,root-side*flash,tip,c.Mid,.52f*a,true);
        for(int i=0;i<6;i++)
        {
            float f=(i+.5f)/6;
            var point=Vector2.Lerp(root,tip,f);
            var shift=side*(1-flash)*(.31f+f);
            l.Line(point-shift,point+shift,.073f,c.Lit,a*(1-flash));
        }
        l.Line(root,tip,.15f,c.Core,a);
        for(int j=-1;j<=1;j+=2)
            l.Line(root+side*j*flash,tip,.067f,c.Lit,a*.87f);
        l.Spot(tip,.33f,c.Fleck,a);
    }

    /// <summary>护身剑尖绕过肩背，亮刃沿挡面外沿走。</summary>
    internal static void RovingSteel(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale*.63f*(p.ActionAge<0?p.Phase:1);
        for(int i=0;i<5;i++)
        {
            float s=p.Time*3.54f+i*PI*.4f;
            var radial=new Vector2(Cos(s),Sin(s));
            var tip=p.At+radial*r+Vector2.up*(.51f+.14f*Sin(s*3));
            var tangent=Vector2.Perpendicular(radial);
            float response=Clamp01(Vector2.Dot(radial,p.Section.normalized))*Clamp01(p.Section.magnitude);
            tangent=Vector2.Lerp(tangent,radial,response);
            l.Spot(tip,.13f,c.Core,p.Working*response);
            l.Line(tip,tip-radial*.47f,.096f,c.Lit,p.Working*.68f);
            l.Between(T.Sword,tip-tangent*.84f,tip+tangent*.87f,.37f,p.Working,rear:radial.y>0);
            l.Line(tip-tangent*.71f,tip-tangent*1.16f-radial*.21f,.091f,c.Lit,p.Working,true);
        }
    }

    /// <summary>肘、拳与岩角都靠真实拳端定位。</summary>
    internal static void Uppercut(InkLines l,in InkPose p,in Pigment c)
    {
        float u=p.ActionAge<0?0:p.Phase;
        int side=((int)p.Extrusion.x&1)==0?1:-1;
        Vector2 q=p.At+Vector2.up*.72f;
        Vector2 at=p.At+BeatShape.Hand(p.X,p.Y,p.Scale,u,side,(p.Contents&2)!=0);
        float lift=Sin(u*PI);
        Vector2 end=at+Vector2.up*(.21f+lift*1.08f);
        l.Spot(at,.55f,c.Edge,p.Working*.54f,true,.46f);
        l.Between(T.CloudCuff,q,end,.74f,p.Working,rear:end.y>q.y);
        l.Picture(T.Lamellar,q,.91f,-.36f+u,p.Working,true);
        l.Picture(T.Gauntlet,end,1.26f,Atan2(p.X.y,p.X.x)+lift*1.1f,p.Working);
        FractureLift(l,at,lift,u,c,p.Working);
    }

    /// <summary>上挑托起尘屑。</summary>
    private static void FractureLift(InkLines l,Vector2 at,float lift,float u,in Pigment c,float a)
    {
        for(int i=-2;i<=2;i++)
        {
            var stone=at+Vector2.right*(i*.36f)+Vector2.up*(lift*(1.62f-.22f*Abs(i)));
            var basePoint=at+Vector2.right*(i*.36f);
            l.Spot(basePoint,.37f,c.Edge,a*lift*.56f,true,.47f);
            l.Line(basePoint,stone,.09f,c.Lit,a*lift*.54f,true);
            l.Picture(T.Crag,stone,.76f+Sin(i*4)*.19f,i+4*u,a*lift);
        }
    }
}
