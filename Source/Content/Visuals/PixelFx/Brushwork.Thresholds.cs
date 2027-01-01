using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>门框勾勒底座和合页，续契、遣返都使用现场同伴最后一次交割的位置。</summary>
internal static partial class Brushwork
{
    /// <summary>门扇从中缝分开，短边向内折。张开度和亮度分开控制，不能把未通的门画成可用出口。</summary>
    private static void Archway(InkLines l,Vector2 toe,Vector2 half,float height,float opening,
        float time,in Pigment c,float a,bool rear=false)
    {
        if(height<.06f)return;
        if(Abs(half.x)<.11f)half.x=.11f;
        var depth=Vector2.Perpendicular(half.normalized)*(.117f+.04f*height);
        var rise=Vector2.up*height;
        var crown=toe+rise;
        var fold=depth*(.31f*opening);
        var middle=toe+depth*.49f;
        Shade(l,toe,half.magnitude,a);
        for(int j=-1;j<=1;j+=2)
        {
            var hinge=toe+half*j;
            var door=Vector2.Lerp(middle,hinge-depth,opening*.89f)+fold;
            var top=hinge+rise*.81f;
            l.Part(hinge.y-l.Ground);
            l.Face(hinge,top,door,c.Base,.83f*a,rear);
            l.Face(door,top,door+rise*.81f,c.Mid,.71f*a,rear);
            l.Line(door,door+rise*.81f,.09f,c.Fleck,a,rear);
            l.Spot(door+(hinge-door)*.29f+rise*.39f,.093f,c.Core,a,rear);
            Slab(l,hinge,half*.131f,depth,rise*.81f,c,a,rear);
            Facet(l,top,crown,Vector2.up*.19f,c,a,rear);
            if(opening>.23f)
            {
                float u=Repeat(time*1.13f+j*.39f,1);
                var particle=toe+half*(opening*(1-u)*j)+rise*u;
                l.Spot(particle,.083f,c.Core,a*Sin(PI*u),rear);
            }
        }
        l.Part(toe.y-l.Ground);
        Gloss(l,crown,.14f,.97f,c,a,rear);
        if(opening>.21f)l.Line(toe-half*opening,toe+half*opening,.14f,c.Fleck,a*.71f,true);
    }

    /// <summary>一只长柄门钩沿来路掷出。后方的活链随每段轨迹弯折，不去直线穿墙。</summary>
    internal static void SummonerCrook(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        if(p.Path!=null)
            for(int i=1;i<14;i++)
            {
                var foot=p.Path.Behind(i*.31f*r,out float rest);
                if(rest>0)break;
                var link=InkPose.Project(foot);
                l.Part(foot.y-p.Ground);
                Arc(l,link,p.X*.21f*r,p.Y*(i%2==0?.11f:.19f),0,6.23f,.081f*r,c,a*(1-i*.051f),p.Behind);
            }
        l.Part(0);
        var baseAt=p.At-p.X*.71f*r;
        var bend=p.At+p.X*.44f*r;
        var tip=p.At+p.Y*.61f-p.X*.19f*r;
        l.Line(baseAt,bend,.26f*r,c.Edge,a,p.Behind);
        l.Line(baseAt,bend,.13f*r,c.Lit,a,p.Behind);
        Horn(l,bend,tip,p.X*.49f*r+p.Y*.23f,.16f*r,c,a);
    }

    /// <summary>钩住后的一次回弹，不给未能移位的目标补画拖曳。</summary>
    internal static void HookPoint(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        var q=p.At+Vector2.up*.37f;
        for(int j=-1;j<=1;j+=2)
        {
            var tip=q+p.Y*(.49f*j)-p.X*.67f*t;
            Spine(l,q+p.X*.51f,tip,p.X*.37f*j,.103f,c,1-t);
        }
    }

    /// <summary>召灵先由手边撕开一道窄缝，受召者沿用本世界生成与归还。</summary>
    internal static void TearCurtain(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase;
        var q=p.At+Vector2.up*1.49f;
        for(int j=-1;j<=1;j+=2)
        {
            var d=Vector2.right*(j*(.17f+.47f*t));
            var hi=q+d*.39f+Vector2.up*.61f;
            var low=q+d*.57f-Vector2.up*.73f;
            var lip=q+d;
            l.Face(hi,lip,low,c.Edge,a*.83f);
            l.Line(hi,lip,.11f,c.Lit,a);
            l.Line(lip,low,.087f,c.Fleck,a);
        }
    }

    /// <summary>真正出现的受召者足下留下开裂的紫晶。</summary>
    internal static void ClovenFloor(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase;
        for(int j=0;j<5;j++)
        {
            var d=Oval(j*1.2566f,.53f);
            var toe=p.At+d*(.37f+.59f*t);
            var x=Vector2.Perpendicular(d)*.19f;
            Prism(l,toe,x,d*.13f,toe+d*.19f+Vector2.up*.51f*Sin(t*PI),.63f,c,1-t,true);
        }
    }

