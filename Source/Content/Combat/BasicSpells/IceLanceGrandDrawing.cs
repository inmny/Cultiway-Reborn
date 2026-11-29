using PixelFx;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class IceLanceCast
{
    /// <summary>沿一条射线画地面的压冰和空中的分节晶脊，碎点跟随实际碰撞位置。</summary>
    /// <param name="at">本次施放已经经过的世界秒数。</param>
    /// <param name="point">掌前、飞行或实际收尾的棱尖。</param>
    /// <param name="gathering">冰棱仍在掌前凝结。</param>
    private void DrawGrand(float at, Vector3 point, bool gathering)
    {
        float material = crystalAppearance.At(at, crystalAppearance.Seconds);
        float size = Min(material - 1f, 7f);
        float after = Max(0f, at - endAt);
        float fade = endAt < 0f ? 1f : 1f - InverseLerp(.14f, shattered ? ShatterTime : MissTime, after);
        if (fade <= 0f) return;

        Vector2 origin = gathering
            ? Source.current_position
            : (Vector2)launchTip - forward * LaunchLead;
        float reached = gathering ? Range : Clamp(Vector2.Dot((Vector2)point - origin, forward), 0f, Range);
        float visible = gathering ? Range * PixelMotion.EaseOut(InverseLerp(.02f, ReleaseAt, at)) : reached;
        float spread = (.20f + size * .30f) * fade;
        DrawGrandFletching(origin, size, gathering ?
            InverseLerp(.04f, ReleaseAt, at) : 1f, fade * (endAt < 0f ? 1f : 1f - InverseLerp(.24f, .72f, after)));
        for (int index = 0; index < 15; index++)
        {
            float distance = .28f + index * .65f;
            float growth = Clamp01((visible - distance) / .65f);
            if (growth <= 0f) break;
            Vector2 foot = origin + forward * distance;
            if (!Allows(foot)) continue;
            float wing = (index % 2 == 0 ? 1f : -1f) * spread * growth;
            float opacity = fade * growth * (gathering ? .68f : .88f);
            Vector2 nose = OnGround(foot + forward * (.61f * growth));
            Vector2 heel = OnGround(foot - forward * .30f - Side * wing * .28f);
            Vector2 edge = OnGround(foot + Side * wing + forward * .18f);
            Vector2 farEdge = OnGround(foot - Side * wing * .61f + forward * .22f);
            Vector2 seam = OnGround(foot + Side * wing * .16f + forward * .14f);
            ground.Poly(Rim, opacity, heel, edge, nose, farEdge);
            ground.Poly(DarkFace, opacity, heel, seam, nose, farEdge);
            ground.Poly(IceFace, opacity, heel, edge, nose, seam);
            ground.Bar(edge, nose, 1.4f, Crown, opacity);
        }

        if (endAt >= 0f)
        {
            if (shattered) DrawGrandBreak(point, size, after);
            else DrawCrystal(front, point, forward, (Length + size * .40f) * fade, .20f + size * .14f, fade, .7f);
            return;
        }

        float length = gathering
            ? ChargeLength(at) + size * .66f
            : Min(reached + size * .68f, Length + size * .94f);
        float shoulder = (gathering ? InverseLerp(.03f, ReleaseAt, at) : 1f) * size;
        DrawCrystal(gathering && forward.y > .3f ? back : front, point, forward,
            length, .18f + shoulder * .22f, 1f, InverseLerp(.08f, ReleaseAt + .25f, at));
        Shadow(point, length, 1f);

        // 主脊的整块亮面从真实棱尖向后抬高，托住翻起的各节侧晶。
        float lift = shoulder * .50f;
        if (lift > .05f)
        {
            Vector3 keel = point - (Vector3)forward * (length * .88f);
            Vector3 peak = point - (Vector3)forward * (length * .54f) + Vector3.forward * lift;
            Vector3 shoulderEdge = point - (Vector3)forward * (length * .77f) +
                (Vector3)Side * (shoulder * .22f) + Vector3.forward * (lift * .46f);
            front.Poly(Rim, 1f, InAir(point), InAir(peak), InAir(shoulderEdge), InAir(keel));
            front.Poly(IceFace, 1f, InAir(point), InAir(peak), InAir(shoulderEdge));
            front.Bar(InAir(point), InAir(peak), 2.3f, Crown, 1f);
        }

        // 各节晶肩从尖端向后翻出，短棱立在厚芯上方。
        for (int index = 0; index < 5; index++)
        {
            float open = InverseLerp(.045f + index * .045f, .19f + index * .055f, at);
            if (open <= 0f) continue;
            float along = .22f + .14f * index;
            float height = (.25f + .75f * Mathf.Sin(index * .64f + .21f)) * shoulder * .62f * open;
            float lateral = (.28f + .11f * index) * shoulder * (index % 2 == 0 ? 1f : -.80f);
            Vector3 root = point - (Vector3)forward * (length * along);
            Vector3 wing = root - (Vector3)forward * (.18f + shoulder * .17f) + (Vector3)Side * lateral;
            Vector3 crest = wing + Vector3.forward * height + (Vector3)forward * (.35f + shoulder * .12f);
            Vector3 heel = root - (Vector3)forward * (.28f + shoulder * .14f);
            front.Poly(Rim, open, InAir(root), InAir(crest), InAir(wing), InAir(heel));
            Vector3 ridge = Vector3.Lerp(wing, heel, .52f) + Vector3.forward * (height * .14f);
            front.Poly(index % 2 == 0 ? Crown : IceFace, open, InAir(root), InAir(crest), InAir(ridge));
            front.Poly(DarkFace, open, InAir(crest), InAir(wing), InAir(ridge));
            front.Bar(InAir(root), InAir(crest), 1.55f, Glint, open * .88f);
        }
    }

    /// <summary>从施术点向后铺开凝晶时的冰羽，各段收势时从外缘回暗。</summary>
    /// <param name="origin">冰羽生长的施术点。</param>
    /// <param name="size">已展开的外观大小。</param>
    /// <param name="growth">由掌前向后长出的程度。</param>
    /// <param name="fade">碎裂后的剩余能见度。</param>
    private void DrawGrandFletching(Vector2 origin, float size, float growth, float fade)
    {
        const int feathers = 7;
        for (int index = 0; index < feathers; index++)
        {
            float tier = index / (float)(feathers - 1);
            float open = InverseLerp(tier * .47f, .49f + tier * .48f, growth);
            if (open <= 0f) break;
            float opacity = open * fade * Lerp(.92f, .58f, tier);
            Vector2 root = origin - forward * (size * (.07f + tier * 1.30f));
            if (!Allows(root)) continue;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 edge = root + (-forward * .31f + Side * side * (.22f + tier * .24f)) * (size * open);
                Vector2 edgeBase = root - forward * (size * .16f * open);
                Vector2 face = Vector2.Lerp(root, edge, .58f) + forward * (size * .08f * open);
                ground.Poly(Rim, opacity, OnGround(root), OnGround(edge), OnGround(edgeBase));
                ground.Poly(IceFace, opacity, OnGround(root), OnGround(edge), OnGround(face));
                ground.Bar(OnGround(root), OnGround(face), 1.5f, Crown, opacity);
            }
        }
    }

    /// <summary>宽晶从实际撞点折成两扇，先翻到高处，再向两侧落回地面。</summary>
    /// <param name="point">实际接触位置和高度。</param>
    /// <param name="size">已展开的外观大小。</param>
    /// <param name="age">发生碰撞后经过的世界秒数。</param>
    private void DrawGrandBreak(Vector3 point, float size, float age)
    {
        float flash = 1f - InverseLerp(0f, .13f, age);
        if (flash > 0f)
        {
            Vector2 contact = InAir(point);
            Vector2 along = new(forward.x, -forward.y);
            front.Poly(Glint, flash, contact + along * 4f, contact + Vector2.up * (5f + size * 3f),
                contact - along * (8f + size * 3f), contact - Vector2.up * 8f);
        }

        // 两大片棱板从触点分离，后面的碎晶按各自的时钟飞散。
        float turn = PixelMotion.EaseOut(InverseLerp(0f, .48f, age));
        float shellFade = 1f - InverseLerp(.19f, .55f, age);
        if (shellFade > 0f)
        {
            DrawLongSplinters(point, size, age, shellFade);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 tip = point + (Vector3)((Side * (side * .54f) + forward * .28f) * (size * turn));
                Vector3 heel = tip - (Vector3)forward * (size * (.65f - .22f * turn));
                Vector3 crest = heel + (Vector3)(forward * (size * .14f) + Side * (side * size * .17f)) +
                    Vector3.forward * (size * Lerp(.21f, .48f, Sin(turn * PI)));
                Vector3 seam = Vector3.Lerp(tip, heel, .49f) + Vector3.forward * (size * .09f);
                front.Poly(Rim, shellFade, InAir(tip), InAir(crest), InAir(heel), InAir(seam));
                front.Poly(IceFace, shellFade, InAir(tip), InAir(crest), InAir(seam));
                front.Bar(InAir(tip), InAir(crest), 1.8f, Crown, shellFade);
            }
        }

        for (int index = 0; index < 12; index++)
        {
            float step = index / 11f;
            float local = age - step * .16f;
            float life = .62f + PixelMotion.Noise(Seed, index + 19) * .10f;
            if (local < 0f || local >= life) continue;
            float travel = PixelMotion.EaseOut(local / life);
            float fade = 1f - InverseLerp(life * .55f, life, local);
            float side = index % 2 == 0 ? 1f : -1f;
            float span = size * Lerp(.30f, .74f, step);
            Vector3 shard = point + (Vector3)(Side * (side * span * travel) - forward * (step * size * .48f * travel));
            shard.z = Max(0f, Lerp(point.z, 0f, travel) + Sin(local / life * PI) * size * (.34f + .52f * step));
            Vector2 heading = (forward * Lerp(1f, -.42f, travel) + Side * (side * travel)).normalized;
            DrawCrystal(front, shard, heading, (.5f + size * Lerp(.36f, .14f, step)) * fade,
                .13f + size * .041f, fade, travel);
            Vector2 foot = OnGround(shard);
            ground.Bar(foot, foot - new Vector2(heading.x, -heading.y) * 15f, 2f,
                GroundShade, fade * .65f / (1f + shard.z));
        }
    }

    /// <summary>撞碎后，两侧成列的长晶片沿来向外翻，远端先折下。</summary>
    /// <param name="point">实际碰撞点。</param>
    /// <param name="size">已展开的巨相大小。</param>
    /// <param name="age">从实际碰撞开始的时间。</param>
    /// <param name="fade">晶板结束前的能见度。</param>
    private void DrawLongSplinters(Vector3 point, float size, float age, float fade)
    {
        for (int index = 0; index < 6; index++)
        {
            float tier = index / 5f;
            float rise = PixelMotion.EaseOut(InverseLerp(tier * .05f, .20f + tier * .055f, age));
            if (rise <= 0f) continue;
            float fall = InverseLerp(.29f - tier * .06f, .52f - tier * .06f, age);
            float side = index % 2 == 0 ? -1f : 1f;
            float reach = size * Lerp(.47f, 1.52f, tier) * rise;
            Vector3 basePoint = point + (Vector3)((forward * reach + Side * (side * reach * .30f)) *
                Lerp(1f, 1.11f, fall));
            basePoint.z = Lerp(point.z, .15f, fall);
            Vector3 tip = basePoint + (Vector3)(forward * (size * .43f * rise)) +
                Vector3.forward * (size * Lerp(.65f, .25f, tier) * rise * (1f - fall));
            Vector3 heel = basePoint - (Vector3)(forward * (size * .38f) +
                Side * (side * size * .13f));
            Vector3 ridge = Vector3.Lerp(basePoint, tip, .44f) + Vector3.forward * (size * .13f * (1f - fall));
            float opacity = fade * rise * (1f - fall);
            front.Poly(Rim, opacity, InAir(basePoint), InAir(tip), InAir(ridge), InAir(heel));
            front.Poly(IceFace, opacity, InAir(tip), InAir(ridge), InAir(heel));
            front.Bar(InAir(tip), InAir(ridge), 2f, Crown, opacity);
        }
    }
}
