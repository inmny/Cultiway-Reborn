using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>冶炼从锭模到锤砧。锻甲取真实受者，金属热胀和冷淬按材料变化手绘。</summary>
internal static partial class Brushwork
{
    /// <summary>锻锤沿真实握杆摆动。锤面有上下厚薄，柄穿过锤头，击面朝向落点。</summary>
    private static void Mallet(InkLines l,Vector2 grip,Vector2 head,float r,in Pigment c,float a,bool back=false)
    {
        var axis=(head-grip).normalized;
        var face=Vector2.Perpendicular(axis)*r;
        l.Line(grip,head+axis*r*.34f,.23f*r,"#281d2b",a,back);
        l.Line(grip,head,.14f*r,"#af7542",a,back);
        Slab(l,head-Vector2.up*.19f*r,axis*(.31f*r),face*.52f,Vector2.up*.39f*r,c,a,back);
        for(int k=-1;k<=1;k+=2)
            l.Line(head+face*k*.51f-axis*r*.24f,head+face*k*.51f+axis*r*.24f,.144f*r,c.Core,a,back);
        l.Spot(head,.099f*r,c.Mid,a,back);
    }

    /// <summary>凹腰大砧的足比腰宽，尖角在出刃一侧，热铁取砧面高度。</summary>
    private static void Anvil(InkLines l,Vector2 foot,float r,in Pigment c,float a)
    {
        var x=new Vector2(.81f,-.12f)*r;var z=new Vector2(.26f,.39f)*r;var up=Vector2.up*r;
        Shade(l,foot,r,a);
        Slab(l,foot,x*.91f,z,up*.29f,c,a);
        Slab(l,foot+up*.27f,x*.53f,z*.81f,up*.41f,c,a);
        var top=foot+up*.61f;
        Slab(l,top,x,z,up*.31f,c,a);
        Facet(l,top+x*.91f,top+x*1.72f+up*.41f,z*.51f,c,a);
    }

    /// <summary>真实地面来路卷起几簇铁砂。飞砂一簇只有一个受力中心。</summary>
    internal static void GritCrawl(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        Trail(l,p,r*3.96f,.19f*r,c,a,.11f);
        for(int j=0;j<11;j++)
        {
            float u=Repeat(j*.38f+p.Time*1.72f,1);
            var q=p.At-p.X*r*(u*1.62f-.41f)+p.Y*(.69f*Sin(7*j+.34f*p.Time));
            var up=Vector2.up*(r*.47f*Abs(Sin(3*PI*u)));
            l.Spot(q,.17f*r,c.Edge,a*.53f,true,.54f);
            Facet(l,q+up,q+up+p.X*(.34f*r),p.Y*.159f,j%4==0?Pigment.Flame:c,a,p.Behind);
        }
    }

    /// <summary>熔液沿石槽注模。细铁水先行，凝固后才露出冷硬锭面。</summary>
    internal static void MoltenRun(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=p.At+new Vector2(-1.16f,.17f);
        var mold=p.At+new Vector2(.93f,.24f);
        Vessel(l,q,.74f,1.39f,.86f,1-t,c,Pigment.Flame,a);
        Slab(l,mold,new(.69f,.09f),new(-.057f,.36f),Vector2.up*.23f,c,a);
        if(t==0)return;
        var lip=q+new Vector2(.47f,.97f);
        var low=mold+Vector2.up*.28f;
        float flow=Window(t,0,.39f);
        Strand(l,lip,Vector2.Lerp(lip,low,flow),Vector2.up*.21f,.024f,p.Time,.24f,"#ff7a17",a*(1-Window(t,.59f,.85f)));
        Slab(l,low,new(.61f,.08f),new(-.04f,.28f),Vector2.up*(.34f*Window(t,.34f,.81f)),
            t>.73f?c:Pigment.Flame,a*flow);
    }

