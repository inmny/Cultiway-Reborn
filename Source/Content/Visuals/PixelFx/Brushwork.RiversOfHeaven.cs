using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>浮云、潮锋与长流共用实际的法体几何，水府相从水下摆尾到衔珠昂首。</summary>
internal static partial class Brushwork
{
    /// <summary>堆云取几个互遮的云头，云底压平，凸起的云嘴另有反光。</summary>
    private static void Vapour(InkLines l,Vector2 at,float span,float fall,float time,in Pigment c,float a,bool rear=false)
    {
        for(int i=-2;i<=2;i++)
        {
            float w=span*(.41f-.058f*Abs(i));
            var q=at+new Vector2(i*.32f*span,fall*(.41f*Cos(1.57f*i)+.13f*Sin(5*time+i)-.19f*i*i));
            l.Spot(q-Vector2.up*fall*.29f,w*1.04f,c.Edge,a*.41f,rear,.67f);
            l.Spot(q,w*.99f,c.Mid,a*.88f,rear,.69f);
            l.Spot(q+Vector2.up*fall*.23f,w*.83f,c.Lit,a*.87f,rear,.61f);
            if(l.Detail>.32f)
                l.Line(q+new Vector2(-w*.57f,fall*.36f),q+new Vector2(w*.31f,fall*.63f),.097f,c.Core,a,rear);
        }
    }

    /// <summary>水脉分成明暗两缕，前端贴合落点，水面碎光顺流移动。</summary>
    private static void Torrent(InkLines l,Vector2 from,Vector2 to,Vector2 bend,float width,
        float time,in Pigment c,float a,bool rear=false)
    {
        var d=to-from;
        if(d.sqrMagnitude<.005f)return;
        var prev=from;
        int n=Clamp(CeilToInt(d.magnitude*(l.Detail>.3f?3.41f:1.84f)),4,18);
        for(int j=1;j<=n;j++)
        {
            float t=j/(float)n;
            var along=d+bend*(4-8*t);
            var outwards=Vector2.Perpendicular(along.normalized);
            var offset=outwards*width;
            float pulse=Sin(t*22-time*19);
            var q=from+t*d+bend*(4*t*(1-t))+offset*(pulse*t*(1-t));
            float w=width*(.83f+.13f*pulse+.24f*t);
            var rim=offset*(.21f+.13f*pulse)+Vector2.up*.061f;
            l.Line(prev,q,w*1.29f,c.Base,a*.86f,rear);
            l.Line(prev+Vector2.up*.047f,q+Vector2.up*.047f,w,c.Mid,a,rear);
            l.Line(prev+rim,q+rim,w*.37f,c.Lit,a,rear);
            if(pulse>.24f)l.Line(prev+rim,q+rim,w*.12f,c.Core,a,rear);
            if(j%4==0)
                l.Spot(q+offset*(.73f+.11f*Sin(j+11*time)),width*.16f,c.Fleck,a,rear);
            prev=q;
        }
    }

    /// <summary>龙衔珠时两条长须迎水翻动，角冠保持俯视的透视关系。</summary>
    private static void RiverHead(InkLines l,Vector2 q,float r,float turn,float time,float jaw,in Pigment c,float a)
    {
        l.Picture(T.DragonMask,q,r*1.59f,turn,a);
        for(int j=-1;j<=1;j+=2)
        {
            var point=q+Turn(new Vector2(.17f*j,-.43f)*r,turn);
            var tip=q+Turn(new Vector2(1.26f*j,-.56f+.37f*Sin(4.1f*time+j))*r,turn);
            var mid=Vector2.Lerp(point,tip,.57f)-Vector2.up*(.29f+.08f*jaw)*r;
            l.Line(point,mid,.089f*r,c.Lit,a);
            l.Line(mid,tip,.073f*r,c.Core,a);
            l.Line(tip,tip+Vector2.up*r*.23f,.071f*r,c.Core,a);
        }
        if(jaw>.13f)Gloss(l,q-Vector2.up*r*(.56f+.16f*jaw),.23f*r*jaw,1,c,a);
    }

    /// <summary>龙吻含水，喉部先鼓，吐出的水柱沿实际水路击退。空挥时只余口边水珠。</summary>
    internal static void RiverSpout(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working,r=(p.Contents&1)!=0?1.31f:.87f;
        var jaw=p.At+Vector2.up*(1.21f*r+.51f)+p.X*.29f;
        RiverHead(l,jaw,r,.22f*p.X.x,p.Time,1-.19f*t,c,a);
        if(p.Section.sqrMagnitude<.001f)return;
        var target=p.At+p.Section+Vector2.up*.67f;
        var lip=jaw-Vector2.up*.51f*r;
        Torrent(l,lip,target,Vector2.up*(.19f+.53f*Sin(t*PI)),r*.57f,p.Time,c,a);
        if(l.Detail>.31f)
            for(int j=0;j<5;j++)
            {
                float s=Repeat(t*4.69f+j*.21f,1);
                var end=target+p.Y*(Sin(j*2.81f)*.76f)+p.X*.41f-Vector2.up*.59f;
                Drop(l,target,end,Vector2.up*.91f,s,.123f,c,a*(1-s));
            }
    }

