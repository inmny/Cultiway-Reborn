using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Skills;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>保留原版整身，在真实脚点下面翻一层短厚的浪，再让细小余屑留在触过的浅水上。</summary>
internal sealed partial class WaveStrideDrawing : IDisposable
{
    /// <summary>画布覆盖整段行程和两侧的碎水。</summary>
    private const int CanvasSize = 80;
    private const float Density = 16f;

    /// <summary>由深青水腹过渡到卷起的本色、青白浪脊和泡沫。</summary>
    private const string Trough = "#285671", Body = "#2789A3", Face = "#50C8CB",
        Crest = "#A1EEE4", Foam = "#ECFFF5";

    /// <summary>疏开尾屑的实际脚程，每越过这一段水面才留一簇。</summary>
    private const float WakeSpacing = .18f;

    /// <summary>水屑留在它脱落时的浅水坐标，出生时点、侧向和寿命各不相同。</summary>
    /// <param name="point">实际浅水线段上的生成点。</param>
    /// <param name="born">这一簇水屑实际生成的时间。</param>
    /// <param name="lane">初始甩向左或右的幅度。</param>
    /// <param name="life">消退所需的世界秒数。</param>
    private readonly struct WakeChip(Vector2 point, float born, float lane, float life)
    {
        /// <summary>浅水线段上的生成点。</summary>
        internal readonly Vector2 Point = point;

        /// <summary>实际生成时点、侧向幅度和消退时间。</summary>
        internal readonly float Born = born, Lane = lane, Life = life;
    }

    /// <summary>已从真实水面经过的脚程中脱落的少量水屑。</summary>
    private readonly List<WakeChip> wake = new();

    /// <summary>贴地画层、固定在路线中间的坐标，以及下一簇尾屑要走的水面距离。</summary>
    private readonly PixelWorldCanvas ground;
    private readonly Vector2 drawingCenter;
    private float wakeDistance = .05f;

    /// <summary>实际经过的世界、行进方向和浪墙外观。</summary>
    private readonly MapBox map;
    private readonly Vector2 forward, side;
    private readonly SpellAppearance appearance;
    private readonly ConstructionWorldScope scope;
    private readonly string abilityId;
    private readonly int seed;

    /// <summary>实际脚点和最近一次绘制的世界秒数。</summary>
    private Vector2 foot;
    private float time, wetAt = -1f, landedAt = -1f;

    /// <summary>把水的像素交给原版地面画层，人物原图继续在水的上面。</summary>
    /// <param name="root">本次施放的画层根。</param>
    /// <param name="map">本次渡水所用的地图。</param>
    /// <param name="origin">真实的干岸起点。</param>
    /// <param name="destination">另一侧干岸的目标脚点。</param>
    /// <param name="appearance">浪墙的大小与增长时长。</param>
    /// <param name="scope">可选的任务许可。</param>
    /// <param name="abilityId">核对地块许可用的法术编号。</param>
    /// <param name="seed">水屑的随机起点。</param>
    internal WaveStrideDrawing(Transform root, MapBox map, Vector2 origin, Vector2 destination,
        SpellAppearance appearance, ConstructionWorldScope scope, string abilityId, int seed)
    {
        this.map = map;
        this.appearance = appearance;
        this.scope = scope;
        this.abilityId = abilityId;
        this.seed = seed;
        forward = (destination - origin).normalized;
        side = new Vector2(-forward.y, forward.x);
        drawingCenter = (origin + destination) * .5f;
        ground = new PixelWorldCanvas(root, "踏浪 · 脚下水花", RenderSortingLayerNames.EffectsBack_3,
            1, CanvasSize, CanvasSize, Density);
        ground.Place(drawingCenter, false);
        if (appearance.Target > 1f) CreateGrandDrawing(root);
    }

