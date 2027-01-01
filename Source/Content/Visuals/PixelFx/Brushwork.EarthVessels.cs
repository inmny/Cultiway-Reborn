using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>土、岩层和山根以斜俯视的两条地轴立体堆叠。落脚和泥痕各有自己的实效来源。</summary>
internal static partial class Brushwork
{
    /// <summary>斜层岩有三片独立断面。重心随着抬起的根部倾斜，地影不离脚点。</summary>
    private static void Shelf(InkLines l,Vector2 foot,Vector2 d,float r,float rise,float roll,
        in Pigment c,float a,bool rear=false)
    {
        var x=Turn(Vector2.right,roll*.3f)*r;
        var z=Turn(Vector2.up,roll*.3f)*r*.43f;
        var lift=Vector2.up*r*rise;
        var shift=d*r*.19f;
        Shade(l,foot,r*1.15f,a*.69f);
        for(int j=0;j<3;j++)
        {
            var pos=foot+(lift+shift)*j*.31f;
            float ratio=1-.09f*j;
            Slab(l,pos,x*ratio,z*ratio,lift*.31f+shift*.29f,c,a,rear);
            if(j>0)
            {
                var from=pos-z*ratio-x*.48f;
                l.Line(from,from+x*.71f,.063f,c.Edge,a,rear);
            }
        }
        var top=foot+(lift+shift)*.93f;
        l.Line(top-x*.47f+z*.26f,top+x*.33f+z*.28f,.073f,c.Core,a,rear);
    }

