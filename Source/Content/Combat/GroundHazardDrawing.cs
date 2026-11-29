using System;
using Cultiway.Const;
using Cultiway.Content.Visuals.PixelFx;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Combat;

/// <summary>只在有效格子上画余火或贴地放电，保留原版地块的纹理。</summary>
internal sealed class GroundHazardDrawing : IDisposable
{
    /// <summary>同一画布内统一像素密度，格子边缘与地图对齐。</summary>
    private const int Density = 12;
    private readonly PixelWorldCanvas canvas;
    private readonly CombatGroundHazard request;
    private readonly int width, height;
    /// <summary>电弧使用的格内节点，格子失效后随即停用。</summary>
    private readonly Vector2[,] nodes;
    /// <summary>爆点在燃烧画布上的原始位置，保留格内坐标。</summary>
    private readonly Vector2 burningCentre;
    /// <summary>原落点所在格。</summary>
    private readonly Vector2Int root;
    private readonly Vector2[] burningLight = new Vector2[1];

    /// <summary>当前放电选中的有效起点。</summary>
    private Vector2Int electricOrigin;

    /// <summary>已画过的放电轮次和本拍地脉的起始方向。</summary>
    private int electricBeat = -1, electricHeading;

    /// <summary>用最近一次真实结算时点来识别新一拍。</summary>
    private float electricPulse = -1f;

    /// <summary>按绕行顺序排列，便于沿地面转向相邻格。</summary>
    private static readonly Vector2Int[] ElectricDirections = [Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down];

    /// <summary>提前确定贴地放电的节点，分支随放电而闪烁。</summary>
    internal GroundHazardDrawing(Transform parent, CombatGroundHazard request, int x, int y, int width, int height)
    {
        this.request = request;
        this.width = width;
        this.height = height;
        canvas = new PixelWorldCanvas(parent, "地面 · " + request.Affix.Label, RenderSortingLayerNames.Objects_4, -102,
            width * Density, height * Density, Density);
        canvas.Place(new Vector2(x + width * .5f, y + height * .5f), false);
        if (request.Affix.Fire)
        {
            burningCentre = request.Centre - new Vector2(x, y);
            return;
        }
        root = new Vector2Int(Mathf.FloorToInt(request.Centre.x) - x, Mathf.FloorToInt(request.Centre.y) - y);
        nodes = new Vector2[width, height];
        for (int j = 0; j < height; j++)
        for (int i = 0; i < width; i++)
        {
            int seed = Seed(i, j);
            nodes[i, j] = new Vector2(i + .23f + .54f * Noise(seed, 0), j + .23f + .54f * Noise(seed, 1));
        }
        nodes[root.x, root.y] = new Vector2(
            root.x + Mathf.Clamp(request.Centre.x - x - root.x, .23f, .77f),
            root.y + Mathf.Clamp(request.Centre.y - y - root.y, .23f, .77f));
    }

    /// <summary>先铺材质与余辉，再按实际时钟重画火舌或短弧。</summary>
    internal void Draw(bool[] cells, float age, float pulse)
    {
        canvas.Clear();
        canvas.CutHazardTiles(width, height, cells);
        if (request.Affix.Fire)
        {
            DrawBurning(cells, age, pulse);
            canvas.Publish();
            return;
        }

        DrawElectric(cells, age, pulse);
        canvas.Publish();
    }

