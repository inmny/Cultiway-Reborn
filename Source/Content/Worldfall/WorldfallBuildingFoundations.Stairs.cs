#if S3COND2_WORLDFALL
using System;
using System.Collections.Generic;
using FirstPerson.Core;

namespace Cultiway.Content.Worldfall;

internal static partial class WorldfallBuildingFoundations
{
    private const float HallStairRise = 0.10f;
    private const float HallStairGrade = 0.47f;
    private const float HallStairRun = 24f;
    /// <summary>窄街中的石阶允许收短，仍保留原来的浅踏步高度。</summary>
    private const float TownHallCompactGrade = 0.74f;
    /// <summary>侧梯留出人物转身和通过所需的宽度。</summary>
    private const float TownHallTurnWidth = 0.60f;

    /// <summary>一段石阶或转角平台的底端、朝向和尺寸。</summary>
    /// <param name="foot">底端正中的位置。</param><param name="forward">从底端指向顶端。</param>
    /// <param name="across">横向的单位方向。</param><param name="width">整段宽度。</param>
    /// <param name="run">水平长度。</param><param name="rise">底端到顶端的高差。</param>
    private readonly struct StairFlight(Vec3 foot, Vec3 forward, Vec3 across, float width, float run, float rise)
    {
        /// <summary>石阶起点。</summary>
        internal readonly Vec3 Foot = foot;
        /// <summary>上台阶的方向。</summary>
        internal readonly Vec3 Forward = forward;
        /// <summary>踏步的横向方向。</summary>
        internal readonly Vec3 Across = across;
        /// <summary>踏步宽度。</summary>
        internal readonly float Width = width;
        /// <summary>水平长度。</summary>
        internal readonly float Run = run;
        /// <summary>总高差。</summary>
        internal readonly float Rise = rise;
    }

    /// <summary>石阶顶端接入口，底端埋入实际地面，沿用主体的朝向与镜像。</summary>
    /// <param name="foundation">本座建筑复用的附件。</param><param name="body">已经放置的主体。</param>
    /// <param name="scale">主体按真实占地使用的比例。</param><param name="terrain">实际地面。</param>
    /// <param name="meshes">本帧绘制列表。</param><param name="building">石阶归属的建筑。</param>
    private static void AddStairs(Foundation foundation, MeshInstance body, float scale, TerrainCache terrain,
        List<MeshInstance> meshes, Building building)
    {
        FootingShape shape = foundation.Shape;
        foundation.ActiveStairs.Clear();
        if (body.ShadowOnly && !UsesStairCollision(shape.Source)) return;
        foreach (Entrance entrance in shape.Entrances)
            AddEntranceStairs(foundation, entrance, body, scale, terrain, meshes, building);
    }

