using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static StoryProgress;

public sealed partial class StoryOpening
{
    readonly Dictionary<Shipment, Transform> carriers = new Dictionary<Shipment, Transform>();
    HashSet<int> plankCells;
    int warehouseCell;
    int WarehouseCapacity => Balance.WarehouseCapacity;
    int WarehouseCost => Balance.WarehouseLogs;
    bool HasStartingWarehouse => !Shore.singleTribeLayout || Shore.step >= ShoreStep.Crew;
    int StockLimit => HasStartingWarehouse ? WarehouseCapacity * (1 + Shore.extraWarehouses.Count) : 0;

    bool IsWarehouse(int cell) => HasStartingWarehouse && (cell == warehouseCell || Shore.extraWarehouses.Contains(cell));
    float CarrySpeed => Balance.CarrySpeed;
    [SerializeField] private LineRenderer routePreview;
    int previewDestination = -1;
    string routeHint = "";

    void RestoreTransport()
    {
        warehouseCell = ResolveWarehouseSite(Shore);
        Shore.warehouseSite = warehouseCell + 1;

        Shore.extraWarehouses ??= new List<int>();
        if (HasStartingWarehouse) DrawWarehouse(warehouseCell);
        foreach (int cell in Shore.extraWarehouses) DrawWarehouse(cell);

        Shore.shipments ??= new List<Shipment>();
        Shore.trails ??= new List<long>();
        Shore.planks ??= new List<int>();
        plankCells = new HashSet<int>(Shore.planks);
        foreach (int cell in plankCells) DrawPlanks(cell);
        foreach (var shipment in Shore.shipments) UpdateCarrier(shipment);
        RestoreWarehouseStocks();
        routePreview.startWidth = routePreview.endWidth = world.HexSize * .045f;
        routePreview.enabled = false;
        previewDestination = -1;
    }

    void DrawWarehouse(int cell)
    {
        if (CreateCampaignVisual(warehouseModel, "Склад", cell) != null) return;

        Piece("Площадка склада", cell, PrimitiveType.Cube, new Color(.59f,.45f,.30f), 1.08f,.09f);
        for (int side = -1; side <= 1; side += 2)
        {
            var wall = Piece("Стена амбара", cell, PrimitiveType.Cube, new Color(.54f,.34f,.19f), 1f,.48f);
            wall.localScale = new Vector3(.09f,.48f,.72f) * world.HexSize;
            wall.position += new Vector3(.45f * side,.08f,0) * world.HexSize;
            var roof = Piece("Скат крыши", cell, PrimitiveType.Cube, new Color(.42f,.20f,.13f),1f,.09f);
            roof.localScale = new Vector3(.62f,.09f,.95f) * world.HexSize;
            roof.position = world.CellPosition(cell) + new Vector3(side * .26f,.67f,0) * world.HexSize;
            roof.rotation = Quaternion.Euler(0,0,-side * 24f);
        }
        for (int i = 0; i < 3; i++)
        {
            var crate = Piece("Ящик склада", cell, PrimitiveType.Cube, new Color(.48f,.29f,.16f), .24f,.27f);
            crate.position += world.HexSize * new Vector3((i - 1) * .27f, .09f, -.38f + i % 2 * .15f);
        }
    }

