using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>六脉旧谱以匣、肩、弦、尺、闸、日承接境界变化。只用到场的主形和这一次的施法时钟。</summary>
internal static partial class Brushwork
{
    /// <summary>剑匣随阵口张开，已离匣的锋不再占匣内的剑格。各支真剑仍从本阵飞出。</summary>
    internal static void AncestorScabbard(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        float draw=SmoothStep(0,1,Clamp01(p.Extrusion.y/Max(1,p.Contents)));
        float yaw=.09f*Sin(4*p.Time);
        var u=Vector2.up;
        var normal=p.X.x<0?Vector2.right:Vector2.left;
        var low=p.At+(normal*1.18f+u*.39f)*r;
        var high=low+(u*(1.77f+.21f*p.Seed)+normal*.27f)*r;
        l.Part(.79f);
        l.Picture(T.Lacquer,(low+high)/2,2.04f*r,-1.43f,yaw*.08f+a*.68f,true);
        for(int j=-1;j<=1;j+=2)
        {
            float span=(.23f+(.23f+.14f*p.Seed)*draw)*r;
            var leaf=high+normal*j*span-u*(.23f*draw*r);
            var heel=low+normal*j*.19f*r;
            Facet(l,heel,leaf,normal*(r*.147f),c,a,true);
            l.Line(heel,leaf,.071f*r,Pigment.Bronze.Lit,a,true);
            if(p.Seed>=2)
            {
                var tassel=leaf+new Vector2(j*.17f+Sin(p.Time*6+j)*.22f,-.58f)*r;
                Strand(l,leaf,tassel,normal*j*.17f,.036f,p.Time*7,.097f,"#bb4640",a,true);
                Gloss(l,tassel,r*.11f,.72f,Pigment.Bronze,a,true);
            }
            if(p.Seed==4)
            {
                var spur=leaf+(normal*j*.93f-u*.25f)*r;
                Spine(l,leaf,spur,u*.34f*r,.14f*r,c,a,true);
                Feather(l,spur,spur+normal*j*.19f-u*.54f,.14f*r,.14f,c,a,true);
            }
        }
        var ranks=new RankLine(p,14);
        int columns=Min(7,ranks.Slots);
        for(int i=0;i<ranks.Slots;i++)
        {
            // 前后两列剑孔只随各自的剑锋明灭。剑匣还在时，抽空的孔留一线铜底。
            int band=i/columns;
            var q=high+normal*(i%columns-(columns-1)*.5f)*.22f*r+u*(band*.43f*r);
            l.Part(.73f+band*.14f);
            l.Spot(q,.11f*r,Pigment.Bronze.Mid,a,true,.43f);
            if(!ranks.Waiting(i))continue;
            var spine=q+u*r*(.21f+.14f*(i%2)+.14f*ranks.Open(i));
            l.Line(q,spine,.137f*r,c.Core,a,true);
            l.Line(spine-normal*.11f*r,spine+normal*.11f*r,.083f,c.Lit,a,true);
        }
    }

    /// <summary>抱山的力从腰后透出来，连击时两侧叠岩随肩胛交替合紧。正面的拳路交给本体。</summary>
    internal static void AncestorYoke(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        float turn=Sin(PI*p.Phase*(p.Seed==2?5:p.Seed==4?3:1));
        for(int j=-1;j<=1;j+=2)
        {
            float load=j*turn;
            var root=p.At+new Vector2(j*(.47f+.13f*load),.91f-load*.25f)*r;
            var axis=new Vector2(j*.78f,.56f-load*.18f);
            for(int i=p.Seed-1;i>=0;i--)
            {
                var stone=root+(axis*i*.31f+Vector2.up*Cos(2.45f*i)*.13f)*r;
                l.Part(.79f+i*.19f);
                Crag(l,stone,r*(.46f-.041f*i),-.17f*load+i*.44f,c,a*.88f,true);
                var seam=stone+Vector2.up*r*.28f;
                l.Line(seam-axis*.11f,seam+axis*.19f,.086f*r,Pigment.Bronze.Core,a,true);
            }
            if(p.Seed>=3)
            {
                var shackle=root+axis*.53f*r;
                l.Picture(T.Lamellar,shackle,1.04f*r,.2f*j*load,a,true);
                Strand(l,root,shackle+axis*.27f,Vector2.down*.67f*r,.071f,p.Time*8,.088f,
                    Pigment.Bronze.Fleck,a,true);
            }
        }
    }

