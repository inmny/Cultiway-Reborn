using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>步、笠、路。落脚处优先保留尘与水，长路只使用实际移动和交割两端。</summary>
internal static partial class Brushwork
{
    /// <summary>笠顶朝上，边沿压暗。走过的方向由下方的两条飘带指出。</summary>
    private static void Hat(InkLines l,Vector2 at,Vector2 face,float r,float t,in Pigment c,float a)
    {
        var peak=at+Vector2.up*(.51f*r);
        var rim=Vector2.right*r;
        l.Spot(at,r,c.Edge,a,false,.33f);
        l.Face(at-rim,at+rim,peak,c.Mid,a);
        l.Face(at-rim,peak,at-Vector2.up*(.21f*r),c.Lit,a);
        for(int i=-2;i<=2;i++)
            l.Line(peak,at+rim*(.36f*i)-Vector2.up*(.14f*r),.054f,c.Base,a);
        l.Line(at-rim,at+rim,.081f,c.Fleck,a);
        for(int j=-1;j<=1;j+=2)
        {
            var side=at+rim*(j*.31f);
            Strand(l,side,side-face*r*.74f-Vector2.up*r*.68f,Vector2.right*(j*.17f),.086f,t*11,.077f,c.Base,a);
        }
    }

    /// <summary>路石以外缘、踏面和朝下的断口拼成。石缝可以藏金线，朝任一方向都能看清脚下的宽窄。</summary>
    private static void Paving(InkLines l,Vector2 foot,Vector2 forward,float length,float width,
        float lift,float light,in Pigment c,float a,bool behind=false)
    {
        var side=Vector2.Perpendicular(forward);
        var x=forward*length;
        var y=side*width;
        var high=Vector2.up*lift;
        Slab(l,foot,x,y,high,c,a,behind);
        if(light<=0||l.Detail<.23f)return;
        var centre=foot+high;
        l.Line(centre-x*.94f,centre+y*.27f,.068f,c.Fleck,a*light,behind);
        l.Line(centre+y*.27f,centre+x*.91f-y*.11f,.076f,c.Core,a*light,behind);
    }

    /// <summary>探杖先点地，石脉从手边露出朝向真实触点的金线。上一股劲过去，石肩随之低伏。</summary>
    internal static void TerrainSound(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working;
        var facing=p.X;
        float tap=p.ActionAge<0?0:Window(p.Phase,0,.21f);
        var staff=p.At+facing*.49f;
        var tip=staff+Vector2.up*(1.33f+.12f*(1-tap))-facing*(.41f-.37f*tap);
        l.Line(staff,tip,.164f,c.Edge,a);
        l.Line(staff+Vector2.up*.16f,tip,.073f,c.Lit,a);
        Gloss(l,tip,.18f,1,c,a);
        if(p.ActionAge<0||p.Section.sqrMagnitude<.01f)return;
        float distance=p.Section.magnitude;
        var axis=p.Section/distance;
        var side=Vector2.Perpendicular(axis);
        float span=Min(.32f,Max(.13f,p.Scale*.12f));
        int n=Clamp(CeilToInt(distance*1.49f),2,23);
        for(int j=0;j<n;j++)
        {
            float u=(j+.5f)/n;
            float crest=Max(0,1-Abs(u-p.Phase*1.31f)*3.7f);
            float kink=Sin(j*4.32f+.34f)*.87f;
            var toe=p.At+p.Section*u;
            var stone=toe+side*(kink*.27f*span);
            l.Part(stone.y-p.Ground);
            Paving(l,stone,Turn(axis,kink*.16f),.412f*distance/n,span*(.81f+.17f*kink+.37f*crest),
                .08f+.19f*crest,.43f+.55f*crest,c,a*.84f);
            if(j%3==1&&l.Detail>.46f)
                l.Picture(T.Crag,toe-side*span,.15f+.24f*crest,kink,a*.74f);
        }
    }

    /// <summary>缩地从紧压的三道褶皱展开，褶端只留在脚跟后。</summary>
    internal static void FoldPath(InkLines l,in InkPose p,in Pigment c)
    {
        Trail(l,p,4.51f,.147f,c,p.Working);
        for(int i=0;i<3;i++)
        {
            float gap=.19f+(p.ActionAge<0?.28f*(1-p.Phase):p.Phase*.46f);
            var toe=p.At-p.X*(gap*i);
            l.Line(toe-p.Y*.48f,toe+p.Y*.48f,.13f,c.Base,p.Working,true);
            l.Line(toe-p.Y*.36f,toe-p.X*.34f,.072f,c.Core,p.Working,true);
        }
    }

