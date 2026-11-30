using System;
using System.Collections.Generic;
using Cultiway.Const;
using Cultiway.Content.Combat.Affixes;
using Cultiway.Content.Visuals.PixelFx;
using Cultiway.Core.Visuals.Forms;
using PixelFx;
using UnityEngine;
using static Cultiway.Content.Combat.BasicSpells.ChaosSplintersCast;

namespace Cultiway.Content.Combat.BasicSpells;

internal sealed partial class ChaosSplintersDrawing : IDisposable
{
    /// <summary>每格像素数、画布边长、碎粉排开的间隔和退场时间。</summary>
    private const int Density = 16, NormalCanvasSize = 128, GrandCanvasSize = 640;
    private const float DustStep = .045f, DustDelay = .030f, ContactLife = .135f;
    internal const float WakeLife = .19f;

    /// <summary>紫灰实体由深边、背光面、正面和偏亮的断层组成。</summary>
    private const string Rim = "#272136", ShadeFace = "#514861", Face = "#817390",
        Cut = "#BCA9D0", Edge = "#DFD0ED", Spark = "#F5E8FB", GroundShade = "#211B2B";

    /// <summary>地面短影和人物前后两张空中画层。</summary>
    private PixelWorldCanvas ground, back, front;
    private Vector2 groundCentre, airCentre;
    private int CanvasSize => HasGrandForm ? GrandCanvasSize : NormalCanvasSize;

    /// <summary>只有已确认的身体或墙面接触才在实际触点出现亮屑。</summary>
    private Vector3 origin;
    private Vector2 forward;
    private readonly SpellAppearance appearance;
    private readonly int id, wingSide;
    private readonly bool seekPrimaryTarget;
    private bool HasGrandForm => appearance.Target > 1f;

    /// <summary>画层随本次施放统一回收。</summary>
    internal ChaosSplintersDrawing(Transform root, SpellAppearance appearance, int id, int wingSide,
        bool seekPrimaryTarget)
    {
        this.appearance = appearance;
        this.id = id;
        this.wingSide = wingSide;
        this.seekPrimaryTarget = seekPrimaryTarget;
        ground = new PixelWorldCanvas(root, "乱晶 · 短影", RenderSortingLayerNames.Objects_4, -108,
            CanvasSize, CanvasSize, Density);
        back = new PixelWorldCanvas(root, "乱晶 · 后层", RenderSortingLayerNames.Objects_4, -62,
            CanvasSize, CanvasSize, Density);
        front = new PixelWorldCanvas(root, "乱晶 · 前层", RenderSortingLayerNames.EffectsTop_5, 1,
            CanvasSize, CanvasSize, Density);
    }

