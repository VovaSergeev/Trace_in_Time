using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Archipelago/Баланс игры", fileName = "GameBalanceConfig")]
public sealed class GameBalanceConfig : ScriptableObject
{
    [Serializable]
    internal sealed class Values
    {
        [Header("Постройки и склад")]
        [SerializeField, Tooltip("Брёвна на рыбацкий причал.")] private int portLogs = 8;
        [UnityEngine.Serialization.FormerlySerializedAs("fisheryWorksLogs")]
        [SerializeField, Tooltip("Доски на рыбацкую верфь.")] private int fisheryWorksBoards = 8;
        [SerializeField, Tooltip("Игровых часов на рыбацкую верфь.")] private int fisheryWorksHours = 2;
        [SerializeField, Tooltip("Минимальная стадия кампании для рыбацкой верфи: 6 — рабочие, 10 — поселение.")] private int fisheryWorksStage = 10;
        [SerializeField, Tooltip("Рабочих часов на бревно при заготовке без постройки.")] private int shoreLoggingHours = 3;
        [SerializeField, Tooltip("Радиус работы лесорубов от лесопилки в гексах.")] private int millForestRadius = 2;
        [SerializeField, Tooltip("Рабочих часов одного лесоруба на бревно рядом с лесопилкой.")] private int millLoggingHours = 1;
        [SerializeField, Tooltip("Всего единиц камня в одной скале.")] private int stonePerDeposit = 24;
        [SerializeField, Tooltip("Полных циклов добычи до обрушения горного гекса.")] private int quarryBatchesPerRock = 3;
        [SerializeField, Tooltip("Лён с одного созревшего поля за смену.")] private int flaxPerField = 12;
        [SerializeField, Tooltip("Лимит улова на острове за день, общий для игрока и работников.")] private int islandFishPerDay = 28;
        [SerializeField, Tooltip("Рабочих часов на улов с берега без постройки.")] private int shoreFishingHours = 3;
        [SerializeField, Tooltip("Рыба за рабочий час на рыбацкой верфи.")] private int fisheryWorksYield = 2;
        [SerializeField, Tooltip("Брёвна на дом.")] private int houseLogs = 4;
        [SerializeField, Tooltip("Брёвна на пильню.")] private int millLogs = 4;
        [SerializeField, Tooltip("Камень на основание пильни.")] private int millStone = 2;
        [UnityEngine.Serialization.FormerlySerializedAs("loggingCampLogs")]
        [SerializeField, Tooltip("Доски на здание для рубки леса.")] private int loggingCampBoards = 8;
        [UnityEngine.Serialization.FormerlySerializedAs("craftWorkshopLogs")]
        [SerializeField, Tooltip("Доски на мастерскую для ручного изготовления канатов и парусины.")] private int craftWorkshopBoards = 10;
        [SerializeField, Tooltip("Единицы льна на один канат или парусину.")] private int craftFlaxPerItem = 2;
        [SerializeField, Tooltip("Канатов за одну партию.")] private int ropeBatch = 3;
        [SerializeField, Tooltip("Парусины за одну партию.")] private int canvasBatch = 2;
        [SerializeField, Tooltip("Брёвна на дополнительный склад.")] private int warehouseLogs = 6;
        [SerializeField, Tooltip("Доски на льняной двор.")] private int flaxYardBoards = 4;
        [SerializeField, Tooltip("Доски на клетку дощатого настила.")] private int plankPathBoards = 1;
        [UnityEngine.Serialization.FormerlySerializedAs("quarryBoards")]
        [SerializeField, Tooltip("Брёвна на каменоломню.")] private int quarryLogs = 4;
        [SerializeField, Tooltip("Игровых часов на постройку из каталога.")] private int constructionHours = 2;
        [SerializeField, Tooltip("Через сколько дней растёт расход рыбы на ужин.")] private int mealIncreaseEveryDays = 3;
        [SerializeField, Tooltip("Дополнительных порций рыбы на каждую ступень расхода.")] private int mealIncreaseBy = 1;
        [SerializeField, Tooltip("Ёмкость одного склада на каждый вид ресурса.")] private int warehouseCapacity = 24;

