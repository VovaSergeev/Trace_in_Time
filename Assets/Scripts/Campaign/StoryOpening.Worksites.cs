using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static StoryProgress;

public sealed partial class StoryOpening
{
    const int FullWorksiteCrew = 2;
    const string CrewTempo = "1 чел. — полтемпа, 2 — полный";
    float EffectiveCrew(int count) => Shore.singleTribeLayout ? (float)count / FullWorksiteCrew : count;

    int SiteCrewLimit(WorkerRole role) => role is WorkerRole.Flax or WorkerRole.Quarry ? 1 : FullWorksiteCrew;

    int[] FishingWorksites() => FacilitySites(Building.FisheryWorks).OrderBy(cell => cell).ToArray();
    int FishingCapacity => FullWorksiteCrew * Mathf.Max(1, FacilitySites(Building.FisheryWorks).Count());

    int FishingCrewAt(int cell)
    {
        var sites = FishingWorksites();
        int index = Array.IndexOf(sites, cell);
        if (index < 0) return 0;
        return Shore.anglers / sites.Length + (index < Shore.anglers % sites.Length ? 1 : 0);
    }

    bool CanChangeFisheryCrew(int cell, int delta)
    {
        var sites = FishingWorksites();
        if (sites.Length == 0 || cell < 0) return true;
        int index = delta > 0 ? Shore.anglers : Shore.anglers - 1;
        return index >= 0 && sites[index % sites.Length] == cell;
    }

    int FisheryForecast(int cell)
    {
        int pending = Shore.shipments.Where(job => job.cargo == Cargo.Fish && job.route[0] == cell).Sum(job => job.amount);
        int total = ForecastWorkerDelivery(WorkerRole.Fishing, out _);
        int upcoming = Mathf.Max(0, total - Shore.morningCargo[(int)Cargo.Fish]);
        return pending + (Shore.anglers == 0 ? 0 : upcoming * FishingCrewAt(cell) / Shore.anglers);
    }

    bool DeliverFish(int amount)
    {
        var sites = FishingWorksites();
        if (sites.Length == 0) return SendCargo(Cargo.Fish, FishingWorkCell, amount);
        bool delivered = false;
        int remainingWorkers = Shore.anglers;
        foreach (int cell in sites)
        {
            int crew = FishingCrewAt(cell);
            if (crew == 0) continue;
            int share = Mathf.CeilToInt((float)amount * crew / remainingWorkers);
            delivered |= SendCargo(Cargo.Fish, cell, share);
            amount -= share;
            remainingWorkers -= crew;
        }
        return delivered;
    }

    bool HasSiteCrew(WorkerRole role) => Shore.singleTribeLayout &&
        (role is WorkerRole.Sawing or WorkerRole.Flax or WorkerRole.Quarry || role == WorkerRole.Logging && HasLoggingCamp);

    IEnumerable<int> QuarryWorksites()
    {
        if (Shore.quarryFields != null)
            foreach (var field in Shore.quarryFields) yield return field.cell;
        foreach (int cliff in Shore.quarrySites)
            if (Shore.quarryFields?.Any(field => field.cliff == cliff) != true) yield return cliff;
    }

    static int QuarryCliffFor(ShoreState state, int cell)
    {
        int index = state.quarryFields?.FindIndex(field => field.cell == cell) ?? -1;
        return index >= 0 ? state.quarryFields[index].cliff : cell;
    }

    IEnumerable<int> Worksites(WorkerRole role) => role switch
    {
        WorkerRole.Logging => FacilitySites(Building.LoggingCamp),
        WorkerRole.Sawing => FacilitySites(Building.Mill),
        WorkerRole.Flax => FacilitySites(Building.Flax),
        WorkerRole.Quarry => QuarryWorksites(),
        _ => Enumerable.Empty<int>()
    };