    /// <summary>沿真实出手方向用整张原版人物贴图短推，随后让人物回正。</summary>
    /// <param name="actor">本次正在绘制的人物。</param>
    /// <param name="renderer">人物原版整身贴图。</param>
    internal static bool PaintPose(Actor actor, SpriteRenderer renderer, Vector2 forward, float time)
    {
        const float recoverAt = .24f;
        if (renderer.sprite == null || time >= recoverAt) return false;
        float tuck = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0f, ReleaseAt, time));
        float send = Mathf.InverseLerp(.066f, ReleaseAt, time) *
            (1f - PixelMotion.EaseOut(Mathf.InverseLerp(ReleaseAt, recoverAt, time)));
        Vector3 shift = forward * (.16f * send - .085f * tuck);
        float scale = Mathf.Max(.03f, Mathf.Abs(renderer.transform.lossyScale.y));
        float shoulder = renderer.sprite.bounds.size.y * scale * .58f;
        FormNativeSpriteDeformation.SetAction(renderer, shift, shoulder, renderer.transform.position, scale, null,
            Vector2.zero, flipX: Mathf.Abs(forward.x) > .01f ? forward.x > 0f : actor.flip);
        return true;
    }

    /// <summary>先画飞过的位置和阴影，再画仍有实体的晶体和已发生的真实触点。</summary>
    /// <param name="at">从受理起的世界秒数。</param>
    internal void Draw(Vector3 anchor, Vector3 launch, Vector2 heading, float at, float splitAt,
        IReadOnlyList<Flight> flights, List<Meeting> flashes, Meeting? grandWingContact)
    {
        origin = anchor;
        forward = heading;
        Vector2 middle = (Vector2)origin + forward * (ChaosSplintersCast.Range * .50f);
        groundCentre = Snap(middle);
        airCentre = Snap(middle + Vector2.up * origin.z);
        ground.Place(groundCentre, false);
        back.Place(airCentre, false);
        front.Place(airCentre, false);
        ground.Clear();
        back.Clear();
        front.Clear();

        if (flights.Count == 0)
        {
            float gather = Mathf.InverseLerp(0f, ReleaseAt, at);
            DrawCrystal(launch, forward, Mathf.Lerp(.48f, MainLength, gather),
                MainRadius * Mathf.Lerp(.55f, 1f, gather), 0, gather * .10f, 0f);
        }
        else
        {
            foreach (Flight flight in flights) DrawDust(flight, at);
            if (HasGrandForm) DrawGrand(at, flights, grandWingContact);
            foreach (Flight flight in flights)
            {
                if (at >= flight.EndAt) continue;
                float age = at - flight.StartAt;
                float cut = flight.Index == 0 ? Mathf.InverseLerp(splitAt - .055f, splitAt, at) * .65f :
                    1f - Mathf.InverseLerp(.035f, .14f, age) * .62f;
                DrawCrystal(flight.At(at), flight.Direction, flight.Length, flight.Radius, flight.Index,
                    Mathf.Sin(age * 24f + flight.Index * .95f) * .72f, cut);
            }
        }

        flashes.RemoveAll(meeting => at >= meeting.At + ContactLife);
        foreach (Meeting meeting in flashes) DrawImpact(meeting, at - meeting.At);
        ground.Publish();
        back.Publish();
        front.Publish();
    }

    /// <summary>实体用不对称的尖头、断脊和宽窄不同的明暗面建立形状。</summary>
    /// <param name="position">当前晶体中心及离地高度。</param>
    /// <param name="direction">来向，也是晶尖指向。</param>
    /// <param name="length">从尖端到断尾的长度。</param>
    /// <param name="width">晶体半宽。</param>
    /// <param name="index">区分母晶和三块子晶的剪影。</param>
    /// <param name="turn">晶体翻动时脊线在两面之间的偏移。</param>
    /// <param name="cut">断层在本拍里露出的程度。</param>
    private void DrawCrystal(Vector3 position, Vector2 direction, float length, float width, int index,
        float turn, float cut)
    {
        Vector2 centre = AirPixel(position);
        Vector2 axis = new Vector2(direction.x, -direction.y) * (length * Density);
        Vector2 side = new(axis.y, -axis.x);
        if (side.y > 0f) side = -side;
        side = side.normalized * (width * Density);
        float notch = index == 1 ? .42f : index == 3 ? -.37f : -.13f;
        Vector2 tip = At(.50f, 0f), brow = At(.05f + notch * .14f, .97f),
            hook = At(-.29f, .76f), heel = At(-.50f, notch), broken = At(-.34f, -.86f),
            shoulder = At(-.055f - notch * .17f, -.94f);
        Vector2 ridge = At(-.10f, .13f + turn * .34f), nose = At(.33f, .03f);
        PixelWorldCanvas layer = CrystalLayer(position);
        layer.Poly(Rim, 1f, tip, brow, hook, heel, broken, shoulder);
        layer.Poly(ShadeFace, 1f, nose, ridge, At(-.39f, notch), At(-.26f, -.60f), At(-.035f, -.68f));
        layer.Poly(Face, 1f, nose, At(.015f, .70f), At(-.27f, .51f), At(-.39f, notch), ridge);
        layer.Poly(Cut, 1f, At(-.025f, .63f), nose, ridge, At(-.25f, .21f + turn * .18f));
        if (cut > .04f)
            layer.Poly(Edge, cut, At(-.36f, .56f), At(-.46f, notch), At(-.28f, -.51f), At(-.22f, -.05f), ridge);

        Vector2 foot = position;
        ground.Bar(GroundPixel(foot - direction * (.23f * length)), GroundPixel(foot + direction * (.19f * length)),
            Mathf.Max(.75f, width * Density * .31f), GroundShade, .56f / (1f + position.z));

        Vector2 At(float along, float across) => centre + axis * along + side * across;
    }

    /// <summary>碎粉从已经经过的晶尾脱离，先留在路径后面，再向两侧漂开并落低。</summary>
    /// <param name="flight">为碎粉提供真实轨迹的晶体。</param>
    /// <param name="at">正在绘制的时点。</param>
    private void DrawDust(Flight flight, float at)
    {
        Vector2 side = new(-flight.Direction.y, flight.Direction.x);
        int seed = unchecked(id * 31 + flight.Index * 101);
        float latest = Mathf.Min(Mathf.Min(at - DustDelay, flight.EndAt), flight.ReachAt);
        for (int index = 0; ; index++)
        {
            float born = flight.StartAt + .022f + index * DustStep;
            if (born >= latest) break;
            float age = at - born;
            if (age >= WakeLife) continue;
            float spread = PixelMotion.Noise(seed, index * 3) * 2f - 1f;
            float weight = PixelMotion.Noise(seed, index * 3 + 1);
            float life = Mathf.Lerp(.095f, WakeLife, weight);
            if (age >= life) continue;

            Vector3 point = flight.At(born) - (Vector3)(flight.Direction * (flight.Length * .43f)) +
                (Vector3)(side * spread * (.045f + age * 1.45f) + flight.Direction * (age * .53f));
            point.z = Mathf.Max(0f, point.z - age * age * (6f + 4f * weight));
            Vector2 pixel = AirPixel(point);
            float opacity = (1f - age / life) * .83f;
            CrystalLayer(point).Box(pixel.x, pixel.y, weight > .68f && age < .068f ? 2f : 1f, 1f,
                age < .078f ? Cut : Face, opacity);
        }
    }

    /// <summary>接触只在实际点压亮几像素，墙屑向来向这一侧退出。</summary>
    /// <param name="meeting">已确认的身体或墙面触点。</param>
    /// <param name="age">从实际接触起经过的世界秒数。</param>
    private void DrawImpact(Meeting meeting, float age)
    {
        float fade = 1f - Mathf.Clamp01(age / ContactLife);
        Vector2 point = AirPixel(meeting.Point);
        Vector2 heading = meeting.Flight.Direction;
        Vector2 axis = new(heading.x, -heading.y), side = new(-axis.y, axis.x);
        bool wall = meeting.Kind == EffectEventKind.Clash;
        if (age < .055f)
        {
            front.Bar(point - axis * (wall ? 4.5f : 3.3f), point, .85f, Edge, fade);
            front.Box(point.x - .5f, point.y - .5f, 2f, 2f, Spark, fade);
        }
        for (int index = -1; index <= 1; index++)
        {
            float drift = age - (.024f + (index + 1) * .011f);
            if (drift <= 0f) continue;
            Vector2 chip = point + (side * (index * 59f) - axis * (wall ? 52f : 21f)) * drift;
            front.Box(chip.x, chip.y, index == 0 && drift < .055f ? 2f : 1f, 1f, drift < .047f ? Cut : Face, fade);
        }
    }

    /// <summary>经过施术者身后时画在原版人物后方。</summary>
    /// <param name="point">材料在地图上的位置。</param>
    private PixelWorldCanvas CrystalLayer(Vector3 point) => point.y > origin.y + .24f ? back : front;

    /// <summary>人物移动时画布原点仍对齐世界像素。</summary>
    /// <param name="point">尚未对齐的世界坐标。</param>
    private static Vector2 Snap(Vector2 point) =>
        new(Mathf.Round(point.x * Density) / Density, Mathf.Round(point.y * Density) / Density);

    /// <summary>地图坐标换成实际地表像素。</summary>
    /// <param name="point">短影所在的地块位置。</param>
    private Vector2 GroundPixel(Vector2 point) =>
        new(CanvasSize * .5f + (point.x - groundCentre.x) * Density,
            CanvasSize * .5f - (point.y - groundCentre.y) * Density);

    /// <summary>空中位置按原版俯视高度抬到屏幕上方。</summary>
    /// <param name="point">带实际离地高度的世界点。</param>
    private Vector2 AirPixel(Vector3 point) =>
        new(CanvasSize * .5f + (point.x - airCentre.x) * Density,
            CanvasSize * .5f - (point.y + point.z - airCentre.y) * Density);

    public void Dispose()
    {
        ground.Dispose();
        back.Dispose();
        front.Dispose();
    }
}