    /// <summary>炽铁入水从刃尖冷到刃根，白气留在水面，冷纹留在金属上。</summary>
    internal static void QuenchLine(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        var toe=p.At-Vector2.right*1.16f;
        Vessel(l,toe,.91f,.92f,1,.93f,Pigment.Rock,Pigment.Glass,a);
        var q=toe+Vector2.up*(.93f+.84f*Abs(Cos(PI*t)));
        var tip=q+new Vector2(.51f,1.09f);
        var seam=Vector2.Lerp(q,tip,Window(t,.23f,.83f));
        l.Line(q,tip,.36f,c.Base,a);
        l.Line(seam,tip,.271f,Pigment.Flame.Lit,a*(1-Window(t,.71f,.89f)));
        l.Line(q,seam,.279f,c.Lit,a);
        for(int i=1;i<5;i++)
            l.Line(Vector2.Lerp(q,seam,i*.23f),Vector2.Lerp(q,seam,i*.23f)+new Vector2(-.16f,.09f),.07f,c.Edge,a*t);
    }

    /// <summary>甲片朝向穿戴者。内排先扣，外排晚一锤挂下。</summary>
    private static void Scales(InkLines l,Vector2 at,float r,float close,float rows,in Pigment c,float a)
    {
        for(int j=0;j<rows;j++)
        {
            float q=Clamp01(close*1.62f-.19f*j);
            for(int i=-2;i<=2;i++)
            {
                float x=i*(.31f+.23f*(1-q));
                var root=at+new Vector2(x,-.31f*j+.14f*Abs(x))*r;
                var tip=root+Vector2.down*(r*(.29f+.31f*q));
                Facet(l,root,tip,Vector2.right*(.24f*r),c,a*q);
                if(l.Detail>.53f)l.Spot(root,.069f,c.Core,a*q);
            }
        }
    }

    /// <summary>锻甲在收取护甲的那人胸前逐排捶合。</summary>
    internal static void RaiseScales(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase;
        var q=p.At+(t>0?p.Section:Vector2.zero)+Vector2.up*1.29f;
        l.Part(q.y-1.31f-p.Ground);
        Scales(l,q,.94f,t,3,c,p.Working);
        var grip=q+new Vector2(-1.14f,.14f);
        Mallet(l,grip,grip+Ray(.89f*Abs(Cos(PI*t*2))-.29f),.67f,c,p.Working*(1-t));
    }

    /// <summary>聚矿从实际交付者手中取锭，到接受者身边停下。中间不生成第二件原料。</summary>
    internal static void AttractedIngot(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:Window(p.Phase,.03f,.81f),a=p.Working;
        if(p.ActionAge<0){Palm(l,p.At+Vector2.up*.73f,p.X,.63f,.38f,1,c,a);return;}
        var d=p.Section*t;
        var q=p.At+d+Vector2.up*(.69f+Sin(PI*t));
        l.Part(d.y);
        Shade(l,p.At+d,.67f,a,Sin(PI*t));
        Slab(l,q,new(.55f,.17f),new(-.21f,.28f),Vector2.up*.36f,c,a);
        Strand(l,q,p.At+p.Section+Vector2.up*.49f,Vector2.up*.26f,.079f,p.Time,.079f,c.Fleck,a);
    }

    /// <summary>震砧发力点留在砧面。沿地推进的挤压力与真实反程共用同一位置。</summary>
    internal static void AnvilPeal(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var toe=p.At+p.X*.47f;
        Anvil(l,toe,.81f,c,a);
        var grip=toe+new Vector2(-.99f,.93f);
        Mallet(l,grip,grip+Ray(-.09f+1.25f*(p.ActionAge<0?p.Phase:1-Window(t,0,.21f))),.82f,Pigment.Steel,a);
        if(t<=0)return;
        float u=BeatShape.Wave(t,(p.Contents&4)!=0),r=p.Scale*u;
        float half=Acos(Clamp(p.Section.x,-1,1));
        Arc(l,p.At,p.X*r,p.Y*r,-half,2*half,.191f,c,a,true,true);
        for(int i=-3;i<=3;i++)
        {
            var dir=Turn(p.X,i*.31f*half);
            var q=p.At+dir*r;
            l.Part(q.y-p.Ground);
            Facet(l,q,q-dir*.39f+Vector2.up*(.24f+.18f*Sin(5*i+17*t)),Vector2.Perpendicular(dir)*.16f,c,a);
        }
    }