    /// <summary>一对钥孔反向对准。地面的两处渡口仍由现场检查落点。</summary>
    internal static void DualKey(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        var q=p.At+Vector2.up*1.36f;
        for(int j=-1;j<=1;j+=2)
        {
            var at=q+Oval(j*(1-t)*.73f,.63f)*(.41f+.33f*t)*j;
            Arc(l,at,Vector2.right*.33f,Vector2.up*.43f,t*4,5.87f,.129f,c,a);
            l.Line(at,at-Vector2.up*.47f,.19f,c.Edge,a);
            Glint(l,at,.211f,t*5,c,a);
        }
    }

    /// <summary>两枚契环从双方各出一半，扣合后沿契线交还。续命失败只见起手。</summary>
    internal static void DoubleCovenant(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=p.At+Vector2.up*.91f;
        if(p.ActionAge<0)
        {
            l.Picture(T.BondLink,q,.61f,p.Time,a);
            return;
        }
        Channel(l,q,q+p.Section,t,1,c,a);
        for(int j=-1;j<=1;j+=2)
        {
            float u=Sin(PI*t);
            var at=q+(j==1?1-u*.46f:u*.46f)*p.Section+Vector2.up*.51f*u;
            l.Part(at.y-q.y);
            Arc(l,at,Vector2.right*.31f+Vector2.up*.13f*j,Vector2.up*.39f,t*3*j,6.23f,.131f,c,a);
            if(t>.61f)l.Spot(at,.11f,c.Core,a);
        }
    }

