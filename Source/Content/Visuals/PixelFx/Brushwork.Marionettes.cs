using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>关节在投影平面上从肩轴驱动。立足、换位、破坏与收傀读取本场已经发生的状态。</summary>
internal static partial class Brushwork
{
    /// <summary>木偶肘部是两节硬杆的交点，小臂随腕前送，上臂先转。肘销和护板分别压住木榫。</summary>
    private static void HingedArm(InkLines l,Vector2 shoulder,Vector2 hand,float r,int side,
        float fold,in Pigment c,float a,bool tool=true)
    {
        var d=(hand-shoulder).normalized;
        var elbow=Vector2.Lerp(shoulder,hand,.47f)+Vector2.Perpendicular(d)*(fold*r*side);
        Bone(l,shoulder,elbow,.15f*r,c,a);
        Bone(l,elbow,hand,.14f*r,c,a);
        Facet(l,shoulder,elbow,Vector2.Perpendicular((elbow-shoulder).normalized)*.26f*r,c,a);
        Gloss(l,elbow,.22f*r,.78f,c,a);
        Gloss(l,hand,.16f*r,.83f,Pigment.Steel,a);
        if(tool)Pincers(l,hand,d,r*.63f,.73f*fold,c,a);
    }

    /// <summary>钳喙沿受力轴开合，张开时中心透出要擒住的位置。</summary>
    private static void Pincers(InkLines l,Vector2 at,Vector2 x,float r,float open,in Pigment c,float a)
    {
        var y=Vector2.Perpendicular(x);
        for(int i=-1;i<=1;i+=2)
        {
            var joint=at+x*r*.46f+y*(i*r*(.27f+.39f*open));
            var end=at+x*r*.91f+y*(i*r*(.049f+.48f*open));
            Facet(l,at,joint,x*.21f*r,c,a);
            Spine(l,joint,end,x*.11f*r,.12f*r,c,a);
        }
        Gloss(l,at,.21f*r,.8f,c,a);
    }

    /// <summary>木质机心分胸甲与肩轴。缺失的工具由挂点单独控制。</summary>
    private static void Mechanism(InkLines l,Vector2 hub,float r,float yaw,float t,in Pigment c,float a)
    {
        var y=Vector2.up*r;
        var turn=Vector2.right*(r*yaw);
        var shoulder=hub+y*.31f;
        var collar=hub+y*.59f;
        float heave=.038f*Sin(6*t);
        for(int j=-1;j<=1;j+=2)
        {
            var arm=shoulder+Vector2.right*j*r*.69f+turn*.051f;
            l.Picture(T.ArmPlate,arm,.81f*r,.15f*j-.073f*yaw,a);
            Bone(l,arm,arm+new Vector2(.11f*j,-.48f)*r,.11f*r,c,a);
        }
        l.Picture(T.ChestFrame,hub+turn*.053f,1.66f*r,.049f*yaw,a);
        var kernel=hub+turn*.053f+y*.027f;
        Arc(l,kernel,Vector2.right*r*.32f,y*.31f,t*2.4f,4.41f,.076f,c,a);
        Glint(l,kernel,.21f*r*(1+.37f*Sin(7*t)),t*.57f,Pigment.Glass,a);
        var head=collar+y*(.36f+heave)+turn*.19f;
        l.Picture(T.RivetHelm,head,r*1.21f,-yaw*.057f,a);
        if(l.Detail>.43f)for(int j=-1;j<=1;j+=2)
            l.Spot(head+new Vector2(.219f*j,-.12f)*r,.061f*r,c.Core,a);
    }

    /// <summary>镐、钳、握爪按装上的工具伸展。断臂后不会残留可误认成工具的轮廓。</summary>
    private static void Attachment(InkLines l,Vector2 q,Vector2 d,float r,Crafting.DeviceTool tool,
        float press,in Pigment c,float a)
    {
        var y=Vector2.Perpendicular(d);
        switch(tool)
        {
            case Crafting.DeviceTool.Pick:
                var neck=q+d*.71f*r;
                Bone(l,q,neck,.11f*r,c,a);
                Spine(l,neck-y*.47f*r,neck+y*.89f*r,d*.23f*r,.19f*r,Pigment.Steel,a);
                break;
            case Crafting.DeviceTool.Clamp:
                Pincers(l,q,d,.81f*r,1-press,Pigment.Steel,a);
                break;
            case Crafting.DeviceTool.Grip:
                var root=q+d*.19f*r;
                Gloss(l,root,.31f*r,.84f,c,a);
                for(int j=-1;j<=1;j++)
                {
                    var pad=root+y*.21f*r*j;
                    var end=pad+d*r*(.71f-.39f*press)+y*(.33f*r*j*(1-press));
                    Bone(l,pad,end,.091f*r,c,a);
                    Gloss(l,end,.117f*r,.71f,Pigment.Steel,a);
                }
                break;
        }
    }

