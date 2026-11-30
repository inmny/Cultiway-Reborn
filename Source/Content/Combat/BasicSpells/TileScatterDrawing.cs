using System;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using Object = UnityEngine.Object;
using static Cultiway.Content.Combat.BasicSpells.TileScatterCast;

namespace Cultiway.Content.Combat.BasicSpells;

/// <summary>按实际挂点、短弧和触点绘制厚瓦，用原版投射物影子交代离地距离。</summary>
internal sealed partial class TileScatterDrawing : IDisposable
{
    /// <summary>画布用与原版像素接近的尺度，无发光层。</summary>
    private const int Size = 160, Density = 16;

    /// <summary>陶瓦暗缘、厚边、瓦面、晒亮处与新断口的干色。</summary>
    private const string Rim = "#422923", Under = "#713D30", Face = "#AF6047",
        Ridge = "#CA7D54", Cut = "#E5B795", Dust = "#AA785F";

    /// <summary>脚边碎片、人物后侧和人物前侧的原版画层，以及三处原版投影。</summary>
    private PixelWorldCanvas ground, back, front;
    private readonly SpriteRenderer[] shadows;
    private Vector2 canvasCentre;
    private readonly Vector2 origin, forward;
    private readonly int id;
    private readonly SpellAppearance appearance;
    private readonly Func<Vector2, float> GroundAt;
    private readonly Func<Vector3, Vector2, bool> OnSplash;
    private readonly float radius;
    private float time;

    /// <summary>使用原版投射物的影子贴图和原版影子预制体。</summary>
    internal TileScatterDrawing(Transform root, Vector2 origin, Vector2 forward, int count, int id, SpellAppearance appearance,
        Func<Vector2, float> groundAt, Func<Vector3, Vector2, bool> onSplash, float radius)
    {
        this.origin = origin;
        this.forward = forward;
        this.id = id;
        this.appearance = appearance;
        GroundAt = groundAt;
        OnSplash = onSplash;
        this.radius = radius;
        shadows = new SpriteRenderer[count];
        Vector2 centre = origin + forward * 1.8f + Vector2.up * .45f;
        canvasCentre = new(Mathf.Round(centre.x * Density) / Density, Mathf.Round(centre.y * Density) / Density);
        ground = new PixelWorldCanvas(root, "瓦雨 · 地碎", RenderSortingLayerNames.Objects_4, -107,
            Size, Size, Density);
        back = new PixelWorldCanvas(root, "瓦雨 · 身后", RenderSortingLayerNames.Objects_4, -62,
            Size, Size, Density);
        front = new PixelWorldCanvas(root, "瓦雨 · 身前", RenderSortingLayerNames.EffectsTop_5, 1,
            Size, Size, Density);
        ground.Place(canvasCentre, false);
        back.Place(canvasCentre, false);
        front.Place(canvasCentre, false);
        if (appearance.Target > 1f) CreateGrandDrawing(root);

        var prefab = Resources.Load<GameObject>("civ/p_shadow");
        Sprite sprite = SpriteTextureLoader.getSprite("shadows/projectiles/shadow_ball");
        if (prefab == null || sprite == null) return;
        for (int index = 0; index < shadows.Length; index++)
        {
            var shadow = Object.Instantiate(prefab, root).GetComponent<SpriteRenderer>();
            shadow.sprite = sprite;
            shadow.enabled = false;
            shadows[index] = shadow;
        }
    }

