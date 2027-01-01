using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>星辰的地影、碎屑和昼夜响应。高弧飞星与星步的轨道只取飞过的位置。</summary>
internal static partial class Brushwork
{
    /// <summary>星核在半暗外壳内自转，偏心裂口和指向相反的短芒分别投影。</summary>
    private static void StarCore(InkLines l,Vector2 at,float r,float t,in Pigment c,float a,bool rear=false)
    {
        Gloss(l,at,r*.61f,.93f,c,a,rear);
        var n=Ray(t);var x=Vector2.Perpendicular(n);
        for(int j=-1;j<=1;j+=2)
        {
            Facet(l,at+x*r*.23f*j,at+x*r*j,n*r*.14f,c,a,rear);
            l.Line(at+n*r*.41f*j,at+n*r*1.13f*j,.082f,c.Lit,a,rear);
        }
        l.Spot(at,r*.21f,c.Core,a,rear);
    }

    /// <summary>斗柄七星沿星核走过的位置折转，白昼不画夜间才有的引力。</summary>
    internal static void DipperTail(InkLines l,in InkPose p,in Pigment c)
    {
        StarCore(l,p.At,p.Scale,p.Time*9,c,p.Working,p.Behind);
        if(p.Path==null)return;
        Vector2 last=p.At;
        int count=p.Night?6:3;
        for(int i=0;i<count;i++)
        {
            var at=p.Path.Behind(p.Scale*(.49f+.61f*i),out float rest);
            if(rest>.01f)break;
            var node=InkPose.Project(at);
            l.Part(at.y-p.Ground);
            l.Line(last,node,.069f,c.Lit,p.Working*.73f,p.Behind);
            Gloss(l,node,p.Scale*(.24f-i*.017f),.91f,c,p.Working,p.Behind);
            last=node;
        }
    }

    /// <summary>北辰不随牵引转动，牵索张紧时两侧的短星轨向中线合拢。</summary>
    internal static void PolarThread(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At+Vector2.up*1.33f;
        var contact=p.At+p.Section+Vector2.up*.71f;
        float a=p.Working;
        StarCore(l,at,.46f,.11f,c,a);
        for(int i=-1;i<=1;i+=2)
        {
            float stretch=p.Extrusion.y>0?1-Window(p.Phase,.27f,.72f):.81f;
            var curve=p.Y*(i*stretch*.73f);
            Strand(l,at,contact,curve,.046f,p.Time*9,.078f,c.Lit,a);
            var node=Vector2.Lerp(at,contact,1-p.Phase)+curve*Sin(PI*p.Phase);
            Glint(l,node,.29f,.46f,c,a);
        }
    }

    /// <summary>两枚荧惑各有火环，先升后坠时以地影为准。</summary>
    internal static void RedTwin(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        Trail(l,p,r*2.41f,r*.36f,c,a,.19f);
        Shade(l,new(p.At.x,p.Ground),r*.9f,a,p.At.y-p.Ground);
        Gloss(l,p.At,r*.69f,.92f,c,a,p.Behind);
        var axis=Turn(p.X,p.Seed%2==0?.38f:-.39f);
        Arc(l,p.At,axis*r*1.41f,Vector2.Perpendicular(axis)*r*.46f,p.Time*7,5.71f,.091f,c,a,p.Behind,true);
    }

    /// <summary>脚下收窄的三道星轨逐层汇向井心。</summary>
    internal static void StarSwirl(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale;
        l.Spot(p.At,r*.39f,c.Edge,p.Working*.86f,true,.91f);
        for(int i=0;i<3;i++)
        {
            float angle=p.Time*4+i*2.094f;
            var prior=p.At;
            for(int j=1;j<=11;j++)
            {
                float f=j/11f;
                var at=p.At+Ray(angle-f*3.49f)*(r*f);
                l.Line(prior,at,.091f,j<5?c.Base:c.Lit,p.Working*(1-.33f*f),true);
                if(j%4==2)Glint(l,at,.21f,angle,c,p.Working,true);
                prior=at;
            }
        }
    }

    /// <summary>向天借星，指尖的碎星留在出手处，不挪动独立落区。</summary>
    internal static void StarOmen(InkLines l,in InkPose p,in Pigment c)
    {
        var end=p.At+Vector2.up*(.61f+.91f*p.Phase)+p.X*.41f;
        for(int j=0;j<3;j++)
        {
            var from=p.At+Ray(j*2.09f)*.71f;
            Facet(l,Vector2.Lerp(from,end,p.Phase),end,Vector2.right*.084f,c,p.Working);
        }
        StarCore(l,end,.23f,p.Time,c,p.Working);
    }

