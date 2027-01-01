using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>从工契交割和款项变动取两端与数量。签订、估价、押金、验收、失信分别取样。</summary>
internal static partial class Brushwork
{
    /// <summary>旧印内有行列，外有两道朱边。印泥刚落下时朱色先从印心向边缘晕开。</summary>
    private static void Wax(InkLines l,Vector2 mid,float r,float press,in Pigment c,float a,int sign=0,bool rear=false)
    {
        var x=new Vector2(.89f,.21f)*r;var z=new Vector2(-.23f,.79f)*r;
        Plane(l,mid-x-z,mid+x-z,z*2,"#fce5a8",a*.96f,rear);
        for(int j=-1;j<=1;j+=2)
        {
            l.Line(mid+x*j-z,mid+x*j+z,.107f,c.Mid,a,rear);
            l.Line(mid+z*j-x,mid+z*j+x,.114f,c.Base,a,rear);
        }
        Inscribe(l,mid,x*.87f,z*.87f,press,c.Mid,a,rear,sign);
    }

    /// <summary>朱印先从腕下飞白的一线起笔，封到施术线路的末端。印形不越过被截住的位置。</summary>
    internal static void RedStamp(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working,wide=(p.Contents&1)==0?.69f:1.13f;
        var start=p.At+Vector2.up*.89f;
        if(p.Section.sqrMagnitude<.001f)
        {
            Wax(l,start,wide,t,c,a,3);return;
        }
        var end=start+p.Section;
        float u=Window(t,.27f,.54f);
        var seal=Vector2.Lerp(start,end,u);
        for(int j=-1;j<=1;j+=2)
        {
            var side=p.Y*(j*wide*.36f);
            Strand(l,start+side,seal+side,p.Y*(.19f*j),.043f,p.Time,.13f,c.Mid,a);
        }
        l.Part(p.Section.y*u);
        Wax(l,seal,wide,.61f+.39f*u,c,a,3);
        Glint(l,seal+Vector2.up*.31f,.34f*Sin(t*PI),t,c,a);
    }

    /// <summary>客契以双方站位为据，起手一卷净帛，交割后才分主客两个押印。</summary>
    internal static void TwoSeals(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var at=p.At+Vector2.up*.73f;
        var d=p.Section*t*.49f;
        l.Part(d.y);
        var page=at+d;
        Scroll(l,page,new(.98f,.097f),Vector2.up*1.26f,.133f,.041f,a);
        if(t<=0)return;
        Inscribe(l,page+Vector2.up*.81f,Vector2.right*.34f,Vector2.up*.41f,2*t,c.Base,a,false,2);
        for(int j=0;j<2;j++)
        {
            float u=Window(t,j*.27f,.53f+j*.31f);
            var source=at+p.Section*j;
            var target=page+new Vector2(j-.51f,.43f);
            Wax(l,Vector2.Lerp(source,target,u),.29f,u,j==0?c:Pigment.Bronze,a*u,j+1);
        }
    }

    /// <summary>比对旧印时两半骑缝靠拢，只验一遍，不再盖一枚交割印。</summary>
    internal static void MatchProof(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:Window(p.Phase,.03f,.68f);
        var middle=p.At+(p.ActionAge<0?Vector2.zero:p.Section*.51f)+Vector2.up*.91f;
        l.Part(middle.y-p.Ground-.91f);
        for(int j=-1;j<=1;j+=2)
        {
            var q=middle+Vector2.right*(j*(1.06f-.68f*t));
            Slab(l,q,new(.31f,.039f),new(-.16f,.26f),Vector2.up*.61f,c,a);
            for(int i=0;i<3;i++)
            {
                var notch=q+Vector2.up*(i*.147f+.19f);
                l.Line(notch,notch-Vector2.right*j*.39f,.081f,c.Core,a);
            }
        }
        if(t>.81f)Glint(l,middle+Vector2.up*.37f,.37f,.77f,c,a*t);
    }

