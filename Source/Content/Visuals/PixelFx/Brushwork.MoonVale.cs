using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>月下狐火从一粒幽焰变化为狐乡。面具、软尾与月缺各有自己的受力和相位。</summary>
internal static partial class Brushwork
{
    /// <summary>月牙的亮端和缺口由内外两道弧分开，残月倾转时也保留侧面的薄暗边。</summary>
    private static void Crescent(InkLines l,Vector2 at,Vector2 x,Vector2 y,float start,float span,
        float breadth,in Pigment c,float a,bool rear=false)
    {
        int n=l.Detail>.33f?14:8;
        var before=at+x*Cos(start)+y*Sin(start);
        var under=before;
        for(int j=1;j<=n;j++)
        {
            float t=j/(float)n,s=start+t*span;
            var radial=x*Cos(s)+y*Sin(s);
            var q=at+radial;
            var inner=q-radial.normalized*(Sin(t*PI)*breadth);
            l.Face(before,under,inner,c.Base,a,rear);
            l.Face(before,inner,q,c.Mid,a,rear);
            l.Line(before,q,.113f,c.Core,a,rear);
            l.Line(under,inner,.079f,c.Edge,a,rear);
            before=q;under=inner;
        }
    }

    /// <summary>耳尖、面具和九条软尾分开。尾先从背后抽出，侧尾拖后，末梢留一轮小月。</summary>
    private static void FanTails(InkLines l,Vector2 root,int count,float r,float t,float open,
        in Pigment c,float a,bool rear=false)
    {
        for(int k=0;k<count;k++)
        {
            int index=(k&1)==0?k/2:count-1-k/2;
            float u=count==1?0:2f*index/(count-1)-1;
            float f=t-.21f*Abs(u);
            float spread=.36f+.64f*Clamp01(open*1.23f-.23f*Abs(u));
            var tip=root+Turn(Vector2.up,-u*2.06f*spread+.094f*Sin(f*4.3f+u*5))*(r*(1+.071f*Cos(7*u+t*4)));
            var b=root+new Vector2(u*.49f,-.19f+.17f*Cos(t+u))*r;
            var d=Turn(Vector2.up,u*.51f-.087f*Sin(5*f))*r;
            var m=tip-d*.49f+Vector2.right*(.2f*r*Sin(3*f+u*4));
            bool back=rear||Abs(u)<.85f;
            LongBody(l,root,b,m,tip,r*(count>4?.099f:.148f),f+u,.031f*r,c,a,true,back,Coat.Winter);
            if(k%2==0&&l.Detail>.33f)
                l.Spot(tip,r*.059f,c.Core,a,back);
        }
        l.Part(0);
    }

    /// <summary>幽火有一粒浮芯和两片向后翻的焰舌，风大时反折。</summary>
    internal static void VotiveFlame(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        Trail(l,p,r*2.61f,.17f*r,c,a*.63f,.27f);
        var q=p.At;
        var up=Vector2.up*r;
        Gloss(l,q,r*.37f,.99f,c,a,p.Behind);
        for(int j=-1;j<=1;j++)
        {
            var root=q+p.Y*.19f*j;
            var tip=q+up*(1.07f+.29f*Sin(11*t+j))-.47f*p.X*r+p.Y*j*.39f;
            Spine(l,root,tip,p.Y*(j*.16f+.19f*Sin(t*17+j)),r*(j==0?.26f:.19f),c,a,p.Behind);
        }
        Crescent(l,q,Vector2.right*.63f*r,up*.49f,3.1f,3.31f,.19f*r,Pigment.Arc,a,p.Behind);
    }

