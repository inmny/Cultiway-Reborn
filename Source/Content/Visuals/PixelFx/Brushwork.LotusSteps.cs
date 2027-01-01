using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>佛门从拈花、合掌和一声钟里变化。花开依脚点，大掌的落地与阵拍相接。</summary>
internal static partial class Brushwork
{
    /// <summary>莲心低，外瓣先铺在水面，内瓣迟半拍抬起；花托始终在实际脚点。</summary>
    private static void Lotus(InkLines l,Vector2 toe,float r,float bloom,float t,in Pigment c,float a)
    {
        if(r<.04f||a<.03f)return;
        Shade(l,toe,.99f*r,a);
        var centre=toe+Vector2.up*(.13f*r);
        int n=l.Detail>.41f?8:5;
        for(int ring=0;ring<2;ring++)
        {
            float q=Clamp01(bloom*1.38f-ring*.37f);
            for(int i=0;i<n;i++)
            {
                float theta=2*PI*i/n+ring*.39f+.08f*Sin(t+i);
                var petal=Oval(theta,.53f);
                var d=petal*((.23f+q*.78f)*r*(1-.33f*ring));
                var end=centre+d+Vector2.up*((.59f+.26f*ring-.42f*q)*r);
                l.Part(toe.y+d.y*.71f-l.Ground);
                var side=Vector2.Perpendicular((end-centre).normalized)*r*.21f;
                Facet(l,centre,end,side,ring==0?c:Pigment.Glass,a,false,.55f);
                if(l.Detail>.59f)l.Line(centre,end,.043f*r,c.Core,a);
            }
        }
        l.Part(toe.y-.14f*r-l.Ground);
        Gloss(l,centre+Vector2.up*(.13f*r),r*.26f,.63f,Pigment.Bronze,a);
    }

    /// <summary>金珠破空。珠内一圈莲纹翻过时中心透亮。</summary>
    internal static void Mani(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        Gloss(l,p.At,r*.72f,.93f,c,a,p.Behind);
        for(int i=0;i<4;i++)
        {
            float u=i*PI*.5f+p.Time*5;
            var x=Oval(u,.69f);
            Facet(l,p.At+x*(r*.39f),p.At+x*(r*1.1f),Vector2.Perpendicular(x)*(.19f*r),c,a,p.Behind);
        }
        Shade(l,new(p.At.x,p.Ground),r,a,p.Extrusion.y);
    }

    /// <summary>戒律从额前合掌，到两肩分别解结。</summary>
    internal static void Repent(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?1-p.Phase:p.Phase;
        for(int j=-1;j<=1;j+=2)
        {
            var hand=p.At+new Vector2(j*(.34f+t*.89f),.92f);
            l.Part(-.16f);
            Palm(l,hand,Turn(Vector2.up,j*(.23f+.34f*t)),.86f,.27f,j,c,p.Working);
            Gloss(l,hand+Vector2.down*.26f,.117f,1,Pigment.Steel,p.Working);
        }
    }

    /// <summary>梵音随钟震向前展开。声纹的头就是命中线。</summary>
    internal static void Chant(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase;
        var heart=p.At+Vector2.up*1.17f;
        Bell(l,heart,.76f,Sin(PI*t*2),c,a);
        if(p.ActionAge<0)return;
        float r=BeatShape.Wave(t,(p.Contents&4)!=0)*p.Scale;
        float span=Acos(Clamp(p.Section.x,-1,1));
        var at=p.At+Vector2.up*.37f;
        Arc(l,at,p.X*r,p.Y*r,-span,span*2,.126f,c,a,true);
        for(int i=-3;i<=3;i++)
        {
            var n=Turn(p.X,span*(i*.3f));
            var foot=p.At+n*r;
            var point=foot+Vector2.up*.47f;
            l.Part(foot.y-p.Ground);
            Facet(l,foot,point,Vector2.right*.16f,c,a);
            l.Spot(point+Vector2.up*.12f,.067f,c.Core,a);
        }
    }

