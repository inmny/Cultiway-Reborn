using strings;
using System;
using Cultiway.Const;
using Cultiway.Content.Combat;
using Cultiway.Content.Combat.SkillV4;
using Cultiway.Content.Components;
using Cultiway.Content.Extensions;
using Cultiway.Content.Libraries;
using Cultiway.Core;
using Cultiway.Core.Combat;
using Cultiway.Core.Components;
using Cultiway.Core.Progression;
using Cultiway.Core.SubWorlds;
using Cultiway.Utils.Extension;
using UnityEngine;
using Land = Cultiway.Content.OpportunityWorld.OmenSpace;

namespace Cultiway.Content;

/// <summary>同一人同一时刻只留一条可验证的推演和一份逆命誓。编号全是存档身份，不能跨界借用。</summary>
public sealed class Augury
{
    /// <summary>推演来源、实测点和当时地貌。原点与取样点均为所属世界内的格号。</summary>
    public string Method, Ground;
    public long Space;
    public int Origin, Site, Rank;
    /// <summary>初见征兆、批语及最近的复验。批语一经作出便不随环境变化。</summary>
    public float Evidence, Actual;
    public bool Pending, Favorable, Outcome, Answered, Revised;
    public double Due, Until;
    /// <summary>星辉余护和天机已应验的实际作用量。</summary>
    public float Shelter, Averted;
    public double ShelterUntil;
    /// <summary>每个境界只可点灯一次。燃尽和离场都不返还代价。</summary>
    public int Vows, Saved;
    public float Lamp;
    public double LampUntil;
    internal Augury Copy() => (Augury)MemberwiseClone();
}

/// <summary>推演只读取当场的迹象，确认只认后来实际发生的事。时限、付费、验断和逆命三门共用。</summary>
internal sealed partial class OracleArt(OracleArt.Observe predict, OracleArt.Verify verify, ResultArt.Cue cue) : ArtPractice
{
    /// <summary>给初见的证据定下批语。不可抽签或读取后续事件表。</summary>
    internal delegate void Observe(ActorExtend owner, Land land, Augury sign);
    /// <summary>复看原先那一处。返回真实结果和产生的作用量。</summary>
    internal delegate float Verify(ActorExtend owner, Land land, Augury sign);
    internal static readonly OracleArt Lots = new(Ask, null, PracticeArt.CastLots);
    internal static readonly OracleArt Terrain = new(Survey, Revisit, PracticeArt.FindVein);
    internal static readonly OracleArt Stars = new(Watch, ConfirmLight, PracticeArt.TraceStars);
    internal override ActorTrait Consent => ActorTraits.ReadSigns;

    /// <summary>按个人存档定位，查询不分配、不推进气运序号。</summary>
    private static Augury Read(ActorExtend owner) => owner.TryGetComponent(out CultivationPracticeState state) ? state.Omen : null;

    /// <summary>接入正式进阶、伤害和空间交接。没有逐帧扫人，没有跨档的对象表。</summary>
    internal static void Attach()
    {
        NaturalAttempt.Sources.Add(static (owner, system) => system == Cultisyses.Xian && Read(owner) is { Pending: true } s &&
            IsAttempt(owner, s));
        NaturalAttempt.Prepare += Prepare;
        NaturalAttempt.Settled += Settle;
        ActorExtend.RegisterActionOnFinalDamage(FinalDamageStage.Shield, Shade);
        ActorExtend.RegisterActionOnFinalDamage(FinalDamageStage.Survival, SaveLife);
        SubWorldManager.PersonalCalendarShifted += Leave;
    }

    /// <summary>出界即失去当地照应。清掉时效，不清掉本境已经借过命的事实。</summary>
    private static void Leave(ActorExtend owner, double delta)
    {
        if (Read(owner) is not { } sign) return;
        Cancel(owner, sign);
        sign.Shelter = sign.Lamp = 0;
        sign.Until = sign.LampUntil = sign.ShelterUntil = 0;
        sign.Space = -1;
    }

    private static void Cancel(ActorExtend owner, Augury sign)
    {
        if (sign.Pending && ArtCourse.Read(owner, sign.Method) is { } notes) notes.Missed++;
        sign.Pending = false;
    }

