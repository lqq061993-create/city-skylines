using System.Collections.Generic;
using System.IO;
using Colossal.Entities;
using Colossal.Serialization.Entities;
using Game;
using Game.Common;
using Game.Economy;
using Game.Vehicles;
using Unity.Entities;

namespace IndustryMaster
{
    public sealed class FullLoadingSaveSystem : GameSystemBase, IDefaultSerializable, ISerializable
    {
        // The first format began with a nonnegative count of loaded trucks.
        private const int WithPendingPickups = -1;
        internal readonly Dictionary<Entity, Load> Loads = new Dictionary<Entity, Load>();
        internal readonly Dictionary<Entity, Load> Planned = new Dictionary<Entity, Load>();

        internal struct Load
        {
            internal Resource Resource;
            internal int Booked;
            internal bool Boosted;
        }

        protected override void OnUpdate() { }

        protected override void OnGamePreload(Purpose purpose, GameMode mode)
        {
            Clear();
            base.OnGamePreload(purpose, mode);
        }

        public void SetDefaults(Context context) => Clear();

        private void Clear()
        {
            Loads.Clear();
            Planned.Clear();
        }

        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
        {
            writer.Write(WithPendingPickups);
            WriteLoads(ref writer, Loads, pending: false);
            WriteLoads(ref writer, Planned, pending: true);
        }

        private void WriteLoads<TWriter>(ref TWriter writer, Dictionary<Entity, Load> loads, bool pending) where TWriter : IWriter
        {
            var live = new List<KeyValuePair<Entity, Load>>();
            foreach (var pair in loads)
            {
                if (EntityManager.TryGetComponent<DeliveryTruck>(pair.Key, out var truck) &&
                    !EntityManager.HasComponent<Deleted>(pair.Key) &&
                    (pending || ((truck.m_State & DeliveryTruckFlags.Loaded) != 0 && truck.m_Resource == pair.Value.Resource)))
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
            Clear();
            reader.Read(out int header);
            if (header >= 0)
            {
                ReadLoads(ref reader, header, Loads);
                return;
            }
            if (header != WithPendingPickups) throw new InvalidDataException("Unknown full loading save format.");

            reader.Read(out int loadedCount);
            ReadLoads(ref reader, loadedCount, Loads);
            reader.Read(out int pendingCount);
            ReadLoads(ref reader, pendingCount, Planned);
        }

        private static void ReadLoads<TReader>(ref TReader reader, int count, Dictionary<Entity, Load> loads) where TReader : IReader
        {
            if (count < 0) throw new InvalidDataException("Invalid full loading vehicle count.");
            for (int i = 0; i < count; i++)
            {
                reader.Read(out Entity vehicle);
                reader.Read(out long resource);
                reader.Read(out int booked);
                reader.Read(out bool boosted);
                if (vehicle != Entity.Null && resource != 0 && booked >= 0)
                    loads[vehicle] = new Load { Resource = unchecked((Resource)resource), Booked = booked, Boosted = boosted };
            }
        }
    }
}