        [Header("Лес и рыбалка")]
        [SerializeField, Tooltip("Брёвна с полностью вырубленного участка.")] private int logsPerPlot = 12;
        [SerializeField, Tooltip("Секунды работы для полного лесного участка.")] private float secondsPerPlot = 120f;
        [SerializeField, Tooltip("Объём работ на первом участке племенного поселения.")] private float firstPlotWork = 120f;
        [SerializeField, Tooltip("Предел работы героя до назначения лесорубов.")] private float soloWorkLimit = 92f;
        [SerializeField, Tooltip("Брёвна за час ручной рубки. Время задачи округляется вверх.")] private float manualLogsPerHour = 3f;
        [SerializeField, Tooltip("Игровых дней до созревания посаженного леса.")] private int forestRegrowthDays = 3;
        [SerializeField, Tooltip("Игровых часов на посадку.")] private int plantForestHours = 1;
        [SerializeField, Tooltip("Секунды работы на улов в старой ветке производства.")] private float legacyCatchSeconds = 18f;
        [SerializeField, Tooltip("Рыба за улов рабочего до назначения рыбака на причал.")] private int shoreCatchYield = 2;
        [SerializeField, Tooltip("Рыба за улов рабочего на причале.")] private int portCatchYield = 2;
        [SerializeField, Tooltip("Рыба за улов рабочего на учебном причале кампании.")] private int campaignPortCatchYield = 4;
        [SerializeField, Tooltip("Рыба за улов после союза с людьми камыша.")] private int alliedCatchYield = 3;
        [SerializeField, Tooltip("Рыба за ручную ловлю.")] private int manualCatchYield = 2;
        [SerializeField, Tooltip("Игровых часов на сеанс ручной ловли.")] private int manualCatchHours = 1;

        [Header("Лесопилка, лён, камень и смола")]
        [SerializeField, Tooltip("Брёвна на цикл лесопилки.")] private int millInputLogs = 2;
        [SerializeField, Tooltip("Доски за цикл лесопилки.")] private int millOutputBoards = 2;
        [SerializeField, Tooltip("Доски за цикл после союза с Дубравичами.")] private int alliedMillBoards = 3;
        [SerializeField, Tooltip("Секунды работы на цикл лесопилки.")] private float millCycleSeconds = 18f;
        [SerializeField, Tooltip("Множитель скорости пилы по чертежу.")] private float futureSawMultiplier = 2f;
        [SerializeField, Tooltip("Секунды работы на цикл льняного двора.")] private float flaxCycleSeconds = 8f;
        [SerializeField, Tooltip("Лён с цикла выращивания.")] private int flaxPerBatch = 2;
        [SerializeField, Tooltip("Секунды работы на цикл сбора смолы.")] private float resinCycleSeconds = 8f;
        [SerializeField, Tooltip("Запас смолы на одном участке.")] private int resinPerSite = 8;
        [SerializeField, Tooltip("Максимум смолы за одно ручное действие.")] private int manualResinLimit = 2;
        [SerializeField, Tooltip("Единицы счётчика каменоломни на один камень. Темп племенной ветки зависит от длины игрового часа.")] private float quarryWorkPerStone = 18f;

        [Header("Доставка")]
        [SerializeField, Tooltip("Базовая скорость доставки носильщиком.")] private float carrySpeed = 3.5f;
        [SerializeField, Tooltip("Множитель скорости носильщика по тропе.")] private float trailSpeedMultiplier = 1.15f;
        [SerializeField, Tooltip("Множитель скорости носильщика по настилу.")] private float plankSpeedMultiplier = 1.5f;

        [Header("Разведка")]
        [SerializeField, Tooltip("Радиус обзора клеток с корабля. Главный профиль использует сценовое значение 20.")] private float shipVisionRadius = 5f;
        [SerializeField, Tooltip("Расстояние от корабля до кромки для обнаружения острова.")] private float islandSight = 18f;
        [SerializeField, Tooltip("Количество колец клеток, открываемых при первой высадке.")] private int landingRevealRings = 2;
        [SerializeField, Tooltip("Радиус открытия клеток выбранного фронтира разведки.")] private int scoutRadius = 2;
        [SerializeField, Tooltip("Игровых часов на исследование фронтира.")] private int scoutHours = 2;
        [SerializeField, Tooltip("Секунд до применения результата при показе разведки.")] private float scoutDelay = 1.4f;

        [Header("Жители")]
        [SerializeField, Tooltip("Максимум рабочих первого острова для дневных просьб.")] private int firstIslandWorkerLimit = 8;
        [SerializeField, Tooltip("Число рабочих после восстановления верфи.")] private int initialResidents = 2;
        [SerializeField, Tooltip("Сколько жителей входит в заселяющуюся семью.")] private int familySize = 2;
        [SerializeField, Tooltip("Число спальных мест в доме.")] private int bedsPerHouse = 4;
        [SerializeField, Tooltip("Исходное довольство поселения.")] private int initialHappiness = 75;
        [SerializeField, Tooltip("Порог снижения скорости и выработки.")] private int workHappinessThreshold = 50;
        [SerializeField, Tooltip("Ниже этого довольства житель может уйти.")] private int departureHappinessThreshold = 20;
        [SerializeField, Tooltip("Множитель скорости работ при низком довольстве.")] private float lowHappinessWorkMultiplier = 1f;
        [SerializeField, Tooltip("Числитель штрафа выработки. Остаток сохраняется между поставками.")] private int lowHappinessYieldNumerator = 1;
        [SerializeField, Tooltip("Знаменатель штрафа выработки. Не менять у уже начатой кампании.")] private int lowHappinessYieldDenominator = 2;
        [SerializeField, Tooltip("Прирост довольства за благополучную ночь.")] private int restedHappinessGain = 6;
        [SerializeField, Tooltip("Потеря довольства на жителя без кровати.")] private int missingBedPenalty = 3;
        [SerializeField, Tooltip("Потеря довольства за пропущенный ужин.")] private int missedMealPenalty = 4;
        [SerializeField, Tooltip("Сколько спокойных ночей нужно для возвращения жителя.")] private int requiredRestedNights = 2;
        [SerializeField, Tooltip("Рыба для возвращения жителя на человека, включая возвращающегося.")] private int returnFishPerResident = 2;
        [SerializeField, Tooltip("Потеря доверия старейшины при уходе жителя.")] private int departureTrustPenalty = 10;

