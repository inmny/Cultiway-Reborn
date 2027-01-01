using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>形体按动作分件。只消费在场快照，不读取人物和地图。</summary>
internal static partial class Brushwork
{
    /// <summary>细刃、剑脊与剑格独立，穗子随速度弯折。</summary>
    private static void Forge(InkLines l,Vector2 root,Vector2 tip,float r,float a,in Pigment c,float sway=0,bool rear=false)
    {
        var d=(tip-root).normalized;
        var n=Vector2.Perpendicular(d);
        var basePoint=root+d*r*.28f;
        var ridge=Vector2.Lerp(basePoint,tip,.68f);
        var cross=n*r*.19f;
        l.Line(root-d*r*.38f,basePoint,r*.18f,c.Edge,a,rear);
        l.Line(root-n*r*.46f,root+n*r*.46f,r*.19f,c.Base,a,rear);
        l.Line(root-n*r*.38f,root+n*r*.38f,.09f,"#eda942",a,rear);
        l.Face(root-cross,tip,root+cross,c.Edge,a,rear);
        l.Face(basePoint-cross*.83f,tip,root,c.Mid,a,rear);
        l.Face(basePoint+cross*.83f,tip,root,c.Lit,a,rear);
        l.Line(basePoint,ridge,.081f,c.Core,a,rear);
        l.Spot(root,r*.13f,c.Core,a,rear);
        if(Abs(sway)>.01f)
            Strand(l,root-d*r*.38f,root-d*r*1.16f+n*sway*.33f,n*sway*.18f,.03f,sway,.098f,"#b23a3e",a,rear);
    }

    /// <summary>御剑托住剑柄，向前引出长穗。</summary>
    internal static void Pilot(InkLines l,in InkPose p,in Pigment c)
    {
        var x=p.X;float r=p.Scale;
        float t=p.ActionAge<0?p.Phase:1;
        float angle=Sin(PI*t)*(.4f+p.Tension*.21f);
        var root=p.At-x*.63f*r;
        Forge(l,root,p.At+Turn(x,angle)*1.51f*r,r,p.Working,c,Sin(p.Time*13)+.1f,p.Behind);
        var sleeve=root-x*r*.89f;
        l.Line(sleeve,root,.084f,c.Core,p.Working*.72f,true);
        for(int j=-1;j<=1;j+=2)
        {
            var tail=sleeve-x*.86f+p.Y*(j*.41f);
            Strand(l,root,tail,p.Y*(j*.22f),.082f,p.Time*27,.111f,j>0?c.Lit:"#ffd479",p.Working,true);
        }
        l.Spot(new Vector2(p.At.x,p.Ground),.39f*r,c.Edge,p.Working*.55f,true,.41f);
    }

    /// <summary>灵光凝成两片镂空剑翼，刃心随加速拉长。</summary>
    internal static void Crystal(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        for(int j=-1;j<=1;j+=2)
        {
            var wing=p.At+(p.Y*j*(.58f-.29f*p.Phase)-p.X*.84f)*r;
            var tip=p.At+p.X*1.35f*r;
            l.Face(wing,p.At,tip,c.Mid,a*.62f,p.Behind);
            l.Line(wing,tip,.12f,c.Lit,a,p.Behind);
            l.Line(wing,p.At-p.X*r*1.65f,.074f,c.Core,a*.83f,true);
        }
        l.Spot(p.At,.24f*r,c.Core,a,p.Behind);
        l.Spot(new Vector2(p.At.x,p.Ground),r*.26f,c.Edge,a*.58f,true,.46f);
    }

    /// <summary>匣盖向两侧分开，剑脊从缝隙中露出再归鞘。</summary>
    internal static void Scabbard(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?p.Phase:1-Window(p.Phase,.42f,1);
        var x=new Vector2(-.36f,1).normalized;
        var y=Vector2.Perpendicular(x);
        var q=p.At+Vector2.right*.86f;
        Forge(l,q+x*(.36f+t),q+x*(1.68f+t),.89f,p.Working,c);
        for(int j=-1;j<=1;j+=2)
        {
            var d=q+y*(j*.14f);
            var v=d+x*1.83f+y*(j*.34f*t);
            l.Between(T.Lacquer,d,v,.46f,p.Working);
            l.Line(d,v,.085f,"#e7ad55",p.Working);
            l.Picture(T.BrassJoint,Vector2.Lerp(d,v,.74f),.32f,0,p.Working);
        }
    }

