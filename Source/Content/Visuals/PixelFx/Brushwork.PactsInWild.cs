using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>兽掌、鹿角、肩胛和足部动作供御兽、妖躯与血脉显形共用。身体另由生灵系统掌握。</summary>
internal static partial class Brushwork
{
    /// <summary>掌背贴着腕骨，趾垫分列，弯爪从趾尖探出。拖地的印痕与真掌用同一组趾距。</summary>
    private static void Paw(InkLines l,Vector2 wrist,Vector2 x,float r,float spread,float curl,
        in Pigment c,float a,bool stamp=false,bool rear=false)
    {
        var y=Vector2.Perpendicular(x);
        if(stamp)l.Spot(wrist,r*.41f,c.Edge,a,true,.73f);
        else l.Picture(T.PawBack,wrist,r*1.21f,Atan2(x.y,x.x)+PI*.5f,a,rear);
        for(int j=0;j<4;j++)
        {
            float side=j-1.5f;
            var axis=Turn(x,side*(.063f+.153f*spread));
            var toe=wrist+(x*(.63f-.118f*Abs(side))+y*side*(.24f+.16f*spread))*r;
            if(stamp){l.Spot(toe,r*.134f,c.Base,a,true,.81f);continue;}
            Gloss(l,toe,.19f*r,.83f,c,a,rear);
            var tip=toe+(axis*(.51f-.19f*curl)-Vector2.up*.29f*curl)*r;
            Spine(l,toe+axis*r*.071f,tip,Vector2.up*r*(.09f+.11f*curl),.075f*r,Pigment.Steel,a,rear);
        }
    }

    /// <summary>鹿角主干沉在额骨后，三个分叉分别取根部的朝向和长度。</summary>
    private static void Antlers(InkLines l,Vector2 brow,Vector2 axis,float r,float open,in Pigment c,float a,bool back=false)
    {
        for(int j=-1;j<=1;j+=2)
        {
            var side=Vector2.Perpendicular(axis)*j;
            var baseAt=brow+side*r*.28f;
            var tip=baseAt+(axis*1.09f+side*(.63f+.31f*open))*r;
            var bend=(side*.29f-axis*.17f)*r;
            Spine(l,baseAt,tip,bend,.124f*r,c,a,back);
            for(int i=1;i<=3;i++)
            {
                float u=.23f*i;
                var fork=Vector2.Lerp(baseAt,tip,u)+bend*(4*u*(1-u));
                var end=fork+(axis*(.42f+.21f*open)+side*(i==2?.39f:-.21f))*r;
                Spine(l,fork,end,side*.091f*r,.071f*r,c,a,back);
            }
        }
    }

    /// <summary>兽首随视向略侧，眼和下颌分开，咆哮时露出獠牙内缘。</summary>
    private static void RoaringHead(InkLines l,Vector2 head,float r,float look,float gape,in Pigment c,float a,bool back=false)
    {
        var snout=head+new Vector2(look*.19f,-.31f)*r;
        var chin=snout-Vector2.up*(.19f+gape*.39f)*r;
        l.Line(snout,chin,.79f*r,"#3b1b2a",a,back);
        Gloss(l,chin,r*.41f,.45f,c,a,back);
        l.Picture(T.TigerMane,head,r*1.76f,-.067f*look,a,back);
        for(int j=-1;j<=1;j+=2)
        {
            var eye=head+new Vector2(.31f*j+look*.053f,-.097f)*r;
            var root=snout+Vector2.right*(j*.29f*r);
            l.Line(eye,eye+new Vector2(.13f*j,.041f)*r,.086f,c.Core,a,back);
            Spine(l,root,root-Vector2.up*(.17f+.23f*gape)*r,Vector2.right*j*.057f*r,.084f*r,c,a,back);
        }
    }

