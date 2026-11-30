using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.SpringHealLeaves;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class SpringHealCast
{
    /// <summary>基础回春的三层叶片。</summary>
    private SpringHealLeaves leaves;

    /// <summary>创建三层整像素画面，由共用施放负责回收。</summary>
    private void CreateDrawing()
    {
        leaves = Own(new SpringHealLeaves(Root));
        if (Transferred)
            leafFlight = Own(new PixelWorldCanvas(Root, "回春 · 递叶", RenderSortingLayerNames.EffectsTop_5, 0,
                FlightSize, FlightSize, Density));
    }

    /// <summary>收息时压低整张人物贴图的上身，结算后迅速回正。</summary>
    /// <param name="actor">原版当前要画的人物。</param>
    /// <param name="renderer">该人物的整身贴图。</param>
    protected override bool Paint(Actor actor, SpriteRenderer renderer)
    {
        if (actor != Source || !SourceAlive || renderer.sprite == null) return false;
        float breath = settledAt < 0f ? Mathf.SmoothStep(0f, 1f, time / GatherTime)
            : 1f - PixelMotion.EaseOut((time - settledAt) / .14f);
        if (breath <= 0f) return false;
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .64f;
        Vector3 down = Vector3.back * (shoulder * .12f * breath);
        FormNativeSpriteDeformation.SetPose(renderer, down, shoulder, renderer.transform.position, scale);
        return true;
    }

    /// <summary>把三层贴到脚下，按实际恢复结果选择展开或收尽，然后一起提交。</summary>
    /// <param name="gather">收息的完成比例。</param>
    /// <param name="age">实际结算后经过的时间，负值表示仍在收息。</param>
    private void Draw(float gather, float age)
    {
        if (UsesGrove) DrawGrove(gather, age);
        if (leafFlight != null)
        {
            if (age < 0f)
            {
                DrawFlight(gather);
                return;
            }
            leafFlight.Hide();
            leafFlight = null;
        }

        if (age >= FinishAfter)
        {
            leaves.Hide();
            return;
        }

        Vector3 anchor = Transferred ? recipientFoot : SpatialActorPose.Foot(Source);
        float height = Transferred ? recipientHeight : SpatialActorPose.Height(Source);
        leaves.Draw(anchor, height, gather, age, restored > 0f, Vector3.one);
    }
}

/// <summary>用同一套像素画法绘制基础回春的收息、展叶和空收。</summary>
internal sealed class SpringHealLeaves : IDisposable
{
    /// <summary>每地块的像素数，供回春的各套画层使用。</summary>
    internal const int Density = 12;

    /// <summary>三层画布的边长与脚下留出的像素数。</summary>
    private const int Size = 80;
    private const float FootOffset = 10f;

    /// <summary>春叶画法共用的嫩缘与金脉。</summary>
    internal const string Tender = "#ABD45C", Gold = "#E3BE59";

    /// <summary>叶背、叶肉和实际恢复时的亮芯。</summary>
    private const string Shadow = "#203C29", Leaf = "#568744", Light = "#FFF0AF";

    /// <summary>贴地底色、人物背后的叶面和掠过衣摆的前叶。</summary>
    private readonly PixelWorldCanvas ground, back, front;

    /// <summary>在施放的画根下创建三层叶片。</summary>
    /// <param name="root">施放画根。</param>
    internal SpringHealLeaves(Transform root)
    {
        ground = new PixelWorldCanvas(root, "回春 · 脚下", RenderSortingLayerNames.Objects_4, -108,
            Size, Size, Density);
        back = new PixelWorldCanvas(root, "回春 · 身后", RenderSortingLayerNames.Objects_4, -62,
            Size, Size, Density);
        front = new PixelWorldCanvas(root, "回春 · 身前", RenderSortingLayerNames.EffectsTop_5, 1,
            Size, Size, Density);
    }

