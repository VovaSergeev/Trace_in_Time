using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static StoryProgress;

public sealed partial class StoryOpening
{
    const float DaySeconds = 960f;
    float LoggingWork => Balance.FirstPlotWork;
    float CatchSeconds => Balance.LegacyCatchSeconds;
    [SerializeField] private Transform shoreMarker;
    float nextShoreLabel, nextShoreSave;
    ShoreState Shore => progress?.shore;
    bool keeperDialogueActive;
    bool elderDialogueActive;

    bool ValidShore(ShoreState state) => state != null && Enum.IsDefined(typeof(ShoreStep), state.step)
        && state.work >= 0 && state.work <= LoggingWork && state.fishSeconds >= 0 && state.fishSeconds < CatchSeconds
        && state.daySeconds >= 0 && state.daySeconds < (state.keeperBriefed ? CampaignDaySeconds : DaySeconds)
        && state.activeCampaignSeconds >= 0 && state.activeCampaignSeconds <= MinimumLaunchTime
        && state.blocks >= 0 && state.quarrySeconds >= 0 && state.quarrySeconds < QuarryWorkPerStone
        && (state.saplingSite == 0 || (state.fields?.Contains(state.saplingSite - 1) == true && state.matureDay > 0))
        && (!state.expeditionStarted || state.singleTribeLayout && state.yardStage == ShipStageCount)
        && (!state.expeditionReached || state.expeditionStarted)
        && (!state.expeditionFinaleSeen || state.expeditionReached)
        && Enum.IsDefined(typeof(ConstructionBriefing),state.constructionBriefing)
        && (state.constructionBriefing == ConstructionBriefing.None || state.singleTribeLayout && state.step >= ShoreStep.Crew)
        && (state.singleTribeLayout || state.shipments == null || state.shipments.Count == 0)
        && state.usedHours >= 0 && state.usedHours <= DailyHours &&
        (state.morningCargo == null || state.morningCargo.Length == 0 ||
            state.morningCargo.Length == Enum.GetValues(typeof(Cargo)).Length && state.morningCargo.All(n => n >= 0))
        && state.lastVillageTradeDay >= 0 && state.lastVillageTradeDay <= CampaignDays
        && (state.resinHarvested == null || state.resinHarvested.Length == 0 || state.villageDistrict && state.resinHarvested.Length == resinSites.Count && state.resinHarvested.All(count => count >= 0 && count <= Mathf.Max(ResinPerSite, 8)))
        && ValidDailyOrder(state) && ValidRepairGather(state) && ValidHomestead(state) && ValidTransport(state)
        && (state.speed == 0 || state.speed == 1 || state.speed == 2 || state.speed == 4 || (state.singleTribeLayout && state.speed == 12));

    float MinimumLaunchTime => Campaign.MinimumLaunchSeconds;
    UnityEngine.UI.Button launchOrder;
    UnityEngine.UI.Text launchCaption;
    int lastCountdown = -1;

    void RestoreShore()
    {
        if (!Shore.hasCampaignClock)
        {

            Shore.activeCampaignSeconds = Mathf.Clamp(((progress.day - 1) * DaySeconds + Shore.daySeconds) / 4f, 0, MinimumLaunchTime);
            Shore.hasCampaignClock = true;
        }
        if (Shore.singleTribeLayout)
        {
            if (!Shore.keeperBriefed && Shore.step != ShoreStep.Wake)
            {
                Shore.daySeconds *= CampaignDaySeconds / DaySeconds;
                Shore.keeperBriefed = true;
                saveAfterRestore = true;
            }
            if (Shore.speed == 2) Shore.speed = 1;
            if (Shore.resumeSpeed != 4 && Shore.resumeSpeed != 12) Shore.resumeSpeed = 1;
        }
        else
            Shore.speed = Shore.speed == 0 ? 0 : 1;
        if (Shore.singleTribeLayout && Shore.welfareVersion == 0)
        {
            Shore.happiness = Balance.InitialHappiness;
            Shore.welfareVersion = 1;
        }
        if (Shore.yieldRemainders?.Length == 7)
            Array.Resize(ref Shore.yieldRemainders, Enum.GetValues(typeof(Cargo)).Length);
        if (Shore.singleTribeLayout)
        {
            if (Shore.budgetVersion == 0)
            {
                Shore.usedHours = Mathf.Clamp(Mathf.FloorToInt(Shore.daySeconds / CampaignHourSeconds), 0, DailyHours - 1);
                Shore.daySeconds = 0;
                Shore.nightShift = false;
                Shore.lostSleep = 0;
                Shore.repairGather = RepairGather.None;
                Shore.budgetVersion = 1;
                saveAfterRestore = true;
            }
            if (Shore.morningCargo == null || Shore.morningCargo.Length == 0)
                Shore.morningCargo = new int[Enum.GetValues(typeof(Cargo)).Length];
        }
        RestoreWorkerAssignments();
        Shore.woodQueue ??= new List<int>();
        Shore.fields ??= new List<int>();
        Shore.houses ??= new List<int>();
        if (Shore.singleTribeLayout) RestoreLoggingCamps();
        if (Shore.step >= ShoreStep.Port) ClearFirstForest();
        if (Shore.singleTribeLayout && Shore.repairWoodSeconds >= RepairWoodTime && Shore.fields.Contains(repairForest))
            world.GetComponent<HexNatureLayer>()?.ClearForBuilding(repairForest);
        if (Shore.singleTribeLayout && Shore.step == ShoreStep.Port && HasShorePort)
        {
            Shore.step = Shore.anglers > 0 ? ShoreStep.House : ShoreStep.Angler;
            saveAfterRestore = true;
        }
        if (!Shore.singleTribeLayout && HasShorePort) DrawShorePort();
        if (Shore.fisheryWorksSitePlusOne > 0) DrawFisheryWorks();
        foreach (int cell in Shore.fields) world.GetComponent<HexNatureLayer>()?.ClearForBuilding(cell);
        if (HasFirstShoreHouse) DrawShoreHouse(FirstHouseCell);
        foreach (int cell in Shore.houses) DrawShoreHouse(cell);
        if (Shore.hasMill) DrawMill(Shore.millCell);
        if (HasLoggingCamp) DrawLoggingCamp(LoggingCampCell);
        if (HasCraftWorkshop) DrawCraftWorkshop(CraftWorkshopCell);
        if (!Shore.singleTribeLayout) RestoreNeighbors();
        ConfigureCellOutline();
        RestoreTransport();
        if (Shore.singleTribeLayout && Shore.step >= ShoreStep.Crew && Shore.offerDay == 0)
        {
            RefreshDailyOrder();
            saveAfterRestore = true;
        }
        RestoreQuarries();
        if (Shore.singleTribeLayout) RestoreSiteWorkers();
        foreach (int cliff in Shore.quarrySites)
        {
            var fields = Shore.quarryFields?.Where(site => site.cliff == cliff).ToArray();
            if (fields == null || fields.Length == 0) DrawQuarry(cliff);
            else foreach (var field in fields) DrawQuarry(cliff, field.cell);
        }
        if (Shore.yardStage > 0) DrawShipyard();
        if (Shore.flaxSite > 0) DrawFlaxYard(Shore.flaxSite - 1);
        if (Shore.facilities != null)
            foreach (var site in Shore.facilities) DrawExtraFacility((Building)site.kind, site.cell);
        RefreshLoggingCoverage();
        RestoreExploration();
        ShowShore();
    }

    [SerializeField] private LineRenderer markerOutline, markerHighlight;
    static readonly Color ObjectiveColor = new Color(.12f, 1f, .94f);

