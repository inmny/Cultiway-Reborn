using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>影与蝶。真实召唤物、旧足点和本人侧步的影子分别由各自的来源提供。</summary>
internal static partial class Brushwork
{
    /// <summary>铰接双翼。前翅先展，后翅拖拍，翅脉和眼斑随翅面一同转动。</summary>
    private static void Moth(InkLines l,Vector2 at,Vector2 x,float r,float clock,in Pigment c,float a,bool rear=false,bool cold=false)
    {
        var y=Vector2.Perpendicular(x);
        for(int side=-1;side<=1;side+=2)
        {
            var n=y*side;
            float beat=Sin(clock+.22f*side);
            float fan=.25f+.73f*Abs(beat);
            var high=Vector2.up*(r*(.23f+.39f*Cos(clock)));
            var point=at+high+(x*(.62f+.14f*beat)+n*(1.12f*fan))*r;
            var tail=at-high*.26f+(n*(.39f+.52f*Abs(Sin(clock-.82f)))-x*.63f)*r;
            var bay=at+n*(r*fan*.61f);
            l.Face(at,bay,tail,c.Base,a,rear);
            l.Face(at,bay,point,c.Mid,a,rear);
            l.Face(at,at+x*(r*.29f),point,c.Lit,a,rear);
            l.Line(point,bay,.129f*r,c.Edge,a,rear);
            l.Line(tail,bay,.117f*r,c.Edge,a,rear);
            if(l.Detail>.39f)
            {
                l.Line(at,point,.053f,c.Core,a,rear);
                Gloss(l,Vector2.Lerp(point,bay,.51f),.126f*r,.83f,cold?Pigment.Glass:Pigment.Bronze,a,rear);
                l.Line(tail,tail-x*r*.39f,.062f,c.Fleck,a,rear);
            }
        }
        l.Line(at-x*r*.57f,at+x*r*.51f,r*.16f,c.Edge,a,rear);
        l.Spot(at+x*r*.33f,r*.116f,c.Core,a,rear);
    }

    /// <summary>影衣沿脚底向上揭开，肩、双袖和发结由同一条脊线带动。</summary>
    private static void Robe(InkLines l,Vector2 toe,Vector2 x,float height,float sway,float arm,in Pigment c,float a,bool rear=false)
    {
        var h=Vector2.up*height;
        var n=Vector2.right*height;
        var shoulder=toe+h*.63f+n*(sway*.13f);
        var waist=toe+h*.39f+n*(sway*.08f);
        var scarf=shoulder-x*(.71f*height)+h*.17f;
        Spine(l,shoulder,scarf,Vector2.up*(.26f*height*sway),.086f*height,c,a*.73f,rear);
        l.Face(toe-n*.31f,toe+n*.31f,shoulder,c.Base,a,rear);
        l.Face(toe-n*.14f,shoulder,waist+n*.24f,c.Mid,a,rear);
        l.Line(waist-n*.17f,waist+n*.17f,.084f*height,c.Lit,a,rear);
        for(int j=-1;j<=1;j+=2)
        {
            var end=shoulder+n*(j*.32f)+h*(j>0?arm*.31f:-.24f);
            l.Face(shoulder,end,end-h*.32f,j>0?c.Mid:c.Base,a,rear);
            l.Line(shoulder,end,.104f*height,c.Lit,a,rear);
        }
        l.Spot(shoulder+h*.17f,.154f*height,c.Edge,a,rear,1.14f);
        l.Spot(shoulder+h*.339f-n*.07f,.097f*height,c.Mid,a,rear);
        l.Line(shoulder+h*.11f,shoulder+h*.11f+x*.172f*height,.077f*height,c.Fleck,a,rear);
    }

    /// <summary>庄生蝶起飞先并翅，离身才有金色的眼斑。</summary>
    internal static void DreamMoth(InkLines l,in InkPose p,in Pigment c)
    {
        var x=Turn(p.X,.16f*Sin(p.Time*9));
        var t=p.ActionAge<0?p.Phase*.51f:p.Time*16+.51f;
        Trail(l,p,p.Scale*2.1f,.092f,c,p.Working*.61f,.25f);
        Shade(l,new(p.At.x,p.Ground),p.Scale*.82f,p.Working,p.At.y-p.Ground);
        Moth(l,p.At,x,p.Scale*1.44f,t+p.Seed*.69f,c,p.Working,p.Behind);
    }

