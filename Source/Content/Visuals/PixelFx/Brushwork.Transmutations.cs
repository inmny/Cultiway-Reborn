using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>水银和披甲种的同源变化。缩小与巨大化显示实际受术位置，身体尺寸仍由状态结算。</summary>
internal static partial class Brushwork
{
    /// <summary>一颗甲种从中缝裂成两半。根、芽、甲叶的生长顺序与风吹分开取样。</summary>
    private static void ArmoredSprout(InkLines l,Vector2 toe,float r,float grow,float wind,
        in Pigment c,float a,bool rear=false)
    {
        var d=new Vector2(.11f*Sin(4*wind)*grow,1);
        var tip=toe+d*(r*(.16f+grow*1.61f));
        float split=Window(grow,.09f,.71f);
        l.Line(toe,tip,r*.121f,c.Base,a,rear);
        for(int j=-1;j<=1;j+=2)
        {
            var root=toe+Vector2.right*r*.17f*j*split;
            var end=toe+new Vector2(.59f*split*j,.61f-.19f*split)*r;
            PlateScale(l,end,Vector2.right*.27f*r,root-end,split,c,a);
            if(grow<.41f)continue;
            var branch=Vector2.Lerp(toe,tip,j<0?.47f:.66f);
            var leaf=branch+new Vector2(.49f*j,.31f+.11f*Sin(6*wind+j))*r;
            Leaf(l,branch,leaf,.191f*r,.79f,c,a,rear);
            Horn(l,tip,leaf,d*.19f*r,.119f*r,c,a);
        }
        if(grow>.69f)Gloss(l,tip,r*.179f,.97f,Pigment.Bronze,a,rear);
    }

    /// <summary>水银保留一条贴地暗腹，边沿甩出的细滴追赶大珠。</summary>
    internal static void SilverPool(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Time,r=p.Scale,a=p.Working;
        if(p.Path!=null)for(int i=1;i<=5;i++)
        {
            var old=p.Path.Behind(r*i*(.41f+.087f*Sin(t*9-i)),out float gap);
            if(gap>0)continue;
            var q=InkPose.Project(old)+p.Y*(.31f*Sin(7*t+i));
            l.Part(old.y-p.Ground);
            Gloss(l,q,r*(.34f-.041f*i),.73f,c,a,p.Behind);
        }
        l.Part(0);
        float wobble=Sin(t*7);
        var mouth=p.At+p.X*.21f*r;
        Gloss(l,p.At-p.X*.19f*r,r*(.63f+.11f*wobble),.79f-.19f*wobble,c,a,p.Behind);
        Gloss(l,mouth,r*.44f,.91f+.13f*wobble,c,a,p.Behind);
        Glint(l,mouth+new Vector2(-.19f,.11f)*r,.29f*r,t,c,a,p.Behind);
    }