    /// <summary>降魔杵先横托，临落竖起，三钴各由圆肩回扣到尖端。</summary>
    private static void Sceptre(InkLines l,Vector2 centre,Vector2 x,float r,in Pigment c,float a)
    {
        var n=Vector2.Perpendicular(x);
        l.Line(centre-x*r*.58f,centre+x*r*.58f,.29f*r,c.Edge,a);
        l.Line(centre-x*r*.57f,centre+x*r*.57f,.13f*r,c.Core,a);
        for(int j=-1;j<=1;j+=2)
        {
            var root=centre+x*(j*r*.54f);
            var tip=centre+x*(j*r*1.39f);
            for(int i=-1;i<=1;i++)
                Spine(l,root,tip,n*(i*.28f*r),.114f*r,c,a);
            Gloss(l,root,.21f*r,.91f,c,a);
        }
    }

    /// <summary>杵头落在实际直线终点，障碍前就地收力。</summary>
    internal static void Vajra(InkLines l,in InkPose p,in Pigment c)
    {
        float q=p.ActionAge<0?0:Window(p.Phase,0,.31f);
        var toe=p.At+p.Section*q;
        float lift=1.28f+.73f*Sin(q*PI);
        var d=Turn(Vector2.right,q*PI*.5f);
        l.Part(toe.y-p.Ground);
        Shade(l,toe,.79f,p.Working,lift);
        Sceptre(l,toe+Vector2.up*lift,d,.91f,c,p.Working);
        l.Line(p.At,toe,.105f,c.Lit,p.Working*.68f,true);
    }

    /// <summary>度化递出一朵莲苞。信仰变更有独立回执。</summary>
    internal static void ShrineFlower(InkLines l,in InkPose p,in Pigment c)
    {
        Lotus(l,p.At,p.Scale*1.19f,Window(p.Phase,.31f,.94f),p.Time,c,p.Working);
        var stem=p.At-p.X*.79f;
        Spine(l,p.At,stem,Vector2.down*.29f,.073f,Pigment.Jade,p.Working,p.Behind);
    }

    /// <summary>待发时有绳，离腕的每一颗只画本珠和穿孔。</summary>
    internal static void StringBead(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale*.57f;
        if(p.ActionAge<0)l.Line(p.At-p.Y*.73f,p.At+p.Y*.73f,.088f,"#ae452d",a,p.Behind);
        else Trail(l,p,r*2.21f,.097f,c,a);
        Gloss(l,p.At,r,.92f,p.Seed%3==0?Pigment.Jade:c,a,p.Behind);
        var n=Turn(p.X,p.Time*9);
        l.Line(p.At-n*r*.28f,p.At+n*r*.28f,r*.26f,c.Edge,a,p.Behind);
    }

