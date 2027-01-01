using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>形体按动作分件。只消费在场快照，不读取人物和地图。</summary>
internal static partial class Brushwork
{
    /// <summary>前沿半角、半径、行进与折返从碰撞那一拍取。只在厚度内作材质扰动。</summary>
    private readonly struct FrontArc
    {
        internal readonly Vector2 Centre,Axis;
        internal readonly float Radius,Half;
        internal readonly int Count;
        internal FrontArc(in InkPose p)
        {
            Centre=p.At;
            Axis=p.X.normalized;
            float u=BeatShape.Wave(p.Phase,(p.Contents&4)!=0);
            Radius=p.ActionAge<0?.74f:p.Scale*(p.Section.y>0?1-u:u);
            Half=Acos(Clamp(p.Section.x,-1,1));
            Count=Clamp(CeilToInt(Radius*Half*3.3f),16,52);
        }
        internal Vector2 Normal(float u)=>Turn(Axis,(2*u-1)*Half);
        internal Vector2 Point(float u,float extra=0,float h=.42f)=>Centre+Normal(u)*(Radius+extra)+Vector2.up*h;
    }

    /// <summary>漆木琴床与徽点。压弦时琴身略向怀中倾斜。</summary>
    private static void Bridge(InkLines l,in InkPose p,in Pigment c,float load)
    {
        var q=p.At+p.X*.46f+Vector2.up*.54f;
        var v=new Vector2(1.17f+.12f*p.Tension,.14f*p.X.y+.13f*load);
        l.Between(T.Lacquer,q-v,q+v,.58f,p.Working);
        for(int j=-1;j<=1;j++)
        {
            var root=q+Vector2.up*(j*.119f+.08f);
            Strand(l,root-v*.87f,root+v*.87f,Vector2.up*load*(j==0?.58f:.05f),.044f,p.Time*37+j,.067f,
                j==0?c.Core:c.Lit,p.Working);
            l.Spot(root+v*.88f,.084f,"#f8c675",p.Working);
        }
    }

    /// <summary>摘一根弦，起伏的波腹与固定波节沿真实弧传播。</summary>
    internal static void Pluck(InkLines l,in InkPose p,in Pigment c)
    {
        float load=p.ActionAge<0?p.Phase*(.74f+.24f*p.Tension):Sin(p.Phase*31)*Exp(-p.Phase*5);
        Bridge(l,p,c,load);
        if(p.ActionAge<0)return;
        var wave=new FrontArc(p);
        var prev=wave.Point(0);
        int nodes=(p.Contents&1)!=0?9:5;
        // 这里只画当前这道音波。交错的乱军弦由落阵的那一招自持，落空和中断也不会提前露面。
        for(int i=1;i<=wave.Count;i++)
        {
            float f=i/(float)wave.Count;
            float z=Sin(f*nodes*PI)*Sin(p.Time*19+f*4);
            var x=wave.Point(f,0,.42f);
            // 波腹从承力弦上分出又合拢，固定波节不偏离实际波面。
            var peak=x+wave.Normal(f)*(.46f*z);
            var oldF=(i-1f)/wave.Count;
            var oldPeak=prev+wave.Normal(oldF)*(.46f*Sin(oldF*nodes*PI)*Sin(p.Time*19+oldF*4));
            l.Line(oldPeak,peak,.121f,c.Lit,p.Working*.89f);
            if(Abs(z)>.34f)l.Face(prev,x,peak,c.Mid,p.Working*.5f);
            l.Line(prev,x,.165f,c.Base,p.Working*.89f);
            l.Line(prev,x,.079f,c.Core,p.Working);
            if(i%4==0)l.Spot(x,.105f,c.Fleck,p.Working);
            prev=x;
        }
    }