    int ResolveWarehouseSite(ShoreState state, int reservedCell = -1)
    {
        if (state.warehouseSite > 0) return state.warehouseSite - 1;
        int port = state.portSitePlusOne > 0 ? state.portSitePlusOne - 1 : fishingSite >= 0 ? fishingSite : beach;
        int home = state.firstHouseSitePlusOne > 0 ? state.firstHouseSitePlusOne - 1 : grove;

        bool Available(int cell) => cell != reservedCell && cell != village && cell != grove
            && cell + 1 != state.reedSite && cell + 1 != state.oakSite
            && (state.step < ShoreStep.Angler || cell != port) && (state.step < ShoreStep.Settled || cell != home)
            && state.houses?.Contains(cell) != true && state.woodQueue?.Contains(cell) != true
            && state.extraWarehouses?.Contains(cell) != true && ExtraBuildingAt(state, cell) == Building.None && cell + 1 != state.loggingCampSitePlusOne && cell + 1 != state.craftWorkshopSitePlusOne && (!state.hasMill || cell != state.millCell);

        if (Available(beach)) return beach;
        return distance.Keys.Where(Available)
            .OrderBy(c => world.GetTile(c % world.Width, c / world.Width).type == HexTileType.Sand ? 0 : 1)
            .ThenBy(c => distance[c]).ThenBy(c => c).DefaultIfEmpty(-1).First();
    }

    bool ValidTransport(ShoreState state)
    {
        if (state.warehouseSite < 0 || (state.warehouseSite > 0 && !distance.ContainsKey(state.warehouseSite - 1))) return false;
        if (state.extraWarehouses != null && (state.extraWarehouses.Count != state.extraWarehouses.Distinct().Count()
            || state.extraWarehouses.Contains(state.warehouseSite - 1) || !state.extraWarehouses.All(distance.ContainsKey))) return false;
        if (state.planks != null && !state.planks.All(distance.ContainsKey)) return false;
        if (state.trails != null && !state.trails.All(key => distance.ContainsKey((int)(key >> 32))
            && distance.ContainsKey(unchecked((int)key)) && world.Neighbors((int)(key >> 32)).Contains(unchecked((int)key)))) return false;
        if (state.warehouseStocks != null &&
            (state.warehouseStocks.Any(slot => slot == null || slot.amounts?.Length != CargoCount ||
                slot.amounts.Any(amount => amount < 0) ||
                slot.cell != state.warehouseSite - 1 && state.extraWarehouses?.Contains(slot.cell) != true) ||
             state.warehouseStocks.Select(slot => slot.cell).Distinct().Count() != state.warehouseStocks.Count))
            return false;
        return state.shipments == null || state.shipments.All(s => s != null && s.amount > 0
            && Enum.IsDefined(typeof(Cargo), s.cargo) && s.route != null && s.route.Count >= 1
            && (s.awaitingRoute
                ? s.route.Count == 1 && s.edge == 0 && s.walked == 0f
                : s.route.Last() == state.warehouseSite - 1 || state.extraWarehouses?.Contains(s.route.Last()) == true)
            && s.edge >= 0 && s.edge < s.route.Count && s.walked >= 0 && s.walked < 1
            && s.route.All(distance.ContainsKey)
            && s.route.Zip(s.route.Skip(1), (from, to) => world.Neighbors(from).Contains(to)).All(link => link));
    }

    float RoadSpeed(int from, int to)
    {
        if (plankCells.Contains(from) || plankCells.Contains(to)) return Balance.PlankSpeedMultiplier;
        return 1f;
    }

    float TravelTime(int from, int to) =>
        Vector3.Distance(world.CellPosition(from), world.CellPosition(to)) / (CarrySpeed * world.HexSize * RoadSpeed(from, to));

    List<int> RouteToWarehouse(int source, out float duration)
        => HexRouteSearch.FindLowestCost(source, world.Neighbors, distance.ContainsKey,
            IsWarehouse, TravelTime, out duration);

    void SiteNotice(int cell,string message,string icon,bool arrival=false)
    {
        RecordDayEvent(message);
        if (panel != null) panel.MapNotice(view,world.CellPosition(cell) + Vector3.up * world.HexSize * .45f,message,icon,arrival);
    }

