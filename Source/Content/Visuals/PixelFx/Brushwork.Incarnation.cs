using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>显化以真人为心口小像，衣冠、披帛与手臂只随本阵出手的方向和时刻运动。</summary>
internal static partial class Brushwork
{
    /// <summary>大袖沿肩、肘、腕垂下。指尖所指取自真实出口，抬手和向后出手时仍可缩臂。</summary>
    private static void SilkArm(InkLines l,Vector2 shoulder,Vector2 wrist,float r,int side,float time,
        float effort,in Pigment c,float a)
    {
        var dx=Vector2.right*(r*side);
        var up=Vector2.up*r;
        var elbow=Vector2.Lerp(shoulder,wrist,.48f)+dx*(.37f-.28f*effort)-up*(.48f-.32f*effort);
        var fold=elbow-up*(.92f+.17f*Sin(time*6+side))-dx*(.17f+.34f*effort);
        l.Face(shoulder,elbow,fold,c.Base,a);
        l.Face(elbow,wrist,fold,c.Mid,a);
        l.Line(shoulder,elbow,.57f*r,c.Edge,a);
        l.Line(elbow,wrist,.49f*r,c.Edge,a);
        l.Line(shoulder,elbow,.44f*r,c.Base,a);
        l.Line(elbow,wrist,.37f*r,c.Mid,a);
        l.Line(fold,wrist,.12f*r,c.Edge,a);
        l.Line(fold+up*.19f,wrist-dx*.06f,.081f*r,c.Fleck,a);
        l.Line(elbow+up*.17f,wrist+up*.17f,.1f*r,c.Lit,a);
        if(l.Detail>.28f)Facet(l,elbow,fold,dx*.14f,c,a);
        Gloss(l,shoulder,.47f*r,.74f,c,a);
        Gloss(l,wrist,.24f*r,1.05f,Pigment.Bronze,a);
    }

    /// <summary>虚影从胸前透出原身。肩根领着发带偏移，发冠顶面和垂珠不随手掌一起旋转。</summary>
    internal static void Incarnation(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale,t=p.Time,burst=p.Phase;
        float reach=SmoothStep(0,1,t/.54f);
        int facing=p.Seed<0?-1:1;
        var up=Vector2.up*r;
        var x=Vector2.right*r;
        var rib=p.At;
        var shoulder=rib+up*(.66f+.061f*Sin(t*5.7f))+x*(facing*(.21f*reach-.13f*burst));
        var head=shoulder+up*(.9f-.13f*burst)+p.X*(r*.14f);
        var hand=rib+p.Section;
        var idle=shoulder-x*(1.24f*facing)-up*(.59f+.18f*Cos(t*4));
        var heel=rib-up*(1.74f+.14f*Sin(t*3))-x*(.42f*facing);
        var light=Pigment.Bronze;
        float azimuth=Sin(t*1.2f)*.27f;
        l.Part(.39f);
        for(int j=-1;j<=1;j+=2)
        {
            float yaw=j*.49f+azimuth;
            Arc(l,head,x*(2.03f+burst*.26f),up*1.82f,yaw,2.34f*j,.097f,light,a*.82f,false,true);
            float roll=Sin(3.1f*t+j);
            var train=heel+x*j*(1.47f+.31f*roll)-up*(.26f+roll*.26f);
            var tip=head+x*(j*(2.48f+.37f*roll)-facing*.57f)-up*.44f;
            Selvedge(l,head,tip,up*(1.36f+j*.42f),4.25f+j,t,.18f*r,light,a*.87f);
            Selvedge(l,shoulder,train,x*(1.02f*j),3.21f,.73f*t,.58f*r,c,a*.77f);
        }
        // 向北伸出的手藏在肩后，南向落在近侧。掌心与手腕之间留出法术离手的空间。
        bool far=p.X.y>.46f;
        var bearing=(Vector2.up*.69f+p.X*.43f).normalized;
        var wrist=hand-bearing*(.43f*r);
        if(far)
        {
            l.Part(.22f);
            SilkArm(l,shoulder+x*(facing*.89f),wrist,r,facing,t,reach,c,a);
            Palm(l,hand,bearing,.79f*r,1-reach,facing,light,a);
        }
        l.Part(.16f);
        SilkArm(l,shoulder-x*(facing*.87f),idle-up*.37f,r,-facing,t,.21f,c,a);
        Palm(l,idle,Vector2.up,.63f*r,.71f-.23f*burst,-facing,c,a);
        // 胸襟由两侧向里收。影像用原人物的帧，只占玉璧以内。
        l.Part(.12f);
        Drape(l,shoulder-x*.76f,x*1.52f,heel-shoulder,.17f*r,t,c,a*.93f,3);
        for(int j=-1;j<=1;j+=2)
        {
            var collar=shoulder+x*(.64f*j)+up*.13f;
            var belt=heel+up*.58f+x*(j*.43f);
            Facet(l,collar,belt,x*(.33f*j),c,a);
            l.Line(collar,rib-up*.79f,.16f*r,light.Lit,a);
            l.Line(belt,heel+x*(1.14f*j),.11f*r,c.Lit,a);
        }
        l.Spot(rib,.89f*r,c.Edge,a,false,.98f);
        Arc(l,rib,x*.87f,up*.87f,0,2*PI,.095f,light,a);
        if(l.Detail>.36f)
        {
            for(int i=0;i<6;i++)
            {
                var bead=rib+Oval(t*.49f+i*PI/3,.99f)*(.86f*r);
                Gloss(l,bead,r*(i%3==0?.122f:.082f),1.1f,c,a);
            }
        }
        // 顶发、面庞、发冠与耳侧珠各占一层。
        l.Spot(head+up*.19f,.76f*r,"#211f36",a,false,1.12f);
        l.Spot(head+up*.83f-x*(.16f*facing),.43f*r,c.Edge,a,false,.94f);
        Mask(l,head,1.19f*r,facing*.51f,.38f+.52f*burst,c,a);
        var crown=head+up*.61f;
        for(int j=-1;j<=1;j+=2)
        {
            var ear=head+x*(.59f*j);
            var pearl=ear-up*(.63f+.1f*Cos(t*4+j))+x*(.17f*Sin(t*5+j));
            l.Line(ear,pearl,.085f*r,light.Lit,a);
            Gloss(l,pearl,.12f*r,1.28f,light,a);
            Facet(l,crown-x*(.29f*j),crown+x*(j*1.02f)+up*.23f,up*.21f,light,a);
        }
        Facet(l,crown-up*.14f,crown+up*.81f,x*.24f,light,a);
        Gloss(l,crown,.21f*r,.92f,c,a);
        if(!far)
        {
            l.Part(Min(-.09f,p.X.y*2.21f));
            SilkArm(l,shoulder+x*(.89f*facing),wrist,r,facing,t,reach,c,a);
            Palm(l,hand,bearing,r*(.81f+.19f*burst),.88f*(1-reach),facing,light,a);
        }
        l.Part(far?.21f:-.12f);
        Gloss(l,hand,r*(.19f+.36f*burst),.96f,c,a);
        l.Part(0);
    }
}