    /// <summary>绷到极致后扇面开锋。窄三角由两翼向正中变长。</summary>
    internal static void Shear(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge<0){Bridge(l,p,c,-p.Phase);return;}
        var wave=new FrontArc(p);
        for(int i=0;i<5;i++)
        {
            float u=i/5f,v=u+.2f;
            var tip=wave.Point((u+v)*.5f,.08f);
            float d=.18f+Min(.95f,wave.Radius*.33f)*Sin(PI*(u+v)*.5f);
            var left=wave.Point(u,-d);
            var right=wave.Point(v,-d*.58f);
            var heel=Vector2.Lerp(left,right,.5f);
            l.Face(left,tip,heel,c.Mid,p.Working*.48f);
            Strand(l,left,right,wave.Normal(u)*.12f,.058f,p.Time*29,.081f,c.Lit,p.Working);
            l.Between(T.Ivory,heel,tip,.22f,p.Working);
            l.Line(left,tip,.083f,c.Core,p.Working);
            l.Line(tip,right,.131f,c.Lit,p.Working);
            l.Line(left,wave.Point(u,-d*1.48f),.076f,c.Lit,p.Working*.66f);
        }
    }

    /// <summary>余音在上一拍经过的地方留弦，第二次由弦端自行复振。</summary>
    internal static void Harmonic(InkLines l,in InkPose p,in Pigment c)
    {
        bool answer=p.Extrusion.x>0;
        if(!answer)Bridge(l,p,c,p.ActionAge<0?p.Phase:0);
        if(p.ActionAge<0)return;
        var wave=new FrontArc(p);
        int count=wave.Half>2?12:7;
        for(int i=0;i<count;i++)
        {
            float u=(i+.5f)/count;
            float h=answer?1.68f:1.06f;
            var q=wave.Point(u,0,.13f);
            var far=q+Vector2.up*h;
            l.Spot(q,.16f,c.Edge,.83f*p.Working,true,.47f);
            Strand(l,q,far,Vector2.right*(.18f*Sin(i+p.Time*16)),.06f,p.Time*19,.09f,c.Core,p.Working);
            l.Spot(far,.164f,"#ffd799",p.Working);
            l.Between(T.Lacquer,q-Vector2.right*.32f,q+Vector2.right*.32f,.22f,p.Working);
            l.Picture(T.BrassJoint,far,.38f,Sin(p.Time*7+i)*.67f,p.Working);
            var along=wave.Point((i+1.5f)/count,0,.12f);
            if(i+1<count || wave.Half>=PI-.01f)
                l.Line(q,along,.093f,c.Lit,p.Working,true);
            if(answer)
            {
                var old=wave.Point(u,p.Scale-wave.Radius,.23f);
                l.Line(old,old+Vector2.up*h,.08f,c.Lit,(1-p.Phase)*p.Working*.55f,true);
            }
        }
    }

    /// <summary>真实失神处浮起半透明的人形余魄，颈、肩与散摆有不同的延迟。</summary>
    internal static void Wisp(InkLines l,in InkPose p,in Pigment c)
    {
        float u=p.Phase,r=p.Scale,a=Sin(PI*u);
        var q=p.At+Vector2.up*(.81f+r*u*1.42f)+p.X*(.67f*r*a);
        l.Spot(q,r*.32f,c.Core,a*.88f);
        l.Spot(q+Vector2.right*.09f,.21f*r,c.Mid,a*.71f);
        for(int j=-1;j<=1;j+=2)
        {
            var arm=q+new Vector2(.46f*j,-.55f)*r;
            l.Face(q,arm,p.At,c.Lit,.63f*a);
            Strand(l,arm,p.At,Vector2.right*j*.23f,.13f,7*u,.093f,c.Core,a);
        }
    }

    /// <summary>不协和弦在落区内分组相错，短促弹振跟着落拍复起。</summary>
    internal static void Discord(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        for(int i=0;i<6;i++)
        {
            var x=Ray(i*.51f+.38f*p.Extrusion.x);
            var from=p.At+x*r;
            var end=p.At+Turn(x,PI-.47f)*r;
            var axis=Vector2.Perpendicular(x);
            var lift=Vector2.up*(.73f+.29f*Sin(i+p.Time*7));
            l.Part(from.y-p.At.y);
            l.Between(T.Lacquer,from,from+lift,.59f,a);
            l.Between(T.Lacquer,from+lift-axis*.39f,from+lift+axis*.39f,.49f,a);
            l.Picture(T.BrassJoint,from+lift,.31f,t,a);
            l.Part(end.y-p.At.y);
            l.Between(T.Lacquer,end,end+Vector2.up*.55f,.43f,a);
            l.Picture(T.BrassJoint,end+Vector2.up*.39f,.28f,t,a);
            l.Part(0);
            Strand(l,from+lift,end+Vector2.up*.28f,Vector2.up*Sin(t*10+i)*.47f,
                .19f*(1-p.Phase),t*22+i,.093f,i%2==0?"#fbc268":"#86eceb",a);
        }
    }

    /// <summary>结从中央向外解开，净下来的琴弦垂落。</summary>
    internal static void Unravel(InkLines l,in InkPose p,in Pigment c)
    {
        float u=p.ActionAge<0?0:p.Phase;
        for(int i=0;i<4;i++)
        {
            float x=(i-1.5f)*.31f;
            var q=p.At+p.Section+new Vector2(x*(1+u),.12f+u*.74f);
            Strand(l,q,q+new Vector2(-x*.57f,1.72f),Vector2.right*(.92f*Sin(i*2+p.Time*6)*(1-u)),
                (1-u)*.29f,p.Time*7,.102f,c.Core,p.Working);
            l.Picture(T.Drop,q+Vector2.up*(1.7f*u),.46f,0,p.Working);
        }
    }

    /// <summary>两端各架琴码，能量沿绷紧的同一根弦传到受益者。</summary>
    internal static void Duet(InkLines l,in InkPose p,in Pigment c)
    {
        var v=p.At+Vector2.up*.64f;
        var q=v+p.Section;
        if(p.Section.sqrMagnitude<.05f){v-=Vector2.right;q+=Vector2.right;}
        for(int j=-1;j<=1;j++)
        {
            var d=Vector2.up*(.19f*j);
            Strand(l,v+d,q+d,Vector2.up*(.52f*j),.12f,p.Time*27,.082f,j==0?c.Core:c.Lit,p.Working);
        }
        l.Picture(T.Lacquer,v,.91f,1.44f,p.Working);
        l.Picture(T.Lacquer,q,.91f,-1.44f,p.Working);
        l.Spot(Vector2.Lerp(v,q,p.Phase),.18f,"#ffcc77",p.Working);
    }

    /// <summary>足底压下长弦，每个支点弹回后留短余震。</summary>
    internal static void StringStep(InkLines l,in InkPose p,in Pigment c)
    {
        for(int i=0;i<4;i++)
        {
            var q=p.At-p.X*(i*.58f);
            var n=p.Y*(1.18f+.12f*i);
            float t=p.Time*23-i*2;
            Strand(l,q-n,q+n,Vector2.up*(-.26f*Cos(t)),.06f,t,.102f,c.Lit,p.Working*(1-.2f*i),true);
            l.Spot(q+n,.118f,c.Core,p.Working,true);
        }
    }
}
