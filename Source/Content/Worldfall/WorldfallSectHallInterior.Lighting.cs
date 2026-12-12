#if S3COND2_WORLDFALL
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using FirstPerson.Core;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cultiway.Content.Worldfall;

internal static partial class WorldfallSectHallInterior
{
    private static FieldInfo gpuRoomShape;
    private static Func<string, float> roomLightSetting;

    private static bool UsesGroundRoomLighting(Interior room) =>
        IsCourtyardRoom(room) || IsDockOfficeRoom(room);

    private static bool IsYuanHall1Room(Interior room) => room.Meshes[0].Model.Name == YuanHall1ModelName;

    /// <summary>给大殿和军营接入室内补光与直射窗光。</summary>
    private static void InstallHallLighting(Assembly assembly, Harmony harmony)
    {
        Type gpu = assembly.GetType("FirstPerson.Gpu.GpuRenderer");
        gpuRoomShape = AccessTools.Field(gpu, "RoomShape");
        MethodInfo setting = AccessTools.Method(gpu.GetNestedType("RoomLights", BindingFlags.NonPublic), "Get");
        roomLightSetting = (Func<string, float>)setting.CreateDelegate(typeof(Func<string, float>));
        harmony.Patch(AccessTools.Method(gpu, "RoomLightFrame"), transpiler: Hook(nameof(UseHallRoomLighting)));
        harmony.Patch(AccessTools.Method(gpu, "SetWindows"), postfix: Hook(nameof(ShadeHallWindowSun)));
    }

    /// <summary>在原生灯光计算处换入大殿参数，使全局灯光设置继续用于其他房间。</summary>
    private static IEnumerable<CodeInstruction> UseHallRoomLighting(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo native = roomLightSetting.Method;
        MethodInfo hall = AccessTools.Method(typeof(WorldfallSectHallInterior), nameof(HallRoomLight));
        List<CodeInstruction> code = new(instructions);
        for (int i = code.Count - 1; i > 0; i--)
        {
            if (!code[i].Calls(native) || code[i - 1].operand is not
                ("room_fill_day" or "room_fill_night" or "room_light" or "room_window" or "room_beam" or "room_soft")) continue;
            CodeInstruction loadRenderer = new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(code[i]);
            code[i].operand = hall;
            code.Insert(i, loadRenderer);
        }
        return code;
    }

    /// <summary>补亮三层室内。上下楼梯时，太阳照到同一处的强度保持一致。</summary>
    /// <param name="setting">原生灯光参数名称。</param>
    /// <param name="renderer">正在绘制房间的渲染器。</param>
    /// <returns>本次绘制使用的灯光参数。</returns>
    private static float HallRoomLight(string setting, object renderer)
    {
        float value = roomLightSetting(setting);
        if (gpuRoomShape.GetValue(renderer) is not Interior room || !RoomInteractions.TryGetValue(room, out _)) return value;
        if (UsesGroundRoomLighting(room))
        {
            return setting switch
            {
                "room_fill_day" => value * 2f,
                "room_fill_night" => value * 4.4f,
                "room_light" => value * (IsYuanHall1Room(room) ? 0.92f : 0.75f),
                "room_window" => value * 0.28f,
                "room_beam" => value * 0.22f,
                "room_soft" => Mathf.Max(value, 0.16f),
                _ => value
            };
        }
        return setting switch
        {
            "room_fill_day" => value * 2.85f,
            "room_fill_night" => value * 6.3f,
            "room_light" => value * 0.62f,
            "room_window" => value * 0.103f,
            "room_beam" => value * 0.19f,
            "room_soft" => Mathf.Max(value, 0.18f),
            _ => value
        };
    }

    /// <summary>压低窗洞投到地板和栏杆上的阳光，保留相同的开口和室外画面。</summary>
    /// <param name="cmd">世界正在使用的绘制命令。</param>
    /// <param name="cfg">包含当前昼夜和阳光颜色的绘制数据。</param>
    /// <param name="___RoomShape">正在绘制的房间。</param>
    private static void ShadeHallWindowSun(CommandBuffer cmd, FrameRenderer cfg, Interior ___RoomShape)
    {
        if (___RoomShape == null || !cfg.Air.Indoors || !RoomInteractions.TryGetValue(___RoomShape, out _)) return;
        const float strength = 0.28f / 255f;
        uint sun = cfg.Air.SunColor;
        cmd.SetGlobalVector("_FP_BeamSun", new Vector4(sun & 255, (sun >> 8) & 255, (sun >> 16) & 255, 0f) * strength);
    }

