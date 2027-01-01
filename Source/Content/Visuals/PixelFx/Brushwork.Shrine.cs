using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>神龛、灯楼和祝愿的动作。地影从柱脚起，香火只通向本城已经收下供养的灵坛。</summary>
internal static partial class Brushwork
{
    /// <summary>俯视的瓦顶，压暗檐下、起翘的两端和受光瓦垄分别成面。</summary>
    private static void Roof(InkLines l,Vector2 eave,float width,float height,float pitch,
        in Pigment c,float a)
    {
        var edge=Vector2.right*width;
        var ridge=eave+Vector2.up*height;
        var tile=ridge+Vector2.up*pitch;
        l.Face(eave-edge,ridge,eave+edge,c.Base,a);
        l.Face(eave-edge,ridge,tile,c.Mid,a);
        l.Face(tile,ridge,eave+edge,c.Edge,a);
        var left=eave-edge;var peak=ridge-edge*.51f;
        for(int i=-4;i<4;i++)
        {
            float u=(i+1)*.25f;
            var right=eave+edge*u+Vector2.up*(u*u*.19f*height);
            var top=ridge+edge*(u*.51f);
            l.Face(left,right,peak,i%2==0?c.Base:c.Mid,a);
            l.Face(right,peak,top,i<0?c.Mid:c.Base,a);
            l.Line(left,peak,.07f,c.Lit,.72f*a);
            l.Line(left,right,.15f,c.Edge,a);
            l.Line(left+Vector2.up*.061f,right+Vector2.up*.061f,.052f,c.Fleck,a);
            left=right;peak=top;
        }
        l.Line(ridge-edge*.61f,ridge+edge*.61f,.16f,c.Edge,a);
        l.Line(ridge-edge*.59f+Vector2.up*.057f,ridge+edge*.59f+Vector2.up*.057f,.073f,c.Lit,a);
        for(int j=-1;j<=1;j+=2)
        {
            var fin=eave+edge*j;
            Spine(l,fin-edge*(j*.27f),fin+Vector2.up*(.33f*height),Vector2.down*.069f,.12f,c,a);
        }
    }

    /// <summary>楼下两柱分前后，灯与门扉位于柱间。地脚不随屋顶高度改变。</summary>
    private static void Shrine(InkLines l,Vector2 foot,float r,float time,float opening,in Pigment c,float a)
    {
        Shade(l,foot,1.28f*r,a);
        var up=Vector2.up*r;
        var edge=Vector2.right*(.61f*r);
        l.Part(foot.y-l.Ground+.22f*r);
        Plane(l,foot-edge,foot+edge,up*.84f,c.Edge,.82f*a);
        var door=foot+up*.43f;
        Gloss(l,door,.27f*r,1.24f,Pigment.Bronze,a);
        for(int j=-1;j<=1;j+=2)
        {
            var baseJoint=foot+edge*j;
            Plane(l,baseJoint,baseJoint-edge*(j*(.91f-.71f*opening)),up*.73f,c.Base,a);
            l.Part(baseJoint.y-l.Ground-.12f*r);
            l.Line(baseJoint,baseJoint+up*.92f,.17f*r,c.Mid,a);
            l.Line(baseJoint+Vector2.left*.06f,baseJoint+up*.86f+Vector2.left*.06f,.064f,c.Lit,a);
            l.Spot(baseJoint,r*.21f,Pigment.Rock.Mid,a,false,.43f);
            Lantern(l,baseJoint+up*.51f+edge*(j*.26f),r*.34f,time,c,a);
        }
        l.Part(foot.y-l.Ground-.2f*r);
        Roof(l,foot+up*.84f,.96f*r,.58f*r,.29f*r,Pigment.Steel,a);
    }

    /// <summary>飘灯用愿火定向，纸穗不从灯芯穿出。</summary>
    internal static void VotiveLantern(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale;
        Trail(l,p,2.7f*r,.16f,c,p.Working,.19f);
        Lantern(l,p.At,r*1.27f,p.Time,c,p.Working);
        var neck=p.At+Vector2.up*(r*.61f);
        Spine(l,neck,neck-p.X*.61f,Vector2.up*.27f,.066f,c,p.Working,p.Behind);
    }