    /// <summary>先铺贴地余热，再让前后错开的火簇各自卷起和回暗。</summary>
    /// <param name="cells">本帧仍然有效的格子。</param>
    /// <param name="age">从燃烧开始经过的世界秒数。</param>
    /// <param name="pulse">最近一次灼伤结算的时点，首拍前为负值。</param>
    private void DrawBurning(bool[] cells, float age, float pulse)
    {
        float remaining = request.Affix.Duration - age;
        float opening = Mathf.Clamp01(age / .09f);
        float fade = opening * Mathf.Clamp01(remaining / .24f);
        float fire = Mathf.SmoothStep(0f, 1f, (remaining - .16f) / .78f);
        float flash = pulse < 0f ? 0f : Mathf.Clamp01(1f - (age - pulse) / .14f);
        float front = .18f + (request.Radius + .75f) * PixelMotion.EaseOut(age / .31f);
        float phase = Noise(request.Seed, 31) * 2f * Mathf.PI;
        DrawBurningGround(age, front, phase, fire, flash, fade);
        float facing = request.Direction.x < 0f ? -1f : 1f;
        if (fire <= 0f || !FindBurningFoot(cells, burningCentre + new Vector2(.59f * facing, -.49f),
                float.PositiveInfinity, out Vector2 near)) return;

        Vector2 wind = Vector2.ClampMagnitude(request.Map.wind_direction * 2.6f, .58f);
        bool hasFar = FindBurningFoot(cells, burningCentre + new Vector2(-.63f * facing, .28f), .22f, out Vector2 far) &&
            (far - near).sqrMagnitude > .40f;
        if (hasFar)
            DrawBurningCluster(cells, far, age, front, wind, fire * fire, flash * .35f, opening, .76f, 1);
        if (FindBurningFoot(cells, burningCentre + new Vector2(-.65f * facing, -.65f), .22f, out Vector2 side) &&
            (side - near).sqrMagnitude > .55f && (!hasFar || (side - far).sqrMagnitude > .40f))
            DrawBurningCluster(cells, side, age, front, wind, fire * fire, flash * .50f, opening, .69f, 2);
        DrawBurningCluster(cells, near, age, front, wind, fire, flash, opening, 1f, 0);
    }

    /// <summary>在有效格中画断续的薄余热，波纹越过相邻格时保持连续。</summary>
    /// <param name="age">从燃烧开始经过的世界秒数。</param>
    /// <param name="front">余热从爆点铺开的距离。</param>
    /// <param name="phase">由本次施放决定的波纹起点。</param>
    /// <param name="fire">退场前保留的火势。</param>
    /// <param name="flash">最近一拍灼伤带来的短促亮度。</param>
    /// <param name="fade">进场和退场时的透明度系数。</param>
    private void DrawBurningGround(float age, float front, float phase, float fire, float flash, float fade)
    {
        Vector2 side = new(-request.Direction.y, request.Direction.x);
        float narrow = 1f / (request.Shape.Width * request.Shape.Width) - 1f;
        burningLight[0] = new Vector2(flash, fade);
        canvas.SpellInk(PixelSpellInk.HazardBed, new Rect(0, 0, width * Density, height * Density),
            new Vector4(burningCentre.x, burningCentre.y, side.x, side.y), new Vector4(age, front, phase, fire),
            new Vector4(narrow, width * Density, request.Seed & 65535, (uint)request.Seed >> 16),
            burningLight);
    }

    /// <summary>在有效格内就近放置火脚，避免火芯被格边截去。</summary>
    /// <param name="cells">本帧仍然有效的格子。</param>
    /// <param name="preferred">希望火簇扎根的位置。</param>
    /// <param name="distanceLimitSquared">火脚可以偏离的距离平方。</param>
    /// <param name="foot">火簇接触地面的点。</param>
    private bool FindBurningFoot(bool[] cells, Vector2 preferred, float distanceLimitSquared, out Vector2 foot)
    {
        foot = default;
        for (int tileY = 0; tileY < height; tileY++)
        for (int tileX = 0; tileX < width; tileX++)
        {
            if (!Contains(cells, tileX, tileY)) continue;
            var candidate = new Vector2(Mathf.Clamp(preferred.x, tileX + .29f, tileX + .71f),
                Mathf.Clamp(preferred.y, tileY + .24f, tileY + .44f));
            float distanceSquared = (candidate - preferred).sqrMagnitude;
            if (distanceSquared >= distanceLimitSquared) continue;
            distanceLimitSquared = distanceSquared;
            foot = candidate;
        }
        return foot != default;
    }