    /// <summary>每个入口分别接地，背面的入口同时反转阶梯前后和左右，保留正确面向。</summary>
    /// <param name="foundation">底座形状和材质。</param>
    /// <param name="entrance">实际门面。</param>
    /// <param name="body">已经放置的主体。</param>
    /// <param name="scale">主体真实比例。</param><param name="terrain">实际地面。</param><param name="meshes">绘制列表。</param>
    /// <param name="building">石阶归属的建筑，用于避开门外的其他建筑。</param>
    private static void AddEntranceStairs(Foundation foundation, Entrance entrance, MeshInstance body,
        float scale, TerrainCache terrain, List<MeshInstance> meshes, Building building)
    {
        FootingShape shape = foundation.Shape;
        Vec3 top = body.Position + body.Basis.Mul(entrance.Position);
        Vec3 forward = body.Basis.C1 * (-entrance.Side / scale);
        Vec3 across = body.Basis.C0 * (-entrance.Side / scale);
        bool hall = IsHallModel(shape.Source);
        bool barracks = IsBarracksModel(shape.Source);
        bool townHall = WorldfallSectHallInterior.IsEasternHallAsset(shape.Source.Info("cultiway_asset"));
        bool gradeMeasured = hall || barracks || townHall;
        float width = shape.StairWidth > 0f ? shape.StairWidth * scale : Math.Max(0.8f, Math.Min(1.4f, scale * 0.1f));
        float run;
        Vec3 foot;
        if (townHall)
        {
            float limit = Math.Max(6f, scale);
            float space = TownHallApproachLength(top, forward, across * (width * 0.5f), terrain, building, limit);
            foot = TownHallLanding(top, forward, terrain, space, out run);
            if (run <= 0f)
            {
                float depth = Math.Min(width, space);
                Vec3 ahead = top - forward * 0.30f;
                if (depth < TownHallTurnWidth || top.Z - terrain.SampleHeight(ahead.X, ahead.Y) <= 0.065f) return;
                StairFlight side = TownHallSideStairs(top, forward, across, width, ref depth, terrain, building, limit);
                if (side.Run <= 0f) return;
                Vec3 platformFoot = top - forward * depth;
                AddStairFlight(foundation, body, scale, terrain, meshes, new(platformFoot, forward, across, width, depth, 0f), true);
                AddStairFlight(foundation, body, scale, terrain, meshes, side, true);
                return;
            }
        }
        else if (gradeMeasured)
        {
            foot = StairLanding(top, forward, terrain, hall ? 0.32f : 0.42f,
                hall ? HallStairRun : 6f, hall ? HallStairGrade : 0.50f, out run);
        }
        else
        {
            float nearGround = terrain.SampleHeight(top.X - forward.X * 0.4f, top.Y - forward.Y * 0.4f);
            run = Math.Max(0.3f, Math.Min(6f, (top.Z - nearGround) * 1.75f));
            foot = top - forward * run;
            foot.Z = terrain.SampleHeight(foot.X, foot.Y) - 0.03f;
        }
        float height = top.Z - foot.Z;
        if (run <= 0f || height <= (gradeMeasured ? 0.065f : 0.12f)) return;
        AddStairFlight(foundation, body, scale, terrain, meshes, new(foot, forward, across, width, run, height), barracks || townHall);
    }

    /// <summary>将同一段石阶提交给绘制和行走碰撞，沿用主体的石材。</summary>
    /// <param name="foundation">石阶归属的建筑地基。</param><param name="body">已放置的主体。</param>
    /// <param name="scale">主体比例。</param><param name="terrain">石阶下的地面。</param>
    /// <param name="meshes">绘制列表。</param><param name="flight">这一段的位置和尺寸。</param>
    /// <param name="fillToGround">踏步侧面是否一直封到底下的斜坡。</param>
    private static void AddStairFlight(Foundation foundation, MeshInstance body, float scale, TerrainCache terrain,
        List<MeshInstance> meshes, StairFlight flight, bool fillToGround)
    {
        int index = foundation.ActiveStairs.Count;
        if (foundation.Stairs.Count == index) foundation.Stairs.Add(new MeshInstance());
        MeshInstance stairs = foundation.Stairs[index];
        FootingShape shape = foundation.Shape;
        float skirt = fillToGround ? StairBurial(terrain, flight.Foot, flight.Forward * flight.Run,
            flight.Across * (flight.Width * 0.5f)) : 0f;
        bool landing = flight.Rise == 0f;
        Vec3 size = stairs.Model == null ? new Vec3(0, 0, 0) : stairs.Model.Max - stairs.Model.Min;
        bool rebuild = stairs.Model == null || landing != (stairs.Model.Max.Z == 0f) ||
            Math.Abs(flight.Rise - stairs.Model.Max.Z) > 0.02f ||
            Math.Abs(skirt + stairs.Model.Min.Z) > 0.02f ||
            Math.Abs(flight.Run - size.Y) > 0.02f || Math.Abs(flight.Width - size.X) > 0.02f ||
            Vec3.Dot(flight.Forward, stairs.Basis.C1) < 0.5f;
        int foundationSlot = -1;
        if (rebuild)
        {
            if (WorldfallSectHallInterior.IsEasternHallAsset(shape.Source.Info("cultiway_asset")) &&
                shape.Source.Info("cultiway_style") == "base") foundationSlot = shape.Slot;
            stairs.Model = CreateStairs(flight.Width, flight.Run, flight.Rise, skirt, shape.Source, foundationSlot);
            size = stairs.Model.Max - stairs.Model.Min;
            stairs.Palette = foundationSlot >= 0 ? foundation.Palette : stairs.Model.SlotColor;
        }
        stairs.EnsurePose();
        stairs.Position = flight.Foot;
        stairs.Basis = new Mat3(flight.Across * (flight.Width / size.X), flight.Forward * (flight.Run / size.Y),
            new Vec3(0, 0, landing ? 1f : flight.Rise / stairs.Model.Max.Z));
        if (rebuild)
        {
            // 转角后的石纹仍按整座建筑的坐标铺设。
            WalkFlight local = FlightInHall(body, stairs, scale);
            float toSource = 1f / scale;
            Mat3 axes = new(local.Basis.C0 * toSource, local.Basis.C1 * toSource, local.Basis.C2 * toSource);
            int slot = foundationSlot >= 0 ? foundationSlot :
                shape.Source.SlotIndex(shape.Source.Info("cultiway_stair_stone") ?? "stone");
            WorldfallHallSurfaces.BindStone(stairs.Model, shape.Source, slot, local.Origin * toSource, axes);
        }
        stairs.Static = true;
        stairs.KeepSmall = true;
        stairs.Tag = foundation.Tag;
        if (!body.ShadowOnly) meshes.Add(stairs);
        foundation.ActiveStairs.Add(stairs);
    }