    /// <summary>给室内的纸灯补足漫射光，压低贴近天花板的亮斑。</summary>
    /// <param name="room">已载入模型灯笼位置的院落。</param>
    private static void SetUpCourtyardLighting(Interior room)
    {
        MeshInstance shell = room.Meshes[0];
        float rearThreshold = shell.Position.Y + 2.5f;
        float hallCeiling = shell.Model.Info("cultiway_open_hall") == "1"
            ? shell.Position.Z + HallFloors(shell.Model)[2]
            : float.NegativeInfinity;
        bool yurt = IsYuanHall1Room(room);
        for (int i = 0; i < room.Lights.Count; i++)
        {
            RoomLight lamp = room.Lights[i];
            PointLight light = lamp.Light;
            if (yurt || light.Z < hallCeiling)
            {
                // 高处吊灯照到地毯和客席，屏雕旁的矮灯只照亮主位附近。
                bool hanging = light.Z > room.Floor.OutsideHeight + 1.5f;
                light.Radius = hanging ? 4.15f : 2.20f;
                light.R = hanging ? 0.47f : 0.30f;
                light.Glow = hanging ? 0.024f : 0f;
            }
            else
            {
                bool rear = light.Y > rearThreshold;
                light.Radius = rear ? 2.45f : 1.95f;
                light.R = rear ? 0.40f : 0.34f;
                light.Glow = 0f;
            }
            light.G = light.R * 0.94f;
            light.B = light.R * 0.85f;
            light.Nz = -1f;
            lamp.Light = light;
            room.Lights[i] = lamp;
        }
    }

    /// <summary>按楼层调整灯笼，再用柔光补亮一楼地面和入口。</summary>
    /// <param name="room">已把原有灯笼位置载入的室内。</param>
    /// <param name="roomModel">模型里记录的楼层高度。</param>
    private static void SetUpHallLighting(Interior room, MeshModel roomModel)
    {
        float[] floors = HallFloors(roomModel);
        Vec3 origin = room.Meshes[0].Position;
        for (int i = 0; i < room.Lights.Count; i++)
        {
            RoomLight lamp = room.Lights[i];
            PointLight light = lamp.Light;
            int floor = HallFloor(floors, light.Z);
            float y = light.Y - origin.Y;
            bool passage = floor == 0 && (y < -3f || y > 2.9f);

            // 大厅用宽一些的灯光。楼上的房间较小，缩短照射距离，避免相邻灯光和窗光叠在一起。
            light.Radius = floor switch { 0 => passage ? 3.8f : 5.2f, 1 => 2.65f, _ => 2.2f };
            float strength = floor switch { 0 => passage ? 0.32f : 0.40f, 1 => 0.23f, _ => 0.20f };
            light.R = strength;
            light.G = strength * 0.93f;
            light.B = strength * 0.84f;
            light.Nz = -1f;
            light.Glow = 0f;
            lamp.Light = light;
            room.Lights[i] = lamp;
        }

        // 在柱间补上灯笼反射的柔光，往下照到地毯、台阶和玄关。
        for (int bay = -1; bay <= 1; bay++)
            AddHallFill(room, origin.X + bay * 3.35f, origin.Y - 0.85f, floors[0] + 1.45f, 4.4f, 0.34f);
        AddHallFill(room, origin.X, origin.Y - 5.25f, floors[0] + 1.2f, 3.25f, 0.30f);
    }

    /// <summary>用原生点光补足地面的间接光，光线朝下。</summary>
    /// <param name="room">要照亮的大殿室内。</param>
    /// <param name="x">光源的横向位置。</param>
    /// <param name="y">光源的前后位置。</param>
    /// <param name="z">光源的高度。</param>
    /// <param name="radius">柔光的覆盖距离。</param>
    /// <param name="strength">柔光的亮度。</param>
    private static void AddHallFill(Interior room, float x, float y, float z, float radius, float strength)
    {
        room.Lights.Add(new RoomLight
        {
            Light = new PointLight
            {
                X = x, Y = y, Z = z, Radius = radius,
                R = strength, G = strength * 0.98f, B = strength * 0.93f, Nz = -1f
            }
        });
    }
}
#endif