    /// <summary>手腕新月随伏势压低，实际地面的月刃由原弧带负责。</summary>
    internal static void MoonTilt(InkLines l,in InkPose p,in Pigment c)
    {
        var toe=p.At+p.X*.49f;
        var at=toe+Vector2.up*(1.21f-.77f*p.Phase);
        l.Part(toe.y-p.Ground);
        Arc(l,at,Vector2.right*.48f,Vector2.up*.47f,2.31f-p.Phase,3.91f,.13f,c,p.Working,false,true);
    }

    /// <summary>双指拉开一线曦光，离手后由真实光路接管。</summary>
    internal static void MorningGate(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At+Vector2.up*.84f+p.X*.44f;
        float w=.54f*(1-p.Phase);
        for(int j=-1;j<=1;j+=2)
        {
            var edge=at+p.Y*(j*w);
            l.Line(edge-p.X*.28f,edge+p.X*.28f,.086f,c.Lit,p.Working);
            Glint(l,edge,.28f,.31f,c,p.Working);
        }
    }

    /// <summary>石英砂被高速气流卷到背风面。</summary>
    internal static void Abrasive(InkLines l,in InkPose p,in Pigment c)
    {
        for(int i=0;i<7;i++)
        {
            float t=Repeat(i*.137f+p.Time*2.71f,1);
            var root=p.At-p.X*(t*.91f)+p.Y*(.46f*Sin(i*9+p.Time*7));
            l.Line(root,root-p.X*.24f,.126f*(1-t*.73f),i%2==0?c.Lit:c.Base,p.Working);
        }
    }

    /// <summary>主雹旁边结一片有折光面的六角冰晶。</summary>
    internal static void ColdFlake(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale*.44f;
        for(int i=0;i<6;i++)
        {
            var d=Ray(p.Time*5+i*PI/3);
            Facet(l,p.At,p.At+d*r,Vector2.Perpendicular(d)*(.17f*r),c,p.Working);
        }
    }

    /// <summary>扫翳的星光是一条窄带，两端分别结成星芒。</summary>
    internal static void ColdChord(InkLines l,in InkPose p,in Pigment c)
    {
        var start=p.At+Vector2.up*.81f;
        float u=p.ActionAge<0?0:Window(p.Phase,.01f,.29f);
        var at=start+p.Section*u;
        Glint(l,start,.54f,p.Time,c,p.Working);
        l.Line(start,at,.14f,c.Mid,p.Working*.69f);
        l.Line(start,at,.071f,c.Core,p.Working);
        l.Part(at.y-start.y);
        StarCore(l,at,.31f,p.Time*8,c,p.Working);
    }

    /// <summary>太白的五个实有星位各自折光，昼夜只改变已有拦截和牵引的提示。</summary>
    internal static void Venus(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        Trail(l,p,2.96f*r,.16f,c,a);
        var d=Turn(p.X,p.ActionAge<0?1.57f:.25f);
        Facet(l,p.At-d*r,p.At+d*r,Vector2.Perpendicular(d)*(.36f*r),c,a,p.Behind);
        if(p.Night)Arc(l,p.At,Vector2.right*r,Vector2.up*r*.51f,p.Time*7,3.39f,.096f,c,a,p.Behind,true);
    }

    /// <summary>外壳斑驳的飞星。碎屑顺着实走过的高弧脱落。</summary>
    internal static void FallingEmber(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        Shade(l,new(p.At.x,p.Ground),r,a,p.At.y-p.Ground);
        Trail(l,p,3.91f*r,r*.61f,c,a,.22f);
        Gloss(l,p.At,r*.78f,.96f,c,a,p.Behind);
        for(int j=0;j<5;j++)
        {
            var d=Ray(p.Time*7+j*1.257f);
            var toe=p.At+d*r*.53f;
            Facet(l,toe-d*r*.29f,toe+d*r*.39f,Vector2.Perpendicular(d)*r*.26f,Pigment.Rock,a,p.Behind);
        }
    }

