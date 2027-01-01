using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>朱线、命钱和结。追因逆读，转嫁与还果顺行。</summary>
internal static partial class Brushwork
{
    /// <summary>红绳的左右耳从不同方向回扣，结芯保留空隙。</summary>
    private static void Knot(InkLines l,Vector2 at,float r,float cinch,in Pigment c,float a,bool rear=false)
    {
        float h=r*(.44f-.11f*cinch);
        for(int j=-1;j<=1;j+=2)
        {
            var end=at+Vector2.right*(j*r*(.53f-.18f*cinch));
            Arc(l,end,Vector2.right*(r*.48f),Vector2.up*h,1.57f,5.9f,.11f,c,a,rear);
            var tip=end+new Vector2(j*r*.22f,-r*(.59f+cinch*.42f));
            Spine(l,at,tip,Vector2.right*(j*.13f),r*.091f,c,a,rear);
        }
        Gloss(l,at,r*.23f,1,Pigment.Bronze,a,rear);
    }

    /// <summary>寻因从敌方回读。绳端由实际通路提供，线上的白芒逆向走。</summary>
    internal static void OldKnot(InkLines l,in InkPose p,in Pigment c)
    {
        var from=p.At+Vector2.up*.69f;
        var to=from+p.Section;
        float q=p.ActionAge<0?0:Window(p.Phase,.26f,.84f);
        var bow=Vector2.down*Lerp(.54f,.03f,q);
        Strand(l,from,to,bow,.063f,p.Time*17,.134f,c.Mid,p.Working);
        var at=Vector2.Lerp(to,from,q)+bow*Sin(q*PI);
        l.Part(at.y-from.y);
        Glint(l,at,.27f,.71f,c,p.Working);
        Knot(l,at,.48f,q,c,p.Working);
        if((p.Contents&1)!=0)
            for(int j=-1;j<=1;j+=2)
                Strand(l,from,to,p.Y*(j*(1.21f-q*.93f)),.14f,p.Time*9,.094f,c.Lit,p.Working);
    }

    /// <summary>还果是一枚带倒钩的因钉，来路的绳套被拖在尾端。</summary>
    internal static void ReturnSpike(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At+p.X*(p.Scale*.76f);
        Facet(l,p.At-p.X*p.Scale,at,p.Y*.36f,Pigment.Steel,p.Working,p.Behind,.28f);
        for(int j=-1;j<=1;j+=2)
            Spine(l,at,at-p.X*(p.Scale*.69f)+p.Y*(j*.36f),p.Y*(j*.16f),p.Scale*.16f,c,p.Working,p.Behind);
        Trail(l,p,p.Scale*2.34f,.098f,c,p.Working,.39f);
    }

    /// <summary>两道交叉债丝将两端连起；实付才会有承接的命钱。</summary>
    internal static void TwoDebtors(InkLines l,in InkPose p,in Pigment c)
    {
        var head=p.At+Vector2.up*.78f;
        var tail=head+p.Section;
        for(int j=-1;j<=1;j+=2)
        {
            var middle=(head+tail)*.5f;
            var rise=Vector2.up*(j*(.37f+.21f*Sin(7*p.Time)));
            Strand(l,head,middle,rise,.052f,p.Time*9,.096f,c.Lit,p.Working);
            Strand(l,middle,tail,-rise,.052f,p.Time*9,.096f,c.Base,p.Working);
        }
        Knot(l,head,.36f,p.Phase,c,p.Working);
        if(p.Section.sqrMagnitude>.11f)Knot(l,tail,.49f,1-p.Phase,c,p.Working);
    }

    /// <summary>解缘的两片剪刃架在师承红结上。</summary>
    internal static void KinShears(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At+Vector2.up*.77f+p.X*.44f;
        float open=p.ActionAge<0?1-.86f*p.Phase:p.Phase;
        if(p.ActionAge<0)Knot(l,at,.61f,p.Phase,c,p.Working);
        for(int i=-1;i<=1;i+=2)
        {
            var axis=Turn(Vector2.up,open*i*.89f);
            var n=Vector2.Perpendicular(axis);
            Facet(l,at,at+axis*.71f,n*.079f,Pigment.Steel,p.Working);
            Arc(l,at-axis*.26f,Vector2.right*.136f,Vector2.up*.19f,0,6.12f,.064f,c,p.Working);
        }
    }

    /// <summary>定因钉有平钉帽与双缨，沿穿过的来向起伏。</summary>
    internal static void CopperNail(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At-p.X*p.Scale;
        Spine(l,at,p.At+p.X*p.Scale*1.38f,Vector2.zero,.157f,Pigment.Bronze,p.Working,p.Behind);
        l.Line(at-p.Y*.51f,at+p.Y*.51f,.148f,c.Edge,p.Working,p.Behind);
        for(int j=-1;j<=1;j+=2)
            Strand(l,at,at-p.X*p.Scale*1.27f+p.Y*j*.38f,p.Y*.27f,.14f,p.Time*19+j,.081f,c.Mid,p.Working,p.Behind);
    }

