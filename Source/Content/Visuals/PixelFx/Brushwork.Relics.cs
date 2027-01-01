using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>器形取在役器物世界投影，御器、祭炼、破甲、修葺各有独立起落。</summary>
internal static partial class Brushwork
{
    /// <summary>环形器身的牙扣沿扁椭圆分前后，供无实体投影的传器与回音使用。</summary>
    private static void RingGear(InkLines l,Vector2 q,float r,float flat,float yaw,in Pigment c,float a,bool rear=false)
    {
        var x=Vector2.right*r;var y=Vector2.up*r*flat;
        Arc(l,q,x,y,0,6.283f,.181f*r,c,a,rear);
        for(int j=0;j<5;j++)
        {
            float t=yaw+1.257f*j;
            var v=x*Cos(t)+y*Sin(t);
            Facet(l,q+v*.79f,q+v*1.29f,(-x*Sin(t)+y*Cos(t))*.19f,c,a,rear);
        }
    }

    /// <summary>御器沿原件的长轴校正方向，斜掠时宝光从器尾掠过，暗部不变成发光贴纸。</summary>
    internal static void TurningVessel(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        Trail(l,p,2.83f*r,.19f*r,c,a,.13f);
        Shade(l,new(p.At.x,p.Ground),r,a,Max(0,p.At.y-p.Ground));
        float yaw=Atan2(p.X.y,p.X.x)+.091f*Sin(t*7);
        if(p.Token.Image!=null)
        {
            l.Picture(p.Token.Image,p.At,2.76f*r,yaw-p.Token.Angle,a,p.Behind);
            Glint(l,p.At+Ray(yaw)*r*(.89f-Repeat(t*1.21f,1)*1.58f),.33f*r,t,c,a,p.Behind);
        }
        else RingGear(l,p.At,r,.69f+.16f*Sin(t*7),t*6,c,a,p.Behind);
        Arc(l,p.At,Ray(yaw)*r*1.14f,Ray(yaw+1.57f)*r*.91f,2.47f,1.41f,.112f,c,a,p.Behind,true);
    }

    /// <summary>定坯走一遍锉痕，成器才照见宝光，温养传器时护住器灵。</summary>
    internal static void AwakeSpirit(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        var q=p.At+Vector2.left*1.29f;
        Anvil(l,q,.81f,c,a);
        var grip=q+new Vector2(-.49f,.91f);
        var tip=grip+new Vector2(1.23f,.21f+.83f*Window(t,.33f,.83f));
        if((p.Contents&(int)PracticeStep.Delivered)!=0)
        {
            Dao(l,grip,tip,.16f,.39f,a,Pigment.Steel);
            Glint(l,Vector2.Lerp(grip,tip,t),.37f,t,c,a);
        }
        else
        {
            l.Line(grip,tip,.24f,c.Mid,a);
            Blaze(l,Vector2.Lerp(grip,tip,t),Vector2.up,.49f,p.Time,Pigment.Flame,a);
            if((p.Contents&(int)PracticeStep.Effective)!=0)Pupil(l,tip,Vector2.right,.31f,1,.21f,c,a);
        }
    }

    /// <summary>磁极相对，铁屑先弯曲成线，受力者实动后才有落脚压痕。</summary>
    internal static void MagneticPull(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase;
        var q=p.At+Vector2.up*.83f;
        Arc(l,q,p.X*.71f,p.Y*.73f,.63f,5.06f,.28f,c,a);
        for(int j=-1;j<=1;j+=2)
        {
            var pole=q+p.X*.54f+p.Y*.43f*j;
            Gloss(l,pole,.21f,.89f,j<0?Pigment.Flame:c,a);
            if(p.Section.sqrMagnitude<.001f)continue;
            for(int k=0;k<9;k++)
            {
                float u=Repeat(k/9f-t*1.23f,1);
                var d=Vector2.Lerp(pole,q+p.Section,u)+p.Y*(j*Sin(PI*u)*(.73f-.51f*t));
                var axis=Turn(p.X,Cos(PI*u)*.37f*j);
                l.Line(d,d+axis*.27f,.099f,k%2==1?c.Mid:c.Fleck,a);
            }
        }
    }

    /// <summary>修器只填裂缝，不伪造一件新器；缝合线留在原折角上。</summary>
    internal static void PatchCrack(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var q=p.At+new Vector2(-1.14f,1.07f);
        var d=new Vector2(.38f,.81f);
        Facet(l,q-d,q+d,Vector2.right*.57f,Pigment.Steel,a);
        var seam=q+new Vector2(-.39f,-.24f);
        for(int j=0;j<4;j++)
        {
            var next=seam+new Vector2(.21f,j%2==0?.24f:-.15f);
            bool closed=t>(j+1)*.19f;
            l.Line(seam,next,.137f,closed?c.Lit:c.Edge,a);
            if(closed)l.Line(seam-Vector2.up*.09f,seam+Vector2.up*.09f,.067f,c.Core,a);
            seam=next;
        }
        var point=q+new Vector2(t-.41f,.23f*Sin(t*12)-.14f);
        Needle(l,point,point+new Vector2(-.31f,1.13f),.46f,c,a);
    }

