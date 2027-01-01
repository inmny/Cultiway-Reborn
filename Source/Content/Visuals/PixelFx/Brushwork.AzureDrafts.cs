using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>风路依托真实的脚下路径和推力方向，压云、御风、侧退与风眼各有自己的受力处。</summary>
internal static partial class Brushwork
{
    /// <summary>螺旋气带从脚边收进高处或反卷下来，背弧先过，近弧后过。</summary>
    private static void Funnel(InkLines l,Vector2 foot,float r,float high,float top,float turn,
        float rise,int sides,in Pigment c,float a,bool rear=false)
    {
        int n=l.Detail>.49f?17:10;
        for(int i=0;i<sides;i++)
        {
            float z=i*(2*PI/sides)+turn;
            var last=foot+Oval(z,.81f)*r;
            for(int j=1;j<=n;j++)
            {
                float t=j/(float)n;
                var d=Oval(t*rise+z,.81f);
                float radius=r*Lerp(1,top,t*(2-t));
                var anchor=foot+d*radius;
                var q=anchor+Vector2.up*t*high;
                float wide=.071f+.19f*Sin(PI*t)*Min(1,radius);
                l.Part(anchor.y-l.Ground);
                l.Line(last,q,wide*1.63f,c.Mid,a*.43f,rear||d.y>0);
                l.Line(last,q,wide,d.y>0?c.Base:c.Lit,a*.87f,rear||d.y>0);
                if(j%4==0)l.Spot(q,.083f,c.Core,a,rear||d.y>0);
                last=q;
            }
        }
    }

    /// <summary>无相罡风取已行风路，薄刃从近面擦到背面，切叶晚一拍卷起。</summary>
    internal static void InvisibleShears(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time*9+p.Seed,a=p.Working;
        for(int j=-1;j<=1;j+=2)
        {
            float side=j*.74f*Sin(t);
            var blade=p.At+p.Y*side;
            var h=p.X*r*(.31f+.17f*Cos(t));
            l.Part(side*r);
            Spine(l,blade-h,blade+h,p.Y*j*(1.17f-.57f*Abs(side)),.19f*r,c,a,p.Behind||side>0);
            var q=blade+p.Y*j*.28f;
            Leaf(l,q,q-Turn(p.X,.67f*side)*r,.23f*r,t,c,a,p.Behind||side>0);
        }
        if(p.Path==null)return;
        for(int j=1;j<=5;j++)
        {
            var point=p.Path.Behind(j*r*.73f,out float extra);
            if(extra>.02f)break;
            var q=InkPose.Project(point)+p.Y*.88f*Sin(t-.71f*j);
            l.Part(point.y-p.Ground);
            l.Line(q,q-p.X*r*.67f,.12f,c.Core,a*(1-j*.15f),p.Behind);
            if(j%2==0)Leaf(l,q,q-p.X*.47f,.127f,t-j,c,a*.77f,p.Behind);
        }
    }

