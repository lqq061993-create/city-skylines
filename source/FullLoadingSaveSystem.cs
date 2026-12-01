using System.Collections.Generic;
using Colossal.Entities;
using Colossal.Serialization.Entities;
using Game;
using Game.Economy;
using Game.Vehicles;
using Unity.Entities;

namespace IndustryMaster
{
    public sealed class FullLoadingSaveSystem : GameSystemBase, IDefaultSerializable, ISerializable
    {
        internal readonly Dictionary<Entity, Load> Loads = new Dictionary<Entity, Load>();

        internal struct Load
        {
            internal Resource Resource;
            internal int Booked;
            internal bool Boosted;
        }

        protected override void OnUpdate() { }

        protected override void OnGamePreload(Purpose purpose, GameMode mode)
        {
            Loads.Clear();
            base.OnGamePreload(purpose, mode);
        }

        public void SetDefaults(Context context) => Loads.Clear();

        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
        {
            var live = new List<KeyValuePair<Entity, Load>>();
            foreach (var pair in Loads)
            {
                if (EntityManager.TryGetComponent<DeliveryTruck>(pair.Key, out var truck) &&
                    (truck.m_State & DeliveryTruckFlags.Loaded) != 0 && truck.m_Resource == pair.Value.Resource)
                    live.Add(pair);
            }

            writer.Write(live.Count);
            foreach (var pair in live)
            {
                writer.Write(pair.Key);
                writer.Write(unchecked((long)pair.Value.Resource));
                writer.Write(pair.Value.Booked);
                writer.Write(pair.Value.Boosted);
            }
        }

        public void Deserialize<TReader>(TReader reader) where TReader : IReader
        {
            Loads.Clear();
            reader.Read(out int count);
            for (int i = 0; i < count; i++)
            {
                reader.Read(out Entity vehicle);
                reader.Read(out long resource);
                reader.Read(out int booked);
                reader.Read(out bool boosted);
                if (vehicle != Entity.Null && resource != 0 && booked >= 0)
                    Loads[vehicle] = new Load { Resource = unchecked((Resource)resource), Booked = booked, Boosted = boosted };
            }
        }
    }
}
