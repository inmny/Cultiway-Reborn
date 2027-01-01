using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>算盘、货匣和钱串沿已经履行的价款或实物交接运动。问价不能冒作成交。</summary>
internal static partial class Brushwork
{
    /// <summary>算盘珠沿真实横档滑动，拨到梁上的珠数取本笔成交或估价，不补虚构的银钱。</summary>
    private static void Abacus(InkLines l,Vector2 q,float r,int number,float progress,in Pigment c,float a)
    {
        var x=new Vector2(.94f,.117f)*r;var y=new Vector2(-.16f,.61f)*r;
        var foot=q-y;
        Plane(l,foot-x,foot+x,y*2,c.Edge,a*.73f);
        for(int j=-1;j<=1;j+=2)
        {
            l.Line(q+x*j-y,q+x*j+y,.152f*r,c.Mid,a);
            l.Line(q+y*j-x,q+y*j+x,.151f*r,c.Mid,a);
        }
        var beam=q+y*.21f;
        l.Line(beam-x,beam+x,.123f*r,c.Lit,a);
        int divisor=1;
        for(int j=0;j<4;j++,divisor*=10)
        {
            var d=x*(.69f-.46f*j);
            var pole=q+d;
            l.Line(pole-y,pole+y,.069f,c.Lit,a);
            int digit=number/divisor%10;
            float shift=Window(progress,.07f*j,.53f+.07f*j);
            Gloss(l,pole+y*(.76f-(digit>=5?.31f*shift:0)),.151f*r,.56f,c,a);
            for(int i=0;i<4;i++)
            {
                float step=i<digit%5?shift*.31f:0;
                Gloss(l,pole+y*(-.239f-.19f*i+step),.151f*r,.56f,i<digit%5?c:Pigment.Rock,a);
            }
        }
    }

    /// <summary>货匣板缝、锁和防拆纸条分层。封存时才出现锁舌与印纸。</summary>
    private static void Crate(InkLines l,Vector2 q,float r,float seal,in Pigment c,float a)
    {
        var x=new Vector2(.64f,.12f)*r;var z=new Vector2(-.27f,.37f)*r;
        var up=Vector2.up*.73f*r;
        Shade(l,q,.93f*r,a);
        Slab(l,q,x,z,up,c,a);
        for(int j=-1;j<=1;j+=2)
        {
            var front=q-z+x*j*.61f;
            l.Line(front,front+up,.119f*r,c.Edge,a);
            l.Line(front+up,front+up+z*2,.126f*r,c.Base,a);
        }
        var hinge=q-z+up*.43f;
        l.Line(hinge-x,hinge+x,.083f,c.Edge,a);
        if(seal<=0)return;
        Arc(l,hinge+up*.17f,Vector2.right*.16f*r,Vector2.up*.19f*r,0,PI*seal,.081f,Pigment.Bronze,a);
        Gloss(l,hinge,.21f*r,.81f,Pigment.Bronze,a*seal);
        l.Line(q+up+x*.61f-z*.41f,q+up-x*.61f+z*.41f,.16f*r,"#e7dbc4",a*seal);
        l.Spot(q+up,r*.14f,"#df3927",a*seal);
    }

    /// <summary>钱途固定在双方的当时位置。多枚钱分拍过手，尚未交割时只看见钱囊。</summary>
    private static void Tender(InkLines l,in InkPose p,int count,float curve,in Pigment c,float a,bool toss=false)
    {
        float size=toss?.49f:.27f;
        if(p.ActionAge<0){Knot(l,p.At+Vector2.up*.79f,.34f,p.Phase,c,a);return;}
        int n=Clamp(count,1,5);
        var from=p.At+Vector2.up*.84f;
        for(int j=0;j<n;j++)
        {
            float t=Window(p.Phase,.083f*j,.59f+.083f*j);
            // 去向与落点只取实际交割。高抛时钱从纸上离手，向收钱一方翻过钱眼。
            var travel=p.Section*t;
            float leap=4*t*(1-t);
            float spin=t*PI*2+(toss?.53f*j:0);
            var q=from+travel+Vector2.up*(curve*leap);
            l.Part(travel.y);
            if(toss&&leap>.09f)
            {
                Shade(l,p.At+travel,size*.85f,a*.53f);
                float prior=Max(0,t-.117f);
                var tip=from+p.Section*prior+Vector2.up*(curve*4*prior*(1-prior));
                l.Line(tip,q,size*.19f,c.Lit,a*leap*.83f);
                if(j==0)Glint(l,q+Vector2.up*size*.89f,leap*size*.64f,spin,c,a);
            }
            Cash(l,q,size,spin,c,a);
        }
    }

