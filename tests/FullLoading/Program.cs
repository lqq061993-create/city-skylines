using Colossal.Serialization.Entities;
using Game.Companies;
using Game.Economy;
using Game.Prefabs;
using Game.Simulation;
using Game.Vehicles;
using IndustryMaster;
using Unity.Collections;
using Unity.Entities;

var buyer = new Entity(10);
var supplier = new Entity(20);
var firstTruck = new Entity(1);
var secondTruck = new Entity(2);

CheckGroup(complete: true, nativeRemovesOne: false, newBooking: false);
CheckGroup(complete: true, nativeRemovesOne: true, newBooking: false);
CheckGroup(complete: false, nativeRemovesOne: false, newBooking: false);
CheckGroup(complete: true, nativeRemovesOne: false, newBooking: true);
CheckUntrackedPartDoesNotClaimCompletion();
CheckSaveWhilePickupPending();
CheckPreviousSaveFormat();
Console.WriteLine("Full loading: 7 regression scenarios passed");

void CheckGroup(bool complete, bool nativeRemovesOne, bool newBooking)
{
    var world = CityWithOrders(40, 40, 60);
    AddTruck(world, firstTruck, 40);
    AddTruck(world, secondTruck, 40);
    using var loading = new FullLoading(world);
    loading.FillCurrentBatch();
    if (complete)
        loading.BeforeActions(Deliveries(Action(firstTruck, 100), Action(secondTruck, 100)));
    else
        loading.BeforeActions(Deliveries(Action(firstTruck, 100), Action(firstTruck, 100)));

    var orders = world.EntityManager.GetBuffer<CurrentTrading>(buyer);
    if (nativeRemovesOne) orders.RemoveAt(0);
    if (newBooking) orders.Add(Booking(40, 10));
    loading.FinishActions();

    int[] expected = newBooking ? new[] { 40, 40, 60, 40 } :
        complete ? new[] { 60 } : new[] { 40, 40, 60 };
    CheckOrders(world, expected);
    if (complete && !newBooking)
    {
        orders.Add(Booking(40, 11));
        loading.BeforeActions(Deliveries(Action(firstTruck, 100)));
        loading.FinishActions();
        CheckOrders(world, 60, 40);
    }
}

void CheckUntrackedPartDoesNotClaimCompletion()
{
    var world = CityWithOrders(40);
    AddTruck(world, secondTruck, 40);
    var root = new Entity(40);
    world.EntityManager.SetComponentData(firstTruck, new Controller { m_Controller = root });
    world.EntityManager.SetComponentData(secondTruck, new Controller { m_Controller = root });
    using var loading = new FullLoading(world);
    loading.FillCurrentBatch();
    loading.BeforeActions(Deliveries(Action(firstTruck, 5), Action(secondTruck, 100)));
    loading.FinishActions();
    CheckOrders(world);
}

void CheckSaveWhilePickupPending()
{
    var world = CityWithOrders(40, 12);
    AddTruck(world, firstTruck, 12, quantityPending: true);
    using var loading = new FullLoading(world);
    loading.BeforeActions(Deliveries(Action(firstTruck, -40)));
    loading.FinishActions();
    var save = world.GetExistingSystemManaged<FullLoadingSaveSystem>();
    if (!save.Planned.ContainsKey(firstTruck) || save.Loads.ContainsKey(firstTruck))
        throw new Exception("Quantity-pending pickup was filled too early");

    var values = new List<object>();
    save.Serialize(new FakeWriter(values));
    save.SetDefaults(new Context());

    var reloaded = CityWithOrders(40, 12);
    AddTruck(reloaded, secondTruck, 12);
    var reloadedSave = reloaded.GetOrCreateSystemManaged<FullLoadingSaveSystem>();
    reloadedSave.Deserialize(new FakeReader(values, secondTruck));
    using var current = new FullLoading(reloaded);
    current.FillCurrentBatch();
    if (reloadedSave.Planned.Count != 0 || reloadedSave.Loads[secondTruck].Booked != 40)
        throw new Exception("Fill did not consume the original booking after remap");
    current.BeforeActions(Deliveries(Action(secondTruck, 100)));
    current.FinishActions();
    CheckOrders(reloaded, 12);
}

void CheckPreviousSaveFormat()
{
    var world = CityWithOrders(40, 60);
    AddTruck(world, secondTruck, 100);
    var save = world.GetOrCreateSystemManaged<FullLoadingSaveSystem>();
    save.Deserialize(new FakeReader(new object[] { 1, firstTruck, (long)Resource.Goods, 40, true }, secondTruck));
    using var loading = new FullLoading(world);
    loading.BeforeActions(Deliveries(Action(secondTruck, 100)));
    loading.FinishActions();
    CheckOrders(world, 60);
}

World CityWithOrders(params int[] amounts)
{
    var world = new World();
    world.EntityManager.GetBuffer<Resources>(buyer);
    world.EntityManager.GetBuffer<Resources>(supplier);
    var orders = world.EntityManager.GetBuffer<CurrentTrading>(buyer);
    for (int i = 0; i < amounts.Length; i++) orders.Add(Booking(amounts[i], i));
    return world;
}

void CheckOrders(World world, params int[] expected)
{
    var orders = world.EntityManager.GetBuffer<CurrentTrading>(buyer);
    if (!expected.SequenceEqual(orders.Select(order => order.m_TradingResourceAmount)))
        throw new Exception($"Expected bookings [{string.Join(", ", expected)}]; got [{string.Join(", ", orders.Select(order => order.m_TradingResourceAmount))}]");
}

static CurrentTrading Booking(int amount, int frame) => new()
{
    m_TradingResource = Resource.Goods, m_TradingResourceAmount = amount, m_TradingStartFrameIndex = frame
};

DeliveryTruckAISystem.DeliveredStack Action(Entity truck, int amount) => new()
{
    vehicle = truck, costPayer = buyer, target = supplier, amount = amount, resource = Resource.Goods
};

static Job Deliveries(params DeliveryTruckAISystem.DeliveredStack[] items) => new()
{
    m_DeliveredQueue = new NativeQueue<DeliveryTruckAISystem.DeliveredStack>(items.ToList())
};

static void AddTruck(World world, Entity truck, int amount, bool quantityPending = false)
{
    var em = world.EntityManager;
    var prefab = new Entity(30);
    var state = DeliveryTruckFlags.Loaded;
    if (quantityPending) state |= DeliveryTruckFlags.UpdateSellerQuantity;
    em.SetComponentData(truck, new DeliveryTruck { m_Resource = Resource.Goods, m_State = state, m_Amount = amount });
    em.SetComponentData(truck, new PrefabRef { m_Prefab = prefab });
    em.SetComponentData(prefab, new DeliveryTruckData { m_CargoCapacity = 100, m_TransportedResources = Resource.Goods });
}

internal struct Job
{
    public NativeQueue<DeliveryTruckAISystem.DeliveredStack> m_DeliveredQueue;
}

internal readonly struct FakeWriter(List<object> values) : IWriter
{
    public void Write(Entity value) => values.Add(value);
    public void Write(int value) => values.Add(value);
    public void Write(long value) => values.Add(value);
    public void Write(bool value) => values.Add(value);
}

internal struct FakeReader(IReadOnlyList<object> values, Entity remapped) : IReader
{
    private int _position;
    public void Read(out Entity value) { _position++; value = remapped; }
    public void Read(out int value) => value = (int)values[_position++];
    public void Read(out long value) => value = (long)values[_position++];
    public void Read(out bool value) => value = (bool)values[_position++];
}
