using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>兵锋按投送、真实队列和盾面受力分开取样。枪先投影再落地，城墙不跨过缺口。</summary>
internal static partial class Brushwork
{
    /// <summary>持盾的正面始终保持原版视角，偏转时同时缩窄盾身与盾脊，不能把侧面转成水平方片。</summary>
    private static void Buckler(InkLines l,Vector2 foot,float r,float face,float tilt,
        in Pigment c,float a,bool back=false)
    {
        float width=r*(.29f+.71f*Abs(face));
        var h=Vector2.up*r;
        var x=Vector2.right*width;
        var boss=foot+h*.49f;
        var side=Turn(x*.47f,tilt);
        var head=boss+h*.59f;
        var toe=boss-h*.49f;
        l.Face(head,boss-side,toe,c.Mid,a,back);
        l.Face(head,boss+side,toe,c.Base,a,back);
        for(int j=-1;j<=1;j+=2)
        {
            var rim=boss+side*j;
            l.Line(head,rim,.11f*r,c.Lit,a,back);
            l.Line(rim,toe,.13f*r,c.Edge,a,back);
            l.Spot(rim,.083f*r,c.Core,a,back);
        }
        l.Line(head,toe,.121f*r,c.Fleck,a,back);
        Gloss(l,boss,r*.17f,.91f,Pigment.Bronze,a,back);
    }

    /// <summary>透甲芒的内锋穿过外鞘。横截面随飞行转动，内锋不偏离投送轴。</summary>
    internal static void FlyingSpearhead(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        Trail(l,p,4.13f*r,.11f*r,c,a);
        float twist=.31f+.19f*Cos(p.Time*11);
        var tip=p.At+p.X*r;
        Prism(l,p.At-p.X*r,p.Y*twist,Vector2.up*.21f*r,tip,.37f,c,a,p.Behind);
        l.Line(p.At-p.X*1.49f*r,tip,.113f*r,c.Core,a,p.Behind);
        Glint(l,tip,.31f*r,p.Time*5,c,a,p.Behind);
    }

    /// <summary>排枪中间长，两侧短，随真实扇面有先后地推出。</summary>
    internal static void VolleyPikes(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        float r=p.Scale*BeatShape.Wave(t,(p.Contents&4)!=0);
        float half=Acos(Clamp(p.Section.x,-1,1));
        int count=l.Detail>.39f?3:2;
        for(int i=-count;i<=count;i++)
        {
            float u=i/(count+.39f);
            var d=Turn(p.X,u*half);
            var q=p.At+d*r;
            float height=1.07f-.51f*Abs(u);
            var tip=q+Vector2.up*height;
            var heel=tip-d*Min(2.41f-Abs(u),.87f+r);
            l.Part(q.y-p.At.y);
            Spearhaft(l,heel,tip,.81f-.23f*Abs(u),p.Time+i,c,a);
        }
    }

    /// <summary>天穹神枪的影子先到，四次落枪分开践地。地面升势由真实的挑起回执另画。</summary>
    internal static void SkyHarpoon(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Phase;
        int landed=Clamp((int)p.Extrusion.x,0,4);
        for(int j=0;j<4;j++)
        {
            if(j>landed)break;
            float place=j==landed?1-t*t:0;
            float size=j<3?.71f:1.41f;
            var toe=p.At+(j<3?Ray(j*2.094f+.31f)*r*.57f:Vector2.zero);
            float sink=j==landed-1?Sin(PI*t)*.27f:0;
            var tip=toe+Vector2.up*(place*1.69f-sink);
            var grip=tip+new Vector2(.37f*Sin(j*3),2.91f*size);
            l.Part(toe.y-p.At.y);
            Shade(l,toe,size,a,place);
            Spearhaft(l,grip,tip,size,p.Time,c,a*(1-.31f*place),j==3);
            if(j==3)
            {
                var shoulder=grip-Vector2.up*1.07f;
                for(int k=-1;k<=1;k+=2)
                    Wing(l,shoulder,Vector2.right*k,Vector2.up,.79f,p.Time*7,.93f,.39f,c,a,true);
            }
            if(j==landed-1)Fracture(l,toe,size,t,c,a,j);
        }
    }

    /// <summary>反震先响盾脐，再把受力沿两段弧传到边缘。</summary>
    internal static void BossRush(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Phase;
        float u=p.ActionAge<0?0:Window(t,.03f,.81f);
        Shade(l,p.At,r*.51f,a);
        Buckler(l,p.At,1.39f,.84f,.13f*Sin(7*t),c,a);
        for(int j=-1;j<=1;j+=2)
        {
            var q=p.At+Vector2.up*.53f;
            Arc(l,q,p.X*(r*u),p.Y*(r*u),j*.11f,j*2.71f,.19f,c,a*(1-u*.81f),false,true,.17f);
        }
    }

    /// <summary>盾列从中心向两端落入，前一枚盾向旁边滑半步给下一枚留位。</summary>
    internal static void RankedShields(InkLines l,in InkPose p,in Pigment c)
    {
        int n=Clamp((int)p.Extrusion.x,0,3);
        for(int j=0;j<Max(1,n);j++)
        {
            float s=j==0?0:j==1?1:-1;
            float press=j==n-1?Sin(PI*p.Phase):0;
            var toe=p.At+p.Y*s*.57f+p.X*(.51f*press+.19f*(1-Abs(s)));
            l.Part(toe.y-p.At.y);
            Shade(l,toe,.73f,p.Working);
            Buckler(l,toe,1.49f,.91f-.13f*Abs(s),.13f*s,c,p.Working);
            if(press>.01f)l.Spot(toe,.47f,c.Lit,p.Working*press*.37f,true,.41f);
        }
    }

    /// <summary>守土垒以实有的盾面合城。最后一面到位才竖主旗，开口以后不能继续支住旗杆。</summary>
    internal static void IronRamparts(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        if(b.Landed==0)Buckler(l,p.At,1.31f,p.Phase,.11f,c,b.A);
        if(b.Landed==b.Total&&b.Broken==0)Pennon(l,p.At,b.Size*2.69f,-.17f,p.Time,Blood,b.A);
        for(int i=0;i<b.Total;i++)
        {
            if(!b.Live(i))continue;
            var q=b.Foot(i);
            var d=b.Normal(i);var flank=b.Bar(i);
            Panel(l,b,i,1.17f-.31f*b.Press(i),c,b.Press(i),b.A);
            var extent=flank.magnitude;
            for(int j=-1;j<=1;j+=2)
            {
                var toe=q+flank*(j*.41f);
                l.Part(toe.y-b.At.y);
                Buckler(l,toe,Min(1.43f,extent),.39f+.61f*Abs(d.y),.21f*d.x,c,b.A);
                Spearhaft(l,toe-d*.31f,toe+d*.61f+Vector2.up*1.81f,.63f,p.Time,c,b.A,false,true);
            }
        }
    }
}