    /// <summary>实练推进询问频率，复验另须等待当地日历。迟到、离场或转修都不算断对。</summary>
    internal bool Work(ActorExtend owner, ArtStudy page, int rank, bool commit)
    {
        if (CultivateMethods.Active(owner)?.Course is not ArtCourse art || art.Tradition != this ||
            !OpportunityWorld.Station(owner.Base, out var land, out int at)) return false;
        double day = WorldCalendar.DayAt(land.Time);
        var sign = Read(owner);
        if (sign is { Pending: true })
        {
            if (sign.Method != art.Key || sign.Space != land.Id || day >= sign.Until)
            {
                // 手动行艺也须能收起旧批。预览只说明可收，确认后单独花掉这一次行动。
                if (commit)
                {
                    Cancel(owner, sign);
                    ResultArt.Show(PracticeArt.ByMethod(sign.Method)?.Lost, owner.Base);
                    page.Next = page.Days + 6;
                }
                return true;
            }
            if (verify == null || day < sign.Due) return false;
            if (!commit) return true;
            if ((land.Center(at) - land.Center(sign.Origin)).sqrMagnitude > 9)
            {
                Cancel(owner, sign);
                return false;
            }
            float effect = verify(owner, land, sign);
            Finish(owner, page, sign, effect);
            return true;
        }
        const float cost = 3;
        if (owner.GetCultisys<Xian>().wakan < cost) return false;
        if (!commit) return true;
        if (!WakanResourceService.TrySpend(owner, cost)) return false;
        sign ??= owner.GetOrAddComponent<CultivationPracticeState>().Omen = new Augury();
        sign.Method = art.Key;
        sign.Space = land.Id;
        sign.Site = sign.Origin = at;
        sign.Ground = null;
        sign.Rank = rank;
        sign.Due = day + 3;
        sign.Until = day + (verify == null ? 180 : 15);
        sign.Pending = true;
        sign.Answered = false;
        sign.Revised = false;
        predict(owner, land, sign);
        sign.Favorable = sign.Evidence >= 0;
        page.Begun++;
        page.Paid += cost;
        page.Next = page.Days + 3;
        if (page.Begun == 1) ActorChronicle.Add(owner.Base, sign.Favorable ? "OracleGood" : "OracleBad", art.Key.Localize());
        ResultArt.Show(cue, owner.Base, start: (land.Id, land.Center(sign.Site), 0));
        return true;
    }

    /// <summary>同一条批语只结算一次。应验、失算与实际产生的帮助分别记账。</summary>
    private static void Finish(ActorExtend owner, ArtStudy page, Augury sign, float effect)
    {
        sign.Pending = false;
        sign.Outcome = sign.Actual >= 0;
        sign.Answered = true;
        bool correct = sign.Favorable == sign.Outcome;
        page.Completed++;
        if (correct) page.Reviewed++;
        if (effect > 0) page.Effective++;
        page.Last = effect;
        page.Benefit += effect;
        page.Next = page.Days + Math.Max(6, 18 - 2 * sign.Rank);
        if (page.Completed == 1 || !correct && page.Completed - page.Reviewed == 1)
            ActorChronicle.Add(owner.Base, correct ? "OracleTrue" : "OracleFalse", sign.Method.Localize());
        var hand = PracticeArt.ByMethod(sign.Method);
        ResultArt.Show(correct ? hand?.Proven : hand?.Lost, owner.Base);
    }

    /// <summary>取心神、体况与本人当下的运势估计下一次试关，不索取命数样本。</summary>
    private static void Ask(ActorExtend owner, Land land, Augury sign)
    {
        var q = Qiyun.Read(owner, out float capacity);
        float health = owner.Base.getHealthRatio();
        int stage = owner.TryGetComponent(out Yuanshen spirit) ? spirit.stage :
            owner.TryGetComponent(out Yuanying soul) ? soul.stage : owner.TryGetComponent(out Jindan core) ? core.stage : 0;
        float readiness = owner.GetStat(S.intelligence) / (6 * (stage + 1f));
        sign.Evidence = readiness * health + q.Value / Math.Max(1, capacity) - .025f * q.Burden - 1;
    }

