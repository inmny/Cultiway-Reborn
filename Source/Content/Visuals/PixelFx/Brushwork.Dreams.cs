using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>梦影从实有的阵势展开，离开阵位、退场和触发使用各自的时钟。</summary>
internal static partial class Brushwork
{
    /// <summary>实际结界有几向，花瓣就从那几处拢来。瓣间的空隙留给逃路。</summary>
    internal static void FiveCurtains(InkLines l,in InkPose p,in Pigment c)
    {
        var rim=new Rim(p);
        for(int j=0;j<rim.Total;j++)
        {
            var toe=rim.Foot(j);
            var outward=rim.Normal(j);
            var across=Vector2.Perpendicular(outward);
            bool live=rim.Live(j);
            if(!live&&j<rim.Landed)continue;
            float seat=Clamp(Sqrt(p.Scale)*.59f,.68f,1.49f);
            float wave=p.Time*4.21f+j*2.16f;
            float curl=live?Window(p.Extrusion.x-j-1+p.Phase,0,.87f):0;
            float a=p.Working*(live?.91f:.32f);
            rim.Track(l,j,c);
            l.Part(toe.y-p.Ground);
            var stem=Vector2.up*(seat*(.43f+.56f*curl));
            var folded=-outward*(rim.D*(.07f+.57f*curl));
            var end=toe+folded+stem+across*(seat*.19f*Sin(wave));
            var bolster=Vector2.Lerp(toe,end,.4f)+outward*(seat*.32f)+stem*.19f;
            // 当瓣片顺着视线翻起，折脊仍能露出两面的宽度。
            var span=across*(seat*(.24f+.32f*curl));
            float tilt=Abs(Vector2.Dot(across,(end-toe).normalized));
            span+=Vector2.right*(seat*.32f*tilt*Sign(across.y));
            var dip=Vector2.down*(seat*.19f);
            for(int side=-1;side<=1;side+=2)
            {
                var rimAt=bolster+span*side+dip*(.77f+.18f*Cos(wave+side));
                l.Face(toe,rimAt,bolster,side<0?c.Mid:c.Edge,a);
                l.Face(rimAt,end,bolster,side<0?c.Lit:c.Base,a);
                l.Line(toe,rimAt,.087f,c.Edge,a);
                l.Line(rimAt,end,.074f,side<0?c.Fleck:c.Lit,a);
            }
            l.Line(toe,bolster,.082f,c.Core,a);
            l.Line(bolster,end,.074f,c.Lit,a);
            if(!live)continue;
            var stalk=end+Vector2.up*(.22f*seat);
            l.Line(end,stalk,.088f,Pigment.Bronze.Lit,a);
            Pupil(l,stalk,Turn(Vector2.right,outward.x*.51f),.43f*seat,1-Window(curl,.37f,1),Sin(wave),c,a);
        }
    }

    /// <summary>水面映着倒月，踏水处由来人自己的旧脚点另行记录。</summary>
    internal static void SilverLake(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        l.Spot(p.At,r,c.Edge,.29f*a,true);
        var moon=p.At+new Vector2(r*.31f,r*.38f);
        for(int j=-4;j<=4;j++)
        {
            float h=r*.21f*Sqrt(Max(0,1-j*j*.049f));
            var end=moon+new Vector2(.084f*Sin(p.Time*11+j),j*.11f*r*.46f);
            l.Line(end-Vector2.right*h,end+Vector2.right*h,.085f,j%2==0?c.Core:c.Lit,.82f*a,true);
        }
        for(int i=0;i<3;i++)
        {
            float turn=p.Time*.81f+i*2.094f;
            Arc(l,p.At,Vector2.right*r,Vector2.up*r,turn,1.85f,.136f,c,a,true,true);
            var at=p.At+Ray(turn)*r;
            l.Part(at.y-p.Ground);
            Spine(l,at,at+Vector2.up*.78f,Vector2.right*.17f,.13f,c,a);
        }
    }

