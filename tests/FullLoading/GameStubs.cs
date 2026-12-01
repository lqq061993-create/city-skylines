using Colossal.Serialization.Entities;
using Game.Economy;
using Game.Simulation;
using Game.Vehicles;
using Unity.Collections;
using Unity.Entities;

namespace Colossal.Entities { }
namespace Colossal.Serialization.Entities
{
    public struct Context { }
    public enum Purpose { Save }
    public interface IDefaultSerializable { void SetDefaults(Context context); }
    public interface ISerializable
    {
        void Serialize<T>(T writer) where T : IWriter;
        void Deserialize<T>(T reader) where T : IReader;
    }
    public interface IWriter { void Write(Entity v); void Write(int v); void Write(long v); void Write(bool v); }
    public interface IReader { void Read(out Entity v); void Read(out int v); void Read(out long v); void Read(out bool v); }
}
namespace IndustryMaster { internal static class Mod { internal static bool FullLoadingActive => true; } }
namespace Game
{
    public enum GameMode { Game }
    public abstract class GameSystemBase
    {
        internal World World;
        protected EntityManager EntityManager => World.EntityManager;
        protected abstract void OnUpdate();
        protected virtual void OnGamePreload(Purpose purpose, GameMode mode) { }
    }
}
namespace Game.Common { public struct Deleted { } }
namespace Game.Buildings { public struct Renter { public Entity m_Renter; } }
namespace Game.Companies
{
    public struct CompanyData { }
    public struct CurrentTrading
    {
        public Resource m_TradingResource;
        public int m_TradingResourceAmount, m_TradingStartFrameIndex, m_OutsideConnectionType;
    }
}
namespace Game.Economy { public enum Resource : ulong { NoResource = 0, Money = 1, Goods = 2 } public struct Resources { } }
namespace Game.Prefabs
{
    public struct PrefabRef { public Entity m_Prefab; }
    public struct DeliveryTruckData { public int m_CargoCapacity; public Resource m_TransportedResources; }
}
namespace Game.Simulation
{
    public class SimulationSystem { public uint frameIndex; }
    public record struct UpdateFrame(uint Index);
    public class DeliveryTruckAISystem
    {
        public struct DeliveredStack { public int amount; public Entity vehicle, costPayer, target; public bool buildingUpkeep, moneyRefund; public Resource resource; }
    }
}
namespace Game.Vehicles
{
    public enum DeliveryTruckFlags { Loaded = 1, UpdateSellerQuantity = 2 }
    public struct DeliveryTruck { public DeliveryTruckFlags m_State; public Resource m_Resource; public int m_Amount; }
    public struct Controller { public Entity m_Controller; }
    public struct LayoutElement { public Entity m_Vehicle; }
}
namespace Unity.Collections
{
    public enum Allocator { Temp }
    public class NativeArray<T>(IEnumerable<T> values) : List<T>(values), IDisposable { public void Dispose() { } }
    public struct NativeQueue<T>(List<T> values) { public NativeArray<T> ToArray(Allocator _) => new(values); }
}
namespace Unity.Entities
{
    public record struct Entity(int Index) { public static Entity Null => default; }
    public class FakeBuffer<T> : List<T> { public int Length => Count; }
    public class EntityManager
    {
        readonly Dictionary<(Entity, Type), object> components = new();
        readonly Dictionary<(Entity, Type), object> buffers = new();
        public IEnumerable<Entity> Trucks => components.Keys.Where(p => p.Item2 == typeof(DeliveryTruck)).Select(p => p.Item1);
        public bool Exists(Entity e) => e != Entity.Null;
        public EntityQuery CreateEntityQuery(EntityQueryDesc _) => new(this);
        public bool TryGetComponent<T>(Entity e, out T value)
        {
            if (components.TryGetValue((e, typeof(T)), out var item)) { value = (T)item; return true; }
            value = default; return false;
        }
        public void CompleteDependencyBeforeRW<T>() { }
        public bool HasComponent<T>(Entity e) => components.ContainsKey((e, typeof(T)));
        public T GetComponentData<T>(Entity e) => (T)components[(e, typeof(T))];
        public void SetComponentData<T>(Entity e, T data) => components[(e, typeof(T))] = data;
        public bool HasBuffer<T>(Entity e) => buffers.ContainsKey((e, typeof(T)));
        public FakeBuffer<T> GetBuffer<T>(Entity e, bool readOnly = false)
        {
            if (!buffers.TryGetValue((e, typeof(T)), out var value)) buffers[(e, typeof(T))] = value = new FakeBuffer<T>();
            return (FakeBuffer<T>)value;
        }
    }
    public class EntityQuery(EntityManager em) : IDisposable
    {
        public void SetSharedComponentFilter(UpdateFrame x) { }
        public NativeArray<Entity> ToEntityArray(Allocator _) => new(em.Trucks);
        public void ResetFilter() { }
        public void Dispose() { }
    }
    public class EntityQueryDesc { public ComponentType[] All, None; }
    public struct ComponentType { public static ComponentType ReadOnly<T>() => default; }
    public class World
    {
        public EntityManager EntityManager { get; } = new();
        public bool IsCreated => true;
        readonly Dictionary<Type, object> systems = new() { [typeof(SimulationSystem)] = new SimulationSystem() };
        public T GetOrCreateSystemManaged<T>() where T : new()
        {
            if (systems.TryGetValue(typeof(T), out var value)) return (T)value;
            var instance = new T();
            if (instance is Game.GameSystemBase sys) sys.World = this;
            systems[typeof(T)] = instance;
            return instance;
        }
        public T GetExistingSystemManaged<T>() => (T)systems[typeof(T)];
    }
}