    private static bool IsAttempt(ActorExtend owner, Augury sign) =>
        CultivateMethods.Active(owner)?.Course is ArtCourse art && art.Key == sign.Method &&
        art.Tradition is OracleArt { WaitForAttempt: true } &&
        OpportunityWorld.Station(owner.Base, out var land, out _) && land.Id == sign.Space &&
        WorldCalendar.DayAt(land.Time) < sign.Until;

    private bool WaitForAttempt => verify == null;

    /// <summary>只有正式进阶已过硬门槛时才参与。凶卦多做准备，仍可能失败。</summary>
    private static void Prepare(NaturalAttempt turn)
    {
        if (turn.System != Cultisyses.Xian || Read(turn.Actor) is not { Pending: true } sign || !IsAttempt(turn.Actor, sign)) return;
        turn.Strength += Assistance(sign.Rank, sign.Favorable);
    }
    internal static float Assistance(int rank, bool favorable) => .08f + .04f * rank + (favorable ? 0 : .08f);

    private static void Settle(NaturalAttempt turn, ProgressionResult result)
    {
        if (turn.System != Cultisyses.Xian || Read(turn.Actor) is not { Pending: true } sign ||
            !IsAttempt(turn.Actor, sign) || ArtCourse.Read(turn.Actor, sign.Method) is not { } page) return;
        if (result.Code is not (ProgressionResultCode.MajorAdvanced or ProgressionResultCode.MinorAdvanced or ProgressionResultCode.Failed)) return;
        sign.Actual = result.Code == ProgressionResultCode.Failed ? -1 : 1;
        Finish(turn.Actor, page, sign, turn.Used ? Assistance(sign.Rank, sign.Favorable) : 0);
    }

    /// <summary>取附近四向已到眼前的水土。入洞天仅取当地余量，绝不取门外地块。</summary>
    private static void Survey(ActorExtend owner, Land land, Augury sign)
    {
        if (land.Id != 0)
        {
            sign.Evidence = Local(land.Id) - 1;
            return;
        }
        var ground = owner.Base.current_tile;
        sign.Evidence = -1;
        float best = float.MinValue;
        foreach (var tile in ground.neighbours)
        {
            if (!tile.main_type.ground || tile.Type.block || tile.isOnFire() || !tile.isSameIsland(ground)) continue;
            float value = Soil(tile.tile_id);
            if (value <= best) continue;
            best = sign.Evidence = value;
            sign.Site = tile.tile_id;
            sign.Ground = tile.main_type.id;
        }
    }

    private static float Local(long space) => ModClass.I.SubWorldManager.TryGet(space, out var room) ? room.Layer?.Available ?? 0 : 0;

    /// <summary>本格净浊和地脉的实测数据，脉眼和供给同用一个评分。</summary>
    private static float Soil(int tile)
    {
        var field = WorldboxGame.I.SpiritVeins.GetLocalInfo(tile);
        return Balance(WorldWakanService.GetClean(tile) - WorldWakanService.DefaultCleanBackground,
            WorldWakanService.GetDirty(tile), field.Convergence, field.Leakage);
    }

    internal static float Balance(float surplus, float taint, float join, float leak) =>
        surplus - taint * 2 + (join - leak) * 2 - 1;

    /// <summary>复勘原点。水土已改绝不另找一处冒充原穴。顺脉有损耗，见浊则按实清理。</summary>
    private static float Revisit(ActorExtend owner, Land land, Augury sign)
    {
        float limit = 2 + sign.Rank * 2;
        if (land.Id != 0)
        {
            sign.Actual = Local(land.Id) - 1;
            if (!sign.Favorable || sign.Actual < 0 || !ModClass.I.SubWorldManager.TryGet(land.Id, out var room)) return 0;
            float need = Math.Min(limit, owner.GetWakanRestoreLimit() - owner.GetCultisys<Xian>().wakan);
            if (need <= 0) return 0;
            float taken = room.WithdrawClean(need);
            return CombatResourceEffects.RestoreWakan(owner.Base, taken * .8f);
        }
        var a = World.world.tiles_list[sign.Origin];
        var b = World.world.tiles_list[sign.Site];
        if (sign.Ground == null || b.main_type.id != sign.Ground || b.Type.block || !a.main_type.ground ||
            a.Type.block || !a.isSameIsland(b) || a.isOnFire() || b.isOnFire())
        { sign.Actual = -1; return 0; }
        sign.Actual = Soil(sign.Site);
        if (sign.Actual < 0 && !sign.Favorable) return SpiritFlow.Cleanse(sign.Site, limit);
        if (sign.Actual < 0 || !sign.Favorable) return 0;
        return SpiritFlow.Transfer(sign.Site, sign.Origin, limit, .8f, out _);
    }

