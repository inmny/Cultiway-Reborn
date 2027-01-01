using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>六脉旁支。青萍托在已有的刃浪上，断线以后钩环随真实的断点收回。</summary>
internal static partial class Brushwork
{
    /// <summary>青萍照水。叶片以刃脊为梗，朝外斜翻，波走叶散。</summary>
    internal static void HiddenDuckweed(InkLines l,in InkPose p,in Pigment c)
    {
        var wave=new FrontArc(p);
        for(int i=0;i<5;i++)
        {
            float t=.21f+i*.146f;
            var q=wave.Point(t,0,.21f);
            var v=Turn(wave.Normal(t),i%2==0?1.17f:-1.32f);
            Leaf(l,q,q+v*.72f+Vector2.up*.27f,.24f,p.Time*6+i,Pigment.WildBough,p.Working);
            if(i==2)Glint(l,q,.21f,p.Time*2,c,p.Working);
        }
    }

    /// <summary>一线锁龙。锁节沿牵线相继咬住，未引出实线时只转动手中锁环。</summary>
    internal static void CoilingLock(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        int count=Clamp(CeilToInt(p.Section.magnitude*.87f),1,8);
        for(int i=0;i<count;i++)
        {
            float t=(i+.41f)/count;
            var q=s.At(t,.18f);
            var turn=Turn(s.X,.8f*Sin(s.Time*11-i));
            l.Picture(T.BondLink,q,.54f,Atan2(turn.y,turn.x),s.A,s.Behind);
            if(i+1==count)Horn(l,q,q-s.X*.59f+s.Y*.39f,s.Y*.26f,.19f,c,s.A);
        }
    }

    /// <summary>沉肩抱岳。肩后的石梁前压，发力时露出梁下的薄金楔。</summary>
    internal static void ShoulderPass(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var tip=s.Palm(p,.87f);
        var pivot=s.Point(.14f,.07f,.85f);
        var high=Vector2.up*(.29f+.27f*(1-s.T));
        for(int j=-1;j<=1;j+=2)
        {
            var from=pivot+s.Y*j*.51f;
            var to=Vector2.Lerp(tip,from,.28f)+high;
            Crag(l,from,.47f,-.6f*s.T*j,Pigment.Rock,s.A,true);
            Facet(l,from,to,s.Y*.27f+s.X*.19f,c,s.A);
            l.Line(from+s.Y*.19f,to,.083f,c.Core,s.A);
        }
    }

    /// <summary>碎岳翻江。前臂挑起时岩屑沿掌侧外旋，随收掌转落。</summary>
    internal static void SplinteredBank(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var tip=s.Palm(p);
        float turn=Sin(PI*s.T);
        for(int i=0;i<4;i++)
        {
            float spin=s.T*4.1f+1.57f*i;
            var d=Oval(spin,.62f);
            var q=tip+d*(.46f+.31f*turn);
            var above=q+Vector2.up*turn*(.47f+.13f*i);
            Crag(l,above,.19f+.047f*i,spin,c,s.A,d.y>0);
            Facet(l,q,above,d*.091f,Pigment.Glass,s.A,d.y>0);
        }
    }

    /// <summary>寂潭还响。先有弦音抵达水面，短回纹按这一拍的实际波峰开合。</summary>
    internal static void EchoPool(InkLines l,in InkPose p,in Pigment c)
    {
        var wave=new FrontArc(p);
        for(int j=1;j<=3;j++)
        {
            float t=.24f*j;
            var centre=wave.Point(t,-.13f,.14f);
            float span=.19f+.56f*Repeat(p.Phase*1.73f+.19f*j,1);
            var u=Vector2.right*span;
            Arc(l,centre,u,Vector2.up*span*.37f,j*.57f,4.97f,.093f,c,p.Working,true,true);
            l.Spot(centre+Vector2.up*(.43f-span*.37f),.117f,c.Core,p.Working);
        }
    }

    /// <summary>一弦惊破万军。音弦两端挂响铜，弦从弓形回弹，随声锋疾进。</summary>
    internal static void StringOfThunder(InkLines l,in InkPose p,in Pigment c)
    {
        var wave=new FrontArc(p);
        var low=wave.Point(.43f,0,.76f);
        var high=wave.Point(.57f,0,.76f);
        var bend=wave.Axis*(-.39f+.39f*Sin(p.Time*23));
        Strand(l,low,high,bend,.147f,p.Time*16,.097f,c.Core,p.Working);
        for(int j=0;j<=1;j++)
        {
            var q=j==0?low:high;
            l.Picture(T.WarDrum,q,.57f,Sin(12*p.Time+j)*.31f,p.Working);
            Gloss(l,q,.099f,.57f,c,p.Working);
        }
    }