    /// <summary>丝线沿梭头走过的实际路径，收紧时金丝与暗丝合拢。</summary>
    internal static void CatchingBobbin(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Phase;
        Trail(l,p,r*11.6f,.097f,c,a,(1-t)*.31f);
        Trail(l,p,r*10.71f,.061f,Pigment.Glass,a,-(1-t)*.19f);
        Pincers(l,p.At-p.X*r*.41f,p.X,r*1.39f,1-t,c,a);
        RingGear(l,p.At-p.X*r*.51f,r*.37f,.81f,p.Time*7,c,a,p.Behind);
    }

    /// <summary>手中令牌一动，借到的机首沿真正锁线合钳。没有锁住就停留在令牌处。</summary>
    internal static void SteelJaws(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase;
        var q=p.At+Vector2.up*1.12f;
        Slab(l,q,Vector2.right*.24f,Vector2.up*.18f,Vector2.up*.49f,c,a);
        if(p.Section.sqrMagnitude<.001f)return;
        var head=q+p.Section-p.X*.36f;
        Strand(l,q,head,Vector2.up*.57f,.089f,p.Time,.091f,c.Fleck,a);
        l.Part(p.Section.y);
        Mechanism(l,head,.53f,1,t,c,a);
        for(int j=-1;j<=1;j+=2)
        {
            var jaw=head+p.Y*(j*(.26f+.57f*(1-t)));
            Pincers(l,jaw,p.X,.91f,1-Window(t,.18f,.69f),c,a);
        }
    }

    /// <summary>换位只留人、偶两端的不同脚纹。交割已经发生，两个真身始终由原世界显示。</summary>
    internal static void CrossedBodies(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        if(p.ActionAge<0){RingGear(l,p.At,.68f,.51f,p.Time,c,a,true);return;}
        for(int j=-1;j<=1;j+=2)
        {
            var start=j>0?p.At:p.At+p.Section;var end=j>0?p.At+p.Section:p.At;
            var high=p.Y*.61f*j;
            Strand(l,start,end,high,.051f,p.Time,.097f,j>0?c.Core:c.Fleck,a,true);
            var toe=Vector2.Lerp(start,end,t)+high*(4*t*(1-t));
            l.Part(toe.y-p.Ground);
            if(j>0)RingGear(l,toe,.47f,.62f,p.Time*6,c,a,true);
            else l.Spot(toe,.37f,c.Fleck,a,true,.54f);
        }
    }

    /// <summary>旧肘节收回后穿丝，断开的铜销最后才归孔。</summary>
    internal static void Restring(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=p.At+new Vector2(-1.37f,.79f);
        var hand=q+new Vector2(1.61f,-.39f);
        HingedArm(l,q,hand,.83f,1,.63f*Window(t,.47f,.89f),c,a,false);
        var pin=q+new Vector2(.87f,1.23f-.94f*Window(t,.21f,.83f));
        Needle(l,pin,pin+Vector2.up*.51f,.44f,c,a);
        Strand(l,pin,hand,Vector2.up*(.83f*(1-t)),.11f,p.Time,.097f,c.Fleck,a);
    }

    /// <summary>分出的灵台是三片可独立翻动的刻玉。每片只随自己正在运行的法体。</summary>
    internal static void DividedLight(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        Trail(l,p,r*3.17f,.12f*r,c,a,.27f);
        var tile=Turn(p.X,Sin(8*p.Time+p.Seed)*.59f);
        var y=Vector2.Perpendicular(tile);
        Facet(l,p.At-tile*r,p.At+tile*r,y*.69f*r,Pigment.Bronze,a,p.Behind);
        Pupil(l,p.At,tile,r*.61f,.69f,Sin(p.Time*9),c,a,p.Behind);
        Strand(l,p.At,p.At-p.X*r*1.39f,p.Y*.48f,.039f,p.Time,.089f,c.Core,a,p.Behind);
    }

    /// <summary>弃傀收回时机心先落匣，四肢沿销翻折，货物和伤损仍由原傀管理。</summary>
    internal static void FoldServant(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:Window(p.Phase,.09f,.83f),a=p.Working;
        if(p.ActionAge<0){Knot(l,p.At+Vector2.up,.36f,p.Phase,c,a);return;}
        var q=p.At+p.Section*t+Vector2.up*(.79f+.53f*Sin(t*PI));
        float r=.73f-.41f*t;
        l.Part(p.Section.y*t);
        Mechanism(l,q,r,t,p.Time,c,a);
        for(int j=-1;j<=1;j+=2)
            HingedArm(l,q+Vector2.right*j*.61f*r,q+new Vector2(j*(1.41f-t),-.63f)*r,r,j,1-t,c,a,false);
    }

