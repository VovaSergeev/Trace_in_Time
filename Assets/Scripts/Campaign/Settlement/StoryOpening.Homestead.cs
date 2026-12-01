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
    bool LowWorkerHappiness => Shore.singleTribeLayout ? Shore.happiness <= Balance.WorkHappinessThreshold
        : Shore.happiness < Balance.WorkHappinessThreshold;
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

    bool CanChangeWorkers(WorkerRole role, int delta, int cell = -1)
    {
        if (delta > 0 && Shore.singleTribeLayout && Shore.happiness == 0) return false;
        if (TeachingShore && delta > 0 && (Shore.step < ShoreStep.Angler || role != WorkerRole.Fishing))
            return false;
        if (HasSiteCrew(role))
        {
            int site = WorksiteFor(role, delta, cell);
            return site >= 0 && (delta > 0 ? FreeWorkers > 0 && CanStaffSite(role, site)
                : delta < 0 && WorksiteCrew(role, site) > 0);
        }
        if (!CanManageRole(role)) return false;
        int count = WorkerCount(Shore, role);
        if (Shore.singleTribeLayout && role == WorkerRole.Fishing && !CanChangeFisheryCrew(cell, delta))
            return false;
        int limit = !Shore.singleTribeLayout ? int.MaxValue
            : role == WorkerRole.Fishing ? FishingCapacity : FullWorksiteCrew;
        return (delta == 1 && FreeWorkers > 0 && count < limit
            && (role != WorkerRole.Logging || !Shore.singleTribeLayout || ForagingForest().Count > 0)
            && (role != WorkerRole.Quarry || Shore.quarryWorkers < Shore.quarrySites.Count(cliff => StoneRemaining(cliff) > 0))
            && (role != WorkerRole.Resin || !Shore.villageDistrict || resinSites.Any(site => IsExplored(site) && ResinRemaining(site) > 0)) || delta == -1 && WorkerCount(Shore, role) > 0);
    }

    void ChangeWorkers(WorkerRole role, int delta, string title, int cell = -1)
    {
        if (!CanChangeWorkers(role, delta, cell)) return;

        if (HasSiteCrew(role))
        {
            if (!AdjustSiteCrew(role, WorksiteFor(role, delta, cell), delta)) return;
        }
        else switch (role)
        {
            case WorkerRole.Logging: Shore.loggers += delta; break;
            case WorkerRole.Fishing: Shore.anglers += delta; break;
            case WorkerRole.Sawing: Shore.sawyers += delta; break;
            case WorkerRole.Flax: Shore.flaxWorkers += delta; break;
            case WorkerRole.Quarry: Shore.quarryWorkers += delta; break;
            case WorkerRole.Resin: Shore.resinWorkers += delta; break;
        }

        if (!Shore.singleTribeLayout && Shore.step == ShoreStep.Angler && Shore.anglers > 0)
        {
            AdvanceShore(ShoreStep.House);
            return;
        }

        Save();
        if (cell >= 0 && !showingCrewList)
        {
            ShowShore();
            OpenSite(cell);
        }
        else WorkerPanel(title);
    }

    void SelectShoreWorkplace(int cell, WorkerRole role, string title)
    {
        showingCrewList = false;
        modal = false;
        inPersonalMenu = true;
        panel.MapActions(view,world.CellPosition(cell),title);
        if (role == WorkerRole.Quarry && Shore.singleTribeLayout)
        {
            int cliff = ActiveQuarryCliff(cell);
            int remaining = cliff >= 0 ? StoneRemaining(cliff) : 0;
            panel.MapCaption($"{title} · " + (remaining == 0 ? "Нет камня рядом" : QuarryShiftLabel(cell)));
        }
        else if (role == WorkerRole.Flax && Shore.singleTribeLayout)
        {
            panel.MapCaption(Shore.ripeFlax.Contains(cell) ? "Льняное поле · урожай созрел" : "Льняное поле");
        }
        DrawSelectionBoundary(new HashSet<int>{cell});
        MapCrew(cell,role,title);
        AddDemolitionAction(cell);
        panel.MapClose(ShowShore);
    }

    void MapCrew(int cell, WorkerRole role, string title)
    {
        if (!CanManageRole(role)) return;
        int site = HasSiteCrew(role) ? WorksiteFor(role, 1, cell) : cell;
        if (HasSiteCrew(role) && site < 0) return;
        bool fishery = role == WorkerRole.Fishing && IsFacility(site, Building.FisheryWorks);
        int count = HasSiteCrew(role) || fishery ? WorksiteCrew(role, site) : WorkerCount(Shore, role);
        int? forecast = null;
        string resource = null;
        if (!Shore.singleTribeLayout || role != WorkerRole.Fishing || fishery)
        {
            Cargo cargo;
            forecast = HasSiteCrew(role) ? ForecastSiteDelivery(role, site, out cargo)
                : ForecastWorkerDelivery(role, out cargo);
            if (fishery) forecast = FisheryForecast(site);
            resource = CargoNames[(int)cargo];
        }
        panel.MapCrewRow(count,FreeWorkers,resource,forecast,CanChangeWorkers(role,-1,site),CanChangeWorkers(role,1,site),
            () => ChangeCrew(-1), () => ChangeCrew(1),
            !Shore.singleTribeLayout ? "" : SiteCrewLimit(role) == 1 ? "Макс. 1 чел." : CrewTempo);

        void ChangeCrew(int delta)
        {
            if (!Shore.singleTribeLayout && delta > 0 && role == WorkerRole.Logging && Shore.step != ShoreStep.Crew &&
                AvailableForest(cell) && !Shore.woodQueue.Contains(cell)) Shore.woodQueue.Add(cell);
            ChangeWorkers(role,delta,title,site);
        }
    }

    int ForecastWorkerDelivery(WorkerRole role, out Cargo cargo)
    {
        if (HasSiteCrew(role))
        {
            cargo = WorksiteCargo(role);
            int queued = Shore.morningCargo[(int)cargo];
            int available = Mathf.Max(0, StockLimit - StockBalance(cargo));
            int forecast = role == WorkerRole.Flax ? PendingFlaxHarvest() :
                Worksites(role).Sum(site => ForecastSiteDelivery(role, site, out _));
            return Mathf.Min(available, queued + forecast);
        }

        if (role == WorkerRole.Logging && Shore.singleTribeLayout)
        {
            cargo = Cargo.Logs;
            int gathered = Shore.morningCargo[(int)cargo];
            int space = Mathf.Max(0, StockLimit - StockBalance(cargo) - gathered);
            return gathered + ForecastLoggingDelivery(ForagingForest(), EffectiveCrew(Cutters) / (Balance.ShoreLoggingHours * CampaignHourSeconds), space);
        }

        int count = WorkerCount(Shore,role);
        float crew = role == WorkerRole.Fishing && TeachingShore ? count : EffectiveCrew(count);
        float work = HoursLeft * CampaignHourSeconds * crew * (LowWorkerHappiness ? Balance.LowHappinessWorkMultiplier : 1f);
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
                int plots = distance.Keys.Count(c => AvailableForest(c) || Shore.woodQueue.Contains(c)) * LogsPerPlot;
                output = Mathf.Max(0,Mathf.Min(plots,Mathf.FloorToInt((cut + work * LoggingWorkRate) / CampaignHourSeconds)) - Mathf.FloorToInt(cut / CampaignHourSeconds));
                break;
            case WorkerRole.Fishing:
                cargo = Cargo.Fish;
                output = Mathf.FloorToInt((Shore.fishSeconds + work * FishingWorkRate) / CampaignHourSeconds) * FishingWorkYield;
                if (Shore.singleTribeLayout) output = Mathf.Min(output, FishRemainingToday);
                break;
            case WorkerRole.Sawing:
                cargo = Cargo.Boards;
                int cycles = Mathf.FloorToInt((Shore.millSeconds + work * (Shore.futureSaw ? Balance.FutureSawMultiplier : 1f)) / MillCycle);
                output = MillOutput * ProductionBatches(cycles, progress.wood - MillLogReserve, MillInput);
                break;
            case WorkerRole.Quarry:
                cargo = Cargo.Stone;
                output = Mathf.Min(Shore.quarrySites.Sum(StoneRemaining),
                    Mathf.FloorToInt(Shore.quarrySeconds / QuarryWorkPerStone + work / QuarryCycle));
                break;
            default:
                cargo = Cargo.Resin;
                output = Mathf.FloorToInt((Shore.resinSeconds + work)/ResinCycle);
                if (Shore.villageDistrict) output = Mathf.Min(output,resinSites.Where(IsExplored).Sum(ResinRemaining));
                break;
        }
        int index = (int)cargo;
        int waiting = Shore.morningCargo[index];
        if (LowWorkerHappiness) output = (Balance.LowHappinessYieldNumerator * output + DeliveryYieldRemainder(index)) / Balance.LowHappinessYieldDenominator;
        if (Shore.singleTribeLayout && CargoWaiting(cargo)) output = 0;
        return Mathf.Min(Mathf.Max(0,StockLimit-StockBalance(cargo)),waiting + output);
    }

    string DailyOutput(WorkerRole role)
    {

        float day = DailyHours * CampaignHourSeconds * (LowWorkerHappiness ? Balance.LowHappinessWorkMultiplier * ((float)Balance.LowHappinessYieldNumerator / Balance.LowHappinessYieldDenominator) : 1f);
        return role switch
        {
            WorkerRole.Logging => $"{day * LoggingWorkRate / CampaignHourSeconds:0.#} брёвен/день",
            WorkerRole.Fishing => $"{day * FishingWorkRate / CampaignHourSeconds * FishingWorkYield:0.#} рыбы/день",
            WorkerRole.Sawing => $"≈{day / MillCycle * MillOutput * (Shore.futureSaw ? Balance.FutureSawMultiplier : 1f):0.#} досок/день",
            WorkerRole.Quarry => $"≈{day / QuarryCycle:0.#} ед. камня/день",
            WorkerRole.Resin => $"{day / ResinCycle:0.#} смолы/день",
            _ => Shore.singleTribeLayout ? $"≈{day / FlaxCycle * FlaxPerBatch:0.#} льна/день" : $"до {day / FlaxCycle:0.#} изд./день при запасе льна"
        };
    }

    bool showingCrewList;
    int crewPage;

    void ShowWorksiteRoster(string title)
    {
        showingCrewList = true;
        modal = true;
        worldClick.Cancel();
        var sites = new List<(WorkerRole role, int cell, string name)>();
        if (FisheryWorksCell >= 0)
        {
            int number = 1;
            foreach (int cell in FishingWorksites()) sites.Add((WorkerRole.Fishing, cell, $"Промысел {number++}"));
        }
        else AddRole(WorkerRole.Fishing, FishingFromShore ? "Ловля с берега" : "Причал");
        AddSites(WorkerRole.Sawing, "Пильня");
        AddRole(WorkerRole.Resin, "Сбор смолы");
        if (HasLoggingCamp) AddSites(WorkerRole.Logging, "Лесопилка");
        else AddRole(WorkerRole.Logging, "Сбор дерева в лесу");
        AddSites(WorkerRole.Flax, "Льняное поле");
        AddSites(WorkerRole.Quarry, "Каменоломня");

        int rowsPerPage = panel.WorkerRowCapacity;
        int lastPage = Mathf.Max(0, (sites.Count - 1) / rowsPerPage);
        crewPage = Mathf.Clamp(crewPage, 0, lastPage);
        string pageNumber = lastPage == 0 ? "" : $"\nСтраница {crewPage + 1} из {lastPage + 1}";
        string hint = FreeWorkers <= 0 ? "\nВсе жители заняты. Нажмите «−» у работы, чтобы освободить жителя."
            : !sites.Any(site => CanChangeWorkers(site.role, 1, site.cell)) ? "\nНа доступных работах сейчас нет свободных мест." : "";
        panel.Show(title, $"Свободно: {FreeWorkers} · Назначено: {AssignedWorkers(Shore)} · Всего: {Residents}{pageNumber}{hint}", true);
        foreach (var (role, cell, name) in sites.Skip(crewPage * rowsPerPage).Take(rowsPerPage))
        {
            int count = WorksiteCrew(role, cell);
            bool fishery = role == WorkerRole.Fishing && cell >= 0;
            int expected = fishery ? FisheryForecast(cell) :
                HasSiteCrew(role) ? ForecastSiteDelivery(role, cell, out _) : ForecastWorkerDelivery(role, out _);
            string rate = role == WorkerRole.Quarry ? $"+{expected} к утру · {QuarryShiftLabel(cell)}"
                : $"+{expected} к рассвету · {count}/{SiteCrewLimit(role)} чел.";
            string key = role switch
            {
                WorkerRole.Fishing => FisheryWorksCell >= 0 ? "Building.FisheryWorks" : HasShorePort ? "Building.Port" : "Fish",
                WorkerRole.Sawing => "Building.Mill",
                WorkerRole.Logging => "Building.LoggingCamp",
                WorkerRole.Flax => "Building.Flax",
                WorkerRole.Quarry => "Building.Quarry",
                _ => "Resin"
            };
            panel.WorkerRow(name, key, rate, count, CanChangeWorkers(role, -1, cell), CanChangeWorkers(role, 1, cell),
                () => ChangeWorkers(role, -1, title, cell), () => ChangeWorkers(role, 1, title, cell));
        }
        if (crewPage > 0) panel.Action("Предыдущая", () => { crewPage--; WorkerPanel(title); });
        if (crewPage < lastPage) panel.Action("Следующая", () => { crewPage++; WorkerPanel(title); });
        panel.Action("На остров", CloseWorkerPanel);

        void AddSites(WorkerRole role, string label)
        {
            int number = 1;
            foreach (int cell in Worksites(role))
                if (!TeachingShore || WorksiteCrew(role, cell) > 0)
                    sites.Add((role, cell, $"{label} {number++}"));
        }

        void AddRole(WorkerRole role, string label)
        {
            if (CanManageRole(role) && (!TeachingShore || role == WorkerRole.Fishing || WorkerCount(Shore, role) > 0))
                sites.Add((role, -1, label));
        }
    }

    void WorkerPanel(string title = "Рабочие")
    {
        if (Shore.singleTribeLayout)
        {
            ShowWorksiteRoster(title);
            return;
        }
        showingCrewList = false;
        modal = true;
        worldClick.Cancel();
        string specialists = (Shore.reedAlliance ? "\nСетевяз Людей камыша обучил рыбаков." : "")
            + (Shore.oakAlliance ? "\nПильщик Дубравичей обучил местных пильщиков." : "");
        panel.Show(title, $"Свободно {FreeWorkers}/{Residents}" + specialists +
            (Shore.singleTribeLayout ? "   ·   Выпуск на человека" : ""), true);
        Row(WorkerRole.Logging, Shore.singleTribeLayout ? "Лесопилка" : "Лесозаготовка");
        Row(WorkerRole.Fishing, FisheryWorksCell >= 0 ? FisheryWorksName : FishingFromShore ? "Ловля с берега" : "Рыбацкий причал");
        Row(WorkerRole.Sawing, Shore.singleTribeLayout ? "Пильня" : "Лесопилка");
        Row(WorkerRole.Flax, "Льняной двор");
        Row(WorkerRole.Quarry, $"Каменоломни · мест {Mathf.Max(Shore.quarryWorkers, Shore.quarrySites.Count)}");
        Row(WorkerRole.Resin, "Сбор смолы");
        if (Shore.villageDistrict && Shore.step == ShoreStep.Settled)
            panel.StatusRow("Смола на известных полянах",resinSites.Where(IsExplored).Sum(ResinRemaining).ToString(),"Resin");
        if (!Shore.singleTribeLayout && CanManageRole(WorkerRole.Flax))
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
                WorkerRole.Flax => Shore.singleTribeLayout ? "Flax" : Shore.weave ? "Canvas" : "Rope", WorkerRole.Quarry => "Stone", _ => "Resin"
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
        return ValidSiteWorkers(state) && ValidExtraFacilities(state, lot, queue, homes)
            && (state.loggingAssignments == null || state.loggingAssignments.Count == 0 ||
                ValidExtraction(state.loggingAssignments, FirstIslandWorkerLimit, cell =>
                    cell == PrimaryFacility(state, Building.LoggingCamp) || ExtraBuildingAt(state, cell) == Building.LoggingCamp)
                && state.loggingAssignments.Sum(site => (long)site.taken) == state.loggers)
            && (state.forestCuts == null || state.forestCuts.Select(cut => cut.cell).Distinct().Count() == state.forestCuts.Count &&
                state.forestCuts.All(cut => distance.ContainsKey(cut.cell) && cut.fraction >= 0f && cut.fraction < 1f))
            && ValidExtraction(state.manualWood, Mathf.Max(LogsPerPlot, 12), distance.ContainsKey)
            && ValidExtraction(state.stoneDeposits, Mathf.Max(Balance.StonePerDeposit, 24),
                cell => cell >= 0 && cell < world.Width * world.Height && QuarryApproach(cell) >= 0)
            && state.fishCaughtToday >= 0 && state.fishCaughtToday <= Mathf.Max(Balance.IslandFishPerDay, 28)
            && (state.quarrySites == null || state.quarrySites.Count == 0 ||
                state.singleTribeLayout && (state.step == ShoreStep.Settled ||
                    state.constructionBriefing == ConstructionBriefing.Complete) && !state.quarryBuilt &&
                state.quarrySites.Distinct().Count() == state.quarrySites.Count &&
                state.quarrySites.All(c => QuarryApproach(c) >= 0))
            && (state.quarryFields == null ||
                state.quarryFields.Select(site => site.cell).Distinct().Count() == state.quarryFields.Count &&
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
            && (state.craftWorkshopSitePlusOne == 0 || state.singleTribeLayout && state.step >= ShoreStep.Crew &&
                lot(state.craftWorkshopSitePlusOne - 1) && !homes.Contains(state.craftWorkshopSitePlusOne - 1) &&
                !queue.Contains(state.craftWorkshopSitePlusOne - 1) &&
                state.craftWorkshopSitePlusOne != state.portSitePlusOne &&
                state.craftWorkshopSitePlusOne != state.firstHouseSitePlusOne &&
                state.craftWorkshopSitePlusOne != state.fisheryWorksSitePlusOne &&
                state.craftWorkshopSitePlusOne != state.flaxSite &&
                state.craftWorkshopSitePlusOne != state.loggingCampSitePlusOne &&
                (!state.hasMill || state.craftWorkshopSitePlusOne - 1 != state.millCell))
            && (state.loggingCampSitePlusOne == 0 || state.singleTribeLayout && state.step >= ShoreStep.Crew &&
                lot(state.loggingCampSitePlusOne - 1) && !homes.Contains(state.loggingCampSitePlusOne - 1) &&
                !queue.Contains(state.loggingCampSitePlusOne - 1) &&
                state.loggingCampSitePlusOne != state.portSitePlusOne &&
                state.loggingCampSitePlusOne != state.firstHouseSitePlusOne &&
                state.loggingCampSitePlusOne != state.fisheryWorksSitePlusOne &&
                (!state.hasMill || state.loggingCampSitePlusOne - 1 != state.millCell))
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
            && state.missedMeals >= 0 && state.missedMeals <= ResidentCount(state) + state.departed +
                (state.singleTribeLayout ? (CampaignDays - 1) / Balance.MealIncreaseEveryDays * Balance.MealIncreaseBy : 0)
            && state.cuttingSeconds >= 0 && state.cuttingSeconds < SecondsPerPlot
            && (queue.Count > 0 || state.cuttingSeconds == 0);
    }

    static bool ValidExtraction(List<SiteExtraction> sites, int limit, System.Func<int, bool> validCell) => sites == null ||
        sites.Select(site => site.cell).Distinct().Count() == sites.Count &&
        sites.All(site => validCell(site.cell) && site.taken > 0 && site.taken <= limit);

    bool AvailableForest(int cell)
    {
        if (!IsExplored(cell) || ExtraBuildingAt(Shore, cell) != Building.None || StartingLandmark(cell) || (Shore.singleTribeLayout && cell == reservedFishingShore) || IsWarehouse(cell) || NeighborCell(cell) || cell == grove || cell == village || (Shore.step >= ShoreStep.Angler && cell == PortCell) || cell == FirstHouseCell
            || Shore.houses.Contains(cell) || (Shore.hasMill && cell == Shore.millCell) || cell == LoggingCampCell || cell == CraftWorkshopCell || Shore.fields.Contains(cell)) return false;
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
    int MillLogReserve => Shore.singleTribeLayout && HasFirstShoreHouse ? 0 : HouseCost;
    int MillInput => Balance.MillInputLogs;
    int MillOutput => Shore.oakAlliance ? Balance.AlliedMillBoards : Balance.MillOutputBoards;
    float MillCycle => Balance.MillCycleSeconds;
    float FlaxCycle => Balance.FlaxCycleSeconds;
    int FlaxPerBatch => Balance.FlaxPerBatch;

    string MillStatus()
    {
        string status = Shore.sawyers == 0 ? "нужен пильщик" : progress.wood < MillLogReserve + MillInput
            ? "ждёт брёвна" : DailyOutput(WorkerRole.Sawing);
        return "Доски: " + progress.boards + " · Лесопилка: " + status;
    }

    void DrawMill(int cell)
    {
        string name = Shore.singleTribeLayout ? "Пильня" : "Лесопилка";
        if (CreateCampaignBuilding(sawmillModel, 1, name, cell) == null)
            Piece(name, cell, PrimitiveType.Cube, new Color(.52f,.34f,.2f), .9f,.55f);
    }

    void BuildMill(int cell)
    {
        DrawMill(cell);
        SiteNotice(cell, Shore.singleTribeLayout ? "Пильня готова" : "Лесопилка готова", "Mill");
        Shore.hasMill = true;
        Shore.millCell = cell;
        homesteadNotice = "Назначьте пильщика, чтобы перерабатывать брёвна в доски.";
    }

    void DrawLoggingCamp(int cell)
    {
        if (CreateCampaignBuilding(loggingCampModel, 0, "Лесопилка", cell) == null)
            Piece("Лесопилка", cell, PrimitiveType.Cube, new Color(.52f,.34f,.2f), .9f,.55f);
    }

    void BuildLoggingCamp(int cell)
    {
        Shore.loggingCampSitePlusOne = cell + 1;
        if (Cutters > 0) RecordExtraction(ref Shore.loggingAssignments, cell, Cutters);
        DrawLoggingCamp(cell);
        RefreshLoggingCoverage();
        SiteNotice(cell, "Лесопилка готова", "Building.LoggingCamp");
    }

    Transform DrawCraftWorkshop(int cell, string label = "Мастерская") =>
        CreateCampaignVisual(craftWorkshopModel, label, cell) ??
        Piece(label, cell, PrimitiveType.Cube, new Color(.61f,.40f,.24f), .75f,.75f);

    void ShowCraftWorkshop(int cell)
    {
        modal = true;
        worldClick.Cancel();
        panel.Show("Мастерская", $"Лён на складе: {Shore.flax}.", true);
        Recipe("Канаты", Cargo.Rope, Balance.RopeBatch);
        Recipe("Парусина", Cargo.Canvas, Balance.CanvasBatch);
        panel.Action("На остров", ShowShore);
        AddDemolitionAction(cell);

        void Recipe(string name, Cargo product, int amount)
        {
            int cost = Balance.CraftFlaxPerItem * amount;
            string BlockReason() => !IsFacility(cell, Building.CraftWorkshop) ? "Мастерская недоступна" :
                Shore.flax < cost ? "Не хватает льна" :
                SpaceForNewStock(product) < amount ? "На складе нет места" : null;
            string blocked = BlockReason();
            panel.StatusRow(name, blocked ?? "Можно изготовить", product.ToString());
            var button = panel.Action(name, () =>
            {
                if (BlockReason() != null || AwaitingDawn || progress.day > CampaignDays || progress.trace >= TraceLimit ||
                    !TrySpendStock(Cargo.Flax, cost, cell)) return;
                Unload(product, amount);
                SiteNotice(cell, $"{name} +{amount}", product.ToString());
                AudioManager.ResourceGain();
                Save();
                ShowCraftWorkshop(cell);
            });
            button.interactable = blocked == null && !AwaitingDawn;
            panel.TradeIcons(button, "Flax", cost, product.ToString(), amount);
        }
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
        if (Shore.singleTribeLayout)
        {
            int space = StockLimit - Shore.flax - Shore.morningCargo[(int)Cargo.Flax];
            if (space <= 0) return;
            int batches = CompleteProductionCycles(ref Shore.flaxSeconds, elapsed * Shore.flaxWorkers, FlaxCycle);
            SendCargo(Cargo.Flax, Shore.flaxSite - 1, Mathf.Min(space, batches * FlaxPerBatch));
            return;
        }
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

    MillShift MillShiftAt(int cell) => Shore.millShifts.Find(shift => shift.cell == cell);

    bool ChangeMillCrew(int cell, int delta)
    {
        if (!IsFacility(cell, Building.Mill)) return false;
        var shift = MillShiftAt(cell);
        int next = (shift?.workers ?? 0) + delta;
        if (next < 0 || next > FullWorksiteCrew) return false;
        if (shift == null)
        {
            shift = new MillShift { cell = cell };
            Shore.millShifts.Add(shift);
        }
        shift.workers += delta;
        Shore.sawyers += delta;
        return true;
    }

    void RemoveMillShift(int cell)
    {
        var shift = MillShiftAt(cell);
        if (shift == null) return;
        Shore.sawyers -= shift.workers;
        Shore.millShifts.Remove(shift);
    }

    float MillSpeed => Shore.futureSaw ? Balance.FutureSawMultiplier : 1f;

    void TickMill(float elapsed)
    {
        if (Shore.singleTribeLayout)
        {
            foreach (var shift in Shore.millShifts)
                TickMillSite(shift.cell, shift.workers, ref shift.seconds, elapsed);
        }
        else TickMillSite(Shore.millCell, Shore.sawyers, ref Shore.millSeconds, elapsed);
    }

    void TickMillSite(int cell, int workers, ref float seconds, float elapsed)
    {
        if (workers == 0 || progress.wood < MillLogReserve + MillInput ||
            (!Shore.singleTribeLayout && CargoWaiting(Cargo.Boards))) return;
        int completed = CompleteProductionCycles(ref seconds, elapsed * EffectiveCrew(workers) * MillSpeed, MillCycle);
        int space = StockLimit - progress.boards - Shore.morningCargo[(int)Cargo.Boards];
        int batches = MillBatches(completed, progress.wood - MillLogReserve, space);
        if (batches > 0 && TrySpendStock(Cargo.Logs, batches * MillInput, cell))
            SendCargo(Cargo.Boards, cell, batches * MillOutput);
        if (progress.wood < MillLogReserve + MillInput) seconds = 0f;
    }

    int MillBatches(int cycles, int logs, int space)
    {
        int batches = ProductionBatches(cycles, logs, MillInput);
        return Shore.singleTribeLayout && MillOutput > 0 ? Mathf.Min(batches, Mathf.Max(0, space / MillOutput)) : batches;
    }

    int DeliveryYieldRemainder(int cargo) => Shore.yieldRemainders != null && cargo < Shore.yieldRemainders.Length
        ? Shore.yieldRemainders[cargo] % Balance.LowHappinessYieldDenominator : 0;

    int ForecastMillDelivery(int cell)
    {
        int logs = progress.wood - MillLogReserve;
        int space = StockLimit - progress.boards - Shore.morningCargo[(int)Cargo.Boards];
        bool lowHappiness = LowWorkerHappiness;
        float work = HoursLeft * CampaignHourSeconds * MillSpeed * (lowHappiness ? Balance.LowHappinessWorkMultiplier : 1f);
        int remainder = DeliveryYieldRemainder((int)Cargo.Boards);
        foreach (var shift in Shore.millShifts)
        {
            if (shift.workers == 0 || logs < MillInput) continue;
            int cycles = Mathf.FloorToInt((shift.seconds + work * EffectiveCrew(shift.workers)) / MillCycle);
            int batches = MillBatches(cycles, logs, space);
            int boards = batches * MillOutput;
            if (lowHappiness)
            {
                int scaled = Balance.LowHappinessYieldNumerator * boards + remainder;
                boards = scaled / Balance.LowHappinessYieldDenominator;
                remainder = scaled % Balance.LowHappinessYieldDenominator;
            }
            if (shift.cell == cell) return boards;
            logs -= batches * MillInput;
            space -= boards;
        }
        return 0;
    }

    void TickWoodQueue(float elapsed)
    {
        if (Shore.singleTribeLayout)
        {
            TickMillForest(elapsed);
            return;
        }
        if (Cutters == 0 || CargoWaiting(Cargo.Logs)) return;
        if (Shore.woodQueue.Count == 0) return;
        float work = elapsed * Cutters * LoggingWorkRate * (!Shore.singleTribeLayout && Shore.missedMeals > 0 ? .5f : 1f);

        bool chopped = false;
        while (Shore.woodQueue.Count > 0 && work >= SecondsPerPlot - Shore.cuttingSeconds)
        {
            work -= SecondsPerPlot - Shore.cuttingSeconds;
            int cell = Shore.woodQueue[0];
            Shore.woodQueue.RemoveAt(0);
            Shore.fields.Add(cell);
            Shore.cuttingSeconds = 0;
            world.GetComponent<HexNatureLayer>()?.ClearForBuilding(cell);
            SendCargo(Cargo.Logs, cell, LogsPerPlot);
            chopped = true;
            homesteadNotice = $"Носильщик забрал {LogsPerPlot} брёвен со срубленного участка.";
        }
        if (Shore.woodQueue.Count > 0) Shore.cuttingSeconds += work;
        if (chopped) AudioManager.WoodChop();
    }

    float PlotLogSeconds => Shore.singleTribeLayout ? DailyHours * CampaignHourSeconds / Mathf.Max(1, LogsPerPlot) : SecondsPerPlot / Mathf.Max(1, LogsPerPlot);

    static int AlreadyExtracted(List<SiteExtraction> sites, int cell) =>
        sites?.Find(site => site.cell == cell).taken ?? 0;

    static void RecordExtraction(ref List<SiteExtraction> sites, int cell, int amount)
    {
        sites ??= new List<SiteExtraction>();
        int index = sites.FindIndex(site => site.cell == cell);
        if (index < 0) sites.Add(new SiteExtraction { cell = cell, taken = amount });
        else sites[index] = new SiteExtraction { cell = cell, taken = sites[index].taken + amount };
    }

    bool IsActiveMillPlot(int cell) => Shore.woodQueue.Count > 0 && Shore.woodQueue[0] == cell;

    int ManualWoodRemaining(int cell, bool first)
    {
        int cut = AlreadyExtracted(Shore.manualWood, cell);
        if (first) cut += Mathf.FloorToInt(Shore.work / CampaignHourSeconds);
        else if (IsActiveMillPlot(cell)) cut += Mathf.FloorToInt(Shore.cuttingSeconds / PlotLogSeconds);
        return Mathf.Max(0, LogsPerPlot - cut);
    }

    void HarvestWoodByHand(int cell, bool first, int requested)
    {
        int taken = Unload(Cargo.Logs, Mathf.Min(requested, ManualWoodRemaining(cell, first)));
        if (taken <= 0) return;
        RecordExtraction(ref Shore.manualWood, cell, taken);
        AudioManager.WoodChop();
        if (ManualWoodRemaining(cell, first) > 0) return;

        if (first)
        {
            Shore.manualWood.RemoveAll(site => site.cell == cell);
            ClearFirstForest();
            Shore.work = LoggingWork;
            AdvanceShore(ShoreStep.Port);
        }
        else FinishForestPlot(cell);
    }

    void FinishForestPlot(int cell)
    {
        if (IsActiveMillPlot(cell)) Shore.cuttingSeconds = 0;
        Shore.woodQueue.Remove(cell);
        Shore.manualWood?.RemoveAll(site => site.cell == cell);
        Shore.forestCuts?.RemoveAll(cut => cut.cell == cell);
        if (!Shore.fields.Contains(cell)) Shore.fields.Add(cell);
        world.GetComponent<HexNatureLayer>()?.ClearForBuilding(cell);
    }

    int LoggingCrewAt(int camp) => AlreadyExtracted(Shore.loggingAssignments, camp);

    int LoggingCampFor(int delta) => delta < 0
        ? FacilitySites(Building.LoggingCamp).Where(cell => LoggingCrewAt(cell) > 0).DefaultIfEmpty(-1).First()
        : FacilitySites(Building.LoggingCamp).Where(cell => LoggingCrewAt(cell) < FullWorksiteCrew)
            .OrderByDescending(cell => ForestAt(cell).Count > 0)
            .ThenBy(LoggingCrewAt).DefaultIfEmpty(-1).First();

    bool ChangeLoggingCrew(int camp, int delta)
    {
        int next = LoggingCrewAt(camp) + delta;
        if (!IsFacility(camp, Building.LoggingCamp) || next < 0 || next > FullWorksiteCrew) return false;
        RecordExtraction(ref Shore.loggingAssignments, camp, delta);
        Shore.loggingAssignments.RemoveAll(site => site.taken == 0);
        Shore.loggers += delta;
        return true;
    }

    void RestoreLoggingCamps()
    {
        if (Shore.woodQueue.Count > 0)
        {
            int cell = Shore.woodQueue[0];
            int credited = Mathf.FloorToInt(Shore.cuttingSeconds / CampaignHourSeconds);
            if (credited > 0) RecordExtraction(ref Shore.manualWood, cell, credited);
            Shore.woodQueue.Clear();
            Shore.cuttingSeconds = 0;
        }

        if (!HasLoggingCamp)
        {
            Shore.loggers = Mathf.Min(Cutters, FullWorksiteCrew);
            return;
        }
        if (Cutters > 0 && (Shore.loggingAssignments == null || Shore.loggingAssignments.Count == 0))
            RecordExtraction(ref Shore.loggingAssignments, LoggingCampCell, Mathf.Min(Cutters, FullWorksiteCrew));
        if (Shore.loggingAssignments == null) return;
        for (int i = 0; i < Shore.loggingAssignments.Count; i++)
        {
            var site = Shore.loggingAssignments[i];
            site.taken = Mathf.Min(site.taken, FullWorksiteCrew);
            Shore.loggingAssignments[i] = site;
        }
        Shore.loggers = Shore.loggingAssignments.Sum(site => site.taken);
    }

    List<int> MillForest() => FacilitySites(Building.LoggingCamp).SelectMany(ForestAt).Distinct().ToList();

    readonly HashSet<int> loggingCoverage = new();
    int cachedLoggingRadiusCell = -1;
    int shownLoggingRadiusCell = -1;
    bool shownLoggingRadiusAllowed;
    HashSet<int> cachedLoggingRadius;

    HashSet<int> LoggingRadius(int camp)
    {
        var cells = new HashSet<int> { camp };
        var ring = new List<int> { camp };
        for (int radius = 0; radius < Balance.MillForestRadius && ring.Count > 0; radius++)
            ring = ring.SelectMany(world.Neighbors).Where(cells.Add).ToList();
        return cells;
    }

    void RefreshLoggingCoverage()
    {
        loggingCoverage.Clear();
        foreach (int camp in FacilitySites(Building.LoggingCamp))
            loggingCoverage.UnionWith(LoggingRadius(camp));
        cachedLoggingRadiusCell = -1;
    }

    HashSet<int> PreviewLoggingRadius(int cell)
    {
        if (cachedLoggingRadiusCell != cell || cachedLoggingRadius == null)
        {
            cachedLoggingRadius = LoggingRadius(cell);
            cachedLoggingRadiusCell = cell;
        }
        return cachedLoggingRadius;
    }

    bool LoggingRadiusOverlaps(int cell) => PreviewLoggingRadius(cell).Overlaps(loggingCoverage);

    void ShowLoggingRadius(int cell, bool allowed)
    {
        if (shownLoggingRadiusCell != cell || shownLoggingRadiusAllowed != allowed || !selectionBoundary.gameObject.activeSelf)
            DrawBoundary(PreviewLoggingRadius(cell), allowed ? new Color(.22f,1f,.55f) : new Color(1f,.18f,.12f), loggingCoverage);
        shownLoggingRadiusCell = cell;
        shownLoggingRadiusAllowed = allowed;
    }

    void HideLoggingRadius()
    {
        if (shownLoggingRadiusCell < 0) return;
        selectionBoundary.gameObject.SetActive(false);
        shownLoggingRadiusCell = -1;
    }

    List<int> ForestAt(int camp) => LoggingRadius(camp).Where(cell =>
            distance.ContainsKey(cell) && AvailableForest(cell))
        .OrderBy(cell => (world.CellPosition(cell) - world.CellPosition(camp)).sqrMagnitude)
        .ThenBy(cell => cell).ToList();

    void OpenLoggingCamp(int cell)
    {
        showingCrewList = false;
        SelectShoreWorkplace(cell, WorkerRole.Logging, "Лесопилка");
        DrawSelectionBoundary(LoggingRadius(cell));
    }

    List<int> ForagingForest() => distance.Keys.Where(cell => IsExplored(cell) && AvailableForest(cell))
        .OrderBy(cell => distance[cell]).ThenBy(cell => cell).ToList();

    int ForecastLoggingDelivery(List<int> plots, float rate, int space)
    {
        if (plots.Count == 0 || rate <= 0f) return 0;
        float partial = Shore.forestCuts?.Find(cut => cut.cell == plots[0]).fraction ?? 0f;
        int raw = Mathf.Min(plots.Sum(cell => ManualWoodRemaining(cell, false)),
            Mathf.FloorToInt(HoursLeft * CampaignHourSeconds * rate + partial + .00001f));
        return Mathf.Min(space, ForecastWorkerYield(Cargo.Logs, raw));
    }

    void TickMillForest(float elapsed)
    {
        if (Cutters == 0 || LogsPerPlot == 0) return;
        bool chopped = false;
        if (HasLoggingCamp)
        {
            foreach (int camp in FacilitySites(Building.LoggingCamp))
            {
                int crew = LoggingCrewAt(camp);
                if (crew > 0) Work(ForestAt(camp), elapsed * EffectiveCrew(crew) * LoggingWorkRate / PlotLogSeconds);
            }
        }
        else Work(ForagingForest(), elapsed * EffectiveCrew(Cutters) / (Balance.ShoreLoggingHours * CampaignHourSeconds));
        if (chopped) AudioManager.WoodChop();

        void Work(IEnumerable<int> plots, float work)
        {
            foreach (int cell in plots)
            {
                if (work <= 0f) break;
                int space = StockLimit - progress.wood - Shore.morningCargo[(int)Cargo.Logs];
                if (space <= 0) break;
                int remaining = ManualWoodRemaining(cell, false);
                if (remaining == 0) { FinishForestPlot(cell); continue; }
                Shore.forestCuts ??= new List<ForestCut>();
                int index = Shore.forestCuts.FindIndex(cut => cut.cell == cell);
                float partial = index >= 0 ? Shore.forestCuts[index].fraction : 0f;
                float total = Mathf.Min(remaining, partial + work);
                int logs = Mathf.FloorToInt(total + .00001f);
                while (logs > 0 && ForecastWorkerYield(Cargo.Logs, logs) > space) logs--;
                if (logs < Mathf.FloorToInt(total + .00001f)) total = logs;
                if (logs > 0)
                {
                    if (!QueueWorkerBatch(Cargo.Logs, cell, logs)) break;
                    RecordExtraction(ref Shore.manualWood, cell, logs);
                    chopped = true;
                }
                work -= total - partial;
                if (logs == remaining)
                {
                    FinishForestPlot(cell);
                    continue;
                }
                float fraction = Mathf.Max(0f, total - logs);
                if (index >= 0) Shore.forestCuts[index] = new ForestCut { cell = cell, fraction = fraction };
                else if (fraction > 0f) Shore.forestCuts.Add(new ForestCut { cell = cell, fraction = fraction });
            }
        }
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
