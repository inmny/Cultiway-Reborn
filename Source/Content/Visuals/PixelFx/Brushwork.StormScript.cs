using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>放电端点由真实手程、阵脚、阻挡和脚下有电的地格提供。</summary>
internal static partial class Brushwork
{
    /// <summary>雷铆分成瓷座、导电铜翼与带电尖端。抬升幅度取当前拍，针脚独立承力。</summary>
    private static Vector2 Arrester(InkLines l,Vector2 foot,float r,float rise,float charge,
        in Pigment c,float a,bool back=false)
    {
        var top=foot+Vector2.up*(r*(.43f+1.17f*rise));
        var baseX=new Vector2(.29f,.053f)*r;var baseY=new Vector2(-.16f,.17f)*r;
        Slab(l,foot,baseX,baseY,Vector2.up*.21f*r,Pigment.Bronze,a,back);
        Needle(l,top,foot,.19f*r,c,a,back);
        for(int i=0;i<3;i++)
        {
            var q=Vector2.Lerp(foot,top,.22f+.21f*i);
            l.Line(q-baseX,q+baseX,.124f*r,c.Lit,a,back);
            l.Line(q-baseX,q,.063f,c.Core,a,back);
        }
        Glint(l,top,r*(.089f+.19f*charge),.44f,c,a,back);
        return top;
    }

    /// <summary>雷篆系一枚会翻面的铜铃。行迹上先后一对放电短促交替。</summary>
    internal static void ThunderTablet(InkLines l,in InkPose p,in Pigment c)
    {
        MeridianInk.Talisman(l,p,c);
        if(p.Path==null)return;
        var q=p.Path.Behind(2.43f*p.Scale,out float rest);
        if(rest>.09f)return;
        var tip=InkPose.Project(q);
        var bell=tip+Vector2.down*p.Scale*.53f+p.Y*.31f*Sin(p.Time*21+p.Seed);
        l.Part(q.y-p.Ground);
        l.Line(tip,bell,.079f,Pigment.Bronze.Base,p.Working,p.Behind);
        Gloss(l,bell,p.Scale*.39f,.81f,Pigment.Bronze,p.Working,p.Behind);
        if(Sin(p.Time*24+p.Seed)>.31f)
            Discharge(l,bell,p.At,.077f,p.Time,.19f,c,p.Working*.71f,p.Behind);
    }

