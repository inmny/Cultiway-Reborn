// 在独立环境导出演武帧。留空时检查全部，填入配方编号可以只重录选中的条目。
using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using Cultiway.Core;
using Cultiway.Core.Skills.Spells;
using Cultiway.Content.Visuals.PixelFx;
using UnityEngine;

if (!Application.persistentDataPath.Contains("cultiway-dev")) throw new Exception("只允许在独立世界运行");
Game.Resume();
Config.paused = true;
await Game.WaitUntil(() => !SmoothLoader.isLoading() && World.world?.units != null, 1800);
await Game.NextFrame();
Config.paused = true;
const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
Type Find(string name) => typeof(ActorExtend).Assembly.GetType("Cultiway.Content.Combat.SkillV4." + name, true);
object Read(object o, string key) => o.GetType().GetField(key, flags)?.GetValue(o) ??
    o.GetType().GetProperty(key, flags)?.GetValue(o);
var catalog = (IEnumerable)Find("SpellV4Catalog").GetProperty("Recipes", flags).GetValue(null);
var rehearsal = Find("SpellRehearsal");
var create = rehearsal.GetMethod("TryCreate", flags);
var advance = rehearsal.GetMethod("Advance", flags);
var classify = Find("SpellPort").GetMethod("InScene", flags);