    /// <summary>门前太短时，从宽到窄试平台两侧，找到能接往街道或高地的路线。</summary>
    /// <param name="top">原门阶的外沿。</param><param name="forward">朝向大门的方向。</param>
    /// <param name="across">沿正面院墙的方向。</param><param name="width">门前平台的宽度。</param>
    /// <param name="depth">选定的平台进深，也是侧阶的宽度。</param><param name="terrain">实际地面。</param>
    /// <param name="building">石阶所属政厅。</param><param name="limit">每一侧查找地面的距离。</param>
    /// <returns>侧阶的位置和尺寸，没有足够空间时长度为零。</returns>
    private static StairFlight TownHallSideStairs(Vec3 top, Vec3 forward, Vec3 across, float width, ref float depth,
        TerrainCache terrain, Building building, float limit)
    {
        StairFlight shortest = default;
        while (true)
        {
            Vec3 middle = top - forward * (depth * 0.5f);
            for (int direction = -1; direction <= 1; direction += 2)
            {
                Vec3 inward = across * direction;
                Vec3 broad = Vec3.Cross(inward, new Vec3(0f, 0f, 1f));
                Vec3 sideTop = middle - inward * (width * 0.5f);
                float space = TownHallApproachLength(sideTop, inward, broad * (depth * 0.5f), terrain, building, limit);
                Vec3 foot = TownHallLanding(sideTop, inward, terrain, space, out float run, connectLevel: true);
                if (run > 0f && (shortest.Run == 0f || run < shortest.Run))
                    shortest = new StairFlight(foot, inward, broad, depth, run, sideTop.Z - foot.Z);
            }
            if (shortest.Run > 0f || depth <= TownHallTurnWidth) return shortest;
            depth = Math.Max(TownHallTurnWidth, depth - 0.30f);
        }
    }

    /// <summary>沿门外的街面量净空，在相邻建筑前留出人物可站立的位置。</summary>
    /// <param name="top">原门阶的外沿。</param><param name="forward">朝向大门的方向。</param>
    /// <param name="halfWidth">阶梯横向半宽。</param><param name="terrain">本帧地面。</param>
    /// <param name="building">本座政厅。</param><param name="limit">搜索范围。</param>
    /// <returns>可铺台阶的最大长度。</returns>
    private static float TownHallApproachLength(Vec3 top, Vec3 forward, Vec3 halfWidth, TerrainCache terrain,
        Building building, float limit)
    {
        const float landing = 0.16f;
        const float interval = 0.10f;
        int lanes = Math.Max(2, (int)Math.Ceiling(Math.Sqrt(Vec3.Dot(halfWidth, halfWidth)) * 2f / 0.75f));
        Vec3 lane = halfWidth * (2f / lanes);
        for (float distance = interval; distance <= limit + landing; distance += interval)
        {
            Vec3 edge = top - forward * distance - halfWidth;
            for (int i = 0; i <= lanes; i++)
                if (!OpenStairLand(terrain, edge + lane * i, building))
                    return Math.Max(0f, distance - interval - landing);
        }
        return limit;
    }

