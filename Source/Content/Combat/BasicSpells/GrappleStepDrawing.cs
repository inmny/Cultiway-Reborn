using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>以有棱面的金索头、掌前小扣和会拉直的金属节段表现受力。</summary>
internal sealed class GrappleStepDrawing : System.IDisposable
{
    /// <summary>每格像素数和覆盖整条短索的透明画布边长。</summary>
    private const int Density = 16;

    /// <summary>当前画布边长和金索展开方式。</summary>
    private readonly int size;
    private readonly SpellAppearance appearance;

    /// <summary>金属的暗边、厚面、黄铜本色、反光面和亮芯。</summary>
    private const string Dark = "#362625", Bronze = "#80532D", Gold = "#BC883E",
        Face = "#E8BB62", Glint = "#FFF1BE";

    /// <summary>地面短反光单独贴地，金属画在原版整身贴图之后。</summary>
    private readonly PixelWorldCanvas ground, metal;

    /// <summary>画布中心、实际钉点、地图朝向和侧向。</summary>
    private readonly Vector2 centre, destination, forward, side;

    /// <summary>按实际人物大小调整的掌前距离与离地高度。</summary>
    private readonly float reach, lift;

    /// <summary>为这一段金索建立地面和实体画层。</summary>
    /// <param name="root">共用施放的世界根。</param>
    /// <param name="origin">实际起脚处。</param>
    /// <param name="destination">玩家点选的实际落点。</param>
    /// <param name="forward">整段路线的朝向。</param>
    /// <param name="height">施术者的原版身高。</param>
    /// <param name="appearance">金索的外观倍率和展开时间。</param>
    internal GrappleStepDrawing(Transform root, Vector2 origin, Vector2 destination, Vector2 forward, float height,
        SpellAppearance appearance)
    {
        this.destination = destination;
        this.forward = forward;
        this.appearance = appearance;
        side = new Vector2(-forward.y, forward.x);
        centre = (origin + destination) * .5f + Vector2.up * .20f;
        reach = Mathf.Clamp(height * .36f, .23f, .48f);
        lift = Mathf.Clamp(height * .42f, .16f, .63f);
        // 收紧前两端都要留出索头和手扣的位置。
        float span = Vector2.Distance(origin, destination) + 1.6f;
        if (appearance.Target > 1f) span = Mathf.Max(span, 5f + 3.4f * appearance.Target);
        size = Mathf.CeilToInt(span * Density);
        ground = new PixelWorldCanvas(root, "搭索 · 钉点", RenderSortingLayerNames.Objects_4, -108, size, size, Density);
        metal = new PixelWorldCanvas(root, "搭索 · 扣与索", RenderSortingLayerNames.Objects_4, -62, size, size, Density);
        ground.Place(centre, false);
        metal.Place(centre, false);
    }

