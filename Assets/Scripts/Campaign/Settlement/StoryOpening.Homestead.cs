using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static StoryProgress;

public sealed partial class StoryOpening
{
    int HouseCost => Balance.HouseLogs;
    int LogsPerPlot => Balance.LogsPerPlot;
    float SecondsPerPlot => Balance.SecondsPerPlot;
    string homesteadNotice;

    int Residents => ResidentCount(Shore);
    int ResidentCount(ShoreState state) => state.step < ShoreStep.Crew ? 0 : Balance.InitialResidents + Balance.FamilySize * state.families + state.questRecruits - state.departed
        + (state.reedAlliance ? 1 : 0) + (state.oakAlliance ? 1 : 0);
    int Beds => HasFirstShoreHouse ? Balance.BedsPerHouse * (1 + Shore.houses.Count) : 0;
    int Cutters => Shore.loggers;
    long FreeWorkers => ResidentCount(Shore) - AssignedWorkers(Shore);
    enum WorkerRole { Logging, Fishing, Sawing, Flax, Quarry, Resin }

    static int WorkerCount(ShoreState state, WorkerRole role) => role switch
    {
        WorkerRole.Logging => state.loggers,
        WorkerRole.Fishing => state.anglers,
        WorkerRole.Sawing => state.sawyers,
        WorkerRole.Flax => state.flaxWorkers,
        WorkerRole.Quarry => state.quarryWorkers,
        WorkerRole.Resin => state.resinWorkers,
        _ => 0
    };

    static long AssignedWorkers(ShoreState state) =>
        (long)state.loggers + state.anglers + state.sawyers + state.flaxWorkers + state.quarryWorkers + state.resinWorkers;

    static bool CanStaffRole(ShoreState state, WorkerRole role) => role switch
    {
        WorkerRole.Logging => state.step >= ShoreStep.Crew,
        WorkerRole.Fishing => state.step >= (state.singleTribeLayout ? ShoreStep.Crew : ShoreStep.Angler),
        WorkerRole.Sawing => state.hasMill,
        WorkerRole.Flax => state.flaxSite > 0,
        WorkerRole.Quarry => state.singleTribeLayout && (state.quarryBuilt || state.quarrySites?.Count > 0),
        WorkerRole.Resin => state.singleTribeLayout && state.step == ShoreStep.Settled,
        _ => false
    };

    bool CanManageRole(WorkerRole role) => CanStaffRole(Shore, role);

    bool CanChangeWorkers(WorkerRole role, int delta) => CanManageRole(role)
        && (delta == 1 && FreeWorkers > 0 && (role != WorkerRole.Quarry || Shore.quarryWorkers < Shore.quarrySites.Count)
            && (role != WorkerRole.Resin || !Shore.villageDistrict || resinSites.Any(site => IsExplored(site) && ResinRemaining(site) > 0)) || delta == -1 && WorkerCount(Shore, role) > 0);

    void ChangeWorkers(WorkerRole role, int delta, string title, int cell = -1)
    {
        if (!CanChangeWorkers(role, delta))
            return;

        switch (role)
        {
            case WorkerRole.Logging: Shore.loggers += delta; break;
            case WorkerRole.Fishing: Shore.anglers += delta; break;
            case WorkerRole.Sawing: Shore.sawyers += delta; break;
            case WorkerRole.Flax: Shore.flaxWorkers += delta; break;
            case WorkerRole.Quarry: Shore.quarryWorkers += delta; break;
            case WorkerRole.Resin: Shore.resinWorkers += delta; break;
        }

        if (Shore.step == ShoreStep.Angler && Shore.anglers > 0)
        {
            AdvanceShore(ShoreStep.House);
            return;
        }

        PositionCrew();
        Save();
        if (cell >= 0)
        {
            ShowShore();
            OpenSite(cell);
        }
        else WorkerPanel(title);
    }

