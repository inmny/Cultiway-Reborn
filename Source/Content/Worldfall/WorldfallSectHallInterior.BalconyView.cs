#if S3COND2_WORLDFALL
using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using FirstPerson.Core;
using HarmonyLib;
using UnityEngine;

namespace Cultiway.Content.Worldfall;

internal static partial class WorldfallSectHallInterior
{
    /// <summary>室内在模型文件里的距离换算，和原生房间构造一致。</summary>
    private const float RoomModelScale = 1.75f;
    /// <summary>读取当前正在显示的原生房间。</summary>
    private static PropertyInfo visitedRoom;
    private static BalconyFrame rearBalcony;
    private static BalconyFrame[] frontBalconies;
    /// <summary>分离外景中的廊柱、檐口和栈桥，沿用各档外模的几何和材质。</summary>
    private static readonly ConditionalWeakTable<MeshModel, MeshModel> DoorwayOutlookModels = new();

    /// <summary>记下本次建筑放置后门外部件的位置和颜色。</summary>
    /// <param name="door">这座建筑的门口。</param><param name="body">本帧放好的外模。</param>
    private static void PlaceDoorwayOutlook(Doorway door, MeshInstance body)
    {
        MeshInstance outlook = door.OutlookGeometry ??= new MeshInstance { Static = true, KeepSmall = true };
        outlook.Model = DoorwayOutlookModels.GetValue(body.Model, ExtractDoorwayOutlook);
        outlook.Position = body.Position;
        outlook.Basis = body.Basis;
        outlook.Palette = body.Palette;
    }

    /// <summary>保留门外可见的部件，使主体被隐藏时仍能显示这些部件。</summary>
    /// <param name="source">当前档的建筑外模。</param><returns>单独绘制的门外部件。</returns>
    private static MeshModel ExtractDoorwayOutlook(MeshModel source)
    {
        string[] names = (source.Info("cultiway_porch_parts") ?? "deck,posts,pier_trim").Split(',');
        MeshPart[] parts = source.Parts.Where(part => names.Contains(part.Name))
            .Select(static part => new MeshPart
            {
                Name = part.Name, Parent = -1, Pivot = part.Pivot, Pos = part.Pos, Nrm = part.Nrm,
                Tri = part.Tri, Slot = part.Slot, Axis = part.Axis, Uv = part.Uv, Tan = part.Tan,
                Soft = part.Soft, Face = part.Face, Version = part.Version
            }).ToArray();
        return source.Derive(source.Name + "_outlook", parts);
    }

    /// <summary>在拍摄外景之前，放入门窗外的前廊或栈桥。</summary>
    /// <param name="house">正在显示的原生房间控制器。</param>
    /// <param name="renderer">已收集本帧室外网格的绘制器。</param>
    private static void DrawDoorwayOutlook(object house, FrameRenderer renderer)
    {
        if (visitedRoom.GetValue(house) is Interior room &&
            HallRooms.TryGetValue(room, out Building building) && Doors.TryGetValue(building, out Doorway door) &&
            door.OutlookGeometry is MeshInstance mesh) renderer.Meshes.Add(mesh);
    }

    /// <summary>一层楼的环廊范围，由楼身和前凸处的廊板、墙线组成。</summary>
    private readonly struct GalleryPlan
    {
        /// <summary>主楼外墙与门窗凸跨的墙线。</summary>
        private readonly Rect walls, entranceWalls;
        /// <summary>主楼四周与凸跨前方廊板的外沿。</summary>
        private readonly Rect deck, entranceDeck;

        /// <summary>用同层中门把模型平面换算到房间的位置。</summary>
        /// <param name="record">以地图格为单位的墙线与廊板范围。</param>
        /// <param name="door">此层中门的位置。</param>
        internal GalleryPlan(string record, Vector2 door)
        {
            float[] bounds = Array.ConvertAll(record.Split(','), Number);
            float frontWall = bounds[1], frontDeck = bounds[4];
            walls = FromDoor(door, bounds[0], frontWall, bounds[2]);
            deck = FromDoor(door, bounds[3], frontDeck, bounds[5]);
            entranceWalls = FromDoor(door, bounds[6], bounds[7], frontWall);
            entranceDeck = FromDoor(door, bounds[8], bounds[9], frontDeck);
        }

        /// <summary>用相对中门的左右半宽及前后距离得到实际范围。</summary>
        /// <param name="door">中门位置。</param><param name="halfWidth">一侧的宽度。</param>
        /// <param name="front">前边相对门的位置。</param><param name="back">后边相对门的位置。</param>
        private static Rect FromDoor(Vector2 door, float halfWidth, float front, float back) =>
            Rect.MinMaxRect(door.x - halfWidth, door.y + front, door.x + halfWidth, door.y + back);

        /// <summary>判断当前位置是否在墙外的廊板上。</summary>
        /// <param name="point">当前视点所在的平面位置。</param>
        internal bool OnDeck(Vector2 point) => (deck.Contains(point) || entranceDeck.Contains(point)) &&
            !walls.Contains(point) && !entranceWalls.Contains(point);
    }

