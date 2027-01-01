using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>可翻转的方孔命钱、天平和指针。厄运由真实的传出者和接收者共同决定。</summary>
internal static partial class Brushwork
{
    /// <summary>方孔钱的边、厚腰、钱眼和刻痕依次翻到正面。</summary>
    private static void Cash(InkLines l,Vector2 at,float r,float turn,in Pigment c,float a,bool rear=false)
    {
        float flat=.13f+.84f*Abs(Cos(turn));
        var h=Vector2.up*(r*flat);
        var n=Vector2.right*r;
        l.Spot(at-Vector2.up*(.17f*r),r,c.Edge,a,rear,flat);
        l.Spot(at,r,c.Base,a,rear,flat);
        l.Spot(at+h*.079f,r*.89f,c.Lit,a,rear,flat);
        l.Spot(at,r*.71f,c.Mid,a,rear,flat);
        if(flat<.28f)return;
        Plane(l,at-(h+n)*.27f,at+(n-h)*.27f,h*.54f,c.Edge,a,rear);
        l.Line(at+(n-h)*.27f,at-(n+h)*.27f,.083f,c.Core,a,rear);
        if(l.Detail>.31f)
            for(int j=-1;j<=1;j+=2)
            {
                var glyph=at+n*(j*.51f);
                l.Line(glyph-h*.117f,glyph+h*.21f,.07f,c.Core,a,rear);
                l.Line(glyph-n*.083f,glyph+n*.083f,.053f,c.Lit,a,rear);
            }
    }

    /// <summary>一枚系在红线上的厄钱，先翻两面，背向时只见一条铜腰。</summary>
    internal static void KnotCash(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        var toe=p.At-p.X*r;
        Strand(l,p.At,toe,p.Y*.36f,.12f,9*p.Time,.129f,"#b63038",a,p.Behind);
        Cash(l,p.At,r*.73f,p.Time*11+p.Seed,c,a,p.Behind);
        Trail(l,p,1.91f*r,.071f,c,a*.73f);
        Shade(l,new(p.At.x,p.Ground),.65f*r,a);
    }

    /// <summary>望气用一线铜尺指向查过的地方。不会替没有厄运的人画锁。</summary>
    internal static void Sounding(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:Window(p.Phase,0,.31f);
        var start=p.At+Vector2.up*.87f;
        var end=start+p.Section*t;
        l.Line(start,end,.073f,c.Lit,p.Working,true);
        for(int i=0;i<6;i++)
        {
            var at=Vector2.Lerp(start,end,i*.19f);
            l.Part(at.y-p.Ground-.87f);
            l.Line(at,at+Vector2.up*(i%2==0?.19f:.43f),.061f,Pigment.Bronze.Lit,p.Working*t);
        }
        l.Part(end.y-p.Ground-.87f);
        Spine(l,end-Vector2.up*.77f,end+Vector2.up*.67f,p.Y*.17f,.11f,c,p.Working);
    }

    /// <summary>截运的刀口只剪红线。实有命钱另由转移事件给出。</summary>
    internal static void CutLuck(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At+Vector2.up*.69f;
        var contact=at+p.Section;
        float t=p.ActionAge<0?0:Window(p.Phase,0,.29f);
        float q=Window(p.Phase,.27f,.48f);
        var pivot=Vector2.Lerp(at,contact,t);
        Strand(l,at,pivot,Vector2.down*.41f,.072f,p.Time*14,.077f,"#bd3441",p.Working);
        l.Part(pivot.y-at.y);
        for(int j=-1;j<=1;j+=2)
        {
            var x=Turn(p.X,j*(.81f-.79f*q));
            Facet(l,pivot-x*.46f,pivot+x*.47f,Vector2.Perpendicular(x)*.14f,c,p.Working);
        }
    }

    /// <summary>借运把正钱高托，债线却向下坠。</summary>
    internal static void FloatingDebt(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        var foot=p.At+Vector2.right*.63f;
        var at=foot+Vector2.up*(.62f+t*1.13f);
        Strand(l,foot,at,Vector2.right*(.23f*Sin(t*7)),.041f,p.Time*13,.081f,"#b13b41",p.Working);
        Cash(l,at,.46f,t*PI,c,p.Working);
        for(int j=-1;j<=1;j+=2)
            l.Spot(foot+Vector2.right*(j*.18f),.13f,c.Edge,p.Working,true);
    }

    /// <summary>替劫撑开一把伞，伞尖在上。师徒间的债线由实际承接时的两端决定。</summary>
    internal static void Parasol(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Phase;
        var pivot=p.At+Vector2.up*(1.26f*r);
        var top=pivot+Vector2.up*.73f;
        l.Part(.26f);
        l.Line(p.At+Vector2.up*.39f,top,.124f,c.Base,p.Working);
        float q=p.ActionAge<0?t*.7f:.73f+.27f*Window(t,0,.26f);
        for(int i=0;i<10;i++)
        {
            var edge=pivot+Oval(i*.62832f)*(q*r);
            var end=pivot+Oval((i+1)*.62832f)*(q*r);
            l.Part(edge.y-pivot.y);
            l.Face(top,edge,end,i%2==0?c.Base:c.Mid,p.Working);
            l.Line(top,edge,.077f,c.Lit,p.Working);
            if(i%2==1)Cash(l,edge-Vector2.up*.094f,.14f,t*PI*3,c,p.Working);
        }
        Gloss(l,top,.16f,.81f,c,p.Working);
    }

