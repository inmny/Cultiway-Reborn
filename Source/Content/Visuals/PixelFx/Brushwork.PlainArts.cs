using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>通用术按修补、救人和灵力实际来路取样。供灵阵眼与复生的真身都由实效触发。</summary>
internal static partial class Brushwork
{
    /// <summary>润息让细珠从叶尖滚落，掌缘只接一滴，不替受术人预记灵力。</summary>
    internal static void SlenderDew(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.14f,.06f);
        var tip=m.Hand+m.X*.47f+Vector2.up*.67f;
        Leaf(l,m.Root,tip,.31f,m.Angle*.61f,c,m.Amplitude);
        var wet=Vector2.Lerp(m.Root,tip,m.Open);
        Gloss(l,wet-Vector2.up*(.09f+.61f*m.Out),.19f,1.17f,Pigment.Glass,m.Amplitude);
    }

    /// <summary>明珠从蚌口托出，内蕴的两点游光在珠内反向绕行。</summary>
    internal static void PearlOyster(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        var q=m.Hand;
        float y=.37f+.49f*m.Open;
        for(int j=-1;j<=1;j+=2)
        {
            var root=q-p.X*.41f;
            var tip=q+p.X*.47f+p.Y*(j*y);
            Spine(l,root,tip,p.Y*j*.21f,.21f,c,m.Amplitude);
            var ray=Oval(m.Angle*5+j*PI)*.18f;
            l.Spot(q+ray,.083f,c.Core,m.Amplitude);
        }
        Gloss(l,q,.34f*m.Open,.97f,Pigment.Glass,m.Amplitude);
    }

    /// <summary>缮木由一榫一卯相向合拢，只有完成维修后才在实际木件留下刨花。</summary>
    internal static void Mortise(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,-.19f);
        var x=new Vector2(.31f,.047f);var d=new Vector2(-.087f,.17f);
        var top=Vector2.up*.26f;
        for(int j=-1;j<=1;j+=2)
        {
            var q=m.Hand+x*j*(2.61f-1.38f*m.Open);
            Slab(l,q,x,d,top,c,m.Amplitude);
            if(j<0)Slab(l,q+x*1.28f,x*.43f,d*.41f,top*.84f,c,m.Amplitude);
            else l.Line(q-x,q-x*.59f,.119f,c.Edge,m.Amplitude);
        }
    }

    /// <summary>击实木缝后从两侧挤出轻木屑。</summary>
    internal static void WoodCurl(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int j=0;j<5;j++)
        {
            var d=Ray(j*2.39f);
            var q=p.At+d*(.41f+.79f*t)+Vector2.up*(.47f+.57f*Sin(PI*t));
            Arc(l,q,new(.19f,0),new(0,.129f),t*3+j,.87f*PI,.077f,c,1-t*t);
        }
    }

    /// <summary>掌中两股细潮倒卷入袖。落地后的水面只由本次真实通水前沿负责。</summary>
    internal static void InflowTide(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.08f,-.2f);
        for(int i=-1;i<=1;i+=2)
        {
            var basePoint=p.At+p.Y*i*(.76f-.38f*m.Open);
            var high=m.Hand+p.Y*i*.14f+m.X*(.41f*m.Out);
            Torrent(l,basePoint,high,m.X*(.24f+.14f*i),.147f,p.Time+i,c,m.Amplitude,i>0);
            Wavelet(l,high,m.X,.26f,.59f+Sin(m.Angle+i)*.3f,p.Time,c,m.Amplitude,i>0);
        }
    }

    /// <summary>解缄以一枚铜钥拆开封声针脚，禁言解除后才有音波。</summary>
    internal static void OpenThroat(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,.26f);
        var pivot=m.Hand+Vector2.up*.21f;
        for(int j=-1;j<=1;j++)
        {
            var q=pivot+Vector2.right*j*(.17f+.24f*m.Open);
            l.Line(q-Vector2.up*.19f,q+Vector2.up*.19f,.11f,c.Edge,m.Amplitude);
        }
        var tip=pivot+Turn(Vector2.right,m.Angle*3.1f)*.49f;
        Needle(l,tip,m.Hand,.107f,Pigment.Bronze,m.Amplitude);
    }

    /// <summary>第一声压低，随后从唇边弹开两道短音。</summary>
    internal static void FirstVoice(InkLines l,in InkPose p,in Pigment c)
    {
        var q=p.At+Vector2.up*1.14f;
        for(int j=0;j<3;j++)
        {
            float t=Window(p.Phase,j*.113f,.69f+j*.149f);
            Arc(l,q,p.X*(.19f+t*.91f),p.Y*(.31f+.71f*t),-.76f,1.51f,.083f,c,1-t);
        }
    }

    /// <summary>沥血还灵。先从心口剥落红珠，青色细流到中段才返身。</summary>
    internal static void LifeTithe(InkLines l,in InkPose p,in Pigment c)
    {
        var q=p.At+Vector2.up*.91f;
        if(p.ActionAge<0){Gloss(l,q,.27f*p.Phase,1.11f,c,p.Working);return;}
        var delta=new Vector2(.61f,.31f);
        int n=Clamp(CeilToInt(p.Extrusion.x*.41f),1,6);
        for(int j=0;j<n;j++)
        {
            var at=q+Turn(delta,j*2*PI/n)*1.61f;
            Drop(l,q,at,Vector2.down*.46f,Window(p.Phase,0,.51f),.19f,c,p.Working*(1-p.Phase));
            if(p.Phase>.39f)
                Drop(l,at,q,Vector2.up*.37f,Window(p.Phase,.39f,.91f),.17f,Pigment.Jade,p.Working);
        }
    }

    /// <summary>吐纳由实收地格收一口回风，入体时沿背脊升起细亮一线。</summary>
    internal static void InwardSigh(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge<0){SlenderDew(l,p,c);return;}
        float t=p.Phase,a=p.Working;
        var end=p.At+p.Section;
        for(int j=0;j<4;j++)
        {
            float f=Window(t,.11f*j,.59f+.117f*j);
            var q=Vector2.Lerp(p.At,end,f)+p.Y*Sin(PI*f)*(j-1.51f)*.33f+Vector2.up*f;
            l.Part(p.Section.y*f);
            Leaf(l,q-p.X*.37f,q,.129f,7*f+j,c,a);
            l.Spot(q,.09f,c.Core,a);
        }
        l.Part(p.Section.y);
        l.Line(end,end+Vector2.up*(1.47f*Window(t,.36f,.91f)),.13f,c.Core,a);
    }

    /// <summary>救护术从腕侧展开药布。实疗发生时才给伤处添红。</summary>
    internal static void LinenCross(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.09f,.23f);
        for(int j=-1;j<=1;j+=2)
        {
            var q=m.Hand+Vector2.right*.61f*j*m.Open;
            var d=new Vector2(.13f,j*.17f);
            Plane(l,m.Hand-d,q-d,d*2,c.Core,m.Amplitude*.86f);
            l.Line(q-d,q+d,.147f,c.Lit,m.Amplitude);
            l.Line(q-d*.27f,m.Hand,.079f,c.Mid,m.Amplitude);
        }
        Knot(l,m.Hand,.21f,m.Open,Pigment.Bronze,m.Amplitude);
    }

    /// <summary>聚灵术的每根芦管只从实际有余量的地格竖起，朝阵心折下。</summary>
    internal static void ReedTap(InkLines l,in InkPose p,in Pigment c)
    {
        float t=Window(Max(0,p.ActionAge),0,.57f);
        var tip=p.At+Vector2.up*(.91f-.41f*t)+p.X*t*.51f;
        Spine(l,p.At,tip,Vector2.up*.16f,.156f,c,p.Working);
        Gloss(l,tip,.17f,.74f,c,p.Working);
        Leaf(l,p.At,tip+p.Y*.41f,.19f,t*2,c,p.Working);
        l.Spot(tip+p.X*.23f,.079f,c.Core,p.Working);
    }

    /// <summary>回生起手解开引魂灯。人物是否真的站起交给亡者记录。</summary>
    internal static void LifelineLamp(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        var q=m.Hand+Vector2.up*(.31f+.71f*m.Open);
        Lantern(l,q,.82f,m.Angle,c,m.Amplitude,true);
        Strand(l,m.Hand,q,m.Y*.27f,.079f,p.Time,.071f,c.Fleck,m.Amplitude);
    }

    /// <summary>回生实成才有莲台，花瓣顺新的真实脚点向外退去。</summary>
    internal static void ReturnPetals(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        Lotus(l,p.At,.83f+.51f*t,Window(t,0,.46f),p.Time,c,1-t*t);
        for(int i=0;i<3;i++)
        {
            var q=p.At+Oval(i*2.094f+t*.61f)*.79f+Vector2.up*t*1.39f;
            l.Spot(q,.109f,c.Core,1-t);
        }
    }
}