    /// <summary>同一个阳台在房间和室外模型里的位置。</summary>
    private sealed class BalconyFrame
    {
        /// <summary>室内阳台的中线、后沿和地面。</summary>
        internal Vec3 Inside;
        /// <summary>室外模型对应的参照点。</summary>
        internal Vec3 Outside;
        /// <summary>从室内距离换到室外模型距离的比例。</summary>
        internal Vec3 Scale;
    }

    /// <summary>接入原生窗外画面，按实际位置和朝向取景。</summary>
    /// <param name="house">原生的房间控制器类型。</param>
    /// <param name="harmony">现有模型补丁组。</param>
    /// <param name="hasGroundRoom">是否有共用门口取景的院落或厅室。</param>
    private static void InstallRoomOutlook(Type house, Harmony harmony, bool hasGroundRoom)
    {
        string rear = model?.Info("cultiway_balcony_frame");
        if (rear == null && !hasGroundRoom) return;
        rearBalcony = rear == null ? null : ReadBalconyFrame(rear);
        string front = model?.Info("cultiway_front_balcony_frames");
        frontBalconies = front == null ? [] : Array.ConvertAll(front.Split('|'), ReadBalconyFrame);
        harmony.Patch(AccessTools.Method(house, "OutsideView"), postfix: Hook(nameof(UseRoomOutsideView)));
        harmony.Patch(AccessTools.Method(house, "PortalInView",
            [typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float)]),
            postfix: Hook(nameof(UseRoomOpeningView)));
    }

    /// <summary>从大殿模型读取房间与室外对应的阳台参照点。</summary>
    private static BalconyFrame ReadBalconyFrame(string record)
    {
        float[] values = Array.ConvertAll(record.Split(','), Number);
        return new BalconyFrame
        {
            Inside = new Vec3(values[0], values[1], values[2]),
            Outside = new Vec3(values[3], values[4], values[5]),
            Scale = new Vec3(values[6], values[7], values[8])
        };
    }

    /// <summary>给开口标出实际相通的楼层。挑空大厅的一、二层共用门窗天光。</summary>
    /// <param name="room">由模型构造的多层房间。</param>
    private static void SetBalconyLightFloor(Interior room)
    {
        MeshModel roomModel = room.Meshes[0].Model;
        float[] floors = HallFloors(roomModel);
        bool openHall = roomModel.Info("cultiway_open_hall") == "1";
        for (int i = 0; i < room.Windows.Count; i++)
        {
            LightWindow window = room.Windows[i];
            int floor = HallFloor(floors, window.Center.Z);
            int ceiling = floor + 1;
            if (openHall && floor < 2)
            {
                floor = 0;
                ceiling = 2;
            }
            window.FloorZ = floors[floor] - 0.05f;
            window.TopZ = (ceiling < floors.Length ? floors[ceiling] : room.Top) - 0.05f;
            room.Windows[i] = window;
        }
    }

    /// <summary>看到正门或同层开口，或站在开放的柱廊上时，绘制外景。</summary>
    /// <param name="__instance">正在显示的原生房间控制器。</param>
    /// <param name="x">视点的横向位置。</param>
    /// <param name="y">视点的纵向位置。</param>
    /// <param name="z">视点的高度。</param>
    /// <param name="yaw">观察方向。</param>
    /// <param name="fov">横向视角。</param>
    /// <param name="pitch">视点的仰俯角。</param>
    /// <param name="halfUp">纵向半视角。</param>
    /// <param name="__result">原生检查是否看到窗外。</param>
    private static void UseRoomOpeningView(object __instance, float x, float y, float yaw, float fov, float z,
        float pitch, float halfUp, ref bool __result)
    {
        if (visitedRoom.GetValue(__instance) is not Interior room) return;
        if (HasOpenCourtyard(room))
        {
            __result = true;
            return;
        }
        Vec3 eye = new Vec3(x, y, z);
        Vec3 forward = new Vec3(Mathf.Cos(yaw), Mathf.Sin(yaw), 0f);
        float horizontal = fov * 0.5f + 0.5f;
        if (RoomInteractions.TryGetValue(room, out RoomInteraction interaction) && interaction.GateView is LightWindow gate)
        {
            if (IsOnGallery(interaction, eye))
            {
                __result = true;
                return;
            }
            bool gateVisible = (interaction.Gate == null || interaction.Gate.Opening > 0.01f) &&
                OpeningInView(gate, eye, forward, yaw, horizontal, pitch, halfUp);
            bool windowVisible = __result && IsDockOfficeRoom(room) &&
                interaction.Doors.Exists(static door => door.IsWindow && door.Opening > 0.01f);
            if (!gateVisible && !float.IsNaN(z) && (room.Meshes[0].Model.Name == YuanHall2ModelName || IsLinkedRoom(room)))
            {
                foreach (LightWindow opening in room.Windows)
                {
                    if (z < opening.FloorZ || z >= opening.TopZ ||
                        !OpeningInView(opening, eye, forward, yaw, horizontal, pitch, halfUp)) continue;
                    Vector2 center = new(opening.Center.X, opening.Center.Y);
                    if (interaction.Doors.Exists(door => door.Opening <= 0.01f &&
                        Mathf.Abs(door.Floor + door.Height * 0.5f - opening.Center.Z) < 0.25f &&
                        AtDoorSill(door, center, 0.16f))) continue;
                    windowVisible = true;
                    break;
                }
            }
            __result = gateVisible || windowVisible;
            return;
        }

        if (float.IsNaN(z) || rearBalcony == null ||
            !HallRooms.TryGetValue(room, out Building building) || !IsHall(building)) return;
        __result = false;
        foreach (LightWindow opening in room.Windows)
        {
            if (z < opening.FloorZ || z >= opening.TopZ) continue;
            if (!OpeningInView(opening, eye, forward, yaw, horizontal, pitch, halfUp)) continue;
            __result = true;
            return;
        }
    }

    /// <summary>人在楼身外的环廊上时，向任意方向观察都沿用真实外景。</summary>
    /// <param name="interaction">这座大厅的楼层和门槛。</param><param name="eye">当前视点。</param>
    private static bool IsOnGallery(RoomInteraction interaction, Vec3 eye)
    {
        if (interaction.Galleries == null || float.IsNaN(eye.Z)) return false;
        int floor = HallFloor(interaction.Floors, eye.Z);
        return floor < interaction.Galleries.Length && interaction.Galleries[floor].OnDeck(new Vector2(eye.X, eye.Y));
    }

    /// <summary>用视野中线和开口两端检查正门或窗洞是否可见。</summary>
    /// <param name="opening">实际开口。</param><param name="eye">室内视点。</param>
    /// <param name="forward">视线的水平单位向量。</param><param name="yaw">视线方向。</param>
    /// <param name="horizontal">横向半视角。</param><param name="pitch">仰俯角。</param><param name="halfUp">纵向半视角。</param>
    private static bool OpeningInView(LightWindow opening, Vec3 eye, Vec3 forward, float yaw, float horizontal,
        float pitch, float halfUp)
    {
        Vec3 center = opening.Center - eye;
        // 只用水平分量测开口前后，兼容不带视点高度的原生调用。
        Vec3 flat = new(center.X, center.Y, 0f);
        float depth = Vec3.Dot(flat, opening.Inward);
        if (depth > 0f) return false;

        float toward = Vec3.Dot(forward, opening.Inward);
        if (toward < -0.0001f)
        {
            float distance = depth / toward;
            float along = Vec3.Dot(forward * distance - flat, opening.Right);
            if (Mathf.Abs(along) <= opening.HalfWidth &&
                IsOpeningHeightVisible(center.Z, opening.HalfHeight, distance, pitch, halfUp)) return true;
        }

        Vec3 side = opening.Right * opening.HalfWidth;
        return IsOpeningEdgeVisible(center - side, opening.HalfHeight, yaw, horizontal, pitch, halfUp) ||
               IsOpeningEdgeVisible(center + side, opening.HalfHeight, yaw, horizontal, pitch, halfUp);
    }

    /// <summary>检查开口的一端是否进了横向和纵向视野。</summary>
    /// <param name="edge">开口边缘相对视点的位置。</param>
    /// <param name="halfHeight">开口的一半高度。</param>
    /// <param name="yaw">观察方向。</param>
    /// <param name="horizontal">横向半视角。</param>
    /// <param name="pitch">视点的仰俯角。</param>
    /// <param name="halfUp">纵向半视角。</param>
    private static bool IsOpeningEdgeVisible(Vec3 edge, float halfHeight, float yaw, float horizontal,
        float pitch, float halfUp)
    {
        float angle = Mathf.Atan2(edge.Y, edge.X);
        return Mathf.Abs(Mathf.DeltaAngle(yaw * Mathf.Rad2Deg, angle * Mathf.Rad2Deg)) <= horizontal * Mathf.Rad2Deg &&
               IsOpeningHeightVisible(edge.Z, halfHeight, Mathf.Sqrt(edge.X * edge.X + edge.Y * edge.Y), pitch, halfUp);
    }

    /// <summary>检查开口的顶边和底边是否跨进上下视角。</summary>
    /// <param name="height">开口中心相对视点的高度。</param>
    /// <param name="halfHeight">开口的一半高度。</param>
    /// <param name="distance">视点到开口的水平距离。</param>
    /// <param name="pitch">视点的仰俯角。</param>
    /// <param name="halfUp">纵向半视角。</param>
    private static bool IsOpeningHeightVisible(float height, float halfHeight, float distance, float pitch, float halfUp)
    {
        if (float.IsNaN(height)) return true;
        distance = Mathf.Max(0.2f, distance);
        return Mathf.Atan2(height - halfHeight, distance) <= pitch + halfUp &&
               Mathf.Atan2(height + halfHeight, distance) >= pitch - halfUp;
    }

    /// <summary>把室内视点和观察方向放到外模对应的门口或阳台。</summary>
    /// <param name="__instance">正在显示的原生房间控制器。</param>
    /// <param name="inside">当前房间里的视点。</param>
    /// <param name="__result">用来绘制实际窗外画面的视点。</param>
    private static void UseRoomOutsideView(object __instance, ViewState inside, ref ViewState __result)
    {
        if (visitedRoom.GetValue(__instance) is not Interior room || !HallRooms.TryGetValue(room, out Building building) ||
            !Doors.TryGetValue(building, out Doorway door)) return;
        if (RoomInteractions.TryGetValue(room, out RoomInteraction interaction) && interaction.GateView is LightWindow gate)
        {
            __result = BarracksOutsideView(inside, gate, door, building.asset.fundament.width);
            if (IsDockOfficeRoom(room)) __result.Z += DockOfficeFloorOffset;
            return;
        }
        if (rearBalcony == null || !IsHall(building)) return;

        Vec3 roomOrigin = room.Meshes[0].Position;
        BalconyFrame balconyFrame = rearBalcony;
        if (frontBalconies.Length > 0)
        {
            if (frontBalconies.Length > 1 && inside.Z >= frontBalconies[1].Inside.Z - 0.05f)
                balconyFrame = frontBalconies[1];
            else if (inside.Y <= roomOrigin.Y - 2.695f ||
                     (inside.Y < roomOrigin.Y + 2.70f && Mathf.Sin(inside.Yaw) < 0f))
                balconyFrame = frontBalconies[0];
        }
        Vec3 delta = new Vec3(inside.X, inside.Y, inside.Z) - roomOrigin - balconyFrame.Inside;
        Vec3 rear = door.Basis.C1;
        Vec3 right = new Vec3(rear.Y, -rear.X, 0);
        Vec3 position = door.Position + door.Basis.Mul(balconyFrame.Outside)
                        + right * (delta.X * balconyFrame.Scale.X)
                        + rear * (delta.Y * balconyFrame.Scale.Y)
                        + door.Basis.C2 * (delta.Z * balconyFrame.Scale.Z);
        __result = inside;
        __result.X = position.X;
        __result.Y = position.Y;
        __result.Z = position.Z;
        __result.Yaw += Mathf.Atan2(rear.Y, rear.X) - Mathf.PI * 0.5f;
    }
}
#endif
