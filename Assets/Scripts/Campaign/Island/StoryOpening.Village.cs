using System.Linq;
using UnityEngine;
using static StoryProgress;

public sealed partial class StoryOpening
{
    int village;
    Transform dock, helper;
    readonly GameObject[] legacyDockPlanks = new GameObject[7];
    Transform damagedDock, repairedDock;

    void LocateVillage(ShoreState state)
    {
        if (state?.singleTribeLayout == true)
        {
            village = startingVillage;
            return;
        }
        village = distance.Keys.Where(c => c != beach && c != keeper && c != platform && c != grove &&
                !clearing.Contains(c) && !bushes.Contains(c) && world.Neighbors(c).Any(n => !world.IsLand(n)))
            .OrderBy(c => Mathf.Abs(distance[c] - 5)).ThenBy(c => c).DefaultIfEmpty(beach).First();

        if (state != null && state.scatterVillage)
        {
            var candidates = distance.Keys.Where(c => c != beach && c != keeper && c != platform && c != grove
                && !bushes.Contains(c)).OrderBy(c => c).ToArray();
            village = candidates[new System.Random(world.Seed).Next(candidates.Length)];
        }
    }

    void CreateVillage()
    {
        LocateVillage(Shore);
        dock = villageAnchor;
        dock.gameObject.SetActive(true);
        dock.position = world.CellPosition(village);
        if (Shore == null) CreateLegacyDock();

        if (Shore != null)
        {
            world.GetComponent<HexNatureLayer>()?.ClearForBuilding(village);
            if (Shore.villageDistrict)
            {
                VillageHome(0,0,15f,.77f);
                DrawVillageDistrict();
            }
            else
            {
                VillageHome(-.34f, -.16f, 15f);
                VillageHome(.28f, -.28f, -20f);
                VillageHome(-.06f, .29f, 45f);
            }
        }
        if (Shore?.singleTribeLayout == true)
            DrawStartingLandmarks();

        var elder = CreateCampaignVisual(elderModel, "Старейшина", village) ??
            Piece("Старейшина", village, PrimitiveType.Capsule, new Color(.58f,.33f,.62f),.29f,.48f);
        elder.position += dock.right * (.48f * world.HexSize);
        helper = CreateCampaignVisual(helperModel, "Помощник племени", village) ??
            Piece("Помощник племени",village,PrimitiveType.Capsule,new Color(.22f,.58f,.46f),.28f,.46f);
        helper.position -= dock.right * (.48f * world.HexSize);
        RefreshVillage();
    }

    void DrawStartingLandmarks()
    {
        var nature = world.GetComponent<HexNatureLayer>();
        foreach (int cell in new[] { platform, tribalShipyard })
            nature?.ClearForBuilding(cell);

        _ = CreateCampaignVisual(timeMachineModel, "Машина времени", platform) ??
            Piece("Площадка машины времени", platform, PrimitiveType.Cylinder,
                new Color(.56f,.56f,.52f), .85f,.12f);
        int smokeCell = Shore.villageDistrict ? villageFire : village;
        if (CreateCampaignVisual(villageSmokeModel, "Дым над деревней", smokeCell) == null)
        {
            for (int i = 0; i < 4; i++)
            {
                var smoke = Piece("Дым над деревней", smokeCell, PrimitiveType.Sphere,
                    Color.Lerp(new Color(.37f,.38f,.39f), new Color(.77f,.78f,.79f), i / 3f),
                    .17f + .055f * i,.23f);
                smoke.position += new Vector3(.07f * i,.45f + .18f * i,0) * world.HexSize;
            }
        }

        foreach (int site in resinSites)
        {
            if (Shore.spreadResources) nature?.ClearForBuilding(site);
            var stump = resinStumpModel == resinModel ? null : resinStumpModel;
            _ = CreateCampaignVisual(stump, "Смоляной пень", site) ??
                Piece("Смоляной пень", site, PrimitiveType.Cylinder, new Color(.37f,.24f,.12f), .40f,.10f);
            var resin = CreateCampaignVisual(resinModel, "Смола", site);
            if (resin == null)
            {
                resin = Piece("Смола", site, PrimitiveType.Sphere, new Color(1f,.63f,.09f), .46f,.38f);
                resin.position += Vector3.up * (.24f * world.HexSize);
            }
            else if (TryGetModelBounds(resin, out var bounds))
            {
                float height = .72f * world.HexSize;
                if (bounds.size.y > height)
                {
                    resin.localScale *= height / bounds.size.y;
                    TryGetModelBounds(resin, out bounds);
                }
                resin.position += Vector3.up * (world.CellPosition(site).y - bounds.min.y);
            }
            resinMarkers[site] = resin.gameObject;
            resin.gameObject.SetActive(ResinRemaining(site) > 0);
        }
        if (Shore.yardStage == 0)
            DrawShipyard();
    }

