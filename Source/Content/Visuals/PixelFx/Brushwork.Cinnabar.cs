using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>纸面分段受风。符纸的印头、焦边与受力方向可分别使用。</summary>
internal static partial class Brushwork
{
    /// <summary>符首平挺，纸尾分段承风。焦口从尾端走向朱印。</summary>
    private static void Charm(InkLines l,Vector2 head,Vector2 along,float half,float t,float scorch,
        in Pigment c,float a,bool rear=false)
    {
        if(along.sqrMagnitude<.0001f||scorch>=.99f)return;
        var y=Vector2.Perpendicular(along.normalized)*half;
        var prev=head;var edge=y;int n=l.Detail<.46f?4:7;
        for(int j=1;j<=n;j++)
        {
            float u=Min(1-scorch,j/(float)n);
            var mid=head+along*u+y*(u*u*.61f*Sin(8*t-3*u));
            var x=y*(.84f+.16f*Cos(8*t+5*u));
            bool burning=scorch>0&&u>=1-scorch;
            string paper=burning?"#d45618":j%4==1?"#faca5d":"#ffe398";
            l.Face(prev-edge,mid-x,prev+edge,paper,a,rear);
            l.Face(mid+x,mid-x,prev+edge,paper,a,rear);
            l.Line(prev-edge,mid-x,.079f,"#8c362d",a,rear);
            l.Line(prev+edge,mid+x,.063f,"#fff8cf",a,rear);
            if(j%3!=2)l.Line(prev+y*.23f,mid-y*.35f,.091f,c.Mid,a,rear);
            if(j%2!=0)l.Line(mid-x*.49f,mid+x*.58f,.088f,c.Base,a,rear);
            if(burning)
            {
                l.Line(mid-x,mid+x,.13f,c.Core,a,rear);
                for(int k=-1;k<=1;k++)
                {
                    var q=mid+x*k*.68f;
                    Spine(l,q,q+Vector2.up*(.26f+.18f*Sin(18*t+k*4)),x*.21f,.107f,Pigment.Flame,a,rear);
                }
                break;
            }
            prev=mid;edge=x;
        }
        l.Line(head-y,head+y,.132f,c.Mid,a,rear);
        l.Spot(head+along*.19f,.49f*half,c.Mid,a,rear,.71f);
    }

    /// <summary>飞符以首印为准星，纸尾在转向后才赶上。</summary>
    internal static void TalismanLeaf(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        Trail(l,p,r*2.61f,r*.19f,c,a,.14f);
        var head=p.At+p.X*r*.61f;
        var tail=-p.X*(2.03f*r)+p.Y*(.35f*Sin(p.Time*12));
        Charm(l,head,tail,r*(.37f+.13f*Cos(p.Time*12)),p.Time,0,c,a,p.Behind);
        Glint(l,head,r*.38f,p.Time*4,c,a,p.Behind);
    }

    /// <summary>朱笔走母印。只有实付的拓印，才从印盘下揭开。</summary>
    internal static void PrintSeal(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var at=p.At+(p.ActionAge<0?Vector2.zero:p.Section)+Vector2.up*.36f;
        var x=new Vector2(.65f,.19f);
        Slab(l,at-x,x,new(-.32f,.51f),Vector2.up*.33f,c,a);
        var pad=at-x+Vector2.up*.4f;
        Inscribe(l,pad,x,Vector2.up*.48f,p.ActionAge<0?p.Phase:1,c.Core,a);
        if(t>0 && (p.Contents&(int)PracticeStep.Delivered)!=0)
        {
            float f=Window(t,.21f,.84f);
            var tip=pad+x*1.7f*f+Vector2.up*(.48f+f*1.28f);
            Charm(l,tip,Vector2.down*(.68f+.84f*f),.32f,p.Time,0,c,a);
        }
        Quill(l,pad+x*Sin(p.Time*11),new(-.56f,1),.75f,.81f,c,a*(1-t));
    }