    /// <summary>抱山先合指托根，离手后两掌错开，留出真正的峰体。</summary>
    internal static void BearingPeak(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,-.36f,.34f);
        for(int j=-1;j<=1;j+=2)
        {
            float v=m.Open-m.Out;
            var q=m.Hand+new Vector2(j*(1.06f-.59f*v),.23f*v);
            var d=new Vector2(-j*.96f,.27f*v);
            l.Part(.21f*j);
            var knuckle=q+d*.43f;
            Spine(l,q,knuckle,Vector2.down*.13f,.27f,c,m.Amplitude);
            for(int i=0;i<3;i++)
            {
                var root=knuckle+new Vector2(.03f*i*j,.087f*i);
                var tip=root+d*(.27f+.13f*Sin(1.61f*i))+Vector2.up*(.29f*v);
                Spine(l,root,tip,Vector2.down*.071f,.12f,Pigment.Bronze,m.Amplitude);
            }
        }
    }

    /// <summary>山印确实压住目标时，先压暗承重面，再迸开一圈带棱角的岩屑。</summary>
    internal static void PeakCompression(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,r=p.Scale,a=1-t*t;
        l.Spot(p.At,r*(.94f+.57f*t),c.Edge,a*.47f,true,.53f);
        Fracture(l,p.At,.88f*r,t,c,a,p.Seed);
        for(int i=0;i<6;i++)
        {
            var d=Oval(i*2.4f,.61f);
            var foot=p.At+d*(.73f+1.36f*Window(t,0,.83f))*r;
            var q=foot+Vector2.up*Sin(PI*t)*(.16f+.47f*Abs(d.x))*r;
            l.Part(foot.y-p.Ground);
            l.Spot(foot,.15f*r,c.Edge,a*.43f,true,.43f);
            Facet(l,q,q+d*.37f*r,Vector2.Perpendicular(d)*.16f,c,a);
        }
    }

    /// <summary>岩突的起手从下往上翻起一块斜土。实伤后余震留在目标足下。</summary>
    internal static void LeverUp(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.11f,-.43f);
        var foot=p.At+p.X*.74f;
        var d=Vector2.up*(.24f+.91f*m.Open)+p.X*(.41f-.69f*m.Open);
        Prism(l,foot,new(.31f,.039f),new(-.061f,.17f),foot+d*.82f,.68f,c,m.Amplitude);
        l.Line(foot,foot-m.X*.47f,.077f,c.Lit,m.Amplitude,true);
    }

    /// <summary>跃岩起跳时脚后跟压碎踏板。收腰与落地受力分开。</summary>
    internal static void RockSpring(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        for(int i=-1;i<=1;i+=2)
        {
            var toe=p.At+p.Y*i*(.38f+.53f*m.Out)-p.X*(.23f+.31f*m.Out);
            Shelf(l,toe,p.X,.34f,.79f-.47f*m.Open+.81f*m.Out,.51f*i*m.Out,c,m.Amplitude);
        }
    }

    /// <summary>压熄的泥坯从上方覆住掌中火口。熄灭的烟由地物回执触发。</summary>
    internal static void ClayLid(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        var toe=p.At+m.X*.79f;
        var at=toe+Vector2.up*(.91f+.47f*m.Open-1.27f*Window(m.Out,.01f,.62f));
        Shade(l,toe,.61f,m.Amplitude);
        Slab(l,at,new(.53f,.094f),new(-.28f,.24f),Vector2.up*.21f,c,m.Amplitude);
        l.Line(at-Vector2.right*.17f,at+Vector2.right*.43f,.092f,c.Lit,m.Amplitude);
    }

    /// <summary>削坡握一柄石刨，刨口沿水平方向横过，薄片朝肩后卷起。</summary>
    internal static void ScreePlane(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,-.25f,.61f);
        var at=m.Hand+m.Y*(-.56f+.97f*m.Open);
        var x=m.Y*.36f;
        Slab(l,at,x,m.X*.19f,Vector2.up*.17f,c,m.Amplitude);
        l.Line(at-x+m.X*.18f,at+x+m.X*.18f,.16f,Pigment.Steel.Lit,m.Amplitude);
        for(int j=-1;j<=1;j+=2)
        {
            var q=at+x*j*.59f;
            var end=q-m.X*.39f+Vector2.up*.57f*m.Open;
            Spine(l,q,end,m.Y*.21f,.093f,c,m.Amplitude);
        }
    }

    /// <summary>滚石沿实走的切方向卷起底下砂土，蓄势时没有拖尾。</summary>
    internal static void ScreeTread(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path==null)
        {
            Arc(l,new(p.At.x,p.Ground),new(.84f,0),new(0,.37f),PI*.21f,PI*p.Phase,.11f,c,p.Working,true);
            return;
        }
        for(int i=1;i<=5;i++)
        {
            var q=(Vector2)p.Path.Behind(i*.47f,out float left);
            if(left>.01f)break;
            var toe=q+p.Y*(i%2==0?.27f:-.27f);
            float height=.19f*Sin(i*1.2f-9*p.Time)+.19f;
            float a=p.Working*(1-.15f*i);
            l.Part(toe.y-p.Ground);
            l.Spot(q,.49f,c.Edge,a*.34f,true,.37f);
            Facet(l,toe+Vector2.up*height,toe+Vector2.up*(height+.138f)+p.Y*.19f,p.X*.17f,c,a);
        }
    }

    /// <summary>遁入土中的足迹从中间分开，离开后两侧石片才向下扣回。</summary>
    internal static void BurrowPlough(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path==null){RockSpring(l,p,c);return;}
        for(int i=0;i<6;i++)
        {
            var foot=(Vector2)p.Path.Behind(i*.76f,out float rest);
            if(rest>.03f)break;
            float r=(.49f-.041f*i)*p.Scale;
            for(int j=-1;j<=1;j+=2)
            {
                var toe=foot+p.Y*(j*r*(1.06f+.16f*Sin(i)));
                l.Part(toe.y-p.Ground);
                Slab(l,toe,p.X*.42f,p.Y*j*r,Vector2.up*(r*1.31f)-p.Y*j*r*.27f,c,p.Working*(1-.13f*i));
            }
        }
    }

    /// <summary>搬山只在交换成功后表现土岩浮移，原处也有落脚痕迹。</summary>
    internal static void CarriedLedge(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge<0){BearingPeak(l,p,c);return;}
        float t=Window(p.Phase,.11f,.88f),a=p.Working;
        var foot=p.At+p.Section*t;
        float height=1.36f*Sin(t*PI);
        var q=foot+Vector2.up*height;
        l.Part(foot.y-p.Ground);
        Shade(l,foot,.83f,a,height);
        Crag(l,q,.87f,.93f,c,a);
        for(int j=-1;j<=1;j+=2)
        {
            var d=Vector2.right*j*.63f;
            var far=foot+d+Vector2.up*height*.86f;
            Spine(l,q,far,Vector2.down*.27f,.124f,Pigment.Bronze,a);
        }
    }

    /// <summary>地陷先炸开地皮，背墙露出数层土色。土石沿斜坡继续滚入，脚边保留真实作用半径。</summary>
    internal static void TerracedPit(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Phase;
        float split=p.ActionAge<0?SmoothStep(0,.53f,t):1;
        float dive=.08f+split*(.191f+.064f*Sin(t*PI));
        var pit=p.At+Vector2.down*(dive*r*.39f);
        BrokenBank(l,p.At,r,split,dive,c,a,p.Seed,p.Path);
        int n=l.Detail>.38f?13:7;
        for(int i=0;i<n;i++)
        {
            float delay=Repeat(p.Time*.97f+i*.487f+p.Seed*.19f,1);
            float drop=delay*delay;
            float turn=i*2.4f+.21f*drop;
            var axis=Ray(turn);
            float span=FloorSpan(p.Path,turn,r);
            if(span<.41f)continue;
            var toe=Vector2.LerpUnclamped(p.At+axis*span*.89f,pit,.12f+.83f*drop);
            float mass=r*(.047f+.037f*(.5f+.5f*Cos(i*1.56f)))*(1-.53f*drop);
            var at=toe+Vector2.up*(.076f*r*Sin(PI*delay));
            float strength=a*Min(1,Sin(delay*PI)*2.3f);
            l.Spot(toe,mass*1.13f,c.Edge,strength,true,.53f);
            if (i%3==0&&l.Detail>.41f)
                Crag(l,at,mass,turn+drop*5,c,strength,true);
            else
                Facet(l,at-axis*mass,at+axis*mass,Vector2.Perpendicular(axis)*mass*.61f,c,strength,true);
            if(l.Detail>.37f)
            {
                var gravel=at+axis*(mass*1.68f);
                l.Spot(gravel,mass*.37f,c.Fleck,strength*.9f,true,.81f);
                l.Spot(gravel+Vector2.up*mass,mass*.27f,c.Core,strength*.68f,true);
            }
        }
    }

    /// <summary>复地先量左右两道标尺，再把空隙一层层填平。</summary>
    internal static void LevelStaff(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,-.37f);
        var h=Vector2.up*(.69f+.24f*m.Open);
        for(int j=-1;j<=1;j+=2)
        {
            var at=m.Hand+Vector2.right*.59f*j;
            l.Line(at,at+h,.13f,c.Edge,m.Amplitude);
            l.Line(at+h*.37f,at+h,.088f,c.Lit,m.Amplitude);
        }
        var q=m.Hand+h*m.Open*.61f;
        l.Line(q-Vector2.right*.61f,q+Vector2.right*.61f,.137f,c.Core,m.Amplitude);
        Slab(l,m.Hand,new(.47f,.06f),new(-.16f,.21f),h*.47f*m.Open,c,m.Amplitude);
    }

    /// <summary>泥沼按能沾泥的地格鼓泡。水面、路障和撤去的地格都不再冒泡。</summary>
    internal static void SiltBlister(InkLines l,in InkPose p,in Pigment c)
    {
        float t=Repeat(.71f*p.Time+p.Seed%29*.131f,1);
        float r=.23f*Sin(PI*t)+.079f,a=p.Working;
        var q=p.At+p.Y*Sin(p.Seed%7)*.17f;
        if(t<.61f)Gloss(l,q,r,.73f,c,a*.84f,true);
        else Arc(l,q,new(r+.21f,0),new(0,r*.49f),t*4,4.71f,.071f,c,a*(1-t)*2.39f,true,true);
        l.Spot(q+p.X*.29f,.071f,c.Lit,a*.67f,true);
    }

    /// <summary>五岳镇天。云座只开在施术人的背面，印面枚数由这一拍尚在的真峰决定。</summary>
    internal static void MountainThrone(InkLines l,in InkPose p,in Pigment c)
    {
        var ranks=new RankLine(p,5);
        int n=ranks.Slots;
        float r=p.Scale,a=p.Working;
        var high=p.At+Vector2.up*r*(1.29f+.67f*a);
        for(int i=0;i<n;i++)
        {
            if(!ranks.Present(i))continue;
            float s=i-(n-1)*.5f;
            var foot=high+new Vector2(s*.68f,-Abs(s)*.23f+.13f*Sin(p.Time*3+s))*r;
            float paid=ranks.Waiting(i)?0:1;
            var toe=foot+Vector2.up*(.34f*paid+.16f*a)*r;
            Vector2 x=Vector2.right*.27f*r,z=new(-.11f*r,.17f*r);
            Slab(l,toe,x,z,Vector2.up*.27f*r,c,a*.89f,true);
            l.Line(toe-x,toe+x,.093f,Pigment.Bronze.Lit,a,true);
            if(p.Seed>=3)
                Spine(l,foot,foot+Vector2.up*r*(.43f+.59f*a),x*Sin(s),.12f,Pigment.Bronze,a*.84f,true);
        }
        if(p.Seed>=2)Vapour(l,high-Vector2.up*r*.21f,.61f*n*r,.27f,p.Time,c,a*.49f,true);
    }
}
