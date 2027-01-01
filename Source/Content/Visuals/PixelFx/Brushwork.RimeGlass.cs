using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>冰镜、冰屏与冰牢分别以反射面、挡面和可破阵脚为准，霜从受影响的格子长出。</summary>
internal static partial class Brushwork
{
    /// <summary>六出冰花。枝尖在完整结晶之后分叉，化开时从枝尖退回。</summary>
    private static void Rime(InkLines l,Vector2 q,float r,float t,float yaw,float flat,
        in Pigment c,float a,bool back=false)
    {
        int n=l.Detail<.27f?3:6;
        for(int j=0;j<n;j++)
        {
            var d=Oval(yaw+j*2*PI/n,flat)*r;
            var arm=d*Window(t,0,.72f);
            var limb=Vector2.Perpendicular(d)*.26f;
            l.Line(q,q+arm,.103f,c.Mid,a,back);
            l.Line(q+d*.09f,q+arm,.068f,c.Core,a,back);
            if(t<.51f)continue;
            var at=q+d*.44f;
            for(int k=-1;k<=1;k+=2)
                l.Line(at,at+(limb*k+d*.26f)*Window(t,.51f,1),.067f,c.Lit,a,back);
        }
        l.Spot(q,.14f*r,c.Core,a,back);
    }

    /// <summary>冰棱起手沿前锋露出透明内脊，手边薄壳在射出时分离。</summary>
    internal static void CrystalNock(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        for(int j=-1;j<=1;j+=2)
        {
            var root=m.Hand+m.Y*j*(.34f-.23f*m.Open+.54f*m.Out);
            Prism(l,root,m.Y*.173f,new Vector2(.097f,.117f),root+m.X*(.37f+.51f*m.Open),.35f,c,m.Amplitude);
        }
    }