    /// <summary>机心爆开后卯钉、甲片分不同高度落下，不再出现完整的机身。</summary>
    internal static void SplinterHeart(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working,r=p.Scale;
        var q=p.At+Vector2.up;
        if(t==0){RingGear(l,q,.66f,.91f,6*p.Time,c,a);return;}
        for(int j=0;j<9;j++)
        {
            var dir=Ray(2.41f*j);
            var d=dir*r*Window(t,0,.91f)*(.73f+.19f*Sin(j));
            var plate=q+d+Vector2.up*(t*(1-t)*(.43f+j*.77f)-t);
            l.Part(d.y);
            Facet(l,plate,plate+Turn(dir,7*t)*.67f,Vector2.Perpendicular(dir)*.21f,c,a);
            Gloss(l,plate,.129f,.86f,Pigment.Bronze,a);
        }
        Glint(l,q,r*(1-t),t,c,a);
    }

    /// <summary>合傀逐臂入座。装配位在高半字，现场破损在低半字，两者同时具备才画实臂。</summary>
    internal static void Assemble(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale*.411f;
        var b=new Rim(p);
        var q=p.At+Vector2.up*r;
        int mounts=p.Contents>>16;
        l.Part(.53f);
        if(mounts!=0)Mechanism(l,q,r,Sin(p.Time*3),p.Time,c,a);
        else RingGear(l,q,.51f*r,.73f,p.Time,c,a);
        for(int i=0;i<b.Total;i++)
        {
            if(!b.Live(i))continue;
            var toe=b.Foot(i);
            b.Edge(l,i,c.Fleck);
            l.Part(toe.y-p.Ground);
            if(i<=1 && (mounts&(2<<i))!=0)
            {
                var shoulder=q+b.Normal(i)*.63f*r;
                var end=toe+Vector2.up*(.43f+.73f*Sin(PI*b.T));
                float fold=.29f+.31f*Cos(b.T*PI);
                HingedArm(l,shoulder,end,r*.81f,i==0?1:-1,fold,c,a,false);
                Attachment(l,end,b.Normal(i),r*.76f,(Crafting.DeviceTool)((p.Token.Parts>>(i*4))&15),b.T,c,a);
            }
            else RingGear(l,toe,.34f,.57f,p.Time,c,a,true);
        }
    }

    /// <summary>千机牵丝以十字木作主梁。各拍对称抬臂，巨相不代替实体傀儡或重建破损挂点。</summary>
    internal static void ManyArms(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        var centre=p.At+Vector2.up*(1.79f*r);
        l.Part(1.15f);
        if(p.Seed>=3)Mechanism(l,centre,r,.16f*Sin(p.Time*3),p.Time,c,a);
        var beam=centre+Vector2.up*r;
        l.Line(beam-Vector2.right*r,beam+Vector2.right*r,.17f,c.Mid,a);
        // 有牵丝阵时横梁按最初的肩位分叉。合成的一尊木偶，肢体则跟同一颗傀心一起动。
        var slots=new RankLine(p,8);
        int arms=p.Seed==1?1:p.Seed==2?4:p.Seed==3?2:4;
        for(int j=-1;j<=1;j+=2)
        for(int i=0;i<arms;i++)
        {
            int k=i*2+(j>0?1:0);
            bool threaded=p.Seed is 2 or 4;
            if(threaded&&(k>=slots.Slots||!slots.Present(k)))continue;
            float tension=threaded?slots.Open(k):p.Working;
            float angle=-1.06f+i*.64f+.19f*Sin(p.Time*4+i)-.32f*(1-tension);
            var edge=centre+new Vector2(Cos(angle)*j,Sin(angle))*r*(1.47f+.42f*tension);
            if(threaded)edge+=slots.Lean(k,.32f*r);
            var grip=centre+new Vector2(j*.48f,.14f*i)*r;
            Strand(l,beam+Vector2.right*j*r*.84f,edge,Vector2.down*(.12f+.28f*(1-tension)),.033f,p.Time,.067f,c.Fleck,a);
            if(p.Seed>2)HingedArm(l,grip,edge,r*.56f,j,.49f,c,a,false);
            else if(p.Seed==2)
            {
                // 第二式每根在场牵丝悬一条木臂。大傀尚未合身，肩关节只握在横木上。
                HingedArm(l,grip,edge,r*.31f,j,.57f+.31f*Sin(p.Time*5+i-j),c,a,false);
            }
            else Gloss(l,edge,.21f*r,.93f,c,a);
        }
    }
}