    int WorksiteCrew(WorkerRole role, int cell) => role switch
    {
        WorkerRole.Logging => LoggingCrewAt(cell),
        WorkerRole.Sawing => MillShiftAt(cell)?.workers ?? 0,
        WorkerRole.Flax => Shore.flaxAssignments?.Contains(cell) == true ? 1 : 0,
        WorkerRole.Quarry => Shore.quarryAssignments?.Contains(cell) == true ? 1 : 0,
        WorkerRole.Fishing when IsFacility(cell, Building.FisheryWorks) => FishingCrewAt(cell),
        _ => WorkerCount(Shore, role)
    };

    bool CanStaffSite(WorkerRole role, int cell)
    {
        if (WorksiteCrew(role, cell) >= SiteCrewLimit(role)) return false;
        if (role != WorkerRole.Quarry) return true;
        return ActiveQuarryCliff(cell) >= 0;
    }

    int WorksiteFor(WorkerRole role, int delta, int cell)
    {
        if (cell >= 0)
        {
            if (Worksites(role).Contains(cell)) return cell;
            if (role == WorkerRole.Quarry)
                return Worksites(role).Where(site => QuarryCliffFor(Shore, site) == cell)
                    .DefaultIfEmpty(-1).First();
            return -1;
        }

        if (role == WorkerRole.Logging) return LoggingCampFor(delta);
        return Worksites(role).Where(site => delta > 0 ? CanStaffSite(role, site) : WorksiteCrew(role,site) > 0)
            .DefaultIfEmpty(-1).First();
    }

    bool AdjustSiteCrew(WorkerRole role, int cell, int delta)
    {
        if (cell < 0) return false;
        if (role == WorkerRole.Logging) return ChangeLoggingCrew(cell, delta);
        if (role == WorkerRole.Sawing) return ChangeMillCrew(cell, delta);
        var assignments = role == WorkerRole.Flax ? Shore.flaxAssignments : Shore.quarryAssignments;
        if (delta > 0)
        {
            if (!CanStaffSite(role, cell)) return false;
            if (role == WorkerRole.Quarry) SetQuarryCliff(cell, ActiveQuarryCliff(cell));
            assignments.Add(cell);
        }
        else if (!assignments.Remove(cell)) return false;
        if (role == WorkerRole.Flax) Shore.flaxWorkers = assignments.Count;
        else Shore.quarryWorkers = assignments.Count;
        return true;
    }

    void RestoreSiteWorkers()
    {
        Shore.flaxAssignments ??= new List<int>();
        Shore.quarryAssignments ??= new List<int>();
        Shore.ripeFlax ??= new List<int>();
        Shore.quarryWork ??= new List<ForestCut>();
        if (Shore.millShifts == null || Shore.millShifts.Count == 0)
        {
            Shore.millShifts = new List<MillShift>();
            if (Shore.hasMill && (Shore.sawyers > 0 || Shore.millSeconds > 0f))
            {
                Shore.millShifts.Add(new MillShift { cell = Shore.millCell, workers = Shore.sawyers, seconds = Shore.millSeconds });
                Shore.millSeconds = 0f;
                saveAfterRestore = true;
            }
        }
        foreach (var shift in Shore.millShifts)
            shift.workers = Mathf.Min(shift.workers, FullWorksiteCrew);
        Shore.sawyers = Shore.millShifts.Sum(shift => shift.workers);
        Shore.anglers = Mathf.Min(Shore.anglers, FishingCapacity);
        Shore.resinWorkers = Mathf.Min(Shore.resinWorkers, FullWorksiteCrew);
        if (!Shore.siteAssignmentsInitialized)
        {
            Shore.flaxAssignments.AddRange(Worksites(WorkerRole.Flax).Take(Shore.flaxWorkers));
            foreach (int site in QuarryWorksites())
            {
                if (Shore.quarryAssignments.Count >= Shore.quarryWorkers) break;
                if (CanStaffSite(WorkerRole.Quarry, site)) Shore.quarryAssignments.Add(site);
            }
            Shore.siteAssignmentsInitialized = true;
            saveAfterRestore = true;
        }
        Shore.flaxWorkers = Shore.flaxAssignments.Count;
        Shore.quarryWorkers = Shore.quarryAssignments.Count;
        foreach (var deposit in Shore.stoneDeposits ?? Enumerable.Empty<SiteExtraction>())
            if (deposit.taken >= Balance.StonePerDeposit) HideExhaustedRock(deposit.cell);
    }

