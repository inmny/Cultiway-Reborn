using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>折痕、触界和实位使用各自的端点。过门和换位只有实际移动后才有交割的影子。</summary>
internal static partial class Brushwork
{
    /// <summary>一面能自折的几案。折痕以两道相反的斜面表现短边，夹角闭合时薄到只剩脊线。</summary>
    private static void Hinge(InkLines l,Vector2 at,Vector2 x,Vector2 up,float open,
        in Pigment c,float a,bool rear=false)
    {
        var z=Vector2.Perpendicular(x)*(.29f+.34f*(1-open));
        for(int j=-1;j<=1;j+=2)
        {
            var edge=at+x*j*open+z;
            Plane(l,at,edge,up,j>0?c.Mid:c.Base,a*.83f,rear);
            l.Line(at+up,edge+up,.093f,c.Lit,a,rear);
            l.Line(edge,edge+up,.107f,c.Edge,a,rear);
            l.Line(at,edge,.094f,c.Fleck,a,rear);
        }
        l.Line(at,at+up,.087f,c.Core,a,rear);
    }

    /// <summary>折空。行处折起一叠短边相接的门扇，扇页取真路径上的转角。</summary>
    internal static void PleatedSpace(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        Hinge(l,p.At-Vector2.up*r*.77f,new Vector2(r*.76f,.09f),Vector2.up*r*1.49f,
            .69f+.29f*Sin(7*p.Time),c,a,p.Behind);
        if(p.Path==null)return;
        for(int i=1;i<=4;i++)
        {
            var foot=p.Path.Behind(i*.69f*r,out float left);
            if(left>.01f)break;
            float u=.97f-.17f*i;
            l.Part(foot.y-p.Ground);
            var q=InkPose.Project(foot)-Vector2.up*r*.56f;
            Hinge(l,q,new Vector2(.61f,.21f*Sin(i))*r,Vector2.up*r*1.09f,u,c,a*u,p.Behind);
        }
    }

    /// <summary>裂隙在原地沿两条错开的深色坡壁张开，错位者确实移步后才在脚下显出重影。</summary>
    internal static void MisalignedBanks(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.ActionAge<0?.21f*p.Phase:.29f+.71f*Sin(PI*p.Phase);
        var n=Vector2.Perpendicular(p.X);
        for(int i=-1;i<=1;i+=2)
        for(int j=0;j<4;j++)
        {
            var q=p.At+p.X*((j-1.5f)*.41f*r)+n*i*r*(.13f+.37f*t+.057f*Sin(j*7));
            var axis=p.X*r*.24f;
            var step=n*i*r*.19f;
            Slab(l,q,axis,step,Vector2.up*.21f*t,c,a,true);
            l.Face(q-axis-step,q+axis-step,p.At,c.Edge,a*.84f,true);
            l.Line(q-axis-step,q+axis-step,.083f,c.Lit,a,true);
        }
    }

    /// <summary>真实易位后将原脚点和新脚点以反向折痕合起来，零位移时不拉出长线。</summary>
    internal static void SpaceSeam(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=1-t;
        var end=p.At+p.Section*(1-t);
        if(p.Section.sqrMagnitude>.03f)
            Spine(l,p.At,end,p.Y*.31f*Sin(t*PI),.11f,c,a,true);
        Hinge(l,p.At,Vector2.right*.53f,Vector2.up*(1.37f-.37f*t),1-t,c,a);
    }

