using System;
using System.Collections.Generic;
using Cultiway.Content.VillageDuties;
using Newtonsoft.Json;
using UnityEngine;

namespace Cultiway.Content.VillageMilitary;

/// <summary>村庄永久编制记录，顶层成员和统领仍由原版 Army 保存。</summary>
[Serializable]
public sealed class VillageMilitaryData
{
    /// <summary>随本城保存的地界、户籍、驻地和守备关系。</summary>
    public Administration.DistrictMap Districts = new();
    /// <summary>运行中的辖区索引和警情。</summary>
    [JsonIgnore] internal readonly Administration.DistrictRuntime Local = new();
    /// <summary>已完成安全交接的地方驻军名单。</summary>
    [JsonIgnore] internal bool DistrictArmy => Policy.Administration.Enabled && Districts.Guards.Count > 0;
    /// <summary>只有实际存在的小队才占兵额。</summary>
    [JsonIgnore] internal long Capacity => DistrictArmy ? (long)Squads.Count * Policy.SquadSize : Policy.Capacity;
    /// <summary>本村月份和已应用的国家编制快照，保留旧槽位直到安全重编。</summary>
    public VillageDutyPolicy Policy = new();
    /// <summary>交战或运输结束后提交的编制草稿。</summary>
    public VillageDutyPolicy PendingPolicy;
    /// <summary>本村已同步的国家设置来源，换国家或修改设置后才重新排队。</summary>
    [JsonIgnore] internal KingdomMilitaryPolicy PolicySource;
    /// <summary>展示时采用最新国家称呼，人数与实际槽位仍以已应用快照为准。</summary>
    [JsonIgnore] public KingdomMilitaryPolicy OrganizationNames => PendingPolicy ?? Policy;
    /// <summary>稳定的下级编号分配器。</summary>
    public int NextId = 1;
    /// <summary>现有营记录。</summary>
    public List<VillageBattalion> Battalions = new();
    /// <summary>现有小队记录。</summary>
    public List<VillageSquad> Squads = new();
    /// <summary>平时没有军籍的补缺候选人物编号。</summary>
    public HashSet<long> Reserves = new();
    /// <summary>在册士兵的主兵种和首次缺装时间。</summary>
    public Dictionary<long, SoldierPost> Posts = new();
    /// <summary>下一次轮查装备和职业资格的名册位置。</summary>
    [JsonIgnore] internal int SupplyCursor;
    /// <summary>上次安全编队时的文化。</summary>
    [JsonIgnore] internal string LastStyle;
    /// <summary>上次安全编队时的小队数。</summary>
    [JsonIgnore] internal int LastSquadCount;
    /// <summary>等待下一次安全编队。</summary>
    [JsonIgnore] internal bool DutyPending = true;
    /// <summary>可在村内领取物资的缺装成员，按申请先后排列。</summary>
    [JsonIgnore] internal readonly List<long> Waiting = new();
    /// <summary>普通工人自动或手动分配的职业归属，休息月保留。</summary>
    public Dictionary<long, string> Occupations = new();
    /// <summary>上次检查岗位时，普通工人是否足以覆盖本村用工。</summary>
    [JsonIgnore] internal bool OrdinaryWorkStaffed;
    /// <summary>重编需要在当前交战或运输结束后继续处理。</summary>
    [JsonIgnore] public bool Reorganize;
    /// <summary>真实成员发生变化后补任空缺职位。</summary>
    [JsonIgnore] public bool AppointmentsDirty = true;
    /// <summary>下一轮人员与勤务检查。</summary>
    [JsonIgnore] public double NextUpdate;
    /// <summary>仅在起火期间保留本村的救火名单。</summary>
    [JsonIgnore] internal VillageFireResponse FireResponse;
    /// <summary>进城后临时分出的清塔人员，换城或撤军后释放。</summary>
    [JsonIgnore] internal VillageMilitaryActivities.TowerParty TowerParty;
    /// <summary>本村各小队共用的勤务地点。</summary>
    [JsonIgnore] internal readonly DutySites DutySites = new();
    /// <summary>轮流检查补缺候选，避免不符合征兵条件的人堵住名单。</summary>
    [JsonIgnore] public int RecruitCursor;
    /// <summary>本轮允许进入原版征兵入口的人物。</summary>
    [JsonIgnore] public long RecruitCandidate;
    /// <summary>本世界已完成原版岗位计算，避免读档初始零额度导致误退役。</summary>
    [JsonIgnore] public bool ArmyQuotaReady;
    /// <summary>运行期每名成员对应的小队，避免逐队扫描。</summary>
    [JsonIgnore] public readonly Dictionary<long, VillageSquad> Memberships = new();
    /// <summary>成员或任命变化后才重算上级矩形。</summary>
    [JsonIgnore] public bool FormationDirty = true;
    /// <summary>整军方格点的当前统领。</summary>
    [JsonIgnore] public long FormationLeader;
    /// <summary>预先计算的每人整军点位，不在心跳中重复遍历全部营队。</summary>
    [JsonIgnore] public readonly Dictionary<long, Vector2Int> FormationOffsets = new();
    /// <summary>按真实体型紧凑排布的整军点，独立于编制示意图。</summary>
    [JsonIgnore] internal readonly Dictionary<long, Vector2Int> BattleOffsets = new();
    /// <summary>当前整军图的参照人物。</summary>
    [JsonIgnore] internal long BattleLeader;
    /// <summary>整军到达目标后保留最后朝向，避免原地翻转队形。</summary>
    [JsonIgnore] public Vector2 ArmyHeading = Vector2.up;
    /// <summary>明确军令或原版出征目标发生变化时递增。</summary>
    [JsonIgnore] public long OrderRevision;
    /// <summary>上一轮军令目标，用于识别仍在出征但目标已经改变的情况。</summary>
    [JsonIgnore] public int MilitaryTarget = -1;
    /// <summary>全军正在进行的进攻集结。</summary>
    [JsonIgnore] internal long AttackAssemblyId;
    /// <summary>已经集结并允许出发的军令版本。</summary>
    [JsonIgnore] internal long AssembledOrderRevision = -1;
}

