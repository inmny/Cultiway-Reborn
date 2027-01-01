using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>昔日与今身。转生、续命和渡步依次使用真实回执、实际脚点和已行路段。</summary>
internal static partial class Brushwork
{
    /// <summary>一尾拐弯的小鱼。背光腹白，尾扇的摆幅滞后半拍。</summary>
    private static void Carp(InkLines l,Vector2 head,Vector2 axis,float r,float t,in Pigment c,float a,bool rear=false)
    {
        var n=Vector2.Perpendicular(axis);
        var joint=head-axis*r+n*(Sin(t)*r*.24f);
        var end=joint-axis*(r*.43f)+n*(Sin(t-.73f)*r*.43f);
        Spine(l,head,joint,n*(.18f*r*Cos(t)),.26f*r,c,a,rear,.31f);
        Gloss(l,head,.263f*r,1,c,a,rear);
        l.Spot(head+n*r*.11f,.071f*r,c.Edge,a,rear);
        for(int i=-1;i<=1;i+=2)
        {
            var fin=end+n*(r*.34f*i);
            l.Face(joint,fin,end,c.Mid,a,rear);
            l.Line(joint,fin,.068f,c.Lit,a,rear);
        }
    }

    /// <summary>残灯的青焰缩在破盏里，飞散的灯灰沿已走的弧线。</summary>
    internal static void WaningLight(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        Trail(l,p,2.68f*r,.112f,c,a,.19f);
        Arc(l,p.At,Vector2.right*r*.79f,Vector2.up*r*.46f,3.21f,2.71f,.11f,Pigment.Rock,a,p.Behind);
        var flame=p.At+new Vector2(.29f*Sin(11*p.Time),r*.89f);
        Spine(l,p.At,flame,p.Y*(.16f*Sin(17*p.Time)),.22f*r,c,a,p.Behind);
    }

    /// <summary>倒影仿佛从脚下的水面起身，最后仍归一人。</summary>
    internal static void OldReflection(InkLines l,in InkPose p,in Pigment c)
    {
        float q=p.ActionAge<0?1:1-Window(p.Phase,.11f,.81f);
        Robe(l,p.At-p.X*(q*1.06f),-p.X,.86f+q*.41f,q,-.46f,c,p.Working*.56f,true);
        for(int i=0;i<4;i++)
        {
            var at=p.At-Vector2.up*(i*.144f);
            var width=Vector2.right*(.37f+.16f*Sin(p.Time*9+i));
            l.Line(at-width,at+width,.081f,c.Lit,p.Working*.67f,true);
        }
    }

    /// <summary>双鱼各衔对方尾梢。与同门的渡步、水脉使用不同重心。</summary>
    internal static void TwinFish(InkLines l,in InkPose p,in Pigment c)
    {
        var axis=Ray(p.Time*8)*p.Scale;
        var n=Vector2.Perpendicular(axis.normalized);
        for(int j=-1;j<=1;j+=2)
            Carp(l,p.At+axis*(j*.63f),n*j,p.Scale*1.13f,p.Time*13,j>0?c:Pigment.Bronze,p.Working,p.Behind);
    }

    /// <summary>付岁前只见施术人旁的刻漏，不预演死者起身。</summary>
    internal static void TwelveYears(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At+p.X*.79f+Vector2.up*.74f;
        for(int j=-1;j<=1;j+=2)
        {
            var head=at+Vector2.up*(j*.57f);
            l.Face(at,head-Vector2.right*.33f,head+Vector2.right*.33f,c.Lit,p.Working*.54f);
            l.Line(head-Vector2.right*.34f,head+Vector2.right*.34f,.117f,Pigment.Bronze.Mid,p.Working);
        }
        for(int i=0;i<6;i++)
            l.Spot(at+Vector2.up*(.52f-Repeat(p.Time*1.41f+i*.17f,1)),.051f,c.Core,p.Working);
    }

