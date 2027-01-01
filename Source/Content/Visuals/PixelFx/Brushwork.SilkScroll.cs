using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>绢面沿画轴展开，山形按真实纵深叠放。通路、画境与地貌只读已经落定的两端。</summary>
internal static partial class Brushwork
{
    /// <summary>卷轴从两端松开，轴头沿实宽移动，卷面保留上沿和绢底。</summary>
    private static void Scroll(InkLines l,Vector2 foot,Vector2 x,Vector2 h,float width,float curl,float a,bool back=false)
    {
        var side=Vector2.Perpendicular(x).normalized;
        var left=foot-x;var prev=left;
        for(int i=1;i<=6;i++)
        {
            float u=i/6f;
            var q=Vector2.Lerp(left,foot+x,u)+side*(curl*Sin(u*PI*2));
            Plane(l,prev,q,h,i%2==0?"#f0dfa9":"#dec28a",a*.76f,back);
            l.Line(prev,q,width*.41f,"#65423a",a,back);
            l.Line(prev+h,q+h,width*.44f,"#bd8c55",a,back);
            prev=q;
        }
        for(int j=-1;j<=1;j+=2)
        {
            var toe=foot+x*j;
            l.Line(toe,toe+h,width*1.71f,"#291d32",a,back);
            l.Line(toe,toe+h,width*1.27f,"#8b4836",a,back);
            l.Line(toe,toe+h,width*.47f,"#e39143",a,back);
            Gloss(l,toe+h,width,.67f,Pigment.Bronze,a,back);
        }
    }

    /// <summary>矿青山肌以削壁、山肩和卧松组成，低处一带云脚从山石后绕过。</summary>
    private static void PaintedHill(InkLines l,Vector2 at,float r,float t,float a,int seed,bool rear=false)
    {
        float sway=Sin(t*2+seed);
        if(r<.03f)return;
        var ridge=(seed&3) switch { 0=>T.InkBluff,1=>T.PineGate,2=>T.GreenMesa,_=>T.RainPeak };
        float unit=1.27f*r;
        l.Picture(ridge,at+Vector2.up*(.36f*unit*ridge.Height/ridge.Width),unit,0,a,rear);
        if((seed&1)==1)
        {
            var fall=at+Vector2.right*(.043f*r);
            l.Line(fall+Vector2.up*(.48f*r),fall-Vector2.up*.08f,.093f,"#aeebe3",a*.83f,rear);
            l.Spot(fall+Vector2.up*(.41f*r*(1-Repeat(t*1.63f,1))),.091f,"#ffffff",a,rear);
        }
        else l.Picture(T.Crag,at+new Vector2(.47f,.12f)*r,.49f*r,.11f,a,rear);
        var root=at+new Vector2(-.36f,.64f)*r;
        l.Line(root,root+new Vector2(-.27f,.25f)*r,.094f,"#252436",a,rear);
        var bough=root+new Vector2(-.23f,.28f)*r;
        l.Spot(bough,.36f*r,"#163f45",a,rear,.37f);
        l.Spot(bough+Vector2.up*.069f*r,.26f*r,"#669d64",a,rear,.36f);
        var cloud=at+new Vector2(sway*.31f,.16f)*r;
        Strand(l,cloud-Vector2.right*r,cloud+Vector2.right*r,Vector2.up*.11f*r,.043f,t,.091f,"#d7e9cf",a,rear);
    }

    /// <summary>先行的水墨拉开，山肩横掠，洇开的青墨落在身后。</summary>
    internal static void RoamingCliff(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        Trail(l,p,2.93f*r,.46f*r,c,a,.13f);
        Vector2 foot=new(p.At.x,p.Ground);
        Shade(l,foot,r,a,Max(0,p.At.y-p.Ground));
        PaintedHill(l,p.At-Vector2.up*.27f*r,1.43f*r,p.Time,a,p.Seed,p.Behind);
        for(int j=0;j<3;j++)
        {
            var q=p.At-p.X*(.41f+j*.32f)*r;
            l.Spot(q+p.Y*(.26f*Sin(j*4+8*p.Time)),(.25f-j*.061f)*r,c.Base,a*.83f,p.Behind,.53f);
        }
    }

    /// <summary>山屏的折面沿实体法线分开，受撞的那一扇向后弯，不破坏相邻屏扇。</summary>
    internal static void MountainScreen(InkLines l,in InkPose p,in Pigment c)
    {
        var y=p.Y;float high=y.magnitude;
        if(high<.051f)return;
        float a=Clamp01(high*1.5f);
        var h=p.X/5;var n=Vector2.Perpendicular(p.X.normalized);
        for(int i=-2;i<=2;i++)
        {
            var foot=p.At+h*(i*2);
            float pressed=p.Working*Clamp01(1-Abs(Vector2.Dot(foot-p.At-p.Section,p.X.normalized))/Max(.1f,2*h.magnitude));
            var span=h+n*(.14f*(i%2==0?-1:1));
            var height=y*(1-.16f*pressed)+n*(.31f*pressed);
            l.Part(foot.y-p.Ground);
            Scroll(l,foot,span,height,.117f,.017f,a);
            float r=Min(h.magnitude*(1.29f+.29f*Cos(i*4)),high*(.52f+.16f*Sin(5*i)));
            PaintedHill(l,foot+height*.27f,r,p.Time,a,i);
            if(pressed>.1f)Fracture(l,foot+height*.53f,r,1-pressed,c,a*pressed);
        }
    }