    /// <summary>香头先红，香烟沿本次有效香火坛的方向归入檐下。</summary>
    internal static void Joss(InkLines l,in InkPose p,in Pigment c)
    {
        var at=p.At+Vector2.up*.58f;
        bool early=p.ActionAge<0;
        for(int i=-1;i<=1;i++)
        {
            var tip=at+new Vector2(i*.13f,.57f);
            l.Line(at,tip,.068f,c.Mid,p.Working);
            l.Spot(tip,.075f,"#ff6835",p.Working);
            if(early)continue;
            var end=Vector2.Lerp(tip,p.At+p.Section+Vector2.up*.74f,Window(p.Phase,0,.87f));
            Strand(l,tip,end,Vector2.up*(.83f+i*.21f),.123f,p.Time*8+i,.095f,c.Core,p.Working*.71f);
        }
    }

    /// <summary>祝愿如一滴灯油，实际受惠者脚下有向外铺开的光。</summary>
    internal static void OilDrop(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase;
        float u=Window(t,0,.66f);
        var toe=p.At+p.Section*u;
        var end=toe+Vector2.up*(.71f+.92f*Sin(PI*u));
        l.Part(toe.y-p.Ground);
        Gloss(l,end,.21f,.84f,c,p.Working);
        Spine(l,end,end+Vector2.up*.37f,-p.X*.14f,.151f,c,p.Working);
        if(t>.51f)Arc(l,toe,Vector2.right*t,Vector2.up*t*.57f,0,PI*2,.12f,c,p.Working,true);
    }

    /// <summary>守卫出现前先揭开灯罩。</summary>
    internal static void RiseFromFire(InkLines l,in InkPose p,in Pigment c)
    {
        var centre=p.At+Vector2.up*.71f;
        float u=p.ActionAge<0?p.Phase*.42f:.42f+p.Phase;
        for(int i=-1;i<=1;i+=2)
        {
            var post=centre+Vector2.right*(i*u);
            Drape(l,post+Vector2.up*.67f,Vector2.right*(i*.34f),Vector2.down*1.17f,.18f,p.Time,c,p.Working,3);
            Gloss(l,post,.14f,.86f,Pigment.Bronze,p.Working);
        }
        if(p.ActionAge<0)Spine(l,p.At,centre+Vector2.up*.67f,Vector2.right*.14f,.34f,c,p.Working);
    }

    /// <summary>显圣后肩生飘帛，冠上悬有垂旒。</summary>
    internal static void RadiantSilk(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        var brow=p.At+Vector2.up*1.43f;
        l.Part(.22f);
        Roof(l,brow,r*.71f,r*.28f,.21f*r,Pigment.Bronze,a);
        for(int j=-1;j<=1;j+=2)
        {
            var ear=brow+Vector2.right*(j*.49f*r);
            l.Line(ear,ear+Vector2.down*.41f,.063f,c.Lit,a);
            Gloss(l,ear+Vector2.down*.43f,.07f,.91f,c,a);
            var shoulder=ear+Vector2.down*.62f;
            var end=shoulder+new Vector2(j*r*.93f,Sin(j+7*p.Time)*.42f);
            Strand(l,shoulder,end,Vector2.up*(.63f*r),.11f,p.Time*8,.157f,c.Lit,a,true);
        }
    }

    /// <summary>木牒的封泥、榫头和背面的两条凹槽分开受光。</summary>
    internal static void DoorTablet(InkLines l,in InkPose p,in Pigment c)
    {
        var x=p.X*p.Scale;var n=p.Y*(.42f+.26f*Abs(Sin(p.Time*8)));
        var low=p.At-x*.86f;var high=p.At+x*.78f;
        Plane(l,low-n,high-n,n*2,c.Base,p.Working,p.Behind);
        Plane(l,low-n,high-n,-Vector2.up*.117f,c.Edge,p.Working,p.Behind);
        l.Line(low+n,high+n,.101f,c.Core,p.Working,p.Behind);
        l.Line(low,high,.124f,c.Lit,p.Working,p.Behind);
        Facet(l,high-n,high+n,x*.31f,Pigment.Bronze,p.Working,p.Behind);
        Gloss(l,p.At,p.Scale*.27f,.89f,Pigment.Flame,p.Working,p.Behind);
    }

