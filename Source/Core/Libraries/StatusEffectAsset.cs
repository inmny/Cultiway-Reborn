using System;
using Cultiway.Core.Components;
using Cultiway.Core.Skills;
using Cultiway.Utils.Extension;
using Friflo.Engine.ECS;
using NeoModLoader.General;
using UnityEngine;

namespace Cultiway.Core.Libraries;

public delegate void StatusTickAction(Entity statusEntity, float deltaTime);

public class StatusTickSettings
{
    public bool enabled;
    public float interval;
    public StatusTickAction Action;

    public static StatusTickSettings Disabled => new()
    {
        enabled = false,
        interval = 1f,
        Action = null
    };
}

/// <summary>持续状态的空间标记，直接跟随真实状态持有者。</summary>
public enum StatusSpatialForm
{
    /// <summary>低亮护持标记，不声称具有拦截能力。</summary>
    Guard,
    /// <summary>环绕的实际储备提示。</summary>
    Reserve,
    /// <summary>禁锢状态的围束。</summary>
    Bind,
    /// <summary>冻结状态的冰棱。</summary>
    Freeze,
    /// <summary>实际染毒后贴身消退的黏斑。</summary>
    Poison,
    /// <summary>贴身持续燃烧的火舌。</summary>
    Burn,
    Slow,
    Haste,
    Daze,
    Silence,
    Fracture,
    Weaken,
    Recovery,
    Curse,
    Warning,
    Rally,
    Battle,
    /// <summary>画面由专用演出负责，或本状态无需在地图上标记。</summary>
    None,
    /// <summary>迷乱时随人物移动的小记号。</summary>
    Confusion,
    /// <summary>涅槃过程的火羽与重生。</summary>
    Nirvana,
    /// <summary>从持有者本人及装备取样的护身投影。</summary>
    BodyProjection,
    /// <summary>灵台上的本人元婴。</summary>
    SoulProjection,
    /// <summary>已凝成的剑胎。</summary>
    BladeProjection,
    /// <summary>按实际元素相位运转的法球。</summary>
    PhaseProjection,
}

/// <summary>状态的空间形式、颜色和相对体型。</summary>
public sealed class StatusSpatialSettings
{
    /// <summary>显示颜色；透明度保持较低，避免持续遮住身体。</summary>
    public Color Color;
    /// <summary>相对身体高度的显示半径。</summary>
    public float RadiusRatio = .6f;
    /// <summary>该状态使用的画法。</summary>
    public StatusSpatialForm Form;
    /// <summary>是否在有效期间持续跟身显示。</summary>
    public bool ShowWhileActive = true;
    /// <summary>实际生效后可独立播完的画面秒数。</summary>
    public float ResultDuration;
}

public class StatusEffectAsset : Asset
{
    public const string DefaultIconPath = "cultiway/icons/iconWakan";

    public BaseStats stats = new();
    public string IconPath;
    public StatusTickSettings TickSettings { get; private set; } = StatusTickSettings.Disabled;
    public StatusSpatialSettings SpatialSettings { get; private set; }
    internal bool HasSpatialVisual => SpatialSettings != null && SpatialSettings.Form != StatusSpatialForm.None;
    /// <summary>没有到期时限的状态由它自己的结算条件解除。</summary>
    internal float DefaultDuration => _prefab.TryGetComponent(out AliveTimeLimit limit) ? limit.value : float.PositiveInfinity;
    /// <summary>能否由构造术的普通起势或接触直接施加。</summary>
    internal bool AllowsConstructionApplication { get; private set; } = true;
    /// <summary>该已登记状态是否提供同类强度与可覆盖属性，供构造资料边界核对。</summary>
    internal bool SupportsStatOverwrite => !_prefab.IsNull && _prefab.HasComponent<StatusPotency>() && _prefab.HasComponent<StatusOverwriteStats>();

    /// <summary>周期值声明只用于已有周期动作及运行组件的共享状态。</summary>
    internal bool SupportsTickValue => TickSettings.enabled && TickSettings.Action != null && !_prefab.IsNull && _prefab.HasComponent<StatusTickState>();

    private Entity _prefab;
    private EntityStore _world;
    public StatusEffectAsset()
    {
        
    }

    private string f_desc_key;
    private string f_name_key;
    private string name_key => f_name_key ??= $"Cultiway.{id}";
    private string desc_key => f_desc_key ??= $"Cultiway.{id}.Description";
    private string given_name;
    private string given_desc;
    private Func<string> readName;
    private Func<string> readDescription;

    public override string ToString()
    {
        return id;
    }

    public string GetName()
    {
        var value = readName?.Invoke() ?? given_name;
        return string.IsNullOrEmpty(value) ? LM.Get(name_key) : value;
    }

    public string GetDescription()
    {
        var value = readDescription?.Invoke() ?? given_desc;
        return string.IsNullOrEmpty(value) ? LM.Get(desc_key) : value;
    }

    public Sprite GetSpriteIcon()
    {
        Sprite sprite = null;
        if (!string.IsNullOrEmpty(IconPath))
        {
            sprite = SpriteTextureLoader.getSprite(IconPath);
        }

        sprite ??= SpriteTextureLoader.getSprite($"cultiway/icons/status_effects/{id}") 
                    ?? SpriteTextureLoader.getSprite(DefaultIconPath);
        return sprite;
    }

