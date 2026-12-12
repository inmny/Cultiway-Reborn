using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Cultiway.Abstract;
using Cultiway.Core.BuildingComponents;
using Friflo.Engine.ECS.Systems;
using Cultiway.Utils.Extension;
using Cultiway.Core.Libraries;

namespace Cultiway.Core.Pathfinding
{
    public class PortalManager : BaseSystem, IWorldStateClearable
    {
        public static PortalManager Instance { get; } = new();
        private List<PortalRequest> _requests = new();

        void IWorldStateClearable.ClearWorldState()
        {
            foreach (var request in _requests)
            {
                request?.Cancel();
            }

            _requests.Clear();
        }

        protected override void OnUpdateGroup()
        {
            base.OnUpdateGroup();
            for (int i = 0; i < Instance._requests.Count; i++)
            {
                var r = _requests[i];
                if (r.IsCompleted())
                {
                    Instance._requests.RemoveAt(i);
                    i--;
                    continue;
                }
                ValidateRequest(r);
                if (r.IsCompleted())
                {
                    Instance._requests.RemoveAt(i);
                    i--;
                }
            }
        }
        internal static void RemoveDeadUnits()
        {
            foreach (var request in Instance._requests)
            {
                request.RemoveDeadUnits();
            }
        }
        internal static List<PortalRequest> SnapshotRequests()
        {
            return Instance._requests.ToList();
        }
        public static PortalRequest GetRequest(Actor actor)
        {
            foreach (var r in Instance._requests)
            {
                if (r.IsCompleted())
                {
                    continue;
                }
                if (r.Portals.Any(p => p.ToLoad.Contains(actor) || p.ToUnload.Contains(actor)))
                {
                    return r;
                }
            }
            return null;
        }

        /// <summary>将世界存档中恢复的运输任务交回正常调度。</summary>
        /// <param name="request">已恢复站点、乘客和载具引用的任务。</param>
        internal static void RestoreRequest(PortalRequest request)
        {
            Instance._requests.Add(request);
        }
        public static void CancelDriverRequest(Actor actor)
        {
            foreach (var r in Instance._requests)
            {
                if (r.Driver == actor)
                {
                    r.Driver = null;
                    if (!r.IsCompleted())
                    {
                        r.State = PortalRequestState.WaitingDriver;
                    }
                    break;
                }
            }
        }
        public static bool NewRequest(Portal start_portal, Portal target_portal, Actor passenger)
        {
            return NewRequest(start_portal, target_portal, passenger, null, null);
        }

        public static bool NewRequest(PortalDefinition startDefinition, PortalDefinition targetDefinition,
            Actor passenger)
        {
            if (startDefinition == null || targetDefinition == null)
            {
                return false;
            }

            return NewRequest(startDefinition.Portal, targetDefinition.Portal, passenger, startDefinition.Tile,
                targetDefinition.Tile);
        }

