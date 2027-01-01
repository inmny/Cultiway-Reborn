using Cultiway.Content.Combat.SkillV4;
using UnityEngine;
using static UnityEngine.Mathf;
using T = Cultiway.Content.Visuals.PixelFx.ArtTiles;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>鳞根、鳞面与翘边分层。镜面保留真实反射规则，甲墙只在尚未折断的阵边发亮。</summary>
internal static partial class Brushwork
{
    /// <summary>鳞片的生长缘搭在后一片下方，外缘有缺角和亮脊。翘起时先露内衬再见反光。</summary>
    private static void PlateScale(InkLines l,Vector2 baseAt,Vector2 x,Vector2 drop,float tilt,
        in Pigment c,float a,bool rear=false)
    {
        var high=baseAt+drop*.21f;
        var tip=baseAt+drop*(1-.34f*tilt)+Vector2.up*x.magnitude*.47f*tilt;
        var left=high-x;var right=high+x;
        var low=Vector2.Lerp(high,tip,.47f);
        var rim=low+x*(.81f-.49f*tilt);
        var back=low-x*.84f;
        var ridge=Vector2.Lerp(baseAt,tip,.39f)+Vector2.up*(.17f*x.magnitude);
        l.Face(baseAt,left,ridge,c.Base,a,rear);l.Face(baseAt,right,ridge,c.Edge,a,rear);
        l.Face(left,back,ridge,c.Mid,a,rear);l.Face(right,rim,ridge,c.Base,a,rear);
        l.Face(back,ridge,tip,c.Lit,a,rear);l.Face(rim,ridge,tip,c.Mid,a,rear);
        l.Line(left,back,.067f,c.Edge,a,rear);l.Line(back,tip,.081f,c.Edge,a,rear);
        l.Line(right,rim,.061f,c.Edge,a,rear);l.Line(rim,tip,.089f,c.Edge,a,rear);
        if(l.Detail<.29f)return;
        l.Line(left+drop*.14f,ridge,.073f,c.Fleck,a,rear);
        l.Line(ridge,Vector2.Lerp(ridge,tip,.77f),.061f,c.Core,a,rear);
        if(tilt>.67f)Glint(l,ridge,.31f*x.magnitude,.63f,c,a,rear);
    }

    /// <summary>飞鳞沿真实飞行轴翻滚，腹面在两次翻身之间显露。</summary>
    internal static void MirrorScute(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.Time*9.1f,r=p.Scale,a=p.Working;
        Trail(l,p,2.69f*r,.13f*r,c,a,.13f);
        float flip=Cos(t);
        PlateScale(l,p.At-p.X*.76f*r,p.Y*(.31f+.51f*Abs(flip)),p.X*r*1.94f,
            .53f+.46f*Sin(t),flip>0?c:Pigment.Steel,a,p.Behind);
    }

    /// <summary>硬化的鳞列由内向外铰合，后铺的一片压住外缘。脸下留出颔线。</summary>
    internal static void FitLamellae(InkLines l,in InkPose p,in Pigment c)
    {
        float u=p.ActionAge<0?.23f*p.Phase:.23f+.77f*p.Phase;
        for(int i=2;i>=0;i--)
        for(int j=-1;j<=1;j++)
        {
            float fit=Window(u,.107f*i+.11f*Abs(j),.52f+.091f*i);
            var q=p.At+new Vector2((.49f+.31f*(1-fit))*j,1.34f-i*.31f+.079f*Abs(j));
            PlateScale(l,q,new(.31f,.043f*j),new(j*.076f,-.61f),1-fit,c,p.Working*fit);
        }
    }