    void SelectShoreWorkplace(int cell, WorkerRole role, string title)
    {
        modal = false;
        inPersonalMenu = true;
        panel.MapActions(view,world.CellPosition(cell),title);
        DrawSelectionBoundary(new HashSet<int>{cell});
        MapCrew(cell,role,title);
        AddDemolitionAction(cell);
    }

    void MapCrew(int cell, WorkerRole role, string title)
    {
        if (!CanManageRole(role)) return;
        int count = WorkerCount(Shore,role);
        int? forecast = null;
        string resource = null;
        if (!Shore.singleTribeLayout || role is not (WorkerRole.Logging or WorkerRole.Fishing))
        {
            forecast = ForecastWorkerDelivery(role,out Cargo cargo);
            resource = CargoNames[(int)cargo];
        }
        panel.MapCrewRow(count,FreeWorkers,resource,forecast,CanChangeWorkers(role,-1),CanChangeWorkers(role,1),
            () => ChangeCrew(-1), () => ChangeCrew(1));

        void ChangeCrew(int delta)
        {
            if (delta > 0 && role == WorkerRole.Logging && Shore.step != ShoreStep.Crew &&
                AvailableForest(cell) && !Shore.woodQueue.Contains(cell)) Shore.woodQueue.Add(cell);
            ChangeWorkers(role,delta,title,cell);
        }
    }