    /// <summary>足下双纹一前一后，不给尚未踩到的地方加水迹。</summary>
    internal static void PondSteps(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge<0)return;
        var at=new Vector2(p.At.x,p.Ground);
        for(int i=0;i<2;i++)
        {
            float r=Repeat(p.Time*2.34f+i*.5f,1);
            Arc(l,at-p.X*r*.61f,Vector2.right*r*.66f,Vector2.up*r*.42f,p.Time,5.37f,.096f,c,p.Working*(1-r),true);
        }
    }

    /// <summary>保留已有岩顶和山脚的立体画稿，山脊滑下的碎石分别有落脚线。</summary>
    internal static void RidgeSlip(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=-1;j<=1;j+=2)
        for(int i=0;i<3;i++)
        {
            float q=Repeat(p.Time*1.72f+.31f*i+j*.19f,1);
            var toe=new Vector2(p.At.x,p.Ground)+p.Y*(j*(.31f+.59f*q));
            var at=toe+Vector2.up*(1-q)*(1.12f+p.Extrusion.y*.61f);
            l.Part(toe.y-p.Ground);
            Facet(l,at,at+Vector2.up*.28f,p.X*.114f,c,p.Working*(1-q));
            Shade(l,toe,.21f,p.Working);
        }
    }

    /// <summary>循迹时每顶斗笠各沿来时实路投影。</summary>
    internal static void ReedHat(InkLines l,in InkPose p,in Pigment c)
    {
        Hat(l,p.At,p.X,p.Scale*1.31f,p.Time,c,p.Working);
        Trail(l,p,p.Scale*1.67f,.096f,c,p.Working,.12f);
        Shade(l,new(p.At.x,p.Ground),p.Scale,p.Working);
    }

    /// <summary>渡海长风顺两侧掠过，船尾弧线依真实高度离开地面。</summary>
    internal static void FerryWind(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=-1;j<=1;j+=2)
        {
            var root=p.At+p.Y*(j*.49f);
            Strand(l,root,root-p.X*1.38f,p.Y*(j*.33f),.077f,p.Time*11,.119f,c.Lit,p.Working);
        }
    }

    /// <summary>本人已抵达旧营地才见来路收短。未成行时不绘制迁移。</summary>
    internal static void BackToCamp(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.ActionAge<0){Hat(l,p.At+Vector2.up*1.19f,p.X,.51f,p.Time,c,p.Working);return;}
        var end=p.At+p.Section;
        var foot=Vector2.Lerp(p.At,end,p.Phase);
        l.Line(foot,end,.083f,c.Fleck,p.Working,true);
        l.Part(foot.y-p.Ground);
        Hat(l,foot+Vector2.up*.83f,p.X,.54f,p.Time,c,p.Working*.69f);
        Shade(l,foot,.61f,p.Working);
    }

    /// <summary>四处旅痕先露杖影，随着每一拍的落印逐一揭笠。</summary>
    internal static void Milestones(InkLines l,in InkPose p,in Pigment c)
    {
        for(int j=0;j<4;j++)
        {
            var d=Ray((j+.5f)*PI*.5f);
            var toe=p.At+d*p.Scale*.83f;
            Shade(l,toe,.49f,p.Working);
            if(j>=p.Extrusion.x)continue;
            var tip=toe+Vector2.up*.94f+d*.14f;
            l.Part(toe.y-p.Ground);
            l.Line(toe,tip,.12f,c.Base,p.Working);
            Hat(l,tip,d,.58f,p.Time+j,c,p.Working);
        }
    }

    /// <summary>一程行卷。前后两柄卷轴之间铺地，疏峰分出近远，水色从崖根绕过去。</summary>
    private static void PilgrimMap(InkLines l,Vector2 foot,float spread,float t,float open,float a)
    {
        var x=new Vector2(1,.108f)*spread;
        var h=new Vector2(-.33f,.89f)*Min(1.26f,spread);
        Scroll(l,foot-h*.37f,x,h,.147f,.094f*Sin(t*3.4f),a,true);
        for(int j=-1;j<=1;j+=2)
        {
            float lift=.81f+.19f*Sin(t*1.97f-.67f*j);
            var peak=foot+x*(.63f*j)+h*(.41f-j*.19f);
            PaintedHill(l,peak,Min(1.23f,spread*.65f)*lift*open,t,a,j>0?2:1,true);
        }
        Strand(l,foot-x*.86f+h*.24f,foot+x*.76f-h*.19f,-h*.49f,.083f,t*2,.069f,"#489998",a,true);
    }

    /// <summary>发足、踏实、倚杖。前脚先着地，腰带和后襟慢半拍才荡回来。</summary>
    private static void Wayfarer(InkLines l,Vector2 sole,Vector2 face,float height,float step,float t,
        in Pigment c,float a)
    {
        float stride=Sin(step);
        var h=Vector2.up*height;
        var lift=h*(.031f+.06f*Abs(stride));
        var lean=face*(.046f*height*stride);
        var person=sole+lift+lean;
        var waist=person+h*.31f;
        for(int j=-1;j<=1;j+=2)
        {
            var heel=sole+face*(j*.19f*height*stride)+h*(.083f*Max(0,j*Cos(step)));
            l.Line(heel,waist,.098f*height,c.Edge,a);
            l.Line(heel,heel+face*(.113f*height),.08f*height,c.Base,a);
        }
        var staff=sole+face*(height*(.39f+.13f*stride));
        var head=staff+h*(.94f+.087f*Max(0,-stride))-face*(.116f*height);
        l.Line(staff,head,.137f,c.Edge,a);
        l.Line(staff+h*.13f,head,.064f,Pigment.Bronze.Lit,a);
        Gloss(l,head,.085f*height,1,Pigment.Bronze,a);
        Robe(l,person+h*.09f,face,height*.87f,.51f*Sin(step-.42f),-.43f*stride,c,a);
        var shoulder=person+h*.64f;
        l.Line(shoulder,Vector2.Lerp(staff,head,.61f),.111f*height,c.Mid,a);
        Hat(l,person+h*.945f,face,height*.486f,t,Pigment.Bronze,a);
    }

    /// <summary>驿旗、山水行卷和行脚人依次入画。最后一程两端山关相错，栈道折到旅人足下。</summary>
    internal static void ReturningPeak(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Time;
        float pace=Window(p.Phase,.035f,.91f);
        var face=p.X;
        float reach=Min(1.56f,Max(.78f,p.Scale));
        var away=Vector2.up*(1.22f+.073f*Sin(t*3.1f));
        var toe=p.At+away;
        l.Part(away.y);
        if(p.Seed==1)
        {
            var top=toe+Vector2.up*1.04f;
            l.Line(toe,top,.103f,c.Edge,a,true);
            Drape(l,top,-face*.93f,Vector2.down*.62f,.17f,t,Pigment.Flame,a,1,true);
            Hat(l,top+Vector2.up*.12f,face,.61f,t,c,a);
            return;
        }

        float settle=Window(t,0,.4f);
        float spread=reach*(.67f+.65f*settle);
        PilgrimMap(l,toe,spread,t,.41f+.59f*settle,a*.91f);
        if(p.Seed==2)
        {
            Hat(l,toe+Vector2.up*(.79f+.15f*Sin(t*4)),face,.72f,t,c,a);
            return;
        }
        float gait=pace*PI*2;
        if(p.Seed==3)
        {
            Wayfarer(l,toe+face*((pace-.5f)*.59f),face,1.62f,gait,t,c,a);
            return;
        }

        var ridge=new Vector2(face.x<0?-1:1,.16f);
        float folding=Sin(PI*pace);
        float span=(1.63f-.49f*folding)*spread;
        for(int j=-1;j<=1;j+=2)
        {
            var peak=toe+ridge*(span*j)+Vector2.up*(.37f+.21f*j);
            l.Part(peak.y-p.At.y);
            PaintedHill(l,peak,reach*(1.07f+.21f*j)*(.41f+.59f*settle),t,a,j>0?3:0,true);
        }
        var stepAxis=ridge.normalized;
        for(int i=-4;i<=4;i++)
        {
            float q=i*.217f;
            var at=toe+ridge*(span*q)+Vector2.up*((1-q*q)*(.81f+.42f*folding));
            l.Part(at.y-p.At.y);
            float light=Clamp01(1-Abs(q-(pace-.5f)*1.72f)*4);
            Paving(l,at,stepAxis,span*.096f,.24f*reach,.08f+.11f*light,light,c,a);
        }
        var path=toe+Vector2.up*(.92f+.42f*folding)+ridge*(span*(pace-.5f)*.79f);
        l.Part(path.y-p.At.y);
        Wayfarer(l,path,face,1.51f*reach,gait+PI*.29f,t,c,a);
    }
}