    /// <summary>以过去看到的天幕覆盖推测三日后的月华；复核用届时实见的光。天气突变可以断错。</summary>
    private static float Light(ActorExtend owner, Land land, int tile, double day)
    {
        float cover = land.Id == 0 ? OpportunityWorld.Current.Radiance(owner.Base, World.world.tiles_list[tile], false) : 1;
        float moon = CultivationEnvironmentRule.Illumination(-1, day, 1);
        return moon * cover - .91f;
    }
    private static void Watch(ActorExtend owner, Land land, Augury sign) => sign.Evidence = Light(owner, land, sign.Site, sign.Due);

    /// <summary>晴时结星衣，晦时守险。判错没有余护，不能重叠囤积。</summary>
    private static float ConfirmLight(ActorExtend owner, Land land, Augury sign)
    {
        double day = WorldCalendar.DayAt(land.Time);
        sign.Actual = Light(owner, land, sign.Site, day);
        if ((sign.Actual >= 0) != sign.Favorable) return 0;
        float before = day >= sign.ShelterUntil ? 0 : sign.Shelter;
        float cover = (sign.Favorable ? 4 : 6) + 2 * sign.Rank;
        if (before >= cover) return 0;
        sign.Shelter = cover;
        sign.ShelterUntil = day + 60;
        return cover - before;
    }

    /// <summary>只把已有的星辉让给同界愿接应的同道。批语与逆命誓不可转让。</summary>
    internal override bool Entrust(ActorExtend owner, ArtCourse course, bool commit)=>EntrustAt(owner,course,commit,null);

    /// <summary>星辉交予门人后只按当时的位置显形，不留住门人或原主。</summary>
    internal override bool EntrustAt(ActorExtend owner,ArtCourse course,bool commit,Action<Vector2,Vector2?> place)
    {
        if (Read(owner) is not { Shelter: > 0 } sign || !Here(owner, sign, sign.ShelterUntil)) return false;
        var pupil = Successor(owner, course, p => Read(p) is not { Space: >= 0 } old ||
            old.Space == sign.Space && (old.Shelter <= 0 || old.ShelterUntil <= PracticeShares.Today(p)));
        if (pupil == null) return false;
        if (!commit) return true;
        var target = pupil.GetOrAddComponent<CultivationPracticeState>().Omen ??= new Augury();
        if (target.Space < 0 || target.Method == null)
        {
            target.Space = sign.Space;
            target.Method = course.Key;
            target.Answered = false;
            target.Until = 0;
        }
        target.Shelter = sign.Shelter;
        target.ShelterUntil = sign.ShelterUntil;
        sign.Shelter = 0;
        if(place==null)ResultArt.Show(course.Gesture.Trust,pupil.Base,owner.Base);
        else place(pupil.Base.current_position,null);
        return true;
    }

    /// <summary>沿用本人在本界尚未应验的卦。另一门功课不会替真实试关销卦。</summary>
    internal static Augury Pending(ActorExtend owner,string method) =>
        Read(owner) is { Pending:true,Answered:false } sign && sign.Method==method && Here(owner,sign,sign.Until)
            ? sign : null;

    private static bool Here(ActorExtend owner, Augury sign, double until) =>
        OpportunityWorld.Station(owner.Base, out var land, out _) && land.Id == sign.Space && WorldCalendar.DayAt(land.Time) < until;

