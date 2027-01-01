using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>角的受力从颈根向角尖传递。顶起、破障、横勾与引雷都使用实际接触端。</summary>
internal static partial class Brushwork
{
    /// <summary>沿真实起止点放电。相位以本场短帧为准，主弧拐点少，末梢的分叉更细。</summary>
    private static void Discharge(InkLines l,Vector2 from,Vector2 to,float width,float time,
        float strength,in Pigment c,float a,bool back=false)
    {
        var delta=to-from;
        var side=Vector2.Perpendicular(delta.normalized);
        int n=Clamp(CeilToInt(delta.magnitude*2.1f),3,l.Detail>.41f?16:9);
        float phase=Floor(time*18);
        var prev=from;
        for(int j=1;j<=n;j++)
        {
            float f=j/(float)n;
            var q=from+delta*f+side*(Sin(j*7.61f+phase*2.3f)*Sin(PI*f)*strength);
            l.Line(prev,q,width*2.21f,c.Mid,a*.69f,back);
            l.Line(prev,q,width,c.Core,a,back);
            if(j%4==2&&l.Detail>.3f)
            {
                var d=Turn(side,Sin(phase+j))*(strength*1.39f*(j%8==2?1:-1));
                var spur=q+d;
                l.Line(q,spur,width*.81f,c.Lit,a,back);
                l.Line(spur,spur+d*.41f+delta*.047f,width*.57f,c.Fleck,a,back);
            }
            prev=q;
        }
    }

    /// <summary>弯角根宽端锐，根部的横纹紧，根部与角尖各有确定方向。</summary>
    private static void Horn(InkLines l,Vector2 baseAt,Vector2 tip,Vector2 bend,float r,in Pigment c,float a)
    {
        Spine(l,baseAt,tip,bend,r,c,a);
        var axis=tip-baseAt;
        for(int j=0;j<4;j++)
        {
            float t=.071f+j*.12f;
            var q=baseAt+axis*t+bend*(4*t*(1-t));
            var n=Vector2.Perpendicular((axis+bend*(4-8*t)).normalized)*r*(1-t*t);
            l.Line(q-n,q+n,.066f,j%2==0?c.Edge:c.Lit,a);
        }
    }

    /// <summary>角雷先在两角之间引发火花，探到实体后才把雷线搭上前方通路。</summary>
    internal static void AntlerArc(InkLines l,in InkPose p,in Pigment c)
    {
        float r=(p.Contents&1)==0?.81f:1.19f,a=p.Working;
        var q=p.At+Vector2.up*1.37f;
        Antlers(l,q,Vector2.up,r,p.Phase,c,a);
        var top=q+Vector2.up*r;
        var x=Vector2.right*r*.97f;
        Discharge(l,top-x,top+x,.097f,p.Time,.16f,c,a);
        if(p.Section.sqrMagnitude<.001f)return;
        var end=p.At+p.Section+Vector2.up*.79f;
        Discharge(l,top,end,.119f,p.Time,.33f,c,a);
        Glint(l,end,.34f,7*p.Time,c,a);
    }

    /// <summary>冲撞放低颈根，双角向前推出。前冲的实际脚步与背后的尘土共用一条轨迹。</summary>
    internal static void HeadLong(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        var q=p.At+Vector2.up*(1.19f-.47f*Sin(t*PI));
        l.Picture(T.MineralBrow,q,1.13f,.11f*Sin(t*PI),a);
        for(int j=-1;j<=1;j+=2)
        {
            var d=p.Y*.39f*j;
            Horn(l,q+d,q+p.X*1.36f+d*1.19f,p.Y*.21f*j,.17f,c,a);
        }
        Trail(l,p,3.77f,.31f,Pigment.Rock,a*.63f,.26f);
    }

    /// <summary>破障以角根为支点，一枚厚角抵到实挡点就停。敌方阵边的撕开另等交锋回执。</summary>
    internal static void GoringHorn(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase;
        var q=p.At+Vector2.up*.81f;
        var tip=p.Section.sqrMagnitude>.001f?q+p.Section:q+p.X*(.53f+.53f*t);
        var root=q-p.X*.29f;
        Horn(l,root,tip,Vector2.down*.19f,.31f,c,a);
        Gloss(l,root,.34f,.81f,Pigment.Rock,a);
        for(int j=-1;j<=1;j+=2)
            Spine(l,root+p.Y*j*.31f,Vector2.Lerp(root,tip,.69f),p.Y*j*.31f,.123f,c,a);
    }

