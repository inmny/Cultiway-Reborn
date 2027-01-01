using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>梦帘、梦蛾与乌篷。船篷的纵深和桨叶的水花取同一拍。</summary>
internal static partial class Brushwork
{
    /// <summary>屋顶和侧舷沿船轴受光，船身随橹的吃水点起伏。</summary>
    private static void Ferry(InkLines l,Vector2 toe,Vector2 x,float r,float beat,in Pigment c,float a,bool canopy)
    {
        var d=x*r;
        var n=Vector2.Perpendicular(d);
        var foot=toe+Vector2.up*(.067f*Sin(beat)*r);
        var bow=foot+d*1.34f;
        var stern=foot-d*1.17f;
        l.Part(toe.y-l.Ground);
        l.Line(stern,bow,.73f*r,c.Edge,a,true);
        Spine(l,stern,bow,Vector2.down*.24f*r,.31f*r,c,a,false,.12f);
        l.Line(stern-n*.19f,bow-n*.23f,.11f*r,c.Lit,a);
        if(canopy)
        {
            var rise=Vector2.up*(.73f*r);
            for(int j=-1;j<=1;j++)
            {
                var peak=foot+d*(.26f*j);
                Plane(l,peak-n*.34f,peak+n*.34f,rise*.65f,c.Base,a);
                Arc(l,peak,n*.43f,rise,0,PI,.134f*r,c,a);
            }
            Plane(l,foot-d*.32f+rise,foot+d*.32f+rise,-n*.39f-rise*.23f,c.Mid,a);
        }
        var pivot=foot-d*.61f;
        var paddle=pivot+n*.74f+d*(Cos(beat)*.61f);
        l.Line(pivot,paddle,.106f*r,Pigment.Bronze.Lit,a);
        Facet(l,paddle,paddle+n*.34f,d*.12f,c,a);
        l.Spot(paddle,.29f*r,c.Core,Max(0,Sin(beat))*a,true,.41f);
    }

    /// <summary>帘骨由翅根向外展开。前翅张开后，后翅的长尾才被风拉直。</summary>
    private static void SilkFan(InkLines l,Vector2 root,Vector2 axis,Vector2 outwards,float spread,float t,
        in Pigment c,float a,bool rear)
    {
        int n=l.Detail>.39f?7:4;
        var along=axis*(.78f+.19f*Sin(t));
        var prior=root+along*.44f;
        var hem=prior;
        for(int i=1;i<=n;i++)
        {
            float u=i/(float)n;
            float bow=Sin(PI*u);
            var forward=along*(.76f-u*1.77f+.09f*Sin(t-u*4));
            var tip=root+forward+outwards*(.33f+spread*(.41f+.61f*bow));
            tip+=Vector2.up*(axis.magnitude*(.28f*Cos(t-u)+.11f*bow));
            var seam=Vector2.Lerp(root,tip,i%2==0?.61f:.73f);
            l.Face(root,prior,tip,i%2==0?c.Lit:c.Mid,a,rear);
            l.Face(hem,prior,tip,c.Base,a,rear);
            l.Face(hem,tip,seam,c.Base,a,rear);
            l.Line(prior,tip,.094f,c.Edge,a,rear);
            if(i%2==1)l.Line(root,seam,.068f,c.Core,a,rear);
            prior=tip;
            hem=seam;
        }
        var eye=root+outwards*(spread*.53f+.09f)+axis*.093f;
        Gloss(l,eye,.21f*axis.magnitude,.88f,Pigment.Bronze,a,rear);
        l.Spot(eye,.1f*axis.magnitude,c.Edge,a,rear);
        var streamer=prior-axis*1.16f+outwards*(.29f*Sin(t-.91f));
        Spine(l,prior,streamer,outwards*(.36f*Cos(t*.73f)),axis.magnitude*.107f,c,a,rear);
    }

