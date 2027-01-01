using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>毒性有出处与归宿。接毒成功以后才有回身的胆珠，瘴翅只有飞过才抖落鳞粉。</summary>
internal static partial class Brushwork
{
    /// <summary>毒囊蓄液时向下坠，囊口两瓣被撑开时才露出胆珠。</summary>
    private static void Bladder(InkLines l,Vector2 neck,float r,float fill,float split,
        in Pigment c,float a,bool rear=false)
    {
        var belly=neck-Vector2.up*r*(.44f+.59f*fill);
        var width=r*(.41f+.36f*fill);
        var x=Vector2.right*width;
        Gloss(l,belly,width,1.09f,c,a,rear);
        for(int j=-1;j<=1;j+=2)
        {
            var q=neck+x*.51f*j*split;
            var end=belly+x*.91f*j;
            l.Face(q,belly,end,j<0?c.Mid:c.Base,a,rear);
            Spine(l,q,end,x*.23f*j,.089f,c,a,rear);
            l.Line(q,q+new Vector2(j*.23f,.27f)*r,.084f,c.Lit,a,rear);
        }
        l.Spot(belly-Vector2.up*.16f*r,width*.69f,c.Fleck,a*.66f,rear,.79f);
        if(split>.1f)Gloss(l,neck+Vector2.up*r*split*.29f,.21f*r,1.12f,c,a*split,rear);
    }

