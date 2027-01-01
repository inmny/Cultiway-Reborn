using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>引火的打石、焚身的代价和灰烬的余热各依不同的时点。</summary>
internal static partial class Brushwork
{
    /// <summary>火星带一小段尚在燃烧的炭尾，按高低不同的弧度洒落。</summary>
    private static void Embers(InkLines l,Vector2 from,Vector2 ahead,float spread,float lift,
        int count,float clock,in Pigment c,float a,bool back=false)
    {
        var side=Vector2.Perpendicular(ahead);
        for(int j=0;j<count;j++)
        {
            float v=Repeat(clock+.618f*j,1);
            float tilt=Sin(j*4.11f+1)*spread;
            var q=from+(ahead+side*tilt)*v+Vector2.up*(lift*v*(1.55f-v*1.74f));
            var speed=ahead+side*tilt+Vector2.up*lift*(1.55f-3.48f*v);
            l.Line(q-speed*.13f,q,.087f,j%2==0?c.Lit:c.Mid,a*(1-v*v),back);
            l.Spot(q,.064f,c.Core,a*(1-v),back);
        }
    }

    /// <summary>火球握拳时包炭，打开后薄壳分作两半退入掌缘。</summary>
    internal static void CinderPalm(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        for(int j=-1;j<=1;j+=2)
        {
            float f=(.29f+.25f*(1-m.Open)+.69f*m.Out);
            var at=m.Hand+m.Y*(j*f);
            Arc(l,at,m.X*.49f,m.Y*.27f,0,PI*j,.129f,c,m.Amplitude);
            Embers(l,at,-m.X*.67f,.33f,1.2f,3,m.Angle*1.72f,c,m.Amplitude);
        }
    }