    /// <summary>引符先悬钩，落在绷紧的真实牵线上，收钩时纸尾向外翻。</summary>
    internal static void HookedPaper(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var root=p.At+Vector2.up*1.13f;
        var q=root+p.Section;
        if(p.Section.sqrMagnitude>.0001f)
        {
            float slack=1-Window(t,.07f,.48f);
            Strand(l,root,q,Vector2.down*(slack*.91f),.061f,p.Time,.093f,c.Lit,a);
            Arc(l,q,p.Y*.62f,p.X*.58f,-.47f,2.31f+1.69f*t,.16f,c,a,false,true);
        }
        Charm(l,q+p.Y*.57f,-p.Y*1.06f+p.X*(.28f*Sin(t*7)),.267f,p.Time,0,c,a);
    }

    /// <summary>七张独立符叶托住同一挡面。冲击只荡动相邻两张的下缘。</summary>
    internal static void PaperScreen(InkLines l,in InkPose p,in Pigment c)
    {
        float a=Clamp01(p.Y.magnitude*2),r=Min(.44f,p.X.magnitude*.12f);
        var left=p.At-p.X;var right=p.At+p.X;
        Strand(l,left+p.Y,right+p.Y,Vector2.down*.14f,.037f,p.Time,.095f,c.Lit,a);
        for(int j=-3;j<=3;j++)
        {
            var z=p.X*(j*.29f);
            float dent=p.Working*Clamp01(1-(p.Section-z).magnitude/1.23f);
            var toe=p.At+z;
            var h=p.Y*(1-.12f*Cos(1.2f*j));
            l.Part(toe.y-p.Ground);
            Shade(l,toe,r,a);
            var drop=-h*.9f+Vector2.Perpendicular(p.X.normalized)*(.082f*Sin(6*p.Time+j)+dent*.81f);
            Charm(l,toe+h,drop,r,p.Time+j,.19f*dent,c,a);
        }
    }

    /// <summary>替身符由眉心贴下，纸灰两肩分开，实身交由世界单位呈现。</summary>
    internal static void ShadowTalisman(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        var head=p.At+Vector2.up*(1.99f-.56f*t);
        for(int j=-1;j<=1;j+=2)
        {
            var d=new Vector2(j*(.24f+t*.58f),.53f);
            Strand(l,p.At+d,head,d*.73f,.071f,p.Time,.139f,c.Fleck,a*(1-t));
        }
        Charm(l,head,Vector2.down*1.36f,.38f,p.Time,t,c,a);
    }

    /// <summary>符兵只按真的一枚法体持一张符。真纸当盾，朱线化戈横在纸边。</summary>
    internal static void FoldedGuard(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        var x=Vector2.right*r;
        var walk=Sin(14*t);
        var centre=p.At-Vector2.up*.21f*r;
        var top=centre+Vector2.up*r*.93f;
        Shade(l,new(p.At.x,p.Ground),r,a);
        for(int j=-1;j<=1;j+=2)
        {
            var step=centre+x*j*.38f;
            l.Line(step,step+Vector2.down*(r*.69f)+p.X*(j*walk*r*.23f),.14f,c.Edge,a,p.Behind);
        }
        Knot(l,top,r*.43f,walk,c,a,p.Behind);
        Charm(l,top,Vector2.down*(r*1.23f),r*.47f,t,0,c,a,p.Behind);
        var end=centre+p.X*1.41f*r+Vector2.up*(.26f*r);
        l.Line(centre-x*.42f,end,.114f,c.Base,a,p.Behind);
        Facet(l,end-p.X*.33f*r,end+.39f*r*p.X,p.Y*.21f,Pigment.Bronze,a,p.Behind);
    }