    /// <summary>三结护镜。铜背翻到水银面，离体才散出系绳。</summary>
    internal static void MirrorCord(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale*.68f,a=p.Working;
        float flat=.18f+.77f*Abs(Cos(p.Time*6+p.Seed));
        l.Spot(p.At,r,Pigment.Bronze.Mid,a,p.Behind,flat);
        Gloss(l,p.At,.84f*r,flat,Pigment.Glass,a,p.Behind);
        Knot(l,p.At-Vector2.up*r*.71f,r*.57f,flat,c,a,p.Behind);
        if(p.ActionAge>=0)Strand(l,p.At,p.At-p.X*r*1.94f,p.Y*.34f,.11f,p.Time*9,.078f,c.Lit,a,p.Behind);
    }

    /// <summary>朱丝桥沿脚下的实路后退，最后一股在落步处绷紧。</summary>
    internal static void SilkBridge(InkLines l,in InkPose p,in Pigment c)
    {
        Trail(l,p,5.27f,.21f,c,p.Working,.16f);
        var step=p.At+p.X*.29f;
        for(int i=-1;i<=1;i+=2)
            Strand(l,step+p.Y*.24f*i,step-p.X*.92f+p.Y*.39f*i,Vector2.down*.19f,.051f,p.Time*8,.074f,c.Core,p.Working);
        Knot(l,step,.33f,p.Phase,c,p.Working);
    }

    /// <summary>红绳只连已落下的结。最后一个结落定才封闭第六面。</summary>
    internal static void KnotField(InkLines l,in InkPose p,in Pigment c)
    {
        int count=Min(6,RoundToInt(p.Extrusion.x));
        for(int j=0;j<6;j++)
        {
            var at=new Rim(p).Foot(j);
            Shade(l,at,.41f,p.Working);
            if(j>=count)continue;
            l.Part(at.y-p.Ground);
            var knot=at+Vector2.up*.46f;
            Knot(l,knot,.48f,p.Phase,c,p.Working);
            if(j==0&&count<6)continue;
            var from=new Rim(p).Foot((j+5)%6)+Vector2.up*.46f;
            Strand(l,from,knot,Vector2.down*(.31f*(1-p.Phase)),.052f,p.Time*9,.12f,c.Mid,p.Working);
            l.Line(knot,p.At,.077f,c.Lit,p.Working*.71f,true);
        }
    }

    /// <summary>从手中红线到背后的因果纺车，转轮将已经发出的实线收回。</summary>
    internal static void SpinningWheel(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var hub=p.At+Vector2.up*(1.42f*r);
        l.Part(.92f);
        if(p.Seed==1){Knot(l,hub,r*.63f,p.Phase,c,a);return;}
        if(p.Seed==2)
        {
            // 三债同心又各牵一线。线先弯后绷，钱沿外缘稍迟一拍侧转。
            var at=hub+Vector2.up*(.19f*r);
            for(int j=0;j<3;j++)
            {
                float q=Window(a,.17f*j,.47f+.17f*j);
                float swing=Sin(p.Time*5-j*1.72f);
                var d=Oval(PI*.5f+j*PI*2/3+.19f*swing,.83f);
                var coin=at+d*(r*(.31f+q*(.71f+.17f*swing)));
                l.Part(.91f+coin.y-at.y);
                Strand(l,at,coin,Vector2.down*(r*(.13f-.11f*swing)),.04f,p.Time*6,.111f,c.Lit,q*a);
                Cash(l,coin,r*.39f,p.Time*2.59f+j*1.41f,Pigment.Bronze,q*a);
            }
            l.Part(.41f);
            Knot(l,at,r*.31f,p.Phase,c,a);
            return;
        }
        float angle=p.Time*3;
        Arc(l,hub,Vector2.right*r,Vector2.up*r,angle,PI*2,.13f,Pigment.Bronze,a);
        for(int j=0;j<6;j++){
            var edge=hub+Ray(angle+j*PI/3)*r;
            var next=hub+Ray(angle+(j+2)*PI/3)*r;
            l.Line(hub,edge,.082f,Pigment.Bronze.Mid,a);
            if(p.Seed==4)Strand(l,edge,next,Vector2.down*.13f,.024f,p.Time,.079f,c.Lit,a);
            Gloss(l,edge,r*.137f,.86f,c,a);
        }
        Knot(l,hub,r*.37f,p.Phase,c,a);
    }
}