    /// <summary>实影从地上站起。移交给真实召唤物时只留地上的衣褶。</summary>
    internal static void LiftShadow(InkLines l,in InkPose p,in Pigment c)
    {
        float rise=p.ActionAge<0?Window(p.Phase,.13f,1):1f;
        var toe=p.At-p.X*(.61f*(1-rise));
        l.Spot(toe,.84f-.29f*rise,c.Edge,.48f*p.Working,true,.33f+.12f*rise);
        if(p.ActionAge<0)
            Robe(l,toe,p.X,.26f+rise*1.22f,.47f*Sin(p.Time*7),rise*.62f,c,p.Working);
        else
            for(int j=-1;j<=1;j+=2)
                Spine(l,toe,toe+p.X*(j*.86f)+Vector2.up*p.Phase,p.Y*(j*.22f),.095f,c,(1-p.Phase)*.66f,true);
    }

    /// <summary>烟岚从中央分出两条相反的岔路。雾不跟随已经走出去的人。</summary>
    internal static void ForkingMist(InkLines l,in InkPose p,in Pigment c)
    {
        var n=p.Y.normalized;
        for(int i=-1;i<=1;i+=2)
        {
            Vector2 prior=p.At-p.X*p.Scale;
            for(int j=1;j<=10;j++)
            {
                float u=j*.1f;
                var at=p.At+p.X*(p.Scale*(1.71f*u-1))+n*(i*p.Scale*.63f*Window(u,.27f,1));
                var drift=Vector2.up*(.24f+.13f*Sin(j-i*2+p.Time*5));
                l.Part(at.y-p.Ground);
                l.Line(prior,at,.176f,c.Lit,p.Working*.67f,true);
                l.Spot(at+drift,.34f+.17f*Sin(u*PI),c.Mid,p.Working*.28f,false,.72f);
                if(j%3==1)l.Spot(at+drift*1.74f,.31f,c.Core,p.Working*.28f);
                prior=at;
            }
        }
    }

    /// <summary>一朵花与一只蝶相换位置，每个阵位单独错拍。</summary>
    internal static void PetalTurn(InkLines l,in InkPose p,in Pigment c)
    {
        float spin=p.Time*12+p.Seed*2.07f;
        Moth(l,p.At,Turn(p.X,Sin(spin)*.46f),p.Scale*1.34f,spin,c,p.Working,p.Behind);
        for(int i=0;i<3;i++)
        {
            var d=Ray(spin-i*2.094f);
            var point=p.At-p.X*(.34f+i*.21f)+d*.36f;
            Facet(l,point,point+d*.28f,Vector2.Perpendicular(d)*.108f,Pigment.Flame,p.Working,p.Behind);
        }
    }

    /// <summary>藏影只卷起衣角，显隐仍由真实状态掌管。</summary>
    internal static void CloakHem(InkLines l,in InkPose p,in Pigment c)
    {
        Arc(l,p.At+Vector2.up*(p.Phase*.97f),Vector2.right*.53f,Vector2.up*.21f,p.Time*8,5.28f,.11f,c,p.Working,false,true,.42f);
    }

    /// <summary>烟珠内外两层，壳面滚动，烟芯滞后。</summary>
    internal static void GroundPearl(InkLines l,in InkPose p,in Pigment c)
    {
        Trail(l,p,1.54f,.26f,c,p.Working*.58f,.17f);
        Shade(l,new(p.At.x,p.Ground),.43f,p.Working);
        Gloss(l,p.At,.29f*p.Scale,.93f,c,p.Working);
        Arc(l,p.At,Vector2.right*.41f,Vector2.up*.26f,p.Time*14,3.94f,.083f,Pigment.Steel,p.Working,false,true,.21f);
    }

