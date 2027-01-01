using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>刀工、锅、蒸笼和分食的不同节拍。每只碗只认一次真实领用。</summary>
internal static partial class Brushwork
{
    /// <summary>菜刀以实际握点、刀背和刀腹拼成，刀身翻到一半才露出整条刃口。</summary>
    private static void Cleaver(InkLines l,Vector2 grip,Vector2 edge,Vector2 flat,float a)
    {
        var d=edge-grip;
        var root=grip+d*.31f;
        var mid=Vector2.Lerp(root,edge,.54f);
        l.Line(grip,root,.21f,"#452435",a);
        l.Line(grip,root,.11f,"#c87941",a);
        l.Face(root+flat,edge+flat,edge,"#677997",a);
        l.Face(root+flat,edge,root,"#97aad1",a);
        l.Face(root,edge,mid-flat*.27f,"#d8ecea",a);
        l.Line(root+flat,edge+flat,.089f,"#302842",a);
        l.Line(root,edge,.077f,"#fff8cf",a);
        l.Spot(edge-d*.073f+flat*.71f,.071f,"#382c43",a);
    }

    /// <summary>笼屉横向压竹篾，分层露出热气，揭开的层才显出里面的食物。</summary>
    private static void Basket(InkLines l,Vector2 toe,float r,int layers,float lid,float time,
        in Pigment c,float a)
    {
        var up=Vector2.up*r;
        var x=Vector2.right*r;
        Shade(l,toe,r,a);
        for(int i=0;i<layers;i++)
        {
            var at=toe+up*.41f*i;
            Plane(l,at-x,at+x,up*.43f,c.Mid,a);
            l.Spot(at,r,c.Base,a,false,.39f);
            l.Spot(at+up*.34f,r,c.Mid,a,false,.39f);
            Arc(l,at,x,up*.39f,PI,PI,.107f,c,a);
            for(int j=-2;j<=2;j++)
            {
                var q=at+x*j*.36f-up*(.29f-.021f*j*j);
                l.Line(q,q+up*.21f,.061f,c.Lit,a);
            }
        }
        var top=toe+up*(.41f*layers);
        l.Spot(top,r*.89f,c.Base,a,false,.41f);
        if(lid>.14f)
        {
            for(int i=0;i<3;i++)
            {
                var bun=top+Oval(2.094f*i)*r*.46f;
                l.Spot(bun,r*.29f,"#fff4d2",a,false,.79f);
                l.Line(bun,bun+new Vector2(-.11f,.11f)*r,.071f,c.Lit,a);
            }
            Steam(l,top,r,time,.11f,c,a*lid);
        }
        var cover=top+new Vector2(.19f*lid,.19f+lid*.97f)*r;
        Gloss(l,cover,r*1.03f,.43f,c,a);
        Arc(l,cover+up*.26f,x*.26f,up*.19f,0,PI,.118f,c,a);
    }

    /// <summary>两根竹筷依次夹起一粒饭食。起点和落点都来自真正的领受。</summary>
    private static void Chopsticks(InkLines l,Vector2 bite,Vector2 x,float r,float open,in Pigment c,float a)
    {
        var y=Vector2.Perpendicular(x);
        for(int j=-1;j<=1;j+=2)
        {
            var end=bite-x*r*1.37f+y*(.14f*r*j);
            var tip=bite+y*(r*j*(.038f+.12f*open));
            l.Line(end,tip,.096f,c.Base,a);
            l.Line(end,Vector2.Lerp(end,tip,.33f),.093f,c.Lit,a);
        }
    }

    /// <summary>庖丁斜进、分肉、收刃与交锋换手，刀尖对准真实的切入点。</summary>
    internal static void ChefSlice(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        var end=Joint(p)+Vector2.up*.69f;
        var q=p.At+Vector2.up*.96f;
        float size=(p.Contents&1)!=0?1.39f:1;
        var n=Vector2.Perpendicular((end-q).normalized);
        Cleaver(l,q,end,n*(size*(.34f+.43f*Sin(PI*t))),a);
        if(t>.23f&&t<.73f)
        {
            var tip=end-n*.14f;
            Glint(l,tip,.29f,t*5,c,a);
            for(int j=1;j<4;j++)
            {
                var peel=tip-p.X*j*.29f;
                Spine(l,peel,peel+n*.33f,n*.13f,.071f,c,a*.74f);
            }
        }
    }

    /// <summary>灶口掀起两边火舌再往锅心倒卷，离火时铁锅留在手边。</summary>
    internal static void HearthFire(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale,t=p.Phase;
        if(p.ActionAge<0)
            Vessel(l,p.At,r*1.17f,.61f,.98f,.81f,Pigment.Rock,c,a);
        else Trail(l,p,r*2.11f,.37f*r,c,a,.31f);
        for(int j=-1;j<=1;j+=2)
        {
            var d=p.Y*j*Sin(t*PI)*.69f;
            Blaze(l,p.At+d,-p.X+Vector2.up*.39f,r*.87f,p.Time+j,Pigment.Flame,a,p.Behind);
        }
        Gloss(l,p.At,.21f*r,.61f,c,a,p.Behind);
    }