    /// <summary>以原版整身做收身、前倾滑行和压岸回正，脚点由实际位移推进。</summary>
    /// <param name="renderer">原版整身画面。</param>
    /// <param name="forward">人物沿脚程面对的方向。</param>
    /// <param name="preparation">收身的线性进度。</param>
    /// <param name="glide">滑行的线性进度，尚未起脚时小于零。</param>
    /// <param name="recovery">压岸的线性进度，尚未到岸时小于零。</param>
    internal static bool PaintBody(SpriteRenderer renderer, Vector2 forward, float preparation, float glide, float recovery)
    {
        if (renderer.sprite == null) return false;

        float tuck = Mathf.SmoothStep(0f, 1f, preparation);
        float lean = -.10f * tuck, squash = .18f * tuck;
        if (glide >= 0f)
        {
            glide = Mathf.Clamp01(glide);
            lean = Mathf.Lerp(.25f, .10f, glide);
            squash = .09f + .035f * Mathf.Sin(glide * Mathf.PI * 2f);
        }
        if (recovery >= 0f)
        {
            float press = 1f - Mathf.SmoothStep(0f, 1f, recovery);
            lean = .15f * press;
            squash = .27f * press;
        }

        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = scale * renderer.sprite.bounds.size.y * .64f;
        Vector2 shift = forward * (shoulder * lean);
        FormNativeSpriteDeformation.SetAction(renderer, new Vector3(shift.x, shift.y, -shoulder * squash),
            shoulder, renderer.transform.position, scale, null, Vector2.zero);
        return true;
    }

    /// <summary>从实际通过的湿线段按脚程留下水屑；不同侧的水屑依次起落。</summary>
    /// <param name="from">这一小步的起点。</param>
    /// <param name="to">这一小步的终点。</param>
    /// <param name="enter">触到浅水的比例。</param>
    /// <param name="leave">离开浅水的比例。</param>
    /// <param name="previous">这一小步开始的世界秒数。</param>
    /// <param name="elapsed">确认这一小步的世界秒数。</param>
    internal void NoteWater(Vector2 from, Vector2 to, float enter, float leave, float previous, float elapsed)
    {
        if (wetAt < 0f) wetAt = Mathf.Lerp(previous, elapsed, enter);
        waterRoot = Vector2.Lerp(from, to, (enter + leave) * .5f);
        float stride = Vector2.Distance(from, to);
        float distance = stride * (leave - enter);
        while (wakeDistance < distance)
        {
            float point = enter + wakeDistance / stride;
            int index = wake.Count;
            float lane = (.17f + .19f * PixelMotion.Noise(seed, 2 * index)) * (index % 2 == 0 ? 1f : -1f);
            float life = .12f + .13f * PixelMotion.Noise(seed, 2 * index + 1);
            wake.Add(new WakeChip(Vector2.Lerp(from, to, point), Mathf.Lerp(previous, elapsed, point), lane, life));
            wakeDistance += WakeSpacing;
        }
        wakeDistance -= distance;
    }

    /// <summary>在原版刚显示的脚点下画这一帧，先落散开的水屑，再压上连续的浪头。</summary>
    /// <param name="point">已确认的真实脚点。</param>
    /// <param name="elapsed">本渡经过的世界秒数。</param>
    /// <param name="bankAt">到岸时点，尚未到岸时小于零。</param>
    /// <param name="recovery">压岸阶段的总时长。</param>
    /// <param name="markGrandWave">可选的浪墙长成记录，依次交付浪根、宽和高。</param>
    internal void Draw(Vector2 point, float elapsed, float bankAt, float recovery,
        Action<Vector2, float, float> markGrandWave = null)
    {
        if (wetAt < 0f) return;

        foot = point;
        time = elapsed;
        landedAt = bankAt;
        ground.Clear();
        foreach (WakeChip chip in wake)
        {
            float age = (time - chip.Born) / chip.Life;
            if (age <= 0f || age >= 1f) continue;

            Vector2 below = chip.Point - forward * (.08f + .30f * age) + side * (chip.Lane * (1f + .56f * age));
            if (WaveStrideCast.TileAt(map, below)?.Type != TileLibrary.shallow_waters) continue;
            Vector2 pixel = Pixel(below);
            float spread = Mathf.Sin(age * Mathf.PI);
            float opacity = 1f - age * age;
            ground.Disc(pixel, 1.7f - .65f * age, .84f, Trough, opacity);
            pixel.y -= 1.8f * spread;
            ground.Box(pixel.x, pixel.y, age < .48f ? 2f : 1f, 1f, age < .26f ? Crest : Face, opacity);
        }

        if (landedAt < 0f) DrawCrest();
        else DrawBank((time - landedAt) * (WaveStrideCast.Recovery / recovery));
        ground.Publish();
        if (grandSurface != null) DrawGrandWave(recovery, markGrandWave);
    }