    /// <summary>从收肩到三拍送腕再回正的同一份偏移，人物与瓦片挂点共用。</summary>
    /// <param name="at">自受理经过的世界秒数。</param>
    internal static Vector3 Drive(float at, Vector2 forward, Flight[] flights)
    {
        float first = flights[0].ReleaseAt, last = flights[^1].ReleaseAt;
        float pull = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0f, first, at));
        float push = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.055f, first, at)) *
            (1f - PixelMotion.EaseOut(Mathf.InverseLerp(last, RecoverAt, at)));
        float taps = 0f;
        foreach (Flight flight in flights)
            taps += Mathf.Max(0f, 1f - Mathf.Abs(at - flight.ReleaseAt) / .046f);
        return (Vector3)forward * (.13f * push + .10f * taps - .13f * pull) +
            Vector3.forward * (.045f * taps - .065f * pull);
    }

    /// <summary>沿点选方向画原版整身的短收肩和前伸，回正后归还原图。</summary>
    /// <param name="actor">正在绘制的原版人物。</param>
    /// <param name="renderer">人物当前整身贴图。</param>
    internal static bool PaintPose(Actor actor, SpriteRenderer renderer, Vector2 forward, float time, Flight[] flights)
    {
        if (renderer.sprite == null || time >= RecoverAt) return false;
        Vector3 shift = Drive(time, forward, flights);
        float lean = Vector2.Dot(shift, forward);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .58f;
        FormNativeSpriteDeformation.SetAction(renderer, shift, shoulder, renderer.transform.position, scale,
            null, new Vector2(lean * .26f, shift.z * .45f), flipX: FacesRight(actor, forward));
        return true;
    }

    /// <summary>画持瓦、空中的实瓦和已经发生的真实碎裂，每枚瓦只处于其中一段。</summary>
    internal void Draw(float at, bool alive, float sourceY, Flight[] flights, Func<float, int, Vector3> handAt,
        int indexOffset, int stackAbove)
    {
        time = at;
        ground.Clear();
        back.Clear();
        front.Clear();
        for (int index = 0; index < flights.Length; index++)
        {
            Flight flight = flights[index];
            if (flight.Hit.Kind != Surface.None)
            {
                DrawShatter(index, indexOffset + index, flight);
                continue;
            }

            if (!flight.Released && (!alive || time < .055f)) continue;
            Vector3 point = flight.Released ? flight.At(time) : handAt(time, index);
            float travel = flight.Released ? Mathf.InverseLerp(flight.ReleaseAt, flight.ReleaseAt + flight.Duration, time) : 0f;
            Vector2 direction = flight.Released ? flight.Direction : forward;
            bool behind = point.y > sourceY + .12f || direction.y > .22f && travel < .20f;
            if (!flight.Released) point.z += .067f * (stackAbove - index);
            DrawTile(behind ? back : front, AirPixel(point), direction, travel, indexOffset + index);
            if (flight.Released) DrawShadow(index, point, direction);
        }

        ground.Publish();
        back.Publish();
        front.Publish();
        if (grandRoof != null) DrawGrand(flights);
    }

    /// <summary>以晒亮瓦脊和带厚边的弧面画单瓦，翻转时交替露出宽瓦面和窄暗边。</summary>
    /// <param name="layer">瓦片所在的人物前后画层。</param>
    /// <param name="at">瓦心在当前画布上的像素位置。</param>
    /// <param name="direction">瓦片的投掷来向。</param>
    /// <param name="travel">真实飞行进度。</param>
    /// <param name="index">瓦片序号，控制各自翻动速度。</param>
    private static void DrawTile(PixelWorldCanvas layer, Vector2 at, Vector2 direction, float travel, int index)
    {
        Vector2 heading = new(direction.x, -direction.y);
        float roll = .28f + travel * (3.68f + index * .47f);
        float yaw = .12f + .24f * Mathf.Sin(roll + index * .38f);
        Vector2 axis = new(heading.x * Mathf.Cos(yaw) - heading.y * Mathf.Sin(yaw),
            heading.x * Mathf.Sin(yaw) + heading.y * Mathf.Cos(yaw));
        Vector2 cross = new(-axis.y, axis.x);
        if (cross.y < 0f) cross = -cross;
        float depth = Mathf.Lerp(1.30f, 3.65f, Mathf.Abs(Mathf.Cos(roll)));
        Vector2 edge = new(0f, 1.45f + Mathf.Abs(Mathf.Sin(roll)) * .92f);
        Vector2 rear = at - axis * 5.15f, nose = at + axis * 5.25f;
        Vector2 rearTop = rear - cross * (depth * .64f), noseTop = nose - cross * (depth * .48f);
        Vector2 noseLip = nose + cross * (depth * .66f), rearLip = rear + cross * depth;
        Vector2 crown = at - cross * depth;

        layer.Poly(Rim, 1f, rearTop, crown, noseTop, noseLip + edge, rearLip + edge);
        layer.Poly(Under, 1f, rearLip, noseLip, noseLip + edge * .69f, rearLip + edge * .67f);
        layer.Poly(Face, 1f, rearTop, crown, noseTop, noseLip, rearLip);
        layer.Poly(Ridge, 1f, rearTop, crown, noseTop, nose - cross * (depth * .15f), at - cross * (.29f * depth));
        layer.Bar(noseTop, noseLip, .52f, travel < .62f ? Under : Cut);
    }

    /// <summary>地上投影取瓦片的实际平面位置，随高度缩小，尊重原版影子开关。</summary>
    /// <param name="index">瓦片对应的原版影子序号。</param>
    /// <param name="point">当前实际瓦心。</param>
    /// <param name="direction">影子沿投掷方向略拉长。</param>
    private void DrawShadow(int index, Vector3 point, Vector2 direction)
    {
        SpriteRenderer shadow = shadows[index];
        if (shadow == null) return;
        shadow.enabled = Config.shadows_active;
        float height = Mathf.Max(0f, point.z - GroundAt(point));
        float width = Mathf.Lerp(.65f, .45f, Mathf.Clamp01(height / 1.6f));
        Vector3 size = shadow.sprite.bounds.size;
        shadow.transform.SetPositionAndRotation(new Vector3(point.x, point.y, 0f),
            Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg));
        shadow.transform.localScale = new Vector3(width / size.x, width * .44f / size.y, 1f);
        shadow.color = new Color(1f, 1f, 1f, .87f / (1f + height * .40f));
    }

    /// <summary>在触点先露出几块干白断面，再把小瓦角甩开。地溅沿真正可通的地面铺开。</summary>
    /// <param name="index">瓦片序号，用来改变碎片的稳定形状。</param>
    /// <param name="flight">有真实触点的瓦片。</param>
    private void DrawShatter(int index, int lane, Flight flight)
    {
        if (shadows[index] != null) shadows[index].enabled = false;
        Impact hit = flight.Hit;
        float age = time - hit.At;
        if (age >= DebrisTime || hit.Kind is Surface.Water or Surface.Boundary) return;

        bool landed = hit.Kind == Surface.Ground;
        Vector2 outward = hit.Normal;
        outward = landed ? flight.Direction : outward.sqrMagnitude > .01f ? outward.normalized : -flight.Direction;
        Vector2 side = new(-outward.y, outward.x);
        int seed = unchecked(id * 97 + lane * 61);
        float fade = 1f - Mathf.InverseLerp(.11f, DebrisTime, age);
        for (int chip = 0; chip < 8; chip++)
        {
            float noise = PixelMotion.Noise(seed, chip);
            float angle = (chip + .42f * noise) * (Mathf.PI * .25f);
            Vector2 ray = landed
                ? outward * Mathf.Cos(angle) + side * Mathf.Sin(angle)
                : outward * (.76f + noise * .24f) + side * ((chip - 3.5f) * .25f);
            float travel = PixelMotion.EaseOut(Mathf.Clamp01(age / .18f));
            float reach = Mathf.Lerp(radius * (.36f / Radius), radius * .91f, noise);
            Vector2 point = (Vector2)hit.Point + ray * (.045f + (reach - .045f) * travel);
            if (landed && !OnSplash(hit.Point, point)) continue;

            bool large = chip < 4;
            float hop = Mathf.Max(0f, age * ((large ? 2.35f : 1.25f) - age * 15f));
            float height = landed ? hop : Mathf.Max(0f, hit.Point.z - GroundAt(point) + hop - age * age * 9f);
            Vector2 pixel = Pixel(point + Vector2.up * height);
            PixelWorldCanvas layer = landed && height < .075f ? ground : front;
            var edge = new Vector2(Mathf.Cos(angle + age * 12f), Mathf.Sin(angle + age * 12f));
            if (large)
            {
                edge *= Mathf.Lerp(2.30f, 1.20f, travel) * (.8f + noise * .45f);
                Vector2 turn = new(-edge.y, edge.x);
                layer.Poly(Rim, fade, pixel - edge, pixel + turn, pixel + edge, pixel - turn * .55f);
                layer.Poly(Face, fade, pixel - edge, pixel + turn * .76f, pixel + edge * .72f);
                layer.Bar(pixel + turn * .61f, pixel + edge * .70f, .43f, Cut, fade);
            }
            else
            {
                layer.Box(pixel.x, pixel.y, noise > .58f ? 2f : 1f, 1f, age < .095f ? Cut : Dust, fade);
            }
        }
        if (landed && age < .11f)
            DrawSplashRim(hit.Point, age, seed);
    }

    /// <summary>触地头一拍用短促、稀疏的浅瓦屑交代实际溅圈边缘。</summary>
    /// <param name="contact">真实触地圆心。</param>
    /// <param name="age">触地后经过的世界秒数。</param>
    /// <param name="seed">本枚瓦片的固定种子。</param>
    private void DrawSplashRim(Vector3 contact, float age, int seed)
    {
        float fade = .77f * (1f - Mathf.InverseLerp(.042f, .11f, age));
        for (int index = 0; index < 12; index++)
        {
            float angle = (index + .56f * PixelMotion.Noise(seed, index + 20)) * (Mathf.PI / 6f);
            Vector2 ray = new(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 inner = (Vector2)contact + ray * (.77f * radius);
            Vector2 edge = (Vector2)contact + ray * (.98f * radius);
            if (OnSplash(contact, edge))
                ground.Bar(Pixel(inner), Pixel(edge), .50f, index % 3 == 0 ? Cut : Dust, fade);
        }
    }

    /// <summary>把实际高度转成原版画面的上抬量，平面投影不受影响。</summary>
    /// <param name="point">带共用地表绝对高度的世界位置。</param>
    private Vector2 AirPixel(Vector3 point) => Pixel((Vector2)point + Vector2.up * (point.z - GroundAt(point)));

    /// <summary>把原版地图位置换成像素画布的坐标。</summary>
    /// <param name="point">已经包含所需屏幕高度的平面位置。</param>
    private Vector2 Pixel(Vector2 point) =>
        new(Size * .5f + (point.x - canvasCentre.x) * Density, Size * .5f - (point.y - canvasCentre.y) * Density);

    /// <summary>结束时立即隐藏并回收借用原版材质的三张影子。</summary>
    public void Dispose()
    {
        ground.Dispose();
        back.Dispose();
        front.Dispose();
        grandGround?.Dispose();
        grandRoof?.Dispose();
        foreach (SpriteRenderer shadow in shadows)
        {
            if (shadow == null) continue;
            shadow.enabled = false;
            Object.Destroy(shadow.gameObject);
        }
    }
}