    void CargoNotice(int cell,Cargo cargo,int amount,bool arrival)
    {
        if (amount <= 0) return;
        var (name,icon) = cargo switch
        {
            Cargo.Logs => ("Брёвна","Logs"), Cargo.Boards => ("Доски","Boards"),
            Cargo.Fish => ("Рыба","Fish"), Cargo.Flax => ("Лён","Flax"),
            Cargo.Rope => ("Канаты","Rope"), Cargo.Canvas => ("Парусина","Canvas"),
            Cargo.Stone => ("Камень","Stone"), Cargo.Resin => ("Смола","Resin"), _ => ("Груз","Warehouse")
        };
        SiteNotice(cell,arrival ? $"На склад: +{amount}" : $"{name} +{amount}",icon,arrival);
    }

    int ForecastWorkerYield(Cargo cargo, int amount)
    {
        if (amount <= 0 || !LowWorkerHappiness) return amount;
        return (Balance.LowHappinessYieldNumerator * amount + DeliveryYieldRemainder((int)cargo)) /
            Balance.LowHappinessYieldDenominator;
    }

    bool QueueWorkerBatch(Cargo cargo, int source, int amount)
    {
        int promised = ForecastWorkerYield(cargo, amount);
        if (promised > 0 && QueueDelivery(cargo, source, promised, true) != promised) return false;
        if (LowWorkerHappiness)
            SaveYieldRemainder(cargo, amount);
        return true;
    }

    void SaveYieldRemainder(Cargo cargo, int amount)
    {
        Shore.yieldRemainders ??= new int[Enum.GetValues(typeof(Cargo)).Length];
        if (Shore.yieldRemainders.Length == 0) Shore.yieldRemainders = new int[Enum.GetValues(typeof(Cargo)).Length];
        int index = (int)cargo;
        int scaled = Balance.LowHappinessYieldNumerator * amount + DeliveryYieldRemainder(index);
        Shore.yieldRemainders[index] = scaled % Balance.LowHappinessYieldDenominator;
    }

    bool SendCargo(Cargo cargo, int source, int amount)
    {
        if (amount <= 0) return false;
        if (Shore.singleTribeLayout && LowWorkerHappiness)
        {
            int adjusted = ForecastWorkerYield(cargo, amount);
            SaveYieldRemainder(cargo, amount);
            amount = adjusted;
            if (amount == 0) return false;
        }
        if (Shore.singleTribeLayout) return QueueDelivery(cargo, source, amount) > 0;
        var route = RouteToWarehouse(source, out _);
        if (route == null && !distance.ContainsKey(source))
            throw new InvalidOperationException("Источник груза вне дорожной сети острова.");
        CargoNotice(source,cargo,amount,false);
        if (route?.Count == 1)
        {
            int delivered = Unload(cargo, amount);
            CargoNotice(source, cargo, delivered, true);
            if (delivered > 0) AudioManager.ResourceGain();
            amount -= delivered;
            if (amount == 0) return true;
        }
        var shipment = new Shipment
        {
            cargo = cargo,
            amount = amount,
            awaitingRoute = route == null,
            route = route ?? new List<int> { source }
        };
        Shore.shipments.Add(shipment);
        UpdateCarrier(shipment);
        return true;
    }

    bool TickShipments(float elapsed, bool completeStoneAtDawn = false)
    {
        bool deliveredCargo = false;
        for (int i = 0; i < Shore.shipments.Count;)
        {
            var shipment = Shore.shipments[i];
            if (shipment.awaitingRoute)
            {
                var found = RouteToWarehouse(shipment.route[0], out _);
                if (found == null) { i++; continue; }
                shipment.route = found;
                shipment.awaitingRoute = false;
            }

            float travelBudget = completeStoneAtDawn && shipment.cargo == Cargo.Stone ? float.PositiveInfinity : elapsed;
            AdvanceShipment(shipment, travelBudget);
            var route = shipment.route;
            UpdateCarrier(shipment);
            if (!shipment.AtWarehouse) { i++; continue; }

            int delivered = Shore.singleTribeLayout ? PutIntoWarehouse(shipment.cargo, shipment.amount, route[^1])
                : Unload(shipment.cargo, shipment.amount);
            if (Shore.singleTribeLayout) Shore.morningCargo[(int)shipment.cargo] -= delivered;
            CargoNotice(route[route.Count-1],shipment.cargo,delivered,true);
            deliveredCargo |= delivered > 0;
            shipment.amount -= delivered;
            if (shipment.amount > 0) { i++; continue; }

            Destroy(carriers[shipment].gameObject);
            carriers.Remove(shipment);
            Shore.shipments.RemoveAt(i);
        }
        return deliveredCargo;
    }

