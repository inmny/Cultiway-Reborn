using ai.behaviours;
using Cultiway.Const;
using Cultiway.Content.Components;
using Cultiway.Content.Const;
using Cultiway.Content.KnightCombat;
using Cultiway.Content.Systems.Render;
using Cultiway.Utils.Extension;
using NeoModLoader.api.attributes;
using UnityEngine;

namespace Cultiway.Content.Behaviours;

/// <summary>
/// 结算一个月的训练假人操练：增加斗气，并按当前真实武器解锁匹配流派。
/// </summary>
public class BehKnightTrain : BehCityActor
{
    [Hotfixable]
    public override BehResult execute(Actor pObject)
    {
        var ae = pObject.GetExtend();
        if (!ae.HasCultisys<Knight>()) return BehResult.Continue;
        ref var knight = ref ae.GetCultisys<Knight>();
        var maxVigor = pObject.stats[BaseStatses.MaxVigor.id];
        if (maxVigor <= 0f)
        {
            ModClass.LogInfo(
                $"[BehKnightTrain] actor={pObject.getName()}[{pObject.data.id}] stop=max_vigor_non_positive maxVigor={maxVigor:0.##}");
            return BehResult.Stop;
        }

        float months = Ways.Rate(ae, Cultisyses.Knight);
        var monthly_gain = months * maxVigor * KnightSetting.PracticeVigorGainRatioPerMonth * knight.breath.Training(knight.level);
        if (knight.level < Cultisyses.Knight.MaxUnlockedLevel) knight.practice.Record(knight.level, months);
        float before = knight.vigor;
        Commitment.Settle(ae);
        knight.oath.Train(ae, knight);
        knight.vigor += Core.ActorAI.ActivityProgress.Gain(before, maxVigor, monthly_gain / 30f, 30);
        Autonomy.PersonalPlans.Main.Advanced(pObject, Autonomy.GrowthPath.Knight);
        if (knight.vigor > before)
        {
            Testing.SimulationLab.Active?.Progress(pObject, "knight.gain", knight.vigor - before);
            CultivationPulseRenderSystem.ShowPractice(pObject, Cultisyses.Knight);
        }

        bool training = knight.vigor < maxVigor - 0.1f;
        var skillSystemsEnabled = GeneralSettings.EnableSkillSystems;
        var weaponResolved = KnightTechniqueAccessService.TryResolveWeapon(
            ae, out Item weapon, out EquipmentAsset weaponAsset);

        if (skillSystemsEnabled && weaponResolved)
        {
            foreach (var style in KnightStyles.TrainingStyles)
            {
                if (!style.MatchesEquipment(ae, weapon, weaponAsset)) continue;
                if (knight.level >= 1 && knight.breath.Exercises == 0 && knight.breath.Tempo == 0 && knight.breath.Guard == 0)
                    foreach (var form in KnightTechniqueCatalog.GetByStyle(style))
                        if (form.MinimumKnightLevel <= knight.level) knight.breath.Exercise(form);
                KnightStyleMasteryService.Master(ae, style);
                KnightTechniqueSkills.LearnStyle(ae, style);
            }
        }

        if (skillSystemsEnabled && weaponResolved) Vigor.Practice(ae);
        Ways.Practised(ae, Cultisyses.Knight, months);
        Society.Order.Lesson(ae);
        Ways.Visit(ae);
        return training && !Ways.Rotate(ae) ? BehResult.RestartTask : BehResult.Continue;
    }
}