    /// <summary>前沿低掠，两股水线从中脊剖开，苇叶留在锋后。</summary>
    internal static void Skim(InkLines l,in InkPose p,in Pigment c)
    {
        var arc=new FrontArc(p);
        float a=p.Working;
        var head=arc.Point(.5f,0,.14f);
        for(int j=-1;j<=1;j+=2)
        {
            var last=head;
            for(int i=1;i<=12;i++)
            {
                float t=i/12f;
                var q=arc.Point(.5f+.5f*j*t,0,.14f);
                l.Line(last,q,.13f,c.Core,a,true);
                var trail=q-p.X*t*1.36f;
                l.Face(last,q,trail,c.Lit,a*.56f,true);
                if(i%3==0)l.Between(T.Drop,trail,q,.16f,a,rear:true);
                last=q;
            }
        }
        Forge(l,head-p.X*1.45f,head,.57f,a,c);
    }

    /// <summary>剑气前薄后厚，片片锋面搭接，外沿始终贴住伤害线。</summary>
    internal static void Scales(InkLines l,in InkPose p,in Pigment c)
    {
        var arc=new FrontArc(p);
        for(int i=0;i<arc.Count;i++)
        {
            float u=i/(float)arc.Count,v=(i+1f)/arc.Count;
            var a=arc.Point(u);var b=arc.Point(v);
            var tail=arc.Point(u,-Min(arc.Radius*.57f,.4f+.61f*Sin(u*PI)));
            l.Face(a,b,tail,i%2==0?c.Mid:c.Base,p.Working);
            l.Line(a,b,.143f,c.Core,p.Working);
            if(i%3==1)l.Line(tail,b,.097f,c.Lit,p.Working);
        }
    }

    /// <summary>燕翼从实体剑身后掠，在每个低点划开一对掠痕。</summary>
    internal static void Swallow(InkLines l,in InkPose p,in Pigment c)
    {
        float r=Clamp(p.Scale*2,.58f,1.26f);
        var root=p.At-p.X*r;
        Forge(l,root,p.At+p.X*r,r,p.Working,c,Sin(p.Time*17));
        float skim=Pow(Abs(Cos(3*PI*p.Phase)),5);
        for(int j=-1;j<=1;j+=2)
        {
            var end=root+(p.Y.normalized*(j*.54f)-p.X*.57f)*r;
            l.Face(p.At,root,end,c.Lit,p.Working*.81f);
            l.Line(new(p.At.x,p.Ground),new(end.x,p.Ground+end.y-p.At.y),.113f,c.Core,skim*p.Working,true);
        }
    }

