using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.IceLanceCast;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class IceLanceDrawing : IDisposable
{
    /// <summary>原版相机上的整像素密度，地面画布要容下完整的瞄准线。</summary>
    private const int Density = 12;

    /// <summary>巨相的影子和高棱用各自较大的画布保住完整轮廓。</summary>
    private int GroundSize => crystalAppearance.Target > 1f ? 480 : 144;
    private int AirSize => crystalAppearance.Target > 1f ? 432 : 104;

    /// <summary>从深蓝外缘到青色冰面，再到短暂发白的反光。</summary>
    private const string Rim = "#172E50", DarkFace = "#2D638C", IceFace = "#529EC6",
        Crown = "#A2E6F3", Glint = "#F3FCFF", GroundShade = "#223E51";

    /// <summary>地面画线与影子，人物背后和面前分别画真正悬空的冰晶。</summary>
    private readonly PixelWorldCanvas ground, back, front;
    private readonly SpellAppearance crystalAppearance;
    private readonly Func<Vector2, bool> allows;
    private readonly Func<float, Vector3> tipAt;
    private Vector2 lineOrigin, forward, physical;
    private Vector3 endPoint;
    private float endAt, guideReach;
    private bool shattered;

    /// <summary>本帧两种坐标基准，地面不随高度上移。</summary>
    private Vector2 groundCentre, airCentre;

    /// <summary>碎屑以施放编号为种子，每次施放的散落略有不同。</summary>
    private int Seed { get; }

    /// <summary>出手方向的侧边，用于凝晶和碎片偏转。</summary>
    private Vector2 Side => new(-forward.y, forward.x);

    /// <summary>将三张画布交给本次施放回收。</summary>
    internal IceLanceDrawing(Transform root, int seed, SpellAppearance appearance,
        Func<Vector2, bool> allows, Func<float, Vector3> tipAt)
    {
        Seed = unchecked(seed * 163);
        crystalAppearance = appearance;
        this.allows = allows;
        this.tipAt = tipAt;
        ground = new PixelWorldCanvas(root, "冰棱 · 地面", RenderSortingLayerNames.Objects_4, -108,
            GroundSize, GroundSize, Density);
        back = new PixelWorldCanvas(root, "冰棱 · 后层", RenderSortingLayerNames.Objects_4, -62,
            AirSize, AirSize, Density);
        front = new PixelWorldCanvas(root, "冰棱 · 前层", RenderSortingLayerNames.EffectsTop_5, 1,
            AirSize, AirSize, Density);
    }

    /// <summary>收肩、向前送力和回正只改变原版整张人物贴图。</summary>
    /// <param name="actor">原版这一帧要画的人物。</param>
    /// <param name="renderer">原版整身贴图。</param>
    internal static bool PaintCaster(Actor actor, SpriteRenderer renderer, Vector2 forward, float time)
    {
        if (renderer.sprite == null || time >= RecoverAt) return false;
        Vector3 shift = BodyShift(forward, time);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .64f;
        bool right = Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip;
        FormNativeSpriteDeformation.SetAction(renderer, shift, shoulder, renderer.transform.position,
            scale, null, Vector2.zero, flipX: right);
        return true;
    }

    /// <summary>冰棱与整身动作共用的收势和送势。</summary>
    /// <param name="at">当前动作秒数。</param>
    private static Vector3 BodyShift(Vector2 forward, float at)
    {
        float pull = PixelMotion.EaseOut(Mathf.InverseLerp(.02f, .22f, at)) *
            (1f - Mathf.InverseLerp(.24f, ReleaseAt, at));
        float push = Mathf.InverseLerp(.27f, ReleaseAt, at) *
            (1f - PixelMotion.EaseOut(Mathf.InverseLerp(.39f, RecoverAt, at)));
        return (Vector3)forward * (.22f * push - .18f * pull) + Vector3.forward * (.06f * push - .12f * pull);
    }

    /// <summary>凝晶从短厚的晶芽长成带尖的整块冰。</summary>
    /// <param name="at">当前凝晶秒数。</param>
    private static float ChargeLength(float at) =>
        Mathf.Lerp(.32f, Length, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.06f, ReleaseAt, at)));

    /// <summary>从原版脚下和体高取掌前位置，同一个尖端直接进入飞行。</summary>
    /// <param name="at">当前凝晶秒数。</param>
    internal static Vector3 ChargeTip(Actor source, Vector2 forward, float at) =>
        SpatialActorPose.Foot(source) + BodyShift(forward, at) +
        (Vector3)forward * (LaunchLead - .22f - (Length - ChargeLength(at)) * .56f) +
        Vector3.forward * (SpatialActorPose.Height(source) * .60f);

    /// <summary>每帧先摆正地面和高度图层，再画主晶体和对应的余势。</summary>
    /// <param name="elapsed">本次施放经过的世界秒数。</param>
    internal void Draw(float elapsed, Vector3 point, Vector2 direction, Vector2 line, float reach, Vector2 scale,
        float stopAt = -1f, bool hit = false)
    {
        forward = direction;
        lineOrigin = line;
        guideReach = reach;
        physical = scale;
        endAt = stopAt;
        endPoint = point;
        shattered = hit;
        bool gathering = elapsed < ReleaseAt;
        Vector2 groundPoint = gathering ? lineOrigin + forward * (guideReach * .5f) : (Vector2)point;
        if (!gathering && crystalAppearance.Target > 1f)
            groundPoint = Vector2.Lerp(lineOrigin, point, .45f);
        groundCentre = Snap(groundPoint);
        airCentre = Snap((Vector2)point + Vector2.up * (shattered ? point.z * .5f : point.z));
        ground.Place(groundCentre, false);
        back.Place(airCentre, false);
        front.Place(airCentre, false);
        ground.Clear();
        back.Clear();
        front.Clear();

        if (crystalAppearance.Target > 1f)
        {
            DrawGrand(elapsed, point, gathering);
        }
        else if (gathering)
        {
            DrawGather(elapsed, point);
        }
        else
        {
            DrawWake(elapsed);
            if (endAt < 0f)
            {
                PixelWorldCanvas layer = forward.y > .3f && elapsed < ReleaseAt + .06f ? back : front;
                float glint = Mathf.InverseLerp(.02f, .19f, elapsed - ReleaseAt);
                DrawCrystal(layer, point, forward, Length * physical.y, HalfWidth * physical.x, 1f, glint);
                Shadow(point, Length * physical.y, 1f);
            }
            else if (shattered) DrawShatter(elapsed - endAt);
            else DrawMiss(elapsed - endAt);
        }

        ground.Publish();
        back.Publish();
        front.Publish();
    }

    /// <summary>脚边先露出窄而断续的飞行线，掌前的几片冰合成实芯。</summary>
    /// <param name="at">当前凝晶秒数。</param>
    /// <param name="tip">实际跟随人物的棱尖。</param>
    private void DrawGather(float at, Vector3 tip)
    {
        float alpha = Mathf.InverseLerp(.025f, .20f, at);
        for (float distance = LaunchLead + .3f; distance < guideReach - .20f; distance += .88f)
        {
            Vector2 point = lineOrigin + forward * distance;
            if (!allows(point)) continue;
            Vector2 from = OnGround(point), to = OnGround(point + forward * .24f);
            ground.Bar(from, to, .95f, GroundShade, .40f * alpha);
            ground.Bar(from, to, .60f, Crown, .56f * alpha);
        }

        PixelWorldCanvas layer = forward.y > .3f ? back : front;
        float length = ChargeLength(at) * physical.y;
        float join = Mathf.InverseLerp(.035f, .26f, at);
        float afterJoin = 1f - Mathf.InverseLerp(.22f, .29f, at);
        for (int index = 0; index < 3 && afterJoin > 0f; index++)
        {
            float side = (index - 1) * (.62f - join * .47f);
            Vector3 chip = tip + (Vector3)(Side * side - forward * (.21f + index * .12f)) +
                Vector3.forward * ((.27f - index * .21f) * (1f - join));
            Vector2 heading = (forward + Side * ((1 - index) * (1f - join))).normalized;
            DrawCrystal(layer, chip, heading, .29f + index * .035f, .09f, afterJoin * alpha, 0f);
        }

        DrawCrystal(layer, tip, forward, length, Mathf.Lerp(.16f, HalfWidth, join) * physical.x, alpha,
            Mathf.InverseLerp(.20f, ReleaseAt, at));
        Shadow(tip, length, alpha);
    }

    /// <summary>只从确实飞过的地方落下碎屑，已脱落的细片各自缩短并回暗。</summary>
    /// <param name="elapsed">本次施放经过的世界秒数。</param>
    private void DrawWake(float elapsed)
    {
        const float step = .045f;
        float last = endAt >= 0f ? endAt : elapsed;
        int first = Mathf.Max(0, Mathf.FloorToInt((elapsed - ReleaseAt - .28f) / step));
        for (int index = first; ReleaseAt + step * index < last; index++)
        {
            float born = ReleaseAt + step * index;
            float variety = PixelMotion.Noise(Seed, index);
            float age = Mathf.InverseLerp(born, born + .16f + variety * .10f, elapsed);
            if (age >= 1f) continue;
            float peel = (index % 2 == 0 ? 1f : -1f) * (.11f + variety * .30f * age);
            Vector3 chip = tipAt(born) + (Vector3)(Side * peel - forward * (Length * .79f * physical.y + .25f * age));
            chip.z = Mathf.Max(0f, chip.z - .24f * age * age);
            Vector2 streak = InAir(chip), tail = streak - new Vector2(forward.x, -forward.y) * (4f - age * 2.8f);
            front.Bar(tail, streak, .66f, variety > .58f ? Crown : IceFace, .68f * (1f - age));
        }
    }

    /// <summary>接触处只闪一拍，大片先沿来向掀开，小碎片向两侧掉落。</summary>
    /// <param name="age">从实际碰撞起经过的世界秒数。</param>
    private void DrawShatter(float age)
    {
        if (age >= ShatterTime) return;
        float flash = 1f - Mathf.InverseLerp(0f, .08f, age);
        if (flash > 0f)
        {
            Vector2 strike = InAir(endPoint);
            Vector2 along = new(forward.x, -forward.y);
            Vector2 across = new(-along.y, along.x);
            front.Poly(Crown, flash, strike + along * 3f, strike + across * 4f,
                strike - along * 8f, strike - across * 4f);
            front.Bar(strike - along * 5f, strike + along * 2f, .80f, Glint, flash);
            ground.Disc(OnGround(endPoint), 5f, 2.5f, Crown, flash * .24f / (1f + endPoint.z));
        }

        for (int index = 0; index < 10; index++)
        {
            bool heavy = index < 3;
            float variation = PixelMotion.Noise(Seed, 47 + index);
            float spread = PixelMotion.Noise(Seed, 78 + index) * 2f - 1f;
            float life = heavy ? .69f + .18f * variation : .29f + .32f * variation;
            float flight = age - (index % 3) * .018f;
            if (flight < 0f || flight >= life) continue;

            float advance = heavy ? .62f + variation * 1.28f : Mathf.Lerp(-1.05f, 1.65f, variation);
            Vector2 slide = forward * advance + Side * (spread * (heavy ? 1.55f : 1.15f));
            float travel = PixelMotion.EaseOut(flight / life);
            Vector3 chip = endPoint - (Vector3)forward * (index * .03f) + (Vector3)slide * travel;
            chip.z = Mathf.Max(0f, chip.z + (1.65f + .95f * variation) * flight - 8.8f * flight * flight);
            float fade = 1f - Mathf.InverseLerp(life * .55f, life, flight);
            float turn = spread * 1.6f + (spread < 0f ? -1f : 1f) * (3.5f + variation * 5f) *
                Mathf.Min(flight, .40f);
            Vector2 heading = forward * Mathf.Cos(turn) + Side * Mathf.Sin(turn);
            PixelWorldCanvas layer = chip.y > endPoint.y + .26f ? back : front;
            DrawCrystal(layer, chip, heading, heavy ? .44f + .20f * variation : .16f + .16f * variation,
                heavy ? .13f : .07f, fade, .15f);
            if (heavy) ground.Disc(OnGround(chip), 1.9f, 1f, GroundShade, .38f * fade / (1f + chip.z));
        }
    }

    /// <summary>掠空时只留下变窄的尖晶和原先掉下的冷屑。</summary>
    /// <param name="age">从到达飞行尽头起经过的世界秒数。</param>
    private void DrawMiss(float age)
    {
        float dissolve = Mathf.InverseLerp(0f, .22f, age);
        if (dissolve >= 1f) return;
        float fade = 1f - dissolve;
        Vector3 point = endPoint - Vector3.forward * (.19f * dissolve);
        DrawCrystal(front, point, forward, Length * physical.y * fade, HalfWidth * physical.x * (.2f + .8f * fade), fade, 1f);
        Shadow(point, Length * physical.y * fade, fade);
    }

    public void Dispose()
    {
        ground.Dispose();
        back.Dispose();
        front.Dispose();
    }

    /// <summary>用深边、宽侧面和狭亮面画成有厚度的冰棱，动光只沿一小段棱脊走。</summary>
    /// <param name="layer">对应实际前后遮挡的画层。</param>
    /// <param name="point">冰棱尖端的实际水平位置和高度。</param>
    /// <param name="heading">晶体长轴的方向。</param>
    /// <param name="length">整个晶体的长度。</param>
    /// <param name="width">晶肩的半宽。</param>
    /// <param name="opacity">退场时整块的透明度。</param>
    /// <param name="glint">高光从根部到尖端的进度。</param>
    private void DrawCrystal(PixelWorldCanvas layer, Vector3 point, Vector2 heading, float length, float width,
        float opacity, float glint)
    {
        if (opacity <= 0f) return;
        Vector2 tip = InAir(point);
        Vector2 axis = new(heading.x, -heading.y);
        Vector2 up = new(axis.y, -axis.x);
        if (up.y > 0f) up = -up;
        Vector2 span = axis * (length * Density), depth = up * (width * Density);
        Vector2 heel = tip - span, upperHeel = heel + span * .14f + depth * .53f;
        Vector2 lowerHeel = heel + span * .09f - depth * .52f;
        Vector2 upperShoulder = tip - span * .65f + depth * .99f;
        Vector2 lowerShoulder = tip - span * .53f - depth;
        Vector2 ridge = tip - span * .57f + depth * .12f;
        Vector2 innerHeel = heel + span * .12f, nose = tip - span * .06f;

        layer.Poly(Rim, opacity, tip, upperShoulder, upperHeel, heel, lowerHeel, lowerShoulder);
        layer.Poly(DarkFace, opacity, nose, ridge, innerHeel, lowerHeel + depth * .24f, lowerShoulder + depth * .28f);
        layer.Poly(IceFace, opacity, nose, ridge, innerHeel, upperHeel - depth * .16f, upperShoulder - depth * .19f);
        layer.Poly(Crown, opacity, nose, ridge, upperHeel - depth * .05f, upperShoulder - depth * .16f);
        if (length >= .32f)
        {
            Vector2 light = Vector2.Lerp(ridge, nose, glint);
            layer.Bar(light - span * .13f, light, .56f, Glint, opacity * .92f);
        }
    }

    /// <summary>冰棱底下的实地影子，随离地高度缩淡。</summary>
    /// <param name="point">投影所依据的棱尖。</param>
    /// <param name="length">当前有实体的晶体长度。</param>
    /// <param name="opacity">晶体散尽时同步减少影子。</param>
    private void Shadow(Vector3 point, float length, float opacity)
    {
        Vector2 tip = point;
        ground.Bar(OnGround(tip - forward * length * .90f), OnGround(tip - forward * length * .14f),
            1.25f, GroundShade, .43f * opacity / (1f + point.z));
    }

    /// <summary>画布挪动时固定到同一套世界像素格。</summary>
    /// <param name="point">画布未经对齐的中心。</param>
    private static Vector2 Snap(Vector2 point) =>
        new(Mathf.Round(point.x * Density) / Density, Mathf.Round(point.y * Density) / Density);

    /// <summary>从地图平面换算地面画布上的像素。</summary>
    /// <param name="point">实际地面位置。</param>
    private Vector2 OnGround(Vector2 point) =>
        new(GroundSize * .5f + (point.x - groundCentre.x) * Density,
            GroundSize * .5f - (point.y - groundCentre.y) * Density);

    /// <summary>把离地高度加到原版屏幕上方，并换算为空中画布像素。</summary>
    /// <param name="point">地图位置和离地高度。</param>
    private Vector2 InAir(Vector3 point) =>
        new(AirSize * .5f + (point.x - airCentre.x) * Density,
            AirSize * .5f - (point.y + point.z - airCentre.y) * Density);
}