    /// <summary>雾在落点两侧收拢。迷失的重影只由命中触发。</summary>
    internal static void TwinVeils(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int j=-1;j<=1;j+=2)
        {
            var at=p.At+Vector2.right*(j*(.38f+.64f*(1-t)));
            var tip=at+Vector2.up*1.21f-Vector2.right*(j*.51f);
            Strand(l,at,tip,Vector2.right*(j*.37f),.13f,p.Time*6,.23f,c.Mid,p.Working*.63f);
        }
    }

    /// <summary>侧步的肩影只取已走过的脚印。</summary>
    internal static void WalkBehind(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Path==null)
        {
            Strand(l,p.At-p.Y*.61f,p.At+p.Y*.61f,-p.X*.32f,.08f,p.Time*5,.141f,c.Mid,p.Working,true);
            return;
        }
        for(int i=1;i<=3;i++)
        {
            var foot=p.Path.Behind(i*.71f,out float rest);
            if(rest>.01f)break;
            l.Part(foot.y-p.Ground);
            var root=InkPose.Project(foot);
            Robe(l,root,p.X,1.31f,i*.2f,-.51f,c,p.Working*(.64f-.146f*i));
        }
    }

    /// <summary>两道影都悬在旧足印上，末拍反手。中间一直留空。</summary>
    internal static void LateShadow(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase;
        var toe=p.At;
        for(int j=-1;j<=1;j+=2)
        {
            float q=Clamp01(t-(j==1?.22f:0));
            var foot=toe+Vector2.right*(j*.28f);
            l.Part(foot.y-p.Ground);
            Robe(l,foot,p.X,1.54f,j*Sin(q*PI),Sin(q*PI)*1.34f-.51f,c,a*(j==1?.28f:.47f));
        }
        Arc(l,toe,Vector2.right*p.Scale,Vector2.up*p.Scale,t+PI*p.Extrusion.x,4.1f,.074f,c,.62f*a,true,true);
    }

    /// <summary>双幅纱帘悬在两端，先拢上缘再荡起下摆。</summary>
    internal static void MuteCurtain(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Phase;
        for(int j=-1;j<=1;j+=2)
        {
            Vector2 last=default;
            for(int i=0;i<=7;i++)
            {
                float u=i/7f;
                var root=p.At+new Vector2(j*r*(1-u*.91f),r*.37f*Sin(PI*u));
                var foot=root+new Vector2(.15f*Sin(4*t+i),.16f*Cos(7*t-i));
                var top=root+Vector2.up*(1.93f-.55f*u);
                l.Part(root.y-p.Ground);
                if(i>0)Plane(l,last,foot,Vector2.up*1.38f,i%2==0?c.Lit:c.Base,.22f*a);
                l.Line(foot,top,.059f,c.Lit,a*.78f);
                l.Line(foot,foot-Vector2.up*.3f,.085f,Pigment.Bronze.Lit,a);
                last=foot;
            }
        }
    }

    /// <summary>冰翼扎成两扇窄锋，飞霜在后缘折光。</summary>
    internal static void FrostMoth(InkLines l,in InkPose p,in Pigment c)
    {
        var n=p.Y.normalized;float r=p.Scale;
        for(int j=-1;j<=1;j+=2)
        {
            var wing=p.At+n*(j*r*1.51f)-p.X*r*.61f;
            Facet(l,wing,p.At+p.X*(r*.72f),p.X*r*.36f,c,p.Working,p.Behind);
            for(int i=0;i<3;i++)
            {
                var shard=Vector2.Lerp(wing,p.At,i*.31f)-p.X*(.63f+.21f*Sin(p.Time*19+i));
                Spine(l,shard,shard+n*(.31f*j),p.X*.061f,.095f,c,p.Working,p.Behind);
            }
        }
    }

    /// <summary>绕肩翻越的蝶先转身，身后只落花粉。</summary>
    internal static void MothStep(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        var axis=Turn(p.X,p.ActionAge<0?(1-t)*-1.53f:Sin(PI*t)*.83f);
        var at=p.At+Vector2.up*.81f+axis*.58f;
        Moth(l,at,axis,.49f,p.Time*23,c,p.Working);
        Trail(l,p,3.1f,.106f,c,p.Working,.26f);
    }
}