    /// <summary>走盘珠离开原档后仍绕木心转，槽孔在转动中显出。</summary>
    internal static void Reckoning(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        if(p.ActionAge<0)Abacus(l,p.At-p.X*r*.71f,r*1.43f,12,p.Phase,c,a);
        Trail(l,p,r*2.71f,.17f*r,c,a,.08f);
        var axis=Turn(p.X,.43f*Sin(9*p.Time));
        l.Line(p.At-axis*r,p.At+axis*r,.113f,c.Base,a,p.Behind);
        Gloss(l,p.At,r*.71f,.81f,c,a,p.Behind);
        var hole=p.At+axis*r*.31f;
        l.Spot(hole,.21f*r,c.Edge,a,p.Behind,.64f);
        Glint(l,hole-p.Y*.16f,r*.31f,p.Time*4,c,a,p.Behind);
    }

    /// <summary>鉴宝只照在手原件。验光扫过纹理，不提前起价。</summary>
    internal static void Appraise(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=p.At+new Vector2(-.91f,.79f);
        if(t>0)Facet(l,q-Vector2.up*.63f,q+Vector2.up*.71f,Vector2.right*.47f,Pigment.Jade,a);
        var lens=q+new Vector2(-.43f+.79f*t,.39f*Sin(PI*t));
        l.Line(lens+new Vector2(.33f,-.31f),lens+new Vector2(.89f,-.84f),.14f,c.Mid,a);
        l.Spot(lens,.51f,Pigment.Glass.Lit,.29f*a);
        Arc(l,lens,Vector2.right*.51f,Vector2.up*.49f,0,6.28f,.117f,c,a);
        if(t>0)Glint(l,lens,.21f,t,c,a);
    }

    /// <summary>估值拨的是真价钱，只出数字，不能画出尚未支付的金钱。</summary>
    internal static void PriceScale(InkLines l,in InkPose p,in Pigment c)
    {
        var q=p.At+new Vector2(-1.31f,1.13f);
        Abacus(l,q,1.13f,Max(0,RoundToInt(p.Extrusion.x)),p.ActionAge<0?0:p.Phase,c,p.Working);
        if(p.ActionAge>=0)
        {
            var finger=q+new Vector2(.71f-p.Phase*1.36f,-.51f);
            Palm(l,finger,Vector2.up,.49f,.43f,1,c,p.Working);
        }
    }