    /// <summary>墨虎成形前先有肩脊、甩尾和掌印。成形后行走与受击归交给活物。</summary>
    internal static void MottledHide(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working*(1-Window(t,.08f,.78f));
        float r=Clamp(p.Scale,.73f,1.39f);
        var q=p.At+Vector2.up*.43f*r;
        var axis=Vector2.right*(p.X.x<0?-r:r);
        for(int j=0;j<4;j++)
        {
            var pad=p.At+axis*(j/2-.51f)+Vector2.up*((j%2-.5f)*.49f);
            l.Spot(pad,.164f*r,c.Edge,a,true,.54f);
            for(int k=-1;k<=1;k++)l.Spot(pad+axis*.16f+Vector2.up*.093f*k,.064f,c.Base,a,true);
        }
        Spine(l,q-axis*.49f,q-axis*(1.32f-.46f*t)+Vector2.up*(.59f+.17f*Cos(p.Time*9)),
            Vector2.down*.47f,.104f,c,a);
        l.Picture(T.TigerInk,q,1.87f*r,0,a);
        for(int i=0;i<3;i++)
            l.Line(q+axis*(i*.19f-.24f)+Vector2.up*.38f*r,q+axis*(i*.18f-.31f),.116f,c.Edge,a);
    }

    /// <summary>朱砂从毫端沿细牵丝点向已扫到的目标。勘破后另起一线眼光。</summary>
    internal static void CinnabarPoint(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var q=p.At+Vector2.up*.94f;
        if(p.Section.sqrMagnitude>.0001f)
        {
            var iris=q+p.Section;
            var point=Vector2.Lerp(q,iris,Window(t,.02f,.38f));
            Strand(l,q,point,Vector2.up*.37f,.041f,p.Time,.079f,c.Lit,a*.77f);
            Gloss(l,point,.198f,.84f,c,a);
            Pupil(l,iris,Vector2.right,.66f,Window(t,.2f,.65f),Sin(9*t),c,a*.84f);
        }
        Quill(l,q,Vector2.up*.84f-p.X,.72f,1-t*.7f,c,a);
    }

    /// <summary>尚未通行时只在原卷上搭墨稿。两岸已接通才能逐板合拢桥面。</summary>
    internal static void DrawArch(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        if(p.Contents==0 || t==0)
        {
            var q=p.At+(t>0?p.Section:Vector2.zero);
            l.Part(q.y-p.Ground);
            Scroll(l,q,Vector2.right*.94f,Vector2.up*.83f,.137f,Sin(p.Time*3)*.09f,a);
            Strand(l,q+new Vector2(-.8f,.27f),q+new Vector2(.8f,.24f),Vector2.up*.32f,
                .025f,p.Time,.14f,c.Base,a);
            Quill(l,q+new Vector2(t*1.61f-.8f,.26f+.3f*Sin(PI*t)),new(.57f,1),.72f,.63f,c,a);
            return;
        }
        // 岸口、最后一块桥面都取自原件。笔从岸缘落下，踏板和两根栏杆沿同一条线逐段成形。
        float span=p.Section.magnitude;
        if(span<.1f)return;
        var x=p.Section/span;
        var side=Vector2.Perpendicular(x);
        var start=p.At+x*.5f;
        float arc=Min(.73f,.21f*span);
        float along=Window(t,0,.68f);
        int n=Clamp(CeilToInt(span*3),3,18);
        for(int j=0;j<n;j++)
        {
            float u=(j+.5f)/n,make=Window(t,.58f*u,.18f+.58f*u);
            if(make<=0)continue;
            var basePoint=start+p.Section*u;
            l.Part(basePoint.y-p.Ground);
            var lift=Vector2.up*((.14f+arc*Sin(PI*u))*make+.16f*Sin(PI*make));
            Slab(l,basePoint,side*(.47f*make),p.Section*(.49f/n),lift,Pigment.Rock,a);
        }
        for(int k=-1;k<=1;k+=2)
            Rail(l,start+side*(k*.44f),p.Section,p.Ground,arc,t,n,a);
        var at=start+p.Section*along;
        l.Part(at.y-p.Ground);
        var nib=at+Vector2.up*(.19f+arc*Sin(PI*along)+.72f*Window(t,.69f,1));
        Quill(l,nib,Vector2.up*1.07f+x*(.57f-.38f*along),.91f,.72f,c,a*(1-Window(t,.68f,.97f)));
    }