    /// <summary>四足兽由肩胛带动，髋与前肢交替换步，足点和腾空身躯各自分层。</summary>
    private static void Gallop(InkLines l,Vector2 foot,Vector2 x,float r,float t,in Pigment c,float a,bool deer)
    {
        var y=Vector2.Perpendicular(x);
        float step=t*10;
        float lift=.44f+.29f*Max(0,Sin(step*2));
        var centre=foot+Vector2.up*r*lift;
        var flank=centre-x*r*.53f;
        var shoulder=centre+x*r*.37f+Vector2.up*(r*.13f*Cos(step));
        Shade(l,foot,r,a,lift);
        for(int j=-1;j<=1;j+=2)
        for(int k=-1;k<=1;k+=2)
        {
            float clock=step+(j==k?PI:0)+(k>0?.21f:0);
            var offset=y*.24f*r*j;
            var root=(k==1?shoulder:flank)+offset;
            var heel=foot+offset+x*(r*(.43f*k+.39f*Cos(clock)))+Vector2.up*(.21f*r*Max(0,Sin(clock)));
            var joint=Vector2.Lerp(root,heel,.51f)+x*(k*.19f*r);
            l.Part(foot.y-l.Ground+offset.y);
            l.Line(root,joint,.21f*r,c.Base,a);
            l.Line(joint,heel,.134f*r,c.Mid,a);
            l.Spot(heel,.116f*r,c.Edge,a,false,.63f);
        }
        l.Part(foot.y-l.Ground);
        var tail=flank-x*r*(deer?.43f:1.19f)+y*r*.29f*Sin(t*7);
        Spine(l,flank,tail,Vector2.up*.31f*r,.096f*r,c,a);
        Spine(l,shoulder,flank,Vector2.up*r*.099f,.41f*r,c,a,false,.79f);
        Gloss(l,shoulder,.47f*r,.81f,c,a);
        var head=shoulder+x*r*.43f+Vector2.up*r*(deer?.44f:.21f);
        if(deer)
        {
            Antlers(l,head,Vector2.up,r*.43f,.71f,c,a);
            l.Picture(T.FawnFace,head,r*.86f,-.12f*x.x,a);
        }
        else RoaringHead(l,head,r*.59f,x.x,.33f,c,a);
    }

    /// <summary>兽语自喉底放出一声短啸。受力扇面和实兽应战分开。</summary>
    internal static void LowGrowl(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var jaw=p.At+p.X*.43f+Vector2.up*1.17f;
        RoaringHead(l,jaw,(p.Contents&1)==0?.79f:1.21f,p.X.x,Sin(PI*t),c,a);
        if(t<=0)return;
        float r=p.Scale*BeatShape.Wave(t,(p.Contents&4)!=0);
        float limit=Acos(Clamp(p.Section.x,-1,1));
        for(int j=0;j<3;j++)
        {
            float s=Max(.11f,r-j*.27f);
            Arc(l,p.At+Vector2.up*.71f,p.X*s,p.Y*s,-limit*(1-.09f*j),limit*(2-.18f*j),
                .139f-j*.029f,c,a*(1-.21f*j),false,true);
        }
    }

    /// <summary>短哨只向真的契兽所在处发出。没有契兽时停在近处的驯养动作。</summary>
    internal static void Whistle(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=p.At+Vector2.up*1.19f;
        Bone(l,q,q+p.X*.68f,.121f,c,a);
        if(p.Section.sqrMagnitude<.01f||t==0)return;
        var d=p.Section*Window(t,0,.73f);
        l.Part(d.y);
        Arc(l,q+d,p.X*.61f,p.Y*.61f,-.97f,1.94f,.086f,c,a);
        Glint(l,q+d,.25f,t,c,a);
    }

    /// <summary>通感在一双瞳孔间建立狭缝，明暗同时变化，不把兽身搬到空中。</summary>
    internal static void FoxMirror(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time;
        Trail(l,p,r*1.81f,.079f,c,a,.24f);
        for(int i=-1;i<=1;i+=2)
        {
            var q=p.At+p.Y*i*.53f;
            Pupil(l,q,Turn(p.X,i*.19f),.54f*r,.61f+.31f*Sin(9*t),-.33f*i,c,a,p.Behind);
            Facet(l,q-p.X*r*.43f,q+Vector2.up*r*.69f,p.Y*.21f,c,a,p.Behind);
        }
    }

