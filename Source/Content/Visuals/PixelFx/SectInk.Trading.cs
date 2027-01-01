using UnityEngine;
using static UnityEngine.Mathf;
using T=Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class SectInk
{
    internal static readonly InkPattern Counting=ThreadInk.Flight(T.Abacus,2,1.37f,true);
    internal static readonly InkPattern Cash=ThreadInk.Flight(T.Coin,6,2.68f);
    internal static readonly InkPattern LeadWeight=ThreadInk.Court(T.HotSteel,2,.53f,2.71f);
    internal static readonly InkPattern FlagArrow=ThreadInk.Flight(T.BattleFlag,3,1.43f);
    internal static readonly InkPattern TrailSpike=ThreadInk.Eddy(T.Plumb,3,3.9f,.21f);
    internal static readonly InkPattern RearBlade=ThreadInk.Flight(T.Sabre,2,2.54f,true);
    internal static readonly InkPattern RedMark=ThreadInk.Eddy(T.Dispatch,2,-2.83f,.27f);
    internal static readonly InkPattern TwinDeed=ThreadInk.Court(T.Dispatch,2,.74f,3.89f);
    internal static readonly InkPattern Edict=ThreadInk.Flight(T.RedLot,4,1.84f,true);

    internal static void GoldenStore(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Time,s=p.Scale,a=p.Working;
        l.Spot(p.At,s*.61f,"#532934",a*.55f,true,.49f);
        var foot=p.At;
        for(int j=0;j<3;j++)
        {
            float stage=Clamp01(t*2.23f-j*.73f);
            float lift=SmoothStep(0,1,stage);
            var at=foot+Vector2.up*((.16f+.33f*j)*s*lift);
            l.Part(-s*(.07f*j+.03f));
            float width=s*(.85f-.126f*j);
            l.Picture(T.GoldenEaves,at,width,.064f*Sin(PI*stage),a*lift);
            for(int k=-1;k<=1;k+=2)
            {
                var corner=at+new Vector2(k*.39f,.02f)*width;
                var bell=corner+new Vector2(.038f*Sin(t*4-j-k),-.16f)*width;
                l.Line(corner,bell,s*.019f,"#c53822",a*lift);
                l.Picture(T.Coin,bell,.09f*s,0,a*lift);
            }
        }
        for(int j=0;j<13;j++)
        {
            float u=Repeat(j*.29f+t*.69f,1);
            float phi=j*2.4f+t*2.84f;
            var money=Rim(p,phi,1-u*.86f);
            l.Part(money.y-p.At.y);
            l.Picture(T.Coin,money+Vector2.up*(.64f*s*u*u),s*.163f,t*5+j,a*Sin(PI*u),Sin(phi)>0);
        }
    }

    private static void Pennant(InkLines l,Vector2 at,float size,float t,float a)
    {
        l.Spot(at,.19f*size,"#32192a",a*.58f,true,.43f);
        var top=at+Vector2.up*.86f*size;
        l.Line(at,top,.071f*size,"#522339",a);
        l.Line(at+Vector2.left*.021f*size,top,.029f*size,"#ffc968",a);
        for(int j=0;j<8;j++)
        {
            float u=j/8f;
            float wave=Sin(t*6.3f-u*5);
            float x=u*(.71f+.05f*wave);
            var spot=top+new Vector2(x,.083f*wave-.061f)*size;
            float h=(.322f-.16f*u*u)*size;
            l.Line(spot,spot-Vector2.up*h,size*.104f,wave>.1f?"#fa4c35":"#a32030",a);
            l.Spot(spot-Vector2.up*h,size*.046f,"#ffcf60",a);
            if(j is 2 or 3 or 4)l.Spot(spot-Vector2.up*(h*.48f),size*.062f,"#ffde79",a);
        }
    }
    internal static void BannerScreen(InkLines l,in InkPose p,in Pigment c)
    {
        float h=Max(.09f,p.Y.magnitude);
        for(int j=-1;j<=1;j++)Pennant(l,p.Point(.75f*j,0),h,p.Time+j,1);
        l.Line(p.Point(-1,.44f),p.Point(1,.44f),h*.057f,"#ffad5e",.8f);
    }

    /// <summary>旗阵护住当中一车。断旗的方向同时失去牵绳与承力面。</summary>
    internal static void Escort(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale,t=p.Time,a=p.Working;
        for(int i=0;i<4;i++)
        {
            if(i>=p.Extrusion.x||(p.Contents&1<<i)!=0)continue;
            var at=Node(p,i);
            l.Part(at.y-p.At.y);
            Pennant(l,at,.513f*s,t+i*.46f,a);
            int next=(i+1)%4;
            if(next>=p.Extrusion.x||(p.Contents&1<<next)!=0)continue;
            var last=at+Vector2.up*(.144f*s);
            for(int n=1;n<=8;n++)
            {
                float f=n/8f;
                var knot=Vector2.Lerp(at,Node(p,next),f)+Vector2.up*((.144f-.31f*f*(1-f))*s);
                l.Line(last,knot,.026f*s,n%2==1?"#ffa651":"#8e2e27",a);
                last=knot;
            }
        }
        l.Part(0);
        l.Spot(p.At,.37f*s,"#421f34",a*.47f,true,.51f);
        l.Picture(T.FreightCart,p.At+Vector2.up*s*(.16f+.013f*Cos(t*8)),.48f*s,.052f*Sin(t*5),a);
    }

    /// <summary>两根轴向左右分开。落下的朱印依次接上活着的契角。</summary>
    internal static void Parchment(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale,t=p.Time,a=p.Working;
        float u=SmoothStep(0,1,Clamp01(t*1.42f));
        var at=p.At+Vector2.up*(.29f+.04f*Sin(t*4))*s;
        for(int j=0;j<4;j++)
        {
            if(j>=p.Extrusion.x||(p.Contents&1<<j)!=0)continue;
            var seal=Node(p,j);
            l.Part(seal.y-p.At.y);
            l.Picture(T.Dispatch,seal,.28f*s,.22f*Cos(4*t-j),a);
            l.Line(seal,at,.027f*s,"#fb6856",a*.79f,true);
            var spot=Vector2.Lerp(seal,at,p.Phase);
            l.Spot(spot,s*.069f,"#ffedb3",a);
        }
        l.Part(-.23f*s);
        for(int j=-5;j<=5;j++)
        {
            var head=at+new Vector2(.07f*j*u,.22f-.037f*Cos(j*.61f))*s;
            var tail=head-Vector2.up*.46f*s;
            l.Line(head,tail,.079f*s,Abs(j)==5?"#813d25":j%2==0?"#ffecae":"#fff2bc",a);
            if(Abs(j)>3)continue;
            for(int i=0;i<4;i++)
            {
                float y=.089f*(i+1);
                var start=head-Vector2.up*(s*y);
                float alpha=a*Clamp01(t*4-(4-j)*.34f-.21f*i);
                l.Line(start,start+new Vector2(.023f*Cos(j+i*2),-.038f)*s,.022f*s,"#493144",alpha);
            }
        }
        if(u>.96f)
        {
            var stamp=at+new Vector2(.186f,-.138f)*s;
            l.Spot(stamp,.094f*s,"#b82c21",a);
            l.Spot(stamp,.046f*s,"#ff9761",a);
        }
    }
}