    /// <summary>两匣从各自持有人手里交错而过。双方原料不在画面上变成同一件。</summary>
    internal static void TradeCrates(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge<0){Crate(l,p.At+Vector2.left,.74f,0,c,p.Working);return;}
        for(int j=0;j<2;j++)
        {
            float u=Window(p.Phase,.043f+.11f*j,.73f+.13f*j);
            float f=j==0?u:1-u;
            var d=p.Section*f+p.Y*((1-2*j)*Sin(PI*u)*.73f);
            l.Part(d.y);
            Crate(l,p.At+d+Vector2.up*(.31f+Sin(PI*u)*.61f),.87f,0,j==0?c:Pigment.Steel,p.Working);
        }
    }

    /// <summary>借支自委托人钱袋起，账页仍在收款的一方。</summary>
    internal static void Advance(InkLines l,in InkPose p,in Pigment c)
    {
        Tender(l,p,RoundToInt(p.Extrusion.x),.89f,c,p.Working);
        if(p.ActionAge>=0)
        {
            var page=p.At+p.Section+new Vector2(-.61f,.69f);
            l.Part(p.Section.y);
            Scroll(l,page,new(.39f,.07f),Vector2.up*.57f,.112f,.011f,p.Working);
            Inscribe(l,page+Vector2.up*.27f,Vector2.right*.36f,Vector2.up*.24f,p.Phase,c.Base,p.Working);
        }
    }

    /// <summary>散财手向外送，只有实收才有另一只手接钱。</summary>
    internal static void GiveCoin(InkLines l,in InkPose p,in Pigment c)
    {
        Tender(l,p,1,1.37f,c,p.Working);
        Palm(l,p.At+Vector2.up*.71f,p.X,.47f,p.Phase,1,c,p.Working);
        if(p.ActionAge<0)return;
        l.Part(p.Section.y);
        Palm(l,p.At+p.Section+Vector2.up*.71f,-p.X,.57f,1-p.Phase,-1,c,p.Working*p.Phase);
    }

    /// <summary>贯钱绳由弛到紧，牵向实际勾住的那个人，未着力便不向外铺满钱串。</summary>
    internal static void StrungCash(InkLines l,in InkPose p,in Pigment c)
    {
        var root=p.At+Vector2.up*.81f;
        float t=p.Phase,a=p.Working;
        int n=Clamp(CeilToInt(p.Section.magnitude*1.73f),1,16);
        var bow=Vector2.down*(.97f-.87f*Window(t,.29f,.61f));
        if(n>1)Strand(l,root,root+p.Section,bow,.039f,p.Time,.087f,"#c3422a",a);
        for(int j=0;j<=n;j++)
        {
            float f=j/(float)n;
            var q=root+p.Section*f+bow*(4*f*(1-f));
            l.Part(p.Section.y*f);
            Cash(l,q,.21f,j*.76f+5*t,c,a);
        }
    }

    /// <summary>衡轻重的铜权中央收腰，铜环缓摆，影子先从身下落过。</summary>
    internal static void BronzeWeight(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var toe=p.At-Vector2.up*.61f*r;
        Shade(l,new(p.At.x,p.Ground),r,a,Max(0,p.At.y-p.Ground));
        Slab(l,toe,new Vector2(.71f,.17f)*r,new Vector2(-.19f,.36f)*r,Vector2.up*.24f*r,c,a,p.Behind);
        Gloss(l,p.At,r*.74f,.77f,c,a,p.Behind);
        var top=p.At+Vector2.up*.69f*r;
        Arc(l,top,Vector2.right*r*(.24f+.13f*Sin(7*p.Time)),Vector2.up*.37f*r,0,6.21f,.113f,c,a,p.Behind);
        l.Line(p.At+Vector2.left*.34f*r,p.At+Vector2.right*.34f*r,.091f,c.Core,a,p.Behind);
    }

    /// <summary>宝楼前的算盘珠从外围汇入，楼层按真实起势拍数出现。</summary>
    internal static void EavesOfGold(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        int floors=Min(3,(int)p.Extrusion.x);
        for(int i=0;i<floors;i++)
        {
            var q=p.At+Vector2.up*(.71f*i);
            Plinth(l,q,.97f-.13f*i,.61f,c,a);
            Roof(l,q+Vector2.up*.61f,1.43f-.16f*i,.51f,.21f,Pigment.Rock,a);
        }
        for(int j=0;j<7;j++)
        {
            var d=Ray(p.Time*2+j*.897f)*r*(.79f-.51f*p.Phase);
            l.Part(d.y);
            Cash(l,p.At+d+Vector2.up*.43f,.24f,p.Time*5+j,c,a);
        }
    }

    /// <summary>万宝金楼一侧珠帘垂落，另一侧楼上悬秤，阁心藏正在拨动的四档算珠。</summary>
    internal static void MerchantHall(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var q=p.At+Vector2.up*1.89f*r;
        l.Part(1);
        // 算盘的读数记余数，盘下的珠坠标明每一路。损一档时不让其余珠坠挪到空位。
        Abacus(l,q,r,Max(1,p.Contents),p.Phase,c,a);
        var rows=new RankLine(p,l.Detail<.26f?5:11);
        if(rows.Slots>1)
            for(int j=0;j<rows.Slots;j++)
            {
                if(!rows.Present(j))continue;
                float u=2*j/(float)(rows.Slots-1)-1;
                var beam=q+new Vector2(.91f*u+.16f,.117f*u-.61f)*r;
                var bead=beam+new Vector2(.12f*Sin(p.Time*5+j),-.17f-.39f*rows.Open(j))*r;
                bead+=rows.Lean(j,.13f*r);
                l.Line(beam,bead,.063f,c.Mid,a);
                Gloss(l,bead,(rows.Waiting(j)?.153f:.107f)*r,.79f,c,a);
            }
        if(p.Seed>=3)Roof(l,q+Vector2.up*.84f*r,1.63f*r,.63f*r,.29f,Pigment.Rock,a);
        if(p.Seed==4)
        {
            for(int j=-1;j<=1;j+=2)
            {
                var top=q+new Vector2(1.26f*j,.83f)*r;
                Strand(l,top,top-Vector2.up*1.41f*r,Vector2.right*.13f,.043f,p.Time,.091f,c.Lit,a);
                if(j>0)Gloss(l,top-Vector2.up*r*1.39f,.37f*r,.79f,c,a);
                else for(int i=0;i<5;i++)Cash(l,top-Vector2.up*r*(.29f*i+.23f),.139f*r,p.Time+i,c,a);
            }
        }
    }
}
