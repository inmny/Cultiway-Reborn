using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

internal static partial class RiteInk
{
    /// <summary>地面纵深与向上拔起的高度分开投影。</summary>
    private static Vector2 Ground(in InkPose p,float t,float size) =>
        p.At+new Vector2(Cos(t),Sin(t)*.74f)*(p.Scale*size);

    /// <summary>血浪涨落与活瓣张合错拍。瓣根随水面漂动，花托留出受击者的位置。</summary>
    internal static void BloodSea(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time;
        // 三股波峰各有相位，内层花瓣滞后一拍。浪头掠过人物时按脚点分开。
        for(int band=0;band<3;band++)
        {
            Vector2 last=default;
            for(int k=0;k<=18;k++)
            {
                float f=k*PI/9+t*(.74f+.16f*band);
                float beat=3*f-4*t+band*1.65f;
                float span=.32f+.26f*band+.07f*Sin(beat);
                var next=Ground(p,f,span)+Vector2.up*r*(.05f+.09f*Cos(beat));
                if(k>0)
                {
                    l.Line(last,next,r*.215f,Red.Base,.61f*a,true);
                    l.Line(last,next,r*.061f,Red.Mid,a,true);
                    if(Cos(beat)>.37f)l.Line(last,next,r*.024f,Red.Lit,a,true);
                }
                last=next;
                if(k%3==1 && band==0)
                {
                    var top=next+Vector2.up*r*(.34f+.15f*Sin(beat));
                    l.Between(T.BloodPetal,Ground(p,f-.15f,.13f),top,r*.21f,a*.86f,-r*.14f,Sin(f)>0);
                }
                if(band==2 && k%3==0)
                {
                    float drop=Repeat(.95f*t+k*.263f,1);
                    var at=next+Vector2.up*r*4*drop*(1-drop)*(.28f+.05f*(k%4));
                    l.Picture(T.RedPearl,at,r*.11f,0,a*(1-drop),Sin(f)>0);
                }
            }
        }
        l.Spot(p.At,r*.91f,Red.Base,a*.31f,true,.72f);
        int n=l.Detail<.4f?7:13;
        for(int j=0;j<n;j++)
        {
            float f=j*PI*2/n+t*.64f;
            float beat=t*5+j*1.91f;
            var root=Ground(p,f,.38f+.084f*Sin(beat));
            var edge=Ground(p,f+.24f,.76f+.11f*Sin(beat-1.1f));
            var top=edge+Vector2.up*r*(.2f+.14f*Sin(beat+.41f));
            bool rear=Sin(f)>0;
            l.Line(edge,Ground(p,f+.69f,.8f),.072f*r,Red.Mid,a*.71f,true);
            l.Between(T.BloodPetal,root,top,Min(1.19f,r*.34f),a,edge.y-top.y,rear);
            l.Spot(edge+Vector2.up*Sin(beat)*.15f*r,r*.041f,Red.Core,a*.7f,rear);
        }
    }

    /// <summary>门楣先升，两侧幡角稍后垂下。真实阴魂由召唤入口单独创建。</summary>
    internal static void Gate(InkLines l,in InkPose p,in Pigment c)
    {
        float r=Min(p.Scale,3.45f),a=p.Working,t=p.Time;
        float up=SmoothStep(0,1,t*3.8f);
        var root=p.At+Vector2.up*(.23f*r);
        var apex=root+Vector2.up*r*up;
        l.Spot(root,r*.75f,Cold.Base,a*.42f,true,.39f);
        for(int i=-1;i<=1;i+=2)
        {
            var foot=root+Vector2.right*i*.56f*r;
            l.Between(T.Pillar,foot,foot+Vector2.up*r*up,r*.29f,a,-r*.5f*up,true);
            var tip=foot+Vector2.right*i*r*(.24f+.11f*Sin(7*t+i));
            l.Between(T.Writ,tip,foot+Vector2.up*.74f*r*up,i*r*.24f,a*up,rear:true);
            l.Picture(T.Lamp,tip,r*.19f,.18f*Sin(5*t+i),a*up,true);
        }
        l.Picture(T.Eave,apex,r*1.68f,0,a*up,true,root.y-apex.y);
        l.Picture(T.Pale,apex-Vector2.up*.12f*r,r*.31f,0,a*up,true);
        for(int i=-1;i<=1;i+=2)
        {
            var origin=root+Vector2.right*i*r*.56f;
            for(int j=0;j<4;j++)
            {
                float wave=Repeat(p.Time*.71f+j*.25f,.9999f);
                var at=Vector2.Lerp(origin,apex,wave)+Vector2.right*i*r*.19f*Sin(PI*wave);
                l.Spot(at,.056f*r,Cold.Lit,p.Working*(1-wave),true);
            }
        }
        Procession(l,p,c);
    }

