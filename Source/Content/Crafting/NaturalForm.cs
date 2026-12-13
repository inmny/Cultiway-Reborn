using Cultiway.Content.Components;
using Cultiway.Core.Progression;
using Cultiway.Utils.Extension;
using UnityEngine;
using static Cultiway.Content.Components.MaterialStructure;

namespace Cultiway.Content.Crafting;

/// <summary>矿体或植株的实物构造。五个三位部件、四位姿态、三次两位演化和来源类型随材料一起保存。</summary>
internal readonly struct NaturalForm(int code)
{
    /// <summary>原版单位和建筑的存档键。零表示旧物。</summary>
    internal const string Key = "cultiway.nature.1";
    /// <summary>灵植或矿体与采收批次共享的稳定编号。</summary>
    internal readonly int Code = code;
    /// <summary>株形或矿形。</summary>
    internal int Body => Code & 7;
    /// <summary>花果或晶面。</summary>
    internal int Crown => Code >> 3 & 7;
    /// <summary>叶形或晶色。</summary>
    internal int Blade => Code >> 6 & 7;
    /// <summary>花色或母岩。</summary>
    internal int Color => Code >> 9 & 7;
    /// <summary>叶色或伴生。</summary>
    internal int Base => Code >> 12 & 7;
    /// <summary>该个体的分枝方向与晶根朝向。</summary>
    internal int Pose => Code >> 15 & 15;
    internal bool Ore => (Code & 1 << 25) != 0;
    internal bool Valid => Code >> 26 == 1 && Body < 5 && Crown < 5 && Blade < (Ore ? 6 : 5) &&
                           Color < (Ore ? 5 : 7) && Base < 5;
    /// <summary>按成长顺序保留霜晶、雷脉和阳髓，零为未生长。</summary>
    internal int Mark(int index) => Code >> (19 + 2 * index) & 3;
    internal int Count => Mark(2) != 0 ? 3 : Mark(1) != 0 ? 2 : Mark(0) != 0 ? 1 : 0;
    internal int Latest => Count == 0 ? 0 : Mark(Count - 1);
    internal NaturalForm Evolve(int mark) => Count >= 3 ? this : new(Code | mark << (19 + Count * 2));

    /// <summary>模块采用稳定序号，绘制、存档和采收都不再调用随机数。</summary>
    internal static NaturalForm Create(bool ore, int body, int crown, int blade, int color, int foundation, int pose) =>
        new(1 << 26 | (ore ? 1 << 25 : 0) | body | crown << 3 | blade << 6 | color << 9 | foundation << 12 | (pose & 15) << 15);

    /// <summary>同一世界内用稳定来源分开抽取各部件，不推进原版的全局随机序列。</summary>
    internal static int Seed(long identity, int site)
    {
        unchecked
        {
            uint h = (uint)identity ^ (uint)(identity >> 32) ^ (uint)site * 0x9e3779b9u;
            foreach (char c in MapBox.current_world_seed_id.ToString()) h = (h ^ c) * 16777619;
            h = (h ^ h >> 16) * 0x7feb352d;
            h = (h ^ h >> 15) * 0x846ca68b;
            return (int)((h ^ h >> 16) & int.MaxValue);
        }
    }

    /// <summary>品名描述显著特征。批号、灵植本名和物性互相独立。</summary>
    internal string Name
    {
        get
        {
            string prefix = Latest == 0 ? "" : Term("Mark", Latest);
            return Ore ? prefix + Term("Gem", Blade) + Term("Rock", Body) :
                prefix + Term("Color", Color) + Term("Bud", Crown) + (Body == 0 ? "" : Term("Habit", Body));
        }
    }

    /// <summary>取出部位或伴生物本身的名称。</summary>
    internal string PartName(bool side) => Ore ? Term(side ? "Vein" : "Facet", side ? Base : Crown) :
        Term(side ? "Leaf" : "Bud", side ? Blade : Crown);

    private static string Term(string part, int number) => ($"Cultiway.Nature.{part}.{number}").Localize();

    /// <summary>把已有结构上实际长出的特征冻结到本批材料。剪叶不会带走整株的木纹和晶格。</summary>
    internal void Apply(ref MaterialLot lot, bool side = false)
    {
        lot.NaturalCode = Code;
        lot.NaturalSide = side;
        for (int i = 0; i < Count; i++)
        {
            switch (Mark(i))
            {
                case 1:
                    lot.Structure |= Cold;
                    lot.Activity = Mathf.Clamp01(lot.Activity + .06f);
                    break;
                case 2:
                    lot.Structure |= Charged;
                    lot.Conduction = Mathf.Clamp01(lot.Conduction + .28f);
                    break;
                case 3:
                    lot.Structure |= MaterialStructure.Heat;
                    lot.Activity = Mathf.Clamp01(lot.Activity + .08f);
                    break;
            }
        }
        if (lot.Supports(Cold | MaterialStructure.Heat)) lot.Impurity = Mathf.Clamp01(lot.Impurity + .15f);
    }

    /// <summary>药性由实际部位提供。混料根据投入时的实际主效保留，避免将所有新株登记到丹方中。</summary>
    internal MedicineKind Medicine(bool side)
    {
        if (Ore) return MedicineKind.Restore;
        if (side) return Blade is 1 or 2 ? MedicineKind.Mind : MedicineKind.Restore;
        if (Crown >= 3) return MedicineKind.Blood;
        if (Crown == 2) return MedicineKind.Marrow;
        return Color is 1 or 3 or 4 ? MedicineKind.Mind : MedicineKind.Restore;
    }
}

