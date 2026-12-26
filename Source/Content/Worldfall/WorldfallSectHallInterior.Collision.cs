#if S3COND2_WORLDFALL
using System;
using System.Collections.Generic;
using FirstPerson.Core;
using UnityEngine;

namespace Cultiway.Content.Worldfall;

internal static partial class WorldfallSectHallInterior
{
    private static Func<float> roomBodyHeight;

    /// <summary>按实际墙面和窗框建立阻挡，原模型里的门洞继续留空。</summary>
    private static Bounds[] ReadHallWalls(MeshInstance shell)
    {
        MeshModel model = shell.Model;
        int plaster = model.SlotIndex(model.Info("cultiway_wall_slot"));
        int outerWall = model.SlotIndex(model.Info("cultiway_outer_wall_slot"));
        HashSet<Bounds> walls = new();
        foreach (MeshPart part in model.Parts)
        {
            if (part.Name.StartsWith("matched_window_", StringComparison.Ordinal))
            {
                Bounds window = new(HallWallVertex(shell, part, 0), Vector3.zero);
                for (int vertex = 1; vertex < part.VertexCount; vertex++)
                    window.Encapsulate(HallWallVertex(shell, part, vertex));
                walls.Add(window);
                continue;
            }
            for (int i = 0; i < part.TriangleCount; i++)
            {
                if (part.Slot[i] != plaster && part.Slot[i] != outerWall) continue;
                int triangle = i * 3;
                Bounds face = new(HallWallVertex(shell, part, part.Tri[triangle]), Vector3.zero);
                face.Encapsulate(HallWallVertex(shell, part, part.Tri[triangle + 1]));
                face.Encapsulate(HallWallVertex(shell, part, part.Tri[triangle + 2]));
                Vector3 size = face.size;
                if (size.z > 0.015f && Mathf.Min(size.x, size.y) < 0.003f) walls.Add(face);
            }
        }
        Bounds[] result = new Bounds[walls.Count];
        walls.CopyTo(result);
        return result;
    }

    /// <summary>把墙面和窗框顶点换算到房间坐标。</summary>
    private static Vector3 HallWallVertex(MeshInstance shell, MeshPart part, int vertex)
    {
        int i = vertex * 3;
        Vec3 point = shell.Position + shell.Basis.Mul(new Vec3(part.Pos[i], part.Pos[i + 1], part.Pos[i + 2]));
        return new Vector3(point.X, point.Y, point.Z);
    }

    /// <summary>沿移动路线检查人物躯干，保留实际楼层和门洞高度。</summary>
    private static bool HallWallBlocksBody(RoomInteraction interaction, Vector2 from, Vector2 to, float feet)
    {
        float halfHeight = RoomFloor.HeadOf(roomBodyHeight()) * 0.5f;
        float z = feet + halfHeight + 0.02f;
        return HallWallTravel(interaction, new Vector3(from.x, from.y, z), new Vector3(to.x, to.y, z),
            new Vector3(0.14f, 0.14f, halfHeight)) < 1f;
    }

    /// <summary>取得碰壁前能走完的比例，已经贴墙时允许沿墙或离开。</summary>
    private static float HallWallTravel(RoomInteraction interaction, Vector3 from, Vector3 to, Vector3 padding)
    {
        Vector3 motion = to - from;
        float length = motion.magnitude;
        if (length < 0.0001f) return 1f;
        Vector3 direction = motion / length;
        Vector3 low = Vector3.Min(from, to) - padding;
        Vector3 high = Vector3.Max(from, to) + padding;
        float stop = length;
        foreach (Bounds wall in interaction.Walls)
        {
            Vector3 min = wall.min, max = wall.max;
            if (low.x > max.x || high.x < min.x || low.y > max.y || high.y < min.y || low.z > max.z || high.z < min.z)
                continue;
            min -= padding;
            max += padding;
            if (from.x >= min.x && from.x <= max.x && from.y >= min.y && from.y <= max.y &&
                from.z >= min.z && from.z <= max.z)
            {
                Vector3 offset = from - wall.center;
                bool acrossX = wall.size.x < wall.size.y;
                if (acrossX ? offset.x * motion.x >= 0f : offset.y * motion.y >= 0f) continue;
                return 0f;
            }
            float enter = 0f, leave = stop;
            if (ClipWallAxis(from.x, direction.x, min.x, max.x, ref enter, ref leave) &&
                ClipWallAxis(from.y, direction.y, min.y, max.y, ref enter, ref leave) &&
                ClipWallAxis(from.z, direction.z, min.z, max.z, ref enter, ref leave) && enter < stop)
                stop = Mathf.Max(0f, enter - 0.003f);
        }
        return stop / length;
    }

    /// <summary>把与墙重叠的行进区间裁到这一轴的两侧边界之间。</summary>
    /// <param name="start">起点坐标。</param><param name="step">行进方向在这一轴的分量。</param>
    /// <param name="low">壁面较小坐标。</param><param name="high">壁面较大坐标。</param>
    /// <param name="enter">最早相交距离。</param><param name="leave">最晚相交距离。</param>
    private static bool ClipWallAxis(float start, float step, float low, float high, ref float enter, ref float leave)
    {
        if (step == 0f) return start >= low && start <= high;
        float a = (low - start) / step, b = (high - start) / step;
        enter = Mathf.Max(enter, Mathf.Min(a, b));
        leave = Mathf.Min(leave, Mathf.Max(a, b));
        return enter <= leave;
    }

    /// <summary>略过隔着实墙的椅子，避免落座动作把人物带过去。</summary>
    private static bool SeatBehindHallWall(bool taken, object house, Vector2 from, Vector2 seat)
    {
        if (taken) return true;
        if (!TryHallInteraction(house, out Interior room, out RoomInteraction interaction)) return false;
        float feet = floorHeight();
        return IsCourtyardRoom(room)
            ? CourtyardFurnitureBlocked(interaction, from, seat, feet)
            : HallWallBlocksBody(interaction, from, seat, feet);
    }

    /// <summary>把坐下时的镜头拉回墙内，保留人物的坐姿和观察方向。</summary>
    private static void KeepSeatedCameraInside(ViewState eye, object ___Interior, bool ____poseIndoors, ref ViewState __result)
    {
        if (!____poseIndoors || !TryHallInteraction(___Interior, out _, out RoomInteraction interaction)) return;
        Vector3 start = new(eye.X, eye.Y, eye.Z);
        Vector3 end = new(__result.X, __result.Y, __result.Z);
        float fraction = HallWallTravel(interaction, start, end, Vector3.one * 0.12f);
        Vector3 at = Vector3.LerpUnclamped(start, end, fraction);
        __result.X = at.x;
        __result.Y = at.y;
        __result.Z = at.z;
    }

    /// <summary>第三人称镜头也按当前高度避开室内墙面。</summary>
    private static void KeepRoomCameraInside(Vector3 q, Interior room, ref bool __result)
    {
        if (__result || !RoomInteractions.TryGetValue(room, out RoomInteraction interaction)) return;
        foreach (Bounds wall in interaction.Walls)
        {
            if (wall.SqrDistance(q) > 0.12f * 0.12f) continue;
            __result = true;
            return;
        }
    }
}
#endif
