using Cultiway.Core.SubWorlds.Generation;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Visuals.Nature;

internal sealed partial class NaturalModel
{
    /// <summary>核心露出地表的部分。脊、关节、晶棱和轮圈分别沿局部坐标装配。</summary>
    internal NaturalModel(RegionSource source, int variant, int stage)
    {
        small = false;
        var ink = source switch
        {
            RegionSource.Furnace => Ruby, RegionSource.Storm => Violet,
            RegionSource.Heart => Emerald, RegionSource.Relic => DragonIvory,
            RegionSource.Blight => Wood, RegionSource.Passage => Amber, _ => DragonFrost
        };
        if (stage == 2) ink = Rocks[0];
        float angle = variant * .37f;
        if (source == RegionSource.Relic && variant % 2 == 0)
        {
            // 折刃沿岩层斜插入地，护手两端挂玉。
            var edge = new Vector3(.58f, 1, .07f).normalized;
            var cross = new Vector3(edge.y, -edge.x, 0);
            var hilt = edge * 1.6f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 rim = cross * (.26f * side);
                Panel(rim, hilt + rim, hilt + Vector3.forward * .13f, side < 0 ? Snow : DragonFrost,
                    Pattern.Prism, Vector3.forward * .13f);
                Stem(rim, hilt + rim, .03f, DragonIvory);
                Stem(hilt, hilt + cross * (.69f * side) - edge * .19f, .102f, Gold);
                Bud(hilt + cross * (.65f * side) - edge * .18f, .13f, .15f, Emerald);
            }
            Stem(hilt,hilt + edge * .71f,.11f,Wood);
            for (int i=0;i<5;i++) Bud(hilt + edge * (.13f * i), .13f, .046f, Gold);
            Bud(hilt + edge * .76f,.17f,.19f,Gold);
            Bud(hilt + Vector3.forward * .18f,.2f,.24f,Emerald);
        }
        else if (source == RegionSource.Relic)
        {
            // 残骨沿脊线收窄，肋骨向两侧弯曲，头冠复用蛟角的骨色。
            Vector3 Spine(int index) => new((index - 5) * .36f,.26f,.44f * Sin(index * .53f));
            for (int i=0;i<11;i++)
            {
                var root=Spine(i);
                Bud(root,.25f-i*.01f,.19f,DragonIvory);
                float width = .75f * Sin((i+1)*.28f);
                for (int side=-1;side<=1;side+=2)
                {
                    var bend = root + new Vector3(.08f,.24f,side*width);
                    Stem(root,bend,.092f,ink);
                    Crystal(bend,bend+new Vector3(.19f,.38f,-side*.25f),.12f,ink,0);
                }
            }
            var head=Spine(0);
            Bud(head,.54f,.47f,DragonIvory);
            foreach (int s in new[] {-1,1})
            {
                Bud(head+new Vector3(-.27f,.19f,.31f*s),.16f,.16f,Ink);
                Crystal(head,head+new Vector3(.46f,.8f,s*.7f),.21f,ink,1);
            }
        }
        else if (source is RegionSource.Heart or RegionSource.Blight)
        {
            // 根从盘根的外缘并入主干，枝梢分成高低错落的叶团。
            for (int i = 0; i < 12; i++)
            {
                float a = i * Tau / 12 + angle;
                var fork = Radial(a, .18f, .8f);
                Stem(Radial(a, 1.16f, 0), fork, .11f, Wood);
                var twig = Radial(a + .4f, .76f, 1.3f + .22f * Sin(3 * a));
                Stem(fork, twig, .13f, Wood);
                if (stage < 2) Bud(twig, .41f, .31f, i % 3 == 0 ? Gold : ink);
                Crystal(twig, twig + Vector3.down * .39f, .053f, Gold, 0);
            }
            Bud(Vector3.up * 1.69f, .61f, .5f, ink);
            Bud(Vector3.up * 1.93f, .35f, .26f, Gold);
        }
        else if (source is RegionSource.Storm or RegionSource.Passage)
        {
            // 断开的晶脊之间悬空留白，门心与能量流由世界层绘制。
            for (int i = 0; i < 13; i++)
            {
                float a = (i - 6) * .40f;
                var root = new Vector3(Sin(a), 1 - Cos(a), .1f * Sin(2 * a));
                Crystal(root, root + root.normalized * .32f + Vector3.up * .17f, .19f, ink, 1);
                Bud(root, .18f, .18f, i % 3 == 0 ? Gold : ink);
            }
            Crystal(Vector3.up * .6f, Vector3.up * 1.44f, .22f, Snow, 1);
        }
        else
        {
            WorkerShell(Vector3.zero,.95f,.22f,.83f,Rocks[variant%Rocks.Length]);
            if (source is RegionSource.Spring or RegionSource.Wind)
            {
                WorkerRing(Vector3.up*.25f,.77f,.10f,ink);
                WorkerShell(Vector3.up*.21f,.61f,.14f,.62f,ink);
            }
            else Crystal(Vector3.up*.1f,new Vector3(.16f,1.8f,0),.49f,ink,1);
            for(int i=0;i<7;i++)
            {
                float a = i * Tau / 7 + angle;
                var root = Radial(a,.56f,.05f);
                var end = Radial(a,.78f,.46f + .28f*Cos(a*3));
                Crystal(root, end, .18f, ink, 1);
            }
        }
        Fit(source == RegionSource.Relic && variant % 2 != 0 ? 46 : 24, variant % 2 == 0 ? -13 : 19);
    }
}