    /// <summary>先焚手中一纸，再沿实际扇面掀出纸灰和火舌。</summary>
    internal static void CinderCharm(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        var head=p.At+Vector2.up*1.89f;
        Charm(l,head,Vector2.down*1.35f,.37f,p.Time,Clamp01(1.56f*t),c,a);
        if(t<=0)return;
        float r=p.Scale*BeatShape.Wave(t,(p.Contents&4)!=0);
        float limit=Acos(Clamp(p.Section.x,-1,1));
        Arc(l,p.At,p.X*r,p.Y*r,-limit,limit*2,.224f,c,a,true,true);
        for(int i=-4;i<=4;i++)
        {
            var toe=p.At+Turn(p.X,limit*i*.24f)*r;
            l.Part(toe.y-p.Ground);
            var tip=toe+Vector2.up*(.57f+.34f*Sin(17*p.Time+5*i));
            Spine(l,toe,tip,p.Y*(.19f*Sin(10*t+i)),.124f,Pigment.Flame,a);
        }
    }

    /// <summary>每一拍点着下一处符尾，朱绳和焚点共用在场的宽度。</summary>
    internal static void TalismanTie(InkLines l,in InkPose p,in Pigment c)
    {
        int n=7;
        var last=p.At+Vector2.right*p.Scale*.87f+Vector2.up;
        for(int i=1;i<=n;i++)
        {
            var z=Ray(PI*2*i/n)*p.Scale*.87f;
            var head=p.At+z+Vector2.up;
            l.Part(z.y);
            Strand(l,last,head,Vector2.down*.27f,.059f,p.Time,.087f,c.Mid,p.Working);
            float f=Repeat(.21f*p.Time+.29f*i,1);
            Charm(l,head,Vector2.down*.89f,.21f,p.Time+i,.44f*Window(f,.42f,.86f),c,p.Working);
            last=head;
        }
    }

    /// <summary>万符天箓由四根朱轴撑起，敕文在天书正面落成，飞符从书页两侧掠出。</summary>
    internal static void HeavenRegister(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,u=p.ActionAge<0?p.Working:1;
        var q=p.At+Vector2.up*1.43f*r;
        l.Part(1.23f);
        if(p.Seed>=3)
        {
            var x=new Vector2(.93f,.12f)*r*u;
            Scroll(l,q,x,Vector2.up*1.76f*r,.157f,.089f,a);
            Inscribe(l,q+Vector2.up*.81f*r,x,Vector2.up*.89f*r,u,"#ac242b",a);
        }
        if(p.Seed==1)
        {
            var root=q+Vector2.up*(.99f*r)-p.X*(.37f*r);
            Charm(l,root,Turn(Vector2.down,.47f+.13f*Sin(p.Time*5))*1.54f*r,.37f*r,p.Time,0,c,a);
            return;
        }
        if(p.Seed==2)
        {
            var ranks=new RankLine(p,7);
            for(int i=0;i<ranks.Slots;i++)
            {
                if(!ranks.Present(i))continue;
                float lean=(i-3)*.31f;
                var axis=Turn(Vector2.up,lean);
                var at=q+axis*(r*(1.49f+Sin(5*p.Time-i)*.13f));
                l.Part(.37f+.29f*Cos(lean));
                Charm(l,at,-axis*r*.91f,.19f*r,p.Time+i,0,c,a);
            }
            return;
        }
        float width=(p.Seed>=4?2.11f:1.17f)*r;
        for(int j=-1;j<=1;j+=2)
        {
            var head=q+new Vector2(width*j,(.43f+u*.69f)*r);
            Charm(l,head,Vector2.down*(1.69f*r),.34f*r,p.Time+j,0,c,a);
            if(p.Seed>=4)Charm(l,head+new Vector2(j*.63f,-.53f)*r,Vector2.down*r,.22f*r,p.Time+j,0,c,a);
        }
    }

    /// <summary>沿撞点散开的碎纸先翻面，再飘落。</summary>
    internal static void PaperShreds(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int i=0;i<5;i++)
        {
            var heading=Turn(p.X,i*2.4f);
            var q=p.At+heading*((1.43f+i*.097f)*t)+Vector2.up*(3*t*(1-t));
            Facet(l,q,q+Turn(heading,7*t)*.36f,heading*(.12f*Cos(i+11*t)),c,1-t);
        }
    }
}
