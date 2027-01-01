using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>地师罗盘先转向实测点，截脉、疏浚和换土各以实际作用地点为准。</summary>
internal static partial class Brushwork
{
    /// <summary>罗经外圈贴地，内盘的方位从地面轴投影。实针转向测到的那块地。</summary>
    private static void LuoPan(InkLines l,Vector2 toe,float r,Vector2 direction,float wobble,
        in Pigment c,float a,bool rear=false)
    {
        float bearing=Atan2(direction.y,direction.x)+wobble;
        l.Spot(toe-Vector2.up*.14f*r,r,c.Edge,a,rear,.69f);
        l.Spot(toe,r,c.Mid,a,rear,.69f);
        l.Spot(toe,r*.89f,c.Base,a,rear,.69f);
        int n=l.Detail<.41f?8:16;
        for(int i=0;i<n;i++)
        {
            float t=2*PI*i/n;
            var d=Oval(t,.69f)*r;
            l.Line(toe+d*.91f,toe+d*(i%2==1?.77f:.66f),.077f,i%2==0?c.Core:c.Lit,a,rear);
        }
        var x=Oval(bearing,.69f);var y=Oval(bearing+1.57f,.69f);
        Facet(l,toe-x*r*.67f,toe+x*r*.69f,y*r*.159f,Pigment.Flame,a,rear);
        Gloss(l,toe,.147f*r,.71f,c,a,rear);
    }

    /// <summary>寻龙以砂石逐节起伏，首端两根须指向前路，背上的沙岭跟着过弯。</summary>
    internal static void HillBack(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        Trail(l,p,r*5.79f,.21f*r,Pigment.Rock,a,.24f);
        if(p.Path!=null)
        {
            for(int j=0;j<6;j++)
            {
                var foot=p.Path.Behind((j*.81f+.51f)*r,out float rest);
                if(rest>0)break;
                var q=InkPose.Project(foot)+Vector2.up*(.13f*Sin(9*p.Time-j));
                l.Part(foot.y-p.Ground);
                l.Picture(T.Crag,q,r*(1.14f-.107f*j),.04f*Sin(p.Time*7+j),a,p.Behind);
            }
        }
        l.Part(0);
        Antlers(l,p.At,-p.X,.68f*r,.71f,c,a,p.Behind);
        Facet(l,p.At-p.X*r*.69f,p.At+p.X*r*.91f,p.Y*.51f,c,a,p.Behind);
        for(int j=-1;j<=1;j+=2)
            Strand(l,p.At,p.At-p.X*r*.91f+p.Y*j,p.Y*.36f*j,.094f,p.Time,.067f,c.Fleck,a,p.Behind);
    }

    /// <summary>望地在四邻试针，止于真正写入手册的穴位。</summary>
    internal static void SurveyBowl(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var dir=t>0?Push(p):p.X;
        LuoPan(l,p.At+Vector2.up*.71f,.89f,dir,7*(1-Window(t,.04f,.64f)),c,a);
        for(int i=0;i<4;i++)
        {
            var edge=p.At+Ray(PI*i*.5f);
            l.Spot(edge,.13f,c.Lit,a*(1-t),true);
        }
        if(t>0)
        {
            var q=p.At+p.Section;
            l.Part(p.Section.y);
            Needle(l,q,q+Vector2.up*(.61f+.37f*Sin(PI*t)),.39f,c,a);
            Glint(l,q,.43f*t,t,c,a,true);
        }
    }

    /// <summary>复勘无效时罗针回摆。只有手册记了实效，才沿两处实测点出现灵流。</summary>
    internal static void OpenVein(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        bool moved=(p.Contents&(int)PracticeStep.Effective)!=0;
        var q=p.At+(t>0?p.Section:Vector2.zero);
        l.Part(q.y-p.Ground);
        LuoPan(l,q,.69f,-p.X,moved?.07f:Sin(t*12),c,a,true);
        if(!moved)return;
        for(int j=-1;j<=1;j+=2)
        {
            var bend=p.Y*(.26f*j);
            Strand(l,q,p.At,bend,.061f,p.Time,.112f,c.Lit,a,true);
            Drop(l,q,p.At,bend,t,.147f,c,a);
        }
    }

    /// <summary>截脉金针以三齿错位入地。脉节确实受阻时才会留下干涸痕。</summary>
    internal static void EarthStiletto(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        Trail(l,p,1.61f*r,.119f,c,a);
        for(int i=-1;i<=1;i++)
        {
            var shift=p.Y*.37f*i;
            var q=p.At+shift;
            Needle(l,q+p.X*r*(.89f-.34f*Abs(i)),q-p.X*r*1.11f,.71f*r,c,a,p.Behind);
        }
        l.Line(p.At-p.Y*.57f,p.At+p.Y*.57f,.14f,c.Base,a,p.Behind);
        Shade(l,new(p.At.x,p.Ground),r,a);
    }