    /// <summary>按踏板弧度立栏。遮挡取栏脚，前后栏与笔尖各走自己的深度。</summary>
    private static void Rail(InkLines l,Vector2 start,Vector2 path,float ground,float arc,float phase,int n,float a)
    {
        Vector2 previous=default;
        for(int j=0;j<=n;j++)
        {
            float u=j/(float)n,build=Window(phase,.11f+.58f*u,.27f+.58f*u);
            if(build<=0)break;
            var foot=start+path*u;
            var edge=foot+Vector2.up*((.16f+arc*Sin(PI*u))*build);
            var top=edge+Vector2.up*(.38f*build);
            l.Part(foot.y-ground);
            if(j>0)
            {
                l.Line(previous,top,.148f,"#5e2530",a);
                l.Line(previous+Vector2.up*.054f,top+Vector2.up*.054f,.068f,"#fea952",a);
            }
            if(j%3==0||j==n)
            {
                l.Line(edge,top+Vector2.up*.14f,.146f,"#9a3725",a);
                Gloss(l,top+Vector2.up*.14f,.124f*build,.91f,Pigment.Bronze,a);
            }
            previous=top;
        }
    }

    /// <summary>入画只收合入口，不另画一个可碰撞的施术者。</summary>
    internal static void EnterScroll(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var door=p.At+(p.ActionAge<0?Vector2.zero:p.Section);
        float u=1-Window(t,.11f,.88f);
        var x=Vector2.right*(1.15f*u+.13f);
        l.Part(door.y-p.Ground);
        Scroll(l,door,x,Vector2.up*2.29f,.138f,.19f*u,a);
        PaintedHill(l,door+Vector2.up*.32f,u,p.Time,a,p.Seed);
        if(t>0)Strand(l,door,Vector2.Lerp(p.At,door,1-u),Vector2.up*.52f,.08f,p.Time,.15f,c.Core,a*u);
    }

    /// <summary>移景沿实际交换的两块地对行。石上有山影，另一侧带着原土。</summary>
    internal static void ExchangeHills(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:Window(p.Phase,0,.81f),a=p.Working;
        if(p.ActionAge<0){Quill(l,p.At,p.Y+Vector2.up*.79f,.78f,p.Phase,c,a);return;}
        var at=p.At+p.Section*t;
        l.Part(at.y-p.Ground);
        Shade(l,at,.77f,a);
        PaintedHill(l,at+Vector2.up*(t*(1-t)*3.36f),.88f,p.Time,a,p.Seed);
        var low=p.At+p.Section*(1-t);
        l.Part(low.y-p.Ground);
        Slab(l,low,Vector2.right*.41f,Vector2.up*.29f,Vector2.up*(.21f+.38f*Sin(PI*t)),Pigment.Rock,a);
    }

    /// <summary>画心固定，溪水和轻舟随真实收拢拍流入画中。</summary>
    internal static void RollingLandscape(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Phase;
        for(int i=0;i<3;i++)
        {
            float s=p.Time*.47f+i*2.094f;
            var q=Ray(s)*r*.79f;
            l.Part(q.y);
            PaintedHill(l,p.At+q,r*(.26f+.09f*Cos(i)),p.Time,a,i);
            var rivulet=q*(1-t*.72f);
            Strand(l,p.At+q,p.At,Vector2.Perpendicular(q)*.21f,.053f,p.Time,.21f,c.Lit,a*.81f,true);
            if(i==0)Ferry(l,p.At+rivulet,-q.normalized,r*.29f,t,c,a,false);
        }
    }

    /// <summary>长卷先立两轴，江面才从谷底透出来，山外另有远帆。</summary>
    internal static void LongScroll(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,unfold=p.ActionAge<0?p.Phase:1;
        float w=r*p.Seed*(.29f+.75f*unfold);
        var toe=p.At+Vector2.up*(1.27f*r);
        l.Part(r);
        Scroll(l,toe,Vector2.right*w,Vector2.up*(1+p.Seed*.46f)*r,.23f*r,.31f*Sin(p.Time*3),a*.88f);
        int n=p.Seed==1?1:p.Seed==2?3:5;
        for(int i=0;i<n;i++)
        {
            float x=(2*i-n+1)/(float)n;
            PaintedHill(l,toe+new Vector2(x*w,.53f*r),r*(1.79f-.76f*Abs(x))*unfold,p.Time,a,i);
        }
        if(p.Seed>=3)
        {
            var skiff=toe+Vector2.right*(w*.61f*Sin(p.Time*.94f));
            l.Picture(T.InkDinghy,skiff+Vector2.up*r*.19f,r*1.17f,.036f*Sin(6*p.Time),a);
            Arc(l,skiff,Vector2.right*r*.89f,Vector2.up*r*.18f,3.53f,2.83f,.093f,c,a,false,true);
        }
    }
}