    /// <summary>步法留下依次点亮的星位，停止时不再向前补星。</summary>
    internal static void StepOnStars(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path==null){Glint(l,p.At,.56f,p.Time,c,p.Working,true);return;}
        Vector2 last=new(p.At.x,p.Ground);
        for(int j=1;j<=5;j++)
        {
            var at=(Vector2)p.Path.Behind(.76f*j,out float rest);
            if(rest>0)break;
            l.Line(last,at,.058f,c.Lit,p.Working,true);
            StarCore(l,at,.29f-.023f*j,.21f*j,c,p.Working,true);
            last=at;
        }
    }

    /// <summary>每轮星雨沿实区收束，拖尾由天到地，星影先抵达。</summary>
    internal static void StarsOnEarth(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale;
        for(int i=0;i<5;i++)
        {
            var toe=p.At+Ray(i*2.39f+p.Extrusion.x*1.61f)*(r*(.14f+.16f*i));
            float h=p.ActionAge<0?(1-p.Phase)*2.71f:2.84f*(1-Window(p.Phase,.13f*i,.43f+i*.12f));
            Shade(l,toe,.44f,p.Working,h);
            var star=toe+new Vector2(h*.31f,h);
            l.Part(toe.y-p.Ground);
            l.Line(star,star+new Vector2(h*.11f,h*.41f),.13f,c.Lit,p.Working*.74f);
            Gloss(l,star,.216f,.99f,c,p.Working);
        }
        Arc(l,p.At,Vector2.right*r,Vector2.up*r,p.Time,4.71f,.089f,c,p.Working,true,true);
    }

    /// <summary>从单星到七宿。相邻星的距离随实际离阵起伏，星位受实有星核数限制。</summary>
    internal static void SevenMansions(InkLines l,in InkPose p,in Pigment c)
    {
        var last=p.At+Vector2.up*1.39f;
        l.Part(1.34f);
        var ranks=new RankLine(p,7);
        int n=ranks.Slots;
        for(int j=0;j<n;j++)
        {
            if(!ranks.Present(j))continue;
            float u=n==1?.5f:j/(float)(n-1);
            var at=p.At+new Vector2((u-.5f)*3.1f,1.31f+.62f*Sin(u*7+p.Time)+.71f*u)*p.Scale;
            if(p.Seed==3)
            {
                // 引火的单星先高悬，再折向落点。星焰朝来路倒卷，跟着收锋。
                float end=Window(p.Phase,.07f,.69f);
                var flame=Turn(Vector2.up,.31f*Sin(p.Time*6));
                at+=Vector2.up*p.Scale*(1.26f-end*.81f);
                Blaze(l,at,flame,p.Scale*(.77f+.33f*end),p.Time,Pigment.Flame,p.Working);
                Arc(l,at,Vector2.right*p.Scale*.56f,Vector2.up*p.Scale*.47f,p.Time*2,4.83f,
                    .106f,Pigment.Bronze,p.Working,false,true);
            }
            if(j>0&&ranks.Present(j-1))l.Line(last,at,.092f,c.Lit,p.Working*.77f);
            StarCore(l,at,.29f,p.Time*.97f+j,c,p.Working);
            last=at;
        }
        if(p.Seed==4)Arc(l,p.At+Vector2.up*(1.53f*p.Scale),Vector2.right*(1.91f*p.Scale),
            Vector2.up*(1.27f*p.Scale),p.Time,5.61f,.11f,c,p.Working,false,true);
    }

    /// <summary>坠星压出的短暂火环。</summary>
    internal static void MeteorBurst(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int j=0;j<7;j++)
        {
            var d=Ray(j*.898f);
            var at=p.At+d*t;
            Facet(l,at,at+Vector2.up*(.53f*Sin(PI*t)),d*.117f,c,1-t);
        }
    }

    /// <summary>霜屑的亮面朝上。</summary>
    internal static void IceShards(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=0;j<4;j++)
        {
            var d=Ray(j*1.57f+p.Phase);
            var at=p.At+d*(.71f*p.Phase)+Vector2.up*(Sin(p.Phase*PI)*.36f);
            Facet(l,at,at+d*.32f,Vector2.Perpendicular(d)*.14f,c,1-p.Phase);
        }
    }

    /// <summary>落步有一记穿地的星芒。</summary>
    internal static void StarFoot(InkLines l,in InkPose p,in Pigment c)=>
        Glint(l,p.At,.77f*(1-p.Phase),.39f+p.Phase,c,1-p.Phase,true);
}