    /// <summary>反震借龟甲成盾。内衬撑住真实挡面，鳞根逐行翻开，亮脊始终沿甲面回转。</summary>
    internal static void TurnedScales(InkLines l,in InkPose p,in Pigment c)
    {
        if (p.Y.sqrMagnitude < .003f || p.Phase <= .001f) return;
        var f = new Facing(p, true);
        float a = p.Phase;
        // 内衬与翻起的鳞片共用一条脊。斜看是甲壳，沿挡线看见咬合的鳞缘。
        for (int i = -2; i <= 2; i++)
        {
            float u = i * .39f;
            float span = Sqrt(Max(0, 1 - u * u));
            var root = f.Pin(l, u, .82f * span, -.62f);
            var side = f.Across * .222f;
            var tip = root - f.High * (1.68f * span);
            Facet(l, root, tip, side + f.Depth, c, a * .83f);
            for (int j = 2; j >= 0; j--)
            {
                float wave = .5f + .5f * Sin(6.7f * p.Time - i * 1.68f + j * 1.2f);
                float v = (.94f - .56f * j) * span;
                var hinge = f.Pin(l, u, v, .23f + .37f * wave);
                var lip = f.Depth * (1.43f + .91f * wave);
                var fall = lip - f.High * ((.79f - .08f * wave) * span);
                PlateScale(l, hinge, side + f.Depth * .26f, fall, wave * .52f, c, a);
                if (j == 0 || wave > .74f)
                    l.Line(hinge, hinge + fall * .73f, .083f, c.Core, a * (.51f + .4f * wave));
            }
        }
        var keel = f.Pin(l, 0, .69f, 1.6f);
        Facet(l, keel, keel - f.High * 1.32f + f.Depth, f.Across * .246f + f.Depth * .97f,
            Pigment.Bronze, a);
        Gloss(l, keel - f.High * .48f + f.Depth, .13f * p.Scale, .82f, c, a);
    }

    /// <summary>脱鳞抖落实有的一层。脱身后不再在原处补一副完整护甲。</summary>
    internal static void CastArmour(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        for(int i=0;i<7;i++)
        {
            var d=Oval(i*.897f);
            float u=Window(t,.033f*i,.77f+.021f*i);
            var toe=p.At+d*(.39f+u*1.13f);
            l.Part(toe.y-p.Ground);
            var q=toe+Vector2.up*(1.21f-.91f*u*u+.31f*Sin(PI*u));
            PlateScale(l,q,Ray(i+u*5)*.23f,new(.089f*Sin(i),-.49f),u,c,a*(1-.46f*u));
        }
    }

    /// <summary>鱼鳞阵错列三层，哪一处真正吃力，哪一侧鳞缘翻开。</summary>
    internal static void NestedScales(InkLines l,in InkPose p,in Pigment c)
    {
        float a=Clamp01(p.Y.magnitude*2);
        if(a<.01f)return;
        // 中脊先立，往两翼递次扣合。撞点向外掀开，鳞尾随后一层的余劲回贴。
        float half=p.X.magnitude;
        int row=Clamp(RoundToInt(half*1.74f),5,11);
        Vector2 axis=p.X.normalized;
        float distance=Vector2.Dot(p.Section,axis);
        float m=1-p.Working;
        var angle=Vector2.Perpendicular(axis);
        if(angle.y>0)angle=-angle;
        for(int j=0;j<=row;j++)
        {
            int k=p.X.y>0?row-j:j;
            float along=2f*k/row-1;
            for(int band=0;band<3;band++)
            {
                float u=along+(band==1?0:1f/row);
                if(u>1.001f)continue;
                float end=Abs(u),crown=1-.16f*end*end;
                float gap=Abs(distance-u*half);
                float swell=Clamp01(1-Abs(gap-3.7f*m)*.82f)*p.Working;
                float noise=global::PixelFx.PixelMotion.Noise(p.Seed,k+band*17);
                float breath=.5f+.5f*Sin(p.Time*4.51f-4.21f*u+band*.72f+noise*.64f);
                float settle=Clamp01(1-p.Time*4.23f+end*.63f+band*.07f);
                float tilt=Clamp01(.057f+.18f*breath+.45f*settle+.74f*swell);
                var offset=p.X*u+angle*(p.Scale*(.08f+.35f*tilt)*(band-1));
                var root=p.At+offset+p.Y*((.39f+.277f*band+.045f*noise)*crown);
                float w=(.96f+.21f*noise)*(1-.18f*end);
                var width=p.X*(w/row)+p.Y*(.015f*Sin(k+band));
                var drop=-p.Y*((.419f+.085f*noise)*crown)+axis*((noise-.5f)*.087f);
                l.Part(offset.y);
                PlateScale(l,root,width,drop,tilt,c,a);
                if(breath>.84f||swell>.21f)
                    l.Line(root-width*.77f+drop*.29f,root+drop*.23f,.058f,c.Core,a*Max(swell,(breath-.84f)*4));
            }
        }
    }