    /// <summary>把叶片画到所给脚点，并按恢复结果选择展开或空收。</summary>
    /// <param name="anchor">叶片实际所在的世界坐标。</param>
    /// <param name="bodyHeight">用作画面比例的人物高度。</param>
    /// <param name="gather">收息的完成比例。</param>
    /// <param name="age">恢复后经过的时间，负值表示仍在收息。</param>
    /// <param name="restored">是否实际恢复了生命。</param>
    /// <param name="size">横向、地面纵向和竖向的画面倍率。</param>
    internal void Draw(Vector3 anchor, float bodyHeight, float gather, float age, bool restored, Vector3 size)
    {
        Vector2 point = anchor;
        Vector2 body = point + Vector2.up * anchor.z;
        float height = Mathf.Clamp(bodyHeight * Density, 12f, 32f);
        Vector2 foot = new(Size * .5f, Size * .5f + FootOffset);
        Vector2 offset = Vector2.up * (FootOffset / Density);

        ground.SetWorldScale(size.x, size.y);
        back.SetWorldScale(size.x, size.z);
        front.SetWorldScale(size.x, size.z);
        ground.Place(point + offset * size.y, false);
        back.Place(body + offset * size.z, false);
        front.Place(body + offset * size.z, false);
        ground.Clear();
        back.Clear();
        front.Clear();

        if (age >= 0f && restored)
            DrawBloom(foot, height, age);
        else
            DrawGather(foot, height, gather, Mathf.InverseLerp(0f, SpringHealCast.EmptyAfter, age));

        ground.Publish();
        back.Publish();
        front.Publish();
    }

    /// <summary>暂时收起三层叶片。</summary>
    internal void Hide()
    {
        ground.Hide();
        back.Hide();
        front.Hide();
    }

