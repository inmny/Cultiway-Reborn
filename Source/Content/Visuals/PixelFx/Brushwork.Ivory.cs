using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>獠牙由颚根合入，近身撕咬、锁喉停留、咬骨与追索有各自的有效接触过程。</summary>
internal static partial class Brushwork
{
    /// <summary>颚由后臼齿、犬齿到门牙分别长出，长牙从颚缘向内卷，闭口仍留错牙的空隙。</summary>
    private static void Jaw(InkLines l,Vector2 hinge,Vector2 x,float r,float gap,float fang,int count,
        in Pigment c,float a,bool rear=false)
    {
        var y=Vector2.Perpendicular(x);
        var forward=x*r;
        for(int j=-1;j<=1;j+=2)
        {
            var root=hinge+y*(j*.19f*r);
            var jaw=root+forward*.87f+y*j*gap*r;
            var bow=y*j*(.19f+.13f*gap)*r;
            Spine(l,root,jaw,bow,.16f*r,Pigment.Rock,a,rear,.61f);
            for(int k=1;k<=count;k++)
            {
                float u=(k-(j==1?.14f:.36f))/count;
                var baseAt=Vector2.Lerp(root,jaw,u)+bow*(4*u*(1-u));
                float length=(k==count-1?fang:.19f+.079f*Sin(k))*r;
                var tip=baseAt-y*j*length+x*(.091f*r);
                Spine(l,baseAt,tip,x*(.091f*r),k==count-1?.127f*r:.083f*r,c,a,rear);
            }
            Gloss(l,root,.19f*r,.89f,c,a,rear);
        }
    }

    /// <summary>扑咬时上下颚先探，最深一口合在实锋处。吸回的血量交给原疗效。</summary>
    internal static void DeepBite(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,r=(p.Contents&1)==0?1.07f:1.51f;
        var end=Joint(p);
        var x=(end-p.At).normalized;
        var hinge=end-x*.73f*r+Vector2.up*.91f;
        l.Part(end.y-p.Ground);
        var root=p.At+Vector2.up*.81f;
        Spine(l,root,hinge,Vector2.up*.19f,.31f*r,c,p.Working,false,.81f);
        float gape=.09f+.57f*(1-Window(t,.19f,.46f))+.23f*Window(t,.61f,.83f);
        Jaw(l,hinge,x,r,gape,.49f,4,Pigment.Bronze,p.Working);
    }

    /// <summary>锁喉留两根长牙。咬合后保持一拍，血光与治疗都不从锁喉动作借出。</summary>
    internal static void LockingTeeth(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=Joint(p)+Vector2.up*1.17f;
        var d=(q-p.At-Vector2.up*1.17f).normalized;var y=Vector2.Perpendicular(d);
        float close=Window(t,.29f,.47f)*(1-Window(t,.69f,.89f));
        for(int i=-1;i<=1;i+=2)
        {
            var root=q-d*.43f+y*(i*(1.09f-.47f*close));
            var tip=q+d*.24f+y*(i*(.61f-.57f*close));
            Spine(l,root,tip,d*.34f,.19f,c,a);
            Gloss(l,root,.27f,.81f,Pigment.Rock,a);
        }
        if(close>.69f)l.Line(q-y*.31f,q+y*.31f,.116f,c.Lit,a);
    }

    /// <summary>吞口先开后收。只有伤害和击杀系统能领取精华，此处只卷走气流。</summary>
    internal static void ThroatVortex(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var joint=Joint(p);
        var x=(joint-p.At).normalized;var y=Vector2.Perpendicular(x);
        var hole=joint+Vector2.up*.81f;
        float gape=.23f+Sin(PI*t)*.53f;
        l.Part(joint.y-p.Ground);
        l.Spot(hole,gape,c.Edge,.73f*a,false,.87f);
        for(int i=0;i<3;i++)
        {
            float turn=t*6.26f+2.094f*i;
            Arc(l,hole,x*gape,y*gape*.81f,turn,-1.63f,.11f,c,a,false,true);
        }
        Jaw(l,hole-x*.73f,x,1.16f,.71f*(1-Window(t,.41f,.64f)),.53f,5,Pigment.Rock,a);
    }

    /// <summary>两排磨齿从上下合拢，厚臼齿先压，细齿随后咬进。</summary>
    internal static void JawCrusher(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=Joint(p)+Vector2.up*.81f;
        float open=1-Window(t,.26f,.52f)+.41f*Window(t,.67f,.91f);
        for(int j=-1;j<=1;j+=2)
        {
            var rail=q+Vector2.up*(j*(.39f+open*.69f));
            var x=new Vector2(.89f,.13f*p.X.x);
            Bone(l,rail-x,rail+x,.21f,Pigment.Rock,a);
            for(int i=-2;i<=2;i++)
            {
                var molar=rail+x*(i*.38f+j*.057f);
                Slab(l,molar,Vector2.right*.134f,Vector2.up*.079f,Vector2.down*(j*(.43f-.071f*Abs(i))),c,a);
            }
        }
        if(t>.41f&&t<.69f)Glint(l,q,.47f,t,c,a);
    }

