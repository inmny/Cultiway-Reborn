using System.Collections.Generic;
using Cultiway.Core.ActorAI;
using Cultiway.Core.SubWorlds.Model;
using Cultiway.Core.SubWorlds.Objects;

namespace Cultiway.Core.SubWorlds;

/// <summary>当前世界内全部小世界的稳定记录。</summary>
internal sealed class SubWorldSaveData
{
    /// <summary>分配器不复用已删除小世界的编号。</summary>
    public long NextId;
    /// <summary>各实例拥有独立版本，失效模板只影响对应实例。</summary>
    public List<SubWorldInstanceSaveData> Instances = new();
}

/// <summary>一个小世界的真实地图、局部时间与本地对象。</summary>
internal sealed class SubWorldInstanceSaveData
{
    /// <summary>旧档缺省，无层间通道。</summary>
    public SubWorldLayer Layer;
    public SubWorldBattle Battle;
    /// <summary>实例记录版本。</summary>
    public int Version = 1;
    /// <summary>稳定实例编号。</summary>
    public long Id;
    /// <summary>模板编号，读取时沿用当前表现与规则。</summary>
    public string Template;
    /// <summary>玩法用途和驻点所属宗门。</summary>
    public SubWorldPurpose Purpose;
    public long SectId;
    /// <summary>由世界生成或宗门开辟的正式实例。</summary>
    public bool Automatic;
    /// <summary>宗门驻地正在进行的建设与当前设施。</summary>
    public SubWorldSettlement Settlement;
    /// <summary>局部驻点共用洞天的工地资料，宗门本部独立。</summary>
    public SubWorldSettlement Outpost;
    /// <summary>当地草木和动物的生境阶段。</summary>
    public int HabitatStage;
    /// <summary>本地建筑的岗位标记和有限资源。</summary>
    public List<int> DutyPosts = new();
    public Dictionary<int, SubWorldResourceState> Resources = new();
    /// <summary>创建种子。</summary>
    public int Seed;
    /// <summary>主世界入口横坐标。</summary>
    public int AnchorX;
    /// <summary>主世界入口纵坐标。</summary>
    public int AnchorY;
    /// <summary>主世界中绑定的入口建筑编号。</summary>
    public long Entrance;
    public Runtime.MovingPort Port;
    /// <summary>实际修改后的地块。</summary>
    public SubWorldMapData Map;
    /// <summary>命名出生点。</summary>
    public Dictionary<string, int> SpawnPoints;
    /// <summary>已运行局部秒数。</summary>
    public double LocalTime;
    /// <summary>已完成逻辑步数。</summary>
    public long Tick;
    /// <summary>未结算的不足一步时间。</summary>
    public double Accumulator;
    /// <summary>当前速度；零表示局部暂停。</summary>
    public float Speed;
    /// <summary>暂停前速度。</summary>
    public float RunningSpeed;
    /// <summary>本地建筑编号分配器。</summary>
    public int NextObjectId;
    /// <summary>最后分配的本地人物编号。</summary>
    public long LastActorId;
    /// <summary>本地人物及其移动目标。</summary>
    public List<SubWorldActorSaveData> Actors = new();
    /// <summary>本地建筑及其稳定编号。</summary>
    public List<SubWorldBuildingSaveData> Buildings = new();
}

/// <summary>宗门洞天内已经落成和正在建造的设施。</summary>
internal sealed class SubWorldSettlement
{
    /// <summary>主世界开辟者的稳定编号和宗门名称。</summary>
    public long Founder;
    /// <summary>宗门编号零也可以是合法的第一家宗门。</summary>
    public bool Claimed;
    public string Name;
    /// <summary>门、正殿、库房、藏书阁及住房的本地建筑编号。</summary>
    public int Gate = 1;
    public int Hall;
    public int Storehouse;
    public int Library;
    public List<int> Homes = new();
    /// <summary>已经亲自走到住处的本地弟子。</summary>
    public HashSet<long> MovedIn = new();
    /// <summary>同一时间只有一个工地。每次到岗施工贡献一份进度。</summary>
    public int Worksite;
    public int WorkDone;
    /// <summary>宗门迁驻完成后，原驻点只保留门。</summary>
    public bool Relocated;
    /// <summary>本地灵泉剩余灵气。</summary>
    public float SpringWakan = 120;
    /// <summary>迁入家户的人数、上次结算月与住户记录。原版访客另有登记。</summary>
    public int Households;
    public long ResidentMonth = -1;
    /// <summary>上次累计住户月份时的当地秒数。调整日长只影响之后的时间。</summary>
    public double ResidentClock = -1;
    /// <summary>包含当月小数部分的当地月龄。</summary>
    public double ResidentMonths;
    public string Register;
    /// <summary>复制存档时冻结住房列表和当前数据。</summary>
    internal SubWorldSettlement Copy()
    {
        var copy = (SubWorldSettlement)MemberwiseClone();
        copy.Homes = new List<int>(Homes);
        copy.MovedIn = new HashSet<long>(MovedIn);
        return copy;
    }
}