    /// <summary>分食只有一份，筷尖夹着真领受那一口从盘中送过去。</summary>
    internal static void ServeDish(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        var q=p.At+new Vector2(-.79f,.49f);
        Saucer(l,q,.79f,1-t,c,a);
        if(t<=0)return;
        float f=Window(t,0,.89f);
        var end=p.At+p.Section+Vector2.up*1.04f;
        var bite=Vector2.Lerp(q+Vector2.up*.39f,end,f)+Vector2.up*(1.16f*Sin(PI*f));
        l.Part(p.Section.y*f);
        Chopsticks(l,bite,Turn(p.X,-.41f*Sin(PI*t)),.81f,1-t,c,a);
        Gloss(l,bite,.19f*(1-Window(t,.74f,.91f)),.87f,c,a);
    }

    /// <summary>暖胃的汤从勺沿往下流，直到补血落账才有面色回暖。</summary>
    internal static void WarmBroth(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var at=p.At+(t>0?p.Section:Vector2.zero);
        l.Part(at.y-p.Ground);
        var bowl=at+new Vector2(-.81f,.39f);
        Saucer(l,bowl,.74f,.97f-t*.61f,c,a);
        Steam(l,bowl+Vector2.up*.47f,.71f,p.Time,.13f,c,a);
        var spoon=Vector2.Lerp(bowl+Vector2.up*.37f,at+Vector2.up*.99f,Window(t,0,.69f));
        l.Line(spoon,spoon+new Vector2(-.58f,.47f),.119f,c.Base,a);
        Gloss(l,spoon,.21f,.47f,c,a);
    }

    /// <summary>补元三枣沿气脉分次入腹，不把灵力画成气血回复。</summary>
    internal static void Dates(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        var q=p.At+(t>0?p.Section:Vector2.zero)+Vector2.up*.73f;
        l.Part(q.y-.73f-p.Ground);
        for(int j=0;j<3;j++)
        {
            float f=1-Window(t,j*.17f,.49f+j*.17f);
            var d=Oval(j*2.09f+p.Time*4,.71f)*f;
            Gloss(l,q+d,.19f*f,1.11f,Pigment.Flame,a);
            if(t>0)l.Line(q+d,q+d*.61f,.069f,c.Core,a);
        }
    }

    /// <summary>验毒针为银柄，两处试液交替变暗。是否拔掉自己的毒另等解除结果。</summary>
    internal static void SilverPick(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var tip=p.At+p.X*r;
        Trail(l,p,1.77f*r,.061f,c,a);
        Needle(l,tip,p.At-p.X*r*1.43f,r*.84f,c,a,p.Behind);
        var mark=Vector2.Lerp(tip,p.At,p.Phase);
        l.Line(tip,mark,.17f*r,c.Edge,a,p.Behind);
        Gloss(l,tip,.23f*r,.97f,Pigment.Arc,a,p.Behind);
        Glint(l,mark,.33f*r,p.Time*11,c,a,p.Behind);
    }

    /// <summary>一席一张案。第几位客人由本席的实收次序决定，无人领用便不摆空碗。</summary>
    internal static void SeatedGuests(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        int n=p.Contents>1?(int)p.Extrusion.y:0;
        var toe=p.At-Vector2.right*.79f;
        if(n==0)
        {
            Slab(l,toe,new(1.27f,.11f),new(-.19f,.51f),Vector2.up*.49f,Pigment.Rock,a);
            Basket(l,toe+Vector2.up*.53f,.69f,2,Sin(PI*t),p.Time,c,a);
        }
        if(t==0)return;
        float u=Window(t,n*.064f,.57f+n*.064f);
        var at=Vector2.Lerp(toe+Vector2.up*.79f,p.At+p.Section+new Vector2(.63f,.43f),u)
            +Vector2.up*(.71f*Sin(u*PI));
        l.Part(p.Section.y*u);
        Saucer(l,at,.49f,.83f,c,a*u);
        if(u>.47f)Steam(l,at+Vector2.up*.27f,.51f,p.Time,.09f,c,a);
    }

    /// <summary>蒸屉一候一揭，蒸汽沿有效落区外涌。受益点不由锅边的来客数量推算。</summary>
    internal static void StackedBaskets(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,r=p.Scale,a=p.Working;
        Basket(l,p.At,r*.41f,3,Sin(PI*t),p.Time,c,a);
        for(int j=0;j<6;j++)
        {
            var d=Ray(j*1.047f);
            var at=p.At+d*(r*(.26f+.61f*t));
            l.Part(at.y-p.Ground);
            Steam(l,at,r*.34f,p.Time+j,d.x*.31f,c,a*.79f);
        }
    }

    /// <summary>巨相由一刀、三味、灶台到烟火人家。屋顶挑起，檐下有人间灯火。</summary>
    internal static void KitchenGod(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var q=p.At+Vector2.up*(1.19f*r);
        l.Part(1.13f);
        if(p.Seed==1){Cleaver(l,q,q+Vector2.right*r*1.39f,Vector2.up*.41f*r,a);return;}
        Basket(l,q,r*.91f,p.Seed-1,.81f*Sin(p.Phase*PI),p.Time,c,a);
        if(p.Seed>=3)
            for(int j=-1;j<=1;j+=2)
            {
                var lamp=q+new Vector2(j*1.36f,.71f)*r;
                Lantern(l,lamp,.54f*r,p.Time+j,Pigment.Flame,a,true);
                l.Line(lamp,lamp+Vector2.up*.97f*r,.089f,c.Base,a);
            }
        if(p.Seed==4)Roof(l,q+Vector2.up*1.81f*r,2.17f*r,.87f*r,.41f,Pigment.Rock,a);
    }
}