    void CreateLegacyDock()
    {
        int water = world.Neighbors(village).First(n => !world.IsLand(n));
        Vector3 direction = world.CellPosition(water) - world.CellPosition(village);
        direction.y = 0;
        dock.rotation = Quaternion.LookRotation(direction);
        dock.localScale = Vector3.one * world.HexSize;
        damagedDock = CreateCampaignVisual(damagedDockModel, "Повреждённый причал", village);
        repairedDock = CreateCampaignVisual(repairedDockModel, "Отремонтированный причал", village);
        if (damagedDock != null) damagedDock.rotation = dock.rotation;
        if (repairedDock != null) repairedDock.rotation = dock.rotation;
        if (damagedDock != null && repairedDock != null) return;

        for (int i = 0; i < legacyDockPlanks.Length; i++)
        {
            var plank = Piece("Настил", village, PrimitiveType.Cube, new Color(.55f,.34f,.17f), 1f,.1f);
            plank.SetParent(dock, false);
            plank.localScale = new Vector3(.68f,.10f,.21f);
            plank.localPosition = new Vector3(0,.07f,.45f + .22f * i);
            legacyDockPlanks[i] = plank.gameObject;
        }
    }

    void VillageHome(float across, float inland, float facing, float scale = .37f)
    {
        bool elderHouse = Shore?.villageDistrict == true;
        string label = elderHouse ? "Дом старейшины" : "Дом племени";
        GameObject prefab = elderHouse ? elderHouseModel : villageHouseModel;
        if (elderHouse)
        {
            var elderHome = CreateCampaignVisual(prefab, label, village);
            if (elderHome == null && TakeLandmark(label, village, out elderHome)) elderHome.localScale *= scale;
            if (elderHome != null)
            {
                elderHome.rotation = dock.rotation * Quaternion.Euler(0, facing, 0);
                return;
            }
        }
        var house = CreateCampaignBuilding(prefab, 0, label, village);
        var hut = house != null ? house.transform : Piece("Дом племени", village, PrimitiveType.Cube,
            new Color(.73f,.47f,.25f), 1f,.75f);
        if (prefab == null)
        {
            if (house != null) TrackLandmark(house, village);
            hut.localScale *= scale;
        }
        hut.name = label;
        hut.position += (dock.right * across + dock.forward * inland) * world.HexSize;
        hut.rotation = dock.rotation * Quaternion.Euler(0, facing, 0);
    }

    void DrawVillageDistrict()
    {
        var nature = world.GetComponent<HexNatureLayer>();
        nature?.ClearForBuilding(villageFire);
        nature?.ClearForBuilding(villageMarket);
        var fire = CreateCampaignVisual(campfireModel, "Костёр", villageFire);
        if (fire == null)
        {
            Color stone = new Color(.44f,.40f,.35f);
            Vector3 center = world.CellPosition(villageFire);
            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI / 3;
                var rock = Piece("Камни очага", villageFire, PrimitiveType.Sphere,stone,.19f,.13f);
                rock.position = center + new Vector3(Mathf.Cos(angle) * .26f,.07f,Mathf.Sin(angle) * .26f) * world.HexSize;
            }
            fire = Piece("Огонь", villageFire, PrimitiveType.Sphere,new Color(1f,.45f,.08f),.23f,.34f);
        }
        if (campfireLight != null)
        {
            campfireLight.transform.position = fire.position;
            campfireLight.range = 2.2f * world.HexSize;
            campfireLight.gameObject.SetActive(fire.GetComponentInChildren<Light>(true) == null);
        }