    /// <summary>雷掌。五指从掌心次第亮起，电线只在相邻指节间搭接。</summary>
    internal static void PalmMeridians(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,.23f);
        var previous=m.Hand;
        for(int j=-2;j<=2;j++)
        {
            float u=Window(m.Open,.119f*(j+2),.46f+.11f*(j+2));
            var d=Turn(m.X,j*.34f);
            var q=m.Hand+d*(.27f+.52f*u+.21f*m.Out);
            l.Line(m.Hand,q,.14f,c.Base,m.Amplitude);
            if(u>0)
            {
                Discharge(l,previous,q,.081f,m.Angle,.084f,c,m.Amplitude);
                l.Spot(q,.102f,c.Core,m.Amplitude);
            }
            previous=q;
        }
        Gloss(l,m.Hand,.22f,.91f,c,m.Amplitude);
    }

    /// <summary>落雷提起一枚铜签，签尖反扣朝天。闪击仍由雷落的原时刻决定。</summary>
    internal static void HeavenNeedle(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,.11f);
        var high=Arrester(l,m.Hand,.74f*m.Size,m.Open,m.Open,c,m.Amplitude);
        if(m.Open>.52f)
            Discharge(l,high,high+Vector2.up*(.24f+.61f*m.Open),.079f,p.Time,.13f,c,m.Amplitude);
    }

    /// <summary>引雷云先在掌上凝成阴阳两层云团，夹缝间透出一道暗紫。</summary>
    internal static void ChargedCloud(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,.39f);
        var q=m.Hand+Vector2.up*.58f*m.Open;
        Vapour(l,q+Vector2.up*.29f,.89f,.27f,m.Angle,c,m.Amplitude*.81f,true);
        Vapour(l,q-Vector2.up*.21f,.79f,.21f,1+m.Angle*.77f,c,m.Amplitude*.71f);
        Discharge(l,q-Vector2.right*.63f,q+Vector2.right*.63f,.092f,m.Angle,.22f,c,
            m.Amplitude*Max(0,Sin(17*m.Angle)));
    }

    /// <summary>牵雷由相吸的两枚雷铆放线。弯雷绕过掌根，在拇指一侧折向。</summary>
    internal static void ArcLeash(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,-.24f);
        var x=m.Y*(.23f+.46f*m.Open)+m.X*.21f;
        var q=Arrester(l,m.Hand-x,.46f,.69f,1,c,m.Amplitude);
        var h=Arrester(l,m.Hand+x,.46f,.41f,1,c,m.Amplitude);
        Discharge(l,q,h,.083f,m.Angle,.177f,c,m.Amplitude);
    }

    /// <summary>折弧的三节短钩顺腕向外回弹。</summary>
    internal static void CopperCrook(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,-.21f);
        var last=m.Hand;
        for(int j=0;j<3;j++)
        {
            var d=Turn(m.X,(.84f*m.Open-.49f*m.Out)*(j-1)+.17f);
            var q=last+d*.44f;
            l.Line(last,q,.13f,Pigment.Bronze.Mid,m.Amplitude);
            Discharge(l,last-m.Y*.15f,q-m.Y*.15f,.067f,p.Time,.081f,c,m.Amplitude);
            last=q;
        }
    }

    /// <summary>鸣珠只在掌上装合三片铜壳，交给落地的真雷珠后才开始待发。</summary>
    internal static void CopperBell(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p);
        for(int j=0;j<3;j++)
        {
            float theta=j*PI*2/3+m.Angle;
            var d=Ray(theta);
            var q=m.Hand+d*(.14f+.57f*(1-m.Open));
            Arc(l,q,new(.28f,0),new(0,.31f),theta-.93f,1.86f,.17f,Pigment.Bronze,m.Amplitude);
            l.Line(m.Hand,q,.068f,c.Lit,m.Amplitude);
        }
        Glint(l,m.Hand,.18f,m.Angle*2,c,m.Amplitude);
    }

    /// <summary>六枚雷篆一次布齐，四拍内收。相邻实篆才接电，断篆不在另一面补线。</summary>
    internal static void StormMesh(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        float pulse=1-Window(p.Phase,.11f,.76f);
        for(int i=0;i<b.Total;i++)
        {
            var foot=b.Foot(i);
            if(!b.Live(i))
            {
                if(b.Landed==0)
                {
                    var high=foot+Vector2.up*(.47f+1.43f*(1-p.Phase));
                    l.Between(T.Writ,high,high+Vector2.up*.61f,.39f,b.A,foot.y-p.Ground);
                }
                continue;
            }
            l.Part(foot.y-p.Ground);
            b.Edge(l,i,c.Mid);
            var tip=Arrester(l,foot,b.Size*1.21f,.71f,pulse,c,b.A);
            var strip=b.Bar(i)*.53f;
            var root=tip-strip-Vector2.up*b.Size;
            l.Between(T.Writ,root,root+Vector2.up*b.Size*1.91f+strip*.38f,.48f,b.A);
            int next=(i+1)%b.Total;
            if(b.Live(next))
            {
                var near=b.Foot(next)+(tip-foot);
                Discharge(l,tip,near,.077f+.047f*pulse,p.Time+i,.153f,c,b.A*(.53f+.47f*pulse));
            }
            int across=(i+b.Total/2)%b.Total;
            if(i<across&&b.Live(across)&&pulse>.27f)
                Discharge(l,foot,b.Foot(across),.109f,p.Time+i*.751f,.23f,c,b.A*pulse,true);
        }
    }

    /// <summary>雷遁把连续的小段足迹搭成一线，读档后不从旧地图补电。</summary>
    internal static void Stormstep(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path==null){PalmMeridians(l,p,c);return;}
        var last=p.At+Vector2.up*.51f;
        for(int i=1;i<=8;i++)
        {
            var point=p.Path.Behind(i*.71f,out float rest);
            if(rest>.01f)break;
            var next=InkPose.Project(point)+Vector2.up*(.47f+.26f*Sin(i*2.91f));
            l.Part(point.y-p.Ground);
            Discharge(l,last,next,.133f,p.Time,.177f,c,p.Working*(1-.091f*i));
            if(i%2==0)Glint(l,next,.137f,.57f,c,p.Working);
            last=next;
        }
    }

    /// <summary>雷指取已核准的贯通终点。挡在途中或没有放电时，电弧只在双指间跳动。</summary>
    internal static void HeavenTrace(InkLines l,in InkPose p,in Pigment c)
    {
        var palm=p.At+Vector2.up*.71f;
        var tip=palm+p.X*(.37f+.36f*Sin(PI*p.Phase));
        l.Line(palm,tip,.194f,c.Base,p.Working);
        for(int side=-1;side<=1;side+=2)
            l.Line(palm+p.Y*side*.13f,tip+p.Y*side*.09f,.089f,c.Lit,p.Working);
        if(p.Section.sqrMagnitude<.01f)
        {
            Glint(l,tip,.27f,p.Phase*2.7f,c,p.Working);
            return;
        }
        float a=p.Working*(1-Window(p.Phase,.53f,.94f));
        float w=(p.Contents&8)!=0?.22f:.13f;
        var at=p.At+p.Section+Vector2.up*.63f;
        Discharge(l,tip,at,w,p.Time,.14f,c,a);
        for(int j=-1;j<=1;j+=2)
        {
            float u=Repeat(p.Phase*1.46f+j*.27f,1);
            var q=Vector2.Lerp(tip,at,u);
            Needle(l,q,q-p.X*.83f,w,c,a);
        }
    }

    /// <summary>导电地脉在仍有效的地格上生出断续铜芯，不连到被阻挡的邻格。</summary>
    internal static void Fulgurite(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Seed%17*.172f;
        float u=Repeat(p.Time*4+t,1);
        var n=Ray(t)*.41f;
        l.Line(p.At-n,p.At+n,.127f,Pigment.Bronze.Base,p.Working,true);
        if(p.ActionAge<0)return;
        Discharge(l,p.At-n,p.At+n,.094f,p.Time,.14f,c,p.Working*(1-u),true);
        if(u<.38f)Glint(l,p.At,.19f,u,c,p.Working,true);
    }

    /// <summary>悬鼓共用一条鼓轴。上皮受击微凹，铜箍、鼓身和底皮保持各自的厚度。</summary>
    private static void HangingDrum(InkLines l,Vector2 top,float r,float turn,float strike,
        in Pigment c,float a)
    {
        var x=Turn(Vector2.right,turn)*r;
        var y=Vector2.Perpendicular(x);
        var foot=top-y*.79f;
        var crown=top-y*(.14f*strike);
        var metal=Pigment.Bronze;
        l.Spot(foot,r*.91f,metal.Edge,a,true,.41f);
        l.Spot(foot,r*.81f,metal.Lit,a,true,.39f);
        Plane(l,foot-x*.89f,foot+x*.89f,top-foot,c.Base,a,true);
        l.Line(foot-x*.87f,foot+x*.87f,.11f,metal.Mid,a,true);
        for(int j=-1;j<=1;j+=2)
        {
            var edge=x*(j*.89f);
            l.Line(foot+edge,top+edge,.103f,metal.Edge,a,true);
            l.Line(foot,top+edge*.76f,.086f,metal.Lit,a,true);
        }
        l.Spot(top,r,metal.Edge,a,true,.53f);
        l.Spot(top,r*.87f,metal.Lit,a,true,.49f);
        l.Spot(crown,r*.71f,c.Mid,a,true,.43f);
        l.Spot(crown,r*.53f,c.Core,a*(.51f+.49f*strike),true,.36f);
    }

    /// <summary>雷狱从腕铃开成倒悬九重法鼓，电桥随实发枚数从近到远逐一接通。</summary>
    internal static void DrumsAbove(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var ranks=new RankLine(p,Min(9,1+(p.Seed-1)*3));
        int n=ranks.Slots;
        var last=p.At+Vector2.up*(1.09f*r);
        for(int j=0;j<n;j++)
        {
            if(!ranks.Present(j))continue;
            float turn=1.33f*PI*(j+.5f)/n+PI*(-.16f)+.17f*Sin(2*p.Time);
            var d=Oval(turn,.84f);
            var q=p.At+Vector2.up*(1.41f*r)+d*r*(.56f+.39f*p.Seed)*a;
            float hit=!ranks.Waiting(j)?Min(1,1.13f-p.Phase):.21f;
            if(j!=0&&ranks.Present(j-1))Discharge(l,last,q,.077f,p.Time,.15f,c,a*(.41f+.57f*hit),true);
            if(p.Seed==1)
            {
                l.Part(.83f);
                Bell(l,q-Vector2.up*.31f*r,.67f*r,Sin(p.Time*7),Pigment.Bronze,a);
            }
            else
            {
                float drum=(p.Seed==3?.61f:p.Seed==2?.39f:.34f)*r;
                HangingDrum(l,q,drum,.083f*Sin(p.Time*7+j),hit,c,a);
                if(p.Seed==3)
                {
                    var pole=q-Vector2.up*drum*1.09f;
                    Discharge(l,q,pole,.14f,p.Time,.23f,c,a,true);
                    for(int k=-1;k<=1;k+=2)
                        Facet(l,pole,pole+new Vector2(.61f*k,-.37f)*r,Vector2.up*.137f*r,Pigment.Bronze,a,true);
                }
                Glint(l,q,(.09f+.16f*hit)*r,turn,c,a,true);
            }
            last=q;
        }
    }
}