    /// <summary>长琴引下的清音。两柱随开弦而倾，徽点依次沿七条弦的不同位置承力。</summary>
    internal static void AncestorStrings(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var origin=p.At+Vector2.up*(1.43f+.47f*r);
        var along=Turn(Vector2.right,.089f*Cos(p.Time*3.1f));
        float width=r*(.71f+.39f*p.Seed);
        for(int j=-1;j<=1;j+=2)
        {
            var end=origin+along*j*width;
            l.Part(.52f);
            l.Picture(T.JadeClasp,end,.39f*r,j*.41f,a,true);
            if(p.Seed<3)continue;
            Spine(l,end,end+(Vector2.up*.88f+along*j*.21f)*r,along*(-j*.19f*r),.21f*r,c,a,true);
            if(p.Seed==4)Drape(l,end+Vector2.up*r*.77f,along*j*.27f*r,Vector2.down*1.41f*r,
                .29f,p.Time+j,c,a*.79f,2,true);
        }
        int strings=p.Seed*2-1;
        for(int k=0;k<strings;k++)
        {
            var hub=origin+Vector2.up*((k+1)*.12f*r);
            float stroke=p.ActionAge<0?0:Sin(p.Time*(10+k*2.3f)+k*1.23f);
            var lift=Vector2.up*(r*.21f*stroke);
            Strand(l,hub-along*width,hub+along*width,lift,.031f,p.Time*16+k,.052f,c.Lit,a*.74f,true);
            var fret=hub+along*((k-strings*.5f)*.177f*r)+lift*.68f;
            Gloss(l,fret,.087f*r,.87f,Pigment.Bronze,a,true);
        }
    }

    /// <summary>局外玉尺决胜负。落子的次序、缺口和伤害仍由各自真实的阵脚决定。</summary>
    internal static void AncestorRulers(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        var place=p.At+Vector2.up*r*(2.14f+.66f*(1-p.Phase));
        float shift=.21f+Sin(PI*p.Phase)*.62f;
        for(int j=-1;j<=1;j+=2)
        {
            var pin=place+Vector2.right*r*(j*shift);
            var arm=Turn(Vector2.up,(-.33f-shift*.42f)*j);
            var end=pin+arm*r*(.47f+p.Seed*.31f);
            var width=Vector2.Perpendicular(arm)*r*.12f;
            Plane(l,pin-width,end-width,width*2,j<0?"#303047":"#f6eace",a,true);
            l.Line(pin-width,end-width,.067f,c.Lit,a,true);
            for(int i=0;i<p.Seed;i++)
            {
                var notch=Vector2.Lerp(pin,end,(i+.47f)/p.Seed);
                l.Line(notch-width*.48f,notch+width*.38f,.051f,Pigment.Bronze.Lit,a,true);
            }
            if(p.Seed>=3)TendrilTie(l,pin,arm,.31f*r,p.Time,c,a);
        }
    }

    private static void TendrilTie(InkLines l,Vector2 pin,Vector2 arm,float r,float t,in Pigment c,float a)
    {
        var end=pin+Vector2.down*r*1.54f-arm*r*.58f;
        Strand(l,pin,end,new Vector2(Sin(t*6)*.19f,-.13f),.03f,t*8,.071f,c.Fleck,a,true);
        Gloss(l,end,r*.37f,.78f,c,a,true);
    }

    /// <summary>血河起汐时，河源开瓣如旧铜闸。岸线仍沿本场可达的地格流动。</summary>
    internal static void AncestorSluice(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        var up=Vector2.up;
        float heave=.41f+.39f*Sin(p.Phase*PI*3);
        var mouth=p.At+up*(1.24f+.27f*heave)*r;
        for(int j=-1;j<=1;j+=2)
        {
            var foot=p.At+Vector2.right*j*r*.89f;
            var lip=foot+new Vector2(j*.13f,1.2f+heave*.39f)*r;
            l.Part(.51f);
            Spine(l,foot,lip,new Vector2(j*.26f,0)*r,.16f*r,Pigment.Bronze,a,true);
            for(int n=0;n<p.Seed;n++)
            {
                var start=Vector2.Lerp(foot,lip,(n+.6f)/p.Seed);
                var end=mouth+new Vector2(.17f*j*n,-.21f*(p.Seed-1-n))*r;
                Strand(l,start,end,-up*r*(.16f+.07f*n),.06f,7*p.Time+n,.113f*r,c.Mid,a,true);
                Gloss(l,start,.13f*r,.71f,c,a,true);
            }
        }
        if(p.Seed>=3)l.Picture(T.RedPearl,mouth,r*(.41f+heave*.33f),p.Time*.67f,a,true);
    }

