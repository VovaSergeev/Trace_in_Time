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
            ("Дом поселения" or "Рыбацкий причал" or "Рыбацкий промысел" or "Лесопилка" or "Пильня" or "Мастерская" or "Склад" or "Площадка склада" or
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
        var extra = ExtraBuildingAt(Shore, cell);
        if (extra != Building.None) return extra;
        if (Shore.houses.Contains(cell)) return Building.House;
        if (cell == FisheryWorksCell) return Building.FisheryWorks;
        if (Shore.hasMill && cell == Shore.millCell) return Building.Mill;
        if (cell == LoggingCampCell) return Building.LoggingCamp;
        if (cell == CraftWorkshopCell) return Building.CraftWorkshop;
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

    string DemolitionBlockReason(Building building, Cargo cargo, int refund, int stone)
    {
        if (building == Building.House && (Residents > Beds - Balance.BedsPerHouse ||
            Shore.families > 1 + 2 * (Shore.houses.Count - 1)))
            return "Сначала обеспечьте жителей местом в других домах.";
        if (building == Building.Warehouse && Shore.shipments.Count != 0)
            return "Сначала дождитесь доставки грузов.";
        int capacity = StockLimit - (building == Building.Warehouse ? WarehouseCapacity : 0);
        if (building == Building.Warehouse && Enum.GetValues(typeof(Cargo)).Cast<Cargo>().Any(r => StockBalance(r) > capacity))
            return "Сначала освободите место на оставшихся складах.";
        if ((refund > 0 && StockBalance(cargo) + Shore.morningCargo[(int)cargo] > capacity - refund) ||
            (stone > 0 && SpaceForNewStock(Cargo.Stone) < stone))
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
        int stone = BuildingStoneCost(building) / 2;
        int trace = DemolitionTrace(building);
        string blocked = DemolitionBlockReason(building,cargo,refund,stone);
        modal = true;
        worldClick.Cancel();
        panel.Show("Снос постройки",$"Вернётся половина стоимости: {refund} {(boards ? "дос." : "бр.")}." +
            (stone > 0 ? $"\nВернётся камень: {stone}." : "") +
            (trace > 0 ? $"\nСлед уменьшится на {trace}." : "") +
            (blocked == null ? "" : "\n" + blocked),true);
        panel.Action("Снести",() => Demolish(cell,building)).interactable = blocked == null;
        panel.Action("Отмена",ShowShore);
    }

    int DemolitionTrace(Building building)
    {
        int recorded = Shore.traceCharges?.Find(item => item.building == (int)building).amount ?? 0;
        return Mathf.Min(progress.trace, BuildingTrace(building), recorded);
    }

    void Demolish(int cell, Building building)
    {
        if (RemovableBuilding(cell) != building) return;
        var (cost, boards, _) = BuildingOffer(building);
        Cargo cargo = boards ? Cargo.Boards : Cargo.Logs;
        int refund = cost / 2;
        int stone = BuildingStoneCost(building) / 2;
        if (DemolitionBlockReason(building,cargo,refund,stone) != null) { ShowDemolition(cell); return; }

        bool extra = ExtraBuildingAt(Shore, cell) != Building.None;
        if (building == Building.Flax)
        {
            if (WorksiteCrew(WorkerRole.Flax, cell) > 0) AdjustSiteCrew(WorkerRole.Flax, cell, -1);
            Shore.ripeFlax.Remove(cell);
        }
        if (building == Building.Quarry && WorksiteCrew(WorkerRole.Quarry, cell) > 0)
            AdjustSiteCrew(WorkerRole.Quarry, cell, -1);
        if (building == Building.LoggingCamp && LoggingCrewAt(cell) > 0)
            ChangeLoggingCrew(cell, -LoggingCrewAt(cell));
        if (building == Building.Mill) RemoveMillShift(cell);
        if (extra)
            Shore.facilities.RemoveAll(site => site.cell == cell);
        else switch (building)
        {
            case Building.House: Shore.houses.Remove(cell); break;
            case Building.FisheryWorks: Shore.fisheryWorksSitePlusOne = TakeExtraFacility(building) + 1; break;
            case Building.CraftWorkshop:
                Shore.craftWorkshopSitePlusOne = TakeExtraFacility(building) + 1;
                break;
            case Building.LoggingCamp:
                Shore.loggingCampSitePlusOne = TakeExtraFacility(building) + 1;
                break;
            case Building.Mill:
                int mill = TakeExtraFacility(building);
                Shore.millCell = System.Math.Max(0, mill);
                if (mill < 0)
                {
                    Shore.hasMill = Shore.millStaffed = false;
                    Shore.sawyers = 0;
                    Shore.millSeconds = 0f;
                }
                break;
            case Building.Warehouse:
                Shore.extraWarehouses.Remove(cell);
                RemoveWarehouseStocks(cell);
                break;
            case Building.Flax:
                Shore.flaxSite = TakeExtraFacility(building) + 1;
                if (Shore.flaxSite == 0)
                {
                    Shore.flaxWorkers = 0;
                    Shore.flaxSeconds = 0f;
                }
                break;
            case Building.Planks:
                plankCells.Remove(cell);
                Shore.planks.Remove(cell);
                break;
            case Building.Quarry:
                int cliff = Shore.quarryFields.First(site => site.cell == cell).cliff;
                Shore.quarryFields.RemoveAll(site => site.cell == cell);
                if (!Shore.quarryFields.Any(site => site.cliff == cliff)) Shore.quarrySites.Remove(cliff);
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
        int trace = DemolitionTrace(building);
        if (trace > 0)
        {
            int index = Shore.traceCharges.FindIndex(item => item.building == (int)building);
            var charge = Shore.traceCharges[index];
            charge.amount -= trace;
            if (charge.amount == 0) Shore.traceCharges.RemoveAt(index);
            else Shore.traceCharges[index] = charge;
            progress.trace -= trace;
        }
        Unload(cargo, refund);
        if (stone > 0) Unload(Cargo.Stone, stone);
        AudioManager.Removal();
        if (building == Building.LoggingCamp) RefreshLoggingCoverage();
        if (building == Building.FisheryWorks) Shore.anglers = Mathf.Min(Shore.anglers, FishingCapacity);
        Save();
        ShowShore();
    }
}
