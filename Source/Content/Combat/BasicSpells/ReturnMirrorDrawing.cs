using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>用短弧、暗背和扫过的一束亮光画出翻转的金属镜片。</summary>
internal sealed class ReturnMirrorDrawing : IDisposable
{
    /// <summary>画布大小、每格像素数和镜面的细分数量。</summary>
    private const int Side = 80, GrandSide = 704, Density = 12, Strips = 10;

    /// <summary>镜缘、暗背、反光面以及触点亮色。</summary>
    private const string Shadow = "#253044", Edge = "#30364B", Bronze = "#7A573D", Rim = "#E2B674",
        Blue = "#648FA7", Silver = "#A1C4CB", Glint = "#D3E5D8", White = "#FFF6CC";

    /// <summary>画布中央对齐镜心的地面位置。</summary>
    private readonly Vector2 origin;

    /// <summary>本镜的地面影与离地镜片。</summary>
    private readonly PixelWorldCanvas ground, sheet;

    /// <summary>锁定的镜心、正面朝向和本次余屑种子。</summary>
    private Vector2 centre, facing;
    private readonly int seed;

    /// <summary>本次真实屏障相对原术的尺寸与翻立时点。</summary>
    private readonly float scale, rise;

    /// <summary>镜棱的目标尺寸和逐层展开的时长。</summary>
    private readonly SpellAppearance appearance;

    /// <summary>最近一次拦截的实际位置和时点。</summary>
    private (Vector3 Point, float Time)? strike;

    /// <summary>记住真实挡点，给翻立中的镜片一拍短闪。</summary>
    /// <param name="point">实际拦截点和离地高度。</param>
    /// <param name="age">实际拦截时的招式进度。</param>
    internal void Strike(Vector3 point, float age) => strike = (point, age);

    /// <summary>把画层固定在实际屏障的位置。</summary>
    /// <param name="root">当前世界画根。</param>
    /// <param name="centre">实际镜心。</param>
    /// <param name="facing">实际出手方向。</param>
    /// <param name="seed">本次施放的稳定种子。</param>
    /// <param name="scale">镜片相对原术的大小。</param>
    /// <param name="rise">屏障实际翻立所需秒数。</param>
    /// <param name="appearance">镜棱的增长画法。</param>
    internal ReturnMirrorDrawing(Transform root, Vector2 centre, Vector2 facing, int seed, float scale, float rise,
        SpellAppearance appearance)
    {
        this.seed = seed;
        this.scale = scale;
        this.rise = rise;
        this.appearance = appearance;
        int side = appearance.Target > 1f ? GrandSide : Side;
        origin = new Vector2(side / 2f, side / 2f);
        ground = new PixelWorldCanvas(root, "返镜 · 镜影", RenderSortingLayerNames.Objects_4, -108, side, side, Density);
        sheet = new PixelWorldCanvas(root, "返镜 · 镜片", RenderSortingLayerNames.EffectsTop_5, 0, side, side, Density);
        Place(centre, facing);
    }

    internal void Place(Vector2 centre, Vector2 facing)
    {
        this.centre = centre;
        this.facing = facing;
        ground.Place(centre, false);
        sheet.Place(centre, false);
    }