    /// <summary>走到哪才开到哪。花沿走过的地面退回，腾起时脚底仍留白。</summary>
    internal static void LotusSteps(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path==null){Lotus(l,new(p.At.x,p.Ground),.83f,p.Phase,p.Time,c,p.Working);return;}
        for(int j=0;j<3;j++)
        {
            var step=p.Path.Behind(j*1.49f,out float rest);
            if(rest>0)break;
            Lotus(l,step,.92f-.079f*j,.48f+.24f*j,p.Time+j,c,p.Working*(1-.27f*j));
        }
    }

    /// <summary>真人落地才有最后一圈莲心。</summary>
    internal static void LotusToe(InkLines l,in InkPose p,in Pigment c)=>
        Lotus(l,p.At,.94f,Window(p.Phase,0,.57f),p.Time,c,1-p.Phase);

    /// <summary>圆光在肩后，袈裟压在莲座上，不给合掌者画第二张真人脸。</summary>
    private static void Seated(InkLines l,Vector2 at,float r,float q,in Pigment c,float a)
    {
        var head=at+Vector2.up*(1.46f*r);
        var n=Vector2.right*r;
        Arc(l,head,n*.73f,Vector2.up*r*.76f,.04f,6.18f,.123f,c,a);
        var shoulder=at+Vector2.up*.59f*r;
        l.Picture(T.LotusRobe,shoulder,1.43f*r,0,a);
        l.Picture(T.GiltBuddha,head,.98f*r,.017f*Sin(q*PI),a);
        Glint(l,head+Vector2.up*.073f*r,.079f*r,.66f,c,a);
        for(int j=-1;j<=1;j+=2){
            var elbow=at+n*(.71f*j)+Vector2.up*(.56f*r);
            var wrist=at+n*(j*(.081f+.39f*q))+Vector2.up*.86f*r;
            Spine(l,elbow,wrist,Vector2.down*.24f,.21f*r,c,a);
            Palm(l,wrist,Vector2.up,r*.33f,.49f,j,c,a);
        }
        l.Spot(at,.86f*r,c.Mid,a,false,.29f);
    }

    /// <summary>三次压掌仅使用各拍的中心和阵宽。到掌下才出现受力反馈。</summary>
    internal static void JudgementPalm(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale,t=p.Phase;
        l.Part(r*.79f);
        Seated(l,p.At+Vector2.up*(r*.72f),.94f,Sin(PI*t),c,a*.79f);
        float lift=p.ActionAge<0?(1-p.Phase)*1.67f:.14f+1.61f*Window(t,.16f,.58f)*(1-Window(t,.63f,1));
        var at=p.At+Vector2.up*lift;
        Shade(l,p.At,r,a,lift);
        l.Part(-.1f);
        Palm(l,at,Turn(Vector2.up,.42f*Sin(p.Extrusion.x*2.09f)),r*.86f,.13f,1,c,a);
        Arc(l,p.At,Vector2.right*r,Vector2.up*r,.13f,6.12f,.13f,c,a*(1-t),true);
    }

    /// <summary>八部列身时先见莲上诸珠，化神才展完整金身。</summary>
    internal static void GoldenImage(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale;var at=p.At+Vector2.up*(.84f*r);
        if(p.Seed==1)
        {
            float circle=p.Time*3;
            var hand=at+Vector2.up*(.51f*r);
            l.Part(.67f);
            Palm(l,hand,Vector2.up,.79f*r,.57f+.29f*Sin(circle),1,c,p.Working);
            var d=Oval(circle,.87f);
            l.Part(.61f+d.y*.71f);
            Gloss(l,hand+Vector2.up*r*.41f+d*r*.71f,r*.19f,.87f,Pigment.Bronze,p.Working);
            return;
        }
        Lotus(l,at,r*1.29f,Clamp01(p.Time*2),p.Time,c,p.Working);
        l.Part(.61f);
        if(p.Seed==4)
        {
            // 金身高出莲座。光轮在头后，左右两掌从袖中缓推，掌心相向留出真人。
            float ease=Window(p.Phase,0,.63f);
            Seated(l,at,r*1.19f,ease,c,p.Working);
            for(int j=-1;j<=1;j+=2)
            {
                var wrist=at+new Vector2((1.25f-.39f*ease)*j,.41f)*r;
                var elbow=at+new Vector2(.66f*j,1.21f)*r;
                Spine(l,elbow,wrist,new Vector2(.47f*j,-.24f)*r,.25f*r,c,p.Working,false,.51f);
                Palm(l,wrist,Turn(Vector2.up,-j*(.43f-.28f*ease)),r*.72f,.21f,j,c,p.Working);
            }
        }
        else if(p.Seed>=3)Seated(l,at,r*.91f,p.Phase,c,p.Working);
        else
        {
            var ranks=new RankLine(p,8);
            for(int j=0;j<ranks.Slots;j++)
                if(ranks.Present(j))Gloss(l,at+Ray(j*.785f+p.Time)*.89f+Vector2.up*.67f,.16f,.94f,c,p.Working);
        }
    }
}