    /// <summary>上毒的矢簇浸过一只滴胆，挂液从尖端流回弧槽。</summary>
    internal static void TaintedTip(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.17f,.19f);
        var tip=m.Hand+p.X*(.54f*m.Open-.21f)-Vector2.up*.29f*Sin(PI*m.Open);
        Needle(l,tip,tip-p.X*.89f,.17f,Pigment.Steel,m.Amplitude);
        var at=m.Hand-Vector2.up*.27f;
        Bladder(l,at,.47f,.84f,m.Open,c,m.Amplitude);
        Gloss(l,tip,.14f,1.41f,c,m.Amplitude);
    }

    /// <summary>毒雾由掌缝挤成狭带，远端先散，近侧仍拧在一起。</summary>
    internal static void MiasmaPress(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.13f);
        for(int i=0;i<4;i++)
        {
            float t=Window(m.Angle,.12f*i,.63f+.12f*i);
            var q=m.Hand+p.X*(.31f*i*t)+p.Y*(Sin(i*1.71f+t*6)*.29f);
            Vapour(l,q,.31f+.27f*t,.24f,t,c,m.Amplitude*(.61f-.079f*i));
        }
    }

    /// <summary>蛰雾如伏虫卷腹。手上只有开阖的荚片，真正触发才在脚下迸出紫烟。</summary>
    internal static void DormantPod(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,0,-.12f);
        var x=Turn(p.X,m.Angle*.79f);
        for(int j=-1;j<=1;j+=2)
        {
            var root=m.Hand-x*.46f;
            var tip=m.Hand+x*.53f+p.Y*j*(.47f-.44f*m.Open);
            Leaf(l,root,tip,.43f,j*m.Angle,c,m.Amplitude);
        }
        l.Spot(m.Hand,.19f,c.Fleck,m.Amplitude*(1-m.Open));
    }

    /// <summary>甩囊时胆汁比囊口慢半拍。</summary>
    internal static void SlungVenom(InkLines l,in InkPose p,in Pigment c)
    {
        var m=new Mudra(p,.11f,.43f);
        var at=m.Hand-p.X*.34f*Sin(m.Angle*PI);
        Strand(l,m.Hand,at,m.Y*.19f,.078f,p.Time,.093f,c.Base,m.Amplitude);
        Bladder(l,at,.59f,m.Open,m.Out,c,m.Amplitude);
    }

    /// <summary>瘴翅蛾的鳞粉只从实际飞路脱落，头部沿速度转，翅膀朝外遮起。</summary>
    internal static void DustMoth(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        float clock=p.Time*21+p.Seed*.63f;
        if(p.Path!=null)
        for(int i=1;i<=7;i++)
        {
            var point=p.Path.Behind(i*.47f*r,out float extra);
            if(extra>.031f)break;
            var q=InkPose.Project(point)-Vector2.up*.071f*i+p.Y*Sin(clock*.53f+i*1.53f)*.79f;
            l.Part(point.y-p.Ground);
            l.Spot(q,r*(.34f-.027f*i),c.Base,a*.41f,p.Behind,.74f);
            l.Spot(q,r*.107f,c.Fleck,a*(1-.13f*i),p.Behind);
        }
        l.Part(0);
        Moth(l,p.At,p.X,1.36f*r,clock,c,a,p.Behind);
        var tail=p.At-p.X*.51f*r;
        Gloss(l,tail,.27f*r,1.01f,c,a,p.Behind);
        l.Spot(tail,.143f*r,c.Fleck,a,p.Behind);
    }

    /// <summary>引毒从刚刚解毒的一方沿指引回身，接毒的施术人不生成另一条线。</summary>
    internal static void DrawVenom(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge<0){DormantPod(l,p,c);return;}
        var from=p.At+p.Section+Vector2.up*.77f;
        var q=p.At+Vector2.up*1.04f;
        var bend=Vector2.up*.73f;
        Spine(l,from,q,bend,.099f,c,p.Working*.71f);
        for(int j=0;j<4;j++)
        {
            float t=Window(p.Phase,.083f*j,.63f+.11f*j);
            l.Part(p.Section.y*(1-t));
            Drop(l,from,q,bend,t,.16f+.03f*j,c,p.Working);
        }
        l.Part(0);
        Gloss(l,q,.29f*Window(p.Phase,.31f,.81f),1.19f,c,p.Working);
    }

    /// <summary>养毒把墨胆炼成护臂的青绿毒纹。</summary>
    internal static void BitterElixir(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge<0){SlungVenom(l,p,c);return;}
        var q=p.At+p.Section+Vector2.up*.83f;
        float t=Window(p.Phase,.17f,.79f);
        var belly=q+Vector2.up*.29f;
        Bladder(l,belly,.56f*(1-.81f*t),1-t,t,c,p.Working);
        for(int j=-1;j<=1;j+=2)
        {
            var fist=q+new Vector2(.79f*j,.22f)*t;
            Vein(l,q,fist,new Vector2(j*.29f,-.36f)*t,.17f,p.Time,c,p.Working);
            l.Spot(fist,.116f,c.Fleck,p.Working*t);
        }
    }

    /// <summary>腐骨烟沿地散开。从毒囊裂开的底部泻出，首拍与后续侵蚀的高度不同。</summary>
    internal static void CausticShroud(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        float rise=p.Stroke.x>1?.57f:.17f;
        Bladder(l,p.At+Vector2.up*.81f,.64f,1-p.Phase*.71f,p.Phase,c,a);
        if(p.ActionAge<0)return;
        for(int j=0;j<7;j++)
        {
            var d=Ray(j*.898f);
            var foot=p.At+d*(r*(.41f+.43f*p.Phase));
            l.Part(foot.y-p.Ground);
            var q=foot+Vector2.up*(rise+.13f*Sin(j+4*p.Time));
            Vapour(l,q,.39f+.21f*rise,.29f,p.Time+j,c,a*.57f);
            l.Spot(foot,.17f,c.Fleck,a*.63f,true,.47f);
        }
    }

    /// <summary>毒沼只有仍冒毒的格子生出带茎的泡沫。</summary>
    internal static void BogEyes(InkLines l,in InkPose p,in Pigment c)
    {
        float t=Repeat(p.Time*.87f+p.Seed%19*.171f,1);
        float life=Sin(PI*t)*p.Working;
        var q=p.At+Vector2.up*(.17f+.37f*t);
        if(p.ActionAge>=0)
        {
            Spine(l,p.At,q,p.X*.17f,.099f,c,life);
            Gloss(l,q,.14f+.11f*t,1.13f,c,life);
        }
        l.Spot(p.At,.21f,c.Fleck,p.Working*.63f,true,.53f);
    }

    /// <summary>养瘴在环内悬下几挂卵荚，毒雾沿落圈逐拍向内收，不假造生物。</summary>
    internal static void HangingPods(InkLines l,in InkPose p,in Pigment c)
    {
        int n=Clamp(2+(int)p.Stroke.x,2,7);
        for(int i=0;i<n;i++)
        {
            float t=i*2.41f+p.Time*.61f;
            var d=Ray(t);
            var toe=p.At+d*(p.Scale*.74f);
            var q=toe+Vector2.up*(.97f+.27f*Sin(t*2))+.16f*d;
            l.Part(toe.y-p.Ground);
            Spine(l,toe,q,Vector2.Perpendicular(d)*.43f,.128f,c,p.Working);
            Bladder(l,q,.55f,p.Phase,.39f,c,p.Working);
            if(p.ActionAge>=0)
                Vapour(l,toe,.61f,.29f,t,c,p.Working*.49f,true);
        }
    }

    /// <summary>入毒回执沿受害者四肢涨出两滴绿瘴。</summary>
    internal static void BitterStain(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int i=-1;i<=1;i+=2)
        {
            var q=p.At+new Vector2(.47f*i,.41f+.76f*t);
            Gloss(l,q,.11f+.13f*Sin(PI*t),1.17f,c,1-t*t);
            l.Line(q,q+Vector2.down*.21f,.081f,c.Fleck,1-t);
        }
    }

    /// <summary>万毒瘴海从蛾翅眼斑长为一座浮在雾中的毒窠，发出一枚就翻开一瓣。</summary>
    internal static void PestilentCourt(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var q=p.At+Vector2.up*(1.47f+.41f*r);
        var ranks=new RankLine(p,2*p.Seed-1);
        int n=ranks.Slots+1;
        for(int i=0;i<n;i++)
        {
            if(i<ranks.Slots&&!ranks.Present(i))continue;
            var d=Oval(PI*i*2/n+.31f*Sin(p.Time),.84f);
            float open=i<ranks.Slots&&!ranks.Waiting(i)?1:.39f;
            var tip=q+d*r*(.43f+.57f*open+.23f*p.Seed);
            Leaf(l,q,tip,.54f*r,p.Time*3+i,c,a,true);
            Pupil(l,Vector2.Lerp(q,tip,.77f),d.normalized,.24f*r,open,Sin(p.Time+i),c,a,true);
        }
        if(p.Seed>=3)Vapour(l,q,r*1.63f,.73f,p.Time,c,a*.57f,true);
        Gloss(l,q,.39f*r,.78f,c,a,true);
    }
}