    /// <summary>渡门钥印先拧开，持续的门框、门灯和过客仍由实门持有。</summary>
    internal static void GateKey(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.17f);
        float open=Window(m.Open,.24f,.92f);
        var key=Turn(p.X,m.Angle*PI);
        var bit=m.Hand+key*.71f;
        var n=Vector2.Perpendicular(key);
        l.Line(m.Hand,bit,.117f,c.Mid,m.Amplitude);
        l.Line(bit,bit+n*.27f,.117f,c.Lit,m.Amplitude);
        Arc(l,m.Hand,new(.29f,0),new(0,.24f),0,PI*2,.09f,Pigment.Bronze,m.Amplitude);
        Hinge(l,m.Hand+key*.41f-Vector2.up*.39f,Vector2.right*.47f,Vector2.up*.81f,open,c,m.Amplitude);
    }

    /// <summary>黑洞边缘从外圈向内拖走零星短棱，内圈受力与实伤仍由引力核心结算。</summary>
    internal static void Accretion(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        for(int i=0;i<8;i++)
        {
            float t=p.ActionAge<0?0:Repeat(.63f*p.Time+.391f*i,1);
            float turn=i*2.41f+t*t*4.7f;
            var d=Ray(turn);
            var q=p.At+d*r*(.97f-.77f*t);
            var end=p.At+Ray(turn+.19f)*r*(.89f-.77f*t);
            var n=Vector2.Perpendicular((end-q).normalized);
            Facet(l,q,end,n*.13f,c,a*(1-t),true);
        }
    }

    /// <summary>封界以六扇窄屏隔开阵内外。缺失的屏面与法术实际可以穿过的缺口一致。</summary>
    internal static void EmptyCorridor(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        for(int j=0;j<b.Total;j++)
        {
            var foot=b.Foot(j);
            var side=b.Bar(j);
            if(!b.Live(j))
            {
                if(b.Landed==0)l.Line(foot-side*b.T,foot+side*b.T,.083f,c.Lit,b.A,true);
                continue;
            }
            var normal=b.Normal(j);
            l.Part(foot.y-p.Ground);
            b.Edge(l,j,c.Fleck);
            var h=Vector2.up*(1.17f+.44f*b.Size+.21f*Sin(4*p.Time+j));
            Hinge(l,foot,side,h,.87f+.11f*Cos(j+p.Time*3),c,b.A*(normal.y<0?.63f:.86f));
            var top=foot+h;
            l.Line(top-side,top+side,.113f,Pigment.Bronze.Lit,b.A);
        }
    }

    /// <summary>移形换位。两名当事人的位置都来自同一条交换回执，双影只在交割后错身。</summary>
    internal static void ExchangeSteps(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge<0){GateKey(l,p,c);return;}
        float t=Window(p.Phase,.06f,.87f);
        for(int i=-1;i<=1;i+=2)
        {
            var point=p.At+p.Section*(i<0?t:1-t)+p.Y*i*.49f*Sin(PI*t);
            l.Part(point.y-p.Ground);
            var ink=i>0?c:Pigment.Bronze;
            Hinge(l,point,new(.47f,.073f*i),Vector2.up*1.41f,1-.81f*Sin(t*PI),ink,p.Working*.71f);
            l.Spot(point+Vector2.up*.96f,.21f,ink.Core,p.Working);
        }
    }

    /// <summary>虚步先折掉脚下的一页，落点只在抵达回执后翻开。</summary>
    internal static void FoldingStep(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        var u=Vector2.up*(.87f+.67f*m.Open);
        for(int j=-1;j<=1;j+=2)
        {
            var q=p.At+Vector2.right*j*(.79f-.51f*m.Open);
            Hinge(l,q,new(.43f,.21f*j),u,.99f-.69f*m.Open,c,m.Amplitude);
        }
    }

    /// <summary>虚空回廊出现的每一道层门向后退半步。施术者身前保留穿行的亮缝。</summary>
    internal static void PalaceCorridor(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var ranks=new RankLine(p,p.Seed);
        int count=ranks.Slots;
        for(int j=count-1;j>=0;j--)
        {
            if(!ranks.Present(j))continue;
            float u=1-j*.151f;
            var toe=p.At+new Vector2(j*.29f*Sign(p.X.x),j*.57f+.41f)*r;
            var side=new Vector2(r*(.94f+.17f*p.Seed)*u,.17f*Sign(p.X.y));
            Archway(l,toe,side,r*2.13f*u,a*(.49f+.49f*Cos(5*p.Time-j)),p.Time,c,a*(1-j*.141f),true);
            if(p.Seed==3&&j==0)
            {
                // 单门合八锁。锁片从两边向门缝转，不另加可通行的出口。
                float lockEdge=Window(p.Phase,.07f,.53f);
                for(int k=0;k<8;k++)
                {
                    float yaw=k*PI*.25f-.26f*lockEdge;
                    var d=Oval(yaw,.84f)*r;
                    var heart=toe+Vector2.up*r*1.13f;
                    var bolt=heart+d*(1.38f-.33f*lockEdge);
                    Facet(l,bolt,bolt-d*(.31f+.19f*lockEdge),
                        Vector2.Perpendicular(d)*.147f,Pigment.Bronze,a,true);
                }
            }
            if(j==0&&count>2)l.Picture(T.MoonEave,toe+Vector2.up*r*2.31f,3.69f*r,0,a,true);
        }
    }
}
