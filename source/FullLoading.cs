using System;
using System.Collections.Generic;
using System.Reflection;
using Game.Common;
using Game.Buildings;
using Game.Companies;
using Game.Economy;
using Game.Prefabs;
using Game.Simulation;
using Game.Vehicles;
using Unity.Collections;
using Unity.Entities;

namespace IndustryMaster
{
    internal sealed class FullLoading : IDisposable
    {
        private readonly World _world;
        private readonly EntityQuery _trucks;
        private readonly Dictionary<Entity, FullLoadingSaveSystem.Load> _loads;
        private readonly Dictionary<Entity, FullLoadingSaveSystem.Load> _planned;
        private readonly Dictionary<(Entity Payer, Resource Resource, int Amount), DeliveryGroup> _groups;
        private readonly HashSet<(Entity Vehicle, Entity Payer, Resource Resource)> _completed;
        private FieldInfo _deliveryQueue;
        private uint _lastCleanup;
        internal long FilledLoads, GeneratedKg;
        internal FullLoading(World world)
        {
            _world = world;
            var save = world.GetOrCreateSystemManaged<FullLoadingSaveSystem>();
            _loads = save.Loads;
            _planned = save.Planned;
            _groups = new Dictionary<(Entity, Resource, int), DeliveryGroup>();
            _completed = new HashSet<(Entity, Entity, Resource)>();
            _trucks = world.EntityManager.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<Game.Vehicles.DeliveryTruck>(), ComponentType.ReadOnly<PrefabRef>(), ComponentType.ReadOnly<UpdateFrame>() },
                None = new[] { ComponentType.ReadOnly<Deleted>() }
            });
        }
        internal void BeforeActions<T>(T job) where T : struct
        {
            if (_deliveryQueue == null) _deliveryQueue = typeof(T).GetField("m_DeliveredQueue", BindingFlags.Public | BindingFlags.Instance);
            if (_deliveryQueue == null) throw new MissingFieldException("Delivery action queue");
            var queue = (NativeQueue<DeliveryTruckAISystem.DeliveredStack>)_deliveryQueue.GetValue(job);
            // An actual pickup begins a new load cycle, including return loads of the
            // same resource. Partial deliveries alone never trigger another refill.
            _groups.Clear();
            _completed.Clear();
            using (var items = queue.ToArray(Allocator.Temp))
                foreach (var item in items)
                {
                    if (item.amount < 0)
                    {
                        _loads.Remove(item.vehicle);
                        _planned.Remove(item.vehicle);
                        if (item.resource != Resource.NoResource && item.resource != Resource.Money)
                            _planned[item.vehicle] = new FullLoadingSaveSystem.Load
                            {
                                Resource = item.resource,
                                Booked = (int)Math.Min(int.MaxValue, -(long)item.amount)
                            };
                    }
                    else if (item.amount > 0 && !item.buildingUpkeep && !item.moneyRefund)
                        RegisterDelivery(item);
                }
        }
        private void RegisterDelivery(DeliveryTruckAISystem.DeliveredStack item)
        {
            var em = _world.EntityManager;
            Entity payer = ResolveCompany(item.costPayer);
            if (payer == Entity.Null || ResolveCompany(item.target) == Entity.Null || !em.HasBuffer<CurrentTrading>(payer))
                return;

            Entity root = em.HasComponent<Controller>(item.vehicle)
                ? em.GetComponentData<Controller>(item.vehicle).m_Controller : item.vehicle;
            if (root == Entity.Null) root = item.vehicle;
            var completion = (root, payer, item.resource);
            if (_completed.Contains(completion)) return;

            long original = 0;
            bool boosted = false;
            if (em.HasBuffer<LayoutElement>(root))
                foreach (var part in em.GetBuffer<LayoutElement>(root, true))
                    AccumulateLoad(part.m_Vehicle, item.resource, ref original, ref boosted);
            if (original == 0) AccumulateLoad(item.vehicle, item.resource, ref original, ref boosted);
            if (!boosted || original <= 0 || original > int.MaxValue) return;

            var key = (payer, item.resource, (int)original);
            if (!_groups.TryGetValue(key, out var group))
            {
                group = new DeliveryGroup();
                foreach (var record in em.GetBuffer<CurrentTrading>(payer, true))
                    if (MatchesBooking(record, item.resource, (int)original))
                        group.Bookings.Add(record);
                _groups.Add(key, group);
            }

            if (group.Bookings.Count == 0) return;
            group.Deliveries.Add((item.vehicle, root));
            _completed.Add(completion);
        }
        private void AccumulateLoad(Entity vehicle, Resource resource, ref long booked, ref bool boosted)
        {
            if (!_loads.TryGetValue(vehicle, out var load) || load.Resource != resource) return;
            booked += load.Booked;
            boosted |= load.Boosted;
        }
        private Entity ResolveCompany(Entity entity)
        {
            var em = _world.EntityManager;
            if (em.HasBuffer<Resources>(entity)) return entity;
            if (em.HasBuffer<Renter>(entity)) foreach (var renter in em.GetBuffer<Renter>(entity, true))
                if (em.HasComponent<CompanyData>(renter.m_Renter) && em.HasBuffer<Resources>(renter.m_Renter)) return renter.m_Renter;
            return Entity.Null;
        }
        internal void FinishActions()
        {
            var em = _world.EntityManager;
            foreach (var pair in _groups)
            {
                var key = pair.Key;
                var group = pair.Value;
                // No vehicle ID is exposed on CurrentTrading. The whole group has to be accounted
                // for before removing any same-sized order, including ones native settlement cleared.
                if (group.Deliveries.Count == 0 || group.Deliveries.Count != group.Bookings.Count ||
                    !em.Exists(key.Payer) || !em.HasBuffer<CurrentTrading>(key.Payer)) continue;
                var records = em.GetBuffer<CurrentTrading>(key.Payer);
                var remaining = new List<int>();
                for (int i = 0; i < records.Length; i++)
                {
                    var record = records[i];
                    if (!MatchesBooking(record, key.Resource, key.Amount)) continue;
                    int before = group.Bookings.FindIndex(candidate => SameRecord(candidate, record));
                    if (before < 0)
                    {
                        remaining = null;
                        break;
                    }
                    group.Bookings.RemoveAt(before);
                    remaining.Add(i);
                }
                if (remaining == null) continue;

                for (int i = remaining.Count - 1; i >= 0; i--) records.RemoveAt(remaining[i]);
                foreach (var delivery in group.Deliveries)
                {
                    MarkSettled(delivery.Vehicle, key.Resource);
                    if (em.HasBuffer<LayoutElement>(delivery.Root))
                        foreach (var part in em.GetBuffer<LayoutElement>(delivery.Root, true))
                            MarkSettled(part.m_Vehicle, key.Resource);
                }
            }
            _groups.Clear();
            FillCurrentBatch();
        }
        private void MarkSettled(Entity vehicle, Resource resource)
        {
            if (!_loads.TryGetValue(vehicle, out var load) || load.Resource != resource || !load.Boosted) return;
            load.Boosted = false;
            _loads[vehicle] = load;
        }
        internal void FillCurrentBatch()
        {
            if (!Mod.FullLoadingActive || !_world.IsCreated) return;
            var em = _world.EntityManager;
            em.CompleteDependencyBeforeRW<Game.Vehicles.DeliveryTruck>();
            uint frame = _world.GetExistingSystemManaged<SimulationSystem>().frameIndex;
            _trucks.SetSharedComponentFilter(new UpdateFrame(frame % 16));
            try
            {
                using (var entities = _trucks.ToEntityArray(Allocator.Temp))
                    foreach (Entity entity in entities)
                    {
                        var truck = em.GetComponentData<Game.Vehicles.DeliveryTruck>(entity);
                        if ((truck.m_State & DeliveryTruckFlags.Loaded) == 0)
                        { _loads.Remove(entity); _planned.Remove(entity); continue; }
                        if ((truck.m_State & DeliveryTruckFlags.UpdateSellerQuantity) != 0 || truck.m_Resource == Resource.NoResource || truck.m_Resource == Resource.Money) continue;
                        Entity prefab = em.GetComponentData<PrefabRef>(entity).m_Prefab;
                        if (!em.HasComponent<DeliveryTruckData>(prefab)) continue;
                        var data = em.GetComponentData<DeliveryTruckData>(prefab);
                        int capacity = data.m_CargoCapacity;
                        if (capacity <= 0 || (data.m_TransportedResources & truck.m_Resource) == 0) continue;
                        if (_loads.TryGetValue(entity, out var previous) && previous.Resource == truck.m_Resource) continue;
                        int booked = _planned.TryGetValue(entity, out var planned) && planned.Resource == truck.m_Resource
                            ? planned.Booked : Math.Max(0, truck.m_Amount);
                        _planned.Remove(entity);
                        int extra = Math.Max(0, capacity - Math.Max(0, truck.m_Amount));
                        _loads[entity] = new FullLoadingSaveSystem.Load
                        {
                            Resource = truck.m_Resource,
                            Booked = booked,
                            Boosted = extra != 0
                        };
                        if (extra == 0) continue;
                        truck.m_Amount = capacity;
                        em.SetComponentData(entity, truck);
                        GeneratedKg += extra; FilledLoads++;
                    }
            }
            finally { _trucks.ResetFilter(); }
            if (unchecked(frame - _lastCleanup) > 4096)
            {
                _lastCleanup = frame;
                var deleted = new List<Entity>();
                foreach (Entity entity in _loads.Keys) if (!em.Exists(entity) || em.HasComponent<Deleted>(entity)) deleted.Add(entity);
                foreach (Entity entity in deleted) _loads.Remove(entity);
                deleted.Clear();
                foreach (Entity entity in _planned.Keys) if (!em.Exists(entity) || em.HasComponent<Deleted>(entity)) deleted.Add(entity);
                foreach (Entity entity in deleted) _planned.Remove(entity);
            }
        }
        public void Dispose() { if (_world.IsCreated) _trucks.Dispose(); }
        private static bool MatchesBooking(CurrentTrading record, Resource resource, int amount)
            => record.m_TradingResource == resource && Math.Abs((long)record.m_TradingResourceAmount) == amount;
        private static bool SameRecord(CurrentTrading a, CurrentTrading b) => a.m_TradingResource == b.m_TradingResource
            && a.m_TradingResourceAmount == b.m_TradingResourceAmount && a.m_TradingStartFrameIndex == b.m_TradingStartFrameIndex
            && a.m_OutsideConnectionType == b.m_OutsideConnectionType;
        private sealed class DeliveryGroup
        {
            internal readonly List<CurrentTrading> Bookings = new List<CurrentTrading>();
            internal readonly List<(Entity Vehicle, Entity Root)> Deliveries = new List<(Entity, Entity)>();
        }
    }
}