        [Header("Рыночный обмен и дневные просьбы")]
        [SerializeField, Tooltip("Игровых часов на обмен в деревне.")] private int marketTradeHours = 1;
        [SerializeField, Tooltip("Брёвна в первой сделке.")] private int marketLogsForFish = 4;
        [SerializeField, Tooltip("Рыба в первой сделке.")] private int marketFishFromLogs = 5;
        [SerializeField, Tooltip("Рыба во второй сделке.")] private int marketFishForLogs = 6;
        [SerializeField, Tooltip("Брёвна во второй сделке.")] private int marketLogsFromFish = 4;
        [SerializeField, Tooltip("Доски в третьей сделке.")] private int marketBoardsForRope = 4;
        [SerializeField, Tooltip("Канаты в третьей сделке.")] private int marketRopeFromBoards = 2;
        [SerializeField, Tooltip("Рыба для ужина мастеров.")] private int supperOrderFish = 2;
        [SerializeField, Tooltip("Рыба для провианта рыбаков.")] private int netsOrderFish = 3;
        [SerializeField, Tooltip("Брёвна для просьбы о дровах.")] private int firewoodOrderLogs = 3;
        [SerializeField, Tooltip("Доски для просьбы о настиле.")] private int planksOrderBoards = 2;
        [SerializeField, Tooltip("Парусина для просьбы о лодке.")] private int sailclothOrderCloth = 1;
        [SerializeField, Tooltip("Доски, требуемые людям камыша.")] private int reedSupplyBoards = 4;
        [SerializeField, Tooltip("Рыба, требуемая Дубравичам.")] private int oakSupplyFish = 8;

        [Header("Ферма и промысел в старой ветке кампании")]
        [SerializeField, Tooltip("Брёвна на ферму в старой ветке.")] private int farmLogs = 6;
        [SerializeField, Tooltip("Игровых часов на ферму в старой ветке.")] private int farmHours = 3;
        [SerializeField, Tooltip("Брёвна на промысел в старой ветке.")] private int fisheryLogs = 4;
        [SerializeField, Tooltip("Игровых часов на промысел в старой ветке.")] private int fisheryHours = 2;
        [SerializeField, Tooltip("Брёвна на переоснащение фермы или промысла.")] private int foodRefitLogs = 2;
        [SerializeField, Tooltip("Игровых часов на переоснащение фермы или промысла.")] private int foodRefitHours = 1;
        [SerializeField, Tooltip("Еда за поставку местной фермы.")] private int localFarmYield = 7;
        [SerializeField, Tooltip("Еда за поставку фермы по чертежу.")] private int futureFarmYield = 10;
        [SerializeField, Tooltip("Еда за поставку местного промысла.")] private int localFisheryYield = 5;
        [SerializeField, Tooltip("Еда за поставку промысла по чертежу.")] private int futureFisheryYield = 7;