    /// <summary>灼痕沿两肩飘起，来自确实挂上的火。</summary>
    internal static void ColdFlare(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int j=-1;j<=1;j++)
        {
            var at=p.At+new Vector2(.37f*j,.21f+1.46f*t);
            Blaze(l,at,Turn(Vector2.up,.33f*j),(.36f+.23f*Sin(t*PI))*(1-t),t,c,1-t*t);
        }
    }

    /// <summary>雨落后的浮光进到受疗者身上。</summary>
    internal static void FreshDew(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=0;j<5;j++)
        {
            float t=Clamp01(p.Phase*1.31f-j*.076f);
            var q=p.At+Oval(j*2.51f+3*t,.71f)*(.91f-.57f*t)+Vector2.up*t*1.23f;
            Gloss(l,q,.161f,1,c,Sin(t*PI));
        }
    }

    /// <summary>施魅时睁眼，原来寻主的视线仍负责途中被挡与控制归还。</summary>
    internal static void BorrowedGaze(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        var q=p.At+Vector2.up*1.81f;
        var x=Vector2.right*r*.84f;
        var y=Vector2.up*(.16f+.31f*a)*r;
        Crescent(l,q,x,y,0,PI,.21f,c,a);
        Crescent(l,q,x,y,PI,PI,.13f,c,a);
        var eye=q+p.X*(.26f*r);
        Gloss(l,eye,.26f*r,1,c,a);
        l.Line(eye-y*.47f,eye+y*.47f,.115f,c.Edge,a);
    }

    /// <summary>对手受惑才合眼，遮断、躲开、免疫时不闭眼。</summary>
    internal static void CloseEyes(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        var q=p.At+Vector2.up*1.63f;
        var y=Vector2.up*(.39f*(1-t));
        var x=Vector2.right*.61f;
        Crescent(l,q,x,y,0,PI,.13f,c,1-t);
        Arc(l,q,x,y,PI,PI,.11f,c,1-t,false,true);
    }

    /// <summary>落点裂开的面具让出真人尺寸的空隙，现身者为原召唤系统生成的临时友军。</summary>
    internal static void ShedMask(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,r=p.Scale,a=p.Working;
        var q=p.At+Vector2.up*(1.03f+.27f*Sin(PI*t));
        Shade(l,p.At,r,a);
        if(t<.49f)l.Picture(T.MoonMask,q,r*(.81f+.36f*t),-.11f*(1-t),a*(1-2*t));
        for(int j=-1;j<=1;j+=2)
        {
            var tip=q+new Vector2((.27f+.93f*t)*j,.69f-.37f*t)*r;
            LongBody(l,p.At,p.At+Vector2.right*j*r,tip+Vector2.right*r*j*.37f,tip,.14f*r,p.Time,.06f,c,a*(1-t),true,true);
        }
    }

    /// <summary>月遁踏过的实路上留下逐渐残缺的月牙。</summary>
    internal static void MoonPass(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        if(p.Path!=null)for(int i=4;i>=1;i--)
        {
            var foot=p.Path.Behind(i*1.01f,out float rest);
            if(rest>0)continue;
            float r=.84f-i*.093f;
            l.Part(foot.y-p.Ground);
            Crescent(l,InkPose.Project(foot),p.Y*r,p.X*r*.71f,PI*i*.41f,4.17f-.39f*i,.21f,c,a*(1-i*.16f),true);
        }
        l.Part(0);
        var q=p.At+Vector2.up*.57f;
        Crescent(l,q,Vector2.right*.87f,Vector2.up*1.13f,-1.21f+4*t,4.36f,.36f,c,a);
    }

    /// <summary>主月居中，两侧裂出的冰片沿同一锋面滑开。</summary>
    internal static void IceMoon(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        float r=p.ActionAge<0?.87f:Max(.39f,p.Scale*BeatShape.Wave(t,(p.Contents&4)!=0));
        float half=Acos(Clamp(p.Section.x,-1,1));
        var q=p.At+Vector2.up*.81f;
        Crescent(l,q,p.X*r,p.Y*r,-half*.61f,half*1.22f,.44f,c,a);
        for(int j=-1;j<=1;j+=2)
        for(int k=0;k<3;k++)
        {
            var d=Turn(p.X,j*half*(.71f+.123f*k));
            var m=q+d*r;
            var n=Turn(d,(k+1)*.17f*j);
            Facet(l,m-n*.41f,m+n*(.34f-.07f*k),Vector2.Perpendicular(n)*.143f,c,a);
        }
    }

    /// <summary>迷香随风面推进，朵朵花粉在实路上破开。</summary>
    internal static void FumeField(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        float r=p.Scale*BeatShape.Wave(t,(p.Contents&4)!=0),half=Acos(Clamp(p.Section.x,-1,1));
        var q=p.At+Vector2.up*.67f;
        if(p.ActionAge<0)Blossom(l,q+Vector2.up*.31f,.71f,p.Phase,p.Time,a);
        else
        {
            int n=l.Detail>.41f?14:8;
            for(int j=0;j<n;j++)
            {
                float s=(j+.5f)/n;
                var d=Turn(p.X,half*(s*2-1));
                var foot=p.At+d*r;
                float air=Repeat(t*2.21f+j*.37f,1);
                var puff=foot-d*(Min(1.51f,r)*air)+Vector2.up*(air*1.39f);
                float w=.57f+.31f*Sin(air*PI);
                l.Part(foot.y-p.Ground);
                l.Spot(foot,w,c.Base,a*.27f,true,.64f);
                l.Spot(puff,w,c.Lit,a*.37f*(1-air));
                var tip=puff+Turn(d,air*7)*w;
                if(j%3==0)Blossom(l,tip,.23f,air,p.Time,a*(1-air));
                else l.Spot(tip,.11f,c.Core,a*(1-air));
            }
        }
    }

    /// <summary>双尾从肩上合拢，额月与狐面一同隐去。</summary>
    internal static void VeiledMask(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.ActionAge<0?0:p.Phase,a=p.Working*(1-t*t);
        var q=p.At+Vector2.up*1.39f;
        for(int j=-1;j<=1;j+=2)
        {
            var tip=q+new Vector2(.73f*(1-t*2)*j,.61f)*r;
            LongBody(l,p.At,p.At+Vector2.right*1.81f*r*j,q+Vector2.right*j*.71f*r,tip,.23f*r,p.Time,.07f,c,a);
        }
        l.Part(0);
        l.Picture(T.MoonMask,q,1.06f*r,.061f*Sin(p.Time*7),a);
    }

    /// <summary>九尾先开中门，再从两边围住狐乡。下一拍另换一根尾尖挑起。</summary>
    internal static void MoonCourt(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Time,r=p.Scale,a=p.Working;
        Shade(l,p.At,r,a);
        var q=p.At+Vector2.up*.57f;
        FanTails(l,q,9,r,t,p.ActionAge<0?p.Phase:.91f+.09f*Sin(PI*p.Phase),c,a);
        l.Picture(T.MoonMask,q+Vector2.up*.41f,Min(1.63f,r*.53f),.091f*Sin(t*4),a);
        if(p.ActionAge>=0)
            for(int j=0;j<3;j++)
            {
                var d=Turn(p.X,t*.71f+j*2.094f);
                var u=p.At+d*r*.8f;
                l.Spot(u,.19f,c.Core,a);
                Crescent(l,u,Vector2.right*.33f,Vector2.up*.41f,t*2,4.31f,.17f,c,a);
            }
    }

    /// <summary>灯、三月、月下换影、九尾真身依阶展开。</summary>
    internal static void HeavenFox(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time;
        var q=p.At+Vector2.up*r*1.19f;
        if(p.Seed>=3)FanTails(l,q,p.Seed==4?9:3,2.41f*r,t,.71f+.29f*p.Phase,c,a,true);
        if(p.Seed==4)l.Picture(T.MoonMask,q+Vector2.up*r*.49f,1.64f*r,.091f*Sin(3*t),a);
        int n=p.Seed==1?1:3;
        for(int i=0;i<n;i++)
        {
            float s=t*1.7f+i*2.094f;
            var moon=q+Oval(s)*(n>1?1.38f*r:0);
            Crescent(l,moon,Vector2.right*.49f*r,Vector2.up*.67f*r,s,4.39f,.29f*r,c,a);
            if(n==1)Blaze(l,moon,Vector2.up,.39f*r,t,c,a);
        }
    }
}
