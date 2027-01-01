using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>折痕在纸面相交，纸翅、士卒和楼阁都用山折与谷折组装。</summary>
internal static partial class Brushwork
{
    /// <summary>薄片从谷折转为山折，亮线始终在凸棱上。折叠时边长不随投影一起放大。</summary>
    private static void Fold(InkLines l,Vector2 root,Vector2 peak,Vector2 wide,float tilt,
        in Pigment c,float a,bool rear=false)
    {
        var rib=Vector2.Lerp(root,peak,.53f);
        var middle=rib+Vector2.up*wide.magnitude*.36f*Sin(tilt);
        var far=rib+wide*Cos(tilt);
        var near=rib-wide*(.78f+.22f*Cos(tilt));
        l.Face(root,far,middle,tilt>0?c.Lit:c.Base,a,rear);
        l.Face(far,peak,middle,c.Mid,a,rear);
        l.Face(root,near,middle,c.Base,a,rear);
        l.Face(near,peak,middle,c.Lit,a,rear);
        l.Line(root,near,.061f,c.Edge,a,rear);l.Line(near,peak,.068f,c.Base,a,rear);
        l.Line(root,middle,.078f,c.Core,a,rear);l.Line(middle,peak,.074f,c.Core,a,rear);
    }

    /// <summary>折鹤的颈留在行进轴，翅膀先沿肩折翻起，翼尖晚半拍。</summary>
    private static void PaperBird(InkLines l,Vector2 at,Vector2 x,float r,float t,in Pigment c,float a,bool behind=false)
    {
        var y=Vector2.Perpendicular(x);
        for(int j=-1;j<=1;j+=2)
        {
            float flap=Sin(11*t+.17f*j);
            Vector2 span=y*r*(j*(.93f+.31f*Cos(11*t)));
            var elbow=at+span*.68f+Vector2.up*.61f*r*flap;
            var tip=at+span*1.39f-x*.53f*r+Vector2.up*(.81f*r*Sin(11*t-.59f));
            l.Part(span.y*.71f);
            Fold(l,at-x*.27f*r,elbow,x*.49f*r,flap,c,a,behind);
            l.Face(elbow+x*.27f*r,elbow-x*.36f*r,tip,j>0?c.Core:c.Mid,a,behind);
            l.Line(elbow,tip,.079f,c.Lit,a,behind);
        }
        l.Part(0);
        Fold(l,at-x*.97f*r,at+x*.47f*r,y*.31f*r,1.18f,c,a,behind);
        var brow=at+x*.63f*r+Vector2.up*(.61f*r);
        Facet(l,at+x*r*.21f,brow,y*.127f*r,c,a,behind);
        Gloss(l,brow,.157f*r,.84f,Pigment.Flame,a,behind);
        l.Line(brow,brow+x*.32f*r-Vector2.up*.157f*r,.091f,c.Edge,a,behind);
    }

    /// <summary>薄刃转刃先露白脊，再翻出折进的半片纸腹。</summary>
    internal static void PaperRazor(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        float tilt=Sin(16*p.Time)*1.28f;
        Trail(l,p,1.34f*r,.087f,c,a);
        Fold(l,p.At-p.X*r,p.At+p.X*r*1.23f,p.Y*.59f,tilt,c,a,p.Behind);
        var corner=p.At-p.Y*.53f;
        l.Line(corner,p.At+p.X*1.19f*r,.077f,c.Core,a,p.Behind);
        if(Abs(tilt)>1)Glint(l,corner,.41f*r,tilt,c,a,p.Behind);
    }

    /// <summary>竹帘抬高沥水，纤维由散丝连成一整面。</summary>
    internal static void Mould(InkLines l,in InkPose p,in Pigment c)
    {
        float f=p.ActionAge<0?0:Window(p.Phase,.07f,.79f),a=p.Working;
        var at=p.At+new Vector2(-.83f,.31f+f);
        var x=new Vector2(.93f,-.16f);var z=new Vector2(.24f,.51f+.23f*f);
        Shade(l,p.At-Vector2.right*.83f,1.17f,a,f);
        Slab(l,at,x,z,Vector2.up*.13f,Pigment.Rock,a);
        at+=Vector2.up*.14f;
        for(int j=-4;j<=4;j++)
        {
            var q=at+x*(j*.2f);
            l.Line(q-z,q+z,.092f,"#eac786",a);
            if(j%2==0)l.Spot(q-z-Vector2.up*(Repeat(p.Time*2.1f+j*.17f,1)*f),.083f,
                "#a6edef",a*(1-f*.73f));
        }
        Plane(l,at-x*.88f-z*.91f,at+x*.88f-z*.91f,z*(1.83f*f),c.Core,a*.89f);
    }