        [Header("Лагерь, мастерская и сбор в старой ветке кампании")]
        [SerializeField, Tooltip("Брёвна на лагерь или мастерскую в старой ветке.")] private int campAndWorkshopLogs = 4;
        [SerializeField, Tooltip("Игровых часов на местный вариант лагеря или мастерской.")] private int localConstructionHours = 2;
        [SerializeField, Tooltip("Игровых часов на вариант лагеря или мастерской по чертежу.")] private int futureConstructionHours = 1;
        [SerializeField, Tooltip("Брёвна на переоснащение мастерской.")] private int workshopRefitLogs = 2;
        [SerializeField, Tooltip("Игровых часов на переоснащение мастерской.")] private int workshopRefitHours = 1;
        [SerializeField, Tooltip("Секунды симуляции на смену производства в старой ветке.")] private float industryShiftSeconds = 18f;
        [SerializeField, Tooltip("Игровые часы, списываемые за смену производства.")] private int industryShiftHours = 1;
        [SerializeField, Tooltip("Брёвна на старую лесозаготовку.")] private int loggingSiteLogs = 4;
        [SerializeField, Tooltip("Игровых часов на старую лесозаготовку.")] private int loggingSiteHours = 2;
        [SerializeField, Tooltip("Дерево за смену лесозаготовки.")] private int legacyLoggingYield = 4;
        [SerializeField, Tooltip("Доски на партию в старой мастерской.")] private int workshopBoardOutput = 4;
        [SerializeField, Tooltip("Дерево на партию местной мастерской.")] private int localWorkshopInput = 6;
        [SerializeField, Tooltip("Дерево на партию мастерской по чертежу.")] private int futureWorkshopInput = 4;
        [SerializeField, Tooltip("Игровых часов на ручную партию местной мастерской.")] private int localWorkshopHours = 2;
        [SerializeField, Tooltip("Игровых часов на ручную партию мастерской по чертежу.")] private int futureWorkshopHours = 1;
        [SerializeField, Tooltip("Допустимое число старых бригад без помощника.")] private int soloStaffCapacity = 1;
        [SerializeField, Tooltip("Допустимое число старых бригад с помощником.")] private int helperStaffCapacity = 2;
        [SerializeField, Tooltip("Еда с ягодного куста.")] private int forageBerryYield = 3;
        [SerializeField, Tooltip("Дерево с ручного сбора веток.")] private int forageWoodYield = 4;
        [SerializeField, Tooltip("Еда с ручной рыбалки в старом береговом цикле.")] private int forageFishYield = 2;
        [SerializeField, Tooltip("Игровых часов на ручной сбор в старом береговом цикле.")] private int forageHours = 1;