    /// <summary>祭剑前只有剑心，支付后才有各自独立的碎锋。</summary>
    internal static void Splinter(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge<0)
        {
            if(p.Seed!=0)return;
            Forge(l,p.At-Vector2.up*.63f,p.At+Vector2.up*1.63f,1.36f,p.Working,c);
            for(int i=0;i<5;i++)
                l.Line(p.At+new Vector2(-.22f,i*.22f),p.At+new Vector2(.18f,.16f+i*.22f),.095f,"#ff503b",p.Working);
            return;
        }
        var n=Turn(p.X,Sin(p.Time*16+p.Seed)*.45f);
        var side=Vector2.Perpendicular(n);
        var tip=p.At+n*.95f;
        l.Face(p.At-n*.57f,tip,p.At+side*.41f,c.Edge,p.Working);
        l.Line(p.At+side*.41f,tip,.13f,c.Lit,p.Working);
        l.Line(p.At-n*1.42f,p.At,.17f,"#ff563d",p.Working);
        l.Picture(T.ShardViolet,p.At,.57f,p.Time*6,p.Working);
    }

    /// <summary>阵内的剑斜入土中，剑首间系一段有效的封路。</summary>
    internal static void Stockade(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        for(int i=0;i<b.Total;i++)
        {
            if(!b.Live(i)&&i!=b.Landed)continue;
            var q=b.Foot(i);var n=b.Normal(i);
            float h=b.Live(i)?0:1.86f*(1-b.T*b.T);
            var tip=q+Vector2.up*h;
            l.Part(q.y-p.At.y);
            l.Spot(q,b.Size,c.Edge,.58f*b.A,true,.38f);
            var guard=tip+Vector2.up*(1.92f+b.Press(i)*.32f)+n*.59f;
            var hilt=guard+(guard-tip).normalized*.66f;
            l.Between(T.NightBlade,hilt,tip,b.Size*1.69f,b.A);
            Forge(l,guard,tip,b.Size*2.21f,b.A,Pigment.Steel,.26f);
            l.Picture(T.BrassJoint,guard,.34f,0,b.A);
            if(!b.Live(i))continue;
            b.Edge(l,i,c.Lit);
            Strand(l,q-b.Bar(i)+Vector2.up,q+b.Bar(i)+Vector2.up,Vector2.down*.28f,.05f,p.Time*6,.111f,c.Core,b.A);
        }
    }

    /// <summary>剑冢从泥土间分批挺起，长短残刃沿各自地脚交错。</summary>
    internal static void Barrow(InkLines l,in InkPose p,in Pigment c)
    {
        for(int i=0;i<13;i++)
        {
            var d=Ray(i*2.4f+p.Seed)*p.Scale*Sqrt((i+.5f)/13);
            var q=p.At+d;
            float u=Window(p.Extrusion.x+p.Phase,.16f*i,.16f*i+.72f);
            l.Part(d.y);
            l.Spot(q,.43f,c.Edge,p.Working*.61f,true,.51f);
            var root=q+Turn(Vector2.up,Sin(i*7)*.54f)*u*(1.25f+.68f*Cos(i*3));
            if(u>.04f)
            {
                var hilt=root+(root-q).normalized*.49f;
                l.Between(i%2==0?T.NightBlade:T.Sword,hilt,q,.54f,p.Working);
                Forge(l,root,q,.86f,p.Working,Pigment.Steel);
            }
            if(u>0&&u<1)l.Picture(T.Crag,q,.48f,u,p.Working);
        }
    }

    /// <summary>引剑以剑格挂住灵索，牵动后才收紧。</summary>
    internal static void Hook(InkLines l,in InkPose p,in Pigment c)
    {
        var root=p.At+Vector2.up*.64f;
        float s=p.Extrusion.y>0?Window(p.Phase,.37f,.93f):0;
        var tip=root+(p.Section.sqrMagnitude>.03f?p.Section*(1-.33f*s):p.X*.95f);
        Strand(l,root,tip,p.Y*Sin(s*PI)*.41f,.062f,p.Time*20,.112f,c.Lit,p.Working);
        Forge(l,tip-p.X*.82f,tip,.98f,p.Working,c,.44f);
        l.Between(T.HookNail,tip,tip+p.Y*.51f,.41f,p.Working);
    }

    /// <summary>御剑凌虚以实际脚点承剑，两侧剑穗滞后。</summary>
    internal static void Surf(InkLines l,in InkPose p,in Pigment c)
    {
        var x=p.X;var q=p.At+Vector2.up*.11f;
        l.Between(T.NightBlade,q-x*1.79f,q+x*1.78f,1.07f,p.Working,rear:true);
        Forge(l,q-x*1.34f,q+x*1.75f,1.26f,p.Working,c,Sin(p.Time*13),true);
        for(int j=-1;j<=1;j+=2)
            Strand(l,q-x*1.2f,q-x*2.7f+p.Y*(j*.45f),p.Y*.22f*j,.12f,p.Time*18,.09f,c.Lit,p.Working,true);
    }
}