    /// <summary>从真实脚点向前画小扣，再随出索、钉地、绷直和折回改变轮廓。</summary>
    /// <param name="foot">当前已到达的真实脚点。</param>
    /// <param name="windup">掌前起势进度。</param>
    /// <param name="flight">抛出进度，负值表示还在掌前。</param>
    /// <param name="pinAge">钉入后的世界秒数，负值表示还没碰地。</param>
    /// <param name="tension">金索拉直的程度。</param>
    /// <param name="recoil">松索后的进度，负值表示尚未收索。</param>
    /// <param name="elapsed">本段从实际起手到当前的世界秒数。</param>
    internal void Draw(Vector2 foot, float windup, float flight, float pinAge, float tension, float recoil,
        float elapsed)
    {
        ground.Clear();
        metal.Clear();

        Vector2 facing = new(forward.x, -forward.y);
        Vector2 grip = foot + forward * (reach + .07f * windup - .06f * tension) - side * .07f;
        Vector2 hand = grip + Vector2.up * lift;
        Vector2 tip = hand + forward * (.06f + .14f * windup);
        Vector2 underTip = grip;
        float swing = 0f, fold = 0f, opacity = 1f;
        if (pinAge >= 0f)
        {
            tip = underTip = destination;
            if (recoil >= 0f)
            {
                float curl = Mathf.SmoothStep(0f, 1f, recoil);
                fold = Mathf.Sin(Mathf.PI * curl);
                tip = Vector2.Lerp(destination, hand, curl) + (side * .17f + Vector2.up * .11f) * fold;
                opacity = 1f - Mathf.InverseLerp(.36f, 1f, recoil);
            }
            DrawPin(pinAge);
        }
        else if (flight >= 0f)
        {
            float travel = flight * (1.32f - .32f * flight);
            swing = Mathf.Sin(Mathf.PI * travel);
            underTip = Vector2.Lerp(grip + forward * .20f, destination, travel) + side * (.15f * swing);
            tip = underTip + Vector2.up * (lift * (1f - travel) + .26f * swing);
            ground.Disc(Pixel(underTip), 1.8f, .85f, Dark, .45f - .18f * swing);
        }

        Vector2 start = Pixel(hand), end = Pixel(tip);
        Vector2 cross = new(-facing.y, facing.x);
        float slack = (1f - tension) * (1.1f + 3.1f * swing) + 3.5f * fold;
        DrawLinks(start, end, cross, slack, tension, opacity);
        DrawClasp(start, facing, tension, opacity);

        float turn = pinAge >= 0f ? -.28f * tension + 2.5f * fold : .48f * (1f - swing) - .94f * swing;
        Vector2 axis = facing * Mathf.Cos(turn) + cross * Mathf.Sin(turn);
        float flash = pinAge < 0f ? .64f + .36f * swing : 1f - Mathf.InverseLerp(0f, .095f, pinAge);
        DrawHead(end, axis, opacity, flash);

        if (appearance.Target > 1f)
        {
            float spread = appearance.At(elapsed, appearance.Seconds) - 1f;
            if (flight < 0f)
                DrawAnchorWarning(foot, windup, appearance.Target - 1f);
            else
                DrawAnchor(foot, hand, underTip, tip, spread, swing, pinAge, tension, recoil);
        }

        ground.Publish();
        metal.Publish();
    }

    /// <summary>先在实际钉点两侧展开贴地的扣翼投影，收在钉脚位置。</summary>
    /// <param name="foot">本段实际起脚处。</param>
    /// <param name="windup">起势进度。</param>
    /// <param name="spread">整个扣翼将张开的大小。</param>
    private void DrawAnchorWarning(Vector2 foot, float windup, float spread)
    {
        float opening = Mathf.SmoothStep(0f, 1f, windup) * spread;
        if (opening <= 0f) return;
        Vector2 root = Pixel(foot);
        Vector2 toe = Pixel(destination);
        Vector2 rear = Pixel(destination - forward * (opening * 1.90f));
        Vector2 nose = Pixel(destination + forward * (opening * 1.15f));
        ground.Bar(rear, nose, 2.8f, Dark, .84f);
        ground.Bar(Vector2.Lerp(rear, toe, .28f), nose, 1.1f, Gold, .88f);
        for (int wing = -1; wing <= 1; wing += 2)
        {
            Vector2 wingRoot = destination - forward * (opening * .74f);
            Vector2 edge = Pixel(wingRoot + side * (wing * opening * 1.46f));
            ground.Poly(Dark, .73f, root, edge, toe, Vector2.Lerp(toe, root, .5f));
            ground.Bar(edge, toe, 2.4f, Gold, .82f);
            ground.Bar(Vector2.Lerp(edge, toe, .62f), toe, 1.6f, Face, .92f);
        }
    }

    /// <summary>双翼金索从掌前张开，承力后两侧的扣环翻起，最后向真实脚点折回。</summary>
    /// <param name="foot">实际脚点，用于贴地投影。</param>
    /// <param name="hand">掌前金扣。</param>
    /// <param name="underTip">钉头当前在地面的投影。</param>
    /// <param name="tip">钉头当前可见位置。</param>
    /// <param name="spread">外观已经张开的倍率增量。</param>
    /// <param name="swing">在空中翻起的幅度。</param>
    /// <param name="pinAge">钉入后的世界秒数。</param>
    /// <param name="tension">绷索程度。</param>
    /// <param name="recoil">落脚收索进度。</param>
    private void DrawAnchor(Vector2 foot, Vector2 hand, Vector2 underTip, Vector2 tip, float spread, float swing,
        float pinAge, float tension, float recoil)
    {
        float fold = recoil < 0f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, recoil);
        float opening = spread * fold * Mathf.Max(swing, pinAge < 0f ? 0f : Mathf.Lerp(.7f, 1f, tension));
        float alpha = Mathf.Clamp01(opening * 2f);
        if (alpha <= 0f) return;