        internal int PortLogs => portLogs;
        internal int FisheryWorksBoards => fisheryWorksBoards;
        internal int FisheryWorksHours => fisheryWorksHours;
        internal int FisheryWorksStage => fisheryWorksStage;
        internal int ShoreLoggingHours => shoreLoggingHours;
        internal int MillForestRadius => millForestRadius;
        internal int MillLoggingHours => millLoggingHours;
        internal int StonePerDeposit => stonePerDeposit;
        internal int QuarryBatchesPerRock => quarryBatchesPerRock;
        internal int FlaxPerField => flaxPerField;
        internal int IslandFishPerDay => islandFishPerDay;
        internal int ShoreFishingHours => shoreFishingHours;
        internal int FisheryWorksYield => fisheryWorksYield;
        internal int HouseLogs => houseLogs;
        internal int MillLogs => millLogs;
        internal int MillStone => millStone;
        internal int LoggingCampBoards => loggingCampBoards;
        internal int CraftWorkshopBoards => craftWorkshopBoards;
        internal int CraftFlaxPerItem => craftFlaxPerItem;
        internal int RopeBatch => ropeBatch;
        internal int CanvasBatch => canvasBatch;
        internal int WarehouseLogs => warehouseLogs;
        internal int FlaxYardBoards => flaxYardBoards;
        internal int PlankPathBoards => plankPathBoards;
        internal int QuarryLogs => quarryLogs;
        internal int ConstructionHours => constructionHours;
        internal int MealIncreaseEveryDays => mealIncreaseEveryDays;
        internal int MealIncreaseBy => mealIncreaseBy;
        internal int WarehouseCapacity => warehouseCapacity;
        internal int LogsPerPlot => logsPerPlot;
        internal float SecondsPerPlot => secondsPerPlot;
        internal float FirstPlotWork => firstPlotWork;
        internal float SoloWorkLimit => soloWorkLimit;
        internal float ManualLogsPerHour => manualLogsPerHour;
        internal int ForestRegrowthDays => forestRegrowthDays;
        internal int PlantForestHours => plantForestHours;
        internal float LegacyCatchSeconds => legacyCatchSeconds;
        internal int ShoreCatchYield => shoreCatchYield;
        internal int PortCatchYield => portCatchYield;
        internal int CampaignPortCatchYield => campaignPortCatchYield;
        internal int AlliedCatchYield => alliedCatchYield;
        internal int ManualCatchYield => manualCatchYield;
        internal int ManualCatchHours => manualCatchHours;
        internal int MillInputLogs => millInputLogs;
        internal int MillOutputBoards => millOutputBoards;
        internal int AlliedMillBoards => alliedMillBoards;
        internal float MillCycleSeconds => millCycleSeconds;
        internal float FutureSawMultiplier => futureSawMultiplier;
        internal float FlaxCycleSeconds => flaxCycleSeconds;
        internal int FlaxPerBatch => flaxPerBatch;
        internal float ResinCycleSeconds => resinCycleSeconds;
        internal int ResinPerSite => resinPerSite;
        internal int ManualResinLimit => manualResinLimit;
        internal float QuarryWorkPerStone => quarryWorkPerStone;
        internal float CarrySpeed => carrySpeed;
        internal float TrailSpeedMultiplier => trailSpeedMultiplier;
        internal float PlankSpeedMultiplier => plankSpeedMultiplier;
        internal float ShipVisionRadius => shipVisionRadius;
        internal float IslandSight => islandSight;
        internal int LandingRevealRings => landingRevealRings;
        internal int ScoutRadius => scoutRadius;
        internal int ScoutHours => scoutHours;
        internal float ScoutDelay => scoutDelay;
        internal int FirstIslandWorkerLimit => firstIslandWorkerLimit;
        internal int InitialResidents => initialResidents;
        internal int FamilySize => familySize;
        internal int BedsPerHouse => bedsPerHouse;
        internal int InitialHappiness => initialHappiness;
        internal int WorkHappinessThreshold => workHappinessThreshold;
        internal int DepartureHappinessThreshold => departureHappinessThreshold;
        internal float LowHappinessWorkMultiplier => lowHappinessWorkMultiplier;
        internal int LowHappinessYieldNumerator => lowHappinessYieldNumerator;
        internal int LowHappinessYieldDenominator => lowHappinessYieldDenominator;
        internal int RestedHappinessGain => restedHappinessGain;
        internal int MissingBedPenalty => missingBedPenalty;
        internal int MissedMealPenalty => missedMealPenalty;
        internal int RequiredRestedNights => requiredRestedNights;
        internal int ReturnFishPerResident => returnFishPerResident;
        internal int DepartureTrustPenalty => departureTrustPenalty;
        internal int MarketTradeHours => marketTradeHours;
        internal int MarketLogsForFish => marketLogsForFish;
        internal int MarketFishFromLogs => marketFishFromLogs;
        internal int MarketFishForLogs => marketFishForLogs;
        internal int MarketLogsFromFish => marketLogsFromFish;
        internal int MarketBoardsForRope => marketBoardsForRope;
        internal int MarketRopeFromBoards => marketRopeFromBoards;
        internal int SupperOrderFish => supperOrderFish;
        internal int NetsOrderFish => netsOrderFish;
        internal int FirewoodOrderLogs => firewoodOrderLogs;
        internal int PlanksOrderBoards => planksOrderBoards;
        internal int SailclothOrderCloth => sailclothOrderCloth;
        internal int ReedSupplyBoards => reedSupplyBoards;
        internal int OakSupplyFish => oakSupplyFish;
        internal int FarmLogs => farmLogs;
        internal int FarmHours => farmHours;
        internal int FisheryLogs => fisheryLogs;
        internal int FisheryHours => fisheryHours;
        internal int FoodRefitLogs => foodRefitLogs;
        internal int FoodRefitHours => foodRefitHours;
        internal int LocalFarmYield => localFarmYield;
        internal int FutureFarmYield => futureFarmYield;
        internal int LocalFisheryYield => localFisheryYield;
        internal int FutureFisheryYield => futureFisheryYield;
        internal int CampAndWorkshopLogs => campAndWorkshopLogs;
        internal int LocalConstructionHours => localConstructionHours;
        internal int FutureConstructionHours => futureConstructionHours;
        internal int WorkshopRefitLogs => workshopRefitLogs;
        internal int WorkshopRefitHours => workshopRefitHours;
        internal float IndustryShiftSeconds => industryShiftSeconds;
        internal int IndustryShiftHours => industryShiftHours;
        internal int LoggingSiteLogs => loggingSiteLogs;
        internal int LoggingSiteHours => loggingSiteHours;
        internal int LegacyLoggingYield => legacyLoggingYield;
        internal int WorkshopBoardOutput => workshopBoardOutput;
        internal int LocalWorkshopInput => localWorkshopInput;
        internal int FutureWorkshopInput => futureWorkshopInput;
        internal int LocalWorkshopHours => localWorkshopHours;
        internal int FutureWorkshopHours => futureWorkshopHours;
        internal int SoloStaffCapacity => soloStaffCapacity;
        internal int HelperStaffCapacity => helperStaffCapacity;
        internal int ForageBerryYield => forageBerryYield;
        internal int ForageWoodYield => forageWoodYield;
        internal int ForageFishYield => forageFishYield;
        internal int ForageHours => forageHours;