    /// <summary>先画偏转时露出的厚边与镜面，再从真正的反射点画短闪与余屑。</summary>
    /// <param name="age">实际受理后经过的秒数。</param>
    /// <param name="closing">收镜后经过的秒数，负数表示尚未收镜。</param>
    /// <param name="contacts">各次实际反射的位置、方向及发生时点。</param>
    internal void Draw(float age, float closing, IReadOnlyList<(Vector3 Point, Vector3 Outgoing, float Time)> contacts)
    {
        ground.Clear();
        sheet.Clear();
        float open = PixelMotion.EaseOut(age / rise);
        float folded = PixelMotion.EaseOut(Mathf.Max(0f, closing) / .14f);
        float spread = open * (1f - folded);
        if (appearance.Target > 1f && spread > .015f)
            DrawGrand(age, spread);
        if (spread > .015f)
        {
            float turn = .78f * (1f - open) - .94f * folded;
            float cosine = Mathf.Cos(turn), sine = Mathf.Sin(turn);
            var normal = new Vector2(facing.x * cosine - facing.y * sine, facing.x * sine + facing.y * cosine);
            var along = new Vector2(-normal.y, normal.x);
            float width = scale * ReturnMirrorCast.HalfWidth * (.30f + .70f * spread);
            float middle = ((ReturnMirrorCast.Middle - ReturnMirrorCast.Lift) * scale + ReturnMirrorCast.Lift) * (.43f + .57f * spread);
            float halfHeight = scale * ReturnMirrorCast.HalfHeight * (.08f + .92f * spread);
            float pitch = .32f + .62f * (1f - spread);
            float opacity = 1f - folded * .72f;
            float band = Mathf.Lerp(-1.65f, 1.59f, Mathf.Clamp01(age / .29f)) - 2.55f * folded;
            Vector2 shadow = Project(facing * .07f, 0f);
            Vector2 side = Project(along * width * .9f, 0f) - origin;
            ground.Bar(shadow - side, shadow + side, 1.25f, Shadow, .29f * opacity);

            /// <summary>把镜面上一点投影到原版俯视画面，镜面向中间轻微拱起。</summary>
            /// <param name="edge">沿镜缘的横向比例。</param>
            /// <param name="height">从镜顶到镜底的比例。</param>
            /// <param name="depth">正面与暗背之间的偏移。</param>
            Vector2 Face(float edge, float height, float depth = 0f)
            {
                float round = Mathf.Sqrt(1f - .94f * edge * edge);
                float vertical = (1f - 2f * height) * halfHeight * round;
                float curve = scale * (ReturnMirrorCast.Surface - .135f * edge * edge);
                return Project(along * (edge * width) + normal * (curve + depth - vertical * pitch),
                    middle + vertical);
            }

            for (int index = 0; index < Strips; index++)
            {
                float left = -1f + 2f * index / Strips;
                float right = -1f + 2f * (index + 1) / Strips;
                Vector2 bottomLeft = Face(left, 1f), bottomRight = Face(right, 1f);
                Vector2 backLeft = Face(left, 1f, -.25f), backRight = Face(right, 1f, -.25f);
                sheet.Poly(Edge, opacity, Face(left, 0f, -.25f), Face(right, 0f, -.25f), backRight, backLeft);
                sheet.Poly(Bronze, opacity, bottomLeft, bottomRight, backRight, backLeft);
            }

            for (int strip = 0; strip < Strips; strip++)
            {
                int index = along.y > 0f ? Strips - 1 - strip : strip;
                float left = -1f + 2f * index / Strips;
                float right = -1f + 2f * (index + 1) / Strips;
                Vector2 topLeft = Face(left, 0f), topRight = Face(right, 0f);
                Vector2 bottomLeft = Face(left, 1f), bottomRight = Face(right, 1f);
                sheet.Poly(Blue, opacity, topLeft, topRight, bottomRight, bottomLeft);
                sheet.Poly(Silver, opacity, topLeft, topRight, Face(right, .60f - .18f * right),
                    Face(left, .60f - .18f * left));
                float bandLeft = (left - band) * 1.56f + .47f;
                float bandRight = (right - band) * 1.56f + .47f;
                if (bandRight >= .08f && bandLeft <= .90f)
                {
                    sheet.Poly(Glint, .94f * opacity, Face(left, Mathf.Clamp(bandLeft - .13f, .12f, .89f)),
                        Face(right, Mathf.Clamp(bandRight - .13f, .12f, .89f)),
                        Face(right, Mathf.Clamp(bandRight + .13f, .12f, .89f)),
                        Face(left, Mathf.Clamp(bandLeft + .13f, .12f, .89f)));
                }
                sheet.Bar(topLeft, topRight, .72f, index is 4 or 5 ? White : Rim, opacity);
                sheet.Bar(bottomLeft, bottomRight, .60f, Edge, opacity);
            }
        }

        if (strike is { } impact)
        {
            float contactAge = age - impact.Time;
            float flashLife = appearance.Target > 1f ? .24f : .12f;
            if (contactAge >= 0f && contactAge < flashLife)
            {
                Vector2 at = Project((Vector2)impact.Point - centre, impact.Point.z);
                float fade = 1f - contactAge / flashLife;
                float reach = appearance.Target > 1f ? Mathf.Lerp(13f, 28f, 1f - fade) : 4f;
                sheet.Bar(at + new Vector2(-reach, reach), at + new Vector2(reach, -reach),
                    appearance.Target > 1f ? 3f : 1.2f, Rim, fade);
                if (appearance.Target > 1f)
                    sheet.Bar(at + new Vector2(-reach, -reach) * .6f,
                        at + new Vector2(reach, reach) * .6f, 2f, White, fade);
                sheet.Box(at.x - 1f, at.y - 1f, 3f, 3f, White, fade);
            }
        }
        for (int index = 0; index < contacts.Count; index++)
        {
            var contact = contacts[index];
            float sinceContact = Mathf.Max(0f, age - contact.Time);
            if (sinceContact < ReturnMirrorCast.Tail)
                DrawReflection(contact.Point, contact.Outgoing, sinceContact);
        }
        ground.Publish();
        sheet.Publish();
    }