    /// <summary>一金退款、两金返还保金，分别沿已付方向过手，留在契页上的朱批随后收掉。</summary>
    internal static void Refund(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        float bill=.79f+.24f*Clamp01(p.Scale-1);
        var page=p.At-p.Stroke+new Vector2(-1.48f,1.39f-.41f*t);
        var right=Turn(Vector2.right,-.17f-.34f*t);
        l.Part(-p.Stroke.y);
        Scroll(l,page,right*(bill*(1-.57f*t)),Vector2.up*1.23f,.11f,.051f,a);
        var mid=page+Vector2.up*.61f;
        Wax(l,mid,.42f*(1-.43f*t),1-t,Pigment.Flame,a,5);
        if(p.ActionAge<0)return;
        // 钱袋实际发生变化后才销账。朱线先划过原押，再让钱从两人之间翻出去。
        var mark=mid-(right+Vector2.up)*.51f;
        l.Line(mark,mark+(right+Vector2.up)*1.04f*Window(t,.01f,.29f),.137f,c.Edge,a);
        Tender(l,p,RoundToInt(p.Extrusion.x),2.51f,c,a,toss:true);
    }

    /// <summary>双轴封契。纸带先向货主卷拢，货物确已核验才落封蜡。</summary>
    internal static void WaxProof(InkLines l,in InkPose p,in Pigment c)
    {
        bool wait=p.ActionAge<0;
        float t=wait?0:p.Phase,a=p.Working;
        float unroll=wait?Window(p.Phase,0,.71f):1;
        float shut=Window(t,.04f,.61f);
        var at=p.At+(wait?Vector2.zero:p.Section*Window(t,0,.44f));
        l.Part(at.y-p.Ground);
        var toe=at+new Vector2(.31f,.78f+.63f*unroll+.43f*Sin(t*PI));
        var edge=Turn(Vector2.right,.13f-.22f*shut);
        var up=Vector2.Perpendicular(edge);
        float spread=.29f+.97f*unroll*(1-shut);
        Scroll(l,toe,edge*spread,up*1.76f,.161f,.089f*(1-shut),a);
        var hub=toe+up*.86f;
        for(int j=-1;j<=1;j+=2)
        {
            var q=hub+edge*(j*spread*.47f);
            Inscribe(l,q,edge*(spread*.31f),up*.61f,unroll,c.Edge,a*(1-shut),false,j+3);
            if(wait)continue;
            // 绫带从两侧斜上方落向卷心。收紧之前保留弯垂的带尾。
            var root=hub+edge*(j*spread)+up*.17f*j;
            var tip=hub+edge*(j*(1-shut)*1.37f)+up*((1-shut)*.83f);
            Strand(l,root,tip,up*(-.67f*(1-shut)),.141f,p.Time,.06f,c.Mid,a);
        }
        if(wait)return;
        float melt=Window(t,.29f,.69f);
        Drop(l,hub+up*1.37f,hub,edge*.17f,melt,.21f,c,a*melt);
        if(t>.53f)Gloss(l,hub,.35f*Window(t,.53f,.71f),.91f,c,a);
        if(t>.69f)Glint(l,hub+edge*.18f,.31f*Sin(Window(t,.69f,.97f)*PI),.77f,c,a);
    }

    /// <summary>担保先交出两枚钱，质押的记号停在对方一端，验收前不自动收回。</summary>
    internal static void Earnest(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        Tender(l,p,RoundToInt(p.Extrusion.x),1.27f,c,a);
        if(t==0)return;
        var q=p.At+p.Section+Vector2.up*.93f;
        l.Part(p.Section.y);
        Knot(l,q,.31f,t,Pigment.Flame,a*Window(t,.37f,.79f));
        Arc(l,q,Vector2.right*.49f,Vector2.up*.53f,.51f,5.91f*t,.091f,c,a);
    }