        private static bool NewRequest(Portal start_portal, Portal target_portal, Actor passenger,
            WorldTile startTile, WorldTile targetTile)
        {
            if (start_portal == null || target_portal == null || passenger == null)
            {
                return false;
            }

            var startBuilding = start_portal.building;
            var targetBuilding = target_portal.building;
            if (startBuilding == null || targetBuilding == null)
            {
                return false;
            }
            var portal_type = start_portal.Asset;
            if (portal_type == null || target_portal.Asset != portal_type)
            {
                return false;
            }

            if (portal_type.RequiresDirectJourney && (startBuilding == targetBuilding ||
                    startBuilding.isRekt() || targetBuilding.isRekt() || !startBuilding.isNormal() || !targetBuilding.isNormal()))
            {
                return false;
            }
            if (portal_type.ResolveRoute != null)
                return NewRoutedRequest(start_portal, target_portal, passenger, startTile, targetTile);

            PortalRequest request = null;

            int startIdx = -1;
            int targetIdx = -1;

            // 尝试复用已有请求：路径中包含起点，且终点在起点之后（不回头），否则尝试向前扩展
            foreach (var r in Instance._requests)
            {
                if (r.IsCompleted() || r.Portals == null || r.Portals.Count == 0)
                {
                    continue;
                }
                if (r.PortalType != portal_type)
                {
                    continue;
                }
                if (portal_type.FreezeAfterAssignment && r.Driver != null) continue;

                startIdx = r.Portals.FindIndex(p => p.PortalBuilding == startBuilding);
                if (startIdx < 0)
                {
                    continue;
                }

                targetIdx = r.Portals.FindIndex(p => p.PortalBuilding == targetBuilding);
                if (portal_type.RequiresDirectJourney && (startIdx != 0 || targetIdx != 1 || r.Portals.Count != 2))
                {
                    continue;
                }
                if (targetIdx >= startIdx)
                {
                    request = r;
                    break;
                }

                // 目标不在路径中或在起点之前，尝试从现有路径末尾向前延伸，不走回头路
                var existingSet = new HashSet<Building>(r.Portals.Select(p => p.PortalBuilding));
                var lastPortal = r.Portals.LastOrDefault()?.PortalBuilding.GetBuildingComponent<Portal>();
                if (lastPortal == null)
                {
                    continue;
                }

                var extendPath = FindPortalPath(lastPortal, target_portal, existingSet);
                if (extendPath != null && extendPath.Count > 0)
                {
                    // 扩展时保留原路径末端，追加新路径（跳过起点重复）
                    for (int i = 1; i < extendPath.Count; i++)
                    {
                        r.Portals.Add(new PortalRequest.SinglePortal
                        {
                            PortalBuilding = extendPath[i].building,
                            PortalTile = ResolvePortalTile(extendPath[i], startBuilding, targetBuilding, startTile,
                                targetTile),
                            ToLoad = new HashSet<Actor>(),
                            ToUnload = new HashSet<Actor>()
                        });
                    }
                    targetIdx = r.Portals.Count - 1;
                    request = r;
                    break;
                }
            }

            // 无可复用请求则新建
            if (request == null)
            {
                var path = FindPortalPath(start_portal, target_portal, null);
                if (path == null || path.Count == 0 || portal_type.RequiresDirectJourney && path.Count != 2)
                {
                    return false;
                }

                request = new PortalRequest
                {
                    Driver = null,
                    PortalType = portal_type,
                    State = PortalRequestState.WaitingDriver,
                    Portals = path.Select(p => new PortalRequest.SinglePortal
                    {
                        PortalBuilding = p.building,
                        PortalTile = ResolvePortalTile(p, startBuilding, targetBuilding, startTile, targetTile),
                        ToLoad = new HashSet<Actor>(),
                        ToUnload = new HashSet<Actor>()
                    }).ToList()
                };
                startIdx = 0;
                targetIdx = path.Count - 1;
                Instance._requests.Add(request);
            }

            request.Portals[startIdx].AddLoad(passenger, startTile);
            request.Portals[targetIdx].AddUnload(passenger, targetTile);
            portal_type.PassengerRequested?.Invoke(passenger, start_portal, target_portal);
            return true;
        }

        private static WorldTile ResolvePortalTile(Portal portal, Building startBuilding, Building targetBuilding,
            WorldTile startTile, WorldTile targetTile)
        {
            if (portal?.building == null)
            {
                return null;
            }

            var building = portal.building;
            if (building == startBuilding && startTile != null)
            {
                return startTile;
            }

            if (building == targetBuilding && targetTile != null)
            {
                return targetTile;
            }

            return portal.Asset.PassengerTile != null
                ? portal.Asset.PassengerTile(portal)
                : building.getConstructionTile();
        }

        /// <summary>固定站序的运输只合并同一路线，防止合并改变已经选定的行程。</summary>
        /// <param name="start">上车站。</param>
        /// <param name="target">下车站。</param>
        /// <param name="passenger">实际候车者。</param>
        /// <param name="startTile">寻路选定的上车点。</param>
        /// <param name="targetTile">寻路选定的下车点。</param>
        private static bool NewRoutedRequest(Portal start, Portal target, Actor passenger,
            WorldTile startTile, WorldTile targetTile)
        {
            if (start.Asset.CanRequest != null && !start.Asset.CanRequest(passenger, start, target)) return false;
            var path = start.Asset.ResolveRoute(start, target, passenger);
            if (path == null || path.Count < 2) return false;
            string group = start.Asset.PassengerGroupKey?.Invoke(passenger);
            var request = Instance._requests.FirstOrDefault(r => !r.IsCompleted() && r.GroupKey == group &&
                r.PortalType == start.Asset &&
                (r.Driver == null || start.Asset.CanJoinJourney?.Invoke(passenger, r, start, target) == true) &&
                r.Portals.SkipWhile(p => p.PortalBuilding != start.building)
                    .TakeWhile(p => p.PortalBuilding != target.building).Select(p => p.PortalBuilding)
                    .Concat(new[] { target.building }).SequenceEqual(path.Select(p => p.building)));
            if (request == null)
            {
                request = new PortalRequest
                {
                    PortalType = start.Asset,
                    GroupKey = group,
                    State = PortalRequestState.WaitingDriver,
                    Portals = path.Select(p => new PortalRequest.SinglePortal
                    {
                        PortalBuilding = p.building,
                        PortalTile = ResolvePortalTile(p, start.building, target.building, startTile, targetTile),
                        ToLoad = new HashSet<Actor>(), ToUnload = new HashSet<Actor>()
                    }).ToList()
                };
                Instance._requests.Add(request);
            }
            int startIndex = request.Portals.FindIndex(p => p.PortalBuilding == start.building);
            request.Portals[startIndex].AddLoad(passenger, startTile);
            request.Portals.Skip(startIndex + 1).First(p => p.PortalBuilding == target.building).AddUnload(passenger, targetTile);
            start.Asset.PassengerRequested?.Invoke(passenger, start, target);
            return true;
        }


