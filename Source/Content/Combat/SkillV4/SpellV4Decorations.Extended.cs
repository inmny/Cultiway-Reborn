using Cultiway.Core.Skills.Spells;
using UnityEngine;

namespace Cultiway.Content.Combat.SkillV4;

internal static partial class SpellV4Decorations
{
    /// <summary>几片拉长的铁片翻面，冷亮棱在快翻过来时才露出来。</summary>
    /// <param name="frame">前招当前的位置、朝向和施放时间。</param>
    /// <param name="volume">前招当前位置的实际轮廓。</param>
    /// <param name="brush">共用像素画笔。</param>
    private static void DrawMetal(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        for (int index = 0; index < 4; index++)
        {
            float angle = SeedAngle(frame) + index * OrbitStep + frame.Age * 2.2f;
            float turn = .5f + .5f * Mathf.Cos(frame.Age * 11f + index * 2.1f);
            float thickness = .10f + .17f * turn;
            Vector3 centre = volume.Rim(angle, -.23f + .54f * turn, 1.46f);
            Vector3 axis = (Vector3)frame.Side * (.10f * Mathf.Sin(angle)) + Vector3.forward * (.18f + .10f * turn);
            Vector3 edge = (Vector3)frame.Forward * .058f + Vector3.forward * .043f;
            brush.Line(centre - axis, centre + axis, thickness, "#27333d");
            brush.Line(centre - axis * .76f + edge, centre + axis * .78f + edge, thickness * .61f,
                turn > .55f ? "#bbc9cf" : "#748b9e");
            brush.Line(centre + edge, centre + axis + edge, .086f, "#f0f4eb", .57f + .43f * turn);
        }
    }

    /// <summary>沿外缘盘绕的枝条交替舒展，叶尖和枝干用两层实色分开。</summary>
    /// <param name="frame">前招当前的位置、朝向和施放时间。</param>
    /// <param name="volume">前招当前位置的实际轮廓。</param>
    /// <param name="brush">共用像素画笔。</param>
    private static void DrawWood(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        for (int index = 0; index < 3; index++)
        {
            float angle = SeedAngle(frame) + index * OrbitStep - frame.Age * 2.05f;
            float grow = .5f + .5f * Mathf.Sin(frame.Age * 7f + index * 2f);
            Vector3 root = volume.Rim(angle - .55f, -.39f, 1.18f);
            Vector3 joint = volume.Rim(angle - .18f, -.08f, 1.47f);
            Vector3 bud = volume.Rim(angle + .22f, .29f + grow * .21f, 1.51f + grow * .22f);
            Vector3 leaf = volume.Rim(angle + .41f, -.20f, 1.53f);
            brush.Line(root, joint, .215f, "#382c25");
            brush.Line(joint, bud, .178f, "#463728");
            brush.Line(root + Vector3.forward * .035f, joint + Vector3.forward * .037f, .102f, "#ab7846");
            brush.Line(joint, leaf, .17f, "#264b38");
            brush.Line(Vector3.Lerp(joint, leaf, .33f), leaf, .094f, "#8fbc46");
            var blade = new Vector2(.115f, .158f) * (.76f + grow * .24f);
            brush.Disc(bud, blade, "#315844");
            brush.Disc(bud + Vector3.forward * .044f, blade * .61f, "#b1d35a");
        }
    }

    /// <summary>两条风带向后拉长，长暗边下面留出断开的浅色尾拍。</summary>
    /// <param name="frame">前招当前的位置、朝向和施放时间。</param>
    /// <param name="volume">前招当前位置的实际轮廓。</param>
    /// <param name="brush">共用像素画笔。</param>
    private static void DrawWind(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        for (int index = 0; index < 2; index++)
        {
            float angle = frame.Age * 3.4f + index * Mathf.PI + SeedAngle(frame) * .36f;
            float lift = .5f + .5f * Mathf.Sin(frame.Age * 7f + index * Mathf.PI);
            Vector3 front = volume.Rim(angle + .62f, .25f + .25f * lift, 1.33f);
            Vector3 crest = volume.Rim(angle + .15f, -.10f, 1.61f);
            Vector3 bend = volume.Rim(angle - .49f, -.32f, 1.53f);
            Vector3 tail = volume.Rim(angle - .83f, -.40f, 1.30f) - (Vector3)frame.Forward * (.26f + .28f * lift);
            brush.Line(front, crest, .225f, "#314f53", .93f);
            brush.Line(crest, bend, .23f, "#314f53", .93f);
            brush.Line(bend, tail, .152f, "#406760", .84f);
            brush.Line(front, crest, .126f, "#f0efcb");
            brush.Line(crest, bend, .132f, "#d4edd1");
            brush.Line(bend, Vector3.Lerp(bend, tail, .72f), .086f, "#aedcc6", .87f);
        }
    }