    /// <summary>错开的两支风眼从中线往外扯，回势时自两边压回。没有反向判定时没有回程。</summary>
    internal static void ShearingWind(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,r=p.Scale*BeatShape.Wave(t,(p.Contents&4)!=0),a=p.Working;
        float half=Acos(Clamp(p.Section.x,-1,1));
        for(int j=-1;j<=1;j+=2)
        {
            float z=(j>0?.43f:.91f)+.13f*Cos(t*7+j);
            var q=p.At+Turn(p.X,j*half*.48f)*r;
            Shade(l,q,.97f,a);
            for(int h=0;h<3;h++)
            {
                float x=(.42f+h*.29f)*(.73f+Min(r,2)*.18f);
                var toe=q+Vector2.up*(.16f+h*z)+p.Y*(.13f*j*h);
                Arc(l,toe,p.X*x,p.Y*x,.1f+j*(13*t-h),4.81f*j,.12f,c,a*(1-.16f*h),false,true,.19f);
                if(h==1)l.Line(toe,toe-p.X*Min(1.71f,r),.073f,c.Lit,a*.67f);
            }
            if(r>.51f)Arc(l,p.At+Vector2.up*z,p.X*r,p.Y*r,0,j*half,.19f,c,a*.73f,false,true);
        }
    }

    /// <summary>掌上雨眼开合，地面的疗愈雨仍由原本的云层和实收治疗驱动。</summary>
    internal static void CloudWell(InkLines l,in InkPose p,in Pigment c)
    {
        float r=.67f*p.Scale;
        var q=p.At+Vector2.up*(1.73f+.21f*Sin(p.Time*6));
        Vapour(l,q,r,.37f,p.Time,c,p.Working,true);
        for(int i=-1;i<=1;i++)
            Drop(l,q+Vector2.right*.31f*i,q+new Vector2(i*.81f,-1.39f),p.X*.19f,
                Repeat(i*.27f+p.Time*2.3f,1),.1f,c,p.Working);
    }

    /// <summary>龙吟先抬头，声墙有一排透明鳞瓣。逆卷的水雾只在声墙下方留下半弧。</summary>
    internal static void DragonChant(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,r=p.Scale*BeatShape.Wave(t,(p.Contents&4)!=0),a=p.Working;
        float half=Acos(Clamp(p.Section.x,-1,1)),size=(p.Contents&1)!=0?1.47f:1;
        var q=p.At+Vector2.up*(1.93f+.43f*Sin(PI*t));
        RiverHead(l,q,size,.21f*p.X.x,p.Time,Sin(PI*t),c,a);
        if(r<.34f)return;
        Arc(l,p.At,p.X*r,p.Y*r,-half,half*2,.31f,c,a*.53f,true,true);
        int n=l.Detail>.35f?13:7;
        for(int j=0;j<n;j++)
        {
            float u=(j+.5f)/n;
            var d=Turn(p.X,(u*2-1)*half);
            var side=Vector2.Perpendicular(d);
            var toe=p.At+d*r;
            float h=size*(.37f+Sin(u*PI)*(.82f+.34f*Sin(j*3+8*t)));
            var top=toe+Vector2.up*h;
            l.Part(toe.y-p.Ground);
            Facet(l,toe-d*.37f,top,side*(half*r/n*.89f)+d*.13f,c,a*.64f);
            l.Spot(top,.113f,c.Core,a);
        }
    }

    /// <summary>云履垫在真脚下，散云留在跳过的实路上。</summary>
    internal static void RidingCloud(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working;
        if(p.Path!=null)
            for(int j=4;j>=1;j--)
            {
                var foot=p.Path.Behind(j*.93f,out float rest);
                if(rest>0)continue;
                l.Part(foot.y-p.Ground);
                Vapour(l,InkPose.Project(foot),1.04f-j*.11f,.38f,p.Time-.1f*j,c,a*(1-.21f*j),true);
            }
        l.Part(0);
        Vapour(l,p.At-.19f*p.X,1.29f,.61f,p.Time,c,a);
    }