    /// <summary>两层火舌从同一个火脚错时翻起，最靠前的一簇偶尔带出一粒余烬。</summary>
    /// <param name="cells">本帧仍然有效的格子。</param>
    /// <param name="foot">这一簇接触地面的位置。</param>
    /// <param name="age">从燃烧开始经过的世界秒数。</param>
    /// <param name="front">余热从爆点铺开的距离。</param>
    /// <param name="wind">原版风向折算为火尖的偏移。</param>
    /// <param name="fire">这一簇退场前保留的火势。</param>
    /// <param name="flash">最近一拍灼伤带来的短促亮度。</param>
    /// <param name="opening">燃烧进场时的深浅。</param>
    /// <param name="size">这一簇相对于主火簇的大小。</param>
    /// <param name="cluster">用于错开各簇的起落。</param>
    private void DrawBurningCluster(bool[] cells, Vector2 foot, float age, float front, Vector2 wind,
        float fire, float flash, float opening, float size, int cluster)
    {
        float reach = Mathf.Clamp01((front - Mathf.Sqrt(request.Shape.DistanceSquared(foot - burningCentre))) * 4f + .22f);
        float opacity = opening * reach * fire;
        if (opacity < .04f) return;

        float cycle = Mathf.Repeat(age * (1.46f + .16f * cluster) + .32f * cluster + .25f * Noise(request.Seed, 33), 1f);
        if (cluster != 0) opacity *= .79f + .21f * Mathf.Sin(Mathf.PI * cycle);
        float height = size * Mathf.Lerp(.39f, (cluster == 0 ? 1f : .88f) + .10f * wind.y, fire);
        float halfWidth = size * Mathf.Lerp(.16f, .32f, fire);
        float curl = Noise(request.Seed, 40 + cluster) < .5f ? -1f : 1f;
        DrawBurningTongue(cells, foot + new Vector2(curl * .20f * size, .07f * size),
            height * .71f, halfWidth * .72f, wind.x - curl * .24f,
            Mathf.Repeat(cycle + .43f, 1f), flash * .26f, opacity * .86f);
        DrawBurningTongue(cells, foot, height, halfWidth, wind.x, cycle, flash, opacity, primary: cluster == 0);

        float drift = (cycle - .64f) / .28f;
        if (cluster != 0 || drift <= 0f || drift >= 1f) return;
        float heat = Mathf.Sin(Mathf.PI * drift) * (1f - .52f * drift) * opacity;
        var spark = foot + new Vector2(wind.x * (.55f + .83f * drift) - curl * .15f,
            height * (.69f + drift * (.78f - .31f * drift)));
        var color = Rgba32.Mix(new Rgba32(255, 184, 72), new Rgba32(169, 62, 30), drift);
        canvas.SpellInk(PixelSpellInk.HazardSpark,
            new Rect(Mathf.FloorToInt(spark.x * Density), height * Density - 1 - Mathf.FloorToInt(spark.y * Density), 1, 1),
            new Vector4(color.R, color.G, color.B, 218f * heat), default);
    }

    /// <summary>下厚上薄的火舌沿风向翻卷，细颈拉开后，火尖离开火芯并逐渐转暗。</summary>
    /// <param name="cells">本帧仍然有效的格子。</param>
    /// <param name="foot">火舌接触地面的位置。</param>
    /// <param name="height">完整抬升时的高度，以地块为单位。</param>
    /// <param name="halfWidth">火脚的半宽。</param>
    /// <param name="lean">火尖顺着热浪弯曲的方向和幅度。</param>
    /// <param name="cycle">这一次卷起和脱落的进度。</param>
    /// <param name="flash">当拍灼伤带来的短促亮度。</param>
    /// <param name="opacity">随进退场变化的不透明度。</param>
    /// <param name="primary">是否为保留暖亮芯的主火舌。</param>
    private void DrawBurningTongue(bool[] cells, Vector2 foot, float height, float halfWidth, float lean,
        float cycle, float flash, float opacity, bool primary = false)
    {
        if (!Contains(cells, Mathf.FloorToInt(foot.x), Mathf.FloorToInt(foot.y))) return;

        float swell = Mathf.Sin(Mathf.PI * cycle);
        float rise = height * Mathf.Lerp(primary ? .61f : .43f, 1f, swell);
        float release = Mathf.InverseLerp(.57f, 1f, cycle);
        float lift = release * (.77f - .39f * release);
        float bend = -Mathf.Sign(foot.x - burningCentre.x);
        float margin = halfWidth * 1.6f + rise * (1f + Mathf.Abs(lean)) + Mathf.Abs(lean) * .58f;
        canvas.SpellInk(PixelSpellInk.HazardTongue, Bounds(foot - new Vector2(margin, .09f),
                foot + new Vector2(margin, rise * (1f + lift))),
            new Vector4(foot.x, foot.y, rise, halfWidth), new Vector4(lean, cycle, flash, opacity),
            new Vector4(primary ? 1f : 0f, bend));
    }