    /// <summary>龇牙的气浪是实际沿地面推进的扇，身后的空处没有威压。</summary>
    internal static void Snarl(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var root=p.At+Vector2.up*.94f;
        Jaw(l,root,p.X,1.21f,.39f+.27f*Sin(PI*t),.73f,3,c,a);
        if(p.ActionAge<0)return;
        float r=p.Scale*BeatShape.Wave(t,(p.Contents&4)!=0);
        float half=Acos(Clamp(p.Section.x,-1,1));
        Arc(l,root,p.X*r,p.Y*r,-half,half*2,.23f,c,a,false,true);
        for(int j=-2;j<=2;j++)
        {
            var q=root+Turn(p.X,half*.47f*j)*r;
            var d=Turn(p.X,.27f*j);
            Facet(l,q-d*.47f,q+d*.31f,Vector2.Perpendicular(d)*.14f,c,a);
        }
    }

    /// <summary>嗅血由鼻翼吸气，几缕细烟从实际搜寻范围回拢。</summary>
    internal static void FollowBreath(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working;
        var nose=p.At+Vector2.up*.97f+p.X*.53f;
        Gloss(l,nose,.39f,.64f,c,a);
        for(int j=-1;j<=1;j+=2)l.Spot(nose+Vector2.right*.16f*j,.091f,c.Edge,a);
        if(p.ActionAge<0)return;
        float t=p.Phase,half=Acos(Clamp(p.Section.x,-1,1));
        float r=(1-BeatShape.Wave(t,(p.Contents&4)!=0))*p.Scale;
        for(int i=-3;i<=3;i++)
        {
            var dir=Turn(p.X,.31f*i*half);
            var q=nose+dir*r;
            var end=q+dir*Min(1.37f,p.Scale-r);
            Strand(l,q,end,p.Y*(.29f*Sin(7*t+i)),.093f,p.Time,.096f,c.Lit,a);
            l.Spot(q,.096f,c.Core,a);
        }
    }

    /// <summary>交错獠牙从挡面下缘朝内卷。斜向受力时只有撞到的长牙后仰。</summary>
    internal static void TuskFence(InkLines l,in InkPose p,in Pigment c)
    {
        float h=p.Y.magnitude,a=Clamp01(h*2);
        var normal=Vector2.Perpendicular(p.X.normalized);
        for(int j=-1;j<=1;j+=2)
        {
            var d=p.X*j*.91f;
            var root=p.At+d;
            var dent=p.Working*Clamp01(1-(p.Section-d).magnitude*.39f);
            l.Part(d.y);
            Shade(l,root,.57f,a);
            Spine(l,root,p.At-d*.26f+p.Y+normal*.43f*dent,d*.34f+p.Y*.21f,.34f,c,a);
            for(int k=1;k<=3;k++)
            {
                var tooth=p.At+d*(1-.24f*k);
                Spine(l,tooth,tooth+p.Y*(.71f-.11f*k)-d*.13f,d*.09f,.17f,c,a);
            }
        }
    }

    /// <summary>地口逐次收缩。臼齿植在暗穴边缘，山石碎屑随向心力滚进。</summary>
    internal static void StoneJaws(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Phase,a=p.Working;
        l.Spot(p.At,r*.86f,c.Edge,a*.57f,true,.81f);
        for(int i=0;i<12;i++)
        {
            var d=Oval(i*.524f,.83f);
            var root=p.At+d*r*.89f;
            var tip=root-d*(.21f*r+.31f*t)+Vector2.up*(.34f+.47f*Sin(PI*t));
            l.Part(root.y-p.Ground);
            Spine(l,root,tip,Vector2.Perpendicular(d)*.13f,.23f,Pigment.Rock,a);
            if(i%3==0)l.Picture(T.Crag,p.At+d*(r*.69f*(1-t)),r*.23f,t*3,a*(1-t),true);
        }
    }

    /// <summary>吞山兽口从最初双獠长出完整颚弓。山影退到齿后，巨齿总跟着实际开合。</summary>
    internal static void MountainEater(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Phase;
        var q=p.At+Vector2.up*r*1.81f;
        l.Part(r);
        if(p.Seed==4)
        {
            PaintedHill(l,q-Vector2.up*.31f,r*(1.31f-.61f*t),p.Time,a,1,true);
            RoaringHead(l,q+Vector2.up*.63f*r,1.63f*r,p.X.x,Sin(PI*t),c,a);
        }
        else if(p.Seed==1)
        {
            for(int j=-1;j<=1;j+=2)
            {
                var baseAt=q+Vector2.up*j*r*(.87f-.37f*t);
                var tip=baseAt+new Vector2(.31f,-j*.71f)*r;
                Spine(l,baseAt,tip,Vector2.right*r*.17f,.239f*r,c,a);
            }
        }
        else
        {
            float bite=p.Seed==2?Window(t,.06f,.77f):.5f-.5f*Cos(4*PI*t);
            Jaw(l,q-Vector2.right*r*.61f,Vector2.right,r*(.97f+p.Seed*.31f),.51f*(1-bite),.51f,3+p.Seed,c,a);
            if(p.Seed==3)Strand(l,q,q+Vector2.right*r*.93f,Vector2.up*.17f,.09f,p.Time,.13f,Blood.Lit,bite*a);
        }
    }
}