    /// <summary>一息两心，哪一个受治，哪一个才从自己的脚点吐出热气。</summary>
    internal static void TwinHearts(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=-1;j<=1;j+=2)
        {
            var q=p.At+new Vector2(.79f*j,1.03f);
            float t=p.Time*8+j*.61f;
            var up=Vector2.up*(.41f+.16f*Sin(t));
            Leaf(l,q,q+up+Vector2.right*.31f*j,.31f,t,c,p.Working);
            Strand(l,q,p.At+Vector2.up*.77f,up*.39f,.061f,p.Time,.071f,c.Lit,p.Working);
        }
    }

    /// <summary>灵兽皮毛先压肩，再沿肋侧铺下，内层鳞片向下咬合。</summary>
    internal static void FurMantle(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?.47f*p.Phase:.47f+.53f*p.Phase,a=p.Working;
        var q=p.At+Vector2.up*1.21f;
        Scales(l,q,.74f,t,2,c,a);
        for(int j=-1;j<=1;j+=2)
        {
            var pad=q+new Vector2(j*(1.16f-.49f*t),.13f);
            l.Picture(T.PawBack,pad,.83f,j*.43f,a);
            for(int k=0;k<4;k++)
            {
                var root=pad+Vector2.right*(j*.12f*k);
                var end=root+new Vector2(j*(.17f+.13f*Sin(p.Time*6+k)),-.93f+.11f*k);
                Facet(l,root,end,Vector2.right*.13f,c,a);
            }
        }
    }

    /// <summary>借力先压肩，再把一掌爪风推过真刃所经的线。不唤出第二只灵兽。</summary>
    internal static void LowPounce(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        if(p.Section.sqrMagnitude>.001f)
        {
            for(int k=-1;k<=1;k++)
            {
                var offset=p.Y*(k*.34f);
                Spine(l,p.At+offset,p.At+p.Section+offset,Vector2.up*.26f,.079f,c,a,true);
            }
        }
        var palm=p.At+p.Section*Window(t,.26f,.57f)+Vector2.up*(.43f+.51f*Sin(PI*t));
        l.Part(palm.y-p.Ground-.61f);
        Paw(l,palm-p.X*.39f,p.X,1.19f,Sin(PI*t),t,c,a);
    }

    /// <summary>合灵时人身上托起鹿面，实兽得到护体后另行睁眼。</summary>
    internal static void SpiritAntlers(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working;
        var q=p.At+Vector2.up*(1.94f+.13f*Sin(p.Time*6));
        l.Part(.43f);
        Antlers(l,q,Vector2.up,1.19f,a,Pigment.Bronze,a);
        l.Picture(T.FawnFace,q,1.13f,0,a);
        for(int j=-1;j<=1;j+=2)
            Strand(l,q,p.At+Vector2.up*.66f,Vector2.right*j*.91f,.061f,p.Time,.092f,c.Lit,a);
    }

    /// <summary>四肢蹬地的兽影从阵心跑向外缘，推走的人另留真实落点。</summary>
    internal static void HuntingCircle(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Phase;
        int n=l.Detail>.39f?4:2;
        for(int i=0;i<n;i++)
        {
            var x=Ray(i*PI*2/n+p.Extrusion.x*.69f);
            var toe=p.At+x*r*(.16f+.73f*t);
            Gallop(l,toe,x,.83f,p.Time+i,c,p.Working*.81f,i%2==1);
        }
    }

    /// <summary>伏耳、逐鹿和群山应声最终合为百兽主座。座下留空，真正奔跑的契兽在地面行动。</summary>
    internal static void BeastTotem(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        var q=p.At+Vector2.up*(2.31f*r);
        l.Part(1.14f);
        if(p.Seed>1)Antlers(l,q,Vector2.up,r*.93f,a,c,a);
        if(p.Seed>=3)RoaringHead(l,q,r*1.38f,p.X.x,Sin(PI*p.Phase),c,a);
        else l.Picture(T.FawnFace,q,1.46f*r,.12f*Sin(7*p.Time),a);
        if(p.Seed==4)
            for(int j=-1;j<=1;j+=2)
                Gallop(l,p.At+new Vector2(1.71f*j,.91f)*r,Vector2.right*j,.89f*r,p.Time+j,c,a*.89f,j<0);
    }

    internal static void WildEyes(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=-1;j<=1;j+=2)
        {
            var q=p.At+new Vector2(j*.36f,1.43f+p.Phase*.17f);
            Pupil(l,q,Turn(Vector2.right,j*.27f),.26f,1-p.Phase,-j*.3f,c,1-p.Phase);
        }
    }

    internal static void PawPad(InkLines l,in InkPose p,in Pigment c)=>
        Paw(l,p.At,p.X,.78f,.73f,.17f,c,1-p.Phase,true);

    internal static void PetHeart(InkLines l,in InkPose p,in Pigment c)
    {
        var q=p.At+Vector2.up*(1+p.Phase);
        Arc(l,q,Vector2.right*.41f,Vector2.up*.32f,.16f,4.37f,.107f,c,1-p.Phase,false,true);
        Gloss(l,q,.24f*(1-p.Phase),.71f,c,1-p.Phase);
    }
}