    /// <summary>纸胚从四角收折至中心，折痕转暗之后保留一条斜向的亮谷。</summary>
    internal static void Creases(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var centre=p.At+new Vector2(-.86f,.89f);
        for(int i=0;i<4;i++)
        {
            var d=Oval(i*PI*.5f+.51f,.71f);
            float fold=Window(t,i*.11f,.52f+i*.11f)*2.12f;
            var q=centre+d*(.61f+.54f*Cos(fold))+Vector2.up*.44f*Sin(fold);
            Fold(l,centre,q,Vector2.Perpendicular(d)*.67f,fold,c,a);
        }
    }

    /// <summary>剪出人的负形。实身落地，外缘纸样向两侧散去。</summary>
    internal static void Silhouette(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        for(int j=-1;j<=1;j+=2)
        {
            var edge=p.At+Vector2.right*(j*(.14f+1.19f*t*t));
            var rim=edge+new Vector2(j*.81f,1);
            var eye=edge+Vector2.up*1.51f;
            l.Face(edge,rim,edge+new Vector2(j*.93f,0),c.Mid,a);
            l.Face(edge+Vector2.up*1.91f,eye+Vector2.right*.24f*j,rim,c.Core,a);
            l.Line(edge+Vector2.up*.66f,edge+new Vector2(.52f*j,1.06f),.123f,c.Lit,a);
            Arc(l,eye,Vector2.right*(.27f*j),Vector2.up*.34f,-1.44f,2.88f,.11f,c,a);
        }
    }

    /// <summary>纸鹤出袖后扫过实际航迹，两翼弯折和回望不改变探查判定。</summary>
    internal static void Crane(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale;
        Trail(l,p,r*2.2f,r*.12f,c,p.Working,.59f);
        Shade(l,new(p.At.x,p.Ground),r,p.Working,Max(0,p.At.y-p.Ground));
        PaperBird(l,p.At,p.X,r*1.38f,p.Time,c,p.Working,p.Behind);
    }

    /// <summary>纸人关节错拍摆动，头、腰、腿逐折相接，一件纸胚一具。</summary>
    internal static void PaperSoldier(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Time,a=p.Working,r=p.Scale;
        var up=Vector2.up*r;var x=Vector2.right*r;
        var head=p.At+up*.66f;
        var waist=p.At-up*.28f;
        var walk=Sin(t*15);
        Shade(l,new(p.At.x,p.Ground),r,a,.63f);
        Fold(l,waist,head,x*.53f,t,c,a,p.Behind);
        for(int j=-1;j<=1;j+=2)
        {
            var heel=waist+x*.27f*j-up*.68f+p.X*(j*walk*.32f*r);
            var arm=p.At+x*(.91f*j)-p.X*(j*walk*.32f*r)+up*.36f;
            Fold(l,waist,heel,x*.17f,walk,c,a,p.Behind);
            Fold(l,p.At+up*.19f,arm,up*.22f,-walk,c,a,p.Behind);
        }
        Fold(l,head-up*.29f,head+up*.46f,x*.37f,.88f,c,a,p.Behind);
        l.Line(head-x*.24f,head+x*.16f,.084f,"#9a3830",a,p.Behind);
    }

    /// <summary>纸卷从腕间抽出，双轴封口。未真正接上线时不画空中拘禁。</summary>
    internal static void RollUp(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var at=p.At+Vector2.up*.71f;
        var end=at+p.Section;
        if(p.Section.sqrMagnitude>.01f)
        {
            var shift=p.Y*(.78f-.66f*Window(t,.17f,.71f));
            for(int j=-1;j<=1;j+=2)
            {
                var y=shift*j;
                Strand(l,at+y*.31f,end+y,y*.41f,.049f,p.Time,.21f,c.Lit,a);
                l.Line(end+y-Vector2.up*.53f,end+y+Vector2.up*.71f,.197f,c.Edge,a);
            }
            Scroll(l,end-Vector2.up*.46f,shift,Vector2.up*1.08f,.09f,.092f,a);
        }
        Scroll(l,at,new(.48f,.18f),Vector2.up*.64f,.113f,.09f,a);
    }

    /// <summary>折城的每个雉堞各有实体挡面，撤掉一段就能看见缺口。</summary>
    internal static void WalledPaper(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        for(int j=0;j<b.Total;j++)
        {
            if(!b.Live(j))continue;
            var toe=b.Foot(j);var x=b.Bar(j);
            l.Part(toe.y-p.Ground);
            b.Edge(l,j,c.Lit);
            for(int i=-1;i<=1;i++)
            {
                var foot=toe+x*(i*.63f);
                var h=Vector2.up*(1.47f-.29f*Abs(i)+.14f*Sin(5*p.Time+i));
                Plane(l,foot-x*.32f,foot+x*.32f,h,i==0?c.Base:c.Mid,p.Working*.77f);
                Fold(l,foot+h*.4f,foot+h*1.33f,x*.38f,.76f,c,p.Working);
            }
            PaperBird(l,toe+Vector2.up*1.62f,b.Normal(j),.45f,p.Time+j,c,p.Working);
        }
        if(b.Landed==0)Fold(l,p.At,p.At+Vector2.up*1.57f,Vector2.right*.53f,p.Phase,c,p.Working);
    }

