using UnityEngine;
using static UnityEngine.Mathf;
using T=Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class SectInk
{
    internal static readonly InkPattern Grit=ThreadInk.Eddy(T.HotSteel,4,5.38f,.31f);
    internal static readonly InkPattern Quench=ThreadInk.Flight(T.ForgeHead,3,1.76f,true);
    internal static readonly InkPattern HotBlade=ThreadInk.Flight(T.LongEdge,4,1.78f,true);
    internal static readonly InkPattern Origami=ThreadInk.Eddy(T.PaperWing,2,4.16f,.16f);
    internal static readonly InkPattern Furl=ThreadInk.Flight(T.Paper,5,2.71f);
    internal static readonly InkPattern PaperShadow=ThreadInk.Court(T.PaperMan,3,.68f,3.3f);
    internal static readonly InkPattern Condenser=ThreadInk.Flight(T.DewGlass,3,2.61f,true);
    internal static readonly InkPattern VenomThread=ThreadInk.Eddy(T.Herb,4,-4.67f,.17f);
    internal static readonly InkPattern AcidDrops=ThreadInk.Court(T.Drop,5,.62f,2.44f,true);

    /// <summary>锤随真实锻次落到砧面。击点不动，火星在落锤后沿抛物线四散。</summary>
    internal static void BlastForge(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale,t=p.Time,a=p.Working;
        var table=p.At+Vector2.up*.116f*s;
        var billet=table+new Vector2(-.04f,.059f)*s;
        l.Spot(p.At,.49f*s,"#2e2035",.59f*a,true,.54f);
        for(int j=0;j<11;j++)
        {
            float phi=2*PI*j/11;
            var vent=Rim(p,phi,.77f+.08f*Sin(j*2+t));
            l.Part(vent.y-p.At.y);
            l.Spot(vent,.131f*s,c.Base,a*.39f,true,.58f);
            l.Picture(T.Fire,vent,s*(.143f+.04f*Sin(t*8-j)),.21f*Cos(phi),a,Sin(phi)>0);
        }
        l.Part(0);
        l.Picture(T.SmithsBlock,table,.73f*s,0,a);
        l.Picture(T.HotSteel,billet,.36f*s,0,a);
        float beat=Clamp01(p.Phase);
        int side=((int)p.Extrusion.x&1)==0?-1:1;
        for(int k=-1;k<=1;k+=2)
        {
            float swing=k==side?SmoothStep(0,1,beat*1.52f):1-Pow(beat,4);
            var hand=table+new Vector2(k*.69f,.37f)*s;
            var hit=billet+new Vector2(k*(.07f+.227f*swing),.118f+.67f*swing)*s;
            l.Part(k*.019f*s);
            l.Line(hand,hit,s*.093f,"#533334",a);
            l.Line(hand+Vector2.up*.023f*s,hit,s*.039f,"#ce7c37",a);
            l.Picture(T.ForgeHead,hit,s*.35f*k,k*(.12f-.65f*swing),a);
        }
        for(int i=0;i<18;i++)
        {
            float f=Clamp01(beat*(1.25f+.25f*Cos(i)));
            var away=new Vector2(.86f*Cos(i*2.4f),.39f*Sin(i*2.4f))*s;
            var spark=billet+away*f+Vector2.up*(f*(1-f)*s*(.71f+.66f*Abs(Cos(i))));
            l.Line(spark,spark+away*.067f,.023f*s,i%2==1?"#ffd250":"#fff9c3",a*(1-f));
        }
    }

    private static void Bird(InkLines l,Vector2 foot,float size,float beat,float sign,float a,bool rear)
    {
        l.Picture(T.PaperWing,foot+new Vector2(.086f,.014f+.12f*beat)*size,size*.69f*sign,.7f+.71f*beat,a,true);
        l.Picture(T.FoldedBird,foot,.91f*size*sign,.09f*beat,a,rear);
        l.Picture(T.PaperWing,foot+new Vector2(-.09f*sign,-.05f+.13f*beat)*size,-size*.68f*sign,-.54f*sign*beat,a,rear);
    }

    internal static void Crane(InkLines l,in InkPose p,in Pigment c)
    {
        Wake(l,p,Pigment.Bronze,1.76f,.087f);
        Bird(l,p.At,p.Scale*1.46f,Sin(p.Time*12),Sign(p.X.x),p.Working,p.Behind);
    }

    /// <summary>叠纸展开成城，纸鹤顺着尚未坍塌的外墙巡行。</summary>
    internal static void Papercity(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale,t=p.Time,a=p.Working;
        for(int j=0;j<4;j++)
        {
            if(j>=p.Extrusion.x||(p.Contents&1<<j)!=0)continue;
            var start=Node(p,j);
            l.Part(start.y-p.At.y);
            float lift=SmoothStep(0,1,Clamp01(t*2.18f-j*1.55f));
            l.Spot(start,.23f*s,"#4e3246",a*.48f,true,.52f);
            l.Picture(T.PaperHouse,start+Vector2.up*(.17f*lift*s),.38f*s,.21f*(1-lift),lift*a);
            int next=(j+1)%4;
            if(next>=p.Extrusion.x||(p.Contents&1<<next)!=0)continue;
            var end=Node(p,next);
            for(int m=1;m<=5;m++)
            {
                var wall=Vector2.Lerp(start,end,m/6f);
                l.Part(wall.y-p.At.y);
                l.Picture(T.Paper,wall+Vector2.up*.06f*s,.189f*s,.32f*Cos(m*3),a*.83f);
            }
            var u=Repeat(t*.53f+j*.23f,1);
            var at=Vector2.Lerp(start,end,u);
            l.Part(at.y-p.At.y);
            Bird(l,at+Vector2.up*(.33f+.21f*Sin(u*PI))*s,s*.29f,Sin(12*t-j),Sign(end.x-start.x),a,false);
        }
    }

    /// <summary>外围取露，升入曲管，凝成一滴才落进玉瓶。</summary>
    internal static void Alembic(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale,t=p.Time,a=p.Working;
        var neck=p.At+Vector2.up*.408f*s;
        Ring(l,p,Pigment.Jade,.87f,.49f);
        for(int i=0;i<7;i++)
        {
            float angle=i*PI*2/7+.52f*t;
            var foot=Rim(p,angle,.91f);
            l.Part(foot.y-p.At.y);
            l.Picture(T.FleckLeaf,foot,s*.263f,angle+.23f*Sin(t*4-i),a);
            float u=Repeat(t*.67f-i*.31f,1);
            Vector2 last=foot;
            for(int j=1;j<=9;j++)
            {
                float f=u*j/9;
                var now=Vector2.Lerp(foot,neck,f)+Vector2.up*(.57f*s*Sin(PI*f));
                l.Line(last,now,.023f*s,"#aefff1",a*f*.67f,Sin(angle)>0);
                last=now;
            }
            l.Picture(T.Drop,last,s*(.104f+.065f*u),-.23f*Cos(angle),a,Sin(angle)>0);
        }
        l.Part(-.16f*s);
        l.Spot(p.At,.38f*s,"#155061",.5f*a,true,.47f);
        l.Picture(T.DewGlass,p.At+Vector2.up*.183f*s,.421f*s,.07f*Sin(t*4),a);
    }
}