    /// <summary>叩门的横木沿通路前突，撞到的是接触面。</summary>
    internal static void RamGate(InkLines l,in InkPose p,in Pigment c)
    {
        float q=p.ActionAge<0?0:Window(p.Phase,0,.29f);
        var start=p.At+Vector2.up*.78f;
        var end=start+p.Section*q;
        var d=end-p.X*(1.32f+q*.63f);
        l.Line(start,end,.097f,c.Lit,p.Working,true);
        l.Part(end.y-start.y);
        Spine(l,d,end,Vector2.zero,.36f,c,p.Working,false,.93f);
        for(int j=0;j<3;j++)
        {
            var tie=Vector2.Lerp(d,end,j*.36f+.11f);
            l.Line(tie-p.Y*.37f,tie+p.Y*.37f,.101f,Pigment.Bronze.Lit,p.Working);
        }
        Oni(l,end,.51f,q,Pigment.Bronze,p.Working);
    }

    /// <summary>四次引灯，按当前半径布在地面的对应方位。</summary>
    internal static void LampTerrace(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        Shrine(l,p.At+Vector2.up*(r*.71f),1.28f,p.Time,Sin(PI*p.Phase),c,a);
        for(int i=0;i<4;i++)
        {
            var d=Ray(i*PI*.5f);
            var toe=p.At+d*r;
            l.Part(toe.y-p.Ground);
            if(i<p.Extrusion.x)Lantern(l,toe+Vector2.up*.58f,.63f,p.Time+i,c,a);
            else Shade(l,toe,.52f,a);
            l.Line(toe,p.At+Vector2.up*r*.57f,.091f,c.Fleck,.38f*a,true);
        }
    }

    /// <summary>斜街两侧的民居。檐下两扇窗各透一点灯光，瓦顶留出受光坡和背坡。</summary>
    private static void LitHouse(InkLines l,Vector2 foot,float s,float time,float opening,
        float warmth,bool gable,in Pigment lamp,float a)
    {
        var tile=Pigment.Moon;
        var timber=Pigment.Rock;
        var x=Vector2.right*s;
        var y=Vector2.up*s;
        var left=foot-x*.47f;var right=foot+x*.43f;
        var rise=y*(.41f+.19f*opening+(gable?.19f:0));
        var shoulder=right+(x+y)*.23f;
        var near=(left+right)*.5f+rise;
        var eaveA=near-x*.61f+y*.14f;
        var eaveB=near+x*.64f+y*.14f;
        var apex=near+(x*.16f+y*(gable?.72f:.54f));
        Shade(l,foot,.83f*s,a);
        l.Part(foot.y-l.Ground);
        Plane(l,left,right,rise,timber.Edge,a);
        Plane(l,right,shoulder,rise,timber.Base,a);
        l.Line(left,right,.13f*s,timber.Mid,a);
        l.Line(right,shoulder,.11f*s,timber.Lit,a);
        for(int j=-1;j<=1;j+=2)
        {
            var sill=foot+x*(j*.216f)+rise*.21f;
            var pane=rise*.49f;
            var amber=warmth*(.87f+.13f*Sin(7*time+j));
            Plane(l,sill-x*.129f,sill+x*.129f,pane,lamp.Mid,a);
            Plane(l,sill-x*.1f,sill+x*.1f,pane*.89f,amber>.61f?lamp.Core:lamp.Lit,a*amber);
            if(l.Detail>.3f)l.Line(sill,sill+pane,.049f,timber.Edge,a);
        }
        var hip=apex-x*.43f;
        var far=apex+x*.41f;
        l.Face(hip,eaveA,eaveB,tile.Mid,a);
        l.Face(hip,eaveB,far,tile.Base,a);
        l.Face(eaveB,shoulder+rise,far,tile.Edge,a);
        l.Line(eaveA,near,.129f*s,tile.Edge,a);l.Line(near,eaveB,.129f*s,tile.Edge,a);
        l.Line(hip,far,.123f*s,tile.Lit,a);
        if(l.Detail>.25f)
        {
            for(int u=0;u<=3;u++)
            {
                var top=Vector2.Lerp(hip,far,u*.333f);
                var toe=Vector2.Lerp(eaveA,eaveB,u*.333f);
                l.Line(top,toe,.069f,u<2?tile.Lit:tile.Mid,a);
            }
            l.Line(eaveA,hip,.09f,tile.Fleck,a);
            if(gable)l.Line(hip-x*.16f,hip,.091f,tile.Core,a);
        }
        if(warmth>.57f)
        {
            var wick=eaveB-y*.27f+x*.06f*Sin(4*time);
            l.Line(eaveB,wick,.071f,lamp.Edge,a);
            Gloss(l,wick,.107f*s,1.34f,lamp,a);
        }
    }