    /// <summary>海珠把飞行的弯路收成一道窄潮，珠壳里的水线随速度起落。</summary>
    internal static void FoamPearl(InkLines l,in InkPose p,in Pigment c)
    {
        float r=.69f*p.Scale,a=p.Working;
        Trail(l,p,3.63f,.23f*r,c,a,.21f);
        Gloss(l,p.At,r,.96f,c,a,p.Behind);
        float w=p.Time*7;
        Arc(l,p.At,Vector2.right*1.31f*r,new Vector2(.23f,.49f)*r,w,4.53f,.13f,c,a,false,true,.31f);
        var tip=p.At+new Vector2(1.31f*Cos(w),.49f*Sin(w))*r;
        l.Spot(tip,.14f*r,c.Core,a,p.Behind);
        Glint(l,p.At+new Vector2(-.31f,.34f)*r,.39f*r,w*.17f,c,a,p.Behind);
    }

    /// <summary>立起一道反潮，五条支脉在掌心汇合。</summary>
    internal static void WaterHarvest(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,r=p.Scale*(1-BeatShape.Wave(t,(p.Contents&4)!=0)),a=p.Working;
        float half=Acos(Clamp(p.Section.x,-1,1));
        var q=p.At+Vector2.up*.91f;
        Gloss(l,q,.16f+.37f*(1-r/p.Scale),.91f,c,a);
        if(p.ActionAge<0)return;
        for(int j=-2;j<=2;j++)
        {
            var d=Turn(p.X,j*half*.42f);
            var toe=p.At+d*r;
            var up=Vector2.up*(.36f+.23f*Cos(j+p.Time*7));
            var tail=toe+d*Min(2.07f,p.Scale-r);
            Torrent(l,tail,toe+up,-p.Y*.29f*j+Vector2.up*.37f,.31f,p.Time,c,a);
            l.Spot(toe,.46f,c.Base,a*.47f,true,.41f);
        }
        if(r>.37f)Arc(l,p.At,p.X*r,p.Y*r,-half,2*half,.17f,c,a,true,true);
    }

    /// <summary>水府相的颈背在两处破水，前后两段错相浮沉，水下部分降低亮度。</summary>
    private static void Surfacing(InkLines l,Vector2 root,float r,float t,float strength,in Pigment c,float a,bool distant)
    {
        float u=Sin(t*3.3f);
        var head=root+new Vector2(.41f*Sin(t*2.3f),1.12f+.31f*u)*r;
        var middle=root+new Vector2(-1.16f,.31f-.31f*u)*r;
        var tail=root+new Vector2(1.19f+.37f*Cos(t*2.61f),-.69f+.19f*Sin(t*2.91f))*r;
        for(int j=-1;j<=1;j++)
        {
            var d=Turn(Vector2.right,.33f*j+.23f*Sin(t*3-.61f));
            Feather(l,tail-d*.11f*r,tail+d*(.49f*r-.043f*Abs(j)),.11f*r,j*.33f,c,a,distant);
        }
        LongBody(l,middle,middle+Vector2.up*1.29f*r,head+Vector2.right*.71f*r,head,.31f*r,t,.19f*r,c,a,false,true,Coat.Scute);
        LongBody(l,middle,middle+Vector2.down*.93f*r,tail+Vector2.up*.67f*r,tail,.24f*r,t-1,.11f*r,c,a*.71f,false,distant,Coat.Scute);
        for(int j=-1;j<=1;j+=2)
        {
            var q=j>0?tail:middle;
            Arc(l,q,Vector2.right*.67f*r,Vector2.up*.28f*r,.17f+j*t,4.91f,.11f,c,a*.76f,true,true);
        }
        l.Part(0);
        RiverHead(l,head,r,.11f*Sin(t*2),t,strength,c,a);
    }

    /// <summary>潮头先裂，翻身时水柱随真实逐拍覆盖范围扩大。</summary>
    internal static void TideDragon(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time;
        Shade(l,p.At,r,a);
        for(int j=0;j<3;j++)
            Arc(l,p.At,p.X*r,p.Y,2.094f*j+t*3,1.97f,.26f,c,a*.63f,true,true);
        Surfacing(l,p.At,Min(1.83f,r*.67f),t,.71f+.29f*Sin(PI*p.Phase),c,a,false);
    }

    /// <summary>吐水只见龙须与珠，巡游初见颈背。高阶水府有云座与两股悬瀑。</summary>
    internal static void SeaLord(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        var q=p.At+Vector2.up*1.14f*r;
        if(p.Seed==1){RiverHead(l,q,.77f*r,.17f*p.X.x,t,.81f,c,a);return;}
        if(p.Seed>=3)Vapour(l,q+Vector2.up*1.31f*r,2.23f*r,.86f*r,t,c,a*.69f,true);
        if(p.Seed>=4)
            for(int j=-1;j<=1;j+=2)
            {
                var edge=q+new Vector2(j*1.64f,1.43f)*r;
                Torrent(l,edge,p.At+Vector2.right*(j*2.12f*r),new Vector2(j*.19f,.31f)*r,.39f*r,t,c,a*.77f,true);
            }
        Surfacing(l,q,r*(.61f+.19f*p.Seed),t,1,c,a,true);
    }
}