    /// <summary>先画错时通断的地面电痕，再按实际结算时点推出一条地脉。</summary>
    /// <param name="cells">此刻可参与结算的格子。</param>
    /// <param name="age">雷区已存在的世界秒数。</param>
    /// <param name="pulse">最近一次实际放电的时点，首拍前为负值。</param>
    private void DrawElectric(bool[] cells, float age, float pulse)
    {
        float remaining = request.Affix.Duration - age;
        float groundOpacity = Mathf.Clamp01(age / .15f) * Mathf.Clamp01(remaining / .36f);
        DrawElectricGround(cells, age, groundOpacity);

        float elapsed = age - pulse;
        if (pulse < 0f || elapsed >= .30f) return;
        if (pulse != electricPulse)
        {
            electricPulse = pulse;
            electricBeat++;
            electricOrigin = ElectricOrigin(cells);
            int heading = ((electricBeat + (Noise(request.Seed, 71) < .5f ? 0 : 1)) & 1) * 2;
            Vector2Int side = electricOrigin + ElectricDirections[heading];
            if (!Contains(cells, side.x, side.y)) heading = (heading + 2) & 3;
            electricHeading = ElectricHeading(cells, electricOrigin, heading, -1);
        }

        if (!Contains(cells, electricOrigin.x, electricOrigin.y)) return;
        DrawElectricPulse(cells, elapsed, Mathf.Clamp01(remaining / .11f));
    }

    /// <summary>在相邻有效格之间接出电痕，左右越过格线，少量纵向折接。孤格只留短痕。</summary>
    /// <param name="cells">此刻可参与结算的格子。</param>
    /// <param name="age">用于错开各处电痕的起落。</param>
    /// <param name="opacity">出现和退场时的整体深浅。</param>
    private void DrawElectricGround(bool[] cells, float age, float opacity)
    {
        for (int j = 0; j < height; j++)
        {
            int crossColumn = -1;
            float bestTurn = .31f;
            for (int i = 0; i < width; i++)
            {
                if (!Contains(cells, i, j)) continue;
                int seed = Seed(i, j);
                Vector2 node = nodes[i, j];
                bool right = Contains(cells, i + 1, j), left = Contains(cells, i - 1, j);
                bool above = Contains(cells, i, j + 1), below = Contains(cells, i, j - 1);
                if (right) DrawElectricTrace(node, nodes[i + 1, j], age, opacity, seed);
                if (above)
                {
                    bool narrow = (!right && !left) || (!Contains(cells, i - 1, j + 1) && !Contains(cells, i + 1, j + 1));
                    float turn = Noise(seed, 41);
                    if (narrow) DrawElectricTrace(node, nodes[i, j + 1], age, opacity * .86f, seed + 269);
                    else if (turn < bestTurn)
                    {
                        crossColumn = i;
                        bestTurn = turn;
                    }
                }
                if (!right && !left && !above && !below)
                {
                    Vector2 tip = new(i + (node.x - i < .5f ? .77f : .23f), j + .31f + .38f * Noise(seed, 45));
                    DrawElectricTrace(node, tip, age, opacity, seed);
                }
            }
            if (crossColumn >= 0)
                DrawElectricTrace(nodes[crossColumn, j], nodes[crossColumn, j + 1], age, opacity * .86f, Seed(crossColumn, j) + 269);
        }
    }

    /// <summary>让中亮电痕先接过格线，再从一端收断。每段各自起落。</summary>
    /// <param name="from">这段电痕的格内起点。</param>
    /// <param name="to">这段电痕的格内终点。</param>
    /// <param name="age">雷区已存在的世界秒数。</param>
    /// <param name="opacity">出现和退场时的整体深浅。</param>
    /// <param name="seed">决定电痕起落时间和折点的位置。</param>
    private void DrawElectricTrace(Vector2 from, Vector2 to, float age, float opacity, int seed)
    {
        float cycle = Mathf.Repeat(age * (.84f + .38f * Noise(seed, 42)) + Noise(seed, 43), 1f);
        if (cycle >= .81f) return;

        Vector2 span = to - from;
        Vector2 side = new Vector2(-span.y, span.x).normalized;
        float bend = (Noise(seed, 44) - .5f) * Mathf.Min(.47f, span.magnitude * .62f);
        Vector2 elbow = Vector2.Lerp(from, to, .39f + .22f * Noise(seed, 46)) + side * bend;
        float grow = PixelMotion.EaseOut(cycle / .24f);
        float pull = Mathf.SmoothStep(0f, 1f, (cycle - .48f) / .33f);
        float charge = grow * (1f - pull);
        float depth = opacity * (.68f + .28f * charge);
        float thick = .092f + .077f * charge;
        if (pull < .62f)
            DrawElectricLine(Vector2.Lerp(from, elbow, pull / .62f), Vector2.Lerp(from, elbow, grow),
                .067f, thick, .18f + .18f * charge, depth);
        if (grow > .43f)
            DrawElectricLine(Vector2.Lerp(elbow, to, Mathf.InverseLerp(.62f, 1f, pull)),
                Vector2.Lerp(elbow, to, Mathf.InverseLerp(.43f, 1f, grow)),
                thick, .073f, .24f + .16f * charge, depth);
    }