    void AdvanceShipment(Shipment shipment, float remainingTime)
    {
        var route = shipment.route;
        while (shipment.edge + 1 < route.Count && remainingTime > 0f)
        {
            int from = route[shipment.edge];
            int to = route[shipment.edge + 1];
            float segmentTime = TravelTime(from, to);
            float timeToNextCell = (1f - shipment.walked) * segmentTime;
            if (remainingTime < timeToNextCell)
            {
                shipment.walked = Mathf.Min(.999999f, shipment.walked + remainingTime / segmentTime);
                return;
            }

            remainingTime -= timeToNextCell;
            shipment.edge++;
            shipment.walked = 0f;
        }
    }

    ref int StockBalance(Cargo cargo)
    {
        switch (cargo)
        {
            case Cargo.Logs: return ref progress.wood;
            case Cargo.Fish: return ref progress.food;
            case Cargo.Boards: return ref progress.boards;
            case Cargo.Flax: return ref Shore.flax;
            case Cargo.Rope: return ref Shore.rope;
            case Cargo.Canvas: return ref Shore.canvas;
            case Cargo.Resin: return ref Shore.resin;
            case Cargo.Stone: return ref Shore.blocks;
            default: throw new ArgumentOutOfRangeException(nameof(cargo));
        }
    }

    bool TrySpendStock(Cargo cargo, int amount, int site = -1)
    {
        ref int stored = ref StockBalance(cargo);
        if (amount < 0 || stored < amount) return false;
        if (Shore.singleTribeLayout)
        {
            SyncWarehouseTotals();
            int left = amount;
            foreach (int cell in WarehousesByDistance(site >= 0 ? site : progress.cell))
            {
                var stock = StoreAt(cell).amounts;
                int taken = Mathf.Min(left, stock[(int)cargo]);
                stock[(int)cargo] -= taken;
                left -= taken;
                if (left == 0) break;
            }
        }
        stored -= amount;
        return true;
    }

    int Unload(Cargo cargo, int amount)
    {
        ref int stored = ref StockBalance(cargo);
        int accepted = 0;
        if (Shore.singleTribeLayout)
        {
            SyncWarehouseTotals();
            foreach (int cell in WarehousesByDistance(progress.cell))
            {
                int free = WarehouseCapacity - StoreAt(cell).amounts[(int)cargo] - WarehousePending(cell, cargo);
                accepted += PutIntoWarehouse(cargo, Mathf.Min(amount - accepted, free), cell);
                if (accepted == amount) break;
            }
        }
        else
        {
            accepted = Mathf.Min(Mathf.Max(0, amount), Mathf.Max(0, StockLimit - stored));
            stored += accepted;
        }
        if (accepted > 0 && Shore.singleTribeLayout && HoursLeft > 0 && !restoring)
            CurrentDaySummary().gathered[(int)cargo] += accepted;
        return accepted;
    }

    void UpdateCarrier(Shipment shipment)
    {
        if (!carriers.TryGetValue(shipment, out var person))
        {
            person = CreateCampaignVisual(cargoModel, "Груз", shipment.route[0]) ??
                Piece("Груз", shipment.route[0], PrimitiveType.Cube,
                shipment.cargo == Cargo.Fish ? new Color(.40f,.75f,.86f) : new Color(.41f,.23f,.10f), .13f,.14f);
            carriers.Add(shipment, person);
        }
        int next = Mathf.Min(shipment.edge + 1, shipment.route.Count - 1);
        var from = world.CellPosition(shipment.route[shipment.edge]);
        var to = world.CellPosition(shipment.route[next]);
        person.position = Vector3.Lerp(from, to, shipment.walked) +
            Vector3.up * world.HexSize * .07f;
        if (from != to) person.rotation = Quaternion.LookRotation(to - from);
    }