        if (CreateCampaignVisual(marketModel, "Рынок", villageMarket) != null) return;
        Color wood = new Color(.52f,.31f,.16f);
        var counter = Piece("Прилавок", villageMarket, PrimitiveType.Cube,wood,.84f,.24f);
        counter.localScale = new Vector3(.88f,.24f,.49f) * world.HexSize;
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1 : 1;
            var post = Piece("Стойка рынка", villageMarket, PrimitiveType.Cube,wood,.07f,.72f);
            post.position += Vector3.right * (side * .43f * world.HexSize);
            var basket = Piece("Корзина припасов", villageMarket, PrimitiveType.Cylinder,
                i == 0 ? new Color(.37f,.55f,.53f) : new Color(.79f,.60f,.31f),.21f,.12f);
            basket.position += new Vector3(side * .23f,.24f,0) * world.HexSize;
        }
        var roof = Piece("Навес рынка", villageMarket, PrimitiveType.Cube,new Color(.60f,.28f,.16f),.95f,.08f);
        roof.localScale = new Vector3(.97f,.08f,.55f) * world.HexSize;
        roof.position += Vector3.up * (.72f * world.HexSize);
    }

    void OpenVillageFire()
    {
        modal = true;
        worldClick.Cancel();
        panel.Show("Костёр племени",HasStartingWarehouse
            ? "Здесь жители собираются перед ужином." : "Здесь жители собираются вечером. Старейшина ждёт в большом доме.", true);
        if (HasStartingWarehouse)
        {
            int catchWaiting = Shore.morningCargo[(int)Cargo.Fish];
            int supper = Mathf.Min(StockLimit,progress.food + catchWaiting);
            panel.StatusRow("Рыба к ужину",$"{supper} / {Residents} нужно","Fish");
            panel.StatusRow("Жильё",$"{Beds} мест","House");
            panel.StatusRow("До конца смены",$"{HoursLeft} ч");
            panel.Action("Довольство",ShowWelfare);
        }
        panel.Action("На остров",ShowShore);
    }

    void OpenVillageMarket()
    {
        modal = true;
        worldClick.Cancel();
        bool traded = Shore.lastVillageTradeDay == progress.day;
        panel.Show("Рынок племени", !HasStartingWarehouse ? "Обмен откроется после ремонта верфи и открытия склада."
            : traded ? "Следующий обмен будет доступен утром." : "Один обмен за смену. Полученные товары сразу на складе.", true);
        if (HasStartingWarehouse && !traded)
        {
            Offer($"{Balance.MarketLogsForFish} бревна → {Balance.MarketFishFromLogs} рыбы",Cargo.Logs,Balance.MarketLogsForFish,Cargo.Fish,Balance.MarketFishFromLogs);
            Offer($"{Balance.MarketFishForLogs} рыбы → {Balance.MarketLogsFromFish} бревна",Cargo.Fish,Balance.MarketFishForLogs,Cargo.Logs,Balance.MarketLogsFromFish);
            if (Shore.flaxSite > 0) Offer($"{Balance.MarketBoardsForRope} доски → {Balance.MarketRopeFromBoards} каната",Cargo.Boards,Balance.MarketBoardsForRope,Cargo.Rope,Balance.MarketRopeFromBoards);
        }
        panel.Action("На остров",ShowShore);

        bool CanTrade(Cargo give,int price,Cargo receive,int amount) =>
            Shore.lastVillageTradeDay != progress.day && StockBalance(give) >= price &&
            StockLimit - StockBalance(receive) >= amount;

        void Offer(string label,Cargo give,int price,Cargo receive,int amount)
        {
            var offer = HourAction(label,Balance.MarketTradeHours,() =>
            {
                if (!CanTrade(give,price,receive,amount)) return;
                TrySpendStock(give,price);
                Unload(receive,amount);
                Shore.lastVillageTradeDay = progress.day;
                OpenVillageMarket();
            });
            panel.TradeIcons(offer,give.ToString(),price,receive.ToString(),amount);
            offer.interactable = HoursLeft >= Balance.MarketTradeHours && CanTrade(give,price,receive,amount);
        }
    }

    void RefreshVillage()
    {
        if (Shore == null)
        {
            bool repaired = progress.dockRepaired;
            if (damagedDock != null) damagedDock.gameObject.SetActive(!repaired);
            if (repairedDock != null) repairedDock.gameObject.SetActive(repaired);
            bool usePlanks = repaired ? repairedDock == null : damagedDock == null;
            for (int i = 0; i < legacyDockPlanks.Length; i++)
            {
                var plank = legacyDockPlanks[i];
                if (plank != null) plank.SetActive(usePlanks && (repaired || (i != 2 && i != 4)));
            }
        }
        helper.gameObject.SetActive(progress.hasHelper);
    }

    enum NeighborPeople { Reed, Oak }
    int BoatRepairBoards => Balance.ReedSupplyBoards;
    int WinterFish => Balance.OakSupplyFish;
    int CatchYield => Shore.reedAlliance ? Balance.AlliedCatchYield : Balance.PortCatchYield;

    int NeighborSite(NeighborPeople people) =>
        (people == NeighborPeople.Reed ? Shore.reedSite : Shore.oakSite) - 1;

    string PeopleName(NeighborPeople people) => people == NeighborPeople.Reed ? "Люди камыша" : "Дубравичи";

    bool NeighborCell(int cell) => cell >= 0 &&
        (cell == NeighborSite(NeighborPeople.Reed) || cell == NeighborSite(NeighborPeople.Oak));

    void RestoreNeighbors()
    {
        bool changed = false;
        foreach (NeighborPeople people in System.Enum.GetValues(typeof(NeighborPeople)))
        {
            int cell = NeighborSite(people);
            if (cell < 0)
            {
                var sites = distance.Keys.Where(c => c != village && c != grove && c != beach &&
                    c != PortCell && c != FirstHouseCell && !NeighborCell(c) && !Shore.fields.Contains(c)
                    && !Shore.houses.Contains(c) && !Shore.woodQueue.Contains(c) && (!Shore.hasMill || c != Shore.millCell));
                int other = people == NeighborPeople.Oak ? NeighborSite(NeighborPeople.Reed) : village;
                cell = sites.OrderByDescending(c => people == NeighborPeople.Reed
                        ? world.Neighbors(c).Any(n => !world.IsLand(n))
                        : world.GetTile(c % world.Width, c / world.Width).type == HexTileType.Grass)
                    .ThenByDescending(c => Mathf.Min((world.CellPosition(c) - world.CellPosition(village)).sqrMagnitude,
                        (world.CellPosition(c) - world.CellPosition(other >= 0 ? other : village)).sqrMagnitude))
                    .ThenBy(c => c).DefaultIfEmpty(-1).First();
                if (cell < 0 || ResolveWarehouseSite(Shore, cell) < 0) continue;
                if (people == NeighborPeople.Reed) Shore.reedSite = cell + 1;
                else Shore.oakSite = cell + 1;
                changed = true;
            }
            world.GetComponent<HexNatureLayer>()?.ClearForBuilding(cell);
            for (int i = -1; i <= 1; i += 2)
            {
                GameObject prefab = people == NeighborPeople.Reed ? reedHouseModel : oakHouseModel;
                string label = PeopleName(people);
                var house = CreateCampaignBuilding(prefab, 0, label, cell);
                var hut = house != null ? house.transform : Piece(label, cell, PrimitiveType.Cube,
                    new Color(.6f,.4f,.2f), .9f,.65f);
                if (prefab == null)
                {
                    if (house != null) TrackLandmark(house, village);
                    hut.localScale *= .52f;
                }
                hut.name = label;
                hut.position += world.HexSize * new Vector3(i * .32f, 0, i * .16f);
                hut.rotation = Quaternion.Euler(0, people == NeighborPeople.Reed ? 30 : 90, 0);
            }
        }
        if (changed) Save();
    }

    void NeighborsMenu()
    {
        modal = true;
        worldClick.Cancel();
        panel.Show("Соседние народы", "Выберите поселение для переговоров.", true);
        foreach (NeighborPeople people in System.Enum.GetValues(typeof(NeighborPeople)))
            if (NeighborSite(people) >= 0) panel.Action(PeopleName(people), () => VisitNeighbor(people));
        panel.Action("На остров", ShowShore);
    }

    bool HasAlliance(NeighborPeople people) => people == NeighborPeople.Reed ? Shore.reedAlliance : Shore.oakAlliance;

    (Cargo cargo, int amount) SupplyCost(NeighborPeople people) =>
        people == NeighborPeople.Reed ? (Cargo.Boards, BoatRepairBoards) : (Cargo.Fish, WinterFish);

    ref int LastSupplyDay(NeighborPeople people)
    {
        if (people == NeighborPeople.Reed)
            return ref Shore.lastReedSupplyDay;
        return ref Shore.lastOakSupplyDay;
    }

    bool TryPayAllianceSupply(NeighborPeople people)
    {
        ref int lastDay = ref LastSupplyDay(people);
        var (cargo, amount) = SupplyCost(people);
        if (lastDay == progress.day || !TrySpendStock(cargo, amount))
            return false;

        lastDay = progress.day;
        return true;
    }

    bool TryFormAlliance(NeighborPeople people)
    {
        if (Shore.step != ShoreStep.Settled || NeighborSite(people) < 0 || HasAlliance(people) ||
            !TryPayAllianceSupply(people))
            return false;

        if (people == NeighborPeople.Reed)
            Shore.reedAlliance = true;
        else
            Shore.oakAlliance = true;

        return true;
    }

    void DispatchAllianceSupplies()
    {
        SendEveningSupply(NeighborPeople.Reed,
            $" Людям камыша отправили {BoatRepairBoards} доски.", " Люди камыша ждут доски.");
        SendEveningSupply(NeighborPeople.Oak,
            $" Дубравичам отправили {WinterFish} рыб.", " Дубравичи ждут рыбу.");
    }

    void SendEveningSupply(NeighborPeople people, string sent, string waiting)
    {
        if (HasAlliance(people) && LastSupplyDay(people) != progress.day)
            Shore.nightReport += TryPayAllianceSupply(people) ? sent : waiting;
    }

    void VisitNeighbor(NeighborPeople people)
    {
        modal = true;
        worldClick.Cancel();
        if (cameraRig != null) cameraRig.FocusAt(world.CellPosition(NeighborSite(people)));
        bool reed = people == NeighborPeople.Reed;
        bool allied = HasAlliance(people);
        string message = allied
            ? (reed ? StoryDialogueData.Fill(Dialogues.Get("village.neighbor").Answer("1"), ("alliedCatchYield", Balance.AlliedCatchYield))
                    : StoryDialogueData.Fill(Dialogues.Get("village.neighbor").Answer("2"), ("millInputLogs", Balance.MillInputLogs), ("alliedMillBoards", Balance.AlliedMillBoards)))
            : (reed ? StoryDialogueData.Fill(Dialogues.Get("village.neighbor").Answer("3"), ("boatRepairBoards", BoatRepairBoards), ("alliedCatchYield", Balance.AlliedCatchYield), ("boards", progress.boards))
                    : StoryDialogueData.Fill(Dialogues.Get("village.neighbor").Answer("4"), ("winterFish", WinterFish), ("alliedMillBoards", Balance.AlliedMillBoards), ("millInputLogs", Balance.MillInputLogs), ("food", progress.food)));
        string schedule = reed ? StoryDialogueData.Fill(Dialogues.Get("village.neighbor").Answer("5"), ("boatRepairBoards", BoatRepairBoards))
            : StoryDialogueData.Fill(Dialogues.Get("village.neighbor").Answer("6"), ("winterFish", WinterFish));
        int lastSupplyDay = LastSupplyDay(people);
        message += "\n\n" + schedule;
        if (allied)
            message += lastSupplyDay > 0 ? StoryDialogueData.Fill(Dialogues.Get("village.neighbor").Answer("7"), ("lastSupplyDay", lastSupplyDay)) : Dialogues.Get("village.neighbor").Answer("8");
        else message += Dialogues.Get("village.neighbor").Answer("9");
        panel.Show(PeopleName(people) + (allied ? Dialogues.Get("village.neighbor").Answer("10") : Dialogues.Get("village.neighbor").Answer("11")), message, true);
        if (!allied)
            panel.Action(reed ? StoryDialogueData.Fill(Dialogues.Get("village.neighbor").Answer("12"), ("boatRepairBoards", BoatRepairBoards)) : StoryDialogueData.Fill(Dialogues.Get("village.neighbor").Answer("13"), ("winterFish", WinterFish)), () =>
            {
                if (!TryFormAlliance(people)) return;
                PositionCrew();
                Save();
                VisitNeighbor(people);
            }).interactable = StockBalance(SupplyCost(people).cargo) >= SupplyCost(people).amount;
        if (!reed && allied)
        {
            if (Shore.resinAgreement) message += Dialogues.Get("village.neighbor").Answer("14");
            else panel.Action(Dialogues.Get("village.neighbor").Answer("15"), () =>
            {
                if (!HasAlliance(NeighborPeople.Oak) || Shore.resinAgreement) return;
                Shore.resinAgreement = true;
                Save(); VisitNeighbor(people);
            });
            if (Shore.resinAgreement) panel.SetBody(message);
        }
        panel.Action(allied ? Dialogues.Get("village.neighbor").Answer("16") : Dialogues.Get("village.neighbor").Answer("17"), ShowShore);
    }

    string VillageQuest()
    {
        if (progress.dockRepaired) return Dialogues.Get("village.quest").Answer("1") +
            (progress.hasHelper ? Dialogues.Get("village.quest").Answer("2") : "");
        if (progress.repairAccepted) return Dialogues.Get("village.quest").Answer("3") + Mathf.Min(progress.wood,8) + Dialogues.Get("village.quest").Answer("4");
        return progress.metVillage ? Dialogues.Get("village.quest").Answer("5") : Dialogues.Get("village.quest").Answer("6");
    }

    void VisitVillage()
    {
        modal = true;
        if (!progress.metVillage)
        {
            panel.Show(Dialogues.Get("village.visit").Answer("1"),Dialogues.Get("village.visit").Answer("2"),true);
            panel.Action(Dialogues.Get("village.visit").Answer("3"), () =>
            {
                if (progress.metVillage || progress.hours < 1) return;
                progress.metVillage = true;
                AudioManager.QuestReceived();
                progress.hours--;
                if (progress.hours == 0) { FinishWork(); return; }
                Save(); VisitVillage();
            });
        }
        else if (!progress.repairAccepted)
        {
            panel.Show(Dialogues.Get("village.visit").Answer("4") + progress.trust,
                Dialogues.Get("village.visit").Answer("5"),true);
            panel.Action(Dialogues.Get("village.visit").Answer("6"), () =>
            {
                if (progress.repairAccepted) return;
                progress.repairAccepted = true;
                AudioManager.QuestReceived();
                Save(); VisitVillage();
            });
        }
        else if (!progress.dockRepaired)
        {
            panel.Show(Dialogues.Get("village.visit").Answer("7"),VillageQuest() + Dialogues.Get("village.visit").Answer("8"),true);
            Option(Dialogues.Get("village.visit").Answer("9"),8,2,0, () =>
            {
                if (!progress.repairAccepted || progress.dockRepaired) return false;
                progress.dockRepaired = true;
                progress.yardOpen = true;
                AudioManager.QuestCompleted();
                progress.trust = Mathf.Min(100, progress.trust + 15);
                RecruitHelper();
                RefreshVillage();
                return true;
            });
        }
        else
        {
            if (RecruitHelper()) Save();
            panel.Show(Dialogues.Get("village.visit").Answer("10") + progress.trust,
                progress.hasHelper ? Dialogues.Get("village.visit").Answer("11")
                : progress.helperGranted ? Dialogues.Get("village.visit").Answer("12")
                : Dialogues.Get("village.visit").Answer("13"),true);
            if (progress.helperGranted && !progress.hasHelper && progress.food >= 6 && progress.trust >= 60)
                Option(Dialogues.Get("village.visit").Answer("14"),4,1,0, () =>
                {
                    if (progress.food < 6 || progress.trust < 60 || progress.hasHelper) return false;
                    progress.food -= 6;
                    progress.hasHelper = true;
                    progress.helperHunger = 0;
                    RefreshVillage();
                    return true;
                });
        }
        panel.Action(Dialogues.Get("village.visit").Answer("15"),Hud);
    }

    bool RecruitHelper()
    {
        if (!progress.dockRepaired || progress.helperGranted || progress.trust < 70) return false;
        progress.helperGranted = progress.hasHelper = true;
        helper.gameObject.SetActive(true);
        return true;
    }
}