    /// <summary>落点格失效时，从离落点最近的有效地格起弧。</summary>
    /// <param name="cells">放电时可参与结算的格子。</param>
    private Vector2Int ElectricOrigin(bool[] cells)
    {
        if (Contains(cells, root.x, root.y)) return root;
        Vector2 contact = nodes[root.x, root.y];
        float nearest = float.PositiveInfinity;
        Vector2Int origin = root;
        for (int j = 0; j < height; j++)
        for (int i = 0; i < width; i++)
        {
            if (!Contains(cells, i, j)) continue;
            float distance = (nodes[i, j] - contact).sqrMagnitude;
            if (distance >= nearest) continue;
            nearest = distance;
            origin = new Vector2Int(i, j);
        }
        return origin;
    }

    /// <summary>从当前朝向找可接通的相邻格，走不通时保留原朝向。</summary>
    /// <param name="cells">放电时可参与结算的格子。</param>
    /// <param name="origin">本拍的起点格。</param>
    /// <param name="heading">优先使用的方向。</param>
    /// <param name="skip">到达相邻格后避开来路。</param>
    private int ElectricHeading(bool[] cells, Vector2Int origin, int heading, int skip)
    {
        for (int turn = 0; turn < ElectricDirections.Length; turn++)
        {
            int direction = (heading + turn) & 3;
            Vector2Int next = origin + ElectricDirections[direction];
            if (direction != skip && Contains(cells, next.x, next.y)) return direction;
        }
        return heading;
    }

    /// <summary>沿相邻有效格推出单条地脉。接通时亮芯越过脚边，随后从来路变细收短。</summary>
    /// <param name="cells">此刻可参与结算的格子。</param>
    /// <param name="elapsed">实际放电后经过的世界秒数。</param>
    /// <param name="opacity">雷区收尾时的整体深浅。</param>
    private void DrawElectricPulse(bool[] cells, float elapsed, float opacity)
    {
        float front = 1.76f + 1.24f * PixelMotion.EaseOut(elapsed / .083f);
        float back = 3f * Mathf.SmoothStep(0f, 1f, (elapsed - .086f) / .214f);
        float flash = 1f - Mathf.SmoothStep(0f, 1f, (elapsed - .045f) / .073f);
        float cooling = Mathf.SmoothStep(0f, 1f, (elapsed - .078f) / .222f);
        float taper = Mathf.Lerp(1f, .43f, cooling);
        float depth = opacity * Mathf.Lerp(1f, .49f, cooling);
        int heading = electricHeading;
        Vector2Int cell = electricOrigin;
        Vector2 start = nodes[cell.x, cell.y];
        for (int link = 0; link < 3 && link < front; link++)
        {
            heading = ElectricHeading(cells, cell, heading, link == 0 ? -1 : (heading + 2) & 3);
            Vector2Int step = ElectricDirections[heading];
            Vector2Int next = cell + step;
            bool connected = Contains(cells, next.x, next.y);
            if (!connected && link != 0) break;

            Vector2 end = connected ? nodes[next.x, next.y]
                : new Vector2(cell.x + .5f, cell.y + .5f) + (Vector2)step * .37f;
            float begin = Mathf.Max(0f, back - link), finish = Mathf.Min(1f, front - link);
            if (finish > begin)
            {
                int seed = Seed(cell.x, cell.y) ^ (electricBeat * 157 + heading * 529);
                float widthScale = taper * (link == 1 ? 1.12f : .87f);
                float light = Mathf.Lerp(.31f, link == 2 ? .76f : 1f, flash);
                DrawElectricArc(start, end, begin, finish, widthScale, light, depth, seed);
            }
            if (!connected) break;
            start = end;
            cell = next;
        }
    }