    /// <summary>台阶与落脚处应在地图陆地上，并留在相邻建筑的占地外。</summary>
    /// <param name="terrain">本帧地面。</param><param name="point">正在检查的位置。</param><param name="owner">本座政厅。</param>
    /// <returns>这一点可以铺设台阶。</returns>
    private static bool OpenStairLand(TerrainCache terrain, Vec3 point, Building owner)
    {
        if (point.X < 0.5f || point.Y < 0.5f || point.X > terrain.Width - 0.5f ||
            point.Y > terrain.Height - 0.5f || terrain.IsWaterAt(point.X, point.Y)) return false;
        Building occupying = World.world?.GetTile((int)point.X + terrain.OriginX, (int)point.Y + terrain.OriginY)?.building;
        return occupying == null || occupying == owner;
    }

    /// <summary>优先选平缓的台阶，窄街采用在空地内能落脚的短阶。</summary>
    /// <param name="top">台阶顶部。</param><param name="forward">朝向大门的方向。</param>
    /// <param name="terrain">本帧地面。</param><param name="space">门外可用长度。</param>
    /// <param name="run">实际使用的台阶长度。</param>
    /// <param name="connectLevel">从侧面接近平齐的高地时，是否也铺通道。</param>
    /// <returns>最下一阶接地的位置。</returns>
    private static Vec3 TownHallLanding(Vec3 top, Vec3 forward, TerrainCache terrain, float space, out float run,
        bool connectLevel = false)
    {
        const float minimum = 0.30f;
        run = 0f;
        Vec3 foot = top;
        if (space < minimum) return foot;
        int intervals = Math.Max(1, (int)Math.Ceiling((space - minimum) / 0.10f));
        for (int i = 0; i <= intervals; i++)
        {
            float distance = minimum + (space - minimum) * i / intervals;
            Vec3 point = top - forward * distance;
            point.Z = terrain.SampleHeight(point.X, point.Y) - 0.02f;
            float height = top.Z - point.Z;
            if (height <= 0.065f)
            {
                if (connectLevel && height >= -HallStairRise)
                {
                    point.Z = top.Z;
                    run = distance;
                    return point;
                }
                break;
            }
            if (height > distance * TownHallCompactGrade) continue;
            foot = point;
            run = distance;
            if (height <= distance * HallStairGrade) break;
        }
        return foot;
    }

    /// <summary>在门前逐段找实际落脚点，楼梯长度随地面高差变化。</summary>
    /// <param name="top">贴合原入口的楼梯顶部。</param><param name="forward">朝入口的方向。</param>
    /// <param name="terrain">本帧实际地面。</param><param name="minRun">最短水平距离。</param>
    /// <param name="maxRun">查找落脚点的范围。</param><param name="grade">允许的最大坡度。</param>
    /// <param name="run">底端到入口的水平距离。</param><returns>适合落脚的实际地面位置。</returns>
    private static Vec3 StairLanding(Vec3 top, Vec3 forward, TerrainCache terrain,
        float minRun, float maxRun, float grade, out float run)
    {
        for (float distance = minRun; distance <= maxRun; distance += 0.25f)
        {
            Vec3 point = top - forward * distance;
            if (point.X < 0.5f || point.Y < 0.5f || point.X > terrain.Width - 0.5f || point.Y > terrain.Height - 0.5f) break;
            if (terrain.IsWaterAt(point.X, point.Y)) continue;
            point.Z = terrain.SampleHeight(point.X, point.Y) - 0.02f;
            float height = top.Z - point.Z;
            if (height <= 0.065f) break;
            if (height > distance * grade) continue;
            run = distance;
            return point;
        }
        run = 0f;
        return top;
    }

    /// <summary>按军营楼梯两侧的地面向下补石脚，横坡上的踏面仍保持水平。</summary>
    /// <param name="terrain">本帧实际地面。</param><param name="foot">楼梯正中底端。</param>
    /// <param name="along">从底端到入口的水平距离和方向。</param><param name="across">半宽和横向方向。</param>
    /// <returns>底板应向下伸出的距离。</returns>
    private static float StairBurial(TerrainCache terrain, Vec3 foot, Vec3 along, Vec3 across)
    {
        float low = Math.Min(foot.Z + 0.02f, terrain.SampleHeight(foot.X, foot.Y));
        for (int i = 0; i <= 4; i++)
        {
            Vec3 at = foot + along * (i * 0.25f);
            low = Math.Min(low, terrain.SampleHeight(at.X - across.X, at.Y - across.Y));
            low = Math.Min(low, terrain.SampleHeight(at.X + across.X, at.Y + across.Y));
        }
        return Math.Max(0f, foot.Z - low + 0.035f);
    }

