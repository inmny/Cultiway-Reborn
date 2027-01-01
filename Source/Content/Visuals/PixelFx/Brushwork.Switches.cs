using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class Brushwork
{
    /// <summary>引枝像一截被扯紧的老藤。木芯连接手腕与拉点，两股绿筋从后面追上来，受力后末梢才扣住。</summary>
    internal static void CrookTether(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale,span=p.Section.magnitude;
        if(span<.04f)return;
        Vector2 axis=p.Section/span;
        Vector2 across=Vector2.Perpendicular(axis);
        var skin=Pigment.Rock;
        float loose=p.Contents==0?.31f:.13f+.22f*p.Phase;
        var last=p.At;
        int n=Clamp(CeilToInt(span/.63f),3,12);
        for(int i=0;i<n;i++)
        {
            float t=(i+1f)/n;
            float twist=PI*3*t-7*p.Time;
            float side=Sin(twist)*loose*r;
            var next=p.At+p.Section*t+across*(side*Sin(PI*t));
            l.Part((t-.5f/n)*p.Extrusion.x);
            float w=(.147f-.057f*t)*r;
            WoodStem(l,last,next,w,1,twist,skin,a,false);
            var arm=across*r*(i%2==0?1:-1);
            Strand(l,last,next,arm*.147f,.017f,twist,.082f*r,i%2==0?c.Lit:c.Mid,a);
            if(i%2==0&&i+1<n)
            {
                var off=next+arm*.37f-axis*.16f;
                Spine(l,next,off,axis*.09f,.069f*r,skin,a);
                Leaf(l,off,off+arm*.29f-axis*.23f,.133f*r,twist,c,a);
            }
            last=next;
        }
        l.Part(p.Extrusion.x);
        for(int j=-1;j<=1;j+=2)
        {
            float gap=p.Contents==1?.17f:.57f;
            var heel=last-axis*r*.18f;
            var toe=last+across*(j*r*gap)+axis*(r*.17f);
            var bud=last+axis*(r*.31f)+across*(j*r*gap*.37f);
            Spine(l,heel,toe,across*(j*r*.19f),.124f*r,c,a,false,.43f);
            Spine(l,toe,bud,axis*.092f*r,.071f*r,Pigment.Bronze,a);
            Gloss(l,heel,.09f*r,.84f,c,a);
        }
    }

    /// <summary>折枝绕树根甩下。四个折点与本次扫击一致，叶、木屑只从枝尖剥落。</summary>
    internal static void ForkedLimb(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path is not {Knots:4} path)return;
        float fall=p.Contents==0?0:p.Phase;
        float a=p.Working*(1-Window(fall,.36f,1));
        float r=p.Scale;
        var wood=Pigment.Rock;
        var last=InkPose.Project(path[0]);
        float shadow=1;
        for(int j=1;j<=3;j++)
        {
            var at=InkPose.Project(path[j]);
            var branch=at-last;
            float bounce=Sin(PI*fall*1.3f)*(.18f+.076f*j)*r;
            var q=at+Vector2.up*bounce;
            var cross=Vector2.Perpendicular(branch.normalized);
            float width=(.31f-.056f*j)*r;
            l.Line(path[j-1],path[j],width*1.59f,"#302635",a*.39f*shadow,true);
            shadow*=.87f;
            l.Part((path[j-1].y+path[j].y)*.5f-p.Ground);
            WoodStem(l,last,q,width,1,j,wood,a,false);
            for(int k=0;k<3;k++)
            {
                float t=(k+.49f)/3;
                int side=(k+j)%2==1?1:-1;
                float flutter=Sin(p.Time*13+1.7f*k+j);
                var root=Vector2.Lerp(last,q,t);
                var twig=root+cross*side*(.32f+.17f*t)*r+branch*.097f;
                Spine(l,root,twig,branch*.01f,.071f*r,wood,a);
                var leaf=twig+cross*side*.37f*r+new Vector2(-.23f,.11f*flutter)*r;
                Leaf(l,twig,leaf,.111f*r,flutter,c,a);
                if(j<3||fall<=0)continue;
                var spray=leaf+branch.normalized*(fall*r*(.46f+t))+
                    Vector2.up*r*(Sin(fall*PI+t)*.37f-fall*fall*.64f);
                Leaf(l,spray,spray+Ray(k*2.7f+fall*6)*.31f*r,.091f*r,flutter,c,a);
            }
            last=q;
        }
        if(p.Contents==1)
        {
            var nick=p.At+p.Stroke;
            for(int i=0;i<6;i++)
            {
                var d=Ray(2*PI*i/6+.53f);
                var chip=nick+d*(fall*r*.81f);
                Facet(l,chip,chip+d*.23f*r,Vector2.Perpendicular(d)*.061f*r,wood,a);
            }
        }
    }

    /// <summary>磨砂是贴地拧转的砂轮，轮口缺了三处。击中后砂粒切向甩出，击空时落一小段碎屑。</summary>
    internal static void EmeryWheel(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Contents==0?0:p.Phase;
        float a=p.Working*(1-Window(t,.29f,1));
        float grind=p.Contents==1?1.38f:.67f;
        float r=Max(.18f,p.Scale)*(.83f+.17f*a);
        Vector2 at=p.At+Vector2.up*(.21f*r);
        float roll=p.Time*9.1f+p.Section.magnitude/Max(.3f,r);
        Shade(l,new Vector2(at.x,p.Ground),r,a);
        int n=l.Detail>.42f?15:9;
        for(int j=0;j<n;j++)
        {
            float angle=roll+2*PI*j/n;
            var d=Oval(angle,.66f);
            var side=Oval(angle+.5f*PI,.66f);
            var root=at+d*.41f*r;
            var tip=at+d*(j%(n/3)==0?.59f:1f)*r;
            Vector2 travel=side*(t*grind*r*(.61f+.33f*Cos(j*4)))+
                Vector2.up*r*Sin(t*PI)*.41f;
            l.Part((d*r+travel).y);
            Facet(l,root+travel,tip+travel,side*.212f*r,j%3==0?Pigment.Bronze:c,a);
            if(j%3==1)Gloss(l,tip+travel,.12f*r,.67f,Pigment.Bronze,a);
        }
        l.Part(0);
        Cap(l,at,.39f*r,.61f,.128f*r,roll,c,a);
        if(p.ActionAge<0||p.Section.sqrMagnitude<.01f)return;
        for(int j=0;j<7;j++)
        {
            float dust=Repeat(j*.287f+p.Time*3,1);
            var q=at+p.Section.normalized*(dust*Min(p.Section.magnitude,r*2.71f))+
                p.Y*(.57f*r*Sin(43*j));
            l.Spot(q,.077f*r,c.Fleck,a*(1-dust),true);
        }
    }

    /// <summary>挑焰先铺成一枚炭心。分段的赤焰从火芯两侧回卷，短梢沿触点收回，火星越过停住的火头。</summary>
    internal static void FireWhip(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path is not { Knots:7 } path)return;
        float fade=p.Contents==0?0:p.Phase;
        float r=p.Scale,a=p.Working*(1-Window(fade,.54f,1));
        var root=p.At;
        var gold=Pigment.Bronze;
        l.Spot(root,.68f*r,c.Base,a*.59f,true,.49f);
        for(int j=0;j<6;j++)
        {
            float u=j*PI/3+p.Time;
            var coal=root+Oval(u,.57f)*(.44f*r);
            Gloss(l,coal,.119f*r,.61f,j%2==0?gold:c,a,true);
        }
        if(p.ActionAge<0)return;
        for(int j=1;j<7;j++)
        {
            float t=j/6f;
            float w=r*(.26f+.14f*Sin(PI*t))*(1-.91f*fade);
            var q=InkPose.Project(path[j]);
            var last=InkPose.Project(path[j-1]);
            var d=(q-last).normalized;
            var n=Vector2.Perpendicular(d);
            if(d.sqrMagnitude<.4f)continue;
            float duck=Window(fade,.069f*(6-j),.63f+.059f*(6-j));
            q=Vector2.Lerp(q,root,duck*.62f);
            last=Vector2.Lerp(last,root,duck*.59f);
            l.Part(path[j].y-p.Ground);
            float wave=Sin(17*p.Time-5*t);
            Spine(l,last,q,n*(.08f*r*wave),w,c,a,false,.91f);
            l.Line(last,q,Max(.08f,w*.63f),gold.Core,a);
            for(int k=-1;k<=1;k+=2)
            {
                var edge=last+n*(w*k*.79f);
                var end=q+n*(w*k*(1.23f+.31f*wave))+d*(.13f*r);
                Spine(l,edge,end,n*(.119f*k*r),.121f*r,c,a);
                if((k+j)%3!=0)continue;
                float flick=Repeat(p.Time*4+t+k*.21f,1);
                var ember=end+Vector2.up*(.47f*r*flick)+n*(k*r*(flick*.19f+fade*.68f));
                l.Spot(ember,.093f*r,c.Core,a*(1-flick));
            }
        }
    }
}
