using System;
using System.Collections.Generic;

[Serializable]
internal sealed class StoryProgress
{
    internal const int SaveVersion = 8;

    public int version = SaveVersion, seed, width, height, cell, stage;
    public string terrain;
    public int hours = CampaignConfig.Defaults.DailyHours, wood = 6, food = 6;
    public int day = 1, pickedBushes;
    public int trust = 60, helperHunger;
    public bool logging, cutters, sawyers;
    public float shiftSeconds;
    public Method farm, fishery;
    public bool farmers, fishers;
    public int farmBuiltDay, lastCatch, lastHarvest;
    public bool metVillage, repairAccepted, dockRepaired, yardOpen, helperGranted, hasHelper;
    public Method camp, shop;
    public int campCell = -1, shopCell = -1, boards, trace;
    public ShoreState shore;
    public IslandVoyage.SaveData worldState;

    internal bool TryAdvanceShore(ShoreStep next)
    {
        if (!CanAdvanceShore(shore.step, next)) return false;
        shore.step = next;
        return true;
    }

    private static bool CanAdvanceShore(ShoreStep current, ShoreStep next) => current switch
    {
        ShoreStep.Wake or ShoreStep.Forest => next == ShoreStep.Solo,
        ShoreStep.Solo => next == ShoreStep.Language,
        ShoreStep.Language => next == ShoreStep.Village,
        ShoreStep.Village => next == ShoreStep.Talk,
        ShoreStep.Talk => next == ShoreStep.Crew,
        ShoreStep.Crew => next == ShoreStep.Port,
        ShoreStep.Port => next == ShoreStep.Angler || next == ShoreStep.House,
        ShoreStep.Angler => next == ShoreStep.House,
        ShoreStep.House => next == ShoreStep.Settled,
        _ => false
    };

    internal enum Method { None, Local, Future }
    internal enum RepairGather { None, Wood, Stone }
    internal enum ConstructionBriefing { None, WaitingForCrew, InDialogue, Complete }


    internal enum ShoreStep
    {
        Wake = 0, Forest = 1, Solo = 2, Language = 3, Village = 4, Talk = 5,
        Crew = 6, Port = 7, Angler = 8, House = 9, Settled = 10
    }

    [Serializable]
    internal struct QuarryField
    {
        public int cliff, cell;
    }

    [Serializable]
    internal struct PlacedFacility
    {
        public int cell, kind;
    }

    [Serializable]
    internal struct ForestCut
    {
        public int cell;
        public float fraction;
    }

    [Serializable]
    internal struct SiteExtraction
    {
        public int cell, taken;
    }

    [Serializable]
    internal sealed class MillShift
    {
        public int cell, workers;
        public float seconds;
    }

    [Serializable]
    internal sealed class ShoreState
    {
        public ShoreStep step;
        public bool scatterVillage, reedAlliance, oakAlliance;
        public bool singleTribeLayout, keeperBriefed, preferNaturalStone, elderThanksPending;
        public ConstructionBriefing constructionBriefing;
        public RepairGather repairGather;
        public float repairWoodSeconds, repairStoneSeconds;
        public int resumeSpeed = 1;
        public int budgetVersion, usedHours;
        public DaySummary daySummary;
        public int[] morningCargo;
        public int welfareVersion, happiness, departed, restedNights;
        public bool nightShift;
        public float lostSleep;
        public int[] yieldRemainders;
        public int reedSite, oakSite;
        public int lastReedSupplyDay, lastOakSupplyDay;
        public int warehouseSite, flaxSite, flaxWorkers, flax, rope, canvas;
        public List<WarehouseStock> warehouseStocks;
        public List<TraceCharge> traceCharges;
        public float flaxSeconds, resinSeconds;
        public int resin, yardStage;
        public float activeCampaignSeconds;
        public bool hasCampaignClock;
        public bool resinAgreement;
        public bool weave;
        public List<Shipment> shipments;
        public List<long> trails;
        public List<int> planks, extraWarehouses;

        public int portSitePlusOne, firstHouseSitePlusOne, loggingCampSitePlusOne, craftWorkshopSitePlusOne;
        public int fisheryWorksSitePlusOne;
        public float work, fishSeconds, daySeconds;
        public int speed = 1;
        public List<int> woodQueue, fields, houses, meadows;
        public bool hasMill, millStaffed;
        public bool manualWorkers;
        public int loggers, anglers, sawyers;
        public int millCell;
        public float millSeconds;
        public List<MillShift> millShifts;
        public float cuttingSeconds;
        public List<SiteExtraction> manualWood, stoneDeposits, loggingAssignments;
        public List<PlacedFacility> facilities;
        public List<ForestCut> forestCuts;
        public int fishCaughtToday;
        public bool siteAssignmentsInitialized;
        public List<int> flaxAssignments, quarryAssignments, ripeFlax;
        public List<ForestCut> quarryWork;

        public bool quarryBuilt;
        public bool generatedWithCliffs, spreadResources, villageDistrict;
        public int[] resinHarvested;
        public bool exploration;
        public List<int> exploredCells;
        public int lastVillageTradeDay;
        public List<int> quarrySites;
        public List<QuarryField> quarryFields;
        public bool sawHint, canvasHint, futureSaw, futureHoist;
        public int blocks, quarryWorkers, resinWorkers, saplingSite, matureDay;
        public float quarrySeconds;
        public bool expeditionStarted;
        public bool expeditionReached;
        public bool expeditionFinaleSeen;
        public int families, missedMeals;
        public int questRecruits, waitingRecruits, offerDay, completedQuestDay;
        public int dailyOrder;
        public bool orderAccepted;
        public string nightReport;
    }

    [Serializable]
    internal sealed class DaySummary
    {
        public int day, initialTrust, initialTrace;
        public int[] gathered;
        public List<string> events;
    }

    [Serializable]
    internal sealed class WarehouseStock
    {
        public int cell;
        public int[] amounts;
    }

    [Serializable]
    internal struct TraceCharge
    {
        public int building, amount;
    }

    internal enum Cargo { Logs, Fish, Boards, Flax, Rope, Canvas, Resin, Stone }

    [Serializable]
    internal sealed class Shipment
    {
        public Cargo cargo;
        public int amount, edge;
        public float walked;
        public bool awaitingRoute;
        public bool AtWarehouse => !awaitingRoute && edge + 1 == route.Count;
        public List<int> route;
    }
}