    /// <summary>先铺踏步和立面，再封两侧、背面与底面，内部不堆叠重复石块。</summary>
    /// <param name="width">石阶总宽。</param><param name="run">底端到入口的水平距离。</param>
    /// <param name="height">地面到入口的高差。</param>
    /// <param name="skirt">埋在踏步下面的实心石脚深度。</param>
    /// <param name="source">提供原材质的主体模型。</param>
    /// <param name="foundationSlot">沿用的地基材质槽，负数时使用原石阶的颜色。</param>
    /// <returns>闭合的石阶。</returns>
    private static MeshModel CreateStairs(float width, float run, float height, float skirt, MeshModel source, int foundationSlot)
    {
        MeshBuilder builder = new("cultiway_entrance_stairs");
        int stone = foundationSlot >= 0 ? builder.Slot("foundation", source.SlotKind[foundationSlot], source.SlotColor[foundationSlot]) :
            StairSlot(builder, source, "cultiway_stair_stone", "stone", TerrainCache.Rgb(133, 137, 141));
        int tread = foundationSlot >= 0 ? stone :
            StairSlot(builder, source, "cultiway_stair_tread", "stone_tread", TerrainCache.Rgb(163, 165, 162));
        builder.Part("stairs", -1, new Vec3(0, 0, 0));
        if (height == 0f)
        {
            builder.Box(stone, new Vec3(0f, run * 0.5f, -skirt * 0.5f), width * 0.5f, run * 0.5f, skirt * 0.5f);
            return builder.Build();
        }
        float riseLimit = IsHallModel(source) || WorldfallSectHallInterior.IsEasternHallAsset(source.Info("cultiway_asset"))
            ? HallStairRise : IsBarracksModel(source) ? 0.14f : 0.18f;
        int count = Math.Max(1, (int)Math.Ceiling(height / riseLimit));
        float half = width * 0.5f, depth = run / count, rise = height / count;
        Vec3[] profile = new Vec3[2 * count + 2];
        profile[0] = new Vec3(-half, run, -skirt);
        profile[1] = new Vec3(-half, 0, -skirt);
        for (int i = 0; i < count; i++)
        {
            float front = depth * i, back = depth * (i + 1), bottom = i == 0 ? -skirt : rise * i, top = rise * (i + 1);
            builder.Face(tread, [new(-half, front, top), new(half, front, top), new(half, back, top), new(-half, back, top)]);
            builder.Face(stone, [new(-half, front, bottom), new(half, front, bottom), new(half, front, top), new(-half, front, top)]);
            profile[2 + i * 2] = new Vec3(-half, front, top);
            profile[3 + i * 2] = new Vec3(-half, back, top);
        }
        builder.Face(stone, [new(half, run, -skirt), new(-half, run, -skirt), new(-half, run, height), new(half, run, height)]);
        builder.Face(stone, [new(-half, 0, -skirt), new(-half, run, -skirt), new(half, run, -skirt), new(half, 0, -skirt)]);
        // 两侧都以靠门的底角扇切，避免从凹形阶梯的顶角切出跨越踏步的三角形。
        for (int i = 1; i < profile.Length - 1; i++)
        {
            Vec3 a = profile[0], b = profile[i], c = profile[i + 1];
            builder.Face(stone, [a, b, c]);
            a.X = b.X = c.X = half;
            builder.Face(stone, [a, c, b]);
        }
        return builder.Build();
    }

    /// <summary>用原台阶的砖石材质和颜色铺设地形延长段。</summary>
    /// <param name="builder">正在生成的石阶。</param>
    /// <param name="source">原建筑模型。</param>
    /// <param name="option">指定原材质槽的模型选项。</param>
    /// <param name="name">延长段中的材质槽名称。</param>
    /// <param name="defaultColor">原建筑未指定材质时的石色。</param>
    private static int StairSlot(MeshBuilder builder, MeshModel source, string option, string name, uint defaultColor)
    {
        string material = source.Info(option);
        int index = material == null ? -1 : source.SlotIndex(material);
        return index < 0 ? builder.Slot(name, 4, defaultColor) :
            builder.Slot(name, source.SlotKind[index], source.SlotColor[index]);
    }
}
#endif
