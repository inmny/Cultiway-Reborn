using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>辨清伤处、状态和火源。准备过程允许落空，伤口、昏睡和足下的实效由接触回执给出。</summary>
internal static partial class Brushwork
{
    /// <summary>缝春把两条柔丝交错穿进葫芦叶的缺口。真有愈合时才接到同伴身上。</summary>
    internal static void SpringWeaving(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var tip=p.At;
        if(!Aft(l,p,.79f,out var root))root=tip-p.X*r*.47f;
        for(int j=-1;j<=1;j+=2)
        {
            var previous=root;
            for(int i=1;i<=6;i++)
            {
                float t=i/6f;
                var q=Vector2.Lerp(root,tip,t)+p.Y*j*.17f*r*Sin(t*PI)*Sin(9*t-13*p.Time);
                l.Line(previous,q,.081f*r,j<0?c.Lit:c.Mid,a);
                previous=q;
            }
        }
        Needle(l,tip+p.X*.26f,tip,.041f,Pigment.Bronze,a);
    }

    /// <summary>折锋短签上的压痕逐节沉入。实效出在衰弱，不能提前把对手的刀折断。</summary>
    internal static void BentSlip(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        var along=p.X*p.Scale;
        var root=p.At-along*.57f;
        var tip=p.At+along*.31f;
        var mid=(root+tip)*.5f+p.Y*(.27f*Sin(PI*t));
        Facet(l,root,mid,p.Y*.119f,c,a);
        Facet(l,mid,tip,p.Y*.17f,c,a);
        l.Line(mid-p.Y*.14f,mid+p.Y*.14f,.09f,c.Edge,a);
        Gloss(l,mid,.106f,.73f,Pigment.Bronze,a);
    }

    /// <summary>霜地从边沿向中心爬入蕨叶状霜花。脚上凝冰只认实收的减速。</summary>
    internal static void IcyFerns(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale;
        for(int j=0;j<8;j++)
        {
            float t=p.ActionAge<0?Window(p.Phase,j*.041f,.71f+j*.037f):1;
            var d=Ray(j*PI/4+.113f*Sin(j*.73f));
            var q=p.At+d*r*.95f;
            var end=q-d*t*r*(.39f+.117f*Sin(3*j));
            l.Part(q.y-p.Ground);
            l.Line(q,end,.101f,c.Lit,p.Working*t,true);
            for(int i=0;i<4;i++)
            {
                var start=Vector2.Lerp(q,end,i*.19f+.11f);
                var tip=start-Turn(d,i%2==0?.71f:-.71f)*(.13f*r*t);
                l.Line(start,tip,.069f,c.Core,p.Working*t,true);
            }
        }
    }

    /// <summary>暮眠以夜蛾掩月。受术者尚未睡去时，不出现闭眼的残影。</summary>
    internal static void DuskCocoon(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,-.13f,.21f);
        var q=m.Hand+Vector2.up*.26f;
        Crescent(l,q,.41f*m.Size,.81f,1.07f,c,m.Amplitude);
        var pin=q+Turn(m.X,m.Angle*3)*.41f;
        Moth(l,pin,m.X,.43f*m.Size,m.Angle*4,c,m.Amplitude,false,true);
        l.Spot(q,.091f,Pigment.Bronze.Lit,m.Amplitude);
    }

    /// <summary>闭眼只显示在实际睡倒的地方。</summary>
    internal static void ClosingLids(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        var at=p.At+Vector2.up*(.83f+t*.63f);
        Pupil(l,at,Vector2.right,.53f,1-Window(t,0,.39f),t*.23f,c,1-t*t);
        Arc(l,at,Vector2.right*.53f,Vector2.up*.21f,PI,PI,.081f,c,1-t);
    }

    /// <summary>晃影抖开正反两张影面，离开阴影时一张快半拍、一张慢半拍。</summary>
    internal static void SwayingShade(InkLines l,in InkPose p,in Pigment c)
    {
        float r=.37f*p.Scale;
        for(int j=-1;j<=1;j+=2)
        {
            float t=p.Time*11+.83f*j;
            var q=p.At+p.Y*(j*.21f+.21f*Sin(t))+Vector2.up*r*Cos(t);
            Mask(l,q,r,j*.41f*Sin(t),.27f+.17f*Cos(t),c,p.Working*(j<0?.49f:.8f));
        }
    }

    /// <summary>展劲先让一对弓臂绷到极限。弦上绞劲放掉，原本发软的手脚才稳。</summary>
    internal static void DrawTwoLimbs(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        var pin=m.Hand-m.X*.47f*m.Open;
        for(int i=-1;i<=1;i+=2)
        {
            var tip=m.Hand+m.Y*(.61f+.29f*m.Out)*i;
            Spine(l,m.Hand,tip,m.X*.39f*m.Open,.123f,c,m.Amplitude);
            Strand(l,pin,tip,-m.X*.11f*m.Out,.041f,m.Angle,.067f,c.Core,m.Amplitude);
        }
        Knot(l,pin,.19f,1-m.Open,Pigment.Bronze,m.Amplitude);
    }

    /// <summary>黏泥的丝越拉越粗，断在土团后缘。无减速时没有泥脚印。</summary>
    internal static void TarryClod(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        for(int i=0;i<3;i++)
        {
            float t=Repeat(i*.37f+1.9f*p.Time,1);
            var q=p.At+p.Y*((i-1)*.23f*r);
            var d=q-p.X*r*(.21f+.41f*t)+Vector2.down*t*.39f;
            Spine(l,q,d,Vector2.down*.16f,.19f*r,c,a*(1-t*t));
            Gloss(l,d,r*(.079f+.093f*t),.69f,c,a);
        }
    }

    /// <summary>被泥裹住的受力足。泥浆沿原来的移动轴渐渐铺平。</summary>
    internal static void SunkHeel(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=1-t*t;
        for(int i=-1;i<=1;i+=2)
        {
            var q=p.At+p.Y*.29f*i;
            var tip=q+p.X*(.21f+.53f*t);
            l.Part(q.y-p.Ground);
            l.Spot(q,.31f,c.Edge,a,true,.57f);
            Spine(l,q,tip,Vector2.up*.39f*(1-t),.23f,c,a,true);
            l.Spot(tip,.109f,c.Lit,a,true,.61f);
        }
    }

    /// <summary>凉泉先从双手提起一簇清泉，水滴聚在盏缘。白汽只由真实灭火引出。</summary>
    internal static void PouringCup(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,-.17f);
        var q=m.Hand+Vector2.up*.29f;
        var spout=q+m.X*(.27f+.31f*m.Open);
        l.Picture(T.MedicineFlask,q,.81f,m.Angle*m.X.x,m.Amplitude);
        for(int i=-1;i<=1;i+=2)
        {
            var tip=spout+m.X*.29f+m.Y*.21f*i+Vector2.down*.61f;
            Drop(l,spout,tip,Vector2.up*.43f,Repeat(m.Angle*1.79f+i*.17f,1),.14f,c,m.Amplitude);
        }
    }
}