        private static List<Portal> FindPortalPath(Portal start, Portal target, HashSet<Building> blocked)
        {
            if (start == null || target == null)
            {
                return null;
            }

            var queue = new Queue<Portal>();
            var prev = new Dictionary<long, Portal>();
            var visited = new HashSet<long>();

            void Enqueue(Portal p, Portal from)
            {
                if (p == null || p.building == null)
                {
                    return;
                }
                var id = p.building.id;
                if (visited.Contains(id))
                {
                    return;
                }
                if (blocked != null && blocked.Contains(p.building))
                {
                    return;
                }
                visited.Add(id);
                prev[id] = from;
                queue.Enqueue(p);
            }

            Enqueue(start, null);

            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                if (cur == null || cur.building == null)
                {
                    continue;
                }

                if (cur.building == target.building)
                {
                    // 回溯路径
                    var path = new List<Portal>();
                    var walk = cur;
                    while (walk != null)
                    {
                        path.Add(walk);
                        var pid = walk.building.id;
                        if (!prev.TryGetValue(pid, out var pprev))
                        {
                            break;
                        }
                        walk = pprev;
                    }
                    path.Reverse();
                    return path;
                }

                if (cur.Neighbours == null)
                {
                    continue;
                }

                foreach (var nb in cur.Neighbours)
                {
                    Enqueue(nb, cur);
                }
            }

            return null;
        }

        internal static bool AssignNewRequestForDriver(Actor pActor, PortalAsset portal_type)
        {
            if (pActor == null || pActor.isRekt())
            {
                return false;
            }

            PortalRequest best = null;
            var bestDist = int.MaxValue;
            var actorTile = pActor.current_tile;
            for (int i = 0; i < Instance._requests.Count; i++)
            {
                var request = Instance._requests[i];
                if (request.IsCompleted())
                {
                    continue;
                }
                if (request.PortalType != portal_type)
                {
                    continue;
                }
                if (request.Driver != null && request.Driver != pActor)
                {
                    continue;
                }
                if (request.Portals == null || request.Portals.Count == 0)
                {
                    continue;
                }

                var targetTile = request.Portals[0].PortalTile ??
                                 request.Portals[0].PortalBuilding?.getConstructionTile();
                if (targetTile == null || actorTile == null)
                {
                    continue;
                }

                var dist = Math.Abs(targetTile.x - actorTile.x) + Math.Abs(targetTile.y - actorTile.y);
                if (dist < bestDist)
                {
                    best = request;
                    bestDist = dist;
                }
            }

            if (best == null)
            {
                return false;
            }

            best.Driver = pActor;
            best.State = PortalRequestState.WaitingPassengers;
            return true;
        }
        internal static PortalRequest GetRequestForDriver(Actor pActor)
        {
            foreach (var r in Instance._requests)
            {
                if (r.Driver == pActor && !r.IsCompleted())
                {
                    return r;
                }
            }
            return null;
        }

        internal static void RemoveDeadBuildings()
        {
            foreach (var r in Instance._requests)
            {
                r.RemoveDeadBuildings();
            }
        }

        private static void ValidateRequest(PortalRequest request)
        {
            if (request == null || request.IsCompleted())
            {
                return;
            }

            request.RemoveDeadUnits();
            request.RemoveDeadBuildings();

            while (!request.IsCompleted() && !IsPortalAlive(request.Portals[0]))
            {
                if (request.Portals.Count > 1)
                {
                    request.Portals[1].ToUnload.UnionWith(request.Portals[0].ToUnload);
                    request.Portals[1].ToLoad.UnionWith(request.Portals[0].ToLoad);
                    request.Portals[1].MergePassengerTilesFrom(request.Portals[0]);
                }
                request.Portals.RemoveAt(0);
            }

            if (request.IsCompleted())
            {
                return;
            }

            if (request.Driver != null && request.Driver.isRekt())
            {
                request.Driver = null;
                request.State = PortalRequestState.WaitingDriver;
            }

            if (request.Driver == null && request.State == PortalRequestState.Driving)
            {
                request.State = PortalRequestState.WaitingDriver;
            }

            // 没有上下客需求则直接完成；实验空载请求由调度系统主动结束。
            if (!request.AllowEmptyRide && request.Portals.All(p => p.ToLoad.Count == 0 && p.ToUnload.Count == 0))
            {
                request.Cancel();
            }
        }

        private static bool IsPortalAlive(PortalRequest.SinglePortal portal)
        {
            if (portal == null)
            {
                return false;
            }
            if (portal.PortalBuilding == null || portal.PortalTile == null)
            {
                return false;
            }
            return !portal.PortalBuilding.isRekt();
        }
    }
}