    /// <summary>送还只在同伴消失的脚点合门，不能跟随主人再画一遍。</summary>
    internal static void DismissingGate(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge<0)
        {
            l.Picture(T.PortalBolt,p.At+Vector2.up*1.37f,.67f,-p.Time,p.Working);
            return;
        }
        float t=p.Phase;
        var q=p.At+p.Section;
        Archway(l,q,Vector2.right*.79f,1.96f*(1-t*t*t),1-Window(t,.11f,.71f),p.Time,c,p.Working);
        if(t>.69f)Glint(l,q+Vector2.up*.69f,.57f*(1-t),p.Time,c,p.Working);
    }

    /// <summary>引渡灯的穗先向后拖，临近目标才垂下。每盏灯都来自一枚真实的法体。</summary>
    internal static void GuidingLamp(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Time,r=p.Scale;
        Trail(l,p,r*2.31f,.087f*r,c,a,.073f);
        Lantern(l,p.At,r*.81f,t,c,a);
        for(int j=-1;j<=1;j+=2)
        {
            var h=p.At+p.Y*j*.23f-Vector2.up*.21f*r;
            var end=h-Vector2.up*.49f*r-p.X*(r*(1-p.Phase)*.63f);
            Spine(l,h,end,p.Y*.11f*j,.093f*r,c,a,p.Behind);
        }
    }

    /// <summary>循迹灵火一目朝前。两片焰翼掠过曾走的路线，瞳芯留在真实位置。</summary>
    internal static void SearchFlame(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale,t=p.Time;
        Trail(l,p,3.51f*r,r*.23f,c,a,.24f);
        for(int j=-1;j<=1;j+=2)
        {
            var d=Turn(-p.X,j*(.69f+.41f*Sin(11*t)));
            Blaze(l,p.At,d,r*.79f,t+.11f*j,c,a,p.Behind);
        }
        Gloss(l,p.At,r*.37f,.91f,Pigment.Glass,a,p.Behind);
        l.Spot(p.At+p.X*r*.19f,.17f*r,c.Edge,a,p.Behind,.73f);
    }

    /// <summary>门缝沿真实跳跃的脚点依次闭合。不能通行的地块上不会提前出现门的落脚圈。</summary>
    internal static void ThroughSeam(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=new Vector2(p.At.x,p.Ground);
        for(int j=-1;j<=1;j+=2)
        {
            var d=new Vector2(.41f,.13f)*(j*(.61f+.49f*Sin(t*PI)));
            var h=q+d;
            Spine(l,h,h+Vector2.up*2.07f,Vector2.right*.23f*j,.113f,c,a);
        }
        Trail(l,p,3.79f,.19f,c,a,.31f);
    }

    /// <summary>逐边立门。正中的招魂灯到齐才燃，最后一扇立住前不先画出援军。</summary>
    internal static void GateCourt(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        bool whole=b.Landed==b.Total&&b.Broken==0;
        for(int i=0;i<b.Total;i++)
        {
            if(!b.Live(i))continue;
            var q=b.Foot(i);var d=b.Bar(i);
            b.Edge(l,i,c.Fleck);
            Archway(l,q,d*.76f,1.61f-.17f*b.Press(i),whole?.86f:.09f,p.Time,c,b.A);
        }
        if(whole)Lantern(l,p.At+Vector2.up*1.14f,.69f,p.Time,c,b.A);
        else if(b.Landed==0)DualKey(l,p,c);
    }

    /// <summary>起手的一对门框和后续的回廊仅按在场成分铺开，不承诺另有可走的出口。</summary>
    internal static void WorldGallery(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale,t=p.Time;
        var row=new RankLine(p);
        int grade=p.Seed;
        var q=p.At+Vector2.up*.53f*r;
        if(grade<=1)
        {
            var veil=q+Vector2.up*r;
            var rod=new Vector2(.93f,.13f)*r;
            l.Line(veil-rod,veil+rod,.127f*r,c.Fleck,a);
            for(int j=0;j<7;j++)
            {
                var start=veil+rod*((j-3)/3f);
                var end=start+Vector2.down*(r*(.97f+.08f*Sin(7*t+j)))+p.X*(.29f*r*Sin(4*t+j*.37f));
                var edge=rod*(.111f+.039f*Cos(9*t+j));
                Plane(l,start-edge,start+edge,end-start,j%3==1?c.Mid:c.Lit,a*.68f,true);
                l.Spot(end,r*.081f,c.Core,a);
            }
            return;
        }
        Vector2 first=default,before=default;
        bool last=false;
        float span=grade==5?2.27f:grade>=8?2.67f:1.93f;
        for(int i=0;i<row.Slots;i++)
        {
            if(!row.Present(i)){last=false;continue;}
            float d=i/(float)row.Slots;
            float angle=d*PI*2+(grade==6?t*1.17f:grade==4?PI*.25f:grade==5?0:t*.29f);
            var reach=grade switch
            {
                2=>new Vector2(i==0?-1.41f:1.41f,i==0?.85f:-.57f),
                3=>new Vector2((i-1)*1.57f,.83f-.43f*Abs(i-1)),
                5=>new Vector2((i<2?-1:1)*(1.62f+.39f*(i%2)),i%2==0?1.37f:-.41f),
                7=>new Vector2(5.2f*(d-.41f),1.89f-4.11f*Abs(d-.41f)),
                8=>new Vector2(i<4?-1.82f:i==4?0:1.82f,2.7f-.89f*Abs(i-4)),
                _=>Oval(angle,.51f)*span
            };
            var toe=q+reach*r+row.Lean(i,.28f*r);
            var width=new Vector2(.4f,.18f*Cos(angle))*r;
            float height=(1.16f+.13f*Cos(i+t*6)+.14f*row.Open(i))*r;
            if(grade==3)width=Turn(width,(i-1)*-.54f);
            if(grade==8&&i!=4){width.x*=.66f;height*=1.21f;}
            var lintel=toe+Vector2.up*height;
            l.Part(toe.y-q.y);
            if(grade>=7&&last)Gallery(l,before,lintel,r,grade==7?.31f*r:.11f*r,c,a*.89f);
            if(i==0)first=lintel;
            if(grade==9&&i>0&&i==row.Slots-1&&row.Present(0))Gallery(l,lintel,first,r,.18f*r,c,a);
            Archway(l,toe,width,height,row.Open(i),t+i,c,a,reach.y>0);
            if(grade==6||grade==7)
                Lantern(l,lintel+Vector2.up*.22f*r,r*.35f,t+i*1.76f,Pigment.Bronze,a,true);
            before=lintel;last=true;
        }
        l.Part(.81f);
        if(grade==5)
        {
            var centre=q+Vector2.up*r*.49f;
            Archway(l,centre,Vector2.right*r*1.16f,3.12f*r,.11f+.16f*p.Phase,t,c,a,true);
            Knocker(l,centre+Vector2.up*1.77f*r,r*1.23f,8*t+.41f,a);
        }
        else if(grade==6)
        {
            Archway(l,q+Vector2.up*r,Vector2.right*r*.92f,2.39f*r,.61f+.37f*Sin(t*4),t,c,a,true);
        }
        else if(grade==9)
        {
            var gate=q+Vector2.up*r*1.39f;
            Archway(l,gate,Vector2.right*r*1.21f,3.21f*r,.53f+.39f*Sin(t*3),t,c,a,true);
            var crest=gate+Vector2.up*r*2.87f;
            for(int j=-1;j<=1;j+=2)
            {
                var e=gate+Vector2.right*(1.43f*r*j);
                BeaconKeep(l,e,.73f*r,2.82f*r,2,p.Working,Pigment.Bronze,a,true);
                Spine(l,e+Vector2.up*2.79f*r,crest,Vector2.up*.44f*r,.16f*r,c,a,true);
            }
            Arc(l,crest,Vector2.right*1.28f*r,Vector2.up*.54f*r,t,5.47f,.17f,c,a,true,true,.67f);
        }
    }
}
