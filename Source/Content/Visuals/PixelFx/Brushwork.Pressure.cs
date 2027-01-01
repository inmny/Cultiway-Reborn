using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>星流、透镜与承力壁。水道以存活的节点为源，破口不投影，不生成假攻击。</summary>
internal static partial class Brushwork
{
    /// <summary>横着看的透镜。取景方向与视线平行时仍留出窄窄的镜片厚度。</summary>
    private static void Lens(InkLines l,Vector2 q,Vector2 across,float tilt,float t,
        in Pigment c,float a,bool back=false)
    {
        float r=across.magnitude;
        var up=Vector2.up*r*.83f+Vector2.Perpendicular(across)*tilt;
        if(Abs(across.x)<r*.41f)up.x+=r*.44f;
        l.Face(q-across,q+up,q+across,c.Mid,a*.37f,back);
        l.Face(q-across,q-up,q+across,c.Base,a*.47f,back);
        Arc(l,q,across,up,-.17f,6.28f,.1f,c,a,back,false,.26f);
        var d=across*Cos(t)+up*Sin(t);
        l.Line(q+d*.37f,q+d*.83f,.11f,c.Core,a,back);
    }

    /// <summary>将已落下的挡面立起。未落下、被拆除的边没有实体。冲击由真实受力一面收下。</summary>
    private static void Panel(InkLines l,in Rim b,int i,float height,in Pigment c,float strength,float alpha)
    {
        var toe=b.Foot(i);var w=b.Bar(i);var up=Vector2.up*height;
        var left=toe-w;var right=toe+w;
        l.Part(toe.y-b.At.y);
        b.Edge(l,i,c.Fleck);
        l.Face(left,left+up,right+up,c.Lit,alpha*.21f);
        l.Face(left,right,right+up,c.Mid,alpha*.39f);
        l.Line(left,left+up,.137f,c.Fleck,alpha);
        l.Line(right,right+up,.137f,c.Lit,alpha);
        l.Line(left+up,right+up,.119f,c.Core,alpha);
        if(strength<=0)return;
        var slash=Vector2.Lerp(left,right,.51f);
        l.Line(slash,slash+up,.171f,c.Core,alpha*strength);
        l.Line(slash-w*.73f+up*.51f,slash+w*.73f+up*.51f,.11f,c.Fleck,alpha*strength);
    }

    /// <summary>透镜闭合，把中心白光压成一团。法球飞出后内芯同速，外环各自翻动。</summary>
    internal static void ChargedCore(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        Trail(l,p,r*2.87f,r*.31f,c,a*.77f);
        Gloss(l,p.At,r*.41f,.96f,c,a,p.Behind);
        for(int j=-1;j<=1;j+=2)
        {
            var d=p.X*(r*(.31f+(p.ActionAge<0?1-p.Phase:0))*j);
            Arc(l,p.At+d,Vector2.right*r*.29f,p.Y*.69f+Vector2.up*.41f*r,j*t*7,4.67f,
                .13f*r,c,a,false,true,.39f);
        }
    }

    /// <summary>叠镜变焦只放在起手处。射线远端取法术本体的截断点。</summary>
    internal static void LensStack(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var h=p.At+Vector2.up*1.13f;
        for(int i=2;i>=0;i--)
        {
            var q=h+p.X*(.31f+i*(.57f-.31f*t));
            Lens(l,q,p.Y*(.24f+.19f*i),.19f,p.Time*11+i,c,a);
            l.Line(h,q,.097f,c.Core,a);
        }
    }

    /// <summary>入射面偏折出三道短光，不再把光斑画成另一发攻击。</summary>
    internal static void RefractedLight(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        var q=p.At+Vector2.up*.97f;
        for(int j=-1;j<=1;j++)
        {
            var d=Turn(-p.X,.41f*j-.23f);
            var side=Vector2.Perpendicular(d)*.081f;
            var tail=q+d*t*.67f;
            Facet(l,tail,tail+d*(1-.47f*t),side,j==0?c:j==1?Pigment.Arc:Pigment.Glass,1-t);
        }
    }