    /// <summary>甲刺从肘甲一片接一片竖起，最前的刺尖和真判定重合。</summary>
    internal static void HardQuill(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase,a=p.Working;
        var delta=Joint(p)-p.At;
        var dir=delta.normalized;var y=Vector2.Perpendicular(dir);
        var root=p.At+Vector2.up*.79f;
        for(int j=0;j<4;j++)
        {
            var q=root+delta*j*.19f;
            var end=q+dir*.57f;
            PlateScale(l,q,y*.31f,dir*.71f,.39f+.61f*Sin(PI*t),c,a);
            Spine(l,q,end+Vector2.up*.31f*Sin(t*PI),y*.11f,.089f,c,a);
        }
        Facet(l,root+delta*.49f,root+delta,y*.21f,Pigment.Steel,a);
    }

    /// <summary>颈下一片逆生，由弯颈到翻面再撞出。根还钉在原处，尖端从胸前掀出去。</summary>
    internal static void RaisedScale(InkLines l,in InkPose p,in Pigment c)
    {
        float t=p.ActionAge<0?0:p.Phase;
        var root=p.At+Vector2.up*.93f;
        var d=Joint(p)-p.At;
        PlateScale(l,root,Vector2.Perpendicular(d.normalized)*(.41f+.31f*Sin(t*PI)),
            d,.41f*(1-Sin(PI*t)),c,p.Working);
        var tip=root+d;
        Facet(l,root+d*.43f,tip,p.Y*.27f,Pigment.Flame,p.Working*Sin(PI*t));
        Glint(l,tip,.34f*Sin(PI*t),t,c,p.Working);
    }

    /// <summary>四根甲柱支起龙壁，扯断的部分不能留下一片悬空的护鳞。</summary>
    internal static void DragonBulwark(InkLines l,in InkPose p,in Pigment c)
    {
        var b=new Rim(p);
        if(b.Landed==0)PlateScale(l,p.At+Vector2.up*1.47f,Vector2.right*.73f,Vector2.down*1.36f,p.Phase,c,p.Working);
        for(int i=0;i<b.Total;i++)
        {
            if(!b.Live(i))continue;
            var toe=b.Foot(i);var x=b.Bar(i);
            b.Edge(l,i,c.Core);
            for(int k=0;k<2;k++)
            for(int j=-1;j<=1;j++)
            {
                var q=toe+x*(j*.61f+.093f*k);
                l.Part(q.y-p.Ground);
                PlateScale(l,q+Vector2.up*(.89f+k*.61f),x*.39f,Vector2.down*.91f,
                    b.Press(i),c,b.A);
            }
            l.Picture(T.DragonMask,toe+Vector2.up*1.49f,.81f,0,b.A);
        }
    }

    /// <summary>万鳞龙壁从顶端张开两列龙甲，颈根高，末片逐次垂落。</summary>
    internal static void ScaleKing(InkLines l,in InkPose p,in Pigment c)
    {
        float r=p.Scale,a=p.Working;
        var q=p.At+Vector2.up*2.31f*r;
        l.Part(1.29f);
        for(int j=-1;j<=1;j+=2)
        for(int k=p.Seed;k>0;k--)
        {
            var toe=q+new Vector2(.59f*j*k,-.16f*k*k)*r;
            var end=toe+new Vector2(.19f*j,-.97f)*r;
            PlateScale(l,toe,Vector2.right*.53f*r,end-toe,.51f+.43f*Sin(p.Time*7-k),c,a);
        }
        if(p.Seed>=3)l.Picture(T.DragonMask,q,r*1.47f,.039f*Sin(7*p.Time),a);
    }

    internal static void FlashScale(InkLines l,in InkPose p,in Pigment c)
    {
        var d=Ray(PI*p.Phase);
        Glint(l,p.At,.69f,p.Phase,c,1-p.Phase);
        for(int j=-1;j<=1;j+=2)
            PlateScale(l,p.At+d*.73f*j*p.Phase,d*.19f,Vector2.down*.39f,.87f,c,1-p.Phase);
    }
}