    /// <summary>弃约先退应退的垫付，没有退款就不补画钱币。半契分别回弹，运债压在弃约者头上。</summary>
    internal static void BrokenPromise(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        bool returned=(p.Contents&(int)PracticeStep.Paid)!=0;
        if(returned)Tender(l,p,RoundToInt(p.Extrusion.x),.47f,Pigment.Bronze,a);
        var q=p.At+Vector2.up*1.19f;
        float release=Window(t,.23f,.79f);
        for(int j=-1;j<=1;j+=2)
        {
            var at=q+new Vector2(j*(.21f+.61f*release),.43f*Sin(PI*release));
            Charm(l,at,new Vector2(j*.34f*release,-.91f),.23f,p.Time,release*.93f,c,a);
        }
        if(t>.34f)Knot(l,q+Vector2.up*.61f,.31f,release,c,a);
    }

    /// <summary>墨押使双契沿锁定的真线相向而合，末一掌未合时仍能看见缝隙。</summary>
    internal static void PairedDeeds(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase;
        var origin=p.At+Vector2.up*1.29f;
        var target=origin+p.Section;
        bool struck=p.Section.sqrMagnitude>.001f;
        float f=struck?Window(t,.21f,.68f):0;
        for(int i=-1;i<=1;i+=2)
        {
            var d=p.Y*i*(.84f-.61f*f);
            var contact=target+d;
            if(struck)Strand(l,origin,contact,d*.36f,.069f,p.Time,.079f,c.Mid,a);
            l.Part(contact.y-origin.y);
            Charm(l,contact,Vector2.down*1.13f-d*.11f,.29f,p.Time+i,0,c,a);
        }
        if(f>.61f)Wax(l,target-Vector2.up*.56f,.34f,f,c,a,5);
    }

    /// <summary>契箭折纸为翎，铁笔为锋，卷边仍能看见赭红的签押。</summary>
    internal static void OathSpike(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        Trail(l,p,r*2.67f,.073f,c,a,.11f);
        var root=p.At-p.X*r*.94f;
        var tip=p.At+p.X*r*1.21f;
        Needle(l,tip,root,r*.73f,Pigment.Steel,a,p.Behind);
        for(int j=-1;j<=1;j+=2)
        {
            var q=root+p.Y*j*.47f;
            l.Face(q,root,p.At,"#ffdf9e",a,p.Behind);
            l.Line(q,p.At,.08f,c.Mid,a,p.Behind);
        }
        l.Spot(root,r*.17f,c.Base,a,p.Behind);
    }

    /// <summary>禁契四角各有真实的契边，斩断后纸帛在那个方向敞开。</summary>
    internal static void DeedCorners(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        if(b.Landed==0)Wax(l,p.At,.79f,p.Phase,c,p.Working,4,true);
        for(int i=0;i<b.Total;i++)
        {
            if(!b.Live(i))continue;
            var foot=b.Foot(i);var x=b.Bar(i);
            l.Part(foot.y-p.Ground);
            b.Edge(l,i,c.Lit);
            var height=Vector2.up*(1.31f+.19f*Sin(3*p.Time+i));
            Scroll(l,foot,x,height,.091f,.11f,b.A*.79f);
            Wax(l,foot+height*.54f,.43f,b.T,c,b.A,i);
        }
    }

    /// <summary>天地契书左右两翼展开契页，金书三誓分列三简，至高处才落下伏螭大印。</summary>
    internal static void HeavenCovenant(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var q=p.At+Vector2.up*.96f*r;
        l.Part(1.21f);
        if(p.Seed==1){Wax(l,q+Vector2.up*r,.74f*r,a,Pigment.Flame,a,4);return;}
        int n=p.Seed==2?2:3;
        for(int i=0;i<n;i++)
        {
            float u=i-(n-1)*.5f;
            var toe=q+new Vector2(u*1.21f,.107f*Sin(i+p.Time*4))*r;
            var x=new Vector2(.59f,-.16f*u)*r;
            var h=Vector2.up*(1.71f+.21f*Abs(u))*r;
            Scroll(l,toe,x,h,.14f*r,.071f*Sin(4*p.Time),a*.91f);
            Inscribe(l,toe+h*.51f,x*.84f,h*.39f,a,c.Edge,a,false,i+1);
        }
        if(p.Seed==4)l.Picture(T.CrouchingChi,q+Vector2.up*2.17f*r,r*1.31f,0,a);
    }
}
