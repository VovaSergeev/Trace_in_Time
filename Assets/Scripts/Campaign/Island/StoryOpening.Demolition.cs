using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static StoryProgress;

public sealed partial class StoryOpening
{
    readonly Dictionary<int,List<GameObject>> removableVisuals = new();

    void TrackRemovableVisual(GameObject item, int cell, string label)
    {
        if (Shore?.singleTribeLayout != true || label is not
            ("Дом поселения" or "Рыбацкая верфь" or "Лесопилка" or "Склад" or "Площадка склада" or
             "Стена амбара" or "Скат крыши" or "Ящик склада" or "Льняной двор" or "Грядка льна" or
             "Цветущий лён" or "Дощатый настил" or "Каменоломня" or "Настил каменоломни")) return;

        if (!removableVisuals.TryGetValue(cell,out var visuals))
            removableVisuals[cell] = visuals = new List<GameObject>();
        visuals.Add(item);
    }

    Building RemovableBuilding(int cell)
    {
        if (Shore?.singleTribeLayout != true || !IsExplored(cell) || !distance.ContainsKey(cell))
            return Building.None;
        if (Shore.houses.Contains(cell)) return Building.House;
        if (cell == FisheryWorksCell) return Building.FisheryWorks;
        if (Shore.hasMill && cell == Shore.millCell) return Building.Mill;
        if (Shore.extraWarehouses.Contains(cell)) return Building.Warehouse;
        if (Shore.flaxSite == cell + 1) return Building.Flax;
        if (plankCells.Contains(cell)) return Building.Planks;
        if (HasQuarryField(cell)) return Building.Quarry;
        return Building.None;
    }

    void AddDemolitionAction(int cell)
    {
        if (RemovableBuilding(cell) != Building.None) panel.Action("Снести",() => ShowDemolition(cell));
    }

    string DemolitionBlockReason(Building building, Cargo cargo, int refund)
    {
        if (building == Building.House && (Residents > Beds - Balance.BedsPerHouse ||
            Shore.families > 1 + 2 * (Shore.houses.Count - 1)))
            return "Сначала обеспечьте жителей местом в других домах.";
        if (building == Building.Warehouse && Shore.shipments.Count != 0)
            return "Сначала дождитесь доставки грузов.";
        int capacity = StockLimit - (building == Building.Warehouse ? WarehouseCapacity : 0);
        if (building == Building.Warehouse && Enum.GetValues(typeof(Cargo)).Cast<Cargo>().Any(r => StockBalance(r) > capacity))
            return "Сначала освободите место на оставшихся складах.";
        if (refund > 0 && StockBalance(cargo) > capacity - refund)
            return "На складе нет места для возвращаемых материалов.";
        return null;
    }

    void ShowDemolition(int cell)
    {
        Building building = RemovableBuilding(cell);
        if (building == Building.None) return;
        var (cost, boards, _) = BuildingOffer(building);
        Cargo cargo = boards ? Cargo.Boards : Cargo.Logs;
        int refund = cost / 2;
        string blocked = DemolitionBlockReason(building,cargo,refund);
        modal = true;
        worldClick.Cancel();
        panel.Show("Снос постройки",$"Вернётся половина стоимости: {refund} {(boards ? "дос." : "бр.")}." +
            (blocked == null ? "" : "\n" + blocked),true);
        panel.Action("Снести",() => Demolish(cell,building)).interactable = blocked == null;
        panel.Action("Отмена",ShowShore);
    }

    void Demolish(int cell, Building building)
    {
        if (RemovableBuilding(cell) != building) return;
        var (cost, boards, _) = BuildingOffer(building);
        Cargo cargo = boards ? Cargo.Boards : Cargo.Logs;
        int refund = cost / 2;
        if (DemolitionBlockReason(building,cargo,refund) != null) { ShowDemolition(cell); return; }

        switch (building)
        {
            case Building.House: Shore.houses.Remove(cell); break;
            case Building.FisheryWorks: Shore.fisheryWorksSitePlusOne = 0; break;
            case Building.Mill:
                Shore.hasMill = Shore.millStaffed = false;
                Shore.sawyers = Shore.millCell = 0;
                Shore.millSeconds = 0f;
                break;
            case Building.Warehouse: Shore.extraWarehouses.Remove(cell); break;
            case Building.Flax:
                Shore.flaxSite = Shore.flaxWorkers = 0;
                Shore.flaxSeconds = 0f;
                break;
            case Building.Planks:
                plankCells.Remove(cell);
                Shore.planks.Remove(cell);
                break;
            case Building.Quarry:
                int cliff = Shore.quarryFields.First(site => site.cell == cell).cliff;
                Shore.quarryFields.RemoveAll(site => site.cell == cell);
                Shore.quarrySites.Remove(cliff);
                Shore.quarryWorkers = Mathf.Min(Shore.quarryWorkers,Shore.quarrySites.Count);
                if (Shore.quarrySites.Count == 0) Shore.quarrySeconds = 0f;
                break;
        }

        if (removableVisuals.Remove(cell,out var visuals))
            foreach (var item in visuals)
                if (item != null)
                {
                    item.SetActive(false);
                    Destroy(item);
                }
        StockBalance(cargo) += refund;
        AudioManager.Removal();
        Save();
        ShowShore();
    }
}
