using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class SectInk
{
    internal static readonly InkPattern ScaleRay=ThreadInk.Flight(T.Plate,3,2.13f);
    internal static readonly InkPattern ScaleRidge=ThreadInk.Court(T.Plate,5,.64f,4.62f);
    internal static readonly InkPattern TailHook=ThreadInk.Eddy(T.TailFin,2,-4.1f,.18f);
    internal static readonly InkPattern Skewer=ThreadInk.Flight(T.Antler,2,3.38f,true);
    internal static readonly InkPattern CloudFin=ThreadInk.Eddy(T.TailFin,4,3.62f,.19f);
    internal static readonly InkPattern WavePearl=ThreadInk.Court(T.Drop,5,.46f,-3.84f,true);
    internal static readonly InkPattern FoxEmber=ThreadInk.Flight(T.MoonFur,4,2.44f,true);
    internal static readonly InkPattern MoonTail=ThreadInk.Eddy(T.MoonFur,3,4.35f,.29f);
    internal static readonly InkPattern SunFeather=ThreadInk.Flight(T.SunPinion,5,2.17f,true);
    internal static readonly InkPattern Rainbow=ThreadInk.Eddy(T.SunPinion,5,-4.79f,.35f);

    internal static void ScaleCurtain(InkLines l,in InkPose p,in Pigment c)
    {
        int m=l.Detail>.5f?5:3;
        float width=Min(p.X.magnitude*.43f,1.1f);
        for(int j=0;j<=3;j++)
        for(int i=-m;i<=m;i++)
        {
            float x=(i+(j%2==1?.38f:0))/m;
            float y=.13f+.21f*j-.05f*x*x;
            l.Picture(T.Plate,p.Point(x,y),width*(.72f+.14f*Cos(p.Time*6-i)),x*.23f,
                Clamp01(p.Y.magnitude*4));
        }
    }

    /// <summary>甲根按四角长出。下一角未立、或其中一角被砸碎，叠鳞便在这里缺一段。</summary>
    internal static void ScaleKeep(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,s=p.Scale;
        for(int i=0;i<4;i++)
        {
            if(i>=p.Extrusion.x||(p.Contents&1<<i)!=0)continue;
            var at=Node(p,i);
            l.Part(at.y-p.At.y);
            l.Spot(at,s*.175f,"#142635",a*.49f,true,.54f);
            l.Picture(T.Plate,at+Vector2.up*s*.21f,s*.39f,0,a);
            int next=(i+1)%4;
            if(next>=p.Extrusion.x||(p.Contents&1<<next)!=0)continue;
            var other=Node(p,next);
            for(int j=1;j<8;j++)
            {
                var point=Vector2.Lerp(at,other,j*.125f);
                float y=(.06f+.033f*Sin(p.Time*5-i-j*.52f))*s;
                l.Part(point.y-p.At.y);
                for(int m=0;m<3;m++)
                    l.Picture(T.Plate,point+Vector2.up*(y+m*.088f*s),s*.224f,.16f*Cos(m+j),a);
            }
        }
    }

    /// <summary>俯视的蛇身。短节逐节前覆，腹鳞、背脊和尾鳍在同一条脊线上转向。</summary>
    private static void Vertebra(InkLines l,Vector2 from,Vector2 to,float r,float a,bool last,bool rear)
    {
        var mid=(from+to)*.5f;
        var axis=to-from;
        l.Line(from,to,r*1.18f,"#152c3c",a,rear);
        l.Line(from,to,r*.85f,"#41775d",a,rear);
        l.Line(from+Vector2.up*r*.19f,to+Vector2.up*r*.19f,r*.27f,"#aede85",a,rear);
        l.Picture(last?T.TailFin:T.Plate,mid,(last?1.57f:1.03f)*r,Atan2(-axis.x,axis.y),a,rear);
    }

    internal static void WhipTail(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale;
        var last=p.At;
        for(int j=1;j<=11;j++)
        {
            float u=j/11f;
            var end=p.At-p.X*(s*u*2.37f)+p.Y.normalized*(s*.47f*Sin(p.Time*9-u*5)*u);
            if(p.Path!=null)
            {
                var actual=InkPose.Project(p.Path.Behind(s*2.37f*u,out float missing));
                if(missing<.04f)end=actual;
            }
            Vertebra(l,last,end,s*(.45f-.27f*u),p.Working,j==11,p.Behind);
            last=end;
        }
    }

    internal static void GreatCoil(InkLines l,in InkPose p,in Pigment c)
    {
        int steps=l.Detail>.4f?32:18;
        var last=p.At;
        for(int j=0;j<=steps;j++)
        {
            float u=(float)j/steps;
            float phi=p.Time*2.39f+u*9.87f;
            var down=Rim(p,phi,.96f-.66f*u-.119f*p.Phase);
            var end=down+Vector2.up*(p.Scale*(.064f+u*(.11f+.14f*Sin(p.Time*5-u*7))));
            l.Part(down.y-p.At.y);
            if(j>0)
            {
                l.Spot(down,p.Scale*.13f,"#183746",p.Working*.34f,true,.47f);
                Vertebra(l,last,end,p.Scale*(.236f-.135f*u),p.Working,j==steps,Sin(phi)>0);
            }
            last=end;
        }
    }

    /// <summary>犀角从根至尖连续收束，细环纹和明暗边跟着弯曲的中轴走。</summary>
    private static void BendingHorn(InkLines l,Vector2 baseAt,Vector2 tip,float size,int side,float alpha)
    {
        var last=baseAt;
        for(int j=1;j<=11;j++)
        {
            float u=j/11f;
            float width=size*(1.08f-u);
            var next=Vector2.Lerp(baseAt,tip,u)+new Vector2(.32f*side,-.17f)*(Sin(PI*u)*size);
            l.Line(last,next,width,"#4d2d3c",alpha);
            l.Line(last-Vector2.right*.052f*width,next,width*.73f,j%3==0?"#a2674a":"#e3b678",alpha);
            l.Line(last-Vector2.right*.19f*width,next-Vector2.right*.19f*width,width*.17f,"#ffefbc",alpha);
            last=next;
        }
    }
    internal static void HornArc(InkLines l,in InkPose p,in Pigment c)
    {
        Wake(l,p,Pigment.Arc,2.13f,.141f,2);
        for(int k=-1;k<=1;k+=2)
        {
            var root=p.At+p.Y.normalized*(k*.32f*p.Scale)-p.X*(.54f*p.Scale);
            BendingHorn(l,root,p.At+p.X*.72f*p.Scale,p.Scale*.51f,k,p.Working);
        }
    }
    internal static void HornRange(InkLines l,in InkPose p,in Pigment c)
    {
        float s=p.Scale,t=p.Time,a=p.Working;
        for(int j=0;j<5;j++)
        {
            float phi=PI*2*j/5+.33f;
            float f=Clamp01(t*1.83f-.48f*j);
            var foot=Rim(p,phi,.67f);
            float lift=(.48f+.18f*Cos(j*3)+.15f*Sin(t*5-j))*SmoothStep(0,1,f);
            var tip=foot+new Vector2(-Cos(phi)*.29f,lift)*s;
            l.Part(foot.y-p.At.y);
            l.Spot(foot,.174f*s,"#44273f",a*.56f,true,.51f);
            BendingHorn(l,foot,tip,s*.24f,Cos(phi)>0?1:-1,a*f);
            for(int k=-2;k<=2;k++)
            {
                var stone=foot+new Vector2(.096f*k*f,.51f*(1-f)*f)*s;
                l.Picture(T.Crag,stone,s*.118f,k*3*f,a*(1-f*.42f));
            }
            l.Spot(tip,s*.035f,"#fff9cf",a*f);
        }
    }
}
