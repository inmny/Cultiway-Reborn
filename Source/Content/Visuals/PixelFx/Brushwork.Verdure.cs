using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>山泽草木沿活株抽枝。出手只读取真实的播种处、接穗来源和长好的麦苗。</summary>
internal static partial class Brushwork
{
    /// <summary>叶脉沿主轴分叉，弯曲的一侧保持暗面，翻叶时露出薄而亮的叶缘。</summary>
    private static void Leaf(InkLines l,Vector2 baseAt,Vector2 tip,float width,float roll,in Pigment c,float a,bool rear=false)
    {
        var d=tip-baseAt;
        var n=Vector2.Perpendicular(d.normalized)*width;
        var mid=baseAt+d*.43f;
        var far=mid+n*(.24f+.74f*Cos(roll));
        var near=mid-n*(.67f+.21f*Sin(roll));
        var bend=mid+Vector2.up*(.17f*width);
        l.Face(baseAt,far,bend,c.Lit,a,rear);l.Face(bend,far,tip,c.Mid,a,rear);
        l.Face(baseAt,near,bend,c.Base,a,rear);l.Face(near,bend,tip,c.Mid,a,rear);
        l.Line(baseAt,bend,.071f,c.Lit,a,rear);
        l.Line(bend,tip,.065f,c.Fleck,a,rear);
        if(l.Detail>.43f)
        {
            l.Line(bend,Vector2.Lerp(far,tip,.39f),.053f,c.Core,a*.79f,rear);
            l.Line(bend,Vector2.Lerp(near,tip,.26f),.059f,c.Lit,a*.73f,rear);
        }
    }

    /// <summary>五瓣花从花托展开，各瓣的厚度和卷边略有不同。</summary>
    private static void Blossom(InkLines l,Vector2 bud,float r,float open,float t,float a,bool rear=false)
    {
        for(int j=0;j<5;j++)
        {
            var x=Oval(j*1.257f+.31f,.73f);
            var end=bud+x*r*(.19f+.84f*open)+Vector2.up*(r*(.48f-.28f*open));
            var rise=Vector2.Perpendicular(x)*r*(.29f+.12f*open);
            var petal=Vector2.Lerp(bud,end,.61f);
            l.Face(bud,petal+rise,end,"#f19590",a,rear);
            l.Face(bud,petal-rise,end,"#c45672",a,rear);
            l.Line(petal+rise,end,.077f,"#ffe4c8",a,rear);
        }
        Gloss(l,bud+Vector2.up*r*.18f,r*.23f,.76f,Pigment.Bronze,a,rear);
        if(open>.78f)l.Spot(bud+Vector2.up*r*(.43f+.21f*Sin(t*7)),.079f,"#fff5d1",a,rear);
    }

    /// <summary>根须拖地而行。近地茸根沿来路岔出，嫩芽朝上。</summary>
    internal static void WalkingRoot(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time;
        Trail(l,p,3.52f*r,.21f*r,Pigment.Rock,a,.19f);
        var toe=new Vector2(p.At.x,p.Ground);
        for(int j=-1;j<=1;j++)
        {
            var foot=toe+Turn(-p.X,j*.61f)*r*(1.07f+.26f*Cos(14*t+j));
            Spine(l,p.At,foot,p.Y*(.19f*Sin(8*t+j)),.18f*r,Pigment.Rock,a,p.Behind);
            if(j!=0)Leaf(l,p.At,p.At+new Vector2(.72f*j,.73f+.18f*Sin(7*t+j))*r,.37f*r,1.19f*Sin(t*6),c,a,p.Behind);
        }
        Gloss(l,p.At,.29f*r,.87f,c,a,p.Behind);
    }

    /// <summary>催芽先拆开种皮，麦苗真正增长时才在田间另发嫩叶。</summary>
    internal static void OpenSprout(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,r=p.Scale,a=p.Working;
        var end=p.At+Vector2.up*r*(.31f+.77f*t);
        Spine(l,p.At,end,Vector2.right*.12f,.093f,c,a);
        for(int j=-1;j<=1;j+=2)
        {
            var d=new Vector2(j*.67f,.31f)*r*t;
            Gloss(l,p.At+d*.42f,.17f*r,.67f,Pigment.Rock,a);
            Leaf(l,end,end+d,.27f*r,t,c,a);
        }
    }