    /// <summary>一张纸叠一重楼。收折的檐先贴着基座，立面撑开后才亮出门后的灯光。</summary>
    private static Vector2 PaperPavilion(InkLines l,Vector2 foot,float size,float open,
        float time,int level,in Pigment c,float alpha)
    {
        var across=new Vector2(.68f,.023f)*size;
        var depth=new Vector2(-.17f,.21f)*size;
        var rise=Vector2.up*size*(.07f+.64f*open);
        // 先显斜侧，再把正面三折立起。纸墙留米白底，背光的侧壁借青檐色。
        var right=foot+across;
        Plane(l,right,right+depth*2,rise,c.Base,alpha);
        Plane(l,foot-across,right,rise,"#c6a477",alpha);
        for(int j=-1;j<=1;j++)
        {
            var mid=foot+across*(j*.64f);
            Fold(l,mid,mid+rise,across*.34f,.69f+open*.74f,Pigment.Bronze,alpha);
            var bar=across*.13f;
            var sill=mid+rise*.16f;
            Plane(l,sill-bar,sill+bar,rise*.54f,c.Edge,alpha);
            if(open>.59f)
            {
                float glow=Window(open,.59f,.91f)*(.81f+.19f*Sin(time*4+j+level));
                l.Line(sill+rise*.13f,sill+rise*.42f,size*.086f,"#ffe999",glow*alpha);
            }
        }
        l.Line(foot-across,right,.128f*size,c.Edge,alpha);
        l.Line(foot-across+rise*.81f,right+rise*.81f,.121f*size,c.Base,alpha);
        float cap=.59f+.41f*open;
        var eave=foot+rise;
        Roof(l,eave,size*cap,size*(.21f+.23f*open),size*.157f,c,alpha);
        for(int j=-1;j<=1;j+=2)
        {
            var top=eave+Vector2.right*(j*cap*size*.86f);
            var bell=top+new Vector2(.044f*Sin(time*9+level+j),-.21f*open)*size;
            l.Line(top,bell,.047f,c.Edge,alpha);
            if(open>.47f)Gloss(l,bell,size*.087f,.93f,Pigment.Bronze,alpha*open);
        }
        return eave+Vector2.up*size*.32f;
    }

    /// <summary>纸城从一册山河折起，两阙隔门，一鹤绕脊。旁楼与主楼共用折面和挑檐。</summary>
    internal static void OrigamiCity(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        int levels=p.Seed>=4?3:p.Seed>=3?2:1;
        float unfold=Window(a,0,.98f);
        var baseAt=p.At+Vector2.up*(1.18f+.071f*Sin(p.Time*3))*r;
        l.Part(1.26f);
        Shade(l,p.At+Vector2.up*.98f,r*1.85f,a,1);
        Slab(l,baseAt,new Vector2(1.29f,.02f)*r,new Vector2(-.23f,.32f)*r,
            Vector2.up*.16f*r,c,a);
        var toe=baseAt+Vector2.up*.12f*r;
        for(int j=0;j<levels;j++)
        {
            float open=Window(unfold,.22f*j,.46f+.24f*j);
            if(open<.02f)break;
            float size=r*(1.28f-.267f*j);
            toe=PaperPavilion(l,toe,size,open,p.Time,j,c,a);
        }
        if(levels>=2)
        {
            float open=Window(unfold,.37f,.96f);
            for(int j=-1;j<=1;j+=2)
            {
                var side=baseAt+new Vector2(j*(.83f+.89f*open),-.26f)*r;
                l.Part(1.16f);
                var root=baseAt+new Vector2(.64f*j,-.13f)*r;
                var wall=Vector2.up*(.32f*r*open);
                Plane(l,root,side,wall,"#d0af7e",a*open);
                l.Line(root+wall,side+wall,.17f*r,c.Edge,a*open);
                l.Line(root+wall,side+wall,.091f*r,c.Lit,a*open);
                if(open>.15f)PaperPavilion(l,side,.73f*r,open,p.Time+j*.3f,0,c,a*open);
            }
        }
        if(p.Seed<2)return;
        float orbit=p.Time*2.54f;
        var bird=toe+Vector2.up*(r*.63f)+Oval(orbit)*1.59f*r;
        PaperBird(l,bird,Ray(orbit+1.57f),.59f*r,p.Time,c,a,Sin(orbit)>.11f);
    }
}