    /// <summary>淬料从刃根抽长，热红沿脊向后退，冷刃在前。</summary>
    internal static void HotSpear(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var grip=p.At-p.X*r;
        Trail(l,p,r*2.38f,.219f*r,c,a,.08f);
        var tip=p.At+p.X*r*(.31f+.78f*(p.ActionAge<0?p.Phase:1));
        Facet(l,grip,tip,p.Y*.53f,Pigment.Steel,a,p.Behind,.42f);
        l.Line(grip,Vector2.Lerp(tip,grip,.21f+.69f*p.Phase),.16f,c.Lit,a,p.Behind);
        l.Line(grip-p.Y*.58f,grip+p.Y*.58f,.147f,c.Base,a,p.Behind);
    }

    /// <summary>百炼悬锤逐候落在阵心，热风从两只风箱向砧面吹。</summary>
    internal static void HammerKiln(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working,r=p.Scale;
        Anvil(l,p.At,.91f,c,a);
        var fulcrum=p.At+new Vector2(-1.34f,1.71f);
        Mallet(l,fulcrum,fulcrum+Ray(.98f-1.45f*Window(t,.19f,.71f))*1.57f,1.19f,c,a);
        for(int j=-1;j<=1;j+=2)
        {
            var x=Vector2.right*j;
            var q=p.At+x*r*.77f;
            Slab(l,q,x*(.67f-.39f*t),Vector2.up*.34f,Vector2.up*.57f,c,a);
            Blaze(l,q+Vector2.up*.49f,-x,.34f*r,p.Time+j,Pigment.Flame,a);
        }
    }

    /// <summary>以砧为山门，顶上双锤交替，炉脚压在巨相底下。</summary>
    internal static void HammerMountain(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var q=p.At+Vector2.up*1.31f*r;
        l.Part(1);
        if(p.Seed>1)Anvil(l,q,r*1.16f,c,a);
        if(p.Seed==3)
        {
            // 翻炉时坩埚抬起半边。铁水只落向身后的砧面，出阵的是本人的铁砂。
            float turn=Window(p.Phase,0,.47f)*(1-Window(p.Phase,.71f,1));
            var basin=q+new Vector2(-.59f,1.17f)*r;
            var lip=Kettle(l,basin,.74f*r,.09f+turn*1.04f,Pigment.Rock,a);
            var bed=q+Vector2.up*.51f*r;
            if(turn>.03f)
            {
                Strand(l,lip,bed,Vector2.right*.21f*r,.04f,p.Time*9,.16f*r,Pigment.Flame.Lit,a*turn);
                Blaze(l,bed,Vector2.up,.63f*r,p.Time,Pigment.Flame,a*turn);
            }
        }
        if(p.Seed==4)Cauldron(l,q+Vector2.up*r,1.01f*r,p.Time,p.Phase,.93f,c,a);
        for(int j=-1;j<=1;j+=2)
        {
            var grip=q+new Vector2(j*1.91f,1.16f)*r;
            var tip=grip+new Vector2(-j*.93f,.86f*Sin(p.Time*6+j*1.3f))*r;
            Mallet(l,grip,tip,r*.89f,Pigment.Bronze,a);
        }
    }

    internal static void SteamOff(InkLines l,in InkPose p,in Pigment c)
    {
        for(int i=0;i<3;i++)
        {
            var q=p.At+new Vector2(i*.37f-.29f,.39f+p.Phase*.82f);
            Strand(l,q,q+Vector2.up*.71f,Vector2.right*.23f,.11f,p.Time,.091f,c.Core,1-p.Phase);
        }
    }

    internal static void WeightDrop(InkLines l,in InkPose p,in Pigment c)
    {
        float u=p.Phase;
        Arc(l,p.At,Vector2.right*(.31f+u),Vector2.up*(.18f+.57f*u),.19f,5.41f,.117f,c,1-u,true,true);
    }
}
