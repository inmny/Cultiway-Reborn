using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>笔锋、碑拓与冲洗共用笔序。墨锥有厚度，字迹跟随落笔的真实表面。</summary>
internal static partial class Brushwork
{
    /// <summary>砚池、简牍、印台与凿石共享斜切断面。x 和 z 是地面的两根半轴。</summary>
    private static void Slab(InkLines l,Vector2 toe,Vector2 x,Vector2 z,Vector2 rise,in Pigment c,float a,bool back=false)
    {
        if(x.y<0)x=-x;
        if(z.y<0)z=-z;
        var f=toe-x-z;var h=f+rise;var t=toe+x+z+rise;
        Plane(l,f,f+x*2,rise,x.x>0?c.Base:c.Mid,a,back);
        Plane(l,f,f+z*2,rise,z.x>0?c.Base:c.Mid,a,back);
        l.Line(f,f+x*2,.092f,c.Edge,a,back);l.Line(f,f+z*2,.092f,c.Edge,a,back);
        l.Face(h,t,h+x*2,c.Lit,a,back);l.Face(h,t,h+z*2,c.Lit,a,back);
        l.Line(h,h+x*2,.067f,c.Core,a,back);l.Line(h,h+z*2,.067f,c.Core,a,back);
    }

    /// <summary>提锋时毫端收细，按笔则笔肚侧弯，手在笔尖后面。</summary>
    private static void Quill(InkLines l,Vector2 nib,Vector2 axis,float r,float weight,in Pigment c,float a,bool rear=false)
    {
        var v=axis.normalized*r;
        var tuft=nib+v*(.89f-.27f*weight);
        var stem=nib+v*(2.42f-.24f*weight);
        var y=Vector2.Perpendicular(v);
        Spine(l,tuft,nib,y*(weight*.23f),(.123f+.186f*weight)*r,c,a,rear);
        l.Line(tuft,stem,.321f*r,"#251931",a,rear);
        l.Line(tuft,stem,.211f*r,"#99583b",a,rear);
        if(l.Detail>.28f)l.Line(tuft+y*.047f,stem+y*.047f,.064f,"#f4cb76",a,rear);
        l.Line(tuft,tuft+v*.26f,.28f*r,"#ffe0a1",a,rear);
        l.Line(tuft+v*.19f,tuft+v*.32f,.27f*r,"#ae2f31",a,rear);
        if(weight>.42f)Gloss(l,nib,r*(weight-.22f)*.36f,.69f,c,a,rear);
    }

    // 以九宫格坐标两两落笔。令、川、山、木、日、雨分用不同留白，碑面随笔顺显出。
    private static readonly string[] Rubrics =
    [
        "4004408442441565657745474736",
        "1116160841477178",
        "4047121717878287",
        "1484404844074487",
        "11171171717717771474",
        "0181141414848487144841482536465627375868"
    ];
    private static Vector2 Carved(Vector2 mid,Vector2 x,Vector2 y,string grid,int start) =>
        mid+x*((grid[start]-'4')*.208f)-y*((grid[start+1]-'4')*.214f);

    /// <summary>每划从笔锋到停顿各占一格，反向时从末划开始洗墨。</summary>
    private static void Inscribe(InkLines l,Vector2 mid,Vector2 x,Vector2 y,float wet,
        string tone,float a,bool rear=false,int style=0)
    {
        if(wet<=0)return;
        string grid=Rubrics[Abs(style%Rubrics.Length)];
        float w=Max(.067f,Min(x.magnitude,y.magnitude)*.19f);
        int count=grid.Length/4;
        for(int i=0;i<count;i++)
        {
            float u=Clamp01(wet*count-i);if(u<=0)break;
            var m=Carved(mid,x,y,grid,4*i);var n=Carved(mid,x,y,grid,4*i+2);
            var stop=Vector2.Lerp(m,n,u);
            l.Line(m,stop,w,tone,a,rear);
            if(u>=1 && i%2==1)
                l.Face(stop,stop-y*.13f-x*.086f,stop+x*.13f,tone,a,rear);
        }
    }

    /// <summary>墨锥的主体是竖起的毫尖，飞白留在实际来路上。</summary>
    internal static void LoadedNib(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        float weight=p.ActionAge<0?p.Phase:1-.75f*Sin(PI*p.Phase);
        Trail(l,p,2.47f*r,.34f*r,c,a,.08f);
        var x=p.X*r;
        Quill(l,p.At+x*.38f,-x+Vector2.up*r*(.94f*weight+.18f),1.41f*r,weight,c,a,p.Behind);
        Spine(l,p.At,p.At+x*.87f,p.Y*.12f,.37f*r,c,a,p.Behind);
    }

