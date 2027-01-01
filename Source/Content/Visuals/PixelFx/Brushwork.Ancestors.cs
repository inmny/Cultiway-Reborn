using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>斗气从真实的手臂、肩甲和步幅起势。祖灵擂地的手次跟随本轮落地拍。</summary>
internal static partial class Brushwork
{
    /// <summary>铁拳有四截指甲与拇指。由出拳方向决定指背，不能把侧面投成一整块亮斑。</summary>
    private static void Gauntlet(InkLines l,Vector2 jaw,Vector2 axis,float r,float close,
        in Pigment c,float a,bool rear=false)
    {
        var d=axis.normalized*r;
        var side=Vector2.Perpendicular(d);
        var up=Vector2.up*.11f*r;
        Slab(l,jaw-d*.29f,side*.31f,d*.29f,up,Pigment.Bronze,a,rear);
        for(int j=0;j<4;j++)
        {
            float mid=.17f*(j-1.5f);
            var root=jaw+side*mid;
            var end=root+d*(.17f+.091f*Sin(j)-.14f*close);
            l.Line(root-d*.21f,end,.19f*r,c.Edge,a,rear);
            l.Line(root-d*.17f+up,end+up,.13f*r,c.Mid,a,rear);
            Gloss(l,end+up,.111f*r,.91f,Pigment.Bronze,a,rear);
        }
        l.Line(jaw-side*.33f-d*.29f,jaw-side*.13f+up,.177f*r,c.Lit,a,rear);
    }

    /// <summary>盔顶的长缨比胸甲迟半拍。低阶只见胸片，战魂成形才有肩、盔与披风。</summary>
    private static void Champion(InkLines l,Vector2 centre,float r,float tilt,float time,
        float strain,in Pigment c,float a,bool rear=false,int pieces=4)
    {
        var up=Vector2.up*r;
        var d=Vector2.right*r;
        var shoulder=centre+up*(.67f+.037f*Sin(6*time));
        var head=shoulder+up*(.39f-.097f*strain)+d*tilt*.17f;
        if(pieces>=4)
            Drape(l,shoulder,-d*Sign(tilt)*1.09f,-up*.91f,.21f*r,time,c,a*.87f,3,true);
        l.Picture(T.OathPlate,centre+up*.41f,r*.99f,tilt*.13f,a,rear);
        if(pieces>=2)
            for(int j=-1;j<=1;j+=2)
            {
                var q=shoulder+d*.49f*j-up*(.081f*strain);
                l.Picture(T.ArmPlate,q,j*r*.47f,tilt*.071f-.21f*j,a,rear);
            }
        if(pieces<3)return;
        Feather(l,head+up*.23f,head+up*(.53f+.11f*Sin(time*7))-d*(.43f*Sign(tilt)),
            .11f*r,Sin(time*4),c,a,true);
        l.Picture(T.OathHelm,head,r*.71f,.087f*tilt,a,rear);
    }

    /// <summary>斗气从握处连同胸腔向外炸开，弧前是锋面，弧后只掉火星。</summary>
    internal static void VanguardBreath(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working,half=Acos(Clamp(p.Section.x,-1,1));
        float r=p.Scale*BeatShape.Wave(t,(p.Contents&4)!=0);
        var q=p.At+Vector2.up*.73f;
        float gain=(p.Contents&1)==0?1:1.47f;
        if(p.ActionAge<0)
        {
            Gauntlet(l,q+p.X*.47f,p.X,.97f,p.Phase,c,a);
            return;
        }
        Arc(l,q,p.X*r,p.Y*r,-half,half*2,.21f*gain,c,a,false,true,.31f);
        int n=l.Detail>.39f?11:6;
        for(int i=0;i<n;i++)
        {
            float u=(i+.5f)/n;
            var d=Turn(p.X,half*(2*u-1));
            var head=q+d*r;
            l.Part(d.y*r);
            float size=Min(r,.37f+1.03f*Sin(PI*u)*gain);
            var side=Vector2.Perpendicular(d);
            Spine(l,head-d*size,head,side*(.17f*Sin(7*u+t*4)),.17f*gain,c,a);
            l.Spot(head-d*size*.69f+Vector2.up*.29f,.097f,c.Fleck,a*(1-t));
        }
    }

    /// <summary>胸甲从背向前扣锁，升起的肩甲跟随最后一次吸气。</summary>
    internal static void BreathCarapace(InkLines l,in InkPose p,in Pigment c)
    {
        var q=p.At+Vector2.up*.53f;
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        Champion(l,q,p.Scale*1.29f,.21f*p.X.x,p.Time,Sin(t*PI),c,a,true,2);
        for(int j=-1;j<=1;j+=2)
        {
            var toe=q+new Vector2(.89f*j,.43f)*p.Scale*(1-.57f*Sin(PI*t));
            l.Picture(T.ArmPlate,toe,.53f*p.Scale*j,t*j*.53f,a);
        }
        Glint(l,q+Vector2.up*.53f,.31f,t*3,c,a);
    }