    int ForecastWorkerDelivery(WorkerRole role, out Cargo cargo)
    {
        int count = WorkerCount(Shore,role);
        float work = HoursLeft * CampaignHourSeconds * count * (Shore.happiness < Balance.WorkHappinessThreshold ? Balance.LowHappinessWorkMultiplier : 1f);
        int output;
        switch (role)
        {
            case WorkerRole.Logging:
                cargo = Cargo.Logs;
                float cut = Shore.step == ShoreStep.Crew ? Shore.work : Shore.cuttingSeconds;
                if (Shore.step == ShoreStep.Crew)
                {
                    output = Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(LoggingWork,cut + work * LoggingWorkRate) / CampaignHourSeconds) -
                        Mathf.FloorToInt(cut / CampaignHourSeconds));
                    break;
                }
                int plots = distance.Keys.Count(c => AvailableForest(c) || Shore.woodQueue.Contains(c));
                output = Mathf.Max(0,Mathf.Min(plots * LogsPerPlot,Mathf.FloorToInt((cut + work * LoggingWorkRate) / CampaignHourSeconds)) - Mathf.FloorToInt(cut / CampaignHourSeconds));
                break;
            case WorkerRole.Fishing:
                cargo = Cargo.Fish;
                output = Mathf.FloorToInt((Shore.fishSeconds + work * FishingWorkRate) / CampaignHourSeconds) * FishingWorkYield;
                break;
            case WorkerRole.Sawing:
                cargo = Cargo.Boards;
                int cycles = Mathf.FloorToInt((Shore.millSeconds + work * (Shore.futureSaw ? Balance.FutureSawMultiplier : 1f)) / MillCycle);
                output = MillOutput * ProductionBatches(cycles, progress.wood - HouseCost, MillInput);
                break;
            case WorkerRole.Quarry:
                cargo = Cargo.Stone;
                output = Mathf.FloorToInt(Shore.quarrySeconds/QuarryWorkPerStone + work/QuarryCycle);
                break;
            default:
                cargo = Cargo.Resin;
                output = Mathf.FloorToInt((Shore.resinSeconds + work)/ResinCycle);
                if (Shore.villageDistrict) output = Mathf.Min(output,resinSites.Where(IsExplored).Sum(ResinRemaining));
                break;
        }
        int index = (int)cargo;
        int waiting = Shore.morningCargo[index];
        if (Shore.happiness < Balance.WorkHappinessThreshold) output = (Balance.LowHappinessYieldNumerator * output + (Shore.yieldRemainders?[index] ?? 0)) / Balance.LowHappinessYieldDenominator;
        if (Shore.singleTribeLayout && CargoWaiting(cargo)) output = 0;
        return Mathf.Min(Mathf.Max(0,StockLimit-StockBalance(cargo)),waiting + output);
    }

    string DailyOutput(WorkerRole role)
    {

        float day = DailyHours * CampaignHourSeconds * (Shore.happiness < Balance.WorkHappinessThreshold ? Balance.LowHappinessWorkMultiplier * ((float)Balance.LowHappinessYieldNumerator / Balance.LowHappinessYieldDenominator) : 1f);
        return role switch
        {
            WorkerRole.Logging => $"{day * LoggingWorkRate / CampaignHourSeconds:0.#} брёвен/день",
            WorkerRole.Fishing => $"{day * FishingWorkRate / CampaignHourSeconds * FishingWorkYield:0.#} рыбы/день",
            WorkerRole.Sawing => $"≈{day / MillCycle * MillOutput * (Shore.futureSaw ? Balance.FutureSawMultiplier : 1f):0.#} досок/день",
            WorkerRole.Quarry => $"≈{day / QuarryCycle:0.#} ед. камня/день",
            WorkerRole.Resin => $"{day / ResinCycle:0.#} смолы/день",
            _ => $"до {day / FlaxCycle:0.#} изд./день при запасе льна"
        };
    }

    void WorkerPanel(string title = "Рабочие")
    {
        modal = true;
        worldClick.Cancel();
        string specialists = (Shore.reedAlliance ? "\nСетевяз Людей камыша обучил рыбаков." : "")
            + (Shore.oakAlliance ? "\nПильщик Дубравичей обучил лесопилку." : "");
        panel.Show(title, $"Свободно {FreeWorkers}/{Residents}" + specialists +
            (Shore.singleTribeLayout ? "   ·   Выпуск на человека" : ""), true);
        Row(WorkerRole.Logging, Shore.singleTribeLayout ? "Добыча дерева" : "Лесозаготовка");
        Row(WorkerRole.Fishing, FisheryWorksCell >= 0 ? FisheryWorksName : FishingFromShore ? "Ловля с берега" : "Рыбацкий причал");
        Row(WorkerRole.Sawing, "Лесопилка");
        Row(WorkerRole.Flax, "Льняной двор");
        Row(WorkerRole.Quarry, $"Каменоломни · мест {Mathf.Max(Shore.quarryWorkers, Shore.quarrySites.Count)}");
        Row(WorkerRole.Resin, "Сбор смолы");
        if (Shore.villageDistrict && Shore.step == ShoreStep.Settled)
            panel.StatusRow("Смола на известных полянах",resinSites.Where(IsExplored).Sum(ResinRemaining).ToString(),"Resin");
        if (CanManageRole(WorkerRole.Flax))
        {
            panel.Action(Shore.weave ? "Изделие: парусина · сменить" : "Изделие: канат · сменить", () =>
            {
                Shore.weave = !Shore.weave;
                Save(); WorkerPanel("Льняной двор");
            });
        }
        panel.Action("На остров", CloseWorkerPanel);

        void Row(WorkerRole role, string label)
        {
            if (!CanManageRole(role))
                return;

            string key = role switch
            {
                WorkerRole.Logging => "Logs", WorkerRole.Fishing => "Fish", WorkerRole.Sawing => "Boards",
                WorkerRole.Flax => Shore.weave ? "Canvas" : "Rope", WorkerRole.Quarry => "Stone", _ => "Resin"
            };
            panel.WorkerRow(label,key,Shore.singleTribeLayout ? DailyOutput(role) : "",WorkerCount(Shore,role),
                CanChangeWorkers(role, -1), CanChangeWorkers(role, 1),
                () => ChangeWorkers(role, -1, title), () => ChangeWorkers(role, 1, title));
        }
    }

    bool ValidWorkerAssignments(ShoreState state)
    {
        if (!state.manualWorkers)
            return true;

        long capacity = state.step >= ShoreStep.Crew ? ResidentCount(state) : 0;
        return AssignedWorkers(state) <= capacity
            && ValidRole(WorkerRole.Logging) && ValidRole(WorkerRole.Fishing)
            && ValidRole(WorkerRole.Sawing) && ValidRole(WorkerRole.Flax)
            && ValidRole(WorkerRole.Quarry) && ValidRole(WorkerRole.Resin);

        bool ValidRole(WorkerRole role)
        {
            int count = WorkerCount(state, role);
            return count == 0 || (count > 0 && CanStaffRole(state, role));
        }
    }

    void RestoreWorkerAssignments()
    {
        if (Shore.manualWorkers)
            return;

        Shore.anglers = Shore.step >= ShoreStep.House ? 1 : 0;
        Shore.sawyers = Shore.hasMill && Shore.millStaffed ? 1 : 0;
        Shore.loggers = Shore.step == ShoreStep.Settled ? Residents - Shore.anglers - Shore.sawyers
            : Shore.step == ShoreStep.Crew ? 2 : 0;
        Shore.manualWorkers = true;
    }

    bool ValidHomestead(ShoreState state)
    {
        var fields = new HashSet<int>(state.fields ?? Enumerable.Empty<int>());
        var queue = new HashSet<int>(state.woodQueue ?? Enumerable.Empty<int>());
        var homes = new HashSet<int>(state.houses ?? Enumerable.Empty<int>());
        bool savedSite(int index) => index == 0 || (index > 0 && distance.ContainsKey(index - 1));
        bool lot(int cell) => distance.ContainsKey(cell) && (fields.Contains(cell) || state.meadows?.Contains(cell) == true || cell == grove
            || world.GetTile(cell % world.Width, cell / world.Width).type == HexTileType.Sand
            || world.GetTile(cell % world.Width, cell / world.Width).type == HexTileType.Grass);
        return (state.quarrySites == null || state.quarrySites.Count == 0 ||
                state.singleTribeLayout && (state.step == ShoreStep.Settled ||
                    state.constructionBriefing == ConstructionBriefing.Complete) && !state.quarryBuilt &&
                state.quarrySites.Distinct().Count() == state.quarrySites.Count &&
                state.quarrySites.All(c => QuarryApproach(c) >= 0))
            && (state.quarryFields == null ||
                state.quarryFields.Select(site => site.cell).Distinct().Count() == state.quarryFields.Count &&
                state.quarryFields.Select(site => site.cliff).Distinct().Count() == state.quarryFields.Count &&
                state.quarryFields.All(site => state.quarrySites?.Contains(site.cliff) == true &&
                    lot(site.cell) && (fields.Contains(site.cell) || TerrainAt(site.cell) == HexTileType.Grass) &&
                    world.Neighbors(site.cliff).Contains(site.cell)))
            && state.yardStage >= 0 && state.yardStage <= 5 && (state.yardStage == 0 || state.step == ShoreStep.Settled)
            && state.resin >= 0 && state.resinSeconds >= 0 && state.resinSeconds < ResinCycle && (!state.resinAgreement || state.oakAlliance)
            && savedSite(state.flaxSite) && (state.flaxSite > 0 || state.flaxWorkers == 0)
            && state.flaxSeconds >= 0 && state.flaxSeconds < FlaxCycle && state.flax >= 0 && state.rope >= 0 && state.canvas >= 0
            && savedSite(state.reedSite) && savedSite(state.oakSite)
            && (state.reedSite == 0 || state.reedSite != state.oakSite)
            && (!state.reedAlliance || state.reedSite > 0) && (!state.oakAlliance || state.oakSite > 0)
            && ValidWorkerAssignments(state) && (state.meadows == null || state.meadows.All(distance.ContainsKey))
            && savedSite(state.portSitePlusOne) && savedSite(state.firstHouseSitePlusOne)
            && (state.fisheryWorksSitePlusOne == 0 || state.singleTribeLayout &&
                state.step >= ShoreStep.Crew && lot(state.fisheryWorksSitePlusOne - 1) &&
                IsCoast(state.fisheryWorksSitePlusOne - 1) && !homes.Contains(state.fisheryWorksSitePlusOne - 1) &&
                !queue.Contains(state.fisheryWorksSitePlusOne - 1) &&
                state.fisheryWorksSitePlusOne != state.portSitePlusOne &&
                state.fisheryWorksSitePlusOne != state.firstHouseSitePlusOne &&
                (!state.hasMill || state.fisheryWorksSitePlusOne - 1 != state.millCell))
            && fields.Count == (state.fields?.Count ?? 0) && queue.Count == (state.woodQueue?.Count ?? 0)
            && homes.Count == (state.houses?.Count ?? 0) && homes.All(lot) && !homes.Overlaps(queue) && !fields.Overlaps(queue)
            && (!state.hasMill || (lot(state.millCell) && !queue.Contains(state.millCell) && !homes.Contains(state.millCell)))
            && (state.hasMill || (!state.millStaffed && state.millSeconds == 0))
            && state.millSeconds >= 0 && state.millSeconds < MillCycle
            && fields.All(distance.ContainsKey) && queue.All(distance.ContainsKey)
            && state.families >= 0 && state.families <= 1 + 2 * homes.Count
            && state.happiness >= 0 && state.happiness <= 100 && state.departed >= 0 && ResidentCount(state) >= 0
            && state.restedNights >= 0 && state.restedNights <= Balance.RequiredRestedNights && state.lostSleep >= 0 && state.lostSleep <= 100.01f
            && (state.yieldRemainders == null || state.yieldRemainders.Length == 0 || (state.yieldRemainders.Length == 7 || state.yieldRemainders.Length == System.Enum.GetValues(typeof(Cargo)).Length) &&
                state.yieldRemainders.All(v => v >= 0 && v < 5))
            && state.missedMeals >= 0 && state.missedMeals <= ResidentCount(state) + state.departed
            && state.cuttingSeconds >= 0 && state.cuttingSeconds < SecondsPerPlot
            && (queue.Count > 0 || state.cuttingSeconds == 0);
    }

    bool AvailableForest(int cell)
    {
        if (!IsExplored(cell) || StartingLandmark(cell) || (Shore.singleTribeLayout && cell == reservedFishingShore) || IsWarehouse(cell) || NeighborCell(cell) || cell == grove || cell == village || (Shore.step >= ShoreStep.Angler && cell == PortCell) || cell == FirstHouseCell
            || Shore.houses.Contains(cell) || (Shore.hasMill && cell == Shore.millCell) || Shore.fields.Contains(cell)) return false;
        var nature = world.GetComponent<HexNatureLayer>();
        return nature != null ? nature.HasForest(cell) : world.GetTile(cell % world.Width,cell / world.Width).type == HexTileType.Forest;
    }

    void SelectHomesteadCell(int cell)
    {
        if (cell + 1 == Shore.flaxSite) { WorkerPanel("Льняной двор"); return; }
        if (Shore.hasMill && cell == Shore.millCell) { WorkerPanel("Лесопилка"); return; }
        if (cell == PortCell) { WorkerPanel("Рыбацкий порт"); return; }
        if (SelectQueuedForest(cell)) return;
        if (CanPlaceBuilding(Building.House, cell))
        {
            homesteadNotice = "Свободный участок. Откройте меню строительства.";
        }
        else homesteadNotice = "Для рубки выберите свободную клетку с деревьями.";
        ShowShore();
    }

    bool SelectQueuedForest(int cell)
    {
        if (!Shore.woodQueue.Contains(cell))
        {
            if (!AvailableForest(cell)) return false;
            Shore.woodQueue.Add(cell);
            homesteadNotice = $"Участок добавлен в очередь. Запас — {LogsPerPlot} брёвен.";
            Save();
        }
        WorkerPanel("Лесозаготовка");
        return true;
    }

    string HomesteadText()
    {
        string work = Shore.woodQueue.Count == 0 ? $"Нажмите на лесную клетку. С участка можно получить {LogsPerPlot} брёвен." :
            Cutters == 0 ? "Рубка ждёт лесоруба." : "В очереди: " + Shore.woodQueue.Count + " · Рубка " + Mathf.FloorToInt(100 * Shore.cuttingSeconds / SecondsPerPlot) + "% · " + DailyOutput(WorkerRole.Logging);
        return "Жильё: " + Residents + "/" + Beds + " · На ужин: " + Residents + " рыбы"
            + "\nРыбаки: " + Shore.anglers + " · Лесорубы: " + Cutters + "\n" + work
            + "\n" + (Shore.hasMill ? MillStatus() : "Дом и лесопилка доступны в меню строительства.")
            + (string.IsNullOrEmpty(Shore.nightReport) ? "" : "\n" + Shore.nightReport)
            + (string.IsNullOrEmpty(homesteadNotice) ? "" : "\n" + homesteadNotice);
    }

    int MillCost => Balance.MillLogs;
    int MillInput => Balance.MillInputLogs;
    int MillOutput => Shore.oakAlliance ? Balance.AlliedMillBoards : Balance.MillOutputBoards;
    float MillCycle => Balance.MillCycleSeconds;
    float FlaxCycle => Balance.FlaxCycleSeconds;
    int FlaxPerBatch => Balance.FlaxPerBatch;

    string MillStatus()
    {
        string status = Shore.sawyers == 0 ? "нужен пильщик" : progress.wood < HouseCost + MillInput
            ? "ждёт брёвна (резерв 4)" : DailyOutput(WorkerRole.Sawing);
        return "Доски: " + progress.boards + " · Лесопилка: " + status;
    }

    void DrawMill(int cell)
    {
        var mill = CreateCampaignBuilding(sawmillModel, 1, "Лесопилка", cell);
        if (mill != null) mill.name = "Лесопилка";
        else Piece("Лесопилка", cell, PrimitiveType.Cube, new Color(.52f,.34f,.2f), .9f,.55f);
    }

    void BuildMill(int cell)
    {
        DrawMill(cell);
        SiteNotice(cell,"Лесопилка готова","Mill");
        Shore.hasMill = true;
        Shore.millCell = cell;
        homesteadNotice = $"Назначьте пильщика. При запасе брёвен его выпуск — {DailyOutput(WorkerRole.Sawing)}.";
    }

    void DrawFlaxYard(int cell)
    {
        if (CreateCampaignVisual(flaxYardModel, "Льняной двор", cell) != null) return;

        for (int row = -1; row <= 1; row++)
        {
            var bed = Piece("Грядка льна", cell, PrimitiveType.Cube, new Color(.29f,.46f,.26f),.15f,.11f);
            bed.localScale = new Vector3(.18f,.11f,.92f) * world.HexSize;
            bed.position += Vector3.right * (row * .32f * world.HexSize);
            for (int flower = -1; flower <= 1; flower++)
            {
                var bloom = Piece("Цветущий лён",cell,PrimitiveType.Sphere,new Color(.48f,.65f,.93f),.15f,.18f);
                bloom.position += new Vector3(row * .32f,.10f,flower * .30f) * world.HexSize;
            }
        }
    }

    void TickFlax(float elapsed)
    {
        if (Shore.flaxWorkers == 0) return;
        var product = Shore.weave ? Cargo.Canvas : Cargo.Rope;
        if (CargoWaiting(product) || (Shore.flax < FlaxPerBatch && CargoWaiting(Cargo.Flax))) return;
        int cycles = CompleteProductionCycles(ref Shore.flaxSeconds, elapsed * Shore.flaxWorkers, FlaxCycle);
        if (cycles == 0) return;
        int finished = ProductionBatches(cycles, Shore.flax, FlaxPerBatch);
        Shore.flax -= finished * FlaxPerBatch;
        SendCargo(product, Shore.flaxSite - 1, finished);
        SendCargo(Cargo.Flax, Shore.flaxSite - 1, (cycles - finished) * FlaxPerBatch);
    }

    private static int ProductionBatches(int cycles, int stock, int input)
    {

        return input == 0 ? cycles : Mathf.Min(cycles, Mathf.Max(0, stock / input));
    }

    void TickMill(float elapsed)
    {
        if (Shore.sawyers == 0 || progress.wood < HouseCost + MillInput || CargoWaiting(Cargo.Boards)) return;
        int completed = CompleteProductionCycles(ref Shore.millSeconds, elapsed * Shore.sawyers * (Shore.futureSaw ? Balance.FutureSawMultiplier : 1f), MillCycle);
        int batches = ProductionBatches(completed, progress.wood - HouseCost, MillInput);
        progress.wood -= batches * MillInput;
        if (progress.wood < HouseCost + MillInput)
            Shore.millSeconds = 0f;
        SendCargo(Cargo.Boards, Shore.millCell, batches * MillOutput);
    }

    void TickWoodQueue(float elapsed)
    {
        if (Cutters == 0 || CargoWaiting(Cargo.Logs)) return;
        QueueNextForest();
        if (Shore.woodQueue.Count == 0) return;
        float work = elapsed * Cutters * LoggingWorkRate * (!Shore.singleTribeLayout && Shore.missedMeals > 0 ? .5f : 1f);
        int creditedLogs = Shore.singleTribeLayout ? Mathf.FloorToInt(Shore.cuttingSeconds / CampaignHourSeconds) : 0;
        bool chopped = false;
        while (Shore.woodQueue.Count > 0 && work >= SecondsPerPlot - Shore.cuttingSeconds)
        {
            work -= SecondsPerPlot - Shore.cuttingSeconds;
            int cell = Shore.woodQueue[0];
            Shore.woodQueue.RemoveAt(0);
            Shore.fields.Add(cell);
            Shore.cuttingSeconds = 0;
            world.GetComponent<HexNatureLayer>()?.ClearForBuilding(cell);
            SendCargo(Cargo.Logs, cell, LogsPerPlot - creditedLogs);
            chopped = true;
            creditedLogs = 0;
            homesteadNotice = $"Носильщик забрал {LogsPerPlot} брёвен со срубленного участка.";
            QueueNextForest();
            PositionCrew();
        }
        if (Shore.woodQueue.Count > 0)
        {
            Shore.cuttingSeconds += work;
            if (Shore.singleTribeLayout)
                chopped |= SendCargo(Cargo.Logs, Shore.woodQueue[0], Mathf.FloorToInt(Shore.cuttingSeconds / CampaignHourSeconds) - creditedLogs);
        }
        if (chopped) AudioManager.WoodChop();
    }

    void QueueNextForest()
    {
        if (!Shore.singleTribeLayout || Shore.woodQueue.Count > 0) return;
        int next = distance.Keys.Where(AvailableForest).OrderBy(c => distance[c]).ThenBy(c => c).DefaultIfEmpty(-1).First();
        if (next >= 0) Shore.woodQueue.Add(next);
    }

    void FeedSettlement()
    {
        int served = Mathf.Min(progress.food, Residents);
        Shore.missedMeals = Residents - served;
        progress.food -= served;
        if (served > 0) SiteNotice(FirstHouseCell,$"Ужин · −{served}","Fish");
        Shore.nightReport = "Ночью съели " + served + " рыбы.";
        DispatchAllianceSupplies();
        if (Shore.missedMeals > 0)
        {
            Shore.nightReport += " Без ужина: " + Shore.missedMeals + ". До сытого ужина рубка вдвое медленнее.";
            return;
        }
        if (Beds - Residents < Balance.FamilySize || progress.food < Residents + Balance.FamilySize) return;
        Shore.families++;
        SiteNotice(FirstHouseCell,"+2 жителя","House");
        Shore.nightReport += " Из деревни приехала семья. Двое взрослых доступны для назначения.";
    }
}