    /// <summary>侧锋只扫过实际波锋。回锋词条到折点时换手，飞白始终落在墨迹内侧。</summary>
    internal static void BrushLine(InkLines l,in InkPose p,in Pigment c)
    {
        bool back=(p.Contents&4)!=0;
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        float radius=p.ActionAge<0?.41f:p.Scale*BeatShape.Wave(t,back);
        float half=Acos(Clamp(p.Section.x,-1,1)),turn=half*(2*t-1);
        float drag=back&&t>.5f?-1:1;
        if(radius>.35f)
        {
            Arc(l,p.At,p.X*radius,p.Y*radius,-half,2*half,.36f,c,a,true,true);
            for(int i=0;i<8;i++)
            {
                var dir=Turn(p.X,half*(i*.26f-.9f));
                l.Line(p.At+dir*radius,p.At+dir*(radius-(.33f+.18f*Cos(3*i))*drag),.11f,c.Edge,a*.88f,true);
            }
        }
        var at=p.At+Turn(p.X,turn)*radius;
        l.Part(at.y-p.Ground);
        Quill(l,at,Vector2.up*.82f-p.Y*.76f*drag,.84f,Sin(PI*t),c,a);
    }

    /// <summary>镇字覆纸下印。印钮先压，朱文随后洇入地面。</summary>
    internal static void Impress(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale*.54f,a=p.Working,t=p.ActionAge<0?0:p.Phase;
        var x=new Vector2(.91f,.31f)*r;var z=new Vector2(-.44f,.69f)*r;
        var h=Vector2.up*r*(.17f+2*(1-Window(t,.06f,.59f)));
        var baseAt=p.At+h;
        Shade(l,p.At,r*1.45f,a,h.y);
        Inscribe(l,p.At,x,z,p.Extrusion.x>0?1:t,c.Mid,a,true);
        var rise=Vector2.up*r;
        Slab(l,baseAt,x,z,rise*.21f,c,a);
        Slab(l,baseAt+rise*.21f,x*.98f,z*.98f,rise*.17f,Pigment.Bronze,a);
        Slab(l,baseAt+rise*.38f,x*.91f,z*.91f,rise*.19f,c,a);
        var face=baseAt+rise*.57f;
        Plane(l,face-x*.81f-z*.81f,face+x*.81f-z*.81f,z*1.62f,c.Base,a);
        for(int j=-1;j<=1;j+=2)
        {
            l.Line(face+x*.74f*j-z*.71f,face+x*.74f*j+z*.71f,.081f,c.Core,a);
            l.Line(face+z*.74f*j-x*.71f,face+z*.74f*j+x*.71f,.081f,c.Core,a);
        }
        l.Picture(T.CrouchingChi,face+rise*.24f,r*1.41f,.041f*Sin(p.Time*5.31f),a);
        if(t>.36f&&t<.71f)Glint(l,face+rise*.73f,.43f*r,t*.61f,c,a);
    }

    /// <summary>疾字一气写完，撇捺在真正受益者的脚下分岔。</summary>
    internal static void RunningScript(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale,t=p.ActionAge<0?0:p.Phase;
        var at=p.At+p.Section*Window(t,0,.31f);
        var x=Vector2.right*r;var y=Vector2.up*.63f*r;
        Inscribe(l,at,x,y,Window(t,.2f,.79f),c.Edge,a,true,2);
        var pen=at+x*(.89f*Sin(14*t))+y*(1-2*t);
        l.Part(at.y-p.Ground);
        Quill(l,pen,x*.57f+y,.71f*r,.57f,c,a*(1-Window(t,.72f,.96f)));
        for(int i=0;i<2;i++)
        {
            var s=at+y*(i-.5f);
            Spine(l,s,s+p.X*(1.69f*Window(t,.56f,1)),y*(i-.52f),.113f,c,a,true);
        }
    }

    /// <summary>两条相反笔顺的封条沿真咒线交叉，喉间留印交给禁声结果。</summary>
    internal static void LockScript(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var q=p.At+Vector2.up*.73f;
        if(p.Section.sqrMagnitude>.003f)
        {
            var end=q+p.Section;
            for(int j=-1;j<=1;j+=2)
            {
                var d=p.Y*(j*(.13f+.42f*(1-t)));
                Spine(l,q+d,end-d,d*.33f,.135f,c,a);
                var pad=Vector2.Lerp(q+d,end-d,Window(t,0,.52f));
                Facet(l,pad-d,pad+d,p.X*.34f,Pigment.Bronze,a);
            }
            Inscribe(l,end,Vector2.right*.66f,Vector2.up*.84f,2*t,c.Lit,a);
        }
        Quill(l,q,Turn(Vector2.up,.56f-t*1.17f),.69f,.84f,c,a);
    }