    bool ValidSiteWorkers(ShoreState state)
    {
        int flax = PrimaryFacility(state, Building.Flax);
        bool IsField(int cell) => cell >= 0 && (cell == flax || ExtraBuildingAt(state, cell) == Building.Flax);
        bool IsQuarry(int cell) => state.quarryFields?.Any(field => field.cell == cell) == true ||
            state.quarrySites?.Contains(cell) == true && state.quarryFields?.Any(field => field.cliff == cell) != true;

        if (state.millShifts?.Count > 0 &&
            (state.millShifts.Any(shift => shift == null ||
                (shift.cell != PrimaryFacility(state, Building.Mill) && ExtraBuildingAt(state, shift.cell) != Building.Mill) ||
                shift.cell < 0 || shift.workers < 0 || !(shift.seconds >= 0f && shift.seconds < MillCycle)) ||
             state.millShifts.Select(shift => shift.cell).Distinct().Count() != state.millShifts.Count ||
             state.millShifts.Sum(shift => (long)shift.workers) != state.sawyers))
            return false;

        if (state.siteAssignmentsInitialized)
        {
            var flaxAssigned = state.flaxAssignments ?? new List<int>();
            var quarryAssigned = state.quarryAssignments ?? new List<int>();
            if (flaxAssigned.Count != state.flaxWorkers || !flaxAssigned.All(IsField) ||
                flaxAssigned.Distinct().Count() != flaxAssigned.Count ||
                quarryAssigned.Count != state.quarryWorkers || !quarryAssigned.All(IsQuarry) ||
                quarryAssigned.Select(cell => QuarryCliffFor(state, cell)).Distinct().Count() != quarryAssigned.Count)
                return false;
        }

        return (state.ripeFlax == null || state.ripeFlax.All(IsField) &&
                state.ripeFlax.Distinct().Count() == state.ripeFlax.Count) &&
            (state.quarryWork == null || state.quarryWork.Select(entry => entry.cell).Distinct().Count() == state.quarryWork.Count &&
                state.quarryWork.All(entry => QuarryApproach(entry.cell) >= 0 && entry.fraction >= 0f && entry.fraction <= 1f));
    }

    static Cargo WorksiteCargo(WorkerRole role) => role switch
    {
        WorkerRole.Logging => Cargo.Logs,
        WorkerRole.Sawing => Cargo.Boards,
        WorkerRole.Flax => Cargo.Flax,
        _ => Cargo.Stone
    };

    int ForecastSiteDelivery(WorkerRole role, int site, out Cargo cargo)
    {
        cargo = WorksiteCargo(role);
        int crew = WorksiteCrew(role, site);
        if (crew == 0) return 0;
        int space = Mathf.Max(0, StockLimit - StockBalance(cargo) - Shore.morningCargo[(int)cargo]);
        if (role == WorkerRole.Sawing) return ForecastMillDelivery(site);
        if (role == WorkerRole.Flax)
        {
            int harvest = ForecastWorkerYield(cargo, Balance.FlaxPerField);
            return space >= harvest ? harvest : 0;
        }
        if (role == WorkerRole.Quarry)
        {
            int cliff = ActiveQuarryCliff(site);
            if (cliff < 0) return 0;
            int batch = ForecastWorkerYield(cargo, QuarryBatch(cliff));
            return space >= batch ? batch : 0;
        }

        return ForecastLoggingDelivery(ForestAt(site), EffectiveCrew(crew) * LoggingWorkRate / PlotLogSeconds, space);
    }

    int PendingFlaxHarvest()
    {
        int space = Mathf.Max(0, StockLimit - Shore.flax - Shore.morningCargo[(int)Cargo.Flax]);
        return Mathf.Min(space, ForecastWorkerYield(Cargo.Flax, Shore.flaxAssignments.Count * Balance.FlaxPerField));
    }