    /// <summary>回转的年轮折向本人，不另造一个人。</summary>
    internal static void Youth(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int i=0;i<3;i++){
            float r=1.03f-t*.61f;
            Arc(l,p.At+Vector2.up*(.31f*i+t*.47f),Vector2.right*r,Vector2.up*r*.41f,-p.Time*8+i,3.66f,.097f,c,1-t,false,true,r*.43f);
        }
    }

    /// <summary>白水渡沿脚点分出芦叶，芦花顺尾风弯曲。</summary>
    internal static void WhiteReeds(InkLines l,in InkPose p,in Pigment c)
    {
        Trail(l,p,3.61f,.29f,c,p.Working,.13f);
        for(int j=-1;j<=1;j+=2)
        {
            var at=p.At+p.Y*(j*.47f);
            var tip=at+Vector2.up*.63f-p.X*.46f;
            Spine(l,at,tip,p.Y*(.17f*j),.079f,c,p.Working);
            Facet(l,tip,tip-p.X*.39f,p.Y*.13f,c,p.Working);
        }
    }

    /// <summary>忘川的鱼骨在贴地水头里浮沉，水头移出后原处只留一线余波。</summary>
    internal static void MilkyWave(InkLines l,in InkPose p,in Pigment c)
    {
        float half=Acos(Clamp(p.Section.x,-1,1));
        float r=p.ActionAge<0?.61f:BeatShape.Wave(p.Phase,(p.Contents&4)!=0)*p.Scale;
        int n=Clamp(CeilToInt(half*4),3,9);
        for(int j=0;j<n;j++)
        {
            float angle=half*((2*j+1f)/n-1);
            var d=Turn(p.X,angle);
            var toe=p.At+d*r;
            l.Part(toe.y-p.Ground);
            Arc(l,p.At,p.X*r,p.Y*r,angle-half/n,2*half/n,.29f,c,p.Working,true);
            if(j%2==0)Carp(l,toe+Vector2.up*.24f,Vector2.Perpendicular(d),.54f,p.Time*14+j,c,p.Working);
            else Bone(l,toe,toe+d*.39f,.11f,Pigment.Rock,p.Working);
        }
    }

    /// <summary>白灯在受助者头顶收走阴丝，成功的祓除另留解结。</summary>
    internal static void LastLamp(InkLines l,in InkPose p,in Pigment c)
    {
        var foot=p.At+p.Section;
        var at=foot+Vector2.up*(1.51f+.27f*Sin(p.Time*6));
        l.Part(foot.y-p.Ground);
        Lantern(l,at,.63f,p.Time,c,p.Working,true);
        for(int j=-1;j<=1;j+=2)
            Strand(l,foot+Vector2.right*(j*.54f),at,Vector2.right*(.37f*j),.091f,p.Time*6,.08f,c.Mid,p.Working);
    }

    /// <summary>六根轮柱逐次开门。尚未轮到的柱基只留一片地影。</summary>
    internal static void SixDoors(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        for(int j=0;j<6;j++)
        {
            var d=Ray(PI*j/3);var basePoint=p.At+d*r*.87f;
            var head=basePoint+Vector2.up*(.49f+.84f*Window(p.Extrusion.x-j,0,1));
            l.Part(basePoint.y-p.Ground);
            Plinth(l,basePoint,.32f,.18f,Pigment.Rock,a);
            if(p.Extrusion.x<=j)continue;
            l.Line(basePoint,head,.179f,c.Base,a);
            Lantern(l,head,.57f,p.Time+j,c,a);
            if(p.Extrusion.x==j+1)l.Line(basePoint,p.At,.13f,c.Core,a*(1-p.Phase),true);
        }
    }

    /// <summary>残灯变成六道法轮，轮内双鱼循着旋向追逐。</summary>
    internal static void CycleLamp(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale;var at=p.At+Vector2.up*(1.49f*r);
        l.Part(1.04f);
        Arc(l,at,Vector2.right*r,Vector2.up*r,p.Time,6.19f,.126f,c,p.Working);
        var ranks=new RankLine(p,p.Seed==4?6:3);
        for(int i=0;i<ranks.Slots;i++)
        {
            if(!ranks.Present(i))continue;
            var d=Ray(p.Time*1.4f+i*2*PI/ranks.Slots);
            var lamp=at+d*r+ranks.Lean(i,.29f*r);
            float flame=ranks.Waiting(i)?1:.27f+.63f*ranks.Open(i);
            l.Line(at,lamp,.094f,c.Mid,p.Working);
            Lantern(l,lamp,r*.46f*flame,p.Time+i,c,p.Working);
        }
        if(p.Seed>=3)for(int j=-1;j<=1;j+=2){
            var axis=Ray(p.Time*4)*j;
            Carp(l,at+axis*(r*.41f),Vector2.Perpendicular(axis),.51f*r,p.Time*11,j>0?c:Pigment.Bronze,p.Working);
        }
    }
}