    /// <summary>续笔由老墨起手，交割后才在原碑的脚点添上末笔。</summary>
    internal static void NewStroke(InkLines l,in InkPose p,in Pigment c)
    {
        float u=p.ActionAge<0?0:Window(p.Phase,.14f,.85f),a=p.Working;
        var at=p.At+(p.ActionAge<0?Vector2.zero:p.Section)+Vector2.up*.97f;
        l.Part(at.y-.97f-p.Ground);
        var q=at+Vector2.Lerp(new(-.71f,-.49f),new(.84f,-.28f),u);
        Inscribe(l,at,Vector2.right,Vector2.up,.82f+.18f*u,c.Edge,a);
        l.Line(at-new Vector2(.71f,.49f),q,.14f,c.Lit,a);
        Quill(l,q,Turn(Vector2.up,-.53f+.39f*u),.81f,.88f-u*.51f,c,a);
    }

    /// <summary>洗字从碑上向砚池回收，留下一条浅水痕。</summary>
    internal static void EraseStroke(InkLines l,in InkPose p,in Pigment c)
    {
        float u=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=p.At+Vector2.up*.49f;
        Gloss(l,q,.68f,.48f,c,a);
        if(p.ActionAge<0)return;
        var at=p.At+p.Section+Vector2.up;
        l.Part(p.Section.y);
        Inscribe(l,at,Vector2.right,Vector2.up,1-Window(u,.07f,.75f),c.Edge,a);
        for(int j=0;j<6;j++)
        {
            float f=Clamp01(u*1.7f-.108f*j);
            var drop=Vector2.Lerp(at+Oval(j)*.79f,q,f)+Vector2.up*(f*(1-f)*2.2f);
            l.Spot(drop,.19f,c.Base,a);l.Spot(drop+Vector2.up*.07f,.097f,c.Fleck,a);
        }
    }

    /// <summary>石碑先露四角榫，碑额、刻字分两层从底座拔起。</summary>
    private static void Rubbing(InkLines l,Vector2 at,float r,float phase,in Pigment c,float a,int style)
    {
        var x=new Vector2(.47f,.086f)*r;var z=new Vector2(-.21f,.24f)*r;
        var h=Vector2.up*r*(.27f+1.83f*phase);
        Shade(l,at,r,a);
        Slab(l,at,x*1.41f,z*1.4f,Vector2.up*.29f*r,Pigment.Rock,a);
        at+=Vector2.up*.29f*r;
        Slab(l,at,x,z*.61f,h,c,a);
        Slab(l,at+h,x*1.19f,z,Vector2.up*.13f*r,c,a);
        l.Picture(T.SteleLion,at+h+Vector2.up*r*.13f,r*1.21f,.036f,a);
        var mid=at-z*.68f+h*.5f;
        for(int side=-1;side<=1;side+=2)
            l.Line(mid+x*side-h*.46f,mid+x*side+h*.46f,.067f,side<0?c.Lit:c.Base,a);
        Inscribe(l,mid,x*.95f,h*.39f,phase,c.Core,a,false,style);
    }

    /// <summary>敕令的四方碑文按真实拍数点亮。</summary>
    internal static void Stelae(InkLines l,in InkPose p,in Pigment c)
    {
        for(int i=0;i<4;i++)
        {
            var z=Ray(1.571f*i+.39f)*p.Scale*.81f;
            l.Part(z.y);
            Rubbing(l,p.At+z,.79f,Window(p.Extrusion.x+p.Phase-.51f,i,i+1),c,p.Working,i);
        }
    }

    /// <summary>一简、三叠到万古碑林，游走的金篆逐渐压进碑腹。</summary>
    internal static void StoneCanon(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;int n=p.Seed==1?1:p.Seed==2?3:p.Seed==3?5:9;
        for(int j=0;j<n;j++)
        {
            float offset=(j-(n-1)*.5f)*.57f;
            var q=Oval(1.57f+offset)*(r*(n>5?3.67f:2.47f));
            float born=p.ActionAge<0?p.Phase:1;
            float u=Window(born,.136f*Abs(offset),.73f+.09f*Abs(offset));
            l.Part(q.y);
            Rubbing(l,p.At+q,r*(.92f-.121f*Abs(offset)+.089f*Sin(4*j)),u,c,a*(.87f-.11f*Abs(offset)),j);
        }
    }

    internal static void SplashDrop(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int j=0;j<7;j++)
        {
            var dir=Turn(p.X,Sin(4*j)*1.48f);
            var at=p.At+dir*(.51f+.14f*j)*t+Vector2.up*(3*t*(1-t));
            l.Spot(at,.09f+.06f*(j%3),j%3==2?c.Lit:c.Edge,1-t*t);
        }
    }

    internal static void StepInk(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=-1;j<=1;j+=2)
        {
            var q=p.At+p.Y*.28f*j;
            Spine(l,q,q-p.X*(1.61f*p.Phase),p.Y*(j*.19f),.13f,c,1-p.Phase,true);
        }
    }

    internal static void FlushInk(InkLines l,in InkPose p,in Pigment c)
    {
        var q=p.At+Vector2.up*p.Phase;
        Inscribe(l,q,Vector2.right*.58f,Vector2.up*.71f,1-p.Phase,c.Core,1-p.Phase);
    }
}