    /// <summary>施放结束时归还三层画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        back.Dispose();
        front.Dispose();
    }

    /// <summary>两股贴地的叶势向脚底合拢。空收时沿原处压扁、收暗。</summary>
    /// <param name="foot">脚下在画布上的像素位置。</param>
    /// <param name="height">用作画面比例的人物高度。</param>
    /// <param name="gather">向内收息的进度。</param>
    /// <param name="close">满血空收后的退场进度。</param>
    private void DrawGather(Vector2 foot, float height, float gather, float close)
    {
        float drawnIn = Mathf.SmoothStep(0f, 1f, gather);
        float reach = height * Mathf.Lerp(.83f, .41f, drawnIn) * (1f - .70f * close);
        float thickness = height * Mathf.Lerp(.08f, .15f, drawnIn) * (1f - .76f * close);
        float opacity = Mathf.Lerp(.36f, .78f, drawnIn) * (1f - close);
        PaintGround(foot, reach, thickness, opacity);
        PaintFold(back, foot + new Vector2(.18f, .04f) * reach,
            foot + new Vector2(-.56f, -.16f) * reach, foot + new Vector2(-1f, -.45f) * reach,
            thickness, opacity, 0f);
        PaintFold(front, foot + new Vector2(-.72f, .04f) * reach,
            foot + new Vector2(.09f, .23f) * reach, foot + new Vector2(.93f, -.20f) * reach,
            thickness * .88f, opacity, 0f);
    }

    /// <summary>脚边先亮出一颗金芯，两片叶面错开撑起，随后垂下并缩回原处。</summary>
    /// <param name="foot">脚下在画布上的像素位置。</param>
    /// <param name="height">用作画面比例的人物高度。</param>
    /// <param name="age">实际恢复后经过的时间。</param>
    private void DrawBloom(Vector2 foot, float height, float age)
    {
        float lift = PixelMotion.EaseOut((age - .04f) / (SpringHealCast.RiseTime - .04f));
        float sideLift = PixelMotion.EaseOut((age - .075f) / (SpringHealCast.RiseTime - .075f));
        float fall = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SpringHealCast.RiseTime, .55f, age));
        float reach = height * (1f - .73f * fall);
        float elevation = height * (1f - .90f * fall);
        float thickness = height * Mathf.Lerp(.15f, .28f, lift) * (1f - .78f * fall);
        float opacity = 1f - Mathf.InverseLerp(.36f, .56f, age);
        float gold = (1f - fall) * Mathf.InverseLerp(.04f, .16f, age);

        PaintGround(foot, reach * Mathf.Lerp(.43f, .83f, lift), thickness * .88f,
            1f - Mathf.InverseLerp(.34f, SpringHealCast.FinishAfter, age));

        PaintFold(back, foot + new Vector2(.10f, .04f) * reach,
            foot + new Vector2(-reach * Mathf.Lerp(.24f, .73f, lift), -elevation * Mathf.Lerp(.08f, .54f, lift)),
            foot + new Vector2(-reach * Mathf.Lerp(.43f, .93f, lift), -elevation * Mathf.Lerp(.20f, 1.38f, lift)),
            thickness, opacity, gold);
        PaintFold(back, foot + new Vector2(-.06f, .07f) * reach,
            foot + new Vector2(reach * Mathf.Lerp(.15f, .63f, sideLift), -elevation * Mathf.Lerp(.06f, .32f, sideLift)),
            foot + new Vector2(reach * Mathf.Lerp(.33f, 1.02f, sideLift), -elevation * Mathf.Lerp(.17f, 1.04f, sideLift)),
            thickness * .86f, opacity, gold * .68f);
        PaintFold(front, foot + new Vector2(-Mathf.Lerp(.29f, .68f, lift), .04f) * reach,
            foot + new Vector2(.05f, .17f) * reach,
            foot + new Vector2(reach * Mathf.Lerp(.38f, .81f, lift), -elevation * Mathf.Lerp(.07f, .48f, sideLift)),
            thickness * .73f, opacity, gold * .84f);

        float flash = 1f - Mathf.InverseLerp(.065f, .16f, age);
        Vector2 core = foot + new Vector2(.06f, -.06f) * height;
        float coreSize = height * (.60f + .40f * flash);
        front.Poly(Gold, flash, core + new Vector2(-.29f, .02f) * coreSize,
            core + new Vector2(-.12f, -.17f) * coreSize, core + new Vector2(.14f, -.21f) * coreSize,
            core + new Vector2(.29f, -.02f) * coreSize, core + new Vector2(.12f, .13f) * coreSize,
            core + new Vector2(-.16f, .11f) * coreSize);
        front.Disc(core + new Vector2(-.055f, -.045f) * coreSize, coreSize * .17f, coreSize * .10f, Light, flash);
    }

    /// <summary>在地块上铺一小片横向压扁的叶底。</summary>
    /// <param name="foot">地面接触点在画布上的像素位置。</param>
    /// <param name="reach">叶底的半宽。</param>
    /// <param name="depth">叶底前后的厚度。</param>
    /// <param name="opacity">叶底的不透明程度。</param>
    private void PaintGround(Vector2 foot, float reach, float depth, float opacity)
    {
        ground.Poly(Shadow, opacity * .76f, foot + new Vector2(-reach, 0f),
            foot + new Vector2(-reach * .52f, -depth * .60f), foot + new Vector2(reach * .34f, -depth * .68f),
            foot + new Vector2(reach * 1.10f, depth * .13f), foot + new Vector2(reach * .48f, depth * .68f),
            foot + new Vector2(-reach * .50f, depth * .74f));
        ground.Poly(Leaf, opacity * .75f, foot + new Vector2(-reach * .78f, depth * .07f),
            foot + new Vector2(-reach * .24f, -depth * .35f), foot + new Vector2(reach * .74f, depth * .10f),
            foot + new Vector2(reach * .31f, depth * .43f), foot + new Vector2(-reach * .40f, depth * .48f));
    }

    /// <summary>沿弯折处画厚叶，依次叠上受光的叶肉、嫩面和金脉。</summary>
    /// <param name="canvas">前叶或后叶所在的画层。</param>
    /// <param name="root">叶根的位置。</param>
    /// <param name="bend">叶面最厚的弯折处。</param>
    /// <param name="tip">随动作展开或回垂的叶尖。</param>
    /// <param name="width">叶面最厚处的半宽。</param>
    /// <param name="opacity">整片叶子的不透明程度。</param>
    /// <param name="gold">实际恢复后金脉的可见程度。</param>
    internal static void PaintFold(PixelWorldCanvas canvas, Vector2 root, Vector2 bend, Vector2 tip,
        float width, float opacity, float gold)
    {
        Vector2 axis = tip - root;
        Vector2 side = new Vector2(-axis.y, axis.x).normalized * width;
        if (side.y < 0f) side = -side;
        Vector2 baseFold = Vector2.Lerp(root, bend, .46f);
        Vector2 endFold = Vector2.Lerp(bend, tip, .58f);
        canvas.Poly(Shadow, opacity, root, baseFold - side * .68f, bend - side, tip,
            endFold + side * .39f, bend + side * .87f, baseFold + side * .58f);
        canvas.Poly(Leaf, opacity, Vector2.Lerp(root, baseFold, .42f), baseFold - side * .50f,
            bend - side * .78f, tip, endFold + side * .13f, bend + side * .51f, baseFold + side * .29f);
        canvas.Poly(Tender, opacity, baseFold - side * .20f, bend - side * .66f,
            Vector2.Lerp(bend, tip, .84f), endFold - side * .11f, bend - side * .02f);
        canvas.Poly(Gold, opacity * gold, Vector2.Lerp(baseFold, bend, .43f) - side * .23f,
            bend - side * .59f, Vector2.Lerp(endFold, tip, .50f), endFold - side * .20f, bend - side * .26f);
    }
}