    /// <summary>压缩的棱核碎成多片，冲击波把碎片沿实际扇面排开。</summary>
    internal static void BurstWave(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase,half=Acos(Clamp(p.Section.x,-1,1));
        float r=p.Scale*BeatShape.Wave(t,(p.Contents&4)!=0);
        var h=p.At+Vector2.up*.84f;
        float size=(p.Contents&1)!=0?.71f:.43f;
        if(p.ActionAge<0||r<.51f)
            Crag(l,h,size*(.51f+p.Phase),p.Time*5,c,a);
        if(p.ActionAge<0)return;
        Arc(l,p.At,p.X*r,p.Y*r,-half,2*half,.29f,c,a*.79f,true,true);
        int n=l.Detail>.37f?11:6;
        for(int j=0;j<n;j++)
        {
            var d=Turn(p.X,half*((j+.5f)*2/n-1));
            var toe=p.At+d*r;
            float u=Sin(PI*t);
            var q=toe+Vector2.up*(.17f+u*(.73f+.29f*Sin(j+7*t)));
            l.Part(toe.y-p.Ground);
            var x=Turn(d,7*t+j);
            Facet(l,q-d*size,q+d*size,Vector2.Perpendicular(x)*size*.41f,c,a);
            l.Line(q,q-d*Min(1.37f,r)*u,.073f,c.Fleck,a);
        }
    }

    /// <summary>先见四方投影，后立挡板。压下去的一面变白，失去的边不再补回。</summary>
    internal static void WeightedPanels(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        for(int i=0;i<b.Total;i++)
        {
            if(!b.Live(i))
            {
                if(i==b.Landed)
                {
                    var q=b.Foot(i);var x=b.Bar(i);
                    l.Line(q-x,q+x,.113f,c.Fleck,b.A*.67f,true);
                    Prism(l,q+Vector2.up*(1-p.Phase),x*.23f,b.Normal(i)*.19f,q+Vector2.up*1.61f,.29f,c,b.A);
                }
                continue;
            }
            float strength=b.Press(i);
            float h=1.19f-.47f*strength;
            Panel(l,b,i,h,c,strength,b.A);
            var end=b.Foot(i)+Vector2.up*h;
            var d=b.Normal(i);
            Prism(l,end,b.Bar(i)*.23f,d*.31f,end+Vector2.up*.67f,.41f,c,b.A);
            for(int k=0;k<3;k++)
            {
                float u=Repeat(p.Time*1.67f+k/3f,1);
                l.Line(end+b.Bar(i)*(.69f-1.38f*u),end+b.Bar(i)*(.69f-1.38f*u)-Vector2.up*h*.23f,
                    .09f,c.Core,b.A*Sin(u*PI));
            }
        }
    }

    /// <summary>先在远端压低空气，再向掌心坍缩；折返跟随实际词条的第二次经过。</summary>
    internal static void InvertedSink(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        float r=p.Scale*(1-BeatShape.Wave(t,(p.Contents&4)!=0));
        float half=Acos(Clamp(p.Section.x,-1,1));
        var q=p.At+Vector2.up*.87f;
        float throat=.49f+.16f*Sin(PI*t);
        l.Spot(q,throat,c.Edge,a);
        Arc(l,q,Vector2.right*throat,Vector2.up*throat,p.Time*7,5.61f,.137f,c,a,false,true);
        if(p.ActionAge<0)return;
        int n=l.Detail>.47f?11:6;
        Arc(l,p.At,p.X*r,p.Y*r,-half,2*half,.24f,c,a*.43f,true,true);
        for(int j=0;j<n;j++)
        {
            var d=Turn(p.X,half*(2f*(j+.5f)/n-1));
            float u=Repeat(3*t+j*.61f,1);
            var end=p.At+d*r+Vector2.up*.51f;
            var next=p.At+Turn(d,.13f+.17f*u)*Min(p.Scale,r+1.39f)+Vector2.up*(.47f+.61f*u);
            l.Part(r*d.y);
            Spine(l,next,end,Vector2.Perpendicular(d)*.31f,.13f,c,a*(1-u*.69f));
            l.Spot(end,.127f,c.Core,a);
        }
    }

    /// <summary>抽动的空气随实际受力退去。</summary>
    internal static void PressureWake(InkLines l,in InkPose p,in Pigment c)
    {
        float r=1-p.Phase;
        var q=p.At+Vector2.up*.71f;
        for(int j=-1;j<=1;j+=2)
            Spine(l,q+p.Y*.81f*j*r-p.X*.61f,q-p.X*(1.21f-r),p.X*.27f,.113f,c,r);
    }

    /// <summary>喷泉由掌前横挪到作用线，两条交错的流束托起灵压。</summary>
    internal static void ColdFountain(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var pivot=p.At+p.X*.57f+Vector2.up*.97f;
        if(p.Section.sqrMagnitude<.01f)
        {
            Lens(l,pivot,Vector2.right*.53f,.27f,p.Time*7,c,a);
            return;
        }
        for(int j=-1;j<=1;j+=2)
        {
            var q=p.At+p.Section;
            var d=p.Y*(.39f*Sin(7*t)*j);
            Torrent(l,pivot,q,d-Vector2.up*.73f,.137f,p.Time,c,a);
            var edge=q+d+Vector2.up*(1.39f+.61f*Sin(PI*t));
            Spine(l,q,edge,p.Y*.31f*j,.23f,c,a);
        }
    }