    /// <summary>幡中游丝描出禁制边缘，不能像独立魂体一样索敌或受伤。</summary>
    internal static void Procession(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=0;j<4;j++)
        {
            float f=j*PI*.5f+p.Time*2;
            var last=Ground(p,f,.92f);
            for(int i=1;i<=8;i++)
            {
                float u=i*.125f;
                var next=Ground(p,f-u*.94f,.91f-.24f*u)+Vector2.up*(p.Scale*.19f*Sin(u*PI));
                l.Line(last,next,p.Scale*.057f*(1.1f-u),Cold.Lit,p.Working*.84f,Sin(f-u*.94f)>0);
                last=next;
            }
        }
    }

    private static readonly InkPattern Lights=ThreadInk.Court(T.Lamp,5,.34f,-.8f);
    internal static void Lamps(InkLines l,in InkPose p,in Pigment c) => Lights(l,p,c);

    /// <summary>骨桩依实际落下的四道边界叠起，以手绘骨节撑起前后错位的城垛。</summary>
    internal static void Fortress(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale,h=Min(2.34f,.73f*r);
        int n=l.Detail<.43f?5:9;
        // 除去最前一面矮墙，牙城向内多起一道交叠的骨拱。按开合进度显形。
        for(int j=-2;j<=2;j++)
        {
            float rise=SmoothStep(0,1,p.Time*2-.12f*Abs(j));
            var foot=p.At+new Vector2(j*.162f,.26f-.053f*Abs(j))*r;
            var crown=foot+Vector2.up*Min(2.1f,r*.54f)*(1.2f-.24f*Abs(j))*rise;
            l.Between(T.Marrow,foot,crown,Min(.58f,h*.28f),a*rise,-.4f*h,true);
            if(j==0)l.Picture(T.Skull,crown,Min(1.34f,h*.67f),0,a*rise,true,foot.y-crown.y);
            else l.Between(T.Ivory,crown,crown-new Vector2(Sign(j)*.19f*r,-.23f*h),h*.16f,a*rise,rear:true);
        }
        l.Spot(p.At,r*.8f,"#557472",a*.31f,true,.74f);
        for(int i=0;i<4;i++)
        {
            var from=Ground(p,i*PI*.5f,1);
            var to=Ground(p,(i+1)*PI*.5f,1);
            for(int j=0;j<n;j++)
            {
                float at=j/(float)n;
                var foot=Vector2.Lerp(from,to,at);
                float grow=SmoothStep(0,1,(p.Extrusion.x-1-i+p.Phase-at*.45f)*2.17f);
                bool rear=foot.y>=p.At.y;
                float peak=h*grow*(j==0?1.24f:.54f+.13f*Cos(4*j+i));
                var tip=foot+Vector2.up*peak+(foot-p.At)*(.04f*grow);
                if(j==0)l.Spot(foot,h*.21f,Cold.Edge,a*.51f,true,.45f);
                if(grow<.01f)continue;
                l.Between(T.Marrow,foot,tip,h*(j==0?.41f:.24f),a,-peak*.5f,rear);
                var adj=Vector2.Lerp(from,to,at+1f/n);
                l.Line(foot,adj,h*.13f,Cold.Edge,a*.82f,true);
                l.Between(T.Ivory,foot+Vector2.up*h*.13f,adj+Vector2.up*h*.13f,h*.2f,a*grow,rear:rear);
                l.Line(foot+Vector2.up*h*.27f,adj+Vector2.up*h*.27f,h*.046f,Cold.Mid,a*grow,rear);
                if(j==0)l.Picture(T.Skull,tip,h*.51f,0,a*grow,rear,-peak);
                else l.Spot(tip,h*.056f,Cold.Lit,a,rear);
            }
        }
    }

    internal static void Rupture(InkLines l,in InkPose p,in Pigment c)
    {
        for(int i=0;i<9;i++)
        {
            float f=i*2.4f,age=p.Phase;
            var pos=Ground(p,f,.24f+age*.71f);
            float lift=Sin(PI*age)*p.Scale*.56f;
            l.Picture(T.Marrow,pos+Vector2.up*lift,p.Scale*.18f,f+age*3,p.Working,Sin(f)>0,-lift);
        }
    }

    /// <summary>群蛊以两股反向的螺线盘绕。远景减少翅片数量，范围和拍数不变。</summary>
    internal static void Swarm(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Time,r=p.Scale;
        int count=l.Detail<.45f?12:31;
        l.Spot(p.At,r*.81f,"#304537",.24f*p.Working,true,.68f);
        for(int i=0;i<count;i++)
        {
            float band=i%2==0?1:-1;
            float angle=i*2.4f+t*(1.72f+i%4*.26f)*band;
            float radius=.62f+.29f*Sin(i*.72f+3*t);
            var pos=Ground(p,angle,radius);
            float lift=Min(1.74f,r*.42f)*(.88f+Sin(4*t+i));
            if (i%5==0) l.Spot(pos,r*.1f,Cold.Edge,p.Working*.44f,true,.4f);
            var dir=new Vector2(-Sin(angle),.74f*Cos(angle)).normalized*band;
            Beetle(l,pos+Vector2.up*lift,dir,Min(.81f,r*(.14f+.038f*(i%3))),
                t+i*.62f,p.Working,pos.y>p.At.y,false);
        }
    }

    internal static void Hive(InkLines l,in InkPose p,in Pigment c)
    {
        float t=Repeat(p.Time*1.57f,1);
        for(int j=0;j<6;j++)
        {
            float w=j*PI/3+t*.91f;
            var pos=Ground(p,w,1-.85f*t);
            Beetle(l,pos,(p.At-pos).normalized,p.Scale*.19f,p.Time+j,p.Working,Sin(w)>0,false);
        }
        l.Picture(T.Cyst,p.At,p.Scale*.53f,.12f*Sin(p.Time*7),p.Working);
    }
}
