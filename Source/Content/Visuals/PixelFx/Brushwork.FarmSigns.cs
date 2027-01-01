using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>坠枝、淬岩、地力、药草与器件各有来路。翻土、收穗和熄火只发生在实变处。</summary>
internal static partial class Brushwork
{
    /// <summary>持谷的短穗。不同节的弯折不同时发生，实粒的重量留在穗尖。</summary>
    private static void Ear(InkLines l,Vector2 root,Vector2 tip,float r,float full,float t,
        in Pigment c,float a,bool back=false)
    {
        var d=(tip-root).normalized;
        var n=Vector2.Perpendicular(d);
        var bend=n*(r*.21f*Sin(t));
        var top=tip-Vector2.up*(.31f*r*full);
        Spine(l,root,top,bend,.11f*r,c,a,back);
        for(int i=0;i<5;i++)
        {
            float u=i*.09f+.59f;
            var bead=Vector2.Lerp(root,top,u)+bend*4*u*(1-u);
            var end=bead+(d*.29f+n*(i%2==0?.17f:-.17f))*r;
            Leaf(l,bead,end,r*(.067f+.061f*full),t+i*.31f,c,a,back);
            l.Line(end,end+d*r*.19f,.051f,c.Lit,a,back);
        }
    }

    /// <summary>坠枝从下坠的梢头拍落几片翻背的旧叶，速度越快叶片越远离枝梢。</summary>
    internal static void SeveredBough(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path==null)
        {
            var q=p.At+Vector2.up*.19f;
            Twig(l,q,q+new Vector2(.36f,.53f),.093f,p.Phase,p.Time,c,p.Working);
            return;
        }
        for(int j=1;j<=4;j++)
        {
            var v=p.Path.Behind(.41f*j,out float rest);
            if(rest>.03f)break;
            var d=Turn(p.X,(j%2==0?1:-1)*(.61f+.19f*j));
            var q=InkPose.Project(v)+p.Y*.19f*Sin(j+p.Time*7);
            l.Part(v.y-p.Ground);
            Leaf(l,q,q-d*.49f,.19f,j+p.Time*8,c,p.Working*(1-.14f*j));
        }
    }

    /// <summary>净壤以竹筛翻土，筛孔先向下，再翻向斜上。</summary>
    internal static void EarthSieve(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,-.21f);
        var q=m.Hand+Vector2.right*Sin(m.Angle*11)*.21f;
        var x=Vector2.right*.71f*m.Size;var h=Vector2.up*(.19f+.19f*m.Open);
        for(int i=-2;i<=2;i++)
        {
            var along=x*i*.31f;
            var across=h*i*.31f;
            float f=Sqrt(1-.0961f*i*i);
            l.Line(q+along-h*f,q+along+h*f,.076f,c.Mid,m.Amplitude);
            l.Line(q+across-x*f,q+across+x*f,.058f,c.Lit,m.Amplitude);
            l.Spot(q+along-Vector2.up*Repeat(i*.23f+m.Angle,.83f),.073f,c.Base,m.Amplitude);
        }
        Arc(l,q,x,h,0,PI*2,.119f,c,m.Amplitude);
    }

    /// <summary>培土。两道短垄在木夯落下前向中间抱合，真正抬地才有实土溅出。</summary>
    internal static void SoilRammer(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,-.07f);
        var q=m.Hand-Vector2.up*(.49f*m.Out+.21f);
        var x=new Vector2(.39f,.077f);
        Slab(l,q,x,new(-.11f,.21f),Vector2.up*.21f,c,m.Amplitude);
        l.Line(q+Vector2.up*.13f,q+Vector2.up*1.03f,.134f,c.Edge,m.Amplitude);
        var edge=q+Vector2.up*.87f;
        l.Line(edge-x,edge+x,.091f,c.Lit,m.Amplitude);
        for(int j=-1;j<=1;j+=2)
            Crag(l,p.At+p.X*.54f+p.Y*j*(.83f-.41f*m.Open),.27f,.71f,c,m.Amplitude);
    }

    /// <summary>融冰把橙红暖丝绕成两股，从雪心向外松开。</summary>
    internal static void WinterThread(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path==null){Rime(l,p.At,.41f,p.Phase,p.Time,.79f,Pigment.Glass,p.Working);return;}
        for(int i=-1;i<=1;i+=2)
        {
            var last=p.At;
            for(int j=1;j<=5;j++)
            {
                var v=p.Path.Behind(.28f*j,out float rest);
                if(rest>.02f)break;
                var q=InkPose.Project(v)+p.Y*i*.23f*Cos(j*.93f-12*p.Time);
                l.Line(last,q,.099f,i>0?c.Lit:c.Mid,p.Working*(1-.11f*j));
                last=q;
            }
        }
    }

    /// <summary>淬岩抛出一瓢冷泉。熔岩真凝固时才见黑壳和顶上的白汽。</summary>
    internal static void DousingLadle(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        var q=m.Hand+m.X*.43f;
        l.Line(m.Root,q,.134f,Pigment.Rock.Base,m.Amplitude);
        var d=Ray(.26f+.79f*m.Angle);
        var n=Vector2.Perpendicular(d);
        Arc(l,q,d*.43f,n*.32f,PI,PI,.147f,Pigment.Bronze,m.Amplitude);
        l.Line(q-d*.37f,q+d*.37f,.094f,c.Lit,m.Amplitude);
        for(int j=0;j<3;j++)
            l.Spot(q-d*.37f-Vector2.up*Window(m.Angle,.29f+j*.13f,.93f)*.53f,.09f,c.Core,m.Amplitude);
    }

    /// <summary>新冷的石壳先暗再裂，蒸汽贴着裂纹抬升。</summary>
    internal static void CooledShell(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=1-t*t;
        var q=p.At;
        Slab(l,q,new(.37f,.041f),new(-.11f,.29f),Vector2.up*.14f,Pigment.Rock,a,true);
        l.Line(q-p.X*.31f,q+p.X*.26f,.073f,Pigment.Flame.Lit,a*(1-t));
        Vapour(l,q+Vector2.up*.87f*t,.31f+.41f*t,.19f,t,Pigment.Glass,a*.71f);
    }

    /// <summary>沉露下落时由长滴压成圆滴，底部先聚光。</summary>
    internal static void LeadDrop(InkLines l,in InkPose p,in Pigment c)
    {
        float r=.19f+.17f*p.Phase;
        var d=Vector2.down*r*(1.91f-.79f*p.Phase);
        var q=p.At+d*.77f;
        Spine(l,p.At-d,q,p.Y*.063f,r,c,p.Working);
        Gloss(l,q,r,.91f,c,p.Working);
        l.Spot(q-Vector2.up*.079f,.089f,c.Core,p.Working);
    }

    /// <summary>伏烬把戒火的灰封按下，只有实际中招才会炸出红炭。</summary>
    internal static void AshSeal(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.21f,-.24f);
        var h=Vector2.up*(.17f+.29f*m.Open);
        Slab(l,m.Hand,new(.39f,.073f),new(-.13f,.17f),h,Pigment.Rock,m.Amplitude);
        var top=m.Hand+h;
        l.Line(top-p.Y*.23f,top+p.Y*.21f,.092f,c.Lit,m.Amplitude);
        l.Line(top-m.X*.17f,top+m.X*.27f,.077f,c.Core,m.Amplitude);
    }

    /// <summary>催穗双穗同摇，回执到达后本株才垂实粒。</summary>
    internal static void Winnow(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        for(int j=-1;j<=1;j+=2)
        {
            var q=m.Hand+new Vector2(j*.43f+Sin(m.Angle*4)*.37f,.86f);
            Ear(l,m.Hand,q,.87f,m.Open,m.Angle*4+j,c,m.Amplitude);
        }
    }

    /// <summary>实收穗头压低，扬起糠粒。</summary>
    internal static void GoldHarvest(InkLines l,in InkPose p,in Pigment c)
    {
        float a=1-p.Phase*p.Phase;
        var d=new Vector2(Sin(p.Phase*3)*.47f,1.17f);
        Ear(l,p.At,p.At+d,.94f,1,p.Phase*4,Pigment.Bronze,a);
        for(int i=0;i<4;i++)
        {
            var q=p.At+d+Oval(1.61f*i)*p.Phase;
            l.Spot(q,.083f,c.Core,a);
        }
    }

    /// <summary>芦火的火星在空心芦管内来回闪动，到管梢才迸出。</summary>
    internal static void ReedPipe(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.13f);
        var end=m.Hand+p.X*.67f;
        var root=m.Hand-p.X*.61f;
        l.Line(root,end,.19f,Pigment.Rock.Base,m.Amplitude);
        l.Line(root,end,.107f,Pigment.Bronze.Lit,m.Amplitude);
        for(int i=0;i<4;i++)
        {
            var q=Vector2.Lerp(root,end,.13f+.23f*i);
            l.Line(q-p.Y*.107f,q+p.Y*.123f,.081f,Pigment.Rock.Edge,m.Amplitude);
        }
        var fire=Vector2.Lerp(root,end,m.Open);
        Glint(l,fire,.173f,p.Time,c,m.Amplitude);
    }

    /// <summary>补铆的两爪托住铆头，送出前翻转迎击面。</summary>
    internal static void RivetPliers(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        var d=Turn(m.X,-.87f+.91f*m.Open);
        Pincers(l,m.Hand,d,.71f*m.Size,.67f-.51f*m.Open,c,m.Amplitude);
        var tip=m.Hand+d*.61f;
        l.Line(tip,tip+d*.41f,.139f,c.Mid,m.Amplitude);
        var w=Vector2.Perpendicular(d)*.19f;
        l.Line(tip-w,tip+w,.134f,c.Core,m.Amplitude);
    }

    /// <summary>霜折沿行进中的真实折面亮出两道相交的冰翼。</summary>
    internal static void HingedIce(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        float swing=.17f+.81f*Sin(PI*p.Phase);
        for(int j=-1;j<=1;j+=2)
        {
            var d=Turn(p.X,swing*j);
            var baseAt=p.At+p.Y*.17f*j;
            Prism(l,baseAt,Vector2.Perpendicular(d)*.21f*r,p.X*.116f,
                baseAt+d*.63f*r,.36f,c,a);
        }
    }

    /// <summary>雪球滚过的弧线从下方漏出一团团松雪。</summary>
    internal static void PowderTrail(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path==null){Rime(l,p.At,.34f,p.Phase,p.Time,.79f,c,p.Working);return;}
        for(int j=1;j<6;j++)
        {
            var v=p.Path.Behind(.37f*j,out float rest);
            if(rest>.02f)break;
            var q=InkPose.Project(v)+new Vector2(Sin(j*7+p.Time*9)*.13f,-.039f*j*j);
            l.Part(v.y-p.Ground);
            l.Spot(q,.27f-.033f*j,c.Lit,p.Working*(1-.14f*j));
            l.Spot(q+Vector2.up*.071f,.069f,c.Core,p.Working);
        }
    }
}