    /// <summary>连环劫。活子之间的双环先松后紧。被打断的一边不能再连下一环。</summary>
    internal static void LinkedKo(InkLines l,in InkPose p,in Pigment c)
    {
        var edge=new Rim(p);
        for(int i=0;i<edge.Total;i++)
        {
            int j=(i+1)%edge.Total;
            if(!edge.Live(i)||!edge.Live(j))continue;
            var a=edge.Foot(i);
            var b=edge.Foot(j);
            for(int k=-1;k<=1;k+=2)
            {
                var knot=Vector2.Lerp(a,b,.5f+k*.047f);
                var d=(b-a).normalized;
                l.Part(knot.y-edge.At.y);
                Arc(l,knot,d*.34f,Vector2.Perpendicular(d)*(.11f+.09f*Cos(6*p.Time+i)),
                    k*1.57f,5.97f,.087f,k<0?Pigment.Bronze:c,edge.A,false,true);
            }
        }
    }

    /// <summary>落子无悔。每一侧的封签都钉在仍有实子的边沿，压印随最后一子落下。</summary>
    internal static void LastStone(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        for(int i=0;i<b.Total;i++)
        {
            if(!b.Live(i))continue;
            var q=b.Foot(i)+b.Normal(i)*.39f;
            float press=b.Press(i);
            l.Part(q.y-b.At.y);
            var toe=q+Vector2.up*(.36f-press*.21f);
            l.Picture(T.Writ,toe,.64f,-.14f+press*.17f,b.A);
            Wax(l,toe,.177f,press,Blood,b.A,i);
        }
    }

    /// <summary>红绡斜剪。两条斜绢交剪成锋，退去时只留朝下的窄面。</summary>
    internal static void SilkScissors(InkLines l,in InkPose p,in Pigment c)
    {
        var wave=new FrontArc(p);
        for(int j=-1;j<=1;j+=2)
        {
            float v=.5f+.14f*j;
            var q=wave.Point(v,-.27f,.51f+.26f*j);
            var end=wave.Point(1-v,.03f,.63f-.31f*j);
            Selvedge(l,q,end,wave.Axis*j*.39f,4.81f,p.Time*7,.167f,c,p.Working,j>0);
        }
    }

    /// <summary>采血种莲。收不到血时壳口合拢，实收才随回流抬起莲心。</summary>
    internal static void LotusSeed(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        float take=Clamp01(p.Extrusion.y);
        var seed=s.At(.13f+.37f*(1-take),.29f);
        for(int j=-1;j<=1;j+=2)
        {
            var lip=seed+s.Y*j*(.23f+.39f*take)+Vector2.up*(.62f-.33f*take);
            l.Between(T.BloodPetal,seed,lip,.36f,s.A,0,j<0);
        }
        if(take>0)l.Picture(T.RedPearl,seed+Vector2.up*.43f*take,.39f,0,s.A*take);
    }

    /// <summary>暗引焰心。由喉部向前翻出暗红灯芯，回收从已连上的位置起步。</summary>
    internal static void HiddenWick(InkLines l,in InkPose p,in Pigment c)
    {
        var s=new Accent(p);
        var lip=s.At(.06f);
        var probe=s.At(.36f+.29f*Sin(s.T*PI));
        for(int j=-1;j<=1;j+=2)
            Spine(l,lip,probe,s.Y*j*(.33f+.073f*Sin(s.Time*14)),.127f,Pigment.Moon,s.A,j>0);
        l.Between(T.Cinder,probe,lip,.32f,s.A,0,false);
    }

    /// <summary>群星归渊。沿向心波排布星芒，余迹朝向尚未走过的星空。</summary>
    internal static void StarInlet(InkLines l,in InkPose p,in Pigment c)
    {
        var f=new FrontArc(p);
        for(int i=1;i<=5;i++)
        {
            float v=i/6f;
            var q=f.Point(v);
            var tail=q+Turn(f.Normal(v),Sin(9*p.Time+i)*.47f)*.95f;
            Facet(l,q,tail,Vector2.Perpendicular(f.Normal(v))*.16f,c,p.Working);
            Glint(l,q,.17f+.11f*Sin(p.Time*9+i),-p.Time*3,Pigment.Bronze,p.Working);
        }
    }
}