    /// <summary>释放这一次渡水的所有画层。</summary>
    public void Dispose()
    {
        grandWall?.Dispose();
        grandSurface?.Dispose();
        ground.Dispose();
    }

    /// <summary>俯视浪头绕脚折向前方。青白卷面连续，两翼错时翻起，后侧保留较深的水腹。</summary>
    private void DrawCrest()
    {
        float age = time - wetAt;
        float opening = Mathf.SmoothStep(.48f, 1f, age / .065f);
        float roll = Mathf.Sin(age * 31f);
        float width = (.45f + .045f * roll) * opening;
        float nose = (.33f + .055f * roll) * opening;
        float erode = Mathf.Clamp01(age / .33f);
        float tail = Mathf.Lerp(-.52f, -.38f, erode) * opening;
        Vector2 At(float along, float across) => Pixel(foot + forward * along + side * (across * width));

        ground.Poly(Trough, .97f, At(tail, -.78f), At(-.08f, -1.06f), At(nose * .67f, -.88f),
            At(nose, -.29f), At(nose * .94f, .43f), At(nose * .34f, .86f), At(-.19f, 1.08f),
            At(tail * .82f, .78f), At(tail * .63f, .31f), At(tail * .95f, -.02f));
        ground.Poly(Body, 1f, At(tail * .86f, -.70f), At(-.03f, -.92f), At(nose * .84f, -.62f),
            At(nose * .92f, .26f), At(nose * .22f, .79f), At(-.19f, .90f), At(tail * .77f, .64f),
            At(-.25f, .18f));
        ground.Poly(Face, 1f, At(-.30f, -.75f), At(nose * .39f, -.82f), At(nose, -.38f),
            At(nose * .95f, .30f), At(nose * .38f, .76f), At(-.17f, .93f),
            At(-.22f, .61f), At(nose * .39f, .21f), At(nose * .45f, -.29f));
        ground.Poly(Crest, 1f, At(-.20f + .043f * roll, -.77f), At(nose * .45f, -.81f), At(nose, -.39f),
            At(nose * .97f, .20f), At(nose * .47f, .64f), At(-.12f, .86f),
            At(-.08f, .62f), At(nose * .70f, .20f), At(nose * .69f, -.25f));
        ground.Poly(Foam, 1f, At(nose * .44f, -.64f), At(nose * .85f, -.48f), At(nose + .035f, -.24f),
            At(nose, .16f), At(nose * .73f, .44f), At(nose * .73f, .03f));
    }

    /// <summary>浪峰到达真实落脚点才向岸上压平，两侧相继散开。</summary>
    /// <param name="age">自压岸以来经过的世界秒数。</param>
    private void DrawBank(float age)
    {
        float press = PixelMotion.EaseOut(Mathf.Clamp01(age / .155f));
        if (press >= 1f) return;

        float width = .46f + .30f * press;
        float depth = .30f * (1f - .62f * press);
        float opacity = 1f - press * press;
        Vector2 At(float along, float across) =>
            Pixel(foot + forward * (depth * along + .13f * press) + side * (width * across));

        ground.Poly(Trough, opacity, At(-1.1f, -.90f), At(.55f, -1f), At(1.20f, -.52f),
            At(1.1f, .29f), At(.7f, .78f), At(-.55f, 1f), At(-.82f, .52f), At(-.63f, -.16f));
        ground.Poly(Body, opacity, At(-.72f, -.86f), At(.48f, -.96f), At(1.07f, -.50f),
            At(.97f, .33f), At(.62f, .75f), At(-.42f, .78f), At(-.35f, -.02f));
        ground.Poly(Crest, opacity, At(-.24f, -.86f), At(.72f, -.83f), At(1.18f, -.42f),
            At(1.03f, .29f), At(.47f, .72f), At(.46f, .25f), At(.65f, -.22f));
        if (press < .66f)
            ground.Bar(At(1.03f, -.48f), At(.94f, .10f), 1f, Foam, opacity);
    }

    /// <summary>把真实地图坐标换成向下数行的画布像素。</summary>
    /// <param name="point">水面或脚下的地图坐标。</param>
    private Vector2 Pixel(Vector2 point) => new(
        CanvasSize * .5f + (point.x - drawingCenter.x) * Density,
        CanvasSize * .5f - (point.y - drawingCenter.y) * Density);
}