/// <summary>修炼的有效月数归宿主，花期另由实收养分推进。环境偏向按每次有效修炼累积。</summary>
internal static class PlantEvolution
{
    private const string Months = "cultiway.plant.practice";
    private const string ColdExposure = "cultiway.plant.cold";
    private const string HeatExposure = "cultiway.plant.heat";
    private const string StormExposure = "cultiway.plant.storm";

    /// <summary>一次成功修炼只记一份经历。真实雷击在本次分化前留下记录。</summary>
    internal static void Record(Actor plant, float months)
    {
        if (months <= 0 || plant?.asset != Actors.Plant || plant.current_tile == null) return;
        var form = PlantHarvest.Form(plant);
        if (!form.Valid || form.Count >= 3) return;
        var tile = plant.current_tile;
        plant.data.get(Months, out float sum, 0f);
        plant.data.get("cultiway.charged", out bool charged, false);
        string exposure = null;
        if (charged) exposure = StormExposure;
        else if (tile.isFrozen()) exposure = ColdExposure;
        else if (tile.isOnFire()) exposure = HeatExposure;
        else
        {
            foreach (var neighbour in tile.neighbours)
            {
                if (neighbour.Type.lava) { exposure = HeatExposure; break; }
                if (neighbour.Type.ocean || neighbour.isFrozen()) exposure = ColdExposure;
            }
        }
        if (exposure != null)
        {
            plant.data.get(exposure, out float weight, 0f);
            plant.data.set(exposure, weight + months);
        }
        sum += months;
        plant.data.set(Months, sum);
        if (sum >= 120) Advance(plant, form);
    }

    /// <summary>真正突破可提前完成本轮分化。没有修炼积累的直接授予不会产生部位。</summary>
    internal static void Breakthrough(ProgressionCommittedEvent change)
    {
        if (change.Kind != ProgressionKind.Major || change.Cultisys != Cultisyses.Xian) return;
        var plant = change.Actor.Base;
        if (plant?.asset != Actors.Plant) return;
        plant.data.get(Months, out float months, 0f);
        if (months > 0) Advance(plant, PlantHarvest.Form(plant));
    }

    /// <summary>按实收经历比较。普通生境按先天倾向分化。</summary>
    private static void Advance(Actor plant, NaturalForm form)
    {
        if (!form.Valid || form.Count >= 3) return;
        plant.data.get(ColdExposure, out float cold, 0f);
        plant.data.get(HeatExposure, out float hot, 0f);
        plant.data.get(StormExposure, out float storm, 0f);
        int mark = 1 + (form.Color + form.Blade + form.Pose + form.Count) % 3;
        if (cold + hot + storm > 0) mark = storm >= Mathf.Max(cold, hot) ? 2 : cold >= hot ? 1 : 3;
        plant.data.set(NaturalForm.Key, form.Evolve(mark).Code);
        plant.data.set(Months, 0f);
        plant.data.set(ColdExposure, 0f);
        plant.data.set(HeatExposure, 0f);
        plant.data.set(StormExposure, 0f);
    }
}