        Vector2 basePoint = recoil < 0f ? underTip : Vector2.Lerp(foot, destination, fold);
        Vector2 toe = Pixel(basePoint);
        Vector2 grip = Pixel(hand);
        Vector2 crown = Pixel(tip + Vector2.up * (opening * (1.74f - .52f * tension)));
        DrawAnchorBeam(basePoint, tip, opening, tension, alpha);
        for (int wing = -1; wing <= 1; wing += 2)
        {
            Vector2 heel = basePoint - forward * (opening * .74f) + side * (wing * opening * 1.46f);
            Vector2 heelPixel = Pixel(heel);
            ground.Poly(Dark, .58f * alpha, Pixel(foot), heelPixel, toe,
                Vector2.Lerp(Pixel(foot), toe, .55f));
            if (pinAge >= 0f)
            {
                float impact = 1f - Mathf.InverseLerp(.04f, .25f, pinAge);
                ground.Bar(toe, heelPixel, 1.4f, Gold, impact);
                ground.Bar(Vector2.Lerp(toe, heelPixel, .5f), heelPixel, .8f, Glint, impact);
            }

            Vector2 rim = Pixel(heel + Vector2.up * (opening * (.62f + .42f * tension)));
            Vector2 bend = Vector2.Lerp(grip, rim, .48f) + Vector2.up * (-opening * Density * (.53f - .31f * tension));
            float thickness = 2f + opening * 2.4f;
            DrawAnchorChain(grip, bend, thickness, alpha);
            DrawAnchorChain(bend, rim, thickness, alpha);

            Vector2 hinge = Vector2.Lerp(crown, toe, .58f);
            metal.Poly(Dark, alpha, toe, rim, crown, hinge);
            metal.Poly(wing < 0 ? Bronze : Gold, alpha, rim, crown, Vector2.Lerp(rim, toe, .44f), hinge);
            for (int rib = 1; rib <= 4; rib++)
            {
                float along = rib / 5f;
                Vector2 lip = Vector2.Lerp(rim, crown, along);
                Vector2 joint = Vector2.Lerp(Vector2.Lerp(rim, toe, .64f), hinge, along);
                metal.Bar(lip, joint, thickness * .46f, Dark, alpha);
                metal.Bar(lip, Vector2.Lerp(lip, joint, .54f), thickness * .22f, Gold, alpha);
            }
            metal.Bar(rim, crown, thickness * .62f, Face, alpha);
            metal.Bar(Vector2.Lerp(rim, crown, .42f), crown, thickness * .34f, Glint, alpha);
        }
        metal.Bar(toe, crown, 1.4f + opening * .9f, Gold, alpha);
    }

    /// <summary>用横贯钉腰的楔形铜梁把扣翼撑开，锁紧时梁身压低。</summary>
    /// <param name="basePoint">当前钉头的地面投影。</param>
    /// <param name="tip">钉尖当前可见位置。</param>
    /// <param name="opening">铜梁已经撑开的幅度。</param>
    /// <param name="tension">当前的绷索程度。</param>
    /// <param name="alpha">铜梁的可见程度。</param>
    private void DrawAnchorBeam(Vector2 basePoint, Vector2 tip, float opening, float tension, float alpha)
    {
        Vector2 rear = -forward * (opening * 1.90f);
        Vector2 nose = forward * (opening * 1.15f);
        Vector2 cheek = side * (opening * .24f);
        ground.Poly(Dark, .60f * alpha, Pixel(basePoint + rear), Pixel(basePoint + cheek),
            Pixel(basePoint + nose), Pixel(basePoint - cheek));

        Vector2 shoulder = tip + Vector2.up * (opening * Mathf.Lerp(.98f, .65f, tension));
        Vector2 back = Pixel(shoulder + rear);
        Vector2 front = Pixel(shoulder + nose);
        Vector2 rail = Pixel(shoulder + cheek + Vector2.up * (opening * .32f));
        Vector2 keel = Pixel(shoulder - cheek - Vector2.up * (opening * .33f));
        metal.Poly(Dark, alpha, back, rail, front, keel);
        metal.Poly(Bronze, alpha, back, Vector2.Lerp(back, rail, .92f), front, Vector2.Lerp(front, keel, .8f));
        metal.Bar(back, rail, 2.5f + 1.8f * opening, Face, alpha);
        metal.Bar(rail, front, 1.7f + 1.1f * opening, Gold, alpha);
        for (int plate = 1; plate <= 6; plate++)
        {
            float along = plate / 7f;
            Vector2 cap = Vector2.Lerp(back, front, along);
            Vector2 lower = Vector2.Lerp(cap, keel, .40f + .18f * Mathf.Sin(Mathf.PI * along));
            metal.Bar(cap, lower, 1.25f + opening * .8f, Dark, alpha);
            metal.Bar(cap, Vector2.Lerp(cap, lower, .36f), 1.1f + opening * .44f, Face, alpha);
        }
    }

    /// <summary>沿当前折线铺有接缝的暗铜节，把每节的亮面留在张力方向。</summary>
    /// <param name="from">当前段的起点。</param>
    /// <param name="to">当前段的末端。</param>
    /// <param name="thickness">当前索身半宽。</param>
    /// <param name="alpha">展开或收索时的可见程度。</param>
    private void DrawAnchorChain(Vector2 from, Vector2 to, float thickness, float alpha)
    {
        float length = Vector2.Distance(from, to);
        if (length < .1f) return;
        int links = Mathf.Max(1, Mathf.CeilToInt(length / (4f + thickness)));
        metal.Bar(from, to, thickness, Dark, alpha);
        for (int index = 0; index < links; index++)
        {
            Vector2 start = Vector2.Lerp(from, to, index / (float)links);
            Vector2 end = Vector2.Lerp(from, to, (index + .77f) / links);
            metal.Bar(start, end, thickness * .75f, index % 2 == 0 ? Gold : Bronze, alpha);
            metal.Bar(Vector2.Lerp(start, end, .2f), end, thickness * .31f, Face, alpha);
        }
    }

    /// <summary>用一段短硬反光压住真实钉点，余光沿来向留在地面。</summary>
    /// <param name="age">实际钉入以后过去的世界秒数。</param>
    private void DrawPin(float age)
    {
        float flash = 1f - Mathf.InverseLerp(.075f, .29f, age);
        if (flash <= 0f) return;

        Vector2 at = Pixel(destination);
        Vector2 axis = new Vector2(forward.x, -forward.y * .55f).normalized;
        Vector2 rim = new(-axis.y, axis.x);
        // 钉入后从受力点弹出两枚短金屑，绳索拉直时向两侧退去。
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector2 edge = rim * sign;
            Vector2 root = at + edge * (2f + 5f * (1f - flash));
            Vector2 end = at + edge * (9f + 3f * (1f - flash)) - axis * (sign > 0 ? 3f : 5f);
            Vector2 bend = Vector2.Lerp(root, end, .44f);
            ground.Poly(Dark, flash, root, bend + axis * 2.6f, end, bend - axis * 1.9f);
            ground.Poly(Gold, flash, root, bend + axis * 1.3f, end, bend - axis);
            ground.Bar(root, bend, .82f, Glint, flash);
        }
        ground.Poly(Dark, .78f * flash, at + axis * 2f, at - axis * 2.7f + rim * 1.5f,
            at - axis * 5f, at - axis * 2f - rim * .85f);
        ground.Bar(at - axis * 3.8f, at + axis * 2.2f, .83f, Gold, flash);
        ground.Bar(at - axis * 1.4f, at + axis * 1.9f, .58f, Glint, flash);
        ground.Bar(at - axis * 4.7f - rim * 1.55f, at - axis * 3.1f - rim * 1.55f, .5f, Face, flash);
    }

    /// <summary>弯索由短节接成，拉直时背光的暗接缝仍然可见。</summary>
    /// <param name="start">掌前扣的像素位置。</param>
    /// <param name="end">金索头的像素位置。</param>
    /// <param name="cross">画面中索身弓出的方向。</param>
    /// <param name="slack">目前的弧度幅度。</param>
    /// <param name="tension">从落点传回的拉直程度。</param>
    /// <param name="opacity">金属还留在画面中的程度。</param>
    private void DrawLinks(Vector2 start, Vector2 end, Vector2 cross, float slack, float tension, float opacity)
    {
        int count = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(start, end) / 4.6f));
        Vector2 from = start;
        for (int index = 1; index <= count; index++)
        {
            float along = index / (float)count;
            Vector2 to = Vector2.Lerp(start, end, along) +
                cross * (Mathf.Sin(Mathf.PI * along) * Mathf.Lerp(.66f, 1.34f, along) * slack);
            Vector2 seam = Vector2.Lerp(from, to, .78f);
            metal.Bar(from, to, 1.85f, Dark, opacity);
            metal.Bar(from, seam, (index % 2 == 0 ? 1.52f : 1.19f), Bronze, opacity);
            float lit = Mathf.Clamp01((along + tension - 1f) * 5f);
            metal.Bar(Vector2.Lerp(from, seam, .18f), seam, .91f, lit > .55f ? Glint : Face, opacity);
            from = to;
        }
    }

    /// <summary>在掌前画有厚度的小扣，承力时露出扣脊的金色亮面。</summary>
    /// <param name="at">扣与索接在一起的像素位置。</param>
    /// <param name="axis">扣所指的画面方向。</param>
    /// <param name="tension">当前拉力程度。</param>
    /// <param name="opacity">小扣随收索消失的程度。</param>
    private void DrawClasp(Vector2 at, Vector2 axis, float tension, float opacity)
    {
        Vector2 cross = new(-axis.y, axis.x);
        Vector2 back = at - axis * (2.2f + tension);
        metal.Poly(Dark, opacity, back + cross * 1.65f, at + cross * 1.5f, at + axis * 1.35f,
            at - cross * 1.45f, back - cross * 1.15f);
        metal.Bar(back + axis * .55f, at, .8f, Gold, opacity);
        metal.Bar(back - cross * .75f + axis * .55f, at - cross * .75f, .48f, Face, opacity);
    }

    /// <summary>用折角、暗面和小亮芯画出有厚度的钉头。</summary>
    /// <param name="at">尖头的实际投影。</param>
    /// <param name="axis">金属头当前指向。</param>
    /// <param name="opacity">收索消退程度。</param>
    /// <param name="flash">亮面的短闪程度。</param>
    private void DrawHead(Vector2 at, Vector2 axis, float opacity, float flash)
    {
        Vector2 cross = new(-axis.y, axis.x);
        float scale = 1.55f + .26f * flash;
        cross *= scale;
        axis *= scale;
        Vector2 shank = at - axis * 2.7f;
        metal.Poly(Dark, opacity, at, shank + cross * 2.25f, shank - axis * 1.9f + cross * 1.4f,
            shank - axis * 1.25f - cross * 1.6f, shank - cross * 1.35f);
        metal.Poly(Bronze, opacity, at, shank + cross * 1.3f, shank - axis * 1.1f + cross * .85f, shank);
        metal.Poly(Face, opacity, at, shank - cross * .98f, shank - axis * .95f - cross * .55f, shank);
        metal.Bar(Vector2.Lerp(shank, at, .34f), at - axis * .15f, .55f, Glint, flash * opacity);
    }

    /// <summary>把地图坐标换成画布中向下增长的像素坐标。</summary>
    /// <param name="point">平面或已加上画面高度的地图点。</param>
    private Vector2 Pixel(Vector2 point) =>
        new(size * .5f + (point.x - centre.x) * Density, size * .5f - (point.y - centre.y) * Density);

    /// <summary>和施放一起回收地面及金属画层。</summary>
    public void Dispose()
    {
        ground.Dispose();
        metal.Dispose();
    }
}