    /// <summary>画出贴地折线。宽亮处落在折点，窄颈把前后的蓝白亮块接起来。</summary>
    /// <param name="from">这段折线的有效格内起点。</param>
    /// <param name="to">这段折线的有效格内终点。</param>
    /// <param name="begin">仍可见的起始位置。</param>
    /// <param name="finish">仍可见的末端位置。</param>
    /// <param name="widthScale">控制亮弧收细的程度。</param>
    /// <param name="light">这段折线的亮度。</param>
    /// <param name="opacity">雷区收尾时的整体深浅。</param>
    /// <param name="seed">固定本拍折点的位置。</param>
    private void DrawElectricArc(Vector2 from, Vector2 to, float begin, float finish,
        float widthScale, float light, float opacity, int seed)
    {
        Vector2 travel = to - from;
        Vector2 forward = travel.normalized;
        Vector2 side = new(-forward.y, forward.x);
        float bend = Mathf.Min(.26f, travel.magnitude * .31f) * Mathf.Lerp(.68f, 1f, Noise(seed, 18));
        bend *= Noise(seed, 19) < .5f ? -1f : 1f;
        float elbowAt = Mathf.Lerp(.24f, .35f, Noise(seed, 20));
        float kneeAt = Mathf.Lerp(.59f, .70f, Noise(seed, 21));
        Vector2 elbow = Vector2.Lerp(from, to, elbowAt) + side * bend;
        Vector2 knee = Vector2.Lerp(from, to, kneeAt) - side * bend * .72f;

        Vector2 previous = from;
        float previousAt = 0f, previousWidth = .116f;
        for (int part = 0; part < 3; part++)
        {
            Vector2 next = part == 0 ? elbow : part == 1 ? knee : to;
            float nextAt = part == 0 ? elbowAt : part == 1 ? kneeAt : 1f;
            float nextWidth = part == 0 ? .248f : part == 1 ? .086f : .126f;
            float start = Mathf.Max(previousAt, begin), end = Mathf.Min(nextAt, finish);
            if (end > start)
            {
                float fromPart = (start - previousAt) / (nextAt - previousAt);
                float toPart = (end - previousAt) / (nextAt - previousAt);
                DrawElectricLine(Vector2.Lerp(previous, next, fromPart), Vector2.Lerp(previous, next, toPart),
                    widthScale * Mathf.Lerp(previousWidth, nextWidth, fromPart),
                    widthScale * Mathf.Lerp(previousWidth, nextWidth, toPart),
                    light * (part == 2 ? .79f : 1f), opacity);
            }
            previous = next;
            previousAt = nextAt;
            previousWidth = nextWidth;
        }
    }

    /// <summary>把亮度集中在连续的芯和蓝色弧身，外缘留一圈较窄的暗边。</summary>
    /// <param name="from">这一笔的起点。</param>
    /// <param name="to">这一笔的终点。</param>
    /// <param name="startWidth">起点半宽。</param>
    /// <param name="endWidth">终点半宽。</param>
    /// <param name="light">决定能看到的内层色阶。</param>
    /// <param name="opacity">整笔的深浅。</param>
    private void DrawElectricLine(Vector2 from, Vector2 to, float startWidth, float endWidth, float light, float opacity)
    {
        Vector2 margin = Vector2.one * Mathf.Max(startWidth, endWidth);
        canvas.SpellInk(PixelSpellInk.HazardArc, Bounds(Vector2.Min(from, to) - margin, Vector2.Max(from, to) + margin),
            new Vector4(from.x, from.y, to.x, to.y), new Vector4(startWidth, endWidth, light, opacity));
    }

    /// <summary>把由下向上的格内范围换成显卡画布由上向下的像素范围。</summary>
    private Rect Bounds(Vector2 low, Vector2 high) => Rect.MinMaxRect(low.x * Density, (height - high.y) * Density,
        high.x * Density, (height - low.y) * Density);

    /// <summary>读取和结算共用的已确认地格。</summary>
    private bool Contains(bool[] cells, int i, int j) => i >= 0 && i < width && j >= 0 && j < height && cells[j * width + i];

    /// <summary>各格各自取种子，关联的放电共用同一连接种子。</summary>
    private int Seed(int i, int j) => unchecked(request.Seed * 113 + 317 * i + 1793 * j);

    /// <summary>取得可重现的像素与运动细节。</summary>
    private static float Noise(int seed, int index) => PixelMotion.Noise(seed, index);

    /// <summary>到期时同时回收绘制对象与图片。</summary>
    public void Dispose() => canvas.Dispose();
}