    /// <summary>冰饰以蓝紫底和白色斜棱结成带尖头的晶簇。</summary>
    /// <param name="frame">前招当前的位置、朝向和施放时间。</param>
    /// <param name="volume">前招当前位置的实际轮廓。</param>
    /// <param name="brush">共用像素画笔。</param>
    private static void DrawIce(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        for (int index = 0; index < 3; index++)
        {
            float phase = Mathf.Repeat(frame.Age * (1.52f + .17f * index) + .33f * index, 1f);
            float spread = .5f + .5f * Mathf.Sin(phase * Mathf.PI);
            float angle = SeedAngle(frame) + index * OrbitStep - frame.Age * 1.45f;
            Vector3 root = volume.Rim(angle - .18f, -.50f, 1.27f);
            Vector3 body = volume.Rim(angle, -.11f, 1.53f);
            Vector3 tip = volume.Rim(angle + .27f, .46f, 1.51f) + Vector3.forward * (.18f * spread);
            Vector3 side = volume.Rim(angle - .29f, .14f, 1.63f);
            brush.Line(root, body, .32f, "#283d69");
            brush.Line(body, tip, .25f * spread, "#344777");
            brush.Line(body, side, .155f, "#405695");
            brush.Line(root + Vector3.forward * .056f, body, .20f, "#799fe3");
            brush.Line(body, Vector3.Lerp(body, tip, .9f), .139f * spread, "#c7e5ff");
            brush.Line(body + Vector3.forward * .044f, tip, .076f, "#f2f9ff", spread);
        }
    }

    /// <summary>错开的不对称断片按短拍跳换，本色在红紫和冷蓝间交替。</summary>
    /// <param name="frame">前招当前的位置、朝向和施放时间。</param>
    /// <param name="volume">前招当前位置的实际轮廓。</param>
    /// <param name="brush">共用像素画笔。</param>
    private static void DrawChaos(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        for (int index = 0; index < 3; index++)
        {
            float beat = frame.Age * 6f + index * .38f;
            int step = Mathf.FloorToInt(beat);
            float openness = .62f + .38f * (1f - (beat - step));
            float angle = SeedAngle(frame) + index * OrbitStep + step * .44f;
            Vector3 head = volume.Rim(angle - .34f, .28f, 1.47f);
            Vector3 elbow = volume.Rim(angle + .10f, -.14f, 1.55f);
            Vector3 tail = volume.Rim(angle + .47f, .22f, 1.30f);
            bool warm = (index + step) % 2 == 0;
            brush.Line(head, elbow, .28f, "#30203d", openness);
            brush.Line(elbow, tail, .19f, "#30203d", openness);
            brush.Line(head, elbow, .167f, warm ? "#e36b9e" : "#788add", openness);
            brush.Line(Vector3.Lerp(elbow, tail, .28f), tail, .108f, warm ? "#a27ad5" : "#e36b9e", openness);
            brush.Disc(volume.Rim(angle + .06f, -.49f, 1.73f), new Vector2(.088f, .097f),
                warm ? "#eed5f6" : "#bfd3ff", openness);
        }
    }

    /// <summary>带折角的两片深蓝边沿轮廓错开滑动，留下中间的断口。</summary>
    /// <param name="frame">前招当前的位置、朝向和施放时间。</param>
    /// <param name="volume">前招当前位置的实际轮廓。</param>
    /// <param name="brush">共用像素画笔。</param>
    private static void DrawSpace(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        for (int index = 0; index < 2; index++)
        {
            float angle = SeedAngle(frame) + frame.Age * 2.3f + index * Mathf.PI;
            float fold = .5f + .5f * Mathf.Sin(frame.Age * 8f + index * Mathf.PI);
            Vector3 left = volume.Rim(angle - .48f, -.25f, 1.39f);
            Vector3 corner = volume.Rim(angle, .12f, 1.65f + .21f * fold);
            Vector3 top = corner + Vector3.forward * (.29f + .14f * fold);
            Vector3 echo = volume.Rim(angle - .20f, -.55f, 1.68f);
            brush.Line(left, corner, .265f, "#201e46");
            brush.Line(corner, top, .23f, "#201e46");
            brush.Line(left, corner, .14f, "#7480c9");
            brush.Line(corner, top, .112f, "#99dbfb");
            brush.Line(echo, Vector3.Lerp(echo, corner, .47f), .14f, "#3e407f", .92f);
        }
    }

    /// <summary>表盘刻度固定在边缘，亮拍按顺序向前跳，不断回落成深铜色。</summary>
    /// <param name="frame">前招当前的位置、朝向和施放时间。</param>
    /// <param name="volume">前招当前位置的实际轮廓。</param>
    /// <param name="brush">共用像素画笔。</param>
    private static void DrawTime(in SpellFrame frame, in SpellVolume volume, ISpellBrush brush)
    {
        const int teeth = 6;
        int live = Mathf.FloorToInt(frame.Age * 10f) % teeth;
        for (int index = 0; index < teeth; index++)
        {
            float angle = SeedAngle(frame) + index * (2f * Mathf.PI / teeth);
            bool lit = index == live || index == (live + teeth - 1) % teeth;
            Vector3 root = volume.Rim(angle, -.24f, 1.24f);
            Vector3 crown = volume.Rim(angle, .37f, 1.49f) + Vector3.forward * (index % 3 == 0 ? .15f : .06f);
            brush.Line(root, crown, .172f, "#503342");
            brush.Line(Vector3.Lerp(root, crown, .23f), crown, .092f, lit ? "#fff0b1" : "#c2935b");
        }
    }
}