    /// <summary>实伤前转动的是一根空针。承担者身上的墨由交割事件单独显现。</summary>
    internal static void ArrowFortune(InkLines l,in InkPose p,in Pigment c)
    {
        var start=p.At+Vector2.up*.63f;
        float t=p.ActionAge<0?0:Window(p.Phase,.03f,.31f);
        var tip=start+p.Section*t;
        l.Line(start,tip,.071f,c.Base,p.Working);
        l.Part(tip.y-start.y);
        var d=Turn(p.X,2.26f*(1-t));
        Facet(l,tip-d*.73f,tip+d*.86f,Vector2.Perpendicular(d)*.116f,c,p.Working,false,.32f);
        Cash(l,tip-d*.61f,.19f,p.Time*9,c,p.Working);
    }

    /// <summary>逆命只逆转这一圈刻度。流失的气血从指尖向地面坠下。</summary>
    internal static void RewindDial(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,q=p.ActionAge<0?p.Phase:.91f-2.44f*p.Phase;
        var at=p.At+Vector2.up*.64f;
        for(int j=0;j<8;j++)
        {
            float f=j*PI*.25f+q;
            var start=at+Oval(f)*.78f;
            var tip=at+Oval(f)*1.19f;
            l.Part(tip.y-at.y);
            l.Line(start,tip,.13f,j%2==0?c.Lit:c.Base,a);
        }
        Facet(l,at,at+Oval(q*2)*1.21f,Vector2.Perpendicular(Ray(q*2))*.138f,c,a);
        if(p.ActionAge>=0)Gloss(l,at+new Vector2(.32f,-p.Phase*.58f),.146f,1.16f,Pigment.Flame,a);
    }

    /// <summary>每震一次，灾针跨过三枚刻钱。十二个方位清晰可数。</summary>
    internal static void TwelveHours(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        int step=RoundToInt(p.Extrusion.x);
        for(int i=0;i<12;i++)
        {
            var root=p.At+Ray(i*PI/6)*r*.93f;
            float turn=i/3==step-1?p.Phase*PI:0;
            l.Part(root.y-p.Ground);
            Shade(l,root,.37f,a);
            Cash(l,root+Vector2.up*.31f,.32f,turn,c,a);
        }
        float angle=(Max(0,step-1)+Window(p.Phase,0,.47f))*PI*.5f;
        var tip=p.At+Ray(angle)*(r*.83f);
        l.Part(tip.y-p.Ground);
        Facet(l,p.At-Ray(angle)*.36f,tip,Ray(angle+1.57f)*.24f,Pigment.Flame,a);
    }

    /// <summary>众生命盘。秤盘的高低来自尚未离手的份数，两侧的命钱依实际成员取舍。</summary>
    internal static void HeavenScale(InkLines l,in InkPose p,in Pigment c)
    {
        var stocks=new RankLine(p,12);
        float weight=0;
        for(int i=0;i<stocks.Slots;i++)if(stocks.Present(i))
            weight+=(i%2==0?-1:1)*stocks.Open(i);
        float tilt=(.42f-p.Extrusion.y/Max(1,p.Contents))*.35f+Clamp(weight*.093f,-.21f,.21f);
        float r=p.Scale,a=p.Working;
        var hub=p.At+Vector2.up*(1.71f*r);
        l.Part(1.41f);
        if(p.Seed==1){Cash(l,hub,.49f,p.Time*4,c,a);return;}
        for(int j=-1;j<=1;j+=2)
        {
            var edge=hub+Ray(tilt)*(j*r*1.32f);
            var tray=edge-Vector2.up*.81f;
            l.Line(hub,edge,.157f,c.Mid,a);
            for(int h=-1;h<=1;h+=2)l.Line(edge,tray+Vector2.right*(h*.41f),.071f,c.Lit,a);
            l.Spot(tray,.55f,c.Base,a,false,.35f);
            for(int i=j>0?0:1;i<stocks.Slots;i+=2)
            {
                if(!stocks.Present(i))continue;
                var coin=tray+new Vector2(.029f*Sin(i*7),.151f*(i/2)+.09f);
                Cash(l,coin,.28f,1.19f+(stocks.Waiting(i)?0:.47f),c,a);
            }
        }
        if(p.Seed>=3)Arc(l,hub,Vector2.right*r,Vector2.up*r,.04f,PI*2,.14f,c,a,false,false);
        Pupil(l,hub,Vector2.right,r*.43f,.83f,tilt,c,a);
    }

    /// <summary>记在承担者脚下的一道厄痕。</summary>
    internal static void DebtInk(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At+Vector2.up*.78f;
        var tip=at-Vector2.up*(.71f*p.Phase);
        Spine(l,at,tip,Vector2.left*.17f,.129f,Pigment.Flame,1-p.Phase);
        l.Spot(tip,.086f,c.Edge,1-p.Phase);
    }

    /// <summary>实收的命线，起点和终点同属本场。无转移事件不画回流。</summary>
    internal static void DebtTransfer(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At+Vector2.up*.76f;
        var start=at+p.Section;float t=p.Phase;
        var knot=Vector2.Lerp(start,at,t)+Vector2.up*(.72f*Sin(PI*t));
        Strand(l,start,at,Vector2.up*.72f,.041f,p.Time*12,.084f,"#bb363e",1-t);
        l.Part(knot.y-at.y);
        Cash(l,knot,.31f,t*PI*2,c,1-t*t);
    }
}
