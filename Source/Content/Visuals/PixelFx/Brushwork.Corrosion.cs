using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>用局部翻起、卷边和脱片形成腐蚀痕。地面始终能读到人物的位置。</summary>
internal static partial class Brushwork
{
    /// <summary>蚀甲从腰扣向肩甲一层层咬开。未破甲时只有爪尖，破甲后锈屑才从缺口往下落。</summary>
    internal static void LiftScales(InkLines l,in InkPose p,in Pigment c)
    {
        float a=p.Working,r=p.Scale,body=p.Section.x;
        float depth=Window(p.Phase,0,.84f);
        float snap=p.Contents==0?0:Window(p.Time,0,.19f);
        var hip=p.At+Vector2.up*(.48f*body);
        int n=Clamp(4+RoundToInt(2.37f*r),6,11);
        Shade(l,p.At,.53f*r,a);
        for(int j=0;j<n;j++)
        {
            float t=(j+.5f)/n;
            float turn=t*2*PI+.41f+Sin(p.Time*2.51f+t*.87f)*.19f;
            float bite=Clamp01(depth*2+.37f*Cos(turn*2)-.49f);
            var outward=Oval(turn,.61f);
            bool back=outward.y>0;
            float z=bite*.39f*body+.32f*r*Pow(Abs(Cos(turn)),2);
            var axis=new Vector2(-Sin(turn),Cos(turn)*.44f);
            var baseAt=hip+outward*(r*(.39f+.43f*(1-bite)+.14f*snap));
            float length=bite*(.66f*body+.36f*r);
            var raised=Vector2.up*z;
            var shank=baseAt+raised;
            float tear=(.41f+.49f*Cos(j*5.3f))*snap;
            var tip=shank+outward*(.11f*tear*r)+Vector2.up*(.114f*r+.066f*body);
            var root=baseAt-Vector2.up*(.23f*body);
            l.Part(baseAt.y-hip.y);
            if(bite>.01f)
            {
                Spine(l,root,tip,outward*(.192f*r),.09f*r,c,a,back,.57f);
                var drop=Vector2.down*length*.56f+outward*(.24f*r*tear);
                var cross=axis*(.163f*r+.09f);
                PlateScale(l,tip,cross,drop,.72f*tear,c,a,back);
                PlateScale(l,tip+drop*.57f,cross*.88f,drop*.91f,.93f*tear,c,a,back);
            }
            if(Abs(outward.x)>.41f)
            {
                var grip=tip+Vector2.up*(.28f*length)-outward*(.28f*r);
                Spine(l,tip,grip,(outward+Vector2.up)*(.152f*r),.126f*r,Pigment.Rock,a,back);
                Gloss(l,tip,.09f*r,.81f,Pigment.Bronze,a,back);
            }
            if(snap<=0||p.Contents<0||j%2==0)continue;
            float age=Repeat(p.Time*1.47f+.52f*j,1);
            var fleck=shank-Vector2.up*(age*age*(z+.48f*body))+
                outward*(age*.418f*r);
            var line=Ray(age*PI*1.57f+j*.43f)*(.11f*r);
            Facet(l,fleck-line,fleck+line,Vector2.Perpendicular(line)*.64f,
                Pigment.Bronze,a*(1-age)*snap,back);
        }
    }
}