/// <summary>本地人物当前状态，不保存寻路后台句柄。</summary>
internal sealed class SubWorldActorSaveData
{
    /// <summary>旧档按原人物朝向恢复。</summary>
    public bool? FacingRight;
    /// <summary>只保存当前阶段与已运行的时长，重建时再解析帧。</summary>
    public ActorAI.AerialAction Animation;
    /// <summary>本地人物编号。</summary>
    public long Id;
    /// <summary>若为访客，保存原人物编号和返回点。</summary>
    public long Source;
    public int ReturnX;
    public int ReturnY;
    /// <summary>设施任务当前步骤。</summary>
    public ActorTaskSave Task;
    /// <summary>轮值人员的下一次可接任务时间。</summary>
    public double? DutyAt;
    /// <summary>生态角色的出生点及当前活动进度。</summary>
    public SubWorldAnimalActivity Activity;
    /// <summary>撤离失败时保留原因，等玩家取消或重试。</summary>
    public string WithdrawalFailure;
    /// <summary>人物资产编号。</summary>
    public string Asset;
    /// <summary>当前位置横坐标。</summary>
    public float X;
    /// <summary>当前位置纵坐标。</summary>
    public float Y;
    /// <summary>显示高度。</summary>
    public float Z;
    /// <summary>每秒移动格数。</summary>
    public float Speed;
    /// <summary>当前已到达地块。</summary>
    public int Tile;
    /// <summary>最终移动目标。</summary>
    public int Target;
    /// <summary>已经开始行走的下一格。</summary>
    public int NextTile;
    /// <summary>显示变体。</summary>
    public int Variant;
    /// <summary>显示阶段。</summary>
    public SubWorldVisualState Visual;
    /// <summary>是否为玩家可直接控制的测试人物。</summary>
    public bool Controllable;
}

/// <summary>一处遗迹材料的固定种类和是否已被拿走。</summary>
internal sealed class SubWorldResourceState
{
    /// <summary>生成时的区域编号。零为普通遗迹。</summary>
    public int Region;
    /// <summary>临时产物的交付配方、原批号和本界开放时间。普通资源没有期限。</summary>
    [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore)]
    public string Recipe, SourceBatch, SeedPart;
    /// <summary>移栽和投放都由本界时钟统一判断成熟与过期。</summary>
    internal bool Seasonal => Recipe != null || SeedPart != null;
    [Newtonsoft.Json.JsonProperty(DefaultValueHandling = Newtonsoft.Json.DefaultValueHandling.Ignore)]
    public double ReadyAt, ExpiresAt;

    /// <summary>采集、发起任务和地图提示都只认当地已成熟且未凋谢的实物。</summary>
    internal bool AvailableAt(double time) => !Depleted && (!Seasonal || time >= ReadyAt && time < ExpiresAt);
    /// <summary>真实构造、收获代次和本轮再生的已付份额。</summary>
    public int Form, Harvests;
    /// <summary>建筑为天然遗物本体时，保存取下的实体部件所属核心。</summary>
    public int RelicNode;
    public float Progress;
    /// <summary>保存同一资源的采收、构造与恢复进度。</summary>
    internal SubWorldResourceState Copy() => (SubWorldResourceState)MemberwiseClone();
    public string Material;
    public bool Depleted;
    /// <summary>布置时从门口到使用格的步数。旧记录同为零时沿用编号顺序。</summary>
    public int EntrySteps;
}

/// <summary>一只本地动物的栖息地和下次活动时间。</summary>
internal sealed class SubWorldAnimalActivity
{
    /// <summary>本地年龄、营养、亲缘与繁育间隔独立于启灵，随存档延续。</summary>
    public int AgeMonths = 24, RestMonths;
    public long Mother, Father;
    public float Nutrition = .75f;
    public float Exposure;
    /// <summary>父母与同胞从本地稳定身份判断。</summary>
    public long Origin, BirthId, MotherWorld, FatherWorld;

    internal void RememberOrigin(long world, long local)
    {
        if (Origin != 0) return;
        Origin = world;
        BirthId = local;
        if (MotherWorld == 0) MotherWorld = world;
        if (FatherWorld == 0) FatherWorld = world;
    }

    internal bool Related(SubWorldAnimalActivity other) =>
        IsParent(other.Origin, other.BirthId) || other.IsParent(Origin, BirthId) ||
        IsParent(other.MotherWorld, other.Mother) || IsParent(other.FatherWorld, other.Father);

    private bool IsParent(long space, long id) => id != 0 &&
        (MotherWorld == space && Mother == id || FatherWorld == space && Father == id);

    internal SubWorldAnimalActivity Copy() => (SubWorldAnimalActivity)MemberwiseClone();
    public int Home;
    public int Sequence;
    public double NextAt;
}

/// <summary>本地建筑的稳定身份与显示阶段。</summary>
internal sealed class SubWorldBuildingSaveData
{
    /// <summary>本地建筑受损值。</summary>
    public int Damage;
    /// <summary>本地稳定编号。</summary>
    public int Id;
    /// <summary>建筑资产编号。</summary>
    public string Asset;
    /// <summary>当前位置横坐标。</summary>
    public float X;
    /// <summary>当前位置纵坐标。</summary>
    public float Y;
    /// <summary>显示高度。</summary>
    public float Z;
    /// <summary>显示变体。</summary>
    public int Variant;
    /// <summary>显示阶段。</summary>
    public SubWorldVisualState Visual;
    /// <summary>原版朝向和可选染色。</summary>
    public bool Flip;
    public string Color;
    /// <summary>实例建成时间，负值为场景已存在建筑。</summary>
    public double AppearanceTime = -1;
}