    /// <summary>狮鬃向后翻，吼声沿地面散开。回澜时下颌随波锋再次扣合。</summary>
    internal static void RoaringLion(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        float f=BeatShape.Wave(t,(p.Contents&4)!=0),r=f*p.Scale;
        float half=Acos(Clamp(p.Section.x,-1,1));
        var q=p.At+Vector2.up*1.67f;
        RoaringHead(l,q,.97f,p.X.x,Sin(PI*f),c,a);
        if(r<.29f)return;
        Arc(l,p.At,p.X*r,p.Y*r,-half,2*half,.17f,c,a,true,true);
        int n=l.Detail>.37f?13:7;
        for(int j=0;j<n;j++)
        {
            var d=Turn(p.X,half*((2*j+1f)/n-1));
            var root=p.At+d*r;
            var top=root+Vector2.up*(.49f+.29f*Sin(j+11*t));
            l.Part(root.y-p.Ground);
            Horn(l,root-d*.29f,top,-d*.13f,.17f,c,a);
        }
    }

    /// <summary>斗翼取真实跳跃高度，越过最高处才把翎刃向身后收回。</summary>
    internal static void MantleFlight(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var shoulders=p.At+Vector2.up*.91f;
        float spread=.29f+.69f*Sin(t*PI);
        for(int j=-1;j<=1;j+=2)
        {
            var x=new Vector2(j,.13f*j*p.X.y);
            Wing(l,shoulders,x,-p.X*.81f-Vector2.up*.19f,1.17f,3.43f+8*t,spread,.49f,c,a,true);
        }
        Trail(l,p,4.09f,.17f,c,a,.19f);
    }

    /// <summary>前臂发劲到达实触手程才让火星从指缝挤出。</summary>
    internal static void BlazingKnuckles(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase,r=.93f;
        var tip=Joint(p)+Vector2.up*.83f;
        var d=(tip-p.At-Vector2.up*.83f).normalized;
        var fist=tip-d*.17f;
        var q=p.At+Vector2.up*.89f;
        HingedArm(l,q,fist,r,-1,.39f*(1-Sin(PI*t)),c,a,false);
        Gauntlet(l,fist,d,1.13f,Window(t,.07f,.43f),c,a);
        if(t<.29f||t>.67f)return;
        for(int i=-1;i<=1;i++)
            Blaze(l,tip+p.Y*.21f*i,-d+Vector2.up*.31f,.49f,p.Time+i,c,a);
    }

    /// <summary>待发时是口中并列的吼珠，剩几股力就只有几道小声障离开。</summary>
    internal static void ThreeHowls(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        Trail(l,p,r*2.33f,.139f*r,c,a);
        if(p.ActionAge<0){Gloss(l,p.At,r*.49f,.83f,c,a,p.Behind);return;}
        for(int i=0;i<3;i++)
        {
            var q=p.At-p.X*(r*.39f*i);
            Crescent(l,q,p.X*r*.47f,p.Y*(.84f-.17f*i),-1.31f,2.62f,.14f*r,c,a*(1-.19f*i),p.Behind);
        }
    }

    /// <summary>定息卸下旧尘。肩甲落稳时两侧热气一起收住。</summary>
    internal static void CoolingArmour(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var q=p.At+Vector2.up*1.27f;
        l.Picture(T.OathHelm,q+Vector2.up*(.37f+.17f*Cos(t*PI)),.83f,.07f*Sin(t*PI),a,true);
        for(int j=-1;j<=1;j+=2)
        {
            var h=q+Vector2.right*j*(.71f-.57f*t);
            Vapour(l,h,.41f,.23f,p.Time,Pigment.Glass,a*(1-t),true);
        }
    }

    /// <summary>低头前冲时披风在上，脚下依次踩出压痕。</summary>
    internal static void RedStride(InkLines l,in InkPose p,in Pigment c)
    {
        var head=p.At+Vector2.up*1.07f;
        Drape(l,head,-p.X*1.73f,Vector2.down*.51f,.27f,p.Time,c,p.Working,3,true);
        Trail(l,p,3.41f,.17f,c,p.Working);
        if(p.Path==null)return;
        for(int i=1;i<=4;i++)
        {
            var f=p.Path.Behind(i*.76f,out float rest);
            if(rest>0)break;
            var toe=(Vector2)f+p.Y*(i%2==0?.21f:-.21f);
            l.Spot(toe,.21f,c.Base,p.Working*(1-i*.19f),true,.51f);
        }
    }

    /// <summary>祖灵擂地先见巨拳投影，四拍轮替，另一只拳反向抬起。</summary>
    internal static void CrushingAncestor(InkLines l,in InkPose p,in Pigment c)
    {
        int beat=(int)p.Extrusion.x;
        float a=p.Working,r=Clamp(p.Scale*.61f,.89f,2.03f);
        float t=p.Phase;
        var q=p.At+Vector2.up*r*.53f;
        ShadowHost(l,q,r,t,beat,p.Time,c,a);
        if(beat>0)Arc(l,p.At,p.X*p.Scale,p.Y,0,2*PI,.17f,c,a*(1-t),true);
    }