    public Entity NewEntity()
    {
        Entity entity = _world.CloneEntity(_prefab);
        foreach (Entity child in _prefab.ChildEntities) entity.AddChild(_world.CloneEntity(child));

        var list = new EntityList(_world);
        list.AddTree(entity);
        foreach (var e in list) 
        {
            e.RemoveTag<TagPrefab>();
        }

        if (entity.HasComponent<AnimData>())
            entity.GetComponent<AnimData>().frame_timer = 0f;

        return entity;
    }

    internal void DeletePrefab()
    {
        if (_prefab.IsNull) return;

        var entities = new EntityList(_world);
        entities.AddTree(_prefab);
        for (var i = entities.Count - 1; i >= 0; i--)
        {
            var entity = entities[i];
            if (!entity.IsNull) entity.DeleteEntity();
        }
        _prefab = default;
    }

    public static Builder StartBuild(string id)
    {
        return new Builder(id);
    }

    private static StatusTickSettings NormalizeTickSettings(StatusTickSettings settings)
    {
        settings.interval = Mathf.Max(0.05f, settings.interval);
        settings.enabled = settings.enabled && settings.Action != null;
        return settings;
    }

    public class Builder
    {
        private StatusEffectAsset _under_build;
        private bool _negative;
        private int dispelPriority;
        public Builder(string id)
        {
            _under_build = new StatusEffectAsset()
            {
                id = id
            };
            _under_build._world = ModClass.I.W;
            _under_build._prefab = _under_build._world.CreateEntity(new StatusComponent()
            {
                id = id
            }, new AliveTimer(), Tags.Get<TagPrefab>());
        }
        public Builder SetStats(BaseStats stats)
        {
            _under_build.stats = stats;
            return this;
        }
        /// <summary>将状态标记为可被抗性、净化和驱散规则识别的负面状态。</summary>
        public Builder SetNegative(bool negative = true)
        {
            _negative = negative;
            return this;
        }
        /// <summary>登记正面增益的驱散资格和优先级。</summary>
        public Builder SetDispellable(int priority = 10)
        {
            dispelPriority = priority;
            return this;
        }
        /// <summary>设定默认时限。正无穷表示由状态的实际消耗或来源解除。</summary>
        public Builder SetDuration(float duration)
        {
            if (float.IsPositiveInfinity(duration)) _under_build._prefab.RemoveComponent<AliveTimeLimit>();
            else _under_build._prefab.AddComponent(new AliveTimeLimit { value = duration });
            return this;
        }
        /// <summary>由原能力负责施加及初始化，普通构造术仍可查询该状态。</summary>
        internal Builder RestrictConstructionApplication()
        {
            _under_build.AllowsConstructionApplication = false;
            return this;
        }
        /// <summary>引用共享定义的当前语言，不在世界初始化和战斗注册时组织说明。</summary>
        internal Builder SetLabels(Func<string> name, Func<string> description)
        {
            _under_build.readName = name;
            _under_build.readDescription = description;
            return this;
        }

        public Builder SetName(string name)
        {
            _under_build.readName = null;
            _under_build.given_name = name;
            return this;
        }
        public Builder SetDescription(string desc)
        {
            _under_build.readDescription = null;
            _under_build.given_desc = desc;
            return this;
        }
        public Builder SetIconPath(string iconPath)
        {
            _under_build.IconPath = iconPath;
            return this;
        }
        public Builder SetTick(StatusTickSettings settings)
        {
            _under_build.TickSettings = NormalizeTickSettings(settings);
            return this;
        }
        public Builder EnableTick(float interval, StatusTickAction action)
        {
            return SetTick(new StatusTickSettings
            {
                enabled = true,
                interval = interval,
                Action = action
            });
        }
        /// <summary>给当前状态建立跟随持有者的空间标记。</summary>
        /// <param name="settings">实际颜色、范围与形式。</param>
        public Builder SetSpatialVisual(StatusSpatialSettings settings)
        {
            _under_build.SpatialSettings = settings;
            return this;
        }

        public Builder SetSpatialVisual(StatusSpatialForm form, Color color = default, float radius = .46f) =>
            SetSpatialVisual(new StatusSpatialSettings { Form = form, Color = color, RadiusRatio = radius });
        /// <summary>向状态预制体加入由具体内容系统解释的运行时组件。</summary>
        public Builder AddComponent<T>(T component) where T : struct, IComponent
        {
            _under_build._prefab.AddComponent(component);
            return this;
        }
        public StatusEffectAsset Build()
        {
            return Build(false);
        }

        public StatusEffectAsset BuildDynamic()
        {
            return Build(true);
        }

        private StatusEffectAsset Build(bool dynamic)
        {
            if (dynamic)
            {
                ModClass.L.StatusEffectLibrary.AddDynamic(_under_build);
            }
            else
            {
                ModClass.L.StatusEffectLibrary.add(_under_build);
            }
            var removal = _under_build.GetExtend<StatusAssetExtend>();
            removal.negative = _negative;
            removal.DispelPriority = _negative ? 0 : dispelPriority;

            if (_under_build.TickSettings.enabled)
            {
                _under_build._prefab.AddComponent(new StatusTickState());
            }
            if (_under_build.HasSpatialVisual)
            {
                _under_build._prefab.AddComponent(new StatusAnimationState
                {
                    ScaleMultiplier = 1f
                });
            }
            return _under_build;
        }
    }
}