        internal Values Validated(ConfigValidation check)
        {
            var copy = (Values)MemberwiseClone();
            copy.portLogs = check.AtLeast(portLogs, nameof(portLogs));
            copy.fisheryWorksBoards = check.AtLeast(fisheryWorksBoards, nameof(fisheryWorksBoards));
            copy.fisheryWorksHours = check.AtLeast(fisheryWorksHours, nameof(fisheryWorksHours), 1);
            copy.fisheryWorksStage = check.Range(fisheryWorksStage, nameof(fisheryWorksStage), 6, 10);
            copy.shoreLoggingHours = check.AtLeast(shoreLoggingHours, nameof(shoreLoggingHours), 1);
            copy.millForestRadius = check.Range(millForestRadius, nameof(millForestRadius), 1, 5);
            copy.millLoggingHours = check.AtLeast(millLoggingHours, nameof(millLoggingHours), 1);
            copy.stonePerDeposit = check.AtLeast(stonePerDeposit, nameof(stonePerDeposit), 1);
            copy.quarryBatchesPerRock = check.Range(quarryBatchesPerRock, nameof(quarryBatchesPerRock), 1, copy.stonePerDeposit);
            copy.flaxPerField = check.AtLeast(flaxPerField, nameof(flaxPerField), 1);
            copy.islandFishPerDay = check.AtLeast(islandFishPerDay, nameof(islandFishPerDay), 1);
            copy.shoreFishingHours = check.AtLeast(shoreFishingHours, nameof(shoreFishingHours), 1);
            copy.fisheryWorksYield = check.AtLeast(fisheryWorksYield, nameof(fisheryWorksYield));
            copy.houseLogs = check.AtLeast(houseLogs, nameof(houseLogs));
            copy.millLogs = check.AtLeast(millLogs, nameof(millLogs));
            copy.millStone = check.AtLeast(millStone, nameof(millStone));
            copy.loggingCampBoards = check.AtLeast(loggingCampBoards, nameof(loggingCampBoards));
            copy.craftWorkshopBoards = check.AtLeast(craftWorkshopBoards, nameof(craftWorkshopBoards));
            copy.craftFlaxPerItem = check.Range(craftFlaxPerItem, nameof(craftFlaxPerItem), 1, 100);
            copy.ropeBatch = check.Range(ropeBatch, nameof(ropeBatch), 1, 100);
            copy.canvasBatch = check.Range(canvasBatch, nameof(canvasBatch), 1, 100);
            copy.warehouseLogs = check.AtLeast(warehouseLogs, nameof(warehouseLogs));
            copy.flaxYardBoards = check.AtLeast(flaxYardBoards, nameof(flaxYardBoards));
            copy.plankPathBoards = check.AtLeast(plankPathBoards, nameof(plankPathBoards));
            copy.quarryLogs = check.AtLeast(quarryLogs, nameof(quarryLogs));
            copy.constructionHours = check.AtLeast(constructionHours, nameof(constructionHours), 1);
            copy.mealIncreaseEveryDays = check.AtLeast(mealIncreaseEveryDays, nameof(mealIncreaseEveryDays), 1);
            copy.mealIncreaseBy = check.Range(mealIncreaseBy, nameof(mealIncreaseBy), 0, 10);
            copy.warehouseCapacity = check.AtLeast(warehouseCapacity, nameof(warehouseCapacity));
            copy.logsPerPlot = check.AtLeast(logsPerPlot, nameof(logsPerPlot));
            copy.secondsPerPlot = check.Positive(secondsPerPlot, nameof(secondsPerPlot));
            copy.firstPlotWork = check.Positive(firstPlotWork, nameof(firstPlotWork));
            copy.soloWorkLimit = check.Positive(soloWorkLimit, nameof(soloWorkLimit));
            copy.manualLogsPerHour = check.Positive(manualLogsPerHour, nameof(manualLogsPerHour));
            copy.forestRegrowthDays = check.AtLeast(forestRegrowthDays, nameof(forestRegrowthDays), 1);
            copy.plantForestHours = check.AtLeast(plantForestHours, nameof(plantForestHours), 1);
            copy.legacyCatchSeconds = check.Positive(legacyCatchSeconds, nameof(legacyCatchSeconds));
            copy.shoreCatchYield = check.AtLeast(shoreCatchYield, nameof(shoreCatchYield));
            copy.portCatchYield = check.AtLeast(portCatchYield, nameof(portCatchYield));
            copy.campaignPortCatchYield = check.AtLeast(campaignPortCatchYield, nameof(campaignPortCatchYield));
            copy.alliedCatchYield = check.AtLeast(alliedCatchYield, nameof(alliedCatchYield));
            copy.manualCatchYield = check.AtLeast(manualCatchYield, nameof(manualCatchYield));
            copy.manualCatchHours = check.AtLeast(manualCatchHours, nameof(manualCatchHours), 1);
            copy.millInputLogs = check.AtLeast(millInputLogs, nameof(millInputLogs));
            copy.millOutputBoards = check.AtLeast(millOutputBoards, nameof(millOutputBoards));
            copy.alliedMillBoards = check.AtLeast(alliedMillBoards, nameof(alliedMillBoards));
            copy.millCycleSeconds = check.Positive(millCycleSeconds, nameof(millCycleSeconds));
            copy.futureSawMultiplier = check.Positive(futureSawMultiplier, nameof(futureSawMultiplier));
            copy.flaxCycleSeconds = check.Positive(flaxCycleSeconds, nameof(flaxCycleSeconds));
            copy.flaxPerBatch = check.AtLeast(flaxPerBatch, nameof(flaxPerBatch));
            copy.resinCycleSeconds = check.Positive(resinCycleSeconds, nameof(resinCycleSeconds));
            copy.resinPerSite = check.AtLeast(resinPerSite, nameof(resinPerSite));
            copy.manualResinLimit = check.AtLeast(manualResinLimit, nameof(manualResinLimit));
            copy.quarryWorkPerStone = check.Positive(quarryWorkPerStone, nameof(quarryWorkPerStone));
            copy.carrySpeed = check.Positive(carrySpeed, nameof(carrySpeed));
            copy.trailSpeedMultiplier = check.Positive(trailSpeedMultiplier, nameof(trailSpeedMultiplier));
            copy.plankSpeedMultiplier = check.Positive(plankSpeedMultiplier, nameof(plankSpeedMultiplier));
            copy.shipVisionRadius = check.AtLeast(shipVisionRadius, nameof(shipVisionRadius));
            copy.islandSight = check.Positive(islandSight, nameof(islandSight));
            copy.landingRevealRings = check.AtLeast(landingRevealRings, nameof(landingRevealRings));
            copy.scoutRadius = check.AtLeast(scoutRadius, nameof(scoutRadius));
            copy.scoutHours = check.AtLeast(scoutHours, nameof(scoutHours), 1);
            copy.scoutDelay = check.Positive(scoutDelay, nameof(scoutDelay));
            copy.firstIslandWorkerLimit = check.AtLeast(firstIslandWorkerLimit, nameof(firstIslandWorkerLimit));
            copy.initialResidents = check.AtLeast(initialResidents, nameof(initialResidents));
            copy.familySize = check.AtLeast(familySize, nameof(familySize), 1);
            copy.bedsPerHouse = check.AtLeast(bedsPerHouse, nameof(bedsPerHouse));
            copy.initialHappiness = check.Range(initialHappiness, nameof(initialHappiness), 0, 100);
            copy.workHappinessThreshold = check.Range(workHappinessThreshold, nameof(workHappinessThreshold), 0, 100);
            copy.departureHappinessThreshold = check.Range(departureHappinessThreshold, nameof(departureHappinessThreshold), 0, copy.workHappinessThreshold);
            copy.lowHappinessWorkMultiplier = check.AtLeast(lowHappinessWorkMultiplier, nameof(lowHappinessWorkMultiplier));
            copy.lowHappinessYieldDenominator = check.AtLeast(lowHappinessYieldDenominator, nameof(lowHappinessYieldDenominator), 1);
            copy.restedHappinessGain = check.AtLeast(restedHappinessGain, nameof(restedHappinessGain));
            copy.missingBedPenalty = check.AtLeast(missingBedPenalty, nameof(missingBedPenalty));
            copy.missedMealPenalty = check.AtLeast(missedMealPenalty, nameof(missedMealPenalty));
            copy.requiredRestedNights = check.AtLeast(requiredRestedNights, nameof(requiredRestedNights));
            copy.returnFishPerResident = check.AtLeast(returnFishPerResident, nameof(returnFishPerResident));
            copy.departureTrustPenalty = check.AtLeast(departureTrustPenalty, nameof(departureTrustPenalty));
            copy.marketTradeHours = check.AtLeast(marketTradeHours, nameof(marketTradeHours), 1);
            copy.marketLogsForFish = check.AtLeast(marketLogsForFish, nameof(marketLogsForFish));
            copy.marketFishFromLogs = check.AtLeast(marketFishFromLogs, nameof(marketFishFromLogs));
            copy.marketFishForLogs = check.AtLeast(marketFishForLogs, nameof(marketFishForLogs));
            copy.marketLogsFromFish = check.AtLeast(marketLogsFromFish, nameof(marketLogsFromFish));
            copy.marketBoardsForRope = check.AtLeast(marketBoardsForRope, nameof(marketBoardsForRope));
            copy.marketRopeFromBoards = check.AtLeast(marketRopeFromBoards, nameof(marketRopeFromBoards));
            copy.supperOrderFish = check.AtLeast(supperOrderFish, nameof(supperOrderFish));
            copy.netsOrderFish = check.AtLeast(netsOrderFish, nameof(netsOrderFish));
            copy.firewoodOrderLogs = check.AtLeast(firewoodOrderLogs, nameof(firewoodOrderLogs));
            copy.planksOrderBoards = check.AtLeast(planksOrderBoards, nameof(planksOrderBoards));
            copy.sailclothOrderCloth = check.AtLeast(sailclothOrderCloth, nameof(sailclothOrderCloth));
            copy.reedSupplyBoards = check.AtLeast(reedSupplyBoards, nameof(reedSupplyBoards));
            copy.oakSupplyFish = check.AtLeast(oakSupplyFish, nameof(oakSupplyFish));
            copy.farmLogs = check.AtLeast(farmLogs, nameof(farmLogs));
            copy.farmHours = check.AtLeast(farmHours, nameof(farmHours), 1);
            copy.fisheryLogs = check.AtLeast(fisheryLogs, nameof(fisheryLogs));
            copy.fisheryHours = check.AtLeast(fisheryHours, nameof(fisheryHours), 1);
            copy.foodRefitLogs = check.AtLeast(foodRefitLogs, nameof(foodRefitLogs));
            copy.foodRefitHours = check.AtLeast(foodRefitHours, nameof(foodRefitHours), 1);
            copy.localFarmYield = check.AtLeast(localFarmYield, nameof(localFarmYield));
            copy.futureFarmYield = check.AtLeast(futureFarmYield, nameof(futureFarmYield));
            copy.localFisheryYield = check.AtLeast(localFisheryYield, nameof(localFisheryYield));
            copy.futureFisheryYield = check.AtLeast(futureFisheryYield, nameof(futureFisheryYield));
            copy.campAndWorkshopLogs = check.AtLeast(campAndWorkshopLogs, nameof(campAndWorkshopLogs));
            copy.localConstructionHours = check.AtLeast(localConstructionHours, nameof(localConstructionHours), 1);
            copy.futureConstructionHours = check.AtLeast(futureConstructionHours, nameof(futureConstructionHours), 1);
            copy.workshopRefitLogs = check.AtLeast(workshopRefitLogs, nameof(workshopRefitLogs));
            copy.workshopRefitHours = check.AtLeast(workshopRefitHours, nameof(workshopRefitHours), 1);
            copy.industryShiftSeconds = check.Positive(industryShiftSeconds, nameof(industryShiftSeconds));
            copy.industryShiftHours = check.AtLeast(industryShiftHours, nameof(industryShiftHours), 1);
            copy.loggingSiteLogs = check.AtLeast(loggingSiteLogs, nameof(loggingSiteLogs));
            copy.loggingSiteHours = check.AtLeast(loggingSiteHours, nameof(loggingSiteHours), 1);
            copy.legacyLoggingYield = check.AtLeast(legacyLoggingYield, nameof(legacyLoggingYield));
            copy.workshopBoardOutput = check.AtLeast(workshopBoardOutput, nameof(workshopBoardOutput));
            copy.localWorkshopInput = check.AtLeast(localWorkshopInput, nameof(localWorkshopInput));
            copy.futureWorkshopInput = check.AtLeast(futureWorkshopInput, nameof(futureWorkshopInput));
            copy.localWorkshopHours = check.AtLeast(localWorkshopHours, nameof(localWorkshopHours), 1);
            copy.futureWorkshopHours = check.AtLeast(futureWorkshopHours, nameof(futureWorkshopHours), 1);
            copy.soloStaffCapacity = check.AtLeast(soloStaffCapacity, nameof(soloStaffCapacity));
            copy.helperStaffCapacity = check.AtLeast(helperStaffCapacity, nameof(helperStaffCapacity));
            copy.forageBerryYield = check.AtLeast(forageBerryYield, nameof(forageBerryYield));
            copy.forageWoodYield = check.AtLeast(forageWoodYield, nameof(forageWoodYield));
            copy.forageFishYield = check.AtLeast(forageFishYield, nameof(forageFishYield));
            copy.forageHours = check.AtLeast(forageHours, nameof(forageHours), 1);
            copy.lowHappinessYieldNumerator = check.Range(lowHappinessYieldNumerator, nameof(lowHappinessYieldNumerator), 0, copy.lowHappinessYieldDenominator);
            return copy;
        }

        internal Values FromScene(float visionRadius, float sight, ConfigValidation check)
        {
            var copy = (Values)MemberwiseClone();
            copy.shipVisionRadius = check.AtLeast(visionRadius, nameof(shipVisionRadius));
            copy.islandSight = check.Positive(sight, nameof(islandSight));
            return copy;
        }
    }

    [SerializeField, Tooltip("Параметры этого профиля.")]
    private Values settings = new Values();

    private static readonly ConfigValidation DefaultValidation = new ConfigValidation(nameof(GameBalanceConfig));
    internal static readonly Values Defaults = new Values().Validated(DefaultValidation);
    [NonSerialized] private Values validated;

    internal Values Settings => validated ??= settings != null
        ? settings.Validated(new ConfigValidation(nameof(GameBalanceConfig), this))
        : Defaults;

    internal static Values Resolve(GameBalanceConfig asset, float visionRadius, float islandSight, UnityEngine.Object context)
    {
        return asset != null ? asset.Settings
            : Defaults.FromScene(visionRadius, islandSight, new ConfigValidation(nameof(GameBalanceConfig), context));
    }

    private void OnValidate() => validated = null;
}