    /// <summary>吞日现蚀。明面收成一钩，钩后露出参差天光。只有吞招实拦才能交给渊口。</summary>
    internal static void AncestorEclipse(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        float tide=Window(p.Phase,0,.92f);
        var veil=p.At+Vector2.up*(.73f+1.52f*r);
        // 饕纹只是肩后的兽面。口缘的闭合仍由前方真正挡下的那一次冲击来画。
        if(p.Seed<=1)
        {
            for(int j=-1;j<=1;j+=2)
            {
                var brow=Turn(new Vector2(j,.23f),j*(.17f-.31f*tide))*r;
                var root=veil+brow*.46f;
                var high=Vector2.up*r;
                Horn(l,root,root+brow*1.51f+high*.67f,brow*.26f-high*.33f,.39f*r,Pigment.Bronze,a);
                Gloss(l,root-high*.13f,.216f*r,.67f,Pigment.Bronze,a,true);
                Spine(l,root+brow*.32f-high*.24f,root-brow*.05f-high*.97f,brow*.19f,.19f*r,Pigment.Rock,a,true);
            }
            return;
        }
        if(p.Seed==2)
        {
            // 三道曲流各回转三折，从施术者背后的两端逐渐纳入黑潭。
            for(int j=-1;j<=1;j++)
            {
                var prev=veil;
                for(int i=1;i<=16;i++)
                {
                    float u=i/16f;
                    float theta=u*6.17f+j*2.094f+p.Time*1.79f;
                    var flow=Oval(theta,.62f)*u*r*(1.67f+.56f*Sin(u*9.42f+p.Time*7)+.73f*(1-tide));
                    var q=veil+flow;
                    l.Part(.83f+flow.y);
                    l.Line(prev,q,.21f*r,c.Base,a,true);
                    l.Line(prev+Vector2.up*.081f,q+Vector2.up*.081f,.081f*r,c.Lit,a,true);
                    if(i%4==0)l.Spot(q,.107f*r,c.Core,a,true);
                    prev=q;
                }
            }
            l.Spot(veil,.61f*r,c.Edge,a,true,.63f);
            Crescent(l,veil,Vector2.right*.63f*r,Vector2.up*.31f*r,p.Time*2,4.83f,.19f*r,Pigment.Glass,a,true);
            return;
        }
        bool zenith=p.Seed>=4;
        var sun=veil+Vector2.up*(zenith?.97f:.32f)*r;
        var w=Vector2.right*r*(zenith?1.67f:1.22f);
        var h=Vector2.up*w.magnitude*.92f;
        l.Part(1.67f);
        l.Spot(sun,w.magnitude,"#ee8738",a,true,.92f);
        var dark=sun+w*((zenith?.57f:.91f)-(zenith?.57f:.71f)*tide);
        l.Spot(dark,w.magnitude*(zenith?.99f:.91f),"#120f28",a,true,.92f);
        Crescent(l,sun,w,h,1.15f+tide,3.88f-tide*1.31f,r*.16f,Pigment.Bronze,a,true);
        if(!zenith)return;
        for(int j=0;j<11;j++)
        {
            float angle=j*.5712f+p.Time*.41f;
            var dir=Oval(angle,.92f);
            var foot=sun+dir*(w.magnitude*.96f);
            var tip=foot+Turn(dir*r*(.61f+.41f*Sin(j*2.3f+p.Time*7)),-.66f);
            Spine(l,foot,tip,dir*.17f,.154f*r,j%2==0?Pigment.Bronze:c,a,true);
            if(j%2==1)l.Spot(tip,.084f*r,c.Fleck,a,true);
        }
    }
}