    /// <summary>镇山依重岩实厚取肩、崖、松梢与落影，山脚另嵌分金针。</summary>
    internal static void FoldPeak(InkLines l,in InkPose p,in Pigment c)
    {
        StoneInk.Summit(l,p,c);
        l.Part(0);
        var toe=new Vector2(p.At.x,p.Ground);
        LuoPan(l,toe,p.Scale*.81f,p.X,1-p.Phase,Pigment.Bronze,p.Working,true);
        for(int j=-1;j<=1;j+=2)
        {
            var q=p.At+p.Y*.63f*j;
            Needle(l,q-Vector2.up*.41f,q+Vector2.up*.31f,.24f,Pigment.Bronze,p.Working,p.Behind);
        }
    }

    /// <summary>引泉以真实换土两端为准。旧浅水在后，新泉眼在前，水痕只贴地。</summary>
    internal static void Runlet(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        if(t==0){LuoPan(l,p.At,.57f,p.X,.23f,c,a,true);return;}
        var spring=p.At;
        var finish=p.At+p.Section;
        var q=Vector2.Lerp(spring,finish,Window(t,.03f,.71f));
        for(int j=-1;j<=1;j+=2)
        {
            var y=p.Y*.13f*j;
            Strand(l,spring+y,q+y,p.Y*.17f,.083f,p.Time,.17f,j>0?c.Lit:c.Base,a,true);
        }
        if(t>.31f)
        {
            for(int j=-1;j<=1;j+=2)
            {
                float splash=Window(t,.31f,.89f);
                var end=finish+Vector2.right*(j*.71f);
                Drop(l,finish,end,Vector2.up*.81f,splash,.16f,c,a);
                Arc(l,finish,Vector2.right*splash,Vector2.up*.49f*splash,j,j*2.21f,.113f,c,a,true,true);
            }
        }
    }

    /// <summary>两块不同土层同时翻身。上层草皮和下层深土在交错点各留一道纵深。</summary>
    internal static void TwinClods(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:Window(p.Phase,.07f,.79f);
        if(p.ActionAge<0){LuoPan(l,p.At,.71f,p.X,p.Time,c,a,true);return;}
        for(int j=0;j<2;j++)
        {
            float angle=t*PI;
            var toe=p.At+p.Section*(j==0?1-t:t)+p.Y*((j-.51f)*Sin(angle));
            var x=p.X*.46f;var z=p.Y*(.31f+.14f*Abs(Cos(angle)));
            l.Part(toe.y-p.Ground);
            var q=toe+Vector2.up*(Sin(angle)*(.61f+.49f*j));
            var h=Vector2.up*(.17f+.29f*j);
            Shade(l,toe,.67f,a);
            Slab(l,q,x,z,h,c,a);
            Slab(l,q+h,x,z,Vector2.up*.073f,Pigment.Spirit,a*.69f);
        }
    }

    /// <summary>四枚分金定穴。钉脚与挡面共用同一位置，断后只保留剩下的边。</summary>
    internal static void FourBearings(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        LuoPan(l,p.At,b.Size*1.17f,p.X,b.T*.57f,c,b.A,true);
        for(int i=0;i<b.Total;i++)
        {
            if(!b.Live(i))continue;
            var q=b.Foot(i);
            l.Part(q.y-p.Ground);
            b.Edge(l,i,c.Lit);
            var sharp=q+Vector2.up*(1.43f-b.Press(i)*.41f);
            Spine(l,sharp,q,Vector2.zero,.16f,c,b.A);
            RingGear(l,sharp,.37f,.61f,p.Time,c,b.A);
            l.Line(p.At,q,.076f,c.Fleck,b.A*.81f,true);
        }
    }

    /// <summary>五岭以不同的石肩起伏，龙首、两鬓与逆脊压在山外，山谷之间穿一条水路。</summary>
    internal static void SleepingRidge(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var q=p.At+Vector2.up*1.29f*r;
        int n=p.Seed>2?5:p.Seed==2?3:1;
        for(int j=0;j<n;j++)
        {
            float x=(j-(n-1)*.5f)*.87f;
            var d=new Vector2(x,.41f+.29f*Cos(x*3))*r;
            l.Part(d.y);
            PaintedHill(l,q+d,r*(1.71f-.41f*Abs(x)),p.Time,a,j);
        }
        if(p.Seed==4)
        {
            var head=q+new Vector2(r*Sin(.71f*p.Time),.17f*r);
            Antlers(l,head,Vector2.up,r,.71f,Pigment.Bronze,a);
            l.Picture(T.MineralBrow,head,r*1.27f,.031f*Sin(p.Time*3),a);
            for(int j=-1;j<=1;j+=2)
                Strand(l,head,head+new Vector2(1.57f*j,-.41f)*r,Vector2.up*r*.41f,.121f,p.Time,.086f,c.Fleck,a);
        }
    }

    internal static void DrySpring(InkLines l,in InkPose p,in Pigment c)
    {
        var q=p.At+Vector2.up*.23f;
        Fracture(l,q,.97f,p.Phase,c,1-p.Phase);
        l.Spot(p.At,.31f,c.Edge,1-p.Phase,true,.71f);
    }
}