    /// <summary>从镜心分左右升起有棱角的镜纹。最外侧最晚立起，也最早收低。</summary>
    /// <param name="age">翻镜后已经经过的秒数。</param>
    /// <param name="spread">镜面当前有效的展开比例。</param>
    private void DrawGrand(float age, float spread)
    {
        float span = Mathf.Clamp((appearance.At(age, appearance.Seconds) - 1f) * 1.7f, 0f, 13.5f);
        var along = new Vector2(-facing.y, facing.x);
        for (int side = -1; side <= 1; side += 2)
        for (int rib = 8; rib >= 1; rib--)
        {
            float step = rib / 8f;
            float unfold = PixelMotion.EaseOut((age - .021f * rib) / .19f);
            float growth = spread * unfold;
            if (growth <= .015f) continue;
            Vector2 wing = along * side;
            Vector2 foot = wing * (span * step * growth) - facing * (step * step * 2.4f * growth);
            float height = span * Mathf.Sin(Mathf.PI * (.19f + step * .63f)) * growth * .82f;
            float width = (.6f + span * .065f) * growth;
            float thickness = (1.15f + 1.1f * step) * growth;
            Vector2 toe = Project(foot - wing * width - facing * thickness, 0f);
            Vector2 basePoint = Project(foot - wing * width + facing * thickness * .5f, 0f);
            Vector2 heel = Project(foot + wing * width + facing * thickness * .5f, 0f);
            Vector2 rearHeel = Project(foot + wing * width - facing * thickness, 0f);
            ground.Poly(Shadow, .47f * growth, toe, basePoint, heel, rearHeel);
            ground.Bar(basePoint, heel, 1.8f, Bronze, growth * .85f);
            Vector2 shoulder = Project(foot - wing * width + facing * thickness * .4f, height * .58f);
            Vector2 crown = Project(foot - wing * width * .25f + facing * thickness * .35f, height);
            Vector2 lip = Project(foot + wing * width * .8f + facing * thickness * .45f, height * .76f);
            Vector2 back = Project(foot - wing * width * .25f - facing * thickness * .75f, height * .91f);
            Vector2 backLip = Project(foot + wing * width * .8f - facing * thickness * .65f, height * .72f);
            sheet.Poly(Edge, .95f * growth, toe, back, backLip, rearHeel);
            sheet.Poly(Bronze, .94f * growth, rearHeel, backLip, lip, heel);
            sheet.Poly(Blue, .96f * growth, basePoint, shoulder, crown, lip, heel);
            sheet.Poly(Silver, .93f * growth, shoulder, crown, lip, Vector2.Lerp(basePoint, heel, .76f));
            sheet.Poly(Glint, .90f * growth, back, crown, lip, backLip);
            sheet.Bar(crown, lip, 2.1f, (rib + side) % 3 == 0 ? White : Rim, .98f * growth);
            sheet.Bar(shoulder, Vector2.Lerp(lip, heel, .4f), 1.25f, Glint, .87f * growth);
        }
    }

    /// <summary>从真实触点发亮，让少量金色碎光顺着折返方向散开。</summary>
    /// <param name="contact">镜上实际触点。</param>
    /// <param name="outgoing">折返后的单位方向。</param>
    /// <param name="age">反射后经过的秒数。</param>
    private void DrawReflection(Vector3 contact, Vector3 outgoing, float age)
    {
        Vector2 at = Project((Vector2)contact - centre, contact.z);
        float flash = 1f - Mathf.Clamp01(age / .085f);
        if (flash > 0f)
        {
            sheet.Disc(at, 4.0f + (1f - flash) * 2f, 2.7f, Rim, flash * .68f);
            sheet.Box(at.x - 2f, at.y - 1f, 5f, 2f, White, flash);
            sheet.Box(at.x - 1f, at.y - 3f, 2f, 6f, White, flash);
        }

        Vector2 kick = Project(outgoing, outgoing.z) - origin;
        Vector2 side = new(-kick.y, kick.x);
        for (int index = 0; index < 8; index++)
        {
            float pace = PixelMotion.Noise(seed, index * 3);
            float angle = 2f * PixelMotion.Noise(seed, index * 3 + 1) - 1f;
            float life = Mathf.Lerp(.095f, ReturnMirrorCast.Tail, PixelMotion.Noise(seed, index * 3 + 2));
            if (age >= life) continue;
            Vector2 trail = (kick * (.45f + pace) + side * (angle * .56f)) * (age * 6.2f);
            Vector2 spark = at + trail + Vector2.down * (age * (7f - 13f * age));
            float opacity = 1f - age / life;
            sheet.Bar(spark - trail.normalized * (1f + pace) + Vector2.left * .2f, spark,
                .52f, index % 3 == 0 ? White : Rim, opacity);
            sheet.Box(spark.x, spark.y, 1f, 1f, Glint, opacity);
        }
    }

    /// <summary>将地图偏移和离地高度换成画布像素。</summary>
    /// <param name="offset">相对镜心的地图偏移。</param>
    /// <param name="height">高于地面的高度。</param>
    private Vector2 Project(Vector2 offset, float height) =>
        origin + new Vector2(offset.x, -offset.y - height) * Density;

    /// <summary>释放镜影和镜面画布。</summary>
    public void Dispose()
    {
        ground.Dispose();
        sheet.Dispose();
    }
}