    /// <summary>只能由附体本人主动点灯。用本境唯一的机会，先付灵气和气运，过期、离界或未遇险也不退回。</summary>
    internal static bool Pledge(ActorExtend owner, bool commit)
    {
        if (!GeneralSettings.EnableCultibookSystems || owner?.Base == null || owner.Base.isFighting() ||
            !owner.HasCultisys<Xian>() || CultivateMethods.Active(owner)?.Course is not ArtCourse { Tradition: OracleArt } art ||
            Read(owner) is not { Pending: true } sign || sign.Method != art.Key || !Here(owner, sign, sign.Until) ||
            sign.Lamp > 0 && Here(owner, sign, sign.LampUntil)) return false;
        int rank = owner.GetCultisys<Xian>().CurrLevel;
        if (rank < 2 || rank > 4 || (sign.Vows & (1 << rank)) != 0 || owner.GetCultisys<Xian>().wakan < 20) return false;
        var q = Qiyun.Read(owner, out _);
        if (q.Value < 24 || q.Burden > 64) return false;
        if (!commit) return true;
        if (!WakanResourceService.TrySpend(owner, 20)) return false;
        q.Value -= 24;
        q.Burden += 12;
        q.LastPurpose = (int)FortuneUse.Survival;
        q.LastYear = WorldCalendar.Year(World.world.getCurWorldTime());
        q.LastCost = 24;
        owner.GetOrAddComponent<Qiyun>() = q;
        sign.Vows |= 1 << rank;
        sign.Lamp = 30 * (rank - 1);
        sign.LampUntil = PracticeShares.Today(owner) + 90;
        ActorChronicle.Add(owner.Base, "LightLamp", rank: rank);
        ResultArt.Show(PracticeArt.Pledge, owner.Base);
        return true;
    }

    private static bool Eligible(ActorExtend owner, AttackType type, float damage) =>
        damage >= 1 && !DamageResolutionContext.IsReaction && !owner.Base.is_invincible &&
        type is not (AttackType.Divine or AttackType.Age or AttackType.Metamorphosis);

    private static void Shade(ActorExtend owner, BaseSimObject attacker, ElementComposition elements, AttackType type, ref float damage)
    {
        if (Read(owner) is not { Shelter: > 0 } sign || !Eligible(owner, type, damage) || !Here(owner, sign, sign.ShelterUntil)) return;
        float stopped = Math.Min(sign.Shelter, (float)Math.Floor(damage * .5));
        if (stopped < 1) return;
        sign.Shelter -= stopped;
        damage -= stopped;
        sign.Averted += stopped;
        ResultArt.Show(PracticeArt.TraceStars, owner.Base);
    }

    /// <summary>只接最后仍足以致死的一击。伤重到灯火承受不住时不改判，也不能以余护抹掉第二击。</summary>
    private static void SaveLife(ActorExtend owner, BaseSimObject attacker, ElementComposition elements, AttackType type, ref float damage)
    {
        if (Read(owner) is not { Lamp: > 0 } sign || !Eligible(owner, type, damage) || !Here(owner, sign, sign.LampUntil)) return;
        int health = owner.Base.getHealth();
        if (health <= 0 || Mathf.RoundToInt(damage) < health) return;
        float excess = damage - (health - 1);
        if (excess > sign.Lamp) return;
        var q = Qiyun.Read(owner, out _);
        q.Burden = Math.Min(100, q.Burden + 24);
        owner.GetOrAddComponent<Qiyun>() = q;
        damage = health - 1;
        sign.Lamp = 0;
        sign.Saved++;
        sign.Averted += excess;
        ActorChronicle.Add(owner.Base, "SpendLamp", rank: (int)Math.Ceiling(excess));
        ResultArt.Show(PracticeArt.ReturnLife, owner.Base);
    }

    /// <summary>人物志只读起卦依据、实际应验、时限和未尽代价。</summary>
    internal override string Describe(ActorExtend owner, string key)
    {
        var s = Read(owner);
        if (s == null || s.Method != key || s.Space < 0) return "Cultiway.Oracle.Wait".Localize();
        double day = PracticeShares.Today(owner);
        if (s.Until == 0)
            return string.Format("Cultiway.Oracle.Gift".Localize(), day < s.ShelterUntil ? s.Shelter : 0);
        string phase = s.Pending ? (day >= s.Until ? "Late" : "Pending") : s.Answered ? (s.Outcome == s.Favorable ? "True" : "False") : "Late";
        return string.Format("Cultiway.Oracle.Account".Localize(), (key + (s.Favorable ? ".Good" : ".Bad")).Localize(),
            ("Cultiway.Oracle." + phase).Localize(), s.Evidence, s.Answered ? s.Actual.ToString("0.##") : "—", day < s.ShelterUntil ? s.Shelter : 0,
            day < s.LampUntil ? s.Lamp : 0, s.Saved, Qiyun.Read(owner, out _).Burden);
    }
}