    /// <summary>火蛇保留会逐节传力的鳞身。背焰依次沿蛇行真迹灭去。</summary>
    internal static void CoalAdder(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path!=null)
            for(int j=4;j>=1;j--)
            {
                var point=p.Path.Behind(j*.71f*p.Scale,out float left);
                if(left>.02f)continue;
                l.Part(point.y-p.Ground);
                var q=InkPose.Project(point);
                float yaw=.56f*Sin(8*p.Time-j);
                var d=Turn((-p.X+Vector2.up*.56f).normalized,yaw);
                Blaze(l,q,d,p.Scale*(.86f-.087f*j),p.Time-.041f*j,c,p.Working*(1-j*.13f),p.Behind);
            }
        l.Part(0);
        CoilInk.Serpent(l,p,c);
    }

    /// <summary>随实际壁宽布炭槽。受击位置的火舌向两边让出，下层仍有灼热的横梁。</summary>
    internal static void Braziers(InkLines l,in InkPose p,in Pigment c)
    {
        int slots=Clamp(CeilToInt(p.X.magnitude*2.66f),4,16);
        float h=p.Y.magnitude,a=Clamp01(1.79f*h);
        var x=p.X/slots;
        var normal=Vector2.Perpendicular(p.X.normalized);
        float dent=Vector2.Dot(p.Section,p.X)/Max(.001f,p.X.sqrMagnitude);
        for(int j=0;j<slots;j++)
        {
            float f=(j+.5f)*2/slots-1;
            var toe=p.At+p.X*f;
            float near=Exp(-26*(f-dent)*(f-dent))*p.Working;
            var slant=(Sign(f-dent)*near+.13f*Sin(5*p.Time+j*1.13f))*x.normalized;
            l.Part(toe.y-p.Ground);
            Slab(l,toe,x,normal*p.Scale,Vector2.up*Min(.25f,h*.34f),Pigment.Rock,a);
            var root=toe+Vector2.up*.17f;
            l.Line(root-x,root+x,.139f,c.Lit,a);
            var high=root+p.Y*(.73f+.14f*Sin(p.Time*11+j)-.39f*near)+slant;
            l.Face(root-x,high,root+x,c.Base,a*.84f);
            l.Face(root-.61f*x,Vector2.Lerp(root,high,.67f),root+.81f*x,c.Mid,a);
            Spine(l,root,high,x*(.37f*Cos(8*p.Time-j)),.29f,c,a,false,.11f);
            if((j&1)==0||near>.13f)
                Embers(l,high,normal*(.39f+.69f*near),.41f,1.37f,3,p.Time+j*.411f,c,a);
        }
    }

    /// <summary>余焰沿确实灼烧的格子留火舌，冷却从炭心开始。</summary>
    internal static void BoneCoals(InkLines l,in InkPose p,in Pigment c)
    {
        float phase=p.Time+p.Seed%13*.21f;
        var x=Oval(phase,.67f);
        l.Spot(p.At,.31f,c.Edge,p.Working*.51f,true,.57f);
        l.Line(p.At-x*.26f,p.At+x*.23f,.16f,c.Mid,p.Working,true);
        if(p.ActionAge<0)return;
        float r=(.37f+.11f*Cos(phase*9))*p.Scale;
        Blaze(l,p.At,new Vector2(Sin(phase*7)*.34f,1),r,phase,c,p.Working);
        if((p.Seed&1)==0)Embers(l,p.At,x*.23f,.41f,1.46f,2,phase,c,p.Working);
    }

    /// <summary>引火先打石取星。触及湿物没有点燃回执，火绒随手退去。</summary>
    internal static void SteelAndFlint(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        var q=m.Hand-p.X*.19f;
        Slab(l,q,new(.27f,.061f),new(-.13f,.12f),Vector2.up*.24f,Pigment.Rock,m.Amplitude);
        var edge=m.Hand+p.X*(m.Open-.67f)+Vector2.up*(.73f-.52f*Sin(m.Open*PI*.74f));
        l.Line(edge,edge+p.Y*.41f,.138f,Pigment.Steel.Lit,m.Amplitude);
        if(m.Open>.63f)Embers(l,q+Vector2.up*.27f,p.X*1.46f,.53f,1.39f,7,m.Angle,c,m.Amplitude);
    }

    /// <summary>烘滩以铁扇贴近地面，两次扇风后热浪才爬上沙岸。</summary>
    internal static void SearingFan(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.13f,-.21f,.77f);
        float u=m.Open+m.Out;
        var d=Turn(m.X,Sin(u*6.8f)*.54f);
        for(int i=-2;i<=2;i++)
        {
            var edge=m.Hand+Turn(d,i*(.117f+.31f*m.Open))*(.97f-.069f*Abs(i));
            Feather(l,m.Hand,edge,.251f*m.Size,.37f,c,m.Amplitude);
        }
    }

    /// <summary>暖息只烘手心的一点温火，双掌围住它，解除寒意才有雾散。</summary>
    internal static void CuppedFlame(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        for(int j=-1;j<=1;j+=2)
        {
            var at=m.Hand+Vector2.right*j*(.39f+.21f*m.Out);
            Leaf(l,at,at+new Vector2(-j*.21f,.67f*m.Open),.21f,.31f*j,c,m.Amplitude);
        }
        Blaze(l,m.Hand,Vector2.up,.27f+.26f*m.Open,m.Angle,c,m.Amplitude);
    }

    /// <summary>吐焰取气时胸腹微明。离口后热流拖向出手方向。</summary>
    internal static void BreathValve(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        var mouth=p.At+Vector2.up*1.31f+p.X*.29f;
        var heart=p.At+Vector2.up*.63f;
        var q=Vector2.Lerp(heart,mouth,m.Open*m.Open);
        for(int j=-1;j<=1;j+=2)
            Spine(l,heart+Vector2.right*j*.37f,mouth,Vector2.right*j*(.27f-.19f*m.Open),
                .108f,c,m.Amplitude);
        Gloss(l,q,.19f+.17f*m.Open,.77f,c,m.Amplitude);
        if(m.Out>0)Embers(l,mouth,p.X*1.89f,.57f,.77f,7,m.Out,c,m.Amplitude);
    }

    /// <summary>焰环先从腰后的左右两根红绦抽开，交错外翻。</summary>
    internal static void DoubleSash(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        for(int j=-1;j<=1;j+=2)
        {
            var end=m.Root+Turn(m.X,j*PI*(1-.72f*m.Open))*1.26f*m.Size;
            var lift=Vector2.up*(j*.24f+.31f*Sin(7*m.Angle));
            Strand(l,m.Root,end,m.Y*j*.67f+lift,.11f,m.Angle,.156f,c.Mid,m.Amplitude);
            Blaze(l,end,Turn(m.X,j*1.37f),.31f*m.Size,m.Angle,c,m.Amplitude);
        }
    }

    /// <summary>炎柱压下火尺，柱身由真正的原术自地面升起。</summary>
    internal static void RedPestle(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,.51f);
        var foot=m.Hand+Vector2.up*(.29f-.88f*m.Out);
        var top=foot+Vector2.up*(.74f+.39f*m.Open);
        l.Line(foot,top,.32f,c.Edge,m.Amplitude);
        l.Line(foot,top,.19f,c.Mid,m.Amplitude);
        for(int j=0;j<4;j++)
        {
            var q=Vector2.Lerp(foot,top,.16f+.197f*j);
            l.Line(q-Vector2.right*.16f,q+Vector2.right*.16f,.079f,c.Core,m.Amplitude);
        }
        if(m.Out>.24f)Embers(l,foot,m.X,.47f,1.13f,6,m.Out,c,m.Amplitude);
    }

    /// <summary>火遁踏过的脚点碎成余烬，未走过的落脚点没有提前点火。</summary>
    internal static void CinderMarch(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path==null){SteelAndFlint(l,p,c);return;}
        for(int j=0;j<7;j++)
        {
            var v=p.Path.Behind(j*.69f,out float rest);
            if(rest>.01f)break;
            var q=InkPose.Project(v);
            float a=p.Working*(1-.13f*j);
            l.Part(v.y-p.Ground);
            Blaze(l,q,Turn(-p.X,Sin(j+p.Time*6)*.67f),.65f-.041f*j,p.Time-.13f*j,c,a);
            if((j&1)==0)Embers(l,q,-p.X,.55f,1.67f,3,p.Time*1.3f+j*.23f,c,a);
        }
    }

    /// <summary>焚身诀先在胸前引火，气血付清后火脉才向两臂和足底扩张。</summary>
    internal static void BurningVeins(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge<0){BreathValve(l,p,c);return;}
        var q=p.At+p.Section;
        var heart=q+Vector2.up*.87f;
        float f=Window(p.Phase,.07f,.58f);
        for(int j=-1;j<=1;j+=2)
        {
            var palm=heart+new Vector2(j*.71f,.27f+.14f*Sin(p.Time*8))*f;
            var toe=heart+new Vector2(j*.36f,-.76f)*f;
            Vein(l,heart,palm,Vector2.down*.29f,.119f,p.Time,c,p.Working);
            Vein(l,heart,toe,Vector2.right*j*.19f,.083f,p.Time,c,p.Working);
            Blaze(l,palm,Vector2.up,.62f*f,p.Time+j,c,p.Working);
        }
        Gloss(l,heart,.19f+.14f*Abs(Sin(9*p.Time)),1.19f,c,p.Working);
    }

    /// <summary>焚天由一团火种化成两翼。赤鸢开翼时，每一阶都增加一层退向天际的背焰。</summary>
    internal static void FireKite(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale,t=p.Time;
        var ember=p.At+Vector2.up*(1.4f+.56f*r);
        if(p.Seed>=2)
        {
            for(int j=-1;j<=1;j+=2)
            {
                var d=new Vector2(.96f*j,.19f+.12f*Sin(3*t)).normalized;
                Wing(l,ember,d,Vector2.up,r*.81f,t+j*.041f,a,.31f+.41f*p.Phase,c,a*.87f,true);
                if(p.Seed==4)
                    Embers(l,ember+d*r,new(j*.68f,.43f),.53f,2.39f,5,t,c,a,true);
            }
        }
        if(p.Seed>=3)
        {
            var q=ember+Vector2.up*r*.71f;
            Spine(l,ember,q,Vector2.left*.11f*r,.33f*r,c,a,true);
            Gloss(l,q,.31f*r,.87f,c,a,true);
            var beak=q+new Vector2(.19f*p.X.x,-.44f)*r;
            Facet(l,q,beak,Vector2.right*.17f*r,Pigment.Bronze,a,true);
            for(int side=-1;side<=1;side+=2)
            {
                Feather(l,q,q+new Vector2(side*.31f,.58f)*r,.192f,.43f,c,a,true);
                l.Spot(q+new Vector2(side*.13f,.03f)*r,.068f*r,c.Edge,a,true);
            }
        }
        Blaze(l,ember,Vector2.up,r*.79f,t,c,a,true);
    }
}