    /// <summary>挑角从低处抬头，顶点沿真手程走，起飞判定成功后才扬起脚下尘烟。</summary>
    internal static void LiftingHorn(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        float lift=Window(t,.29f,.57f)*(1-Window(t,.67f,.96f));
        var root=p.At+Vector2.up*(.61f+.69f*lift);
        var tip=Joint(p)+Vector2.up*(.24f+1.37f*lift);
        l.Part(tip.y-p.Ground-.24f-1.37f*lift);
        Horn(l,root,tip,Vector2.down*.39f,.27f,c,a);
        var spur=Vector2.Lerp(root,tip,.63f);
        Horn(l,spur,spur+Vector2.up*.54f+p.X*.19f,-p.X*.11f,.117f,c,a);
        Gloss(l,root,.27f,.81f,c,a);
    }

    /// <summary>疾走双角拉出低伏的平行气痕，末梢的电丝分叉沿已走之路熄灭。</summary>
    internal static void HornRun(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Phase,a=p.Working;
        for(int j=-1;j<=1;j+=2)
        {
            var q=p.At+p.Y*.39f*j+Vector2.up*.91f;
            var tip=q+p.X*1.11f+Vector2.up*(.34f-.31f*t);
            Horn(l,q,tip,p.Y*j*.23f,.17f,c,a);
            if(p.Path==null)continue;
            var step=p.Path.Behind(2.14f,out float rest);
            if(rest>0)continue;
            Discharge(l,q,InkPose.Project(step)+p.Y*j*.31f,.061f,p.Time,.13f,c,.69f*a);
        }
    }

    /// <summary>钩角侧挑，弧线的凹口朝向被勾的一侧，触点沿横摆曲线回带。</summary>
    internal static void TineHook(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working;
        var q=p.At+Vector2.up*.91f;
        var end=Joint(p)+Vector2.up*.79f;
        var y=Vector2.Perpendicular((end-q).normalized);
        int side=((int)p.Extrusion.x&1)==0?1:-1;
        Horn(l,q,end,y*side*.73f,.26f,c,a);
        Horn(l,Vector2.Lerp(q,end,.53f)+y*side*.63f,end-p.X*.37f,
            p.X*.21f,.11f,Pigment.Bronze,a);
        l.Line(q,end,.057f,c.Fleck,.61f*a);
    }

    /// <summary>踞地把两角支在足前，角根向外分，脚垫只压在本人脚下。</summary>
    internal static void BracedHead(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?.37f*p.Phase:.37f+.63f*p.Phase;
        for(int j=-1;j<=1;j+=2)
        {
            var root=p.At+new Vector2(.31f*j,1.43f-.31f*t);
            var toe=p.At+new Vector2(j*.93f,.73f*(1-t));
            l.Part(-.21f);
            Horn(l,root,toe,Vector2.right*j*.36f,.23f,c,p.Working);
            l.Spot(toe,.36f,c.Edge,p.Working*t,true,.39f);
        }
    }

    /// <summary>崩岳按阵拍顶出四道土脊，各脊由角根往尖端掀土。</summary>
    internal static void EarthTines(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Phase,a=p.Working;
        for(int j=0;j<4;j++)
        {
            float angle=j*1.571f+.47f;
            var d=Ray(angle);
            float span=FloorSpan(p.Path,angle,r);
            if(span<.47f)continue;
            float u=Window(p.Extrusion.x+t,j+.13f,j+1);
            var root=p.At+d*span*.69f;
            var tip=root-d*span*.31f*u+Vector2.up*(u*r*.71f);
            l.Part(root.y-p.Ground);
            l.Picture(T.Crag,root,span*.47f,0,a);
            if(u<=.03f)continue;
            Horn(l,root,tip,d*span*.29f,.29f,c,a);
            Fracture(l,root,.71f,u,Pigment.Rock,a,j);
        }
    }

    /// <summary>撼天神角从额边引出双岭，霆光沿角枝反复交汇，额骨留出兽首的阴面。</summary>
    internal static void TwinSummits(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var q=p.At+Vector2.up*1.68f*r;
        l.Part(1);
        if(p.Seed==1)
        {
            var end=q+Turn(Vector2.up,.23f*Sin(p.Time*6))*r*1.43f;
            Horn(l,q,end,Vector2.left*.37f*r,.23f*r,c,a);
            Gloss(l,end,.14f*r,.81f,Pigment.Arc,a);
            return;
        }
        if(p.Seed>=3)l.Picture(T.MineralBrow,q,r*1.61f,0,a);
        Antlers(l,q,Vector2.up,r*(.69f+.21f*p.Seed),p.Phase,c,a);
        if(p.Seed==4)
        {
            for(int j=-1;j<=1;j+=2)
            {
                var x=Vector2.right*j*r;
                var tip=q+Vector2.up*1.97f*r+x*1.61f;
                Horn(l,q+x*.41f,tip,x*.63f,.24f*r,Pigment.Rock,a);
                Discharge(l,tip,q+Vector2.up*1.93f*r,.11f,p.Time,.31f,c,a);
            }
        }
    }
}