    /// <summary>入梦是两扇玉色罗帘。绢丝从飞行物末端散下，与镜幻的紫蝶分开辨认。</summary>
    internal static void SleepMoth(InkLines l,in InkPose p,in Pigment c)
    {
        float q=p.ActionAge<0?.17f*Window(p.Phase,.22f,1):.17f+.83f*Window(p.Phase,0,.29f);
        float t=p.Time*10.3f+p.Seed*1.43f;
        var silk=new Pigment("#321d45","#7a4972","#a7dfce","#fff3c7","#fffeea","#f8c37a");
        var x=Turn(p.X,.16f*Sin(t*.67f));
        var d=x*p.Scale;
        var n=Vector2.Perpendicular(d);
        Shade(l,new(p.At.x,p.Ground),p.Scale*(.41f+q*.44f),p.Working,p.At.y-p.Ground);
        if(q<1)
            Drape(l,p.At+n*.68f,-d*.81f,-n*1.51f,.14f,p.Time,c,p.Working*(1-q),2,p.Behind);
        for(int j=-1;j<=1;j+=2)
        {
            float tilt=.34f+.62f*Abs(Sin(t+j*.17f));
            SilkFan(l,p.At,d,n*j,q*tilt,t+j*.16f,silk,p.Working,p.Behind);
            var whisker=p.At+d*.69f+n*j*.43f;
            l.Line(p.At+d*.39f,whisker,.076f,c.Fleck,p.Working,p.Behind);
        }
        l.Line(p.At-d*.64f,p.At+d*.51f,p.Scale*.22f,c.Edge,p.Working,p.Behind);
        Gloss(l,p.At+d*.41f,p.Scale*.23f,.91f,Pigment.Bronze,p.Working,p.Behind);
    }

    /// <summary>托梦的枕烟先升，落在真实受讯者的耳侧。</summary>
    internal static void PillowSmoke(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase;
        var end=p.At+p.Section*t+Vector2.up*(.86f+.94f*Sin(PI*t));
        Strand(l,p.At+Vector2.up*.91f,end,Vector2.up*.36f,.21f,p.Time*4,.16f,c.Fleck,p.Working*.56f);
        l.Part(end.y-p.Ground-.86f);
        Moth(l,end,p.X,.29f,p.Time*8,c,p.Working);
    }

    /// <summary>梦身从侧卧幻影起身，站立后撤去纸影交给实体。</summary>
    internal static void SleepingShell(InkLines l,in InkPose p,in Pigment c)
    {
        float q=p.ActionAge<0?p.Phase:1;
        var end=p.At+new Vector2(.62f*(1-q),.46f*q);
        l.Spot(end,.96f-.42f*q,c.Base,.31f*p.Working,true,.53f);
        if(p.ActionAge<0)
        {
            Robe(l,end,p.X,.27f+q,.91f-q,.33f,c,p.Working);
            Moth(l,end+Vector2.up*.87f,p.X,.36f,p.Time*11,c,p.Working);
        }
        else Drape(l,end,p.Y.normalized*.59f,Vector2.down*.47f,.16f,p.Time,c,(1-p.Phase)*.58f);
    }

    /// <summary>薄纱抬脚，纱尖从已走过的路径上卷回。</summary>
    internal static void SatinSurf(InkLines l,in InkPose p,in Pigment c)
    {
        var n=p.Y*.53f;
        Drape(l,p.At+n,-p.Y,-p.X*(.94f+.36f*Sin(p.Time*11)),.21f,p.Time,c,.71f*p.Working,3);
        Trail(l,p,4.38f,.36f,c,p.Working*.69f,.24f);
        Shade(l,new(p.At.x,p.Ground),.43f,p.Working,p.Extrusion.y);
    }

    /// <summary>一把砂从指尖散成半扇稀疏的眠尘。</summary>
    internal static void SandBreath(InkLines l,in InkPose p,in Pigment c)
    {
        float span=Acos(Clamp(p.Section.x,-1,1));
        float r=p.ActionAge<0?.49f:p.Scale*BeatShape.Wave(p.Phase,(p.Contents&4)!=0);
        int n=l.Detail>.41f?21:12;
        for(int i=0;i<n;i++)
        {
            var d=Turn(p.X,Lerp(-span,span,i/(float)(n-1)));
            var foot=p.At+d*(r+.21f*Sin(4*i+p.Time*6));
            var dust=foot+Vector2.up*(.31f+.24f*Cos(p.Time*4+i));
            l.Part(foot.y-p.Ground);
            l.Spot(dust,.123f,i%3==0?c.Core:c.Lit,p.Working);
            l.Line(dust,dust-d*.32f,.094f,c.Mid,p.Working*.46f);
        }
    }