    void GrowAndHarvestFlax()
    {
        foreach (int field in Worksites(WorkerRole.Flax))
            if (!Shore.ripeFlax.Contains(field)) Shore.ripeFlax.Add(field);

        foreach (int field in Shore.flaxAssignments)
        {
            int space = StockLimit - Shore.flax - Shore.morningCargo[(int)Cargo.Flax];
            if (space < ForecastWorkerYield(Cargo.Flax, Balance.FlaxPerField)) break;
            if (Shore.ripeFlax.Contains(field) && QueueWorkerBatch(Cargo.Flax, field, Balance.FlaxPerField))
                Shore.ripeFlax.Remove(field);
        }
    }

    int ActiveQuarryCliff(int site)
    {
        int current = QuarryCliffFor(Shore, site);
        bool Available(int cliff) => world.IsMountain(cliff) && IsExplored(cliff) && StoneRemaining(cliff) > 0 &&
            !Shore.quarryAssignments.Any(workerSite => workerSite != site && QuarryCliffFor(Shore, workerSite) == cliff);
        if (Available(current)) return current;
        if (!HasQuarryField(site)) return -1;
        return world.Neighbors(site).Where(Available).OrderBy(cliff => cliff).DefaultIfEmpty(-1).First();
    }

    void SetQuarryCliff(int site, int cliff)
    {
        int index = Shore.quarryFields?.FindIndex(field => field.cell == site) ?? -1;
        if (index < 0 || cliff < 0) return;
        int previous = Shore.quarryFields[index].cliff;
        if (previous == cliff) return;
        Shore.quarryFields[index] = new QuarryField { cell = site, cliff = cliff };
        if (!Shore.quarryFields.Any(field => field.cliff == previous)) Shore.quarrySites.Remove(previous);
        if (!Shore.quarrySites.Contains(cliff)) Shore.quarrySites.Add(cliff);
    }

    string QuarryShiftLabel(int site)
    {
        int cliff = ActiveQuarryCliff(site);
        if (cliff < 0) return "В радиусе 1 гекса нет камня";
        int extracted = AlreadyExtracted(Shore.stoneDeposits, cliff);
        int shifts = Enumerable.Range(1, Balance.QuarryBatchesPerRock)
            .Count(cycle => Mathf.CeilToInt((float)Balance.StonePerDeposit * cycle / Balance.QuarryBatchesPerRock) > extracted);
        return $"1 рабочий · до обвала осталось партий: {shifts}";
    }

    int QuarryBatch(int cliff)
    {
        int mined = AlreadyExtracted(Shore.stoneDeposits, cliff);
        for (int cycle = 1; cycle <= Balance.QuarryBatchesPerRock; cycle++)
        {
            int target = Mathf.CeilToInt((float)Balance.StonePerDeposit * cycle / Balance.QuarryBatchesPerRock);
            if (target > mined) return target - mined;
        }
        return 0;
    }

    void HideExhaustedRock(int cliff) => world.GetComponent<HexNatureLayer>()?.ClearForBuilding(cliff);

    void HarvestQuarries()
    {
        foreach (int site in Shore.quarryAssignments.ToArray())
        {
            int cliff = ActiveQuarryCliff(site);
            if (cliff < 0)
            {
                AdjustSiteCrew(WorkerRole.Quarry, site, -1);
                continue;
            }

            SetQuarryCliff(site, cliff);
            int pile = QuarryBatch(cliff);
            if (pile <= 0 || !QueueWorkerBatch(Cargo.Stone, site, pile)) continue;

            Shore.quarryWork.RemoveAll(entry => entry.cell == cliff);
            RecordExtraction(ref Shore.stoneDeposits, cliff, pile);
            if (StoneRemaining(cliff) > 0) continue;

            HideExhaustedRock(cliff);
            SiteNotice(cliff, "Скала обрушилась", "Stone");
            int next = ActiveQuarryCliff(site);
            if (next >= 0) SetQuarryCliff(site, next);
            else AdjustSiteCrew(WorkerRole.Quarry, site, -1);
        }
    }
}
