using System;
using System.Collections.Generic;
using static ElderOrderDefinition;


internal sealed class ElderOrders
{
    internal readonly struct State
    {
        internal readonly int Id, OfferDay, CompletedDay;
        internal readonly bool Accepted;

        internal State(int id, int offerDay, int completedDay, bool accepted)
        {
            Id = id;
            OfferDay = offerDay;
            CompletedDay = completedDay;
            Accepted = accepted;
        }
    }

    internal readonly struct DayContext
    {
        internal readonly int Day, Seed;
        internal readonly bool HasRoom, Settled, HasMill, HasFlaxYard, CanGatherLogs, CanMakeBoards, CanMakeCanvas;

        internal DayContext(int day, int seed, bool hasRoom, bool settled, bool hasMill, bool hasFlaxYard,
            bool canGatherLogs, bool canMakeBoards, bool canMakeCanvas = false)
        {
            Day = day;
            Seed = seed;
            HasRoom = hasRoom;
            Settled = settled;
            HasMill = hasMill;
            HasFlaxYard = hasFlaxYard;
            CanGatherLogs = canGatherLogs;
            CanMakeBoards = canMakeBoards;
            CanMakeCanvas = canMakeCanvas;
        }
    }

    internal readonly struct Cost
    {
        internal readonly Resource Resource;
        internal readonly int Amount;

        internal Cost(Resource resource, int amount)
        {
            Resource = resource;
            Amount = amount;
        }
    }

    internal sealed class Order
    {
        internal readonly int Id;
        internal readonly string Title, Request;
        internal readonly IReadOnlyList<Cost> Costs;
        internal readonly Condition Appearance;
        internal readonly Supply AdditionalSupply;
        internal readonly Reward Reward;
        internal readonly Delivery Delivery;

        internal Order(ElderOrderDefinition definition, List<Cost> costs)
        {
            Id = definition.Id;
            Title = definition.Title;
            Request = definition.Request;
            Costs = costs.AsReadOnly();
            Appearance = definition.Appearance;
            AdditionalSupply = definition.AdditionalSupply;
            Reward = definition.Grant;
            Delivery = definition.Completion;
        }
    }

    private readonly List<Order> ordered = new();
    private readonly Dictionary<int, Order> byId = new();

    internal ElderOrders(IEnumerable<ElderOrderDefinition> definitions, Func<Quantity, int> balanceAmount, Action<string> warn)
    {
        foreach (var definition in definitions)
        {
            if (definition == null)
            {
                warn("[ElderOrders] В каталоге есть пустая ссылка.");
                continue;
            }
            if (!TryRead(definition, balanceAmount, out var order) || byId.ContainsKey(order.Id))
            {
                warn($"[ElderOrders] Поручение «{definition.name}» (ID {definition.Id}) пропущено. Проверьте ID, название и список ресурсов.");
                continue;
            }
            byId.Add(order.Id, order);
            ordered.Add(order);
        }
    }

    private static bool TryRead(ElderOrderDefinition definition, Func<Quantity, int> balanceAmount, out Order order)
    {
        order = null;
        if (definition.Id <= 0 || string.IsNullOrWhiteSpace(definition.Title) || definition.Requirements == null ||
            definition.Requirements.Length == 0 || !Enum.IsDefined(typeof(Condition), definition.Appearance) ||
            !Enum.IsDefined(typeof(Supply), definition.AdditionalSupply) || !Enum.IsDefined(typeof(Reward), definition.Grant) ||
            !Enum.IsDefined(typeof(Delivery), definition.Completion)) return false;

        var costs = new List<Cost>(definition.Requirements.Length);
        var resources = new HashSet<Resource>();
        foreach (var requirement in definition.Requirements)
        {
            if (!Enum.IsDefined(typeof(Resource), requirement.Kind) || !resources.Add(requirement.Kind) ||
                !Enum.IsDefined(typeof(Quantity), requirement.Source)) return false;

            bool fixedAmount = requirement.Source == Quantity.Fixed;
            int amount = fixedAmount ? requirement.Amount : balanceAmount(requirement.Source);
            if (amount < (fixedAmount ? 1 : 0)) return false;
            costs.Add(new Cost(requirement.Kind, amount));
        }
        order = new Order(definition, costs);
        return true;
    }

    internal bool IsValid(State state) => state.Id == 0 ? !state.Accepted : byId.ContainsKey(state.Id);

    internal bool TryGet(int id, out Order order) => byId.TryGetValue(id, out order);

    private static bool Available(Order order, DayContext context, Func<Resource, int> stock)
    {
        bool appears = order.Appearance switch
        {
            Condition.Settled => context.Settled,
            Condition.MillBuilt => context.HasMill,
            Condition.FlaxYardBuilt => context.HasFlaxYard,
            Condition.CanvasAvailable => context.CanMakeCanvas || HasStock(order, stock),
            _ => true
        };
        if (!appears) return false;

        return order.AdditionalSupply switch
        {
            Supply.ForestOrQueuedLogs => context.CanGatherLogs || HasStock(order, stock),
            Supply.ForestOrMillStock => context.CanMakeBoards || HasStock(order, stock),
            _ => true
        };
    }

    internal State Refresh(State state, DayContext context, Func<Resource, int> stock)
    {
        if (state.OfferDay == context.Day || state.Accepted || !context.HasRoom) return state;

        var options = new List<Order>();
        foreach (var order in ordered)
            if (Available(order, context, stock)) options.Add(order);


        if (options.Count > 1 && TryGet(state.Id, out var previous)) options.Remove(previous);
        int id = 0;
        if (options.Count != 0)
        {
            var random = new Random(unchecked(context.Seed + context.Day * 7919));
            id = options[random.Next(options.Count)].Id;
        }
        return new State(id, context.Day, state.CompletedDay, false);
    }

    internal bool TryAccept(State state, int day, bool hasRoom, out State result)
    {
        result = state;
        if (state.Accepted || state.CompletedDay == day || !hasRoom || !byId.ContainsKey(state.Id)) return false;
        result = new State(state.Id, state.OfferDay, state.CompletedDay, true);
        return true;
    }

    internal bool CanDeliver(State state, int day, bool hasRoom, Func<Resource, int> stock)
    {
        return state.Accepted && state.CompletedDay != day && hasRoom &&
            TryGet(state.Id, out var order) && HasStock(order, stock);
    }

    internal bool TryDeliver(State state, int day, bool hasRoom, Func<Resource, int> stock, out State result, out Order order)
    {
        result = state;
        order = null;
        if (!CanDeliver(state, day, hasRoom, stock)) return false;

        order = byId[state.Id];
        result = new State(state.Id, state.OfferDay, day, false);
        return true;
    }

    private static bool HasStock(Order order, Func<Resource, int> stock)
    {
        foreach (var cost in order.Costs)
            if (stock(cost.Resource) < cost.Amount) return false;
        return true;
    }
}