    void ConfigureCellOutline()
    {
        ConfigureRing(markerOutline, .18f);
        ConfigureRing(markerHighlight, .085f);
        markerHighlight.startColor = markerHighlight.endColor = ObjectiveColor;

        void ConfigureRing(LineRenderer line, float width)
        {
            line.startWidth = line.endWidth = width * world.HexSize;
            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI / 3;
                line.SetPosition(i, new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (.93f * world.HexSize));
            }
        }
    }

    void OnDestroy()
    {
        if (boundaryMesh != null) Destroy(boundaryMesh);
    }

    void ClearFirstForest()
    {
        world.GetComponent<HexNatureLayer>()?.ClearForBuilding(grove);
    }

    int FirstHouseCell => Shore.firstHouseSitePlusOne > 0 ? Shore.firstHouseSitePlusOne - 1 : grove;
    int PortCell => Shore.singleTribeLayout ? tribalShipyard :
        Shore.portSitePlusOne > 0 ? Shore.portSitePlusOne - 1 : fishingSite >= 0 ? fishingSite : beach;

    bool HasShorePort => Shore.step >= ShoreStep.Angler || Shore.singleTribeLayout && progress.dockRepaired;
    bool HasFirstShoreHouse => Shore.step >= ShoreStep.Settled || Shore.singleTribeLayout && Shore.firstHouseSitePlusOne > 0;
    bool BriefedOnBuilding => Shore.singleTribeLayout && Shore.constructionBriefing == ConstructionBriefing.Complete;
    bool AdvancedConstruction => Shore.step == ShoreStep.Settled;
    bool TeachingShore => Shore.singleTribeLayout && Shore.step < ShoreStep.Settled;
    bool CanOpenConstruction => !TeachingShore || Shore.step == ShoreStep.House;
    bool CanOpenCrew => Shore.step >= (Shore.singleTribeLayout ? ShoreStep.Angler : ShoreStep.Crew);
    int LoggingCampCell => Shore.loggingCampSitePlusOne - 1;
    bool HasLoggingCamp => Shore.loggingCampSitePlusOne > 0;
    int CraftWorkshopCell => Shore.craftWorkshopSitePlusOne - 1;
    bool HasCraftWorkshop => Shore.craftWorkshopSitePlusOne > 0;

    int FisheryWorksCell => Shore.fisheryWorksSitePlusOne - 1;
    int FishingWorkCell => FisheryWorksCell >= 0 ? FisheryWorksCell : PortCell;
    bool FishingFromShore => FisheryWorksCell < 0 && (!HasShorePort || Shore.singleTribeLayout && !TeachingShore);
    int FishingWorkYield => FisheryWorksCell >= 0 ? Balance.FisheryWorksYield :
        FishingFromShore ? Balance.ShoreCatchYield : Shore.singleTribeLayout ? Balance.CampaignPortCatchYield : CatchYield;
    float FishingWorkRate => Shore.singleTribeLayout && FishingFromShore ? 1f / Balance.ShoreFishingHours : 1f;
    float LoggingWorkRate => Shore.singleTribeLayout ? 1f / Balance.MillLoggingHours : 1f;

    const string FisheryWorksName = "Рыбацкий промысел";

    void DrawFisheryWorks() => DrawFisheryWorksAt(FisheryWorksCell);

    void DrawFisheryWorksAt(int cell)
    {
        var model = CreateCampaignBuilding(fisheryWorksModel,0,FisheryWorksName,cell);
        if (model != null) PositionPort(model.transform,cell,fisheryWorksModel == null);
    }

    void DrawShorePort()
    {
        fishingSite = PortCell;
        DrawFoodBuilding(false);
    }

    bool TryBoardShip(Ray ray)
    {
        if (Shore?.singleTribeLayout != true || Shore.yardStage != ShipStageCount || !voyage.HitsShip(ray))
            return false;

        BoardCampaignShip();
        return true;
    }

    void DrawShoreHouse(int cell)
    {
        world.GetComponent<HexNatureLayer>()?.ClearForBuilding(cell);
        if (CreateCampaignBuilding(settlementHouseModel, 0, "Дом поселения", cell) == null)
            Piece("Дом поселения", cell, PrimitiveType.Cube, new Color(.62f,.43f,.26f), .8f,.72f);
    }

    void AdvanceShore(ShoreStep step)
    {
        if (!progress.TryAdvanceShore(step)) return;

        if (Shore.singleTribeLayout)
        {
            if (Shore.step == ShoreStep.Port && HasShorePort)
                progress.TryAdvanceShore(Shore.anglers > 0 ? ShoreStep.House : ShoreStep.Angler);
            if (Shore.step == ShoreStep.House && HasFirstShoreHouse)
                progress.TryAdvanceShore(ShoreStep.Settled);
        }
        Save();
        ShowShore();
    }

    void ShoreAction(string label, ShoreStep expected, Action action)
    {
        panel.Action(label, () => { if (Shore.step == expected) action(); });
    }

    void ShowShore()
    {
        showingCrewList = false;
        crewPage = 0;
        inPersonalMenu = false;
        if (Shore.singleTribeLayout && progress.trace >= TraceLimit)
        {
            modal = true;
            worldClick.Cancel();
            shoreMarker.gameObject.SetActive(false);
            panel.Show($"След {TraceLimit}/{TraceLimit}", Dialogues.Get("shore.deadline").text, true);
            panel.Action("В меню", () => UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name));
            return;
        }
        if (Shore.singleTribeLayout) CurrentDaySummary();
        if (AwaitingDawn)
        {
            ShowDaySummary();
            return;
        }
        if (Shore.singleTribeLayout && Shore.step == ShoreStep.Wake)
        {
            ShowKeeperDialogue("keeper.intro", 0, ShowKeeperChoices);
            return;
        }
        if (Shore.singleTribeLayout && progress.day <= CampaignDays)
        {
            if (Shore.step == ShoreStep.Talk)
            {
                StartElderDialogue("elder.intro",ShowElderChoices);
                return;
            }
            if (Shore.elderThanksPending)
            {
                StartElderDialogue("elder.thanks",FinishElderDialogue);
                return;
            }
        }
        if (Shore.constructionBriefing == ConstructionBriefing.InDialogue && progress.day <= CampaignDays)
        {
            ShowKeeperConstructionBriefing();
            return;
        }
        if (viewingExpedition && progress.day <= CampaignDays) { ShowExpeditionHud(); return; }
        guideOpen = false;
        catalogOpen = false;
        PreviewWarehouseRoute(-1);
        if (plannedBuilding == Building.None || progress.day > CampaignDays) RemovePreview();
        var step = Shore.step;
        bool hasPlannedBuilding = plannedBuilding != Building.None;
        lastUiFrame = Time.frameCount;
        worldClick.Cancel();
        modal = step == ShoreStep.Language || step == ShoreStep.Talk || progress.day > CampaignDays;
        int target = -1;
        bool teaching = Shore.singleTribeLayout && step < ShoreStep.Settled;
        string title = RepairQuestActive ? Dialogues.Get("elder.repair").Answer("1")
            : teaching ? "Обучение" : Shore.keeperBriefed ? "Берег" : $"Берег · День {progress.day}";
        string message;
        if (progress.day > CampaignDays)
        {
            shoreMarker.gameObject.SetActive(false);
            panel.Show("Метеорит", "Время экспедиции истекло.", true);
            panel.Action("В меню", () => UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name));
            return;
        }
        switch (step)
        {
            case ShoreStep.Wake:
                title = Dialogues.Get("shore.wake").title;
                target = grove;
                message = StoryDialogueData.Fill(Dialogues.Get("shore.wake").text, ("days", CampaignDays));
                break;
            case ShoreStep.Forest: target = grove; message = "Нажмите на отмеченную клетку леса, чтобы начать рубку."; break;
            case ShoreStep.Solo: target = grove; message = WorkLabel(); break;
            case ShoreStep.Language:
                title = Dialogues.Get("shore.language").title;
                message = Dialogues.Get("shore.language").text;
                break;
            case ShoreStep.Village:
                if (RepairQuestActive)
                {
                    target = RepairObjective();
                    message = RepairProgressText() + "\nЖурнал поручения — в доме старейшины.";
                    break;
                }
                target = village;
                message = Shore.singleTribeLayout ? "Найдите отмеченное поселение. Щёлкните по нему ЛКМ, чтобы поговорить со старейшиной."
                    : "Нажмите на отмеченную клетку племени. Первое знакомство бесплатно.\n" + WorkLabel();
                break;
            case ShoreStep.Talk:
                title = Dialogues.Get("shore.legacyElder").title;
                message = StoryDialogueData.Fill(Dialogues.Get("shore.legacyElder").text, ("work", WorkLabel()));
                break;
            case ShoreStep.Crew:
                target = grove;
                message = Shore.singleTribeLayout
                    ? "Щёлкните по отмеченному лесу и выберите «Рубить». Брёвна сразу попадут на склад. Справа видно, сколько часов осталось."
                    : WorkLabel();
                break;
            case ShoreStep.Port:
                message = $"В «Строительстве» выберите рыбацкий порт ({Balance.PortLogs} бр.). Зелёный силуэт у воды покажет, где можно построить. Щёлкните и подтвердите.";
                break;
            case ShoreStep.Angler:
                target = PortCell;
                message = !Shore.singleTribeLayout
                    ? "Откройте распределение рабочих и назначьте рыбака."
                    : Shore.anglers == 0 ? "Щёлкните по причалу и нажмите на свободный портрет, чтобы назначить рыбака."
                    : "Рыбак назначен. Нажмите «До рассвета», затем «Новый день». Улов попадёт на склад утром.";
                break;
            case ShoreStep.House:
                message = Shore.singleTribeLayout && progress.wood < HouseCost
                    ? $"Для первого дома нужно {HouseCost} брёвен. Заготовьте недостающее в ближайшем лесу."
                    : $"Откройте «Строительство», выберите дом ({HouseCost} бр.) и поставьте его на свободной клетке. После этого займитесь добычей камня.";
                break;
            default:
                message = Shore.singleTribeLayout
                    ? CampaignNextTask()
                    : HomesteadText();
                break;
        }
        bool scoutingTarget = target >= 0 && !IsExplored(target);
        if (scoutingTarget)
        {
            target = FrontierToward(target);
            string scoutHint = $"Выберите светлый край тумана. Разведка участка стоит {ExplorationHours} ч.";
            message += "\n" + scoutHint;
        }
        tutorialScoutCell = scoutingTarget ? target : -1;
        markerHighlight.startColor = markerHighlight.endColor = scoutingTarget ? new Color(.92f,.68f,.31f) : ObjectiveColor;
        shoreMarker.gameObject.SetActive(target >= 0);
        if (target >= 0)
        {
            shoreMarker.position = world.CellPosition(target) + Vector3.up * (.06f * world.HexSize);

        }
        if (plannedBuilding != Building.None)
            message = plannedBuilding == Building.Port ? "Выберите свободное поле или песок у воды. Нажмите, чтобы поставить порт."
                : plannedBuilding == Building.Quarry ? "Выберите свободную клетку рядом с открытой скалой."
                : plannedBuilding == Building.LoggingCamp ? "Выберите свободную клетку. Лесорубы смогут работать только в радиусе этой лесопилки."
                : plannedBuilding == Building.Flax ? "Выберите поляну или вырубку для льняного двора."
                : "Выберите свободное поле или песок. Нажмите, чтобы поставить здание.";
        panel.Show(title, ShoreText(message), modal && step != ShoreStep.Wake);
        if (!modal && HasStartingWarehouse)
        {
            panel.IslandHud(OpenStocks, true);
            RefreshStocks();
        }
        switch (step)
        {
            case ShoreStep.Language: ShoreAction(Dialogues.Get("shore.language").Answer("continue"), step, () => AdvanceShore(ShoreStep.Village)); break;
            case ShoreStep.Talk:
                ShoreAction(Dialogues.Get("shore.legacyElder").Answer("continue"), step, () => AdvanceShore(ShoreStep.Crew));
                break;
            case ShoreStep.Angler when !Shore.singleTribeLayout:
                ShoreAction("Распределить рабочих", step, () => WorkerPanel("Рыбацкий порт"));
                break;
        }
        if ((!modal || step == ShoreStep.Wake) && HasStartingWarehouse && CanOpenConstruction)
            panel.ConstructionButton(OpenCatalog);
        if (!modal && !hasPlannedBuilding && Shore.singleTribeLayout && !TeachingShore && progress.dockRepaired)
        {
            panel.Command(Shore.yardStage == ShipStageCount ? "К кораблю" : "Постройка судна",
                Shore.yardStage == ShipStageCount ? FocusCampaignShip : ShowCampaignShipyard, 168, "Ship");
            if (voyage.CampaignMapTargetCell >= 0) panel.Action("Карта мира", OpenCampaignMap);
        }
        if (plannedBuilding != Building.None)
            panel.Action("Отменить размещение", () => { plannedBuilding = Building.None; ShowShore(); });
        if (CanOpenCrew)
            panel.CrewHud(FreeWorkers,Residents,() => WorkerPanel());


        if (!modal && Shore.keeperBriefed)
        {
            ShowCampaignMeters();
            ShowShoreClock();

        }
        else if (!modal)
            panel.ClockButton(progress.day, Shore.speed == 0 ? "Продолжить" : "Пауза", () =>
            {
                Shore.speed = Shore.speed == 0 ? 1 : 0;
                Save(); ShowShore();
            });
        if (!Shore.singleTribeLayout && step == ShoreStep.Settled && plannedBuilding == Building.None) panel.Command("Соседи", NeighborsMenu,95);
        if (!Shore.singleTribeLayout && step == ShoreStep.Settled && plannedBuilding == Building.None) panel.HideIslandCard();

        shoreMessage = message;
    }


    UnityEngine.UI.Text campaignClockLabel;

    void ShowKeeperDialogue(string id, int index, Action complete)
    {
        modal = true;
        worldClick.Cancel();
        shoreMarker.gameObject.SetActive(false);
        var branch = Dialogues.Get(id);
        var line = branch.lines[index];
        panel.StoryDialogue(line.title, line.text);
        panel.AllowDialogueSkip(() => { if (id == "keeper.intro") FinishKeeperDialogue(); else complete(); });
        bool last = index == branch.lines.Length - 1;
        panel.Action(branch.Answer(last && (id is "keeper.directions" or "keeper.departure") ? "finish" : "next"), () =>
        {
            if (last) complete();
            else ShowKeeperDialogue(id,index + 1,complete);
        });
        if (id == "keeper.help" || id == "keeper.islands")
            panel.Action(branch.Answer("start"), () => ShowKeeperDialogue("keeper.directions",0,FinishKeeperDialogue));
    }

    void ShowKeeperChoices()
    {
        var choices = Dialogues.Get("keeper.choices");
        panel.StoryDialogue(choices.title, choices.text);
        panel.Action(choices.Answer("help"), () => ShowKeeperDialogue("keeper.help",0,ShowKeeperChoices));
        panel.Action(choices.Answer("islands"), () => ShowKeeperDialogue("keeper.islands",0,ShowKeeperChoices));
        panel.Action(choices.Answer("start"), () => ShowKeeperDialogue("keeper.directions",0,FinishKeeperDialogue));
    }

    readonly Stack<Action> elderHistory = new();
    readonly HashSet<string> elderQuestions = new();
    Action elderNode, resumeElderQuestion;
    int elderMenuDepth;

    void StartElderDialogue(string id, Action complete)
    {
        elderHistory.Clear();
        elderQuestions.Clear();
        elderNode = null;
        resumeElderQuestion = null;
        ShowElderDialogue(id,0,complete);
    }

    void VisitElderNode(Action next)
    {
        if (elderNode != null) elderHistory.Push(elderNode);
        next();
    }

    void ElderBackButton()
    {
        if (elderHistory.Count > 0)
            panel.Action("Назад", () =>
            {
                if (elderHistory.Count > 0) elderHistory.Pop()();
            });
    }

    void ShowElderDialogue(string id, int index, Action complete)
    {
        elderNode = () => ShowElderDialogue(id,index,complete);
        if (id is "elder.materials" or "elder.survivors") resumeElderQuestion = elderNode;
        modal = true;
        worldClick.Cancel();
        shoreMarker.gameObject.SetActive(false);
        var branch = Dialogues.Get(id);
        var line = branch.lines[index];
        panel.StoryDialogue(line.title, StoryDialogueData.Fill(line.text, ("repairLogs", RepairLogs)), elder: true);
        bool last = index == branch.lines.Length - 1;
        panel.Action(branch.Answer(last && id == "elder.farewell" ? "finish" : "next"), () =>
        {
            if (!last) VisitElderNode(() => ShowElderDialogue(id,index + 1,complete));
            else if (id == "elder.intro") VisitElderNode(complete);
            else complete();
        });
        panel.AllowDialogueSkip(() => complete());
        ElderBackButton();
    }

    void AskElder(string id)
    {
        if (!elderQuestions.Add(id)) return;
        elderMenuDepth = elderHistory.Count;
        VisitElderNode(() => ShowElderDialogue("elder." + id,0,FinishElderQuestion));
    }

    void FinishElderQuestion()
    {
        resumeElderQuestion = null;
        while (elderHistory.Count > elderMenuDepth) elderHistory.Pop();
        ShowElderChoices();
    }

    void ShowElderChoices()
    {
        var choices = Dialogues.Get("elder.choices");
        panel.StoryDialogue(choices.title, choices.text, elder: true);
        elderNode = ShowElderChoices;
        if (resumeElderQuestion != null)
            panel.Action("Продолжить разговор", () => VisitElderNode(resumeElderQuestion));
        else
        {
            if (!elderQuestions.Contains("materials"))
                panel.Action(choices.Answer("materials"), () => AskElder("materials"));
            if (!elderQuestions.Contains("survivors"))
                panel.Action(choices.Answer("survivors"), () => AskElder("survivors"));
            panel.Action(choices.Answer("farewell"), () => VisitElderNode(() =>
                ShowElderDialogue("elder.farewell",0,AcceptShipyardRepair)));
        }
        ElderBackButton();
    }

    void FinishKeeperDialogue()
    {
        if (Shore.keeperBriefed || Shore.step != ShoreStep.Wake) return;
        Shore.daySeconds = 0;
        Shore.keeperBriefed = true;
        Shore.step = ShoreStep.Village;
        Save();
        ShowShore();
    }

    string CampaignClockText()
    {
        int minutes = (Campaign.DawnHour * 60 + Mathf.FloorToInt(Shore.daySeconds * 60 / CampaignHourSeconds)) % 1440;
        return $"День {progress.day}/{CampaignDays}     {minutes / 60:00}:{minutes % 60:00}";
    }

    float Sunset => Campaign.SunsetAfterDawnHours * CampaignHourSeconds;

    int MealsNeeded => Residents == 0 ? 0 : Residents +
        (Shore.singleTribeLayout ? (progress.day - 1) / Balance.MealIncreaseEveryDays * Balance.MealIncreaseBy : 0);

    void ShowCampaignMeters()
    {
        panel.TraceCommand(progress.trace, TraceLimit, ShowFutureBay);
        if (Shore.singleTribeLayout && Shore.step >= ShoreStep.Crew)
            panel.Command("Поселение", ShowSettlement, 156);
    }

    void ShowSettlement()
    {
        modal = true;
        worldClick.Cancel();
        panel.Show("Поселение",
            "Доверие растёт от помощи старейшине и падает, если жители уходят. Довольство зависит от ужина, кроватей и сна.", true);
        panel.StatusBar("Доверие", progress.trust, 100, new Color(.36f,.61f,.46f));
        panel.StatusBar("Довольство", Shore.happiness, 100, new Color(.86f,.57f,.26f));
        panel.StatusRow("Кровати", $"{Residents} / {Beds}", "House");
        panel.StatusRow("Рыба на ужин", $"{progress.food} / {MealsNeeded}", "Fish");
        panel.StatusRow("Расход на ужин", $"+{Balance.MealIncreaseBy} каждые {Balance.MealIncreaseEveryDays} дня");
        panel.StatusRow($"Довольство 1–{Balance.WorkHappinessThreshold}", "Рабочие добывают вдвое меньше");
        panel.StatusRow("Довольство 0", "Рабочие уходят");
        if (!string.IsNullOrEmpty(Shore.nightReport))
            panel.Action("Последняя ночь", () =>
            {
                panel.Show("Последняя ночь", Shore.nightReport, true);
                panel.Action("Назад", ShowSettlement);
            });
        if (Shore.departed > 0)
            panel.StatusRow("Ушли из поселения", Shore.departed.ToString());
        panel.Action("На остров", ShowShore);
    }

    void RestUntilDawn()
    {
        if (Shore.daySeconds < Sunset || progress.day > CampaignDays) return;
        Shore.nightShift = false;
        AdvanceIslandTime(CampaignDaySeconds - Shore.daySeconds, CampaignDaySeconds);
    }

    void ResolveDawn()
    {
        int population = Residents;
        int missingBeds = Mathf.Max(0, population - Beds);
        int meals = MealsNeeded;
        int served = Mathf.Min(progress.food, meals);
        TrySpendStock(Cargo.Fish, served, village);
        Shore.missedMeals = meals - served;
        int sleepPenalty = Mathf.CeilToInt(Shore.lostSleep / CampaignHourSeconds);
        int change = missingBeds + Shore.missedMeals + sleepPenalty == 0 ? Balance.RestedHappinessGain
            : -(missingBeds * Balance.MissingBedPenalty + Shore.missedMeals * Balance.MissedMealPenalty + sleepPenalty);
        Shore.happiness = Mathf.Clamp(Shore.happiness + change, 0, 100);
        Shore.restedNights = sleepPenalty == 0 ? Mathf.Min(Balance.RequiredRestedNights, Shore.restedNights + 1) : 0;
        Shore.nightReport = $"На рассвете: съели {served} рыбы, довольство {change:+0;-0;0}.";
        Shore.lostSleep = 0;
        Shore.nightShift = false;
        if ((Shore.singleTribeLayout ? Shore.happiness == 0 : Shore.happiness < Balance.DepartureHappinessThreshold) && population > 0)
        {
            int leaving = Shore.singleTribeLayout ? population : 1;
            Shore.departed += leaving;
            int trustLost = Mathf.Min(progress.trust, Balance.DepartureTrustPenalty * leaving);
            progress.trust -= trustLost;
            while (AssignedWorkers(Shore) > Residents)
            {
                if (Shore.quarryWorkers > 0)
                {
                    if (Shore.singleTribeLayout) AdjustSiteCrew(WorkerRole.Quarry, WorksiteFor(WorkerRole.Quarry, -1, -1), -1);
                    else Shore.quarryWorkers--;
                }
                else if (Shore.resinWorkers > 0) Shore.resinWorkers--;
                else if (Shore.flaxWorkers > 0)
                {
                    if (Shore.singleTribeLayout) AdjustSiteCrew(WorkerRole.Flax, WorksiteFor(WorkerRole.Flax, -1, -1), -1);
                    else Shore.flaxWorkers--;
                }
                else if (Shore.sawyers > 0)
                {
                    if (Shore.singleTribeLayout) AdjustSiteCrew(WorkerRole.Sawing, WorksiteFor(WorkerRole.Sawing, -1, -1), -1);
                    else Shore.sawyers--;
                }
                else if (Shore.loggers > 0)
                {
                    if (!Shore.singleTribeLayout || !ChangeLoggingCrew(LoggingCampFor(-1), -1)) Shore.loggers--;
                }
                else Shore.anglers--;
            }
            Shore.nightReport += $" Ушли рабочие: {leaving}. Доверие старейшины −{trustLost}.";
        }

    }

    int FirstIslandWorkerLimit => Balance.FirstIslandWorkerLimit;

    int PromisedPlaces => Residents + Shore.departed + Shore.waitingRecruits;

    bool AdmitWaitingRecruits()
    {
        if (Shore.singleTribeLayout && Shore.happiness == 0) return false;
        int places = Mathf.Min(Beds, progress.food, FirstIslandWorkerLimit) - Residents;
        int arrivals = Mathf.Min(Shore.waitingRecruits, places);
        if (arrivals <= 0) return false;
        Shore.waitingRecruits -= arrivals;
        Shore.questRecruits += arrivals;
        SiteNotice(village, $"+{arrivals} житель", "House");
        return true;
    }

    void ShowReturnQuest()
    {
        modal = true;
        worldClick.Cancel();
        int requiredFish = Balance.ReturnFishPerResident * (Residents + 1);
        panel.Show(Dialogues.Get("elder.return").Answer("1"),
            StoryDialogueData.Fill(Dialogues.Get("elder.return").Answer("2"), ("departed", Shore.departed)) +
            StoryDialogueData.Fill(Dialogues.Get("elder.return").Answer("3"), ("residents", Mathf.Max(0,Beds - Residents)), ("food", progress.food), ("requiredFish", requiredFish), ("restedNights", Shore.restedNights), ("requiredRestedNights", Balance.RequiredRestedNights)), true);
        panel.Action(Dialogues.Get("elder.return").Answer("4"), () =>
        {
            if (Shore.departed <= 0 || Beds <= Residents || progress.food < requiredFish || Shore.restedNights < Balance.RequiredRestedNights) return;
            Shore.departed--;
            Shore.happiness = Mathf.Max(Shore.happiness, Balance.DepartureHappinessThreshold);
            Save();
            ShowShore();
        }).interactable = Shore.departed > 0 && Beds > Residents && progress.food >= requiredFish && Shore.restedNights >= Balance.RequiredRestedNights;
        panel.Action(Dialogues.Get("elder.return").Answer("5"), ShowShore);
    }

    int HoursLeft => DailyHours - Shore.usedHours;
    bool resolvingHours;
    bool AwaitingDawn => Shore.singleTribeLayout && HoursLeft == 0 &&
        progress.day <= CampaignDays && progress.trace < TraceLimit;

    bool ValidDaySummary(StoryProgress saved)
    {
        var summary = saved.shore.daySummary;

        if (summary == null || summary.day == 0 && summary.initialTrust == 0 && summary.initialTrace == 0 &&
            (summary.gathered == null || summary.gathered.Length == 0) && (summary.events == null || summary.events.Count == 0))
            return true;

        return saved.shore.singleTribeLayout && summary.day == saved.day &&
            summary.initialTrust is >= 0 and <= 100 && summary.initialTrace >= 0 && summary.initialTrace <= TraceLimit &&
            summary.gathered?.Length == Enum.GetValues(typeof(Cargo)).Length && summary.gathered.All(n => n >= 0) &&
            summary.events != null && summary.events.All(e => !string.IsNullOrWhiteSpace(e));
    }

    DaySummary CurrentDaySummary()
    {
        if (Shore.daySummary != null && Shore.daySummary.day == progress.day) return Shore.daySummary;
        return Shore.daySummary = new DaySummary
        {
            day = progress.day, initialTrust = progress.trust, initialTrace = progress.trace,
            gathered = new int[Enum.GetValues(typeof(Cargo)).Length], events = new List<string>()
        };
    }

    void RecordDayEvent(string text)
    {
        if (!restoring && Shore?.singleTribeLayout == true && HoursLeft > 0)
            CurrentDaySummary().events.Add(text);
    }

    void ShowDaySummary()
    {
        modal = true;
        inPersonalMenu = false;
        worldClick.Cancel();
        shoreMarker.gameObject.SetActive(false);
        var summary = CurrentDaySummary();
        string body = summary.events.Count == 0 ? "Событий за день нет." :
            "События дня:\n" + string.Join("\n",summary.events.TakeLast(5));
        panel.Show($"День {progress.day} · итоги",body,true);
        panel.SetNightOverlay(true);
        panel.StatusRow("Потрачено часов",$"{Shore.usedHours}/{DailyHours}");
        panel.StatusRow("Доверие",$"{progress.trust} ({progress.trust - summary.initialTrust:+#;-#;0})");
        panel.StatusRow("След",$"{progress.trace} ({progress.trace - summary.initialTrace:+#;-#;0})");

        panel.Action("Новый день",StartNextDay);
    }

    void StartNextDay()
    {
        if (resolvingHours || !AwaitingDawn) return;
        resolvingHours = true;
        try
        {
            ProcessDawn();
            if (Shore.singleTribeLayout && Shore.step == ShoreStep.Angler && Shore.anglers > 0 &&
                progress.TryAdvanceShore(ShoreStep.House) && Shore.constructionBriefing != ConstructionBriefing.Complete)
                Shore.constructionBriefing = ConstructionBriefing.InDialogue;
            if (Shore.waitingRecruits > 0) AdmitWaitingRecruits();
        }
        finally { resolvingHours = false; }

        Save();
        ShowShore();
    }

    string MorningReport()
    {
        if (!Shore.singleTribeLayout || Shore.morningCargo == null) return "";
        string[] names = { "брёвна", "рыба", "доски", "лён", "канаты", "парусина", "смола", "камень" };
        var goods = new List<string>();
        for (int i = 0; i < names.Length; i++)
            if (Shore.morningCargo[i] > 0) goods.Add($"{names[i]} {Shore.morningCargo[i]}");
        return goods.Count == 0 ? "" : "\nК утру от рабочих: " + string.Join(", ", goods);
    }

    UnityEngine.UI.Button HourAction(string label, int hours, Action work,string resource = null,int amount = 0)
    {
        if (panel.HasMapActions)
            return panel.MapWorkAction(label,hours,HoursLeft >= hours,() => StartCoroutine(CompleteMapWork(hours,work)),resource,amount);
        return panel.HourAction(label,hours,HoursLeft >= hours,() => SpendHours(hours,work));
    }

    System.Collections.IEnumerator CompleteMapWork(int hours, Action work)
    {
        if (!panel.HasMapActions || panel.IsMapWorkInProgress) yield break;

        modal = true;
        panel.StartMapProgress();
        float elapsed = 0f;
        const float duration = .65f;
        while (elapsed < duration && panel.IsMapWorkInProgress)
        {
            panel.MapProgress(elapsed / duration);
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }
        if (panel.IsMapWorkInProgress) SpendHours(hours,work);
    }

    bool CanEndShoreDay => !TeachingShore || Shore.step == ShoreStep.House ||
        Shore.step == ShoreStep.Angler && Shore.anglers > 0 ||
        Shore.step is ShoreStep.Village or ShoreStep.Crew &&
            HoursLeft < Mathf.Max(ExplorationHours, Campaign.RepairWoodHours);

    bool CanUseTutorialCell(int cell)
    {
        if (!TeachingShore) return true;
        if (plannedBuilding == Building.House) return IsExplored(cell);
        if (cell == tutorialScoutCell && cell >= 0) return true;
        return Shore.step switch
        {
            ShoreStep.Village when RepairQuestActive => cell == RepairObjective() || cell == village,
            ShoreStep.Village => cell == village,
            ShoreStep.Crew => cell == grove,
            ShoreStep.Port or ShoreStep.Angler => cell == PortCell,
            ShoreStep.House => progress.wood < HouseCost && distance.ContainsKey(cell) && AvailableForest(cell),
            _ => false
        };
    }

    float ShiftPhase => Mathf.Clamp01((float)Shore.usedHours / DailyHours);
    string ShiftLightName => ShiftPhase >= 5f / 6f ? "Ночь" : ShiftPhase >= .58f ? "Закат"
        : ShiftPhase < .15f ? "Рассвет" : "День";

    void UpdateShiftLighting(float blend)
    {
        if (Shore?.singleTribeLayout != true) return;
        float dawn = 1f - Mathf.InverseLerp(0f, .22f, ShiftPhase);
        float dusk = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.58f, 5f / 6f, ShiftPhase));
        Color target = dusk > 0f
            ? Color.Lerp(new Color(.32f,.13f,.09f,0f), new Color(.025f,.045f,.11f,.63f), dusk)
            : new Color(.21f,.105f,.07f, .22f * dawn);
        panel.TintWorld(target, blend);
        bool fireVisible = villageFireVisual != null && villageFireVisual.gameObject.activeInHierarchy;
        float fireStrength = fireVisible ? dusk * campfireBrightness : 0f;
        if (campfireLight != null) campfireLight.intensity = 2.45f * fireStrength;
        if (fireVisible)
        {
            var firePos = world.CellPosition(villageFire);
            Shader.SetGlobalVector("_VillageFireGlow", new Vector4(firePos.x, firePos.z, 3.6f * world.HexSize, fireStrength));
        }
        else Shader.SetGlobalVector("_VillageFireGlow", Vector4.zero);
    }

    void ShowShoreClock()
    {
        string dawnCaption = progress.day == CampaignDays ? "Последний день" : "До рассвета";
        panel.ShoreDayHud(progress.day,HoursLeft,CampaignDays,DailyHours,dawnCaption,ConfirmEndDay,CanEndShoreDay,ShiftLightName);
    }

    void ConfirmEndDay()
    {
        if (!CanEndShoreDay) return;
        modal = true;
        worldClick.Cancel();
        bool last = progress.day == CampaignDays;
        panel.Show($"День {progress.day} из {CampaignDays}",last ? "Последний день. На рассвете упадёт метеорит." : "Рабочие закончат смену. Поставка — утром.",true);
        panel.StatusBar("Осталось часов",HoursLeft,DailyHours,new Color(.94f,.77f,.46f));
        if (last) panel.StatusRow("Метеорит", "На рассвете");
        if (Residents > 0) panel.StatusRow("На работе",$"{AssignedWorkers(Shore)} из {Residents}");
        if (!last && Shore.singleTribeLayout)
        {
            var forecast = DawnForecast();
            panel.StatusRow("Поставка к утру", "В наличии + поступит = итог до ужина");
            panel.StockGrid();
            foreach (Cargo cargo in Enum.GetValues(typeof(Cargo)))
            {
                int current = StockBalance(cargo);
                int added = forecast[(int)cargo];
                if (current == 0 && added == 0) continue;
                int total = current + added;
                panel.StockTile(cargo.ToString(), total, $"{current} + {added} = {total}", total >= StockLimit);
            }
        }
        HourAction(last ? "Завершить последний день" : "До рассвета",HoursLeft,null);
        panel.Action("Назад", ShowShore);
    }

    void SpendHours(int hours, Action personalWork)
    {
        if (resolvingHours || hours <= 0 || hours > HoursLeft || progress.day > CampaignDays || progress.trace >= TraceLimit) return;
        panel.ClearMapSelection();
        resolvingHours = true;
        try
        {
            bool hadResidents = Shore.step >= ShoreStep.Crew;
            personalWork?.Invoke();
            Shore.usedHours += hours;
            if (hadResidents && progress.trace < TraceLimit)
            {
                float elapsed = hours * CampaignHourSeconds;
                AdvanceWork(elapsed);
                if (Shore.singleTribeLayout) AdvanceDeliveries(elapsed);
            }
            if (HoursLeft == 0 && progress.trace < TraceLimit && !Shore.singleTribeLayout)
                ProcessDawn();
            if (!AwaitingDawn && Shore.waitingRecruits > 0) AdmitWaitingRecruits();
        }
        finally { resolvingHours = false; }
        Save();
        if (AwaitingDawn || progress.day > CampaignDays || progress.trace >= TraceLimit || HoursLeft == DailyHours) ShowShore();
        else if (viewingExpedition) ViewExpedition();
        else if (!modal || inPersonalMenu) ShowShore();
    }

    void ProcessDawn()
    {
        if (Shore.step >= ShoreStep.Crew)
        {
            int queuedLogs = Shore.morningCargo[(int)Cargo.Logs], queuedFish = Shore.morningCargo[(int)Cargo.Fish];
            if (Shore.singleTribeLayout)
            {
                GrowAndHarvestFlax();
                HarvestQuarries();
            }
            bool deliveredCargo = TickShipments(Shore.singleTribeLayout ? CampaignHourSeconds : 100000f,
                completeStoneAtDawn: Shore.singleTribeLayout);
            if (!Shore.singleTribeLayout)
                for (int i = 0; i < Shore.morningCargo.Length; i++)
                {
                    int delivered = Unload((Cargo)i, Shore.morningCargo[i]);
                    Shore.morningCargo[i] -= delivered;
                    deliveredCargo |= delivered > 0;
                }
            int logs = queuedLogs - Shore.morningCargo[(int)Cargo.Logs];
            int fish = queuedFish - Shore.morningCargo[(int)Cargo.Fish];
            if (deliveredCargo) AudioManager.ResourceGain();
            ResolveDawn();
            Shore.nightReport = $"Поставка на рассвете: {logs} брёвен, {fish} рыбы. " + Shore.nightReport;
        }
        Shore.usedHours = 0;
        Shore.fishCaughtToday = 0;
        progress.day++;
        GrowPlantedForest();
        if (Shore.step >= ShoreStep.Crew && progress.day <= CampaignDays) RefreshDailyOrder();
        if (Shore.singleTribeLayout)
        {
            Shore.daySummary = null;
            if (progress.day <= CampaignDays) CurrentDaySummary();
        }
    }

    bool inPersonalMenu;
    bool OpenWorkHex(int cell)
    {
        bool land = world.IsLand(cell);
        bool first = cell == grove && Shore.step == ShoreStep.Crew;
        bool forest = land && (first || AvailableForest(cell));
        bool resin = IsResinSite(cell);
        bool port = cell == PortCell;
        if (land && (ExtraBuildingAt(Shore, cell) != Building.None || IsWarehouse(cell) || cell == village || cell == platform || cell == tribalShipyard ||
            Shore.hasMill && Shore.millCell == cell || cell == LoggingCampCell || cell == CraftWorkshopCell || HasQuarryField(cell) || Shore.flaxSite == cell + 1 || Shore.saplingSite == cell + 1 ||
            Shore.houses.Contains(cell) || HasFirstShoreHouse && cell == FirstHouseCell || plankCells.Contains(cell)))
            return false;

        bool clearing = land && Shore.fields.Contains(cell);
        bool fishing = !land || port || !forest && !resin && IsCoast(cell) &&
            (clearing || TerrainAt(cell) == HexTileType.Sand || TerrainAt(cell) == HexTileType.Grass);
        bool buildable = land && (CanPlaceBuilding(Building.House, cell) ||
            Shore.step == ShoreStep.Port && CanPlaceBuilding(Building.Port, cell));
        bool canReplant = buildable && CanOpenConstruction && Shore.step == ShoreStep.Settled && clearing && Shore.saplingSite == 0;
        if (!forest && !resin && !fishing && !canReplant) return false;

        string name = forest ? "Лес" : resin ? "Смоляная поляна" :
            port ? (Shore.step >= ShoreStep.Angler ? "Рыбацкий порт" : "Ловля с берега") :
            !land ? "Прибрежная вода" : clearing ? "Вырубка" : fishing ? "Берег" : "Свободный участок";
        modal = false;
        inPersonalMenu = true;
        worldClick.Cancel();
        panel.MapActions(view,world.CellPosition(cell),name);
        DrawSelectionBoundary(new HashSet<int>{cell});
        if (resin && Shore.villageDistrict)
            panel.MapCaption($"Смола · {ResinRemaining(cell)}/{ResinPerSite}");
        if (forest)
        {
            int remaining = ManualWoodRemaining(cell, first);
            if (remaining == 0 && first)
            {
                Shore.manualWood?.RemoveAll(site => site.cell == cell);
                ClearFirstForest();
                Shore.work = LoggingWork;
                AdvanceShore(ShoreStep.Port);
                return true;
            }
            if (remaining == 0)
            {
                FinishForestPlot(cell);
                Save();
                ShowShore();
                return true;
            }
            int storage = StockLimit - progress.wood;
            int logs = Mathf.Min(remaining, storage, Mathf.FloorToInt(HoursLeft * Balance.ManualLogsPerHour));
            panel.MapCaption(storage <= 0 ? "Склад полон · освободите место для брёвен" :
                logs <= 0 ? "Сегодня на рубку не хватает часов" : $"Лес · осталось брёвен: {remaining}");
            if (logs > 0)
                HourAction("Рубить", Mathf.Max(1, Mathf.CeilToInt(logs / Balance.ManualLogsPerHour)),
                    () => HarvestWoodByHand(cell, first, logs), "Logs", logs);
        }
        if (fishing)
        {
            int catchYield = Mathf.Min(Balance.ManualCatchYield, FishRemainingToday, StockLimit - progress.food);
            if (catchYield > 0)
                HourAction("Ловить", Balance.ManualCatchHours, () =>
                {
                    int landed = Unload(Cargo.Fish, Mathf.Min(catchYield, FishRemainingToday));
                    if (landed == 0) return;
                    Shore.fishCaughtToday += landed;
                    AudioManager.ManualFishingCaught();
                }, "Fish", catchYield);
            else if (!forest) panel.MapCaption(FishRemainingToday == 0 ? "Дневной улов исчерпан" : "Рыба · склад полон");
        }
        if (resin)
        {
            int amount = Mathf.Min(Balance.ManualResinLimit,ResinRemaining(cell),StockLimit - Shore.resin);
            if (amount > 0)
                HourAction("Собрать",amount,() =>
                {
                    if (Unload(Cargo.Resin,HarvestResin(cell,amount)) > 0) AudioManager.ResinGather();
                },"Resin",amount);
            if (Shore.step == ShoreStep.Settled)
                MapCrew(cell,WorkerRole.Resin,"Смоляная поляна");
        }
        if (fishing && FisheryWorksCell < 0 && (port || Shore.step < ShoreStep.Angler))
            MapCrew(cell,WorkerRole.Fishing,"Рыбаки");
        if (canReplant)
            panel.Action("Восстановить лес", () => OpenProductionSite(cell));
        panel.MapClose(ShowShore);
        return true;
    }

    void ShowCampaignClock()
    {
        int speed = Shore.speed == 0 ? Shore.resumeSpeed : Shore.speed;
        campaignClockLabel = panel.CampaignClock(CampaignClockText(), Shore.speed == 0 ? "Продолжить" : "Пауза",
            $"×{speed}", () =>
            {
                if (Shore.speed == 0)
                    Shore.speed = Shore.resumeSpeed;
                else
                {
                    Shore.resumeSpeed = Shore.speed;
                    Shore.speed = 0;
                }
                Save();
                ShowShore();
            }, () =>
            {
                Shore.resumeSpeed = speed == 1 ? 4 : speed == 4 ? 12 : 1;
                if (Shore.speed != 0) Shore.speed = Shore.resumeSpeed;
                Save();
                ShowShore();
            });
    }


    int RepairLogs => Campaign.RepairLogs;
    float RepairWoodTime => Campaign.RepairWoodHours * CampaignHourSeconds;
    float RepairStoneTime => Campaign.RepairStoneHours * CampaignHourSeconds;

    bool ValidRepairGather(ShoreState state) =>
        Enum.IsDefined(typeof(RepairGather), state.repairGather) &&
        state.repairWoodSeconds >= 0 && state.repairWoodSeconds <= RepairWoodTime &&
        state.repairStoneSeconds >= 0 && state.repairStoneSeconds <= RepairStoneTime;

    bool RepairSuppliesReady => Shore.repairWoodSeconds >= RepairWoodTime;

    void AcceptShipyardRepair()
    {
        progress.metVillage = true;
        progress.repairAccepted = true;
        Shore.work = 0;
        Shore.step = ShoreStep.Village;
        Save();
        ShowShore();
    }

    bool RepairQuestActive => Shore.singleTribeLayout && Shore.step == ShoreStep.Village &&
        progress.repairAccepted && !progress.dockRepaired;

    int RepairObjective() => RepairSuppliesReady ? tribalShipyard : repairForest;

    string RepairProgressText() => RepairSuppliesReady
        ? $"Дерево · {RepairLogs}/{RepairLogs}. Щёлкните по отмеченному причалу и передайте материалы."
        : $"Щёлкните по отмеченному лесу и выберите «Заготовить». Для ремонта нужно брёвен: {RepairLogs}.";

    void ShowRepairJournal()
    {
        modal = true;
        worldClick.Cancel();
        panel.Show(Dialogues.Get("elder.repair").Answer("1"), RepairProgressText(), true);
        panel.Action(Dialogues.Get("elder.repair").Answer("2"), () => FocusRepairSite(repairForest));
        panel.Action(Dialogues.Get("elder.repair").Answer("3"), () => FocusRepairSite(tribalShipyard));
        panel.Action(Dialogues.Get("elder.repair").Answer("4"), ShowShore);
    }

    void FocusRepairSite(int cell)
    {
        ShowShore();
        if (!IsExplored(cell)) cell = FrontierToward(cell);
        if (cell < 0) return;
        shoreMarker.position = world.CellPosition(cell) + Vector3.up * (.06f * world.HexSize);
        shoreMarker.gameObject.SetActive(true);
        if (cameraRig != null) cameraRig.FocusAt(world.CellPosition(cell));
    }

    void SelectRepairSite(int cell)
    {
        if (cell == tribalShipyard)
        {
            modal = true;
            worldClick.Cancel();
            modal = false;
            inPersonalMenu = true;
            panel.MapActions(view,world.CellPosition(cell),"Повреждённый причал");
            if (RepairSuppliesReady) HourAction("Передать материалы", Campaign.RepairDeliveryHours, FinishShipyardRepair);
            panel.MapClose(ShowShore);
            return;
        }
        if (cell == village)
        {
            ShowRepairJournal();
            return;
        }
        if (cell != repairForest || RepairSuppliesReady) return;
        float left = RepairWoodTime - Shore.repairWoodSeconds;
        int hours = Mathf.CeilToInt(left / CampaignHourSeconds);
        modal = false;
        inPersonalMenu = true;
        panel.MapActions(view,world.CellPosition(cell),"Лес для ремонта причала");
        HourAction("Заготовить", hours, () =>
        {
            Shore.repairWoodSeconds = RepairWoodTime;
            Shore.repairGather = RepairGather.None;
            Shore.fields.Add(repairForest);
            world.GetComponent<HexNatureLayer>()?.ClearForBuilding(repairForest);
            AudioManager.WoodChop();
            ShowShore();
        },"Logs",RepairLogs);
        panel.MapClose(ShowShore);
    }

    void FinishShipyardRepair()
    {
        if (Shore.step != ShoreStep.Village || !progress.repairAccepted ||
            progress.dockRepaired || !RepairSuppliesReady) return;
        progress.dockRepaired = progress.yardOpen = true;
        RecordDayEvent("Поручение старейшины выполнено. Причал восстановлен.");
        progress.trust = Mathf.Min(100, progress.trust + Campaign.RepairTrust);
        Shore.step = ShoreStep.Crew;
        Shore.elderThanksPending = true;
        RefreshDailyOrder();
        DrawShipyard();
        DrawWarehouse(warehouseCell);
        AudioManager.Construction();
        Save();

        ShowShore();
    }

    const string ElderRepairReward =
        "Доверие {trust}/100 (+{repairTrust})\n\nДоверие с племенем повысилось, старейшина даёт вам двух рабочих и открывает торговую площадь для обмена ресурсами, а также даёт вам место под склад";

    void FinishElderDialogue()
    {
        repairBriefingQuestions = 0;
        ShowRepairBriefing("main", 0);
    }

    void ShowElderRepairReward()
    {
        Shore.elderThanksPending = false;
        if (Shore.constructionBriefing == ConstructionBriefing.None)
            Shore.constructionBriefing = ConstructionBriefing.WaitingForCrew;
        Save();
        modal = true;
        panel.Show(Dialogues.Get("elder.afterRepair").Answer("1"),
            StoryDialogueData.Fill(ElderRepairReward, ("trust", progress.trust), ("repairTrust", Campaign.RepairTrust)), true);
        panel.ElderPortrait();
        panel.Action(Dialogues.Get("elder.afterRepair").Answer("4"), ShowShore);
    }

    int repairBriefingQuestions;

    void ShowRepairBriefing(string part, int index)
    {
        modal = true;
        worldClick.Cancel();
        var branch = Dialogues.Get("keeper.repair." + part);
        var line = branch.lines[index];
        panel.StoryDialogue(line.title, line.text);
        if (part == "main" && index >= 8 && index <= 13)
            panel.StatusRow("След", $"{progress.trace}/{TraceLimit}");
        else if (part == "main" && index >= 14)
        {
            panel.StatusRow("Свободно", FreeWorkers.ToString());
            panel.StatusRow("Довольство", $"{Shore.happiness}/100");
        }

        void Next()
        {
            if (index + 1 < branch.lines.Length) ShowRepairBriefing(part, index + 1);
            else if (part == "finish") FinishRepairBriefing();
            else ShowRepairBriefingChoices();
        }
        panel.Action(part == "finish" && index == branch.lines.Length - 1 ? "На остров" : "Далее", Next);
        panel.AllowDialogueSkip(FinishRepairBriefing);
    }

    void ShowRepairBriefingChoices()
    {
        panel.StoryDialogue("Хранитель", "Что ещё хочешь узнать?");
        AddQuestion("crew", 1);
        AddQuestion("ship", 2);
        panel.Action("Завершить разговор", () => ShowRepairBriefing("finish", 0));
        panel.AllowDialogueSkip(FinishRepairBriefing);

        void AddQuestion(string part, int flag)
        {
            if ((repairBriefingQuestions & flag) != 0) return;
            panel.Action(Dialogues.Get("keeper.repair." + part).title, () =>
            {
                repairBriefingQuestions |= flag;
                ShowRepairBriefing(part, 0);
            });
        }
    }

    void FinishRepairBriefing()
    {
        if (Shore.elderThanksPending) ShowElderRepairReward();
    }

    const string KeeperConstructionText = "Улов принесли на склад. Часы уходят на разведку, добычу и стройку, а рабочие трудятся, пока ты занят. Теперь выбери дом в меню строительства и поставь его на свободной клетке.";

    void CloseWorkerPanel()
    {
        if (!TeachingShore && Shore.constructionBriefing == ConstructionBriefing.WaitingForCrew)
        {
            Shore.constructionBriefing = ConstructionBriefing.InDialogue;
            Save();
        }
        ShowShore();
    }

    void ShowKeeperConstructionBriefing(bool openCatalog = false)
    {
        modal = true;
        worldClick.Cancel();
        shoreMarker.gameObject.SetActive(false);
        panel.StoryDialogue("Хранитель",KeeperConstructionText);
        panel.Action("К строительству", () =>
        {
            if (Shore.constructionBriefing != ConstructionBriefing.InDialogue) return;
            Shore.constructionBriefing = ConstructionBriefing.Complete;
            Save();
            if (openCatalog) OpenCatalog();
            else ShowShore();
        });
    }

    enum Building { None, Port, House, Mill, Planks, Warehouse, Flax, Quarry, FisheryWorks, LoggingCamp, CraftWorkshop }
    Building plannedBuilding;
    bool catalogOpen;

    bool guideOpen;

    void ShowResourceGuide(int page)
    {
        guideOpen = true;
        modal = true;
        worldClick.Cancel();
        if (preview != null) preview.SetActive(false);
        PreviewWarehouseRoute(-1);
        switch (page)
        {
            case 0:
                panel.Show("Схема ресурсов · Поселение", $"В игре   •   Брёвна: {progress.wood}   Рыба: {progress.food}   Доски: {progress.boards}\nВ лесу осталось: {(distance.Keys.Count(AvailableForest) + (Shore.step < ShoreStep.Port ? 1 : 0)) * LogsPerPlot} брёвен\nНажмите на лес для рубки. Здания выбирайте в меню строительства. Груз доступен после доставки на склад.", true);
                panel.Chain("Лесная клетка", "Рубка", $"{LogsPerPlot} брёвен + поле");
                panel.Chain($"{Balance.PortLogs} брёвен", "Порт + рыбак", $"{DailyHours * CatchYield} рыбы за день на рыбака");
                panel.Chain($"{HouseCost} бревна", "Дом", $"{Balance.BedsPerHouse} места");
                panel.Chain($"{MillInput} бревна", Shore.singleTribeLayout ? "Пильня + пильщик" : "Лесопилка + пильщик", DailyOutput(WorkerRole.Sawing));
                break;
            case 1:
                panel.Show("Схема ресурсов · Первый корабль", $"Льняной двор даёт лён, из которого в мастерской делают канаты и парусину. Для корабля верфи нужны {Campaign.YardHullBoards} доски, {Campaign.YardRiggingRope} канатов, {Campaign.YardSailcloth} рулона парусины и {Campaign.YardSealResin} порции смолы. В дорогу нужно {Campaign.YardProvisionsFish} рыбы.", true);
                panel.Chain("Брёвна", "Доски", "Корпус");
                panel.Chain("Поле", "Лён", "Канаты и парусина");
                panel.Chain("Живая роща", "Смола", "Герметизация корпуса");
                break;
            case 2:
                panel.Show("Схема ресурсов · Мастерские", "По плану кампании. Металлург, оптик и инженер открывают эти производства на островах экспедиции.", true);
                panel.Chain("Брёвна", "Древесный уголь");
                panel.Chain("Железная руда + уголь", "Железо", "Скобы, балки, шестерни");
                panel.Chain("Песок + топливо", "Стекло", "Линзы");
                panel.Chain("Медная руда + уголь", "Медь", "Оправы и проволока");
                panel.Chain("Глина", "Обжиг", "Кирпич и изоляторы");
                break;
            default:
                panel.Show("Схема ресурсов · Машина времени", "По плану кампании. Три детали из руин нужны для сборки на стартовом острове.", true);
                panel.Chain("Кирпич, доски, скобы", "Основание");
                panel.Chain("Балки, шестерни и временной якорь", "Рама");
                panel.Chain("Линзы, оправы и фазовая призма", "Кольцо");
                panel.Chain("Проволока, ткань, смола", "Катушки");
                panel.Chain("Катушки, изоляторы и ядро перехода", "Привод");
                break;
        }
        if (page > 0) panel.Action("Предыдущая схема", () => ShowResourceGuide(page - 1));
        if (page < 3) panel.Action("Следующая схема", () => ShowResourceGuide(page + 1));
        panel.Action("Вернуться на остров", ShowShore);
    }

    void OpenCatalog()
    {
        if (!CanOpenConstruction) return;
        if (!AdvancedConstruction && Shore.constructionBriefing is ConstructionBriefing.WaitingForCrew or ConstructionBriefing.InDialogue)
        {
            Shore.constructionBriefing = ConstructionBriefing.InDialogue;
            Save();
            ShowKeeperConstructionBriefing(openCatalog: true);
            return;
        }
        plannedBuilding = Building.None;
        RemovePreview();
        PreviewWarehouseRoute(-1);
        catalogOpen = true;
        modal = true;
        worldClick.Cancel();
        string help = "Выберите постройку, затем нажмите на клетку острова.";
        if (Shore.singleTribeLayout && !TeachingShore && !Shore.hasMill && Shore.blocks < BuildingStoneCost(Building.Mill))
            help += "\nДля пильни нужен камень. Каменоломня стоит брёвна и строится рядом с открытой скалой.";
        panel.Show("Строительство", help, true);
        panel.DockCatalog(ShowShore);
        BuildingOption(Building.House, "Дом");
        if (TeachingShore) return;
        if (!Shore.singleTribeLayout) BuildingOption(Building.Port, "Рыбацкий порт");
        else
        {
            BuildingOption(Building.FisheryWorks, "Промысел");
            BuildingOption(Building.Quarry, "Каменоломня");
        }
        if (Shore.singleTribeLayout) BuildingOption(Building.LoggingCamp, "Лесопилка");
        BuildingOption(Building.Mill, Shore.singleTribeLayout ? "Пильня" : "Лесопилка");
        BuildingOption(Building.Warehouse, $"Склад (+{WarehouseCapacity})");
        BuildingOption(Building.Flax, "Льняной двор");
        if (Shore.singleTribeLayout) BuildingOption(Building.CraftWorkshop, "Мастерская");
    }

    (int cost, bool boards, bool unlocked) BuildingOffer(Building building) => building switch
    {
        Building.Port => (Balance.PortLogs, false, !Shore.singleTribeLayout && !HasShorePort && (Shore.step == ShoreStep.Port || AdvancedConstruction)),
        Building.FisheryWorks => (Balance.FisheryWorksBoards, true, Shore.singleTribeLayout && AdvancedConstruction),
        Building.House => (HouseCost, false, Shore.step == ShoreStep.House || AdvancedConstruction),
        Building.Mill => (MillCost, false, AdvancedConstruction && (!Shore.hasMill || Shore.singleTribeLayout)),
        Building.LoggingCamp => (Balance.LoggingCampBoards, true, Shore.singleTribeLayout && AdvancedConstruction),
        Building.CraftWorkshop => (Balance.CraftWorkshopBoards, true, Shore.singleTribeLayout && AdvancedConstruction),
        Building.Warehouse => (WarehouseCost, false, AdvancedConstruction),
        Building.Flax => (Balance.FlaxYardBoards, true, AdvancedConstruction && (Shore.flaxSite == 0 || Shore.singleTribeLayout)),
        Building.Planks => (Balance.PlankPathBoards, true, false),
        Building.Quarry => (QuarryCost, false, AdvancedConstruction),
        _ => (0, false, false)
    };

    int BuildingTrace(Building building) => building switch
    {
        Building.Port => Campaign.PortTrace,
        Building.House => Campaign.HouseTrace,
        Building.Mill => Campaign.MillTrace,
        Building.Quarry => Campaign.QuarryTrace,
        Building.Planks => Campaign.PlankPathTrace,
        _ => Campaign.OtherBuildingTrace
    };

    string TracePreview(int amount) => $"След +{amount}" +
        (progress.trace + amount >= TraceLimit ? " · Хранитель оборвёт твой путь" : "");

    int BuildingStock(bool boards) => StockBalance(boards ? Cargo.Boards : Cargo.Logs);
    int BuildingStoneCost(Building building) => Shore.singleTribeLayout && building == Building.Mill ? Balance.MillStone : 0;

    bool CanAffordBuilding(Building building, int cost, bool boards)
        => BuildingStock(boards) >= cost && StockBalance(Cargo.Stone) >= BuildingStoneCost(building);

    void BuildingOption(Building building, string name)
    {
        var (cost, useBoards, unlocked) = BuildingOffer(building);
        int stock = BuildingStock(useBoards);
        int stone = BuildingStoneCost(building);
        bool affordable = CanAffordBuilding(building, cost, useBoards);
        bool available = unlocked && affordable;
        string status = !unlocked ? BuildingLockReason(building)
            : stock < cost ? $"Не хватает {cost - stock} {(useBoards ? "дос." : "бр.")}"
            : !affordable ? $"Не хватает {stone - StockBalance(Cargo.Stone)} кам." : "";
        int increase = BuildingTrace(building);
        bool lethal = Shore.singleTribeLayout && progress.trace + increase >= TraceLimit;
        string influence = !Shore.singleTribeLayout ? "" : lethal
            ? $"+{increase} · гибель" : $"След +{increase}";
        string details = name + "   ·   " + cost + (useBoards ? " дос." : " бр.");
        if (influence.Length > 0) details += "   ·   " + influence;
        if (building == Building.FisheryWorks) details += "   ·   Улучшает улов рыбаков";
        if (building == Building.CraftWorkshop) details += "   ·   Лён → канаты и парусина";
        if (building == Building.Quarry) details += "   ·   Добывает камень из соседней скалы";
        if (building == Building.Mill && Shore.singleTribeLayout) details += "   ·   Брёвна → доски";
        if (!available) details += "   ·   " + status;
        panel.Blueprint(name,building.ToString(),cost,useBoards,available,lethal,details,() =>
        {
            var current = BuildingOffer(building);
            if (!catalogOpen || !current.unlocked || !CanAffordBuilding(building, current.cost, current.boards))
                return;
            plannedBuilding = building;
            ShowShore();
        }, stone);
    }

    string BuildingLockReason(Building building) => building switch
    {
        _ => "Сначала поговорите с Хранителем о строительстве"
    };

    bool CanConfirmBuilding(Building building, int cell)
    {
        var (cost, boards, unlocked) = BuildingOffer(building);
        return unlocked && CanAffordBuilding(building, cost, boards) && CanPlaceBuilding(building, cell);
    }

    bool CanPlaceBuilding(Building building, int cell)
    {
        if (!IsExplored(cell) || cell == FisheryWorksCell || ExtraBuildingAt(Shore, cell) != Building.None) return false;
        if (building == Building.Quarry && (!IsQuarryField(cell) || QuarryCliffAt(cell) < 0)) return false;
        if (HasQuarryField(cell) || Shore.saplingSite == cell + 1 || StartingLandmark(cell) || (Shore.singleTribeLayout && cell == reservedFishingShore &&
            building != Building.Port && Shore.step < ShoreStep.Angler)) return false;
        if (!distance.ContainsKey(cell) || IsWarehouse(cell) || plankCells.Contains(cell) || NeighborCell(cell) || cell == village || cell + 1 == Shore.flaxSite || Shore.houses.Contains(cell)
            || (HasShorePort && cell == PortCell)
            || (HasFirstShoreHouse && cell == FirstHouseCell)
            || (Shore.hasMill && cell == Shore.millCell) || cell == LoggingCampCell || cell == CraftWorkshopCell || Shore.woodQueue.Contains(cell)) return false;
        var tile = world.GetTile(cell % world.Width, cell / world.Width);
        bool cleared = Shore.fields.Contains(cell) || (cell == grove && Shore.step >= ShoreStep.Port);
        if (!cleared)
        {
            if (tile.type != HexTileType.Grass && tile.type != HexTileType.Sand &&
                !(building == Building.Quarry && tile.type == HexTileType.Stone)) return false;
            if (Shore.singleTribeLayout && building == Building.Port && cell == reservedFishingShore)
                return true;
            var nature = world.GetComponent<HexNatureLayer>();
            if (nature != null && nature.HasForest(cell)) return false;
        }
        if (building == Building.LoggingCamp && LoggingRadiusOverlaps(cell)) return false;
        if (building == Building.Flax && !cleared && tile.type != HexTileType.Grass) return false;
        return building is not (Building.Port or Building.FisheryWorks) || IsCoast(cell);
    }

    void UpdateBuildPreview(int cell)
    {
        if (cell < 0)
        {
            if (preview != null) preview.SetActive(false);
            HideLoggingRadius();
            PreviewWarehouseRoute(-1);
            shoreMarker.gameObject.SetActive(false);
            return;
        }
        if (preview == null)
        {
            var model = CreateCampaignVisual(PlacementModel(plannedBuilding), "Размещение", cell);
            previewUsesPrefab = model != null;
            if (previewUsesPrefab) preview = model.gameObject;
            else if (plannedBuilding == Building.CraftWorkshop) preview = DrawCraftWorkshop(cell, "Размещение").gameObject;
            else if (plannedBuilding is not (Building.Port or Building.FisheryWorks) && plannedBuilding != Building.Planks && plannedBuilding != Building.Warehouse && plannedBuilding != Building.Quarry && settlement != null)
                preview = settlement.StoryModel(plannedBuilding == Building.Mill ? 1 : 0, cell, true);
            if (preview == null)
                preview = Piece("Размещение", cell, PrimitiveType.Cube, Color.white, .8f,
                    plannedBuilding == Building.Warehouse ? .4f : (plannedBuilding == Building.Planks || plannedBuilding == Building.Quarry) ? .05f : plannedBuilding == Building.Mill ? .55f : .72f).gameObject;
            previewRenderers = preview.GetComponentsInChildren<Renderer>();
            previewTint ??= new MaterialPropertyBlock();
        }
        preview.SetActive(true);
        var pose = preview.transform;
        if (plannedBuilding is Building.Port or Building.FisheryWorks)
            PositionPort(pose, cell, !previewUsesPrefab);
        else
        {
            pose.position = world.CellPosition(cell);
            if (!previewUsesPrefab && pose.childCount == 0)
                pose.position += Vector3.up * (pose.localScale.y * .5f);
            if (plannedBuilding == Building.Planks)
                pose.rotation = PlankRotation(cell);
            else if (plannedBuilding == Building.Quarry)
                PositionQuarry(pose, QuarryCliffAt(cell), cell);
        }
        bool canPlace = CanConfirmBuilding(plannedBuilding, cell);
        PreviewWarehouseRoute(canPlace ? cell : -1);
        if (plannedBuilding == Building.LoggingCamp) ShowLoggingRadius(cell, canPlace);
        string reason = canPlace ? "" : plannedBuilding == Building.LoggingCamp && LoggingRadiusOverlaps(cell)
            ? "\nРадиус пересекается с другой лесопилкой."
            : plannedBuilding == Building.Quarry && QuarryCliffAt(cell) < 0
                ? "\nРядом нужна открытая скала с запасом камня."
                : "\nЗдесь нельзя построить. Выберите свободную подходящую клетку.";
        panel.SetBody(ShoreText(shoreMessage + reason));
        var color = canPlace ? new Color(.22f,1f,.55f,.7f) : new Color(1f,.18f,.12f,.7f);
        shoreMarker.gameObject.SetActive(true);
        if (!IsExplored(cell)) cell = FrontierToward(cell);
        if (cell < 0) return;
        shoreMarker.position = world.CellPosition(cell) + Vector3.up * (.07f * world.HexSize);
        markerHighlight.startColor = markerHighlight.endColor = new Color(color.r, color.g, color.b, 1f);
        previewTint.SetColor("_Color", color);
        previewTint.SetColor("_BaseColor", color);
        foreach (var renderer in previewRenderers) renderer.SetPropertyBlock(previewTint);
    }

    bool previewUsesPrefab;
    Renderer[] previewRenderers;
    MaterialPropertyBlock previewTint;
    string shoreMessage;
    static readonly string[] CargoNames = {"Брёвна","Рыба","Доски","Лён","Канаты","Парусина","Смола","Камень"};

    string WarehouseTitle(int cell) => cell == warehouseCell ? "Главный склад" :
        $"Склад {Shore.extraWarehouses.IndexOf(cell) + 2}";

    int[] DawnForecast()
    {
        var totals = (int[])Shore.morningCargo.Clone();
        foreach (WorkerRole role in Enum.GetValues(typeof(WorkerRole)))
        {
            int amount = ForecastWorkerDelivery(role, out var cargo);
            totals[(int)cargo] = Mathf.Max(totals[(int)cargo], amount);
        }
        return totals;
    }

    void OpenStocks() => ShowWarehouse(-1);

    void ShowWarehouse(int cell)
    {
        if (!Shore.singleTribeLayout) cell = -1;
        modal = true;
        worldClick.Cancel();
        SyncWarehouseTotals();
        int limit = cell >= 0 ? WarehouseCapacity : StockLimit;
        panel.Show(cell >= 0 ? WarehouseTitle(cell) : "Запасы поселения",
            $"На один вид ресурса: {limit} · Рыбы на ужин: {MealsNeeded}", true);
        panel.StockGrid();
        var forecast = cell < 0 && Shore.singleTribeLayout ? DawnForecast() : null;
        foreach (Cargo cargo in Enum.GetValues(typeof(Cargo)))
        {
            int i = (int)cargo;
            int incoming = cell >= 0 ? WarehousePending(cell, cargo) : forecast?[i] ?? Shore.morningCargo[i];
            int amount = cell >= 0 ? StoreAt(cell).amounts[i] : StockBalance(cargo);
            panel.StockTile(cargo.ToString(), amount, incoming > 0 ? $"+{incoming} {(forecast == null ? "в пути" : "к рассвету")}" : null, amount >= limit);
        }
        if (Shore.singleTribeLayout)
        {
            if (cell == -1) panel.Action("Главный склад", () => ShowWarehouse(warehouseCell));
            else
            {
                var stores = Shore.extraWarehouses.Prepend(warehouseCell).ToArray();
                int index = Array.IndexOf(stores, cell);
                if (index > 0) panel.Action("Предыдущий склад", () => ShowWarehouse(stores[index - 1]));
                if (index >= 0 && index + 1 < stores.Length)
                    panel.Action("Следующий склад", () => ShowWarehouse(stores[index + 1]));
                panel.Action("Все запасы", OpenStocks);
            }
        }
        panel.Action("На остров", ShowShore);
    }

    void RefreshStocks()
    {
        panel.ShowStocks(progress.wood,progress.food,progress.boards,Shore.resin,Shore.blocks);
    }

    string ShoreText(string message) => Shore.singleTribeLayout ? message + routeHint + (saveFailed ? "\nНе удалось сохранить игру." : "") : message + (Shore.singleTribeLayout && Shore.step < ShoreStep.Settled &&
        !string.IsNullOrEmpty(Shore.nightReport) ? "\n" + Shore.nightReport : "") + MorningReport() + CargoStatus() + routeHint
        + (Shore.flaxSite > 0 ? $"\nЛён {Shore.flax} · канаты {Shore.rope} · парусина {Shore.canvas} · смола {Shore.resin}" : "")
        + (Shore.step >= ShoreStep.House ? "\nНа рыбака: " + DailyOutput(WorkerRole.Fishing) : "")
        + (saveFailed ? "\nНе удалось сохранить игру." : "");

    string WorkLabel() => (Shore.step == ShoreStep.Crew ? "Нажмите на лес для назначения. Лесорубы: " + Cutters : "Герой работает один")
        + " · " + Mathf.FloorToInt(100 * Shore.work / LoggingWork) + "% · участок: " + LogsPerPlot + " брёвен";

    void PlacePlannedBuilding(int cell)
    {
        var building = plannedBuilding;
        if (!CanConfirmBuilding(building, cell))
            return;

        if (Shore.singleTribeLayout && !resolvingHours)
        {
            modal = true;
            int hours = building == Building.FisheryWorks ? Balance.FisheryWorksHours : Balance.ConstructionHours;
            string timing = HoursLeft < hours
                ? $"Нужны часы: {hours}, осталось {HoursLeft}. Продолжите после рассвета."
                : $"Осталось {HoursLeft} ч.";
            panel.Show("Подтвердить строительство", $"{TracePreview(BuildingTrace(building))}. {timing}", true);
            var offer = BuildingOffer(building);
            panel.MaterialStatus(offer.boards ? "Доски" : "Брёвна", offer.cost.ToString(),
                offer.boards ? "Boards" : "Logs", BuildingStock(offer.boards) >= offer.cost);
            int stoneCost = BuildingStoneCost(building);
            if (stoneCost > 0) panel.MaterialStatus("Камень", stoneCost.ToString(), "Stone", StockBalance(Cargo.Stone) >= stoneCost);
            HourAction("Построить на выбранной клетке", hours, () => PlacePlannedBuilding(cell));
            panel.Action("Назад", ShowShore);
            return;
        }
        var (cost, useBoards, _) = BuildingOffer(building);
        if (!CanAffordBuilding(building, cost, useBoards) ||
            !TrySpendStock(useBoards ? Cargo.Boards : Cargo.Logs, cost, cell))
            return;
        int stone = BuildingStoneCost(building);
        if (stone > 0) TrySpendStock(Cargo.Stone, stone, cell);

        AudioManager.Construction();
        if (Shore.singleTribeLayout) ChargeBuildingTrace(building);
        if (building != Building.Planks)
            plannedBuilding = Building.None;

        if (BuildExtraFacility(building, cell))
        {
            Save();
            ShowShore();
            return;
        }

        switch (building)
        {
            case Building.Port:
                Shore.portSitePlusOne = cell + 1;
                DrawShorePort();
                SiteNotice(cell, "Порт готов", "Port");
                if (Shore.step == ShoreStep.Port)
                {
                    AdvanceShore(Shore.anglers > 0 ? ShoreStep.House : ShoreStep.Angler);
                    return;
                }
                break;
            case Building.House when Shore.step == ShoreStep.House || BriefedOnBuilding && !HasFirstShoreHouse:
                Shore.firstHouseSitePlusOne = cell + 1;
                DrawShoreHouse(cell);
                SiteNotice(cell, "Дом готов", "House");
                homesteadNotice = Dialogues.Get("shore.house").text;
                if (Shore.step == ShoreStep.House)
                {
                    AdvanceShore(ShoreStep.Settled);
                    return;
                }
                break;
            case Building.House:
                Shore.houses.Add(cell);
                DrawShoreHouse(cell);
                SiteNotice(cell, "Дом готов", "House");
                homesteadNotice = "Дом готов.";
                break;
            case Building.Quarry:
                int cliff = QuarryCliffAt(cell);
                if (!Shore.quarrySites.Contains(cliff)) Shore.quarrySites.Add(cliff);
                Shore.quarryFields ??= new List<QuarryField>();
                Shore.quarryFields.Add(new QuarryField { cliff = cliff, cell = cell });
                DrawQuarry(cliff, cell);
                break;
            case Building.FisheryWorks:
                Shore.fisheryWorksSitePlusOne = cell + 1;
                DrawFisheryWorks();
                SiteNotice(cell, "Рыбацкий промысел готов", "Building.FisheryWorks");
                break;
            case Building.Mill:
                BuildMill(cell);
                break;
            case Building.LoggingCamp:
                BuildLoggingCamp(cell);
                break;
            case Building.Warehouse:
                Shore.extraWarehouses.Add(cell);
                DrawWarehouse(cell);
                SiteNotice(cell, "Склад готов", "Warehouse");
                break;
            case Building.CraftWorkshop:
                Shore.craftWorkshopSitePlusOne = cell + 1;
                DrawCraftWorkshop(cell);
                SiteNotice(cell, "Мастерская готова", "Building.CraftWorkshop");
                break;
            case Building.Flax:
                Shore.flaxSite = cell + 1;
                DrawFlaxYard(cell);
                SiteNotice(cell, "Льняной двор готов", "Building.Flax");
                break;
            case Building.Planks:
                plankCells.Add(cell);
                Shore.planks.Add(cell);
                DrawPlanks(cell);
                SiteNotice(cell, "Настил готов", "Planks");
                break;
        }

        Save();
        ShowShore();
    }

    void SelectShore(int cell)
    {
        if (plannedBuilding != Building.None)
        {
            PlacePlannedBuilding(cell);
            return;
        }

        if (Shore.villageDistrict && Shore.step >= ShoreStep.Village && cell == villageMarket)
        {
            OpenVillageMarket();
            return;
        }

        if (Shore.singleTribeLayout && Shore.step >= ShoreStep.Crew && cell == platform)
        {
            modal = true;
            worldClick.Cancel();
            panel.Show("Площадка машины времени", "Здесь можно будет собрать машину, когда найдёте три реликвии.", true);
            panel.Action("На остров", ShowShore);
            return;
        }
        if (RepairQuestActive)
        {
            SelectRepairSite(cell);
            return;
        }
        if (Shore.singleTribeLayout && cell == tribalShipyard && Shore.step >= ShoreStep.Angler)
        {
            if (TeachingShore) SelectShoreWorkplace(cell, WorkerRole.Fishing, "Причал");
            else ShowCampaignShipyard();
            return;
        }
        if (HasQuarryField(cell))
        {
            SelectShoreWorkplace(cell, WorkerRole.Quarry, "Каменоломня");
            return;
        }
        if (IsFacility(cell, Building.FisheryWorks) || ExtraBuildingAt(Shore, cell) == Building.Port)
        {
            SelectShoreWorkplace(cell, WorkerRole.Fishing,
                IsFacility(cell, Building.FisheryWorks) ? FisheryWorksName : "Рыбацкий порт");
            return;
        }
        if (Shore.singleTribeLayout && Shore.step >= ShoreStep.Crew && OpenWorkHex(cell)) return;
        if (Shore.step >= ShoreStep.Crew && IsWarehouse(cell))
        {
            ShowWarehouse(cell);
            AddDemolitionAction(cell);
            return;
        }
        if (Shore.singleTribeLayout && (Shore.step == ShoreStep.Settled || BriefedOnBuilding) && OpenProductionSite(cell)) return;
        if (RemovableBuilding(cell) != Building.None)
        {
            ShowDemolition(cell);
            return;
        }
        if (Shore.step == ShoreStep.Settled && NeighborCell(cell))
        {
            VisitNeighbor(cell == NeighborSite(NeighborPeople.Reed) ? NeighborPeople.Reed : NeighborPeople.Oak);
            return;
        }
        if (Shore.singleTribeLayout && Shore.step >= ShoreStep.Crew && cell == village)
        {
            modal = true;
            worldClick.Cancel();
            ShowStoryPage("elder.dockReady", true, ("trust", progress.trust));
            panel.ElderPortrait();
            panel.Action("Ежедневное поручение", ShowDailyOrder);
            if (Shore.departed > 0) panel.Action("Вернуть жителя", ShowReturnQuest);
            panel.Action("На остров", ShowShore);
            return;
        }
        if (Shore.step >= ShoreStep.Port && Shore.step < ShoreStep.Settled &&
            cell != PortCell && SelectQueuedForest(cell)) return;

        switch (Shore.step)
        {
            case ShoreStep.Crew when cell == grove: WorkerPanel("Лесозаготовка"); break;
            case ShoreStep.Angler when cell == PortCell:
            case ShoreStep.House when cell == PortCell: WorkerPanel("Рыбацкий порт"); break;
            case ShoreStep.Settled: SelectHomesteadCell(cell); break;
            case ShoreStep.Wake when cell == grove:
            case ShoreStep.Forest when cell == grove: AdvanceShore(ShoreStep.Solo); break;
            case ShoreStep.Village when cell == village: AdvanceShore(ShoreStep.Talk); break;
        }
    }

    void TickShore(float delta)
    {
        if (Shore.singleTribeLayout) return;
        AdvanceLaunchClock(Time.unscaledDeltaTime, Application.isFocused);
        if (launchOrder != null && launchOrder.isActiveAndEnabled) UpdateLaunchCountdown();
        if (guideOpen || catalogOpen || Shore.step == ShoreStep.Wake) return;
        if ((modal && (Shore.keeperBriefed || Shore.step != ShoreStep.Talk)) ||
            Shore.speed == 0 || progress.day > CampaignDays) return;
        float dayLength = Shore.keeperBriefed ? CampaignDaySeconds : DaySeconds;
        float elapsed = delta * (Shore.keeperBriefed ? Shore.speed : 1);
        AdvanceIslandTime(elapsed, dayLength);
        if (progress.day > CampaignDays) return;
        UpdateShoreLabels(delta);
    }

    void AdvanceIslandTime(float elapsed, float dayLength)
    {
        while (elapsed > 0 && progress.day <= CampaignDays)
        {
            bool night = Shore.keeperBriefed && Shore.daySeconds >= Sunset;
            float boundary = Shore.keeperBriefed && !night ? Sunset : dayLength;
            float slice = Mathf.Min(elapsed, boundary - Shore.daySeconds);
            Shore.daySeconds = Mathf.Min(boundary, Shore.daySeconds + slice);
            elapsed -= slice;
            if (!night || Shore.nightShift || Shore.step < ShoreStep.Crew)
            {
                if (night && Residents > 0)
                    Shore.lostSleep += slice * AssignedWorkers(Shore) / Residents;
                if (TickShipments(slice)) AudioManager.ResourceGain();
                AdvanceWork(Shore.singleTribeLayout && LowWorkerHappiness && Shore.step >= ShoreStep.Crew ? slice * Balance.LowHappinessWorkMultiplier : slice);
            }
            if (Shore.keeperBriefed && !night && Shore.daySeconds == Sunset) ShowShore();
            if (Shore.singleTribeLayout && Shore.waitingRecruits > 0 && AdmitWaitingRecruits())
                Save();
            if (Shore.daySeconds >= dayLength)
            {
                if (Shore.singleTribeLayout && Shore.step >= ShoreStep.Crew) ResolveDawn();
                else if (Shore.step == ShoreStep.Settled) FeedSettlement();
                Shore.daySeconds = 0;
                progress.day++;
                GrowPlantedForest();
                if (Shore.singleTribeLayout && Shore.step >= ShoreStep.Crew && progress.day <= CampaignDays)
                    RefreshDailyOrder();
                Save(); ShowShore();
            }
        }
    }

    void UpdateShoreLabels(float delta)
    {
        if (viewingExpedition) return;
        nextShoreSave += delta;
        if (nextShoreSave >= 8) { nextShoreSave = 0; Save(); }
        nextShoreLabel += delta;
        if (nextShoreLabel < .25f) return;
        nextShoreLabel = 0;
        RefreshStocks();
        if (Shore.keeperBriefed && campaignClockLabel != null)
            campaignClockLabel.text = CampaignClockText();
        string message = shoreMessage;
        if (!Shore.singleTribeLayout && (Shore.step == ShoreStep.Crew || Shore.step == ShoreStep.Solo)) message = WorkLabel();
        if (!Shore.singleTribeLayout && (Shore.step == ShoreStep.Talk || Shore.step == ShoreStep.Village))
            message = shoreMessage.Substring(0, shoreMessage.LastIndexOf('\n') + 1) + WorkLabel();
        if (!Shore.singleTribeLayout && Shore.step == ShoreStep.Settled && plannedBuilding == Building.None) message = HomesteadText();
        panel.SetBody(ShoreText(message));
    }

    void AdvanceLaunchClock(float elapsed, bool focused)
    {
        if (focused && Shore.speed != 0 && progress.day <= CampaignDays)
            Shore.activeCampaignSeconds = Mathf.Min(MinimumLaunchTime, Shore.activeCampaignSeconds + Mathf.Min(elapsed, 1f));
    }

    static int CompleteProductionCycles(ref float workSeconds, float addedWork, float cycleSeconds)
    {
        float total = workSeconds + addedWork;
        int cycles = Mathf.FloorToInt(total / cycleSeconds);
        workSeconds = total - cycles * cycleSeconds;
        return cycles;
    }

    string FutureBay()
    {
        if (progress.trace == 0) return "Ты узнаёшь знакомую бухту и помнишь язык племени.";
        string bay = "Ты узнаёшь берег по постройкам, с которых началось поселение.";
        if (Shore.hasMill) bay += " Вдоль воды тянутся лесопилки. Привод к пилам здесь освоили на поколения раньше.";
        if (Shore.quarrySites.Count > 0) bay += " На каменных причалах стоят подъёмные краны. Их строители переняли механизм у островных каменщиков.";
        return bay;
    }

    const string TraceDescription = "След показывает, насколько изменился ход истории. При {limit} экспедиция заканчивается.";

    void ChargeBuildingTrace(Building building)
    {
        int amount = Mathf.Min(BuildingTrace(building), TraceLimit - progress.trace);
        if (amount <= 0) return;
        progress.trace += amount;
        Shore.traceCharges ??= new List<TraceCharge>();
        int index = Shore.traceCharges.FindIndex(item => item.building == (int)building);
        var charge = index < 0 ? new TraceCharge { building = (int)building } : Shore.traceCharges[index];
        charge.amount += amount;
        if (index < 0) Shore.traceCharges.Add(charge);
        else Shore.traceCharges[index] = charge;
    }

    static readonly (Building kind, string name)[] traceBuildings =
    {
        (Building.House, "Дом"), (Building.LoggingCamp, "Лесопилка"), (Building.Mill, "Пильня"),
        (Building.Quarry, "Каменоломня"), (Building.FisheryWorks, "Промысел"), (Building.Flax, "Льняной двор"),
        (Building.CraftWorkshop, "Мастерская"), (Building.Warehouse, "Склад")
    };

    void ShowFutureBay()
    {
        modal = true;
        worldClick.Cancel();
        panel.Show("След", StoryDialogueData.Fill(TraceDescription, ("limit", TraceLimit)), true);
        panel.StatusBar("Вмешательство", progress.trace, TraceLimit, new Color(.72f,.42f,.83f));
        foreach (var (kind, name) in traceBuildings)
        {
            int used = Shore.traceCharges?.Find(item => item.building == (int)kind).amount ?? 0;
            panel.StatusRow(name, $"+{BuildingTrace(kind)} за постройку · внесено {used}", "Building." + kind);
        }
        int other = progress.trace - (Shore.traceCharges?.Sum(item => item.amount) ?? 0);
        if (other > 0) panel.StatusRow("Прочий и ранее накопленный", other.ToString());
        panel.Action("На остров", ShowShore);
    }

    int QuarryApproach(int cliff) => world.IsMountain(cliff)
        ? world.Neighbors(cliff).Where(distance.ContainsKey).OrderBy(c => distance[c])
            .ThenBy(c => c).DefaultIfEmpty(-1).First()
        : -1;

    void RestoreQuarries()
    {
        Shore.quarrySites ??= new List<int>();
        if (!Shore.quarryBuilt) return;

        int cliff = distance.Keys.OrderBy(c => distance[c]).ThenBy(c => c)
            .SelectMany(world.Neighbors).Where(world.IsMountain).DefaultIfEmpty(-1).First();
        if (cliff >= 0) Shore.quarrySites.Add(cliff);
        else Shore.quarryWorkers = 0;
        Shore.quarryBuilt = false;
        saveAfterRestore = true;
    }

    bool IsQuarryField(int cell) =>
        distance.ContainsKey(cell) && (Shore.fields.Contains(cell) || TerrainAt(cell) is HexTileType.Grass or HexTileType.Sand or HexTileType.Stone) &&
        world.GetComponent<HexNatureLayer>()?.HasForest(cell) != true;

    int QuarryCliffAt(int cell) => world.Neighbors(cell)
        .Where(cliff => world.IsMountain(cliff) && IsExplored(cliff) && StoneRemaining(cliff) > 0)
        .OrderBy(cliff => Shore.quarrySites.Contains(cliff))
        .ThenBy(cliff => cliff)
        .DefaultIfEmpty(-1).First();

    int FishRemainingToday => Mathf.Max(0, Balance.IslandFishPerDay - Shore.fishCaughtToday);
    int StoneRemaining(int cliff) => Mathf.Max(0, Balance.StonePerDeposit - AlreadyExtracted(Shore.stoneDeposits, cliff));

    float QuarryCycle => CampaignHourSeconds;

    float QuarryWorkPerStone => Balance.QuarryWorkPerStone;
    int QuarryCost => Balance.QuarryLogs;

    bool HasQuarryField(int cell) => Shore.quarryFields?.Any(site => site.cell == cell) == true;

    void PositionQuarry(Transform model, int cliff, int approach)
    {
        if (cliff >= 0)
        {
            Vector3 front = Vector3.ProjectOnPlane(world.CellPosition(approach) - world.CellPosition(cliff), Vector3.up);
            if (front.sqrMagnitude > 0f) model.rotation = Quaternion.LookRotation(front);
        }
        if (TryGetModelBounds(model, out var bounds))
            model.position += Vector3.up * (world.CellPosition(approach).y - bounds.min.y);
    }

    void DrawQuarry(int cliff, int field = -1)
    {
        bool hasField = field >= 0;
        int approach = hasField ? field : QuarryApproach(cliff);
        var art = CreateCampaignVisual(quarryModel, "Каменоломня", hasField ? field : cliff);
        if (art != null)
        {
            PositionQuarry(art, cliff, hasField ? field : cliff);
            return;
        }
        Vector3 front = Vector3.ProjectOnPlane(world.CellPosition(approach) -
            world.CellPosition(cliff), Vector3.up).normalized;

        for (int plank = 0; plank < 3; plank++)
        {
            var deck = Piece("Настил каменоломни", hasField ? field : cliff, PrimitiveType.Cube,
                new Color(.47f,.32f,.19f), .78f, .08f);
            deck.localScale = new Vector3(.78f,.08f,.15f) * world.HexSize;
            deck.rotation = Quaternion.LookRotation(front);
            deck.position += front * (((hasField ? -.62f : .63f) + plank * .145f) * world.HexSize);
        }
    }

    bool OpenProductionSite(int cell)
    {
        if (IsFacility(cell, Building.CraftWorkshop))
        {
            ShowCraftWorkshop(cell);
            return true;
        }
        if (IsFacility(cell, Building.Flax))
        {
            SelectShoreWorkplace(cell, WorkerRole.Flax, "Льняной двор");
            return true;
        }
        if (IsFacility(cell, Building.LoggingCamp))
        {
            OpenLoggingCamp(cell);
            return true;
        }
        if (IsFacility(cell, Building.Mill))
        {
            SelectShoreWorkplace(cell, WorkerRole.Sawing, "Пильня");
            return true;
        }
        if (cell == Shore.saplingSite - 1)
        {
            modal = true;
            panel.Show("Молодой лес", $"Лес будет готов к рубке на рассвете дня {Shore.matureDay}.", true);
            panel.Action("На остров", ShowShore);
            return true;
        }
        if (!Shore.fields.Contains(cell) || Shore.saplingSite != 0 || !CanPlaceBuilding(Building.House, cell))
            return false;
        modal = true;
        panel.Show("Вырубка", "Здесь можно разместить постройку, посеять лён через меню строительства или вырастить новый лес.", true);
        HourAction($"Посадить лес · вырастет через {Balance.ForestRegrowthDays} дня", Balance.PlantForestHours, () =>
        {
            if (Shore.saplingSite != 0 || !CanPlaceBuilding(Building.House, cell)) return;
            Shore.saplingSite = cell + 1;
            Shore.matureDay = progress.day + Balance.ForestRegrowthDays;
            Save();
            ShowShore();
        });
        panel.Action("На остров", ShowShore);
        return true;
    }

    void GrowPlantedForest()
    {
        if (Shore.saplingSite == 0 || progress.day < Shore.matureDay) return;
        int cell = Shore.saplingSite - 1;
        Shore.fields.Remove(cell);
        Shore.saplingSite = Shore.matureDay = 0;
        world.GetComponent<HexNatureLayer>()?.RestoreForestCell(cell);
        SiteNotice(cell, "Лес снова готов к рубке", "Logs");
    }

    void TickQuarry(float elapsed)
    {
        if (Shore.quarrySites.Count == 0 || Shore.quarryWorkers == 0 || CargoWaiting(Cargo.Stone)) return;
        int space = StockLimit - Shore.blocks - Shore.morningCargo[(int)Cargo.Stone];
        int remaining = Shore.quarrySites.Sum(StoneRemaining);
        if (space <= 0 || remaining == 0) return;
        float work = elapsed / QuarryCycle * Shore.quarryWorkers * QuarryWorkPerStone;
        int stone = Mathf.Min(space, remaining, CompleteProductionCycles(ref Shore.quarrySeconds, work, QuarryWorkPerStone));
        foreach (int cliff in Shore.quarrySites)
        {
            int amount = Mathf.Min(stone, StoneRemaining(cliff));
            if (amount <= 0) continue;
            RecordExtraction(ref Shore.stoneDeposits, cliff, amount);
            SendCargo(Cargo.Stone, cliff, amount);
            stone -= amount;
            if (stone == 0) break;
        }
    }

    void CheckProductionHints()
    {
        if (!Shore.singleTribeLayout) return;
        if (!Shore.sawHint && Shore.hasMill && Shore.sawyers == 0 && progress.boards == 0 &&
            progress.wood >= MillLogReserve + MillInput && !Shore.shipments.Any(s => s.cargo == Cargo.Boards))
        {
            Shore.sawHint = true;
            SiteNotice(Shore.millCell, Dialogues.Get("shore.mill").text, "Mill");
        }
        if (!Shore.canvasHint && Shore.yardStage <= 2 && Shore.rope >= Campaign.YardRiggingRope && Shore.canvas < Campaign.YardSailcloth &&
            HasCraftWorkshop && Shore.flax >= Balance.CraftFlaxPerItem * Balance.CanvasBatch)
        {
            Shore.canvasHint = true;
            SiteNotice(CraftWorkshopCell, "Изготовьте парусину в мастерской", "Building.CraftWorkshop");
        }
    }

    float ResinCycle => Balance.ResinCycleSeconds;
    int ResinPerSite => Balance.ResinPerSite;
    readonly Dictionary<int,GameObject> resinMarkers = new Dictionary<int,GameObject>();

    int ResinRemaining(int cell)
    {
        if (!Shore.villageDistrict) return int.MaxValue;
        int index = resinSites.IndexOf(cell);
        return index >= 0 && index < (Shore.resinHarvested?.Length ?? 0) ? Mathf.Max(0, ResinPerSite - Shore.resinHarvested[index]) : ResinPerSite;
    }

    int HarvestResin(int site,int requested)
    {
        if (!Shore.villageDistrict) return requested;
        int remaining = ResinRemaining(site);
        int amount = Mathf.Min(requested,remaining);
        if (amount == 0) return 0;
        if (Shore.resinHarvested == null || Shore.resinHarvested.Length == 0) Shore.resinHarvested = new int[resinSites.Count];
        Shore.resinHarvested[resinSites.IndexOf(site)] = ResinPerSite - remaining + amount;
        if (amount == remaining && resinMarkers.TryGetValue(site,out var marker))
            marker.SetActive(false);
        return amount;
    }

    void TickResin(float elapsed)
    {
        if ((!Shore.singleTribeLayout && !Shore.resinAgreement) || CargoWaiting(Cargo.Resin)) return;
        int workers = Shore.singleTribeLayout ? Shore.resinWorkers : 1;
        if (workers == 0 || Shore.villageDistrict && !resinSites.Any(site => IsExplored(site) && ResinRemaining(site) > 0)) return;
        int space = Shore.villageDistrict ? StockLimit - Shore.resin - Shore.morningCargo[(int)Cargo.Resin] : int.MaxValue;
        if (space <= 0) return;
        int batches = Mathf.Min(space,CompleteProductionCycles(ref Shore.resinSeconds,elapsed * EffectiveCrew(workers),ResinCycle));
        if (!Shore.villageDistrict)
        {
            SendCargo(Cargo.Resin,Shore.singleTribeLayout ? resinGrove : NeighborSite(NeighborPeople.Oak),batches);
            return;
        }
        foreach (int site in resinSites.Where(IsExplored))
        {
            if (batches == 0) break;
            int taken = HarvestResin(site,batches);
            batches -= taken;
            SendCargo(Cargo.Resin,site,taken);
        }
    }

    int ShipyardCell => Shore.singleTribeLayout ? tribalShipyard : PortCell;
    Transform shipyardModel;
    bool shipyardRepaired;

    int CampaignShipBerth()
    {
        int firstWater = world.Neighbors(ShipyardCell).First(cell => !world.IsLand(cell));
        Vector3 pier = world.CellPosition(ShipyardCell);
        Vector3 outward = world.CellPosition(firstWater) - pier;
        outward.y = 0f;
        return world.Neighbors(firstWater)
            .Where(cell => !world.IsLand(cell))
            .OrderByDescending(cell => Vector3.Dot(world.CellPosition(cell) - pier, outward))
            .DefaultIfEmpty(firstWater).First();
    }

    void DrawDamagedCampaignPier()
    {
        const string label = "Повреждённая верфь";
        shipyardModel = damagedYardScene;
        if (shipyardModel == null && !TakeLandmark(label + " (модель)", ShipyardCell, out shipyardModel))
            TakeLandmark(label, ShipyardCell, out shipyardModel);
        if (shipyardModel == null) return;

        if (hiddenLandmarks.TryGetValue(ShipyardCell, out var objects))
            objects.Remove(shipyardModel.gameObject);
        shipyardModel.gameObject.SetActive(true);

        int water = world.Neighbors(ShipyardCell).First(cell => !world.IsLand(cell));
        Vector3 waterCenter = world.CellPosition(water);
        Vector3 outward = waterCenter - world.CellPosition(ShipyardCell);
        outward.y = 0f;
        shipyardModel.SetPositionAndRotation(waterCenter, Quaternion.identity);
        if (TryGetModelBounds(shipyardModel, out var bounds))
        {
            float span = Mathf.Max(bounds.size.x, bounds.size.z);
            if (span > .001f) shipyardModel.localScale *= damagedYardFootprint * world.HexSize / span;
        }

        shipyardModel.rotation = Quaternion.LookRotation(outward);
    }

    void DrawShipyard()
    {
        if (Shore.singleTribeLayout)
        {
            bool repaired = progress.dockRepaired;
            if (shipyardModel != null && shipyardRepaired != repaired)
            {
                shipyardModel.gameObject.SetActive(false);
                shipyardModel = null;
            }
            if (shipyardModel == null)
            {
                shipyardRepaired = repaired;
                if (!repaired) DrawDamagedCampaignPier();
                else
                {
                    const string label = "Причал";
                    var port = CreateCampaignVisual(portModel, label, ShipyardCell);
                    shipyardModel = port ?? Piece(label, ShipyardCell, PrimitiveType.Cube,
                        new Color(.49f,.34f,.22f), .78f,.15f);
                    PositionPort(shipyardModel, ShipyardCell, port == null);
                }
            }
            if (Shore.yardStage == ShipStageCount && !Shore.expeditionStarted)
                voyage.MoorCampaignShip(CampaignShipBerth());
            return;
        }
        if (shipyardModel != null)
        {
            shipyardModel.gameObject.SetActive(false);
            if (!shipyardModel.IsChildOf(fixedLandmarks)) Destroy(shipyardModel.gameObject);
        }
        int sea = world.Neighbors(ShipyardCell).First(n => !world.IsLand(n));
        Vector3 berth = world.CellPosition(sea);
        bool damaged = Shore.singleTribeLayout && Shore.step < ShoreStep.Crew;
        bool launched = Shore.yardStage == ShipStageCount;
        GameObject prefab = damaged ? damagedYardModel : Shore.yardStage switch
        {
            0 => emptyYardModel,
            1 => slipwayModel,
            2 => hullYardModel,
            3 => riggedYardModel,
            4 => sealedYardModel,
            _ => launchedYardModel
        };
        shipyardModel = null;
        if (damaged && prefab != null && TakeLandmark("Повреждённая верфь (модель)", ShipyardCell, out var damagedModel))
        {
            shipyardModel = damagedModel;
            Vector3 outward = berth - world.CellPosition(ShipyardCell);
            outward.y = 0f;
            shipyardModel.position = new Vector3(berth.x, world.WaterSurfaceHeight, berth.z);
            shipyardModel.rotation = Quaternion.LookRotation(outward);
            return;
        }
        if (!damaged) shipyardModel = CreateCampaignVisual(prefab, "Верфь", ShipyardCell);
        Vector3 yardPosition = Shore.singleTribeLayout ? world.CellPosition(ShipyardCell) : berth;
        if (shipyardModel != null)
            shipyardModel.position = yardPosition;
        else
            DrawPlaceholder();

        if (launched && !Shore.expeditionStarted)
        {
            voyage.PlaceCampaignShip(berth);
        }

        void DrawPlaceholder()
        {
            if (!damaged || !TakeLandmark("Повреждённая верфь", ShipyardCell, out shipyardModel))
            {
                shipyardModel = new GameObject("Верфь").transform;
                shipyardModel.SetParent(transform, false);
            }
            for (int i = -1; i <= 1; i++)
            {
                if (damaged && i == 0) continue;
                var offset = new Vector3(damaged && i > 0 ? .32f : 0,.09f,i * .48f);
                Part(damaged ? "Повреждённый настил" : "Стапель", offset,
                    new Vector3(.95f,.12f,.15f), new Color(.43f,.31f,.19f));
            }
            if (launched) return;
            if (Shore.yardStage >= 2)
                Part("Корпус",new Vector3(0,.24f,0),new Vector3(.64f,.26f,1.4f),new Color(.52f,.33f,.17f));
            if (Shore.yardStage >= 3)
            {
                Part("Мачта",new Vector3(0,.85f,0),new Vector3(.07f,1.25f,.07f),new Color(.42f,.25f,.13f));
                Part("Парус",new Vector3(.19f,1.04f,0),new Vector3(.38f,.65f,.04f),new Color(.92f,.84f,.64f));
            }
        }

        void Part(string name, Vector3 offset, Vector3 scale, Color color)
        {
            var part = Piece(name, ShipyardCell, PrimitiveType.Cube,color,1,1);
            part.SetParent(shipyardModel,true);
            part.localScale = scale * world.HexSize;
            part.position = yardPosition + offset * world.HexSize;
        }
    }

    private const int LaunchStage = 4;
    private const int ShipStageCount = LaunchStage + 1;

    (string title, string notice, (Cargo cargo, int amount)[] costs) OrderAt(int stage) => stage switch
    {
        0 when Shore.singleTribeLayout => ("Установить опоры · камень ×{0}", "Опоры каркаса готовы", new[] { (Cargo.Stone, Campaign.YardSupportStone) }),
        0 => ("Построить стапель · {0} бревна", "Стапель готов", new[] { (Cargo.Logs, Campaign.YardLegacySlipwayLogs) }),
        1 => ("Собрать корпус · {0} доски", "Корпус готов", new[] { (Cargo.Boards, Campaign.YardHullBoards) }),
        2 => ("Поставить мачту и парус · {0} канатов и {1} парусины", "Парус поднят", new[] { (Cargo.Rope, Campaign.YardRiggingRope), (Cargo.Canvas, Campaign.YardSailcloth) }),
        3 => ("Просмолить корпус · {0} смолы", "Корпус просмолён", new[] { (Cargo.Resin, Campaign.YardSealResin) }),
        LaunchStage when Shore.singleTribeLayout => ("Погрузить {0} рыбы", "Провиант на борту", new[] { (Cargo.Fish, Campaign.YardProvisionsFish) }),
        LaunchStage => ("Загрузить {0} рыбы и спустить судно", "Корабль на воде", new[] { (Cargo.Fish, Campaign.YardProvisionsFish) }),
        _ => throw new ArgumentOutOfRangeException(nameof(stage))
    };

    string ShipOrderTitle(int stage)
    {
        var order = OrderAt(stage);
        return string.Format(order.title, order.costs[0].amount,
            order.costs.Length > 1 ? order.costs[1].amount : 0);
    }

    int destinationLand = -1;
    bool viewingExpedition;

    void RefreshExpeditionTarget()
    {
        voyage.CampaignMapTargetCell = Shore.yardStage == ShipStageCount && !Shore.expeditionReached ? destinationLand : -1;
        voyage.SetCampaignDestination(world.IslandId(destinationLand), Dialogues.Get("expedition.destination").title);
    }

    List<int> FindExpeditionCourse()
    {
        int berth = world.Neighbors(tribalShipyard).First(n => !world.IsLand(n));
        int home = world.IslandId(tribalShipyard);
        if (home < 0) return null;
        Vector3 origin = world.CellPosition(berth);
        var reachable = new HashSet<int> { berth };
        var frontier = new Queue<int>();
        frontier.Enqueue(berth);
        while (frontier.Count > 0)
        {
            foreach (int next in world.Neighbors(frontier.Dequeue()))
                if (!world.IsLand(next) && reachable.Add(next)) frontier.Enqueue(next);
        }

        destinationLand = world.Islands.Where(island => island.Id != home).SelectMany(island => island.Coast)
            .Where(cell => world.Neighbors(cell).Any(reachable.Contains))
            .OrderBy(cell => (world.CellPosition(cell) - origin).sqrMagnitude).ThenBy(cell => cell)
            .DefaultIfEmpty(-1).First();
        if (destinationLand < 0) return null;
        int coastWater = world.Neighbors(destinationLand).Where(reachable.Contains)
            .OrderBy(cell => (world.CellPosition(cell) - origin).sqrMagnitude).First();
        return HexRouteSearch.FindFewestSteps(berth, coastWater, world.Neighbors, cell => !world.IsLand(cell));
    }

    string CoastDirection()
    {
        int berth = world.Neighbors(tribalShipyard).First(n => !world.IsLand(n));
        Vector3 delta = world.CellPosition(destinationLand) - world.CellPosition(berth);
        string[] directions = { "север", "северо-восток", "восток", "юго-восток",
            "юг", "юго-запад", "запад", "северо-запад" };
        int octant = Mathf.RoundToInt(Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg / 45f);
        return directions[(octant + directions.Length) % directions.Length];
    }

    bool CanBoardCampaignShip() => settlement.IsAshore && !settlement.IsTransitioning &&
        Shore.yardStage == ShipStageCount && progress.day <= CampaignDays && progress.trace < TraceLimit;

    void BoardCampaignShip()
    {
        if (!CanBoardCampaignShip()) return;
        if (Shore.expeditionStarted)
        {
            FinishCampaignBoarding();
            return;
        }
        if (destinationLand < 0 && FindExpeditionCourse() == null)
        {
            modal = true;
            worldClick.Cancel();
            panel.Show("Причал", "Из этой бухты нет водного пути к другому острову.", true);
            panel.Action("Назад", ShipyardMenu);
            return;
        }

        ShowKeeperDialogue("keeper.departure", 0, FinishCampaignBoarding);
    }

    void FinishCampaignBoarding()
    {
        if (!CanBoardCampaignShip()) return;
        Shore.expeditionStarted = true;
        ViewExpedition();
        Save();
    }

    void ViewExpedition()
    {
        if (!Shore.expeditionStarted) return;
        voyage.SetShipVisible(true);
        viewingExpedition = true;
        shoreMarker.gameObject.SetActive(false);
        if (settlement.IsAshore) settlement.BoardShip();
        else ShowExpeditionHud();
    }

    void ShowCampaignMap(bool open)
    {
        if (voyageCanvas != null)
        {
            voyageCanvas.enabled = open;
            voyageCanvas.gameObject.SetActive(open);
        }
        if (voyageRaycaster != null) voyageRaycaster.enabled = open;
        panel.gameObject.SetActive(!open);
        worldClick.Cancel();
    }

    void OpenCampaignMap()
    {
        if (voyage.IsMapOpen || !viewingExpedition && voyage.CampaignMapTargetCell < 0) return;
        voyage.SetMapOpen(true);
        AudioManager.MapOpen();
    }

    void OnCampaignLanding(int cell)
    {
        voyage.SetMapOpen(false);
        int id = world.IslandId(cell);
        if (id == world.IslandId(beach))
        {
            viewingExpedition = false;
            settlement.SelectTool(IslandSettlement.Tool.Select);
            if (distance.ContainsKey(cell)) progress.cell = cell;
            FrameExploredShore(cell);
            ShowShore();
        }
        else
        {
            if (destinationLand >= 0 && world.IslandId(destinationLand) == id)
            {
                Shore.expeditionReached = true;
                RefreshExpeditionTarget();
            }
            ShowExpeditionHud();
        }
        Save();
    }

    void ShowIslandFeedback(string message)
    {
        if (viewingExpedition && !modal) panel.SetBody(message);
    }

    void ShowExpeditionHud()
    {
        if (!viewingExpedition || progress.day > CampaignDays) return;
        modal = false;
        lastUiFrame = Time.frameCount;
        worldClick.Cancel();
        if (settlement.IsAshore)
        {
            int id = world.IslandId(settlement.PlayerCell);
            if (destinationLand >= 0 && world.IslandId(destinationLand) == id && Shore.expeditionReached)
            {
                ShowDemoEnding();
                return;
            }
            panel.Show(voyage.IslandName(id), settlement.Message, false);
            panel.Action("К кораблю", () => { settlement.BoardShip(); Save(); });
            if (world.IslandId(beach) != id) panel.Action("Строительство", ShowExpeditionBuildMenu);
        }
        else
        {
            panel.Show("В море", "Выберите воду, чтобы проложить путь, или берег для высадки.", false);
            panel.Action("Карта мира", OpenCampaignMap);
        }
        if (!Shore.expeditionReached && destinationLand >= 0)
            panel.Action("Вспомнить слова Хранителя", () =>
            {
                modal = true;
                var dialogue = Dialogues.Get("keeper.recall");
                panel.StoryDialogue(dialogue.title, StoryDialogueData.Fill(dialogue.text, ("direction", CoastDirection())));
                panel.Action(dialogue.Answer("return"), ShowExpeditionHud);
            });
    }

    void ShowDemoEnding()
    {
        modal = true;
        if (!Shore.expeditionFinaleSeen)
        {
            Shore.expeditionFinaleSeen = true;
            if (restoring) saveAfterRestore = true;
        }
        var scene = Dialogues.Get("expedition.demoEnd");
        panel.ExpeditionCutscene(scene.text, ReturnToMainMenu);
    }

    void ShowExpeditionBuildMenu()
    {
        if (!settlement.IsAshore) return;
        modal = true;
        panel.Show("Строительство", "Выберите постройку и откройте свободную клетку текущего острова.", true);
        for (int i = 0; i < settlement.buildPrefabs.Length; i++)
        {
            int index = i;
            if (settlement.buildPrefabs[index] == null) continue;
            string title = index < settlement.buildNames.Length ? settlement.buildNames[index] : settlement.buildPrefabs[index].name;
            panel.Action(title, () => { settlement.SelectBuilding(index); ShowExpeditionHud(); });
        }
        panel.Action("Убрать постройку", () => { settlement.SelectTool(IslandSettlement.Tool.Remove); ShowExpeditionHud(); });
        panel.Action("Вернуться к осмотру", () => { settlement.SelectTool(IslandSettlement.Tool.Select); ShowExpeditionHud(); });
    }

    void ShowDiscoveryJournal(Action back, int page = 0)
    {
        modal = true;
        worldClick.Cancel();
        var entries = voyage.DiscoveredIslands.ToList();
        if (entries.Count == 0) panel.Show("Открытые места", "Пока ни одного открытого острова.", true);
        else
        {
            page = Mathf.Clamp(page, 0, entries.Count - 1);
            var entry = entries[page];
            string state = entry.visited ? "Посещён" : "Открыт";
            panel.Show($"Открытые места · {page + 1}/{entries.Count}",
                $"{entry.name} · {state}" + (entry.visited ? "\n\n" + entry.observations : ""), true);
            if (page > 0) panel.Action("Предыдущий остров", () => ShowDiscoveryJournal(back, page - 1));
            if (page < entries.Count - 1) panel.Action("Следующий остров", () => ShowDiscoveryJournal(back, page + 1));
        }
        panel.Action("Назад", () => back());
    }

    static readonly string[] YardStages = { "Опоры", "Корпус", "Мачта и парус", "Смоление", "Провиант" };
    static readonly string[] YardActions = { "Установить опоры", "Собрать корпус", "Поднять парус", "Просмолить корпус", "Погрузить провиант" };

    void ShowYardLedger()
    {
        panel.Show("Материалы для судна", "На складе / требуется для этапа", true);
        for (int stage = 0; stage < ShipStageCount; stage++)
        {
            foreach (var (cargo, amount) in OrderAt(stage).costs)
            {
                bool delivered = stage < Shore.yardStage;
                int stock = StockBalance(cargo);
                panel.MaterialStatus(CargoNames[(int)cargo], delivered ? $"Сдано {amount}" : $"{stock} / {amount}",
                    cargo.ToString(), delivered || stock >= amount);
            }
        }
        panel.Action("К постройке судна", ShipyardMenu);
    }

    string CampaignNextTask()
    {
        if (Shore.expeditionStarted) return "Экспедиция в пути";
        if (Shore.yardStage == ShipStageCount) return Dialogues.Get("expedition.destination").text;
        int millStone = Shore.hasMill ? 0 : BuildingStoneCost(Building.Mill);
        int stoneGoal = Mathf.Max(millStone, Shore.yardStage == 0 ? Campaign.YardSupportStone : 0);
        if (Shore.blocks < stoneGoal)
        {
            if (!QuarryWorksites().Any(site => ActiveQuarryCliff(site) >= 0))
            {
                int missingLogs = QuarryCost - progress.wood;
                return missingLogs > 0
                    ? $"Заготовьте ещё {missingLogs} бр., чтобы построить каменоломню и добыть камень для пильни и судна."
                    : $"Откройте «Строительство» и выберите каменоломню ({QuarryCost} бр.). Поставьте её на свободном гексе рядом с открытой скалой.";
            }
            if (Shore.quarryWorkers == 0)
                return FreeWorkers > 0
                    ? "Щёлкните по каменоломне и назначьте одного рабочего. Камень поступит к следующему рассвету."
                    : "Откройте «Свободно», снимите одного рабочего с другой работы и назначьте его в каменоломню.";
            if (Shore.blocks < millStone)
                return $"Каменоломня работает. Для пильни нужен камень: {Shore.blocks}/{millStone}. Проверьте поставку перед рассветом.";
        }
        if (!Shore.hasMill) return "Откройте «Строительство» и поставьте пильню. Она перерабатывает брёвна в доски.";
        if (Shore.sawyers == 0 && Shore.yardStage < 2)
            return "Щёлкните по пильне и назначьте пильщика. Первые доски пригодятся для корпуса и других построек.";
        if (!HasLoggingCamp && progress.boards >= Balance.LoggingCampBoards)
            return "Поставьте лесопилку рядом с лесом, чтобы пополнять запас брёвен для пильни.";
        if (Shore.yardStage == 1 && progress.boards < Campaign.YardHullBoards)
            return "Заготовьте брёвна или назначьте лесорубов. Пильщики в пильне сделают доски для корпуса.";
        if (Shore.yardStage == 2 && Shore.flaxSite == 0)
            return "Постройте льняной двор и назначьте рабочего, чтобы получать лён к рассвету.";
        if (Shore.yardStage == 2 && !HasCraftWorkshop && (Shore.rope < Campaign.YardRiggingRope || Shore.canvas < Campaign.YardSailcloth))
            return "Постройте мастерскую, чтобы изготовить канаты и парусину.";
        if (Shore.yardStage == 2 && (Shore.rope < Campaign.YardRiggingRope || Shore.canvas < Campaign.YardSailcloth))
            return "Откройте мастерскую и сделайте канаты и парусину из льна.";
        if (Shore.yardStage == 3 && Shore.resin < Campaign.YardSealResin)
            return "Найдите жёлтые деревья и соберите смолу для корпуса.";
        if (Shore.yardStage == LaunchStage && progress.food < Campaign.YardProvisionsFish)
            return "Накопите рыбу для отплытия. Рабочие приносят улов к рассвету.";
        return "Откройте «Постройка судна», чтобы передать материалы на причале.";
    }

    void FocusCampaignShip()
    {
        ShowShore();
        cameraRig?.FocusAt(voyage.ShipPosition);
    }

    void ShowCampaignShipyard()
    {
        if (TeachingShore) return;
        cameraRig?.FocusIfOutsideFrame(world.CellPosition(tribalShipyard));
        ShipyardMenu();
    }

    void ShipyardMenu()
    {
        modal = true;
        worldClick.Cancel();
        int stage = Shore.yardStage;
        launchOrder = null;
        launchCaption = null;
        if (Shore.singleTribeLayout)
        {
            string heading = stage < ShipStageCount ? $"{stage+1}/{ShipStageCount} · {YardStages[stage]}"
                : Shore.expeditionStarted ? "Экспедиция на Рудный остров" : "Судно готово к отплытию";
            panel.Show("Постройка судна", heading, true);
            panel.IslandHud(OpenStocks, mainScreen: true);
            RefreshStocks();
            panel.ConstructionButton(OpenCatalog);
            panel.CrewHud(FreeWorkers,Residents,() => WorkerPanel());
            ShowCampaignMeters();
            ShowShoreClock();
            var badges = new StoryOpeningPanel.YardBadge[YardStages.Length];
            for (int i = 0; i < badges.Length; i++)
                badges[i] = i < stage ? StoryOpeningPanel.YardBadge.Complete :
                    i == stage ? StoryOpeningPanel.YardBadge.Current : StoryOpeningPanel.YardBadge.Pending;
            bool[] milestonesReached = {stage >= 2,stage >= 3,stage >= 5};
            panel.DockShipyard(stage,badges,milestonesReached,ShowYardLedger,ShowShore);
            if (stage < ShipStageCount)
            {
                foreach (var (cargo,needed) in OrderAt(stage).costs)
                {
                    int stock = StockBalance(cargo);
                    panel.MaterialStatus(CargoNames[(int)cargo],$"{stock}/{needed}",cargo.ToString(),stock >= needed);
                }
            }
            if (stage == LaunchStage)
            {
                panel.SetBody(heading + "\n" + Dialogues.Get("yard.provisions").text);
                int food = Mathf.Max(0,progress.food-OrderAt(stage).costs[0].amount);
                panel.StatusRow("Рыба на берегу",$"{food} · на ужин {MealsNeeded}","Fish");
            }
            if (stage == ShipStageCount && !Shore.expeditionStarted)
                panel.Action("Подготовиться к отплытию", BoardCampaignShip);
            if (Shore.expeditionStarted)
                panel.Action("Выйти в море", BoardCampaignShip);
        }
        else panel.Show("Верфь при рыбацком порте", stage == ShipStageCount
            ? Dialogues.Get("yard.ready").text
            : $"На складе: брёвна {progress.wood}, доски {progress.boards}, канаты {Shore.rope}, парусина {Shore.canvas}, смола {Shore.resin}, рыба {progress.food}.\nО сборе смолы договоритесь с Дубравичами.", true);
        if (stage < ShipStageCount)
        {
            UnityEngine.UI.Button button = null;
            button = panel.Action((Shore.singleTribeLayout ? YardActions[stage] : ShipOrderTitle(stage)) + (Shore.singleTribeLayout ? $" · {Campaign.YardStageHours} ч" + (stage == LaunchStage - 1 ? " · " + TracePreview(Campaign.SealHullTrace) : "") : ""), () =>
            {
                if (!button.isActiveAndEnabled || !button.IsInteractable() || Shore.yardStage != stage ||
                    !CanFillShipOrder(stage)) return;
                if (!Shore.singleTribeLayout) { CompleteShipOrder(stage); return; }

                SpendHours(Campaign.YardStageHours, () => CompleteShipOrder(stage));
                if (!AwaitingDawn && progress.day <= CampaignDays && progress.trace < TraceLimit &&
                    Shore.yardStage < ShipStageCount)
                    ShipyardMenu();
            });
            if (Shore.singleTribeLayout) panel.StyleYardOrder(button);
            button.interactable = CanFillShipOrder(stage) && (!Shore.singleTribeLayout || HoursLeft >= Campaign.YardStageHours);
            if (stage == LaunchStage && !Shore.singleTribeLayout)
            {
                launchOrder = button;
                launchCaption = button.GetComponentInChildren<UnityEngine.UI.Text>();
                lastCountdown = -1;
                UpdateLaunchCountdown();
            }
        }
        if (!Shore.singleTribeLayout) panel.Action("На остров", ShowShore);
    }

    bool CanFillShipOrder(int stage)
    {
        if (stage < 0 || stage >= ShipStageCount || Shore.step != ShoreStep.Settled ||
            (stage == LaunchStage && !Shore.singleTribeLayout && Shore.activeCampaignSeconds < MinimumLaunchTime))
            return false;

        foreach (var (cargo, amount) in OrderAt(stage).costs)
            if (StockBalance(cargo) < amount)
                return false;
        return true;
    }

    void CompleteShipOrder(int stage)
    {
        if (Shore.yardStage != stage || !CanFillShipOrder(stage))
            return;

        var order = OrderAt(stage);
        foreach (var (cargo, amount) in order.costs)
            TrySpendStock(cargo, amount, ShipyardCell);

        if (Shore.singleTribeLayout && stage == LaunchStage - 1) progress.trace = Mathf.Min(TraceLimit, progress.trace + Campaign.SealHullTrace);
        Shore.yardStage++;
        if (Shore.singleTribeLayout && Shore.yardStage == ShipStageCount) RefreshExpeditionTarget();
        DrawShipyard();
        SiteNotice(ShipyardCell, order.notice, "Ship");
        AudioManager.YardOrder();
        Save();
        if (Shore.singleTribeLayout && Shore.yardStage == ShipStageCount)
        {
            ShowShore();
            cameraRig?.FocusIfOutsideFrame(voyage.ShipPosition);
        }
        else if (!Shore.singleTribeLayout) ShipyardMenu();
    }

    void UpdateLaunchCountdown()
    {

        launchOrder.interactable = CanFillShipOrder(LaunchStage);
        int remaining = Mathf.CeilToInt(MinimumLaunchTime - Shore.activeCampaignSeconds);
        if (remaining == lastCountdown)
            return;

        lastCountdown = remaining;
        launchCaption.text = remaining > 0
            ? $"До спуска {remaining / 60}:{remaining % 60:00} · нужно {Campaign.YardProvisionsFish} рыбы"
            : ShipOrderTitle(LaunchStage);
    }

    void AdvanceWork(float elapsed)
    {
        float shiftSeconds = elapsed;
        if (Shore.singleTribeLayout && LowWorkerHappiness)
            elapsed *= Balance.LowHappinessWorkMultiplier;
        int fishers = Shore.anglers;
        if (fishers > 0 && !CargoWaiting(Cargo.Fish) && (!Shore.singleTribeLayout || FishRemainingToday > 0))
        {
            float crew = TeachingShore ? fishers : EffectiveCrew(fishers);
            int catches = CompleteProductionCycles(ref Shore.fishSeconds, elapsed * crew * FishingWorkRate,
                Shore.singleTribeLayout ? CampaignHourSeconds : CatchSeconds);
            int amount = FishingWorkYield * catches;
            if (Shore.singleTribeLayout)
            {
                int space = StockLimit - progress.food - Shore.morningCargo[(int)Cargo.Fish];
                amount = Mathf.Clamp(amount, 0, Mathf.Max(0, Mathf.Min(FishRemainingToday, space)));
                Shore.fishCaughtToday += amount;
            }
            if (Shore.singleTribeLayout ? DeliverFish(amount) : SendCargo(Cargo.Fish, FishingWorkCell, amount))
                AudioManager.FishCaught();
        }
        if (Shore.singleTribeLayout)
        {
            if (Shore.step < ShoreStep.Crew) return;
            TickMillForest(shiftSeconds);
            TickMill(elapsed);
            if (Shore.step == ShoreStep.Settled)
            {
                TickResin(elapsed);
                CheckProductionHints();
            }
            return;
        }

        switch (Shore.step)
        {
            case ShoreStep.Solo:
            case ShoreStep.Village:
            case ShoreStep.Talk:
                Shore.work = Mathf.Min(Balance.SoloWorkLimit, Shore.work + elapsed);
                if (Shore.step == ShoreStep.Solo && Shore.work >= Campaign.SoloWorkForLanguage) { AdvanceShore(ShoreStep.Language); return; }
                break;
            case ShoreStep.Crew:
                int labor = 1 + Cutters;
                Shore.work = Mathf.Min(LoggingWork, Shore.work + labor * elapsed * LoggingWorkRate);
                if (Shore.work >= LoggingWork)
                {
                    if (SendCargo(Cargo.Logs, grove, LogsPerPlot)) AudioManager.WoodChop();
                    Shore.loggers = 0;
                    ClearFirstForest();
                    AdvanceShore(ShoreStep.Port);
                    return;
                }
                break;
            case ShoreStep.Port:
            case ShoreStep.Angler:
                TickWoodQueue(elapsed);
                break;
            case ShoreStep.House:
            case ShoreStep.Settled:
                TickWoodQueue(elapsed);
                if (Shore.step == ShoreStep.Settled)
                {
                    TickMill(elapsed);
                    TickFlax(elapsed);
                    TickResin(elapsed);
                    TickQuarry(elapsed);
                    CheckProductionHints();
                }
                break;
        }
    }
}