    /// <summary>顺风打开一面斜帆，压风从腕骨传到帆尖。</summary>
    internal static void ShoulderSail(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,-.19f,0,.7f);
        var spar=m.Root+Vector2.up*(1.52f*m.Open)+m.X*(.18f+.31f*m.Out);
        var point=m.Hand+m.X*.29f;
        l.Line(m.Root,spar,.11f,Pigment.Rock.Mid,m.Amplitude);
        var fold=Vector2.Lerp(point,spar,.54f)+m.Y*.33f*Sin(m.Angle*3);
        l.Face(m.Root,spar,fold,c.Base,m.Amplitude*.81f);
        l.Face(m.Root,fold,point,c.Lit,m.Amplitude*.73f);
        l.Line(fold,spar,.077f,c.Core,m.Amplitude);
        l.Line(fold,point,.079f,c.Fleck,m.Amplitude);
    }

    /// <summary>回风障借迎风面上方和下方反向流动的风叶，将撞击推回外侧。</summary>
    internal static void BellowsScreen(InkLines l,in InkPose p,in Pigment c)
    {
        float h=p.Y.magnitude,a=Clamp01(h*1.68f);
        var n=Vector2.Perpendicular(p.X.normalized);
        var near=Vector2.Dot(p.Section,p.X)/Max(.016f,p.X.sqrMagnitude);
        for(int j=0;j<5;j++)
        {
            var origin=p.At+p.Y*(.097f+.201f*j);
            int sign=j%2==0?1:-1;
            var last=origin-sign*p.X;
            for(int k=1;k<=10;k++)
            {
                float f=(k*.2f-1)*sign;
                float dent=p.Working*Exp(-12*(f-near)*(f-near));
                float flow=6.28f*f-7*p.Time*sign+j;
                var q=origin+p.X*f+n*(.38f*dent+.13f*Sin(flow));
                l.Part(f*p.X.y);
                l.Line(last,q,.139f,c.Base,a*.43f);
                l.Line(last,q,.082f,c.Core,a*(.67f+.23f*Sin(flow)));
                last=q;
            }
            float t=Repeat(p.Time*.77f+j*.372f,1);
            float s=(t*2-1)*sign;
            var blade=origin+p.X*s;
            l.Part(s*p.X.y);
            l.Between(T.Breeze,blade,blade+p.X.normalized*.47f*sign,.31f,a);
        }
    }

    /// <summary>回风眼向切线推，阵心留空。叶子顺外沿行进。</summary>
    internal static void StillEye(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        for(int j=0;j<6;j++)
        {
            float turn=j*PI/3+p.Time*3.55f;
            var d=Ray(turn);
            var q=p.At+d*(r*.87f);
            float f=.14f+.11f*Sin(j+p.Time*6);
            l.Part(q.y-p.Ground);
            Arc(l,p.At,Vector2.right*r,Vector2.up*r,turn-.53f,.76f,.19f,c,a,true,true);
            var tip=q+Vector2.Perpendicular(d)*(.37f*r)+Vector2.up*f;
            Feather(l,q,tip,.21f,.53f,c,a);
            l.Line(tip,tip+d*.16f,.091f,c.Core,a);
        }
    }

    /// <summary>卷云罡由贴地的宽风口绞进云心，立起的气带随落圈一起收窄。</summary>
    internal static void LashOfCloud(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,h=r*(.71f+.43f*Sin(PI*p.Phase)+.36f*p.Extrusion.x);
        Funnel(l,p.At,r,h,.41f,5.6f*p.Time,-7.61f,3,c,a);
        Vapour(l,p.At+Vector2.up*h,.67f*r,.49f,p.Time,c,a*.51f);
    }

    /// <summary>压云用一柄下扣的如意，云脚随腕向下沉。</summary>
    internal static void CloudWeight(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,.67f);
        var q=m.Hand+Vector2.up*(.61f-.99f*m.Angle);
        Spindle(l,q,p.X,.54f,m.Angle*2,c,m.Amplitude);
        Vapour(l,q+Vector2.down*.23f,.81f,.23f,m.Angle,c,m.Amplitude*.66f);
    }

    /// <summary>升风由脚下两个拔起的短风柱引动。</summary>
    internal static void SpringWind(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        for(int j=-1;j<=1;j+=2)
            Funnel(l,p.At+Vector2.right*j*.71f,.27f,.46f+.97f*m.Open+.36f*m.Out,
                1.68f,j*m.Angle*4.81f,j*4.91f,1,c,m.Amplitude);
    }

    /// <summary>旋风绞紧相背的两片羽扇。</summary>
    internal static void WhiskFan(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.16f);
        for(int j=-1;j<=1;j+=2)
        for(int i=0;i<3;i++)
        {
            var d=Turn(m.X,m.Angle*5+i*.41f)*j;
            Feather(l,m.Hand,m.Hand+d*(.87f-.11f*i),.23f,j*.61f,c,m.Amplitude,d.y>0);
        }
        Gloss(l,m.Hand,.14f,.79f,Pigment.Bronze,m.Amplitude);
    }

    /// <summary>风退的脚掌依次在旧位置压出两个留到身后的残足，流线反向掠过。</summary>
    internal static void EmptySandals(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path==null){RippleHeel(l,p,c);return;}
        for(int i=0;i<5;i++)
        {
            var at=(Vector2)p.Path.Behind(.91f*i,out float rest);
            if(rest>.01f)break;
            int j=(i&1)==0?1:-1;
            var toe=at+p.Y*(.23f*j);
            float u=p.Working*(1-.162f*i);
            Shade(l,toe,.39f,u);
            Spine(l,toe,toe+p.X*1.16f,p.Y*j*.29f,.16f,c,u,true);
            Leaf(l,toe,toe+Vector2.up*.57f+p.X*.37f,.21f,p.Time*9-j,c,u);
        }
    }

    /// <summary>缓羽倒拈一支长翎，近地时才在落脚点散开飞白。</summary>
    internal static void PinchFeather(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,.19f);
        var tip=m.Hand+Turn(Vector2.up,(-.89f+m.Angle*1.49f)*Sign(m.X.x))*1.28f;
        Feather(l,m.Hand,tip,.29f,.73f*Sin(m.Angle*4),c,m.Amplitude);
        for(int j=0;j<3;j++)
        {
            var root=tip+new Vector2(Sin(m.Angle*7+j)*.41f,-m.Out*(.47f+j*.33f));
            l.Spot(root,.067f,c.Core,m.Amplitude);
        }
    }

    /// <summary>御风不补第二道飞行身体，只把一片窄云托在真实的离地高度。</summary>
    internal static void CloudSkiff(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path==null){ShoulderSail(l,p,c);return;}
        Vapour(l,p.At,.97f,.21f,p.Time,c,p.Working*.69f);
        for(int j=1;j<=6;j++)
        {
            var v=p.Path.Behind(j*.78f,out float rest);
            if(rest>.031f)break;
            var q=InkPose.Project(v);
            float a=p.Working*(1-.14f*j);
            l.Part(v.y-p.Ground);
            var x=Turn(p.X,.37f*Sin(p.Time*5-j));
            l.Between(T.Breeze,q-x*.39f,q+x*.39f,.36f,a);
        }
    }

    /// <summary>龙卷上承云穹。阵势从窄风带逐渐展开到四层旋臂。</summary>
    internal static void HeavenFunnel(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale,h=r*(.77f+p.Seed*.64f);
        float spin=p.Time*4.38f;
        var toe=p.At+Vector2.up*.23f;
        Funnel(l,toe,.66f*r,h,.48f+.79f*p.Seed,spin,-3.9f-p.Seed,Min(4,p.Contents),c,a*.79f,true);
        if(p.Seed<2)return;
        for(int i=0;i<p.Seed;i++)
        {
            var v=Ray(spin*.78f+i*PI*.61f);
            var pos=toe+Vector2.up*h+Oval(spin*.78f+i*PI*.61f)*1.41f*r;
            Feather(l,pos,pos+Vector2.Perpendicular(v)*r*.77f,.21f*r,.71f,c,a,true);
        }
    }
}