    /// <summary>镜花水月。形体由双月逐步长成曲桥，余蝶数量取实际留在阵中的成员。</summary>
    internal static void DreamPavilion(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        var at=p.At+Vector2.up*.53f;
        l.Part(1.24f);
        if(p.Seed==1)
        {
            var swing=Vector2.right*.84f*Cos(t*4);
            Spine(l,at+swing,at+Vector2.up*1.87f+swing,Vector2.right*.44f,.19f,c,a);
            return;
        }
        float span=p.Seed==2?.72f:1.36f;
        var moon=at+Vector2.up*(r*1.4f);
        Arc(l,moon,Vector2.right*(span*r),Vector2.up*(span*r),.71f,PI*1.66f,.17f,c,a,false,true);
        if(p.Seed==4)
        {
            for(int j=-1;j<=1;j+=2)
            {
                var anchor=at+Vector2.right*(j*1.26f*r);
                var top=anchor+Vector2.up*(r*1.99f);
                Spine(l,anchor,top,Vector2.right*(j*.18f),.16f*r,Pigment.Steel,a,false,.73f);
                Spine(l,top,moon+Vector2.up*r,Vector2.down*.16f,.17f,c,a);
                Spine(l,top,top+new Vector2(j*.57f,.32f),Vector2.down*.11f,.18f,c,a);
                Bell(l,top+new Vector2(j*.41f,-.32f),.29f,Sin(7*t),Pigment.Bronze,a);
            }
        }
        // 月轮转，空出的席也随它转。蝶已离枝时只留一点翼光，未发的还能看到两翼扑动。
        var wings=new RankLine(p,l.Detail<.27f?5:12);
        for(int j=0;j<wings.Slots;j++)
        {
            if(!wings.Present(j))continue;
            float u=.71f+(j+.5f)*PI*1.66f/wings.Slots+.19f*Sin(t*2+j);
            var d=Ray(u);
            var seat=moon+d*(r*span);
            float flare=wings.Open(j);
            if(wings.Waiting(j))
                Moth(l,seat+wings.Lean(j,.19f*r),Turn(d,.39f*Sin(t*6+j)),r*(.16f+.13f*flare),t+.41f*j,c,a);
            else
                Facet(l,seat,seat+d*(.49f*flare),Ray(u+1.57f)*(.137f*flare),c,a*flare);
        }
    }

    /// <summary>成功惑敌后才短暂出现互相背离的瞳影。</summary>
    internal static void BentSight(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At+Vector2.up*1.1f;
        for(int i=-1;i<=1;i+=2)
        {
            float t=p.Phase;
            var shift=Vector2.right*(i*(.19f+.43f*t));
            Pupil(l,at+shift,Turn(Vector2.right,i*t),.38f,1-t,i,c,1-t);
        }
    }

    /// <summary>错开的足迹指明实际偏移方向。</summary>
    internal static void WrongWay(InkLines l,in InkPose p,in Pigment c)
    {
        var d=Push(p);
        for(int i=0;i<3;i++)
        {
            var foot=p.At+d*(.39f*i)+Vector2.Perpendicular(d)*(i%2==0?.11f:-.11f);
            l.Line(foot,foot-d*.29f,.14f,c.Core,1-p.Phase,true);
        }
    }

    /// <summary>力竭时，原本朝上的花瓣从肩头跌落。</summary>
    internal static void DrunkPetal(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int j=-1;j<=1;j+=2)
        {
            var at=p.At+new Vector2(j*t*.74f,1.21f-t*t);
            Facet(l,at,at+Ray(t*7+j)*.41f,Ray(t*7+j+1.57f)*.14f,c,1-t);
        }
    }

    /// <summary>解开一瞬的衣影，不给已隐身的人画替身。</summary>
    internal static void EmptyRobe(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int j=1;j<4;j++)
        {
            float r=.58f*(1-t*j*.25f);
            Arc(l,p.At+Vector2.up*(.33f*j+t*.38f),Vector2.right*r,Vector2.up*(r*.41f),j*1.81f+t*4,2.84f,.12f,c,(1-t)*.57f,false,true);
        }
    }

    /// <summary>友人脚边溢出一圈烟。</summary>
    internal static void SmokeShell(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=0;j<7;j++)
        {
            float t=p.Phase;
            var off=Oval(j*.8976f)*(.31f+t*.42f);
            l.Part(off.y);
            l.Spot(p.At+off+Vector2.up*(.68f*t),.33f+t*.22f,c.Lit,(1-t)*.37f);
        }
    }

    /// <summary>只在真实封咒时断开最后一道发声的丝。</summary>
    internal static void BrokenNote(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=-1;j<=1;j+=2)
        {
            var root=p.At+new Vector2(j*.7f,.97f);
            var end=root+new Vector2(-j*.59f*(1-p.Phase),.29f*Sin(PI*p.Phase));
            Strand(l,root,end,Vector2.up*.16f,.071f,p.Time*21,.08f,c.Core,1-p.Phase);
        }
    }

    /// <summary>五感合闭留下的花心。</summary>
    internal static void ClosedBloom(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int i=0;i<5;i++)
        {
            var d=Ray(t+i*1.2566f);
            var at=p.At+Vector2.up*.76f;
            Facet(l,at+d*(.86f-.51f*t),at,Vector2.Perpendicular(d)*.19f,c,1-t);
        }
    }

    /// <summary>足印与召回各按自己的事件出现。没有牵引回执便没有返身线。</summary>
    internal static void RecallStep(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        if(p.Contents==(int)Cultiway.Core.Skills.Spells.SpellEventKind.Pulled)
        {
            var d=Push(p);
            Spine(l,p.At,p.At+d*(1.41f*t),Vector2.up*.53f,.13f,c,1-t);
        }
        else
        {
            var at=p.At;
            l.Line(at,at+p.X*.26f,.16f,c.Lit,1-t,true);
            Arc(l,at,Vector2.right*(t+.13f),Vector2.up*(t+.13f)*.47f,0,PI*2,.062f,c,1-t,true);
        }
    }
}