    /// <summary>荆棘从根到梢沿脚点抬高，第二匝在第一匝之后收紧。</summary>
    internal static void BriarHook(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        if(p.Section.sqrMagnitude<.001f){Twig(l,p.At,p.At+Vector2.up*.83f,.094f,t,p.Time,c,a);return;}
        var at=p.At+p.Section;
        Spine(l,p.At,at,p.Y*.47f,.13f,Pigment.Rock,a,true,.53f);
        l.Part(p.Section.y);
        int n=Clamp(CeilToInt(t*32),3,23);
        var last=at+Vector2.right*.59f;
        for(int i=1;i<=n;i++)
        {
            var d=Oval(i*.557f);
            var q=at+Vector2.up*.054f*i+d*(.97f-.39f*t);
            l.Part(p.Section.y+d.y);
            l.Line(last,q,.19f,c.Edge,a);l.Line(last,q,.119f,c.Mid,a);
            if(i%3==0)Facet(l,q,q+d*.43f,Vector2.up*.137f,c,a);
            last=q;
        }
    }

    /// <summary>木遁从下一节竹根钻出，竹叶仅落在已经走过的地方。</summary>
    internal static void BambooSlip(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path==null){Twig(l,p.At,p.At+Vector2.up*1.21f,.097f,p.Phase,p.Time,c,p.Working);return;}
        for(int i=0;i<5;i++)
        {
            var at=p.Path.Behind(i*.93f,out float rest);
            if(rest>0)break;
            float f=1-i*.14f;
            var axis=Turn(p.X,i%2==0?.69f:-.71f);
            l.Part(at.y-p.Ground);
            Leaf(l,at,(Vector2)at-axis*(.91f*f),.31f*f,p.Time*4+i,c,p.Working*f,true);
            if(i%2==0)Spine(l,at,(Vector2)at+Vector2.up*f,p.Y*.139f,.103f,c,p.Working*f);
        }
    }

    /// <summary>真种材入土，从播种位置压下泥粒，不补种第二株。</summary>
    internal static void PlantSeed(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=p.At+Vector2.up*.79f;
        if(t<=0){Gloss(l,q,.24f,.69f,Pigment.Rock,a);return;}
        var at=p.At+p.Section;
        Drop(l,q,at,Vector2.up*.67f,Window(t,.01f,.48f),.21f,Pigment.Rock,a);
        l.Part(p.Section.y);
        for(int j=-2;j<=2;j++)
        {
            var d=Oval(j*1.26f)*(.61f-.33f*t);
            l.Spot(at+d,.21f,Pigment.Rock.Mid,a*t,true,.61f);
        }
    }

    /// <summary>把接穗从母株传给砧木。包扎落在砧木，不从施术人的手里抽出虚构的第二根枝条。</summary>
    internal static void JoinBranch(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        if(t==0){Knot(l,p.At+Vector2.up,.31f,.71f,c,a);return;}
        var root=p.At+p.Section*Window(t,.01f,.59f)+Vector2.up*(.71f+Sin(t*PI));
        l.Part(root.y-p.Ground-.71f);
        var top=root+Turn(Vector2.up,-.69f+.37f*t)*.84f;
        Twig(l,root,top,.097f,1,p.Time,c,a);
        if(t>.51f)Knot(l,root,.29f,t,Pigment.Rock,a);
    }

    /// <summary>花瘴由花蕊抖落花粉，散瓣与后面淡黄的粉尘错速。</summary>
    internal static void MistFlower(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        Trail(l,p,2.59f*r,.39f*r,c,a*.61f,.26f);
        Blossom(l,p.At,.91f*r,p.ActionAge<0?p.Phase:1,t,a,p.Behind);
        for(int j=0;j<9;j++)
        {
            float u=Repeat(j*.31f+t,1);
            var q=p.At-p.X*r*(.47f+u*1.67f)+p.Y*(u*Sin(7*j+5*t));
            l.Spot(q,j%3==1?.13f:.084f,j%2==0?"#efd163":"#ed9581",a*(1-u),p.Behind);
        }
    }

    /// <summary>山树从盘根到分杈依次抬起，枝端有迎风和背风两层冠叶。</summary>
    private static void Canopy(InkLines l,Vector2 toe,float r,float rise,float t,in Pigment c,float a,bool flower=false)
    {
        var high=toe+new Vector2(.071f*Sin(t*3),1.87f*rise)*r;
        Shade(l,toe,r*1.19f,a);
        Spine(l,toe,high,Vector2.left*.17f*r,.24f*r,Pigment.Rock,a,false,.37f);
        for(int j=0;j<5;j++)
        {
            var d=Oval(j*2.4f,.76f);
            var root=Vector2.Lerp(toe,high,.41f+j*.13f);
            var end=high+d*(.97f*r*rise)+Vector2.up*.14f*Sin(4*t+j);
            var v=Oval(j*2.4f+.77f);
            l.Part(toe.y-l.Ground+d.y*r*.69f);
            Spine(l,root,end,v*.19f*r,.12f*r,Pigment.Rock,a);
            Gloss(l,end,r*.67f*rise,.83f,c,a);
            for(int i=0;i<3;i++)
            {
                var off=Oval(2.11f*i+j)*.39f*r*rise;
                l.Spot(end+off,.29f*r*rise,i==1?c.Lit:c.Mid,a,false,.79f);
            }
            if(flower&&j%2==0)Blossom(l,end+v*.37f*r,r*.24f,rise,t,a);
        }
    }

    /// <summary>沿贴地的根脉爬行。前节钻入土中，侧须稍迟从弯处抽出，遇到河岸和岩壁就地收尖。</summary>
    private static void RootRun(InkLines l,in InkPose p,float angle,float length,float life,float width,
        int hand,in Pigment bark)
    {
        if(life<=.009f || length<.08f)return;
        var last=p.At;
        float a=p.Working;
        int n=l.Detail>.34f?8:5;
        for(int i=1;i<=n;i++)
        {
            float u=Min(life,i/(float)n);
            float yaw=angle+hand*(.27f*Sin(6.37f*u)+.16f*u);
            var d=Ray(yaw);
            float span=FloorSpan(p.Path,yaw,length);
            var tip=p.At+d*Min(length*u,span*.94f);
            float w=width*Clamp01(1.21f-u/life);
            var lift=Vector2.up*(w*.37f);
            l.Line(last-lift,tip-lift,w*1.53f,bark.Edge,a*.89f,true);
            l.Line(last,tip,w*1.31f,bark.Base,a,true);
            l.Line(last+lift,tip+lift,w*.86f,bark.Mid,a,true);
            if(i%3!=0)l.Line(last+lift,Vector2.Lerp(last,tip,.73f)+lift,.07f,bark.Lit,a*.92f,true);
            if(i%3==0&&l.Detail>.31f&&u<life-.059f)
            {
                float fork=yaw+hand*(i%2==0?.25f:-.32f);
                var bud=p.At+Ray(fork)*Min(FloorSpan(p.Path,fork,length)*.91f,length*(u+.14f));
                var mid=Vector2.Lerp(tip,bud,.46f)+d*(.05f*length);
                l.Line(tip,mid,w*.76f,bark.Base,a,true);
                l.Line(mid,bud,.09f,bark.Mid,a,true);
                l.Spot(mid,w*.61f,bark.Lit,a,true,.56f);
            }
            if(u>=life||length*u>=span*.94f)break;
            last=tip;
        }
    }

    /// <summary>唤树先入土，再抽冠。只有原株得到滋养时才在原处亮新叶。</summary>
    internal static void StirTree(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        float age=p.ActionAge<0?p.Phase*.17f:.17f+Max(0,p.Extrusion.x-1+p.Phase);
        float t=Window(age,.07f,1.61f);
        for(int i=0;i<7;i++)
        {
            float angle=i*2.39996f+.127f*p.Seed;
            float grow=Window(age,.091f*i,.87f+.093f*i);
            float span=r*(.79f+.19f*Cos(i*2.18f));
            float girth=Clamp(.089f*span,.106f,.337f);
            RootRun(l,p,angle,span,grow,girth,i%2==0?1:-1,Pigment.Rock);
        }
        if(t>.01f)Canopy(l,p.At,r*.48f,t,p.Time,c,a,true);
    }

    /// <summary>建木的主干从一茎抽叶到两木交连，空中须根落在脚后。</summary>
    internal static void WorldTree(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var leaf=new Pigment("#173536","#2a5c3e","#578953","#aecb63","#fff29b","#fec464");
        var q=p.At+Vector2.up*.84f*r;
        l.Part(r);
        if(p.Seed==1){Twig(l,q,q+Vector2.up*1.3f*r,.16f*r,a,p.Time,leaf,a);return;}
        for(int j=-1;j<=1;j+=2)
        {
            var toe=q+Vector2.right*r*j;
            Canopy(l,toe,r*(p.Seed==4?.99f:.74f),a,p.Time+j,leaf,a,p.Seed>=3);
            if(p.Seed==4)Strand(l,toe+Vector2.up*1.41f*r,toe+Vector2.right*j*.71f,Vector2.left*.29f,.07f,p.Time,.111f,c.Fleck,a);
        }
        if(p.Seed==4)Canopy(l,q,r*1.33f,a,p.Time,leaf,a,true);
    }

    internal static void PollenSpots(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=0;j<5;j++)
        {
            var q=p.At+Ray(j*2.4f)*p.Phase*.71f+Vector2.up*.73f;
            l.Spot(q,.13f,"#f3bc4e",1-p.Phase);
        }
    }

    internal static void RootSnare(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=-1;j<=1;j+=2)
            Spine(l,p.At+Vector2.right*j*.43f,p.At+Vector2.up*p.Phase,Vector2.right*.23f*j,.083f,c,1-p.Phase);
    }

    internal static void GraftBud(InkLines l,in InkPose p,in Pigment c)
    {
        Blossom(l,p.At+Vector2.up*1.69f,.47f,p.Phase,p.Time,1-p.Phase);
    }
}