    /// <summary>街巷随施术人背后腾起。每座亮灯的民居对应原来一席，失去邻舍，门前的街巷便断在自家墙下。</summary>
    private static void LanternQuarter(InkLines l,in InkPose p,in Pigment c)
    {
        var city=new RankLine(p,11);
        var r=p.Scale;
        var origin=p.At+new Vector2(.37f*p.X.x,.58f)*r;
        var roll=Sin(p.Time*2.13f);
        for(int row=2;row>=0;row--)
        {
            int houses=row==1?3:4;
            var previous=Vector2.zero;
            bool linked=false;
            for(int i=0;i<houses;i++)
            {
                int slot=(row==0?0:row==1?4:7)+i;
                if(slot>=city.Slots||!city.Present(slot)){linked=false;continue;}
                float u=i-(houses-1)*.5f;
                float rise=city.Open(slot);
                var front=origin+new Vector2(u*1.21f-.23f*row,row*1.004f+.17f*u)*r;
                var foot=front+Vector2.up*r*(.29f*rise+.033f*roll);
                float light=city.Waiting(slot)?1:.24f+.55f*rise;
                if(linked)
                {
                    l.Part(front.y-p.Ground+.12f*r);
                    l.Line(previous,front,.191f*r,Pigment.Rock.Base,p.Working*.71f);
                    l.Line(previous,front,.085f*r,Pigment.Rock.Fleck,p.Working*.84f);
                }
                LitHouse(l,foot,r*(.76f+.09f*(slot%3)),p.Time+slot,rise,light,i%2==row%2,c,p.Working);
                linked=true;previous=front;
            }
        }
    }

    /// <summary>一盏灯、一排灯、神龛与灯市。</summary>
    internal static void ManyWindows(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale;
        if(p.Seed==1)
        {
            // 愿灯只有一根悬绳，灯身从身侧荡到正前方。
            var hook=p.At+Vector2.up*(2.57f*r);
            var lantern=hook+Turn(Vector2.down,Sin(p.Time*4)*.51f)*r;
            l.Part(.92f);
            l.Line(hook,lantern,.081f,Pigment.Bronze.Base,p.Working);
            Lantern(l,lantern,r*.76f,p.Time,c,p.Working);
            return;
        }
        if(p.Seed==2)
        {
            // 十方相望。远侧先举，近侧后起，灯散去时在原来位置留空。
            var ranks=new RankLine(p,10);
            int count=ranks.Slots;
            var from=p.At+Vector2.up*(1.44f*r);
            for(int i=0;i<count;i++)
            {
                if(!ranks.Present(i))continue;
                float yaw=i*PI*.2f+p.Time*.39f;
                var at=from+Oval(yaw,.53f)*(1.61f*r);
                float lift=r*(.41f+.26f*Sin(4.1f*p.Time-i));
                l.Part(at.y-from.y+.63f);
                Lantern(l,at+Vector2.up*lift,.33f*r,p.Time+i,c,p.Working,true);
            }
            return;
        }
        if(p.Seed==4)LanternQuarter(l,p,c);
        else Shrine(l,p.At+Vector2.up*r,1.09f*r,p.Time,p.Phase,c,p.Working);
    }
}