    private static void ShadowHost(InkLines l,Vector2 q,float r,float t,int beat,float time,in Pigment c,float a)
    {
        float impact=beat==0?0:1-Window(t,.16f,.81f);
        Champion(l,q,r,.11f*Sin(6*time),time,impact,c,a,true);
        for(int j=-1;j<=1;j+=2)
        {
            float hit=(j>0?0:1)==(beat&1)?impact:1-impact;
            var toe=q+new Vector2(j*.73f,-.49f)*r;
            var fist=toe+Vector2.up*((beat==0?1.29f:.31f+.97f*(1-hit))*r);
            var shoulder=q+new Vector2(.41f*j,.73f)*r;
            Shade(l,toe,.57f*r,a,1-hit);
            HingedArm(l,shoulder,fist,r,j,.34f,c,a,false);
            Gauntlet(l,fist,Vector2.down,r*1.26f,.93f,c,a);
        }
    }

    /// <summary>击停后从拳端爆开一道短冲力。</summary>
    internal static void FistBlow(InkLines l,in InkPose p,in Pigment c)
    {
        var q=p.At+Vector2.up*.81f;
        for(int i=-2;i<=2;i++)
        {
            var d=Turn(p.X,i*.49f);
            Facet(l,q+d*.26f,q+d*(.51f+p.Phase),Vector2.Perpendicular(d)*.089f,c,1-p.Phase);
        }
    }

    /// <summary>斗气由一脉贯臂，经过肩甲、头盔、披风，最终才双臂俱全。</summary>
    internal static void FirstGeneral(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        var q=p.At+Vector2.up*r*.89f;
        if(p.Seed>=5)Champion(l,q,r*1.71f,.13f*p.X.x,t,p.Phase,c,a,true,p.Seed-3);
        // 第四手从四角合力，到了五脉与七旋，肩后的劲路才由静转动。
        if(p.Seed is 4 or 6 or 7)
        {
            int pulses=p.Seed==6?5:p.Seed;
            float drive=Window(p.Phase,0,.37f)*(1-Window(p.Phase,.44f,.94f));
            var root=q+Vector2.up*r*.71f;
            for(int i=0;i<pulses;i++)
            {
                float angle=i*2*PI/pulses+(p.Seed==4?PI*.25f:p.Seed==6?PI*.5f:t*3);
                var d=Oval(angle,.83f);
                var knuckle=root+d*r*(1.41f-.57f*drive);
                var pull=(root-knuckle).normalized;
                float wave=.71f+.26f*Sin(7*t-i*.67f);
                if(p.Seed==4)
                    Facet(l,knuckle,knuckle+pull*r*.69f,Vector2.Perpendicular(d)*r*.17f,c,a,true);
                else if(p.Seed==6)
                {
                    l.Line(knuckle,root,.083f,c.Lit,a*.76f,true);
                    Gloss(l,Vector2.Lerp(knuckle,root,wave),.14f*r,.87f,c,a,true);
                }
                else Blaze(l,knuckle,Turn(pull,.97f),r*wave,t+i,Pigment.Flame,a,true);
            }
        }
        int count=p.Seed>=2?2:1;
        for(int j=0;j<count;j++)
        {
            int s=j==0?1:-1;
            var fist=q+new Vector2(.87f*s,.19f+.27f*Sin(6*t+j))*r;
            var shoulder=q+new Vector2(.69f*s,.93f)*r;
            HingedArm(l,shoulder,fist,r,s,.43f,c,a,false);
            Gauntlet(l,fist,p.X,1.19f*r,.67f,c,a,true);
            if(p.Seed>=3)Blaze(l,shoulder,Vector2.up,r*.71f,t+j,c,a,true);
            if(p.Seed>=7)Wing(l,shoulder,new(s,.21f),Vector2.down,.89f*r,t*6,.77f,.47f,c,a,true);
        }
        if(p.Seed>=8)
            for(int i=0;i<9;i++)
            {
                var d=Oval(i*2*PI/9+t,.86f);
                var orb=q+Vector2.up*r*.81f+d*r*1.57f;
                if(p.Seed==8)
                    Facet(l,orb-d*r*.19f,orb+d*r*(.34f+.12f*Sin(7*t-i)),
                        Vector2.Perpendicular(d)*r*.19f,Pigment.Bronze,a,true);
                Gloss(l,orb,r*.134f,.91f,c,a,true);
            }
        if(p.Seed==9)Arc(l,q+Vector2.up*1.21f*r,Vector2.right*1.61f*r,Vector2.up*1.61f*r,t,5.74f,
            .13f,c,a,true,true);
    }
}
