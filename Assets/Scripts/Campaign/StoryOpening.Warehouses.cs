
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static StoryProgress;

public sealed partial class StoryOpening
{
    static readonly int CargoCount = Enum.GetValues(typeof(Cargo)).Length;

    void RestoreWarehouseStocks()
    {
        Shore.morningCargo ??= new int[CargoCount];
        if (!Shore.singleTribeLayout) return;
        bool migrate = Shore.warehouseStocks == null;
        Shore.warehouseStocks ??= new List<WarehouseStock>();
        SyncWarehouseTotals();
        var oldMorning = (int[])Shore.morningCargo.Clone();
        RefreshCargoInTransit();
        if (!migrate) return;

        if (HasStartingWarehouse)
            for (int i = 0; i < oldMorning.Length; i++)
                if (oldMorning[i] > 0)
                    AddShipment((Cargo)i, oldMorning[i], new List<int> { warehouseCell });
        saveAfterRestore = true;
    }

    WarehouseStock StoreAt(int cell)
    {
        var slot = Shore.warehouseStocks.FirstOrDefault(store => store.cell == cell);
        if (slot != null) return slot;
        slot = new WarehouseStock { cell = cell, amounts = new int[CargoCount] };
        Shore.warehouseStocks.Add(slot);
        return slot;
    }

    IEnumerable<int> WarehousesByDistance(int origin)
    {
        if (!HasStartingWarehouse) return Enumerable.Empty<int>();
        if (origin < 0 || !distance.ContainsKey(origin)) origin = warehouseCell;
        var from = world.CellPosition(origin);
        return Shore.extraWarehouses.Prepend(warehouseCell)
            .OrderBy(cell => (world.CellPosition(cell) - from).sqrMagnitude).ThenBy(cell => cell);
    }

    void SyncWarehouseTotals()
    {
        if (!HasStartingWarehouse || Shore.warehouseStocks == null) return;
        foreach (int cell in Shore.extraWarehouses.Prepend(warehouseCell)) StoreAt(cell);
        for (int i = 0; i < CargoCount; i++)
        {
            int delta = StockBalance((Cargo)i) - Shore.warehouseStocks.Sum(slot => slot.amounts[i]);
            if (delta == 0) continue;
            foreach (int cell in WarehousesByDistance(warehouseCell))
            {
                var slot = StoreAt(cell);
                if (delta < 0)
                {
                    int taken = Mathf.Min(slot.amounts[i], -delta);
                    slot.amounts[i] -= taken;
                    delta += taken;
                }
                else
                {
                    int stored = Mathf.Min(delta, Mathf.Max(0, WarehouseCapacity - slot.amounts[i]));
                    slot.amounts[i] += stored;
                    delta -= stored;
                }
                if (delta == 0) break;
            }
            if (delta > 0) StoreAt(warehouseCell).amounts[i] += delta;
        }
    }

    int SpaceForNewStock(Cargo cargo) => Mathf.Max(0, StockLimit - StockBalance(cargo) -
        (Shore.singleTribeLayout ? Shore.morningCargo[(int)cargo] : 0));

    int WarehousePending(int cell, Cargo cargo) => Shore.shipments
        .Where(job => !job.awaitingRoute && job.cargo == cargo && job.route[^1] == cell)
        .Sum(job => job.amount);

    int PutIntoWarehouse(Cargo cargo, int amount, int cell)
    {
        var slot = StoreAt(cell);
        int i = (int)cargo;
        int accepted = Mathf.Min(Mathf.Max(0, amount), Mathf.Max(0, WarehouseCapacity - slot.amounts[i]));
        slot.amounts[i] += accepted;
        StockBalance(cargo) += accepted;
        return accepted;
    }

    void RefreshCargoInTransit()
    {
        Array.Clear(Shore.morningCargo, 0, Shore.morningCargo.Length);
        foreach (var job in Shore.shipments) Shore.morningCargo[(int)job.cargo] += job.amount;
    }

    void AddShipment(Cargo cargo, int amount, List<int> route)
    {
        var job = new Shipment { cargo = cargo, amount = amount, route = route };
        Shore.shipments.Add(job);
        Shore.morningCargo[(int)cargo] += amount;
        UpdateCarrier(job);
    }

    int QueueDelivery(Cargo cargo, int source, int amount, bool full = false)
    {
        if (amount <= 0 || !HasStartingWarehouse) return 0;
        if (!distance.ContainsKey(source)) source = warehouseCell;
        var spaces = Shore.extraWarehouses.Prepend(warehouseCell).ToDictionary(cell => cell,
            cell => Mathf.Max(0, WarehouseCapacity - StoreAt(cell).amounts[(int)cargo] - WarehousePending(cell, cargo)));
        if (full && spaces.Values.Sum() < amount) return 0;
        int left = amount;
        while (left > 0)
        {
            var route = HexRouteSearch.FindLowestCost(source, world.Neighbors, distance.ContainsKey,
                cell => spaces.TryGetValue(cell, out int space) && space > 0, TravelTime, out _);
            if (route == null) break;
            int cell = route[^1];
            int portion = Mathf.Min(left, spaces[cell]);
            spaces[cell] -= portion;
            left -= portion;
            AddShipment(cargo, portion, route);
        }
        return amount - left;
    }

    void AdvanceDeliveries(float elapsed)
    {
        foreach (var job in Shore.shipments)
            if (!job.awaitingRoute && !job.AtWarehouse)
            {
                AdvanceShipment(job, elapsed);
                UpdateCarrier(job);
            }
    }

    void RemoveWarehouseStocks(int cell)
    {
        if (!Shore.singleTribeLayout) return;
        Shore.warehouseStocks.RemoveAll(slot => slot.cell == cell);
        SyncWarehouseTotals();
    }
}

