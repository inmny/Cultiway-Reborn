using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Cultiway.Content.Const
{
    /// <summary>
    /// 文化皮肤 → 建筑风格贴图。
    /// 挂接原版 <c>BuildingAsset.get_override_sprites_main</c>（渲染取帧时逐建筑调用）。
    /// 目录级判定：只要风格目录 <c>cultiway/building_skins/&lt;风格key&gt;/&lt;建筑id&gt;/</c>
    /// 下存在该建筑的贴图，就整体只使用风格包贴图（缺失的变体条目用风格包内其他变体顶替，
    /// 绝不与通用贴图混用）；目录下无任何贴图时返回 null，由原版回落通用贴图。
    /// 目录结构与基础目录一致：单帧条目为 <c>main_N.png</c>，多帧动画条目为
    /// <c>main_N_0.png、main_N_1.png...</c>（兼容历史命名 <c>main_N _0.png</c>，多帧优先于单帧）。
    /// </summary>
    public static class EasternHumanBuildingSkinSprites
    {
        /// <summary>建筑风格包的资源目录。</summary>
        private const string RootPath = "cultiway/building_skins/";
        /// <summary>使用基础贴图的通用风格。</summary>
        private const string DefaultStyleKey = "1";
        /// <summary>每种建筑允许读取的变体数量。</summary>
        private const int MaxEntries = 16;

        /// <summary>主线程加载完成后一次发布，绘制时只读取。</summary>
        private static volatile IReadOnlyDictionary<(string Style, string BuildingId), Sprite[][]> buildingEntries =
            new Dictionary<(string, string), Sprite[][]>();

        /// <summary>在主线程准备贴图，供多线程绘制直接读取。</summary>
        internal static void Load()
        {
            var loaded = new Dictionary<(string, string), Sprite[][]>();
            var buildings = AssetManager.buildings.list.Where(asset => asset.get_override_sprites_main == OverrideMain).ToArray();
            for (int index = 0; index < Actors.EasternHuman.skin_citizen_male.Length; index++)
            {
                if (!EasternHumanSkinStyles.TryGetKey(index, out string style) || style == DefaultStyleKey) continue;
                string folder = RootPath + style;
                if (Resources.LoadAll<Sprite>(folder).Length == 0) continue;

                foreach (var building in buildings)
                {
                    var sprites = Resources.LoadAll<Sprite>($"{folder}/{building.id}");
                    if (sprites.Length == 0) continue;

                    var byName = new Dictionary<string, Sprite>(sprites.Length, StringComparer.OrdinalIgnoreCase);
                    foreach (var sprite in sprites) byName[sprite.name] = sprite;
                    var entries = new Sprite[MaxEntries][];
                    for (int entry = 0; entry < entries.Length; entry++)
                        entries[entry] = ReadEntry(byName, entry);
                    loaded[(style, building.id)] = entries;
                }
            }
            buildingEntries = loaded;
        }

        /// <summary>渲染取帧回调：返回风格包中该建筑的帧序列；风格包未收录该建筑时返回 null。</summary>
        /// <param name="building">正在绘制的建筑。</param>
        public static Sprite[] OverrideMain(Building building)
        {
            var culture = building.city?.culture;
            if (culture == null) return null;
            culture.data.get(ContentCultureDataKeys.SkinID_int, out int skin_id, -1);
            if (skin_id < 0) return null;
            if (!EasternHumanSkinStyles.TryGetKey(skin_id, out string style)) return null;
            if (style == DefaultStyleKey) return null;

            if (!buildingEntries.TryGetValue((style, building.asset.id), out var entries)) return null;

            int entry = building.animData_index;
            if (entry < 0 || entry >= entries.Length || entries[entry] == null)
            {
                // 该变体条目在风格包中缺失：用风格包内任一已有变体顶替，保持整体风格统一
                foreach (Sprite[] frames in entries)
                {
                    if (frames != null)
                    {
                        return frames;
                    }
                }
                return null;
            }
            return entries[entry];
        }

        /// <summary>优先读取连续动画帧，其次读取同编号的静态贴图。</summary>
        /// <param name="byName">本建筑按名称查找的已加载贴图。</param>
        /// <param name="entry">建筑外观的变体编号。</param>
        private static Sprite[] ReadEntry(Dictionary<string, Sprite> byName, int entry)
        {
            // 多帧动画条目优先（如风车叶片动画）：main_N_0.png、main_N_1.png...
            // 兼容历史文件名怪癖：部分基础素材动画帧为 "main_N _K.png"（下划线前带空格，原版加载器靠 int.Parse 容忍）
            List<Sprite> frames = new();
            for (int f = 0; f < 64; f++)
            {
                if (!byName.TryGetValue($"main_{entry}_{f}", out var frame) &&
                    !byName.TryGetValue($"main_{entry} _{f}", out frame)) break;
                frames.Add(frame);
            }
            if (frames.Count > 0)
            {
                return frames.ToArray();
            }

            // 单帧条目：main_N.png
            return byName.TryGetValue($"main_{entry}", out var single) || byName.TryGetValue($"main_{entry} ", out single)
                ? new[] { single } : null;
        }
    }
}
