using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>酒线沿原路燃起，醉拳的拳面由同一段真实手程决定。酒劲与护持不从画面倒推。</summary>
internal static partial class Brushwork
{
    /// <summary>陶坛有边口、双耳、封泥和垂绳。坛底随倾角抬起，酒线始终从口沿出来。</summary>
    private static Vector2 WineJar(InkLines l,Vector2 q,float r,float angle,float sealedTop,
        in Pigment c,float a,bool behind=false)
    {
        var up=Turn(Vector2.up,-angle)*r;var side=Vector2.Perpendicular(up);
        var neck=q+up*.76f;
        for(int j=-1;j<=1;j+=2)
        {
            var handle=q+side*(.64f*j)+up*.34f;
            Arc(l,handle,side*.23f,up*.24f,.13f,6.04f,.091f,c,a,behind);
        }
        Gloss(l,q,r*.76f,1.09f,Pigment.Rock,a,behind);
        l.Line(neck-side*.39f,neck+side*.39f,r*.23f,c.Base,a,behind);
        l.Line(neck+up*.069f-side*.34f,neck+up*.069f+side*.34f,.089f,c.Lit,a,behind);
        var label=q-up*.073f;
        Facet(l,label-up*.47f,label+up*.51f,side*.51f,Pigment.Flame,a,behind);
        Inscribe(l,label,-side*.31f,up*.31f,1,c.Edge,a,behind,3);
        if(sealedTop>0)Gloss(l,neck+up*.16f,.31f*r*sealedTop,.63f,c,a,behind);
        return neck;
    }

    /// <summary>酒箭前端圆润，后段的酒线在转弯处收细断珠。</summary>
    internal static void ClaretJet(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working,t=p.Time;
        if(p.ActionAge<0)
        {
            var lip=WineJar(l,p.At+Vector2.left*r,r,p.Phase*1.67f,1-p.Phase,c,a,p.Behind);
            Strand(l,lip,p.At,Vector2.up*r*.41f,.064f,t,.129f,c.Lit,a,p.Behind);
            return;
        }
        Trail(l,p,r*4.86f,.47f*r,c,a,.19f);
        var tip=p.At+p.X*r*.76f;
        Spine(l,tip,p.At-p.X*1.21f*r,p.Y*(.14f*Sin(t*13)),r*.31f,c,a,p.Behind,.21f);
        Gloss(l,tip,r*.34f,.87f,c,a,p.Behind);
        for(int j=-1;j<=1;j+=2)
            l.Spot(p.At-p.X*r*.81f+p.Y*j*.41f,.113f,c.Core,a,p.Behind);
    }

    /// <summary>醉步由实际醉意决定偏摆，只沿已经走过的脚印留酒滴，酒壶慢半拍摆回腰间。</summary>
    internal static void Stumble(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Time;
        var hand=p.At+new Vector2(-.83f,.64f);
        WineJar(l,hand,.58f,.54f*Sin(9*t-.71f),.89f,c,a);
        if(p.Path==null)return;
        for(int j=0;j<6;j++)
        {
            var step=p.Path.Behind(.93f*j,out float rest);
            if(rest>0)break;
            var q=(Vector2)step+p.Y*(j%2==0?.23f:-.24f);
            l.Part(q.y-p.Ground);
            l.Line(q,q+p.X*.28f,.21f,c.Mid,a*(1-j*.14f),true);
            l.Spot(q-p.Y*.14f,.073f,c.Lit,a,true);
        }
    }

    /// <summary>先有酒痕再沿痕回燃。离开真轨迹的地方没有第二条火路。</summary>
    internal static void TrailOfFire(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,t=p.Time,a=p.Working;
        Trail(l,p,r*5.63f,.27f*r,c,a,.09f);
        Gloss(l,p.At,.43f*r,.81f,c,a,p.Behind);
        if(p.Path==null)return;
        for(int j=0;j<6;j++)
        {
            var old=p.Path.Behind(r*(.47f+j*.89f),out float rest);
            if(rest>0)break;
            l.Part(old.y-p.Ground);
            Blaze(l,InkPose.Project(old),Vector2.up-p.X*.29f,r*(1-.107f*j),t+j,Pigment.Flame,a,p.Behind);
        }
    }

    /// <summary>酒气带肘，一脚歪身，拳面沿实际横扫的反方向兜回，换手时连壶一起带过。</summary>
    internal static void TipsyBlow(InkLines l,in InkPose p,in Pigment c)
    {
        int side=((int)p.Extrusion.x&1)==0?1:-1;
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var point=Joint(p)+Vector2.up*.81f;
        var root=p.At+Vector2.up*1.19f;
        var joint=Vector2.Lerp(root,point,.48f)+p.Y*(side*(.51f-.43f*t));
        Spine(l,root,joint,Vector2.down*.31f,.29f,c,a,false,.84f);
        Spine(l,joint,point,-p.Y*.27f*side,.26f,Pigment.Rock,a,false,.73f);
        Palm(l,point,(point-joint).normalized,.83f,.96f,side,c,a);
        WineJar(l,root-p.Y*side*.89f,.53f,Sin(PI*t)*1.13f,.71f,c,a);
    }

    /// <summary>酒气从两肩散出，冷露沿鬓角向下压，醒神的眸光只随真实醒酒触发。</summary>
    internal static void SoberUp(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var brow=p.At+Vector2.up*1.43f;
        for(int j=-1;j<=1;j+=2)
        {
            var q=brow+Vector2.right*j*.39f;
            var rim=q+Vector2.up*(.44f+.17f*Sin(t*PI));
            Arc(l,rim,Vector2.right*.37f,Vector2.up*.139f,.17f,5.79f,.087f,c,a,false,true);
            Drop(l,rim,p.At+Vector2.right*j*.39f,new Vector2(j*.31f,0),t,.19f,c,a);
        }
    }