    /// <summary>两块惊堂木击合，受益者身侧才见破梦的回光。</summary>
    internal static void Clappers(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At+Vector2.up*.68f;
        for(int j=-1;j<=1;j+=2)
        {
            float q=p.ActionAge<0?.93f-.64f*p.Phase:.1f+.64f*p.Phase;
            var d=Turn(Vector2.up,j*q);
            l.Line(at,at+d*.84f,.18f,c.Edge,p.Working);
            l.Line(at+d*.09f,at+d*.71f,.082f,c.Lit,p.Working);
        }
        if(p.ActionAge>=0)Strand(l,at,at+p.Section,Vector2.up*.17f,.09f,p.Time*9,.063f,c.Fleck,p.Working);
    }

    /// <summary>夜行百鬼的队尾沿真实路径错拍，不增加一名受击对象。</summary>
    internal static void NightTroupe(InkLines l,in InkPose p,in Pigment c)
    {
        Moth(l,p.At,p.X,p.Scale,p.Time*12,c,p.Working,p.Behind);
        if(p.Path==null)return;
        for(int i=1;i<=4;i++)
        {
            var foot=p.Path.Behind(i*p.Scale*.95f,out float rest);
            if(rest>0)break;
            l.Part(foot.y-p.Ground);
            var at=InkPose.Project(foot)+Vector2.up*(.17f*Sin(i+p.Time*8));
            Ghost(l,at,p.X,p.Scale*(.72f-i*.09f),p.Time+i,c,p.Working*(1-i*.14f),p.Behind);
        }
    }

    /// <summary>每一拍乌篷从另一岸撑来，实区外的路不铺水。</summary>
    internal static void CanopiedFerry(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        l.Spot(p.At,r,c.Base,.26f*a,true);
        var d=Turn(p.X,(p.Extrusion.x-1)*2.094f);
        var at=p.At+d*((p.Phase-.5f)*r*1.16f);
        Ferry(l,at,d,.93f,p.Time*8,c,a,true);
        for(int j=-1;j<=1;j+=2)
            Strand(l,at,at-d*1.14f+Vector2.Perpendicular(d)*(j*.54f),Vector2.up*.14f,.09f,p.Time*7,.074f,c.Lit,a,true);
    }

    /// <summary>小梦挂帘，大梦开庭，舟从两阙之间出入。</summary>
    internal static void WalledDream(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale;
        var foot=p.At+Vector2.up*1.3f;
        if(p.Seed==4)
        {
            Shrine(l,foot+Vector2.left*(1.31f*r),r*.78f,p.Time,p.Phase,c,p.Working);
            Shrine(l,foot+Vector2.right*(1.31f*r),r*.78f,-p.Time,p.Phase,c,p.Working);
        }
        if(p.Seed>2)Ferry(l,foot+Vector2.up*.36f,p.X,.84f,p.Time*7,c,p.Working,true);
        else
        {
            var top=foot+Vector2.up*r;
            if(p.Seed==1)
            {
                // 两片帘各向外揭，纸边迟一小拍。双蝶仍由两道在途法体各自携带。
                for(int i=-1;i<=1;i+=2)
                {
                    var root=top+Vector2.right*(i*.39f*r*Window(p.Phase,.01f,.44f));
                    Drape(l,root,Vector2.right*i*r*.71f,Vector2.down*r,.21f,p.Time+i,c,p.Working,1,true);
                }
                return;
            }
            var seat=foot+Vector2.up*r*.42f;
            var ranks=new RankLine(p,8);
            for(int i=0;i<ranks.Slots;i++)
            {
                if(!ranks.Present(i))continue;
                float angle=i*PI*.25f+p.Time*.74f;
                var d=Oval(angle,.71f);
                var rim=seat+d*r*1.27f;
                l.Part(.32f+d.y);
                l.Line(seat,rim,.093f,c.Lit,p.Working);
                Bell(l,rim-Vector2.up*r*.29f,.29f*r,Sin(angle*3+p.Time*5),Pigment.Bronze,p.Working);
            }
        }
    }

    /// <summary>托梦的回音。</summary>
    internal static void DreamLetter(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At+Vector2.up*(1.03f+.51f*p.Phase);
        Drape(l,at,Vector2.right*.41f,Vector2.down*.33f,.12f,p.Time,c,1-p.Phase);
    }

    /// <summary>安眠成立才合眼。</summary>
    internal static void Eyelids(InkLines l,in InkPose p,in Pigment c)=>
        Pupil(l,p.At+Vector2.up*.86f,Vector2.right,.43f,1-p.Phase,0,c,1-p.Phase);
}