/// <summary>唯一 Army 下的一层营。</summary>
[Serializable]
public sealed class VillageBattalion
{
    /// <summary>稳定编号。</summary>
    public int Id;
    /// <summary>玩家自定义实例名称，空值使用层级名称和编号。</summary>
    public string Name = "";
    /// <summary>正式营长，选自下辖队长。</summary>
    public long Commander;
}

/// <summary>保存稳定人员槽位的小队，不另造原版 Army。</summary>
[Serializable]
public sealed class VillageSquad
{
    /// <summary>本城地方警情目标，独立于国家进军命令。</summary>
    [JsonIgnore] internal WorldTile Response;
    /// <summary>小队的常设战场职责。</summary>
    public SquadDuty Duty;
    /// <summary>与存档分离的本次布阵和士气。</summary>
    [JsonIgnore] internal readonly SquadBattle Battle = new();
    /// <summary>稳定编号。</summary>
    public int Id;
    /// <summary>所属营编号。</summary>
    public int BattalionId;
    /// <summary>玩家自定义实例名称。</summary>
    public string Name = "";
    /// <summary>队长编号。</summary>
    public long Commander;
    /// <summary>人物在队伍中的稳定槽位，死亡后由补员填空。</summary>
    public Dictionary<long, int> Members = new();
    /// <summary>当前协调行动编号，不进入存档。</summary>
    [JsonIgnore] public long ActivityId;
    /// <summary>到岗后的换班时间，赶路期间为零。</summary>
    [JsonIgnore] public double NextRoutine;
    /// <summary>操练、巡逻、驻守的轮换序号。</summary>
    [JsonIgnore] public int Routine = -1;
    /// <summary>当前任务的实际带队者，可能是日常代理。</summary>
    [JsonIgnore] public long DutyLeader;
    /// <summary>当前行动是否为明确军令。</summary>
    [JsonIgnore] public bool Ordered;
    /// <summary>日常目标格或军事目标格。</summary>
    [JsonIgnore] public int TargetTile = -1;
    /// <summary>小队移动停止后仍保持最后行进方向。</summary>
    [JsonIgnore] public Vector2 Heading = Vector2.up;
    /// <summary>本次行动领取的军令版本。</summary>
    [JsonIgnore] public long OrderRevision;
}