    /// <summary>酒气从肩后拔起，解厄散在脚边。余酒的时长不能当作解去的层数。</summary>
    internal static void ClearDraught(InkLines l,in InkPose p,in Pigment c)
    {
        if(p.Removed>0)
        {
            Unlace(l,p,c);
            return;
        }
        float t=p.Phase;
        float a=Clamp01(1.39f-t*1.41f)*p.Working;
        float strength=Min(1.16f,.79f+.13f*Sqrt(Max(0,p.Extrusion.x)));
        for(int j=-1;j<=1;j+=2)
        {
            var shoulder=p.At+new Vector2(j*.36f,1.41f);
            var drift=new Vector2(j*(.12f+1.09f*Sin(PI*.78f*t)),(.51f+1.26f*t)*strength);
            var hot=shoulder+drift;
            var bend=Vector2.right*j*(.25f+.43f*Sin(PI*t));
            l.Part(-.14f);
            Strand(l,Vector2.Lerp(shoulder,hot,t*t),hot,bend,.14f,p.Time*6+j,.131f,Pigment.Flame.Mid,a);
            Steam(l,hot,.86f,p.Time,j*.33f,Pigment.Flame,a);
            l.Spot(hot,.094f,Pigment.Flame.Core,a);
        }
    }

    /// <summary>仰脖开坛，酒液从倾倒的坛口入口。饮后的真醉意仍由食用记录决定。</summary>
    internal static void UpendJar(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.ActionAge<0?0:p.Phase;
        float lift=Sin(PI*t);
        var q=p.At+new Vector2(-.89f,.87f+1.13f*lift);
        var lip=WineJar(l,q,.79f,.16f+1.97f*lift,1-Window(t,.04f,.39f),c,a);
        if(t>.24f&&t<.76f)
            Strand(l,lip,p.At+Vector2.up*1.13f,Vector2.right*.21f,.021f,p.Time,.113f,c.Lit,a);
    }

    /// <summary>千杯在腕间平衡，倾斜的酒面压进护身气，脚下两股气反向扣地。</summary>
    internal static void ImmovableCup(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,t=p.Phase;
        for(int j=-1;j<=1;j+=2)
        {
            var toe=p.At+Vector2.right*(j*.71f);
            Saucer(l,toe+Vector2.up*(.71f+.13f*Sin(p.Time*7+j)),.47f,.93f,c,a);
            Facet(l,toe,toe+Vector2.up*.79f,Vector2.right*.27f,c,a);
            Arc(l,toe,Vector2.right*.79f,Vector2.up*.41f,j*t*2,j*3.72f,.113f,c,a,true,true);
        }
    }

    /// <summary>雾从倾坛处弥开。酒花沉底，酒气缓升，内外两层旋转的方向相反。</summary>
    internal static void IntoxicatingMist(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale;
        WineJar(l,p.At+Vector2.up*.51f,.79f,1.49f+.64f*p.Phase,0,c,a);
        for(int i=0;i<8;i++)
        {
            float u=Repeat(p.Time*.73f+.39f*i,1);
            var offset=Ray(i*2.4f+p.Time*(i%2==0?1:-1))*r*(.37f+.43f*u);
            var toe=p.At+offset;
            l.Part(offset.y);
            l.Spot(toe,.21f*r,c.Mid,.31f*a,true,.68f);
            l.Spot(toe+Vector2.up*1.09f*u,r*(.19f+.18f*u),c.Lit,a*.39f*(1-u),false,.83f);
            Strand(l,toe,toe+Vector2.up*1.43f*u,Vector2.right*Sin(i+7*u)*.34f,.069f,p.Time,.083f,c.Fleck,a*(1-u));
        }
    }

    /// <summary>酒仙倚坛长歌，腰间小壶迟于人影摆动，天际一盏倾空。</summary>
    internal static void WineImmortal(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Time,a=p.Working,r=p.Scale;
        var q=p.At+Vector2.up*1.16f*r;
        l.Part(1.26f);
        if(p.Seed>=3)
        {
            Robe(l,q,p.X,1.97f*r,.43f*Sin(t*4),.61f,c,a);
            Hat(l,q+new Vector2(.29f*Sin(t*4),1.93f)*r,p.X,r,t,Pigment.Rock,a);
        }
        var lip=WineJar(l,q+new Vector2(-.91f,1.03f+.21f*Sin(4*t-.81f))*r,r,.51f+p.Phase*1.09f,0,c,a);
        if(p.Seed==2)
        {
            // 酒坛斜转。五处花影沿坛口散开，瓶上的花影随实有酒箭退去。
            var ranks=new RankLine(p,5);
            int petals=ranks.Slots;
            for(int i=0;i<petals;i++)
            {
                if(!ranks.Present(i))continue;
                float v=i*PI*.4f+t*1.7f;
                var d=Oval(v,.76f);
                var petal=lip+d*r*(.41f+.57f*a);
                l.Part(.57f+d.y);
                Blossom(l,petal,r*.29f,a,t+i,a);
            }
        }
        if(p.Seed==4)
        {
            var pool=q+new Vector2(.67f,.071f)*r;
            Strand(l,lip,pool,Vector2.right*.59f,.061f,t,.21f,c.Lit,a);
            Saucer(l,pool,r,.77f,c,a);
        }
    }
}