    Quaternion PlankRotation(int cell)
    {
        var route = RouteToWarehouse(cell, out _);
        return route != null && route.Count > 1
            ? Quaternion.LookRotation(world.CellPosition(route[1]) - world.CellPosition(cell)) : Quaternion.identity;
    }

    void DrawPlanks(int cell)
    {
        Quaternion rotation = PlankRotation(cell);
        Vector3 forward = rotation * Vector3.forward;
        var art = CreateCampaignVisual(plankPathModel, "Дощатый настил", cell);
        if (art != null)
        {
            art.rotation = rotation;
            return;
        }

        for (int i = -3; i <= 3; i++)
        {
            var plank = Piece("Дощатый настил", cell, PrimitiveType.Cube, i % 2 == 0
                ? new Color(.74f,.54f,.33f) : new Color(.62f,.43f,.25f), .40f,.045f);
            plank.localScale = world.HexSize * new Vector3(.40f,.045f,.20f);
            plank.SetPositionAndRotation(world.CellPosition(cell) + world.HexSize * (Vector3.up * .047f + forward * (i * .204f)),
                rotation);
        }
    }

    bool CargoWaiting(Cargo cargo) => Shore.shipments.Any(s => s.cargo == cargo && (s.AtWarehouse || s.awaitingRoute));

    string CargoStatus()
    {
        if (Shore.shipments == null || Shore.shipments.Count == 0) return "";
        int logs = 0, fish = 0, boards = 0, flax = 0, ropes = 0, fabric = 0, resin = 0, stone = 0;
        foreach (var s in Shore.shipments)
            switch (s.cargo)
            {
                case Cargo.Logs: logs += s.amount; break;
                case Cargo.Fish: fish += s.amount; break;
                case Cargo.Boards: boards += s.amount; break;
                case Cargo.Flax: flax += s.amount; break;
                case Cargo.Rope: ropes += s.amount; break;
                case Cargo.Canvas: fabric += s.amount; break;
                case Cargo.Stone: stone += s.amount; break;
                case Cargo.Resin: resin += s.amount; break;
            }
        int waiting = Shore.shipments.Count(s => s.AtWarehouse);
        int unrouted = Shore.shipments.Count(s => s.awaitingRoute);
        string queue = (waiting > 0 ? $" · ждут разгрузки: {waiting}" : "")
            + (unrouted > 0 ? $" · ждут маршрут: {unrouted}" : "");
        return $"\nГруз к складам · брёвна {logs}, рыба {fish}, доски {boards}" + (flax + ropes + fabric > 0 ? $" · лён {flax}, канаты {ropes}, парусина {fabric}" : "") + (resin > 0 ? $" · смола {resin}" : "") + (stone > 0 ? $" · камень {stone}" : "") + queue;
    }

    void PreviewWarehouseRoute(int cell)
    {
        if (previewDestination == cell) return;
        previewDestination = cell;
        var route = cell >= 0 ? RouteToWarehouse(cell, out _) : null;
        routePreview.enabled = route != null && route.Count > 1;
        routeHint = "";
        if (!routePreview.enabled) return;
        float duration = 0;
        routePreview.positionCount = route.Count;
        for (int i = 0; i < route.Count; i++)
        {
            routePreview.SetPosition(i, world.CellPosition(route[i]) + Vector3.up * world.HexSize * .10f);
            if (i > 0) duration += TravelTime(route[i - 1], route[i]);
        }
        routeHint = $"\nДо {WarehouseTitle(route[^1]).ToLowerInvariant()} · {duration:0.0} игровых с";
    }
}