    /// <summary>两只金环前后相击，环壁错开后，声波从接触处外传。</summary>
    internal static void ChimingRings(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase;
        float gap=p.ActionAge<0?1-.54f*t:.13f+.41f*Sin(PI*t);
        for(int j=-1;j<=1;j+=2)
        {
            var q=p.At+Vector2.up*(1.11f+j*gap);
            RingGear(l,q,.76f,.52f,j*p.Time*4,c,a);
        }
        if(p.ActionAge<0)return;
        float u=BeatShape.Wave(t,(p.Contents&4)!=0);
        float r=p.Scale*u;
        Arc(l,p.At,Vector2.right*r,Vector2.up*r,.19f,6.17f,.123f,c,a,true);
        for(int j=0;j<7;j++)
        {
            var x=Ray(j*.898f+p.Time);
            var q=p.At+x*r;
            l.Part(q.y-p.Ground);
            l.Line(q,q+Vector2.up*(.48f+.23f*Cos(18*t+j)),.11f,c.Core,a);
        }
    }

    /// <summary>裂兵的两只凿口沿同一手程推进。交锋换掌，贴着刃缝向外劈。</summary>
    internal static void CleaveArmour(InkLines l,in InkPose p,in Pigment c)
    {
        var q=Joint(p)+Vector2.up*.76f;var start=p.At+Vector2.up*.89f;
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var x=(q-start).normalized;
        var y=Vector2.Perpendicular(x);
        for(int j=-1;j<=1;j+=2)
        {
            var edge=q+y*j*(.09f+.39f*Sin(PI*t));
            Facet(l,start+y*.16f*j,edge,y*.23f,c,a);
            l.Line(edge-x*.43f,edge,.11f,c.Core,a);
        }
        l.Line(start-y*.51f,start+y*.51f,.123f,Pigment.Bronze.Lit,a);
    }

    /// <summary>护心镜先贴上锁骨，两侧肩甲压合，亮边随实际穿衣者转向。</summary>
    internal static void Gorget(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?.56f*p.Phase:.56f+.44f*p.Phase,a=p.Working;
        var q=p.At+Vector2.up*.91f;
        for(int j=-1;j<=1;j+=2)
        {
            var pad=q+new Vector2(j*(1.29f-.71f*t),.34f);
            Facet(l,pad-Vector2.right*.48f,pad+Vector2.right*.44f,Vector2.up*.46f,c,a);
            Facet(l,pad,pad+new Vector2(j*.37f,-.52f),Vector2.right*.26f,c,a);
        }
        Gloss(l,q,.47f*t,.92f,c,a);
        RingGear(l,q,.43f*t,.91f,4*t,Pigment.Bronze,a);
    }

    /// <summary>河心有涡，周围的刀、环、杵依次改向。不同器形在水面有独立投影。</summary>
    internal static void FloodOfSteel(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,r=p.Scale,a=p.Working;
        for(int i=0;i<9;i++)
        {
            var dir=Ray(i*.6981f+p.Time*1.73f);
            var axis=Turn(dir,-1.66f-.48f*t);
            var toe=p.At+dir*r*(.71f+.14f*Sin(3*i+t*5));
            l.Part(toe.y-p.Ground);
            Shade(l,toe,.57f,a);
            var q=toe+Vector2.up*(.51f+.13f*Cos(i+p.Time*6));
            if(i%3==0)Dao(l,q,q+axis*.93f,.14f,.43f,a,c);
            else if(i%3==1)RingGear(l,q,.39f,.61f,p.Time*3,c,a);
            else Sceptre(l,q,axis,.47f,Pigment.Bronze,a);
        }
    }

    /// <summary>藏器楼的梁上逐层挂剑。化神时两道器河绕梁而走，随末件法体散去。</summary>
    internal static void Arsenal(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        var high=p.At+Vector2.up*(2.43f*r);
        l.Part(1.15f);
        if(p.Seed>=3)Roof(l,high,r*1.84f,r*.73f,.33f,Pigment.Bronze,a);
        int n=1+2*p.Seed;
        for(int i=0;i<n;i++)
        {
            float t=i/(float)(n-1);
            var root=high+new Vector2(3.39f*(t-.5f),-.41f*Abs(2*t-1))*r;
            var tip=root+Turn(Vector2.down,.37f*Sin(3*p.Time+i))*r*(.74f+.51f*Sin(t*PI));
            Dao(l,root,tip,.093f*r,.34f,a,c);
        }
        if(p.Seed==4)for(int j=-1;j<=1;j+=2)
            RingGear(l,high+new Vector2(1.71f*j,-.76f)*r,r*.73f,.62f,j*p.Time*3,c,a);
    }
}