    /// <summary>升浮成功才在受击点扬起升流。</summary>
    internal static void LiftingBands(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int j=0;j<3;j++)
        {
            var q=p.At+Vector2.up*(t*1.61f+j*.29f);
            Arc(l,q,Vector2.right*.67f,Vector2.up*.21f,j+t*6,4.31f,.11f,c,1-t,false,true,.24f);
        }
    }

    /// <summary>两道喷流各自向外弯。起跳前足下蓄压，落地逐次收束。</summary>
    internal static void TwinJets(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        var foot=new Vector2(p.At.x,p.Ground);
        Shade(l,foot,.87f,a,p.Extrusion.y);
        for(int j=-1;j<=1;j+=2)
        {
            var nozzle=p.At+p.Y*.17f*j;
            var end=foot+p.Y*(.69f*j)-p.X*Sin(PI*t);
            Torrent(l,nozzle,end,p.Y*.19f*j,.27f,p.Time,c,a);
            l.Spot(nozzle,.171f,c.Core,a);
        }
        Trail(l,p,2.97f,.087f,c,a,.43f);
    }

    /// <summary>水道在每座晶柱落定后独立通水，失守的方向留白。</summary>
    internal static void StarChannels(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        var heart=b.At+Vector2.up*.31f;
        for(int j=0;j<b.Total;j++)
        {
            if(!b.Live(j))continue;
            var toe=b.Foot(j);var x=b.Bar(j);
            var top=toe+Vector2.up*(1.29f+.21f*Sin(p.Time*4+j));
            b.Edge(l,j,c.Core);
            l.Part(toe.y-b.At.y);
            Prism(l,toe,x*.23f,b.Normal(j)*.39f,top,.73f,c,b.A);
            Torrent(l,top,heart,Vector2.up*.69f,.31f,p.Time+.13f*j,Pigment.Glass,b.A*.93f);
        }
        Gloss(l,heart,b.Landed==0?.41f:.61f,.79f,c,b.A);
        if(b.Landed==0)Lens(l,heart,Vector2.right*.69f,.09f,p.Time*5,c,b.A);
    }

    /// <summary>星弹成列后由单、双曲流汇成高阶河道。逐级抬起的浪头取在场数。</summary>
    internal static void MagicFlood(InkLines l,in InkPose p,in Pigment c)
    {
        var ranks=new RankLine(p,p.Seed switch {6=>5,7=>7,8=>9,9=>7,_=>Min(4,p.Seed)});
        int n=ranks.Slots;
        float a=p.Working,r=p.Scale,t=p.Time;
        var q=p.At+Vector2.up*r*1.16f;
        var across=p.Y.normalized;
        if(Abs(across.y)>.73f)across=new Vector2(.73f,across.y*.73f);
        for(int j=0;j<n;j++)
        {
            if(!ranks.Present(j))continue;
            float offset=(j-.5f*(n-1))*(n>5?.38f:.53f);
            var toe=q+across*r*offset;
            var crest=toe-p.X*(r*(.81f+p.Seed*.17f))+Vector2.up*r*(.39f+.37f*Sin(4*t-.63f*j));
            if(p.Seed==6)
            {
                float pluck=Sin(t*9-j*.74f);
                Strand(l,crest,toe,across*(pluck*r*.26f),.03f,t*6,.092f,c.Lit,a,true);
                Gloss(l,crest,.17f*r,.79f,c,a,true);
                continue;
            }
            if(p.Seed==7)crest+=Vector2.up*r*(.53f+.43f*Sin(t*5-j));
            if(p.Seed==8)crest+=across*r*.53f*Cos(t*3-j*.67f);
            Torrent(l,crest,toe,Vector2.up*(r*.41f),r*.21f,t+j*.3f,c,a,true);
            if(j%2==0)Lens(l,crest,across*.41f*r,.07f,t*5,c,a,true);
        }
        if(p.Seed>=5)
        {
            var fold=Vector2.up*r*(1.11f+.13f*Sin(t*4.19f));
            Torrent(l,q-fold,q+fold,across*r*(.67f+.11f*p.Seed),r*.29f,t,Pigment.Glass,a,true);
            if(p.Seed>=8)Discharge(l,q+fold,q-fold,.11f*r,t,r*.51f,c,a,true);
        }
    }
}