    /// <summary>合上的冰锁在两根冷指之间上闩。</summary>
    internal static void WinterHasp(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.17f);
        var q=m.Hand+Vector2.up*.19f;
        var d=new Vector2(.53f-.46f*m.Open,.09f);
        for(int j=-1;j<=1;j+=2)
            Arc(l,q+j*d,new(.41f,0),new(0,.38f),j*PI*.5f,PI,.16f,c,m.Amplitude);
        Facet(l,q-d*.71f,q+d*.71f,Vector2.up*.31f,c,m.Amplitude);
    }

    /// <summary>结霜从指尖呵出一片六棱晶花，霜脚须地表确实改变。</summary>
    internal static void SnowBud(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.11f,.24f);
        Rime(l,m.Hand,.71f*m.Size,m.Open,m.Angle*1.3f,.87f,c,m.Amplitude);
    }

    /// <summary>地面新生霜枝以改变的地格为根。</summary>
    internal static void IceRoots(InkLines l,in InkPose p,in Pigment c)
    {
        Rime(l,p.At,.53f,Min(1,p.Phase*2.1f),p.Seed%17*.12f,.69f,c,1-p.Phase*p.Phase,true);
    }

    /// <summary>冰屏以背棱、冰缝、厚面组成实际挡面。裂光从承击处向两块冰扇分开。</summary>
    internal static void HoarfrostWall(InkLines l,in InkPose p,in Pigment c)
    {
        float h=p.Y.magnitude,a=Clamp01(h*2.41f);
        if(a<.04f)return;
        int n=Clamp(CeilToInt(p.X.magnitude*2.3f),4,13);
        var half=p.X/n;
        var depth=Vector2.Perpendicular(p.X.normalized)*p.Scale;
        float f=Vector2.Dot(p.X,p.Section)/Max(.001f,p.X.sqrMagnitude);
        for(int i=0;i<n;i++)
        {
            float z=(i+.5f)*2/n-1;
            var foot=p.At+p.X*z;
            var shift=depth*Sign(z-f)*p.Working*Exp(-13*(z-f)*(z-f));
            var top=foot+p.Y*(.64f+.11f*Sin(i*4.17f))+.36f*shift;
            var peak=foot+p.Y*(.94f+.067f*Cos(i*1.73f))+shift;
            l.Part(foot.y-p.Ground);
            Slab(l,foot,half,depth,top-foot,c,a*.76f);
            Prism(l,top,half,depth,peak,.23f,c,a*.87f);
            l.Line(foot-half*.69f-depth,top-half*.68f-depth,.091f,c.Core,a*.81f);
            if(shift.sqrMagnitude>.0001f)
                Fracture(l,Vector2.Lerp(top,foot,.41f),Min(.63f,h*.33f),1-p.Working,c,p.Working,i);
        }
    }

    /// <summary>碎霜将掌间的结晶挤裂，裂瓣仍保留一瞬六出的方向。</summary>
    internal static void BrokenCrystal(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        if(m.Out==0){Rime(l,m.Hand,.65f,1,m.Open*.49f,.81f,c,m.Amplitude);return;}
        for(int i=0;i<6;i++)
        {
            var d=Ray(PI*i/3+.49f);
            var q=m.Hand+d*.81f*m.Out+Vector2.down*.37f*m.Out*m.Out;
            Facet(l,q,q+d*.43f,Vector2.Perpendicular(d)*.13f,c,m.Amplitude);
        }
    }

    /// <summary>渡冰先从脚边伸出两级薄冰，沙洲上的结冰范围由真实改格给出。</summary>
    internal static void IceStairs(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        for(int i=0;i<2;i++)
        {
            float u=Window(m.Open,i*.34f,.63f+i*.34f);
            var toe=p.At+m.X*(.41f+.71f*i);
            l.Part(toe.y-p.Ground);
            Slab(l,toe,m.Y*.49f*u,m.X*.29f*u,Vector2.up*(.11f+.09f*i),c,m.Amplitude);
        }
    }

    /// <summary>霜棘五刃如掌骨伸开，中间最高，两侧最晚。</summary>
    internal static void GlacialHand(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        for(int i=-2;i<=2;i++)
        {
            float x=Window(m.Open,.17f*Abs(i),.62f+.18f*Abs(i));
            var d=Turn(m.X,i*.39f);
            var q=m.Hand+d*.42f*m.Out;
            var end=q+d*(1.08f-.14f*Abs(i))*x;
            Prism(l,q,Vector2.Perpendicular(d)*.17f,new(.053f,.069f),end,.34f,c,m.Amplitude);
        }
    }

    /// <summary>冰镜保持可见反射面。只在正面边缘镶入一对斜向冰花，真反射另留下霜。</summary>
    internal static void RimeInlay(InkLines l,in InkPose p,in Pigment c)
    {
        InkPatterns.FrostGlass(l,p,c);
        float h=p.Y.magnitude;
        if(h<.04f)return;
        for(int j=-1;j<=1;j+=2)
        {
            var mid=p.Point(.76f*j,.17f*j);
            l.Part(p.X.y*.76f*j);
            Rime(l,mid,.48f*h,.83f+.17f*Sin(4*p.Time+j),.16f*Sin(2*p.Time),.87f,c,p.Phase);
            var ray=p.X*j*.23f;
            l.Line(mid-ray-p.Y*.63f,mid+ray+p.Y*.61f,.079f,c.Core,p.Phase*.64f);
        }
    }

    /// <summary>玄冰牢的七道断棱随圈收紧，空缺处仍看得见被围的人。</summary>
    internal static void CrystalGaol(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        for(int j=0;j<b.Total;j++)
        {
            var foot=b.Foot(j);
            if(!b.Live(j))
            {
                if(b.Landed==0)Rime(l,foot,b.Size*.63f,b.T,j,.53f,c,b.A,true);
                continue;
            }
            var n=b.Normal(j);var x=b.Bar(j);
            float height=b.Size*(2.76f+.54f*Sin(j*2.7f)+.42f*(1-b.T));
            var top=foot+Vector2.up*height-n*(b.Size*.39f);
            l.Part(foot.y-p.Ground);
            b.Edge(l,j,c.Base);
            Prism(l,foot,x*.94f,n*.24f,top,.64f,c,b.A*(n.y>0?.96f:.75f));
            l.Line(foot+x*.41f,top,.065f,c.Fleck,b.A);
        }
    }

    /// <summary>冰雪涡用旋起的晶片做引子，不替换原有的转动、命中与地面卷雪。</summary>
    internal static void BlizzardEye(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,.23f);
        for(int j=0;j<7;j++)
        {
            var d=Oval(j*.9f+4*m.Angle,.61f);
            var q=m.Hand+d*(.76f-.31f*m.Open+.42f*m.Out)+Vector2.up*j*.074f;
            var n=Vector2.Perpendicular(d);
            Facet(l,q-n*.17f,q+n*.37f,d*.13f,c,m.Amplitude,d.y>0);
        }
    }

    /// <summary>霜滩每格的冰针有自己的迎风面，尚未落地时只见一点白。</summary>
    internal static void CrustedBank(InkLines l,in InkPose p,in Pigment c)
    {
        float u=p.ActionAge<0?0:Window(p.Time,0,.43f);
        var d=Oval(.63f*(p.Seed%13));
        l.Spot(p.At,.21f,c.Lit,p.Working*.67f,true,.64f);
        if(u<=.03f)return;
        var top=p.At+(Vector2.up*.39f+d*.23f)*u;
        Prism(l,p.At,new(.17f,.053f),new(-.079f,.12f),top,.45f,c,p.Working);
        if((p.Seed&3)==0)Rime(l,p.At,.41f,u,1,.49f,c,p.Working,true);
    }

    /// <summary>千里冰国从双棱结成重檐，翼尖开在施术人的两肩外侧。</summary>
    internal static void PalaceOfWinter(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        int grade=p.Seed;
        float wind=.11f*Sin(p.Time*5);
        var crown=p.At+Vector2.up*r*(1.01f+.47f*a);
        if(grade<3)
        {
            for(int j=-1;j<=1;j+=2)
            {
                var joint=crown+Vector2.right*(.42f*j*r);
                for(int i=0;i<(grade==1?1:4);i++)
                {
                    var toe=joint+new Vector2(j*.31f,-.09f)*r*i;
                    var fin=new Vector2(j*(.67f+.2f*i),1.21f+wind*j-.23f*i)*r*a;
                    Prism(l,toe,Vector2.right*r*.29f,Vector2.up*.16f*r,toe+fin,.42f,c,a,true);
                }
            }
            return;
        }
        float grow=r*a;
        int count=grade==3?1:3;
        for(int i=0;i<count;i++)
        {
            int d=i==0?0:i==1?-1:1;
            var foot=crown+new Vector2(d*1.71f,.33f*Abs(d))*r;
            float spire=grow*(i==0?1.67f:1.11f);
            float width=r*(i==0?1.19f:.79f);
            l.Part(.37f+.61f*Abs(d));
            for(int k=-1;k<=1;k++)
            {
                var root=foot+Vector2.right*(k*.51f*width);
                var tip=root+Vector2.up*spire*(1.39f-.33f*Abs(k));
                Prism(l,root,Vector2.right*.29f*width,Vector2.up*.17f*width,tip,.73f,c,a*.87f,true);
            }
            var beam=foot+Vector2.up*spire*.61f;
            Roof(l,beam,width,.31f*grow,.14f*grow,c,a);
            if(i==0)Roof(l,beam+Vector2.up*.54f*grow,width*.77f,.41f*grow,.21f*grow,c,a);
        }
        if(grade==4)
        {
            var row=new RankLine(p);
            var q=crown+Vector2.up*r*2.53f;
            Rime(l,q,.69f*r,a,p.Time*.37f,.86f,c,a,true);
            for(int j=0;j<row.Slots;j++)
            {
                if(!row.Present(j))continue;
                var root=crown+Oval(j*2*PI/row.Slots+p.Time*.63f,.28f)*r*2.71f;
                l.Part(root.y-crown.y);
                Prism(l,root,Vector2.right*.17f*r,Vector2.up*.071f*r,
                    root+Vector2.up*(.18f+.73f*row.Open(j))*r,.38f,c,a);
            }
        }
    }
}