    /// <summary>银滴在真正减速的两脚分开凝结。</summary>
    internal static void SilverClasp(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int j=-1;j<=1;j+=2)
        {
            var toe=p.At+Vector2.right*.26f*j;
            Gloss(l,toe,.31f+.19f*t,.64f,c,1-t*t);
            Arc(l,toe+Vector2.up*.19f,Vector2.right*.31f,Vector2.up*.117f,t*6+j,4.61f,.081f,c,1-t);
        }
    }

    /// <summary>凝目时眼睑像两块石壳移开，石化仍由原凝视判定。</summary>
    internal static void PetrifyingEye(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        var q=p.At+Vector2.up*1.51f;
        Pupil(l,q,Vector2.right,.47f*r,a,p.X.x,c,a);
        for(int j=-1;j<=1;j+=2)
        {
            var d=Vector2.up*r*(.09f+.47f*a)*j;
            Slab(l,q+d,Vector2.right*.49f*r,new(.17f,.09f),Vector2.up*.14f,c,a);
        }
    }

    /// <summary>生效后石皮从脚背向上爬。原来的控制形体负责剩余时长。</summary>
    internal static void PetrifiedEdge(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int j=0;j<5;j++)
        {
            float s=Clamp01(t*2-j*.21f);
            var q=p.At+new Vector2(Sin(j*4)*.27f,j*.29f*s);
            Crag(l,q,.34f*s,.73f*j,c,1-t*.71f);
        }
    }

    /// <summary>甲片从背脊向肩侧展开，有真实的穿戴位置。</summary>
    internal static void MoltedMail(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=p.At+Vector2.up*1.17f;
        for(int k=0;k<3;k++)
        for(int j=-1;j<=1;j+=2)
        {
            float u=Window(t,.06f*k,.39f+.06f*k);
            var d=new Vector2(j*(.71f-.34f*u-.047f*k),-.21f*k);
            var edge=q+d;
            l.Part(d.y);
            PlateScale(l,edge,Vector2.right*.31f,new Vector2(.13f*j,-.47f),1-u,c,a);
            if(k==0)
                Horn(l,edge,edge+new Vector2(.43f*j,.69f*u),new(.17f*j,.11f),.17f,c,a);
        }
    }

    /// <summary>巨大化的量尺沿实际受术者两侧升高，里面留给原有体型变化。</summary>
    internal static void GiantSap(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=p.At+(p.ActionAge<0?Vector2.zero:p.Section);
        for(int j=-1;j<=1;j+=2)
        {
            var toe=q+Vector2.right*j*(.47f+.43f*t);
            ArmoredSprout(l,toe,1.49f,Window(t,0,.61f),p.Time+j,c,a,true);
            for(int k=0;k<6;k++)
            {
                if(k>t*9)break;
                var mark=toe+Vector2.up*(.27f+.34f*k);
                l.Line(mark,mark+Vector2.right*.19f*j,.083f,c.Fleck,a);
            }
        }
    }

    /// <summary>芥子壳从宽到窄叠合，越靠中心越细。</summary>
    internal static void NutShell(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working,half=Acos(Clamp(p.Section.x,-1,1));
        float r=p.ActionAge<0?.71f:p.Scale*(1-BeatShape.Wave(t,(p.Contents&4)!=0));
        var q=p.At+Vector2.up*.57f;
        Arc(l,q,p.X*r,p.Y*r,-half,half*2,.137f,c,a,false,true);
        for(int j=-2;j<=2;j++)
        {
            var d=Turn(p.X,j*half*.43f);
            var toe=q+d*r;
            var x=Vector2.Perpendicular(d);
            l.Part(toe.y-q.y);
            for(int k=-1;k<=1;k+=2)
            {
                var h=toe+x*k*(.13f+r*.039f);
                Leaf(l,h-d*.21f,h+d*.31f+Vector2.up*.49f,.19f,k*.61f,c,a);
            }
            Gloss(l,toe,.13f,.84f,c,a);
        }
    }

    /// <summary>小印只落在已实际中术的人身侧。</summary>
    internal static void SmallPrint(InkLines l,in InkPose p,in Pigment c)
    {
        float r=.81f-.57f*p.Phase;
        Arc(l,p.At,Vector2.right*r,Vector2.up*r*.37f,p.Phase*6,5.79f,.093f,c,1-p.Phase,true);
        Gloss(l,p.At+Vector2.up*(.23f+r),r*.31f,.91f,c,1-p.Phase);
    }

    /// <summary>冷锡沿实际切线变成一排交错的凿楔。</summary>
    internal static void FrostWedge(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var q=p.At+Vector2.up*.71f;
        if(p.Section.sqrMagnitude<.01f)
        {
            Prism(l,q-p.X*.43f,p.Y*.23f,Vector2.up*.21f,q+p.X*.81f,.61f,c,a);
            return;
        }
        int count=Clamp(CeilToInt(p.Section.magnitude*1.37f),2,12);
        for(int j=0;j<count;j++)
        {
            float u=j/(float)count;
            var at=q+p.Section*u;
            var high=at+p.Y*(j%2==0?.21f:-.21f)+Vector2.up*(.31f+.19f*Cos(t*9-j));
            var end=at+p.Section/count;
            l.Part(at.y-q.y);
            Prism(l,high,p.Y*.19f,Vector2.up*.11f,end,.23f,c,a);
        }
    }

    /// <summary>破甲确认后碎块自肩头落下。</summary>
    internal static void ShatteredPlate(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int j=-1;j<=1;j++)
        {
            var q=p.At+new Vector2(j*.71f*t,1.13f*(1-t*t));
            PlateScale(l,q,Turn(Vector2.right,7*t+j)*.23f,Vector2.down*.29f,t,c,1-t);
        }
    }

    /// <summary>轻身时羽片逐渐脱开，沿真步留在后方。</summary>
    internal static void Levity(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Time;
        for(int i=0;i<=5;i++)
        {
            var q=p.At;
            if(i>0)
            {
                if(p.Path==null)break;
                var old=p.Path.Behind(.57f*i,out float gap);
                if(gap>0)break;
                q=InkPose.Project(old);
                l.Part(old.y-p.Ground);
            }
            var end=q+new Vector2(.37f*Sin(t*6+i),.51f+.17f*Cos(i-4*t));
            Feather(l,q,end,.179f,.61f,c,a*(1-i*.13f),true);
        }
    }

    /// <summary>生变林的种子在六个实际落点分别开裂，两根坏掉就随阵散去。</summary>
    internal static void MorphGrove(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        for(int j=0;j<b.Total;j++)
        {
            if(!b.Live(j))continue;
            var q=b.Foot(j);
            l.Part(q.y-b.At.y);
            b.Edge(l,j,c.Mid);
            float rise=j==b.Landed-1?Window(b.T,0,.76f):1;
            ArmoredSprout(l,q,b.Size*2.13f,rise,p.Time+.71f*j,c,b.A);
        }
        if(b.Landed==0)Gloss(l,b.At+Vector2.up*.37f,.37f,.87f,Pigment.Steel,b.A);
    }

    /// <summary>露、胎、种、树冠分层变化。已离场的露珠不会再补画成活甲。</summary>
    internal static void ThousandSkins(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Time,r=p.Scale,a=p.Working;
        var ranks=new RankLine(p,p.Seed);
        int n=ranks.Slots;
        var q=p.At+Vector2.up*r*.47f;
        if(p.Seed>=6)
            ArmoredSprout(l,q,r*1.49f,.81f+.17f*Sin(t*5),t,c,a,true);
        if(p.Seed==9)
            Canopy(l,q+Vector2.up*r*1.17f,1.51f*r,.93f,t,c,a,true);
        for(int j=0;j<n;j++)
        {
            if(!ranks.Present(j))continue;
            float phase=t*3+j*PI*2/n;
            var d=Oval(phase,.81f);
            var hand=q+d*r*(.49f+.17f*p.Seed);
            l.Part(hand.y-q.y);
            if(p.Seed==5)
            {
                // 化枝时每一片银甲沿自己的脉裂开，五色胎才把它们合为一株。
                ArmoredSprout(l,hand,.51f*r,Window(a,.09f*j,.59f+.09f*j),t+j,c,a,d.y>0);
            }
            else if(p.Seed<4)Gloss(l,hand,r*.29f,.87f,Pigment.Steel,a);
            else PlateScale(l,hand,Vector2.Perpendicular(d)*.39f*r,d*.73f*r,.51f+.43f*Sin(phase),c,a);
        }
    }
}
