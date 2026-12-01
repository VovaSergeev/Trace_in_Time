using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static StoryProgress;


[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(IslandVoyage))]
public sealed partial class StoryOpening : MonoBehaviour
{
    void Start()
    {
#if UNITY_EDITOR
        if (!string.IsNullOrEmpty(UnityEditor.SessionState.GetString("Voyage.VerificationSavePath", ""))) return;
#endif
        var source = GetComponent<IslandVoyage>();
        if (source == null || !source.enabled || source.World == null || !source.HasShip) return;
        Prepare(source);
    }

    private IslandVoyage voyage;
    private IslandSettlement settlement;
    private HexWorldGenerator world;
    private Camera view;
    private VoyageCamera cameraRig;
    private readonly Dictionary<int, int> distance = new Dictionary<int, int>();
    private int beach, keeper, grove, platform;
    private WorldClickGesture worldClick;
    private readonly int[] bushes = new int[2];
    private readonly Transform[] fruit = new Transform[2];
    [SerializeField] private StoryOpeningPanel panel;
    [SerializeField] private Canvas voyageCanvas;
    [SerializeField] private Canvas menuBackdrop;
    [SerializeField] private GraphicRaycaster voyageRaycaster;
    private StoryProgress progress;
    private bool modal, playing;
    private int lastUiFrame;
    private string savePath;

    void Prepare(IslandVoyage source)
    {
        voyage = source;
        world = voyage.World;
        view = voyage.WorldCamera != null ? voyage.WorldCamera : Camera.main;
        if (view == null || panel == null) return;
        cameraRig = view.GetComponent<VoyageCamera>();
        settlement = voyage.Settlement;
        Hide(voyage);
        Hide(settlement);
        Hide(voyageRaycaster);
        Hide(voyageCanvas);
        savePath = Path.Combine(Application.persistentDataPath, "archipelago-campaign-v8.json");
#if UNITY_EDITOR
        savePath = UnityEditor.SessionState.GetString("TraceInTime.TestSlot", savePath);
#endif
        panel.gameObject.SetActive(true);
        Menu();
    }

    void Hide(Behaviour b)
    {
        if (b == null || !b.enabled) return;
        b.enabled = false;
    }

    void Menu()
    {
        modal = true;
        cameraRig?.ShowMenuView();
        SetMenuBackdrop(true);
        bool hasCampaign = File.Exists(savePath) || File.Exists(savePath + ".bak");
        panel.MainMenu(hasCampaign ? null : () => ShowPrologue(0), hasCampaign ? () => Begin(true) : null,
            hasCampaign ? ConfirmNew : null, QuitGame);
    }

    void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void ReturnToMainMenu()
    {
        if (!playing || restoring || resolvingHours) return;

        Save();
        if (saveFailed)
        {
            modal = true;
            worldClick.Cancel();
            panel.Show("Сохранение не удалось", "Попробуйте выйти в меню ещё раз. Игра остаётся открытой.", true);
            panel.Action("В игру", () => { if (Shore != null) ShowShore(); else Hud(); });
            return;
        }

        playing = false;
        SceneManager.LoadScene(gameObject.scene.name);
    }

    void ConfirmNew()
    {
        panel.Show("Новая история", "Начать с берега заново? Текущий сюжетный прогресс будет заменён.", true, contrastActions: true);
        panel.Action("Начать заново", () => ShowPrologue(0));
        panel.Action("Назад", Menu);
    }

    void ShowPrologue(int index)
    {
        var pages = Dialogues.Get("prologue").lines;
        if (index == pages.Length)
        {
            panel.Show("Управление мышью",
                "Щелчок ЛКМ — выбрать клетку или объект.\nУдерживайте ЛКМ и двигайте мышь — переместить камеру.\nПравая кнопка или нажатое колёсико + движение — повернуть камеру.\nПрокрутка колёсика — приблизить или отдалить.\nУдерживайте колёсико в диалоге, чтобы пропустить реплики.", true);
            panel.Action("На берег", () => Begin(false));
            return;
        }

        modal = true;
        worldClick.Cancel();
        SetMenuBackdrop(false);
        string caption = pages[index].text;
        int words = caption.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).Length;
        float seconds = Mathf.Max(8f, 1.5f + words * (60f / 170f));
        panel.PrologueFrame(index, caption, seconds, () => ShowPrologue(index + 1), () => ShowPrologue(pages.Length));
    }

    void Begin(bool resume)
    {
        preserveBackup = false;
        newerPrimary = false;
        generatedMeadows = saveAfterRestore = saveFailed = false;
        destinationLand = -1;
        if (resume)
        {
            progress = ReadSlot();
        }
        else
        {
            world.BeginArchipelago(world.RollCampaignSeed());
            bool found = FindIsland(true, true, requireQuarryCliff: true, spreadResources: true, villageDistrict: true, inland: true) &&
                FindExpeditionCourse() != null;
            if (!found) { Failure("Не найден остров с доступной деревней, лесом, причалом и скалами."); return; }
            LocateClearing();
            progress = new StoryProgress {
                seed = world.Seed, width = world.Width, height = world.Height, terrain = world.TerrainSignature,
                cell = beach, hours = DailyHours, wood = 0, food = 0, shore = new ShoreState { singleTribeLayout = true, generatedWithCliffs = true, spreadResources = true, villageDistrict = true, exploration = true,
                    warehouseSite = startingWarehouse + 1 }
            };
        }

        if (progress == null) { Failure("Сохранение не подходит к этой карте."); return; }
        SetMenuBackdrop(false);
        restoring = true;
        int berth = Shore?.singleTribeLayout == true ? CampaignShipBerth() :
            world.Neighbors(Shore == null ? beach : tribalShipyard).First(n => !world.IsLand(n));
        if (Shore?.singleTribeLayout == true && destinationLand < 0) FindExpeditionCourse();
        voyage.StartCampaign(beach, berth, destinationLand, Dialogues.Get("expedition.destination").title, progress.worldState);
        PrepareFixedLandmarks();
        settlement.Landed += OnCampaignLanding;
        settlement.Boarded += ShowExpeditionHud;
        settlement.InteractionFeedback += ShowIslandFeedback;
        voyage.CampaignAutosave += Save;
        voyage.MapVisibilityChanged += ShowCampaignMap;
        voyage.SetShipVisible(Shore?.expeditionStarted == true);
        viewingExpedition = Shore?.expeditionStarted == true && !settlement.OwnsLand(beach);
        if (viewingExpedition && !settlement.IsAshore) voyage.ShowSailingView(cameraRig);
        if (Shore == null)
        {
            _ = CreateCampaignVisual(groveModel, "Роща", grove) ??
                Piece("Роща", grove, PrimitiveType.Sphere, new Color(.20f,.55f,.20f), .78f,.65f);
            _ = CreateCampaignVisual(timeMachineModel, "Машина времени", platform) ??
                Piece("Древняя площадка", platform, PrimitiveType.Cylinder, new Color(.81f,.71f,.52f), .9f,.13f);
            for (int i = 0; i < bushes.Length; i++)
            {
                _ = CreateCampaignVisual(berryBushModel, "Ягодный куст", bushes[i]) ??
                    Piece("Ягодный куст", bushes[i], PrimitiveType.Sphere, new Color(.17f,.40f,.18f), .72f,.40f);
                fruit[i] = CreateCampaignVisual(berriesModel, "Спелые ягоды", bushes[i]) ??
                    Piece("Спелые ягоды", bushes[i], PrimitiveType.Sphere, new Color(.88f,.18f,.27f), .32f,.24f);
                fruit[i].position += Vector3.up * (.32f * world.HexSize);
            }
            RefreshFruit();
        }
        RestoreCamp();
        CreateVillage();
        LocateFoodSites(Shore?.singleTribeLayout == true);
        if (Shore != null && !Shore.singleTribeLayout) PrepareMeadows();
        if (progress.farm != Method.None) DrawFoodBuilding(true);
        if (progress.fishery != Method.None && Shore?.singleTribeLayout != true &&
            (Shore == null || Shore.step < ShoreStep.Angler)) DrawFoodBuilding(false);
        if (cameraRig != null && !viewingExpedition) { cameraRig.SetTarget(null); cameraRig.FocusAt(world.CellPosition(progress.cell)); }
        if (progress.logging) BuildLogging();
        if (Shore != null)
        {
            if (destinationLand < 0) FindExpeditionCourse();
            RefreshExpeditionTarget();
            RestoreShore();
        }
        cameraRig?.SnapToGameplayView();
        restoring = false;
        playing = true;
        panel.BindCampaignExit(ReturnToMainMenu);
        UpdateShiftLighting(1f);
        if (!resume || generatedMeadows || saveAfterRestore)
        {
            saveAfterRestore = false;
            Save();
            if (Shore != null && saveFailed) ShowShore();
        }
        if (Shore != null) return;
        if (progress.stage == 0)
        {
            modal = true;
            ShowStoryPage("legacy.prologue", true, ("days", CampaignDays));
            panel.Action(Dialogues.Get("legacy.prologue").Answer("continue"), () => { progress.stage = 1; Save(); Hud(); });
        }
        else Hud();
    }

    void SetMenuBackdrop(bool visible)
    {
        if (menuBackdrop != null) menuBackdrop.gameObject.SetActive(visible);
    }

    void Failure(string message)
    {
        SetMenuBackdrop(true);
        panel.Show("Стартовый остров", message, true);
        panel.Action("Назад", Menu);
    }

    bool generatedMeadows;

    void PrepareMeadows()
    {
        if (Shore.meadows == null)
        {
            var reserved = new HashSet<int>(Shore.fields ?? Enumerable.Empty<int>());
            reserved.UnionWith(Shore.woodQueue ?? Enumerable.Empty<int>());
            reserved.Add(grove);
            reserved.Add(village);
            var candidates = distance.Keys.Where(c => !reserved.Contains(c)
                && world.GetTile(c % world.Width, c / world.Width).type == HexTileType.Forest);

            var ranked = candidates.OrderBy(c => Mathf.PerlinNoise(
                (c % world.Width) * .18f + (world.Seed & 1023),
                (c / world.Width) * .18f + ((world.Seed >> 10) & 1023))).ThenBy(c => c).ToList();
            Shore.meadows = ranked.Take(Mathf.RoundToInt(ranked.Count * .35f)).ToList();
            generatedMeadows = true;
        }
        world.ApplyMeadows(Shore.meadows);
    }

    int startingVillage, startingWarehouse, tribalShipyard, resinGrove, reservedFishingShore, repairForest;

    int villageFire = -1, villageMarket = -1;
    readonly List<int> resinSites = new List<int>();

    bool IsVillageDistrict(int cell) => cell >= 0 && (cell == villageFire || cell == villageMarket);
    bool IsResinSite(int cell) => cell == resinGrove || resinSites.Contains(cell);

    bool IsCoast(int cell) => world.Neighbors(cell).Any(n => !world.IsLand(n));

    HexTileType TerrainAt(int cell) => world.GetTile(cell % world.Width, cell / world.Width).type;

    bool StartingLandmark(int cell) => Shore?.singleTribeLayout == true &&
        (cell == platform || cell == tribalShipyard || IsResinSite(cell) || IsVillageDistrict(cell) || villageHomeCells.Contains(cell));

    bool TryPlaceStartingSites(IReadOnlyList<int> woodland, bool preferNaturalStone, bool requireQuarryCliff, bool spreadResources, bool villageDistrict, bool inland)
    {
        var land = distance.Keys.OrderBy(cell => distance[cell]).ThenBy(cell => cell).ToArray();
        bool Free(int cell) => cell != beach && cell != keeper;
        bool Open(int cell) => TerrainAt(cell) == HexTileType.Sand || TerrainAt(cell) == HexTileType.Grass;
        int Pick(IEnumerable<int> cells) => cells.DefaultIfEmpty(-1).First();

        platform = Pick(land.Where(c => Free(c) && Open(c) && world.Neighbors(keeper).Contains(c)));
        if (platform < 0) return false;
        grove = Pick(woodland.Where(c => Free(c) && c != platform && distance[c] <= 5));
        if (grove < 0) return false;

        reservedFishingShore = Pick(land.Where(c => Free(c) && c != platform && Open(c) && IsCoast(c)));
        if (reservedFishingShore < 0) return false;
        var siteCells = land.Where(c => Free(c) && c != platform && c != grove && c != reservedFishingShore).ToArray();
        var openSites = siteCells.Where(Open).ToArray();
        if (openSites.Length < 6) return false;

        startingVillage = Pick(openSites.Where(c => distance[c] >= 3 && distance[c] <= 7)
            .OrderBy(c => Mathf.Abs(distance[c] - 5)).ThenBy(c => c));
        if (inland)
        {

            var interior = world.LandRegion(beach);
            for (int ring = 0; ring < 2; ring++)
                interior = new HashSet<int>(interior.Where(c => world.Neighbors(c).Count(interior.Contains) == 6));
            startingVillage = Pick(siteCells.Where(c => interior.Contains(c) &&
                    world.Neighbors(c).Count(n => interior.Contains(n) && siteCells.Contains(n)) >= 2)
                .OrderBy(c => Mathf.Abs(distance[c] - 8)).ThenBy(c => c));
            inlandVillageCells = interior;
        }
        if (startingVillage < 0) return false;
        villageFire = villageMarket = -1;
        resinSites.Clear();
        if (villageDistrict)
        {
            var district = world.Neighbors(startingVillage).Where(c => inland ? inlandVillageCells.Contains(c) && siteCells.Contains(c) : openSites.Contains(c))
                .OrderBy(c => distance[c]).ThenBy(c => c).Take(2).ToArray();
            if (district.Length < 2) return false;
            villageFire = district[0];
            villageMarket = district[1];
            siteCells = siteCells.Where(c => !IsVillageDistrict(c)).ToArray();
            openSites = openSites.Where(c => !IsVillageDistrict(c)).ToArray();
        }

        int fishingBerth = world.Neighbors(reservedFishingShore).First(n => !world.IsLand(n));
        tribalShipyard = Pick(siteCells.Where(c => c != startingVillage && IsCoast(c) &&
                world.Neighbors(c).First(n => !world.IsLand(n)) != fishingBerth)
            .OrderBy(c => (world.CellPosition(c) - world.CellPosition(startingVillage)).sqrMagnitude)
            .ThenBy(c => c));
        if (tribalShipyard < 0) return false;

        int oldStoneSite = -1;
        if (!requireQuarryCliff)
        {

            oldStoneSite = Pick(siteCells.Where(c => c != startingVillage && c != tribalShipyard &&
                    (IsCoast(c) || preferNaturalStone && TerrainAt(c) == HexTileType.Stone))
                .OrderBy(c => TerrainAt(c) == HexTileType.Stone ? 0 : TerrainAt(c) == HexTileType.Sand ? 1 : 2)
                .ThenBy(c => distance[c]).ThenBy(c => c));
            if (oldStoneSite < 0) return false;
        }

        var resourceWoods = woodland.Where(c => c != grove && c != tribalShipyard && c != oldStoneSite &&
            (!inland || c != startingVillage && !IsVillageDistrict(c)));
        Vector3 villagePosition = world.CellPosition(startingVillage);
        if (spreadResources)
        {
            repairForest = villageDistrict
                ? Pick(resourceWoods.OrderBy(c => (world.CellPosition(c) - villagePosition).sqrMagnitude).ThenBy(c => c))
                : Pick(resourceWoods);
            float villageBuffer = 5f * world.HexSize;
            resinGrove = Pick(resourceWoods.Where(c => c != repairForest && distance[c] >= 7 && !IsCoast(c) &&
                    (world.CellPosition(c) - villagePosition).sqrMagnitude >= villageBuffer * villageBuffer &&
                    world.Neighbors(c).Count(n => distance.ContainsKey(n) && TerrainAt(n) == HexTileType.Forest) >= 2)
                .OrderBy(c => Mathf.Abs(distance[c] - 14)).ThenBy(c => c));
        }
        else
        {
            resinGrove = Pick(resourceWoods.OrderBy(c => (world.CellPosition(c) - villagePosition).sqrMagnitude)
                .ThenBy(c => c));
            repairForest = Pick(resourceWoods.Where(c => c != resinGrove));
        }
        if (resinGrove < 0 || repairForest < 0) return false;
        resinSites.Add(resinGrove);
        if (villageDistrict)
        {
            float spacing = 6 * world.HexSize;
            foreach (int cell in resourceWoods.Where(c => c != repairForest && distance[c] >= 7 && !IsCoast(c))
                .OrderBy(c => Mathf.Abs(distance[c] - 16)).ThenBy(c => c))
            {
                if (resinSites.Any(site => (world.CellPosition(site) - world.CellPosition(cell)).sqrMagnitude < spacing * spacing))
                    continue;
                if (world.Neighbors(cell).Count(n => distance.ContainsKey(n) && TerrainAt(n) == HexTileType.Forest) < 2)
                    continue;
                resinSites.Add(cell);
                if (resinSites.Count == 3) break;
            }
            if (resinSites.Count != 3) return false;
        }
        if (resourceWoods.Count(c => !IsResinSite(c)) < 3) return false;

        startingWarehouse = Pick(openSites.Where(c => c != startingVillage && c != tribalShipyard && c != oldStoneSite));
        if (startingWarehouse < 0) return false;
        if (villageDistrict && world.Neighbors(villageFire).Count(c => IsVillageHomeLot(c, startingVillage)) < VillageHomeCount)
            return false;
        if (spreadResources && !land.Any(c => distance[c] >= 5 && !IsResinSite(c) && !IsVillageDistrict(c) && c != platform &&
                c != startingVillage && c != tribalShipyard && c != startingWarehouse &&
                (TerrainAt(c) == HexTileType.Grass || TerrainAt(c) == HexTileType.Forest) &&
                world.Neighbors(c).Any(world.IsMountain))) return false;
        var spare = siteCells.Where(c => c != startingVillage && c != tribalShipyard && c != oldStoneSite &&
            !IsResinSite(c) && c != startingWarehouse).Take(2).ToArray();
        if (spare.Length < 2) return false;
        Array.Copy(spare, bushes, 2);
        return true;
    }

    bool FindIsland(bool newCampaign, bool singleTribe = false, bool preferNaturalStone = false, bool requireQuarryCliff = false, bool spreadResources = false, bool villageDistrict = false, bool inland = false)
    {
        var seen = new HashSet<int>();
        var total = world.Width * world.Height;
        foreach (var start in Enumerable.Range(0, total).Where(c => world.IsLand(c) && !world.IsMountain(c)
            && world.Neighbors(c).Any(n => !world.IsLand(n))).OrderBy(c => world.CellPosition(c).sqrMagnitude))
        {
            if (singleTribe) seen.Clear();
            else if (seen.Contains(start)) continue;
            distance.Clear();
            var q = new Queue<int>();
            q.Enqueue(start); distance[start] = 0; seen.Add(start);
            while (q.Count > 0)
            {
                int c = q.Dequeue();
                foreach (var n in world.Neighbors(c))
                    if (world.IsLand(n) && !world.IsMountain(n) && seen.Add(n))
                    { distance[n] = distance[c] + 1; q.Enqueue(n); }
            }
            if (distance.Count < 8 || distance.Values.Max() < 3) continue;
            beach = start;
            keeper = world.Neighbors(start).First(distance.ContainsKey);
            var nearby = distance.Keys.Where(c => distance[c] >= 2).OrderBy(c => distance[c]).ThenBy(c => c).ToList();
            if (nearby.Count < 2) continue;
            var woodland = nearby.Where(c => world.GetTile(c % world.Width,c / world.Width).type == HexTileType.Forest).ToList();
            if (singleTribe)
            {
                if (TryPlaceStartingSites(woodland, preferNaturalStone, requireQuarryCliff, spreadResources, villageDistrict, inland) &&
                    (!requireQuarryCliff || distance.Keys.Any(c => world.Neighbors(c).Any(world.IsMountain)))) return true;
                continue;
            }
            if (newCampaign && (woodland.Count < 5 || distance[woodland[0]] > 5)) continue;
            grove = nearby.OrderByDescending(c => distance[c] <= 5 && world.GetTile(c % world.Width,c / world.Width).type == HexTileType.Forest).First();
            platform = nearby.First(c => c != grove);
            var sites = distance.Keys.Where(c => c != beach && c != keeper && c != grove && c != platform)
                .OrderBy(c => (world.CellPosition(c) - world.CellPosition(grove)).sqrMagnitude).ThenBy(c => c).Take(2).ToArray();
            if (sites.Length < 2) continue;
            Array.Copy(sites, bushes, 2);
            return true;
        }
        return false;
    }

    Transform Piece(string label, int cell, PrimitiveType shape, Color tint, float width, float height)
    {
        GameObject go;
        if (TakeLandmark(label, cell, out var slot)) go = slot.gameObject;
        else
        {
            go = GameObject.CreatePrimitive(shape);
            go.transform.SetParent(transform, false);
            Destroy(go.GetComponent<Collider>());
            go.name = label;
            TrackLandmark(go, cell);
        }
        go.name = label;
        go.transform.localScale = new Vector3(width,height,width) * world.HexSize;
        var mr = go.GetComponent<Renderer>();
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_BaseColor", tint); properties.SetColor("_Color", tint);
        mr.SetPropertyBlock(properties);
        go.transform.position = world.CellPosition(cell) + Vector3.up * mr.bounds.extents.y;
        return go.transform;
    }

    bool preserveBackup, newerPrimary, restoring, saveAfterRestore;

    StoryProgress ReadSlot()
    {
        var primary = ReadOnSavedTerrain(savePath, out newerPrimary);
        preserveBackup = primary == null;
        return primary ?? ReadOnSavedTerrain(savePath + ".bak", out _);
    }

    StoryProgress ReadOnSavedTerrain(string path, out bool newer)
    {
        newer = false;
        try
        {
            var record = GameSaveStorage.Read(path);
            if (record == null) return null;
            int version = GameSaveStorage.Version(record);
            newer = version > SaveVersion;
            if (version != SaveVersion) throw new InvalidDataException("Unsupported campaign save version.");
            GameSaveStorage.CheckMapHeader(record, "terrain");
            GameSaveStorage.Require(record, "cell", JTokenType.Integer);
            GameSaveStorage.Require(record, "shore", JTokenType.Object);
            var saved = GameSaveStorage.Deserialize<StoryProgress>(record);
            var worldRecord = (JObject)GameSaveStorage.Require(record, "worldState", JTokenType.Object);
            var snapshot = IslandVoyage.ReadSnapshot(worldRecord);
            if (saved == null || snapshot == null || saved.seed != snapshot.seed || saved.width != snapshot.width ||
                saved.height != snapshot.height || saved.terrain != snapshot.terrainSignature ||
                saved.shore?.singleTribeLayout != true ||
                !voyage.TryLoadTerrain(snapshot, () => ValidOnIsland(saved, true, true) &&
                   (saved.shore.expeditionStarted || world.IslandId(snapshot.settlement.islandCell) == world.IslandId(beach))))
                throw new InvalidDataException("Invalid campaign state.");
            saved.worldState = snapshot;
            return saved;
        }
        catch (Exception ex)
        {
            Debug.LogWarning("Story load: " + ex.Message);
            return null;
        }
    }

    bool ValidOnIsland(StoryProgress p, bool newCampaign, bool singleTribe = false)
    {
        var shore = p.shore;
        if (!FindIsland(newCampaign, singleTribe, shore?.preferNaturalStone == true,
                shore?.generatedWithCliffs == true, shore?.spreadResources == true,
                shore?.villageDistrict == true, shore?.exploration == true)) return false;
        LocateClearing();
        if (!ValidShore(shore) || !ValidDaySummary(p)) return false;

        LocateVillage(shore);
        LocateFoodSites(singleTribe);
        int port = singleTribe ? tribalShipyard :
            shore.portSitePlusOne > 0 ? shore.portSitePlusOne - 1 : fishingSite >= 0 ? fishingSite : beach;
        if (ResolveWarehouseSite(shore) < 0 ||
            (shore.yardStage > 0 && !world.Neighbors(port).Any(cell => !world.IsLand(cell))))
            return false;

        return (p.farm == Method.None || farmSite >= 0) && (p.fishery == Method.None || fishingSite >= 0) &&
            Enum.IsDefined(typeof(Method), p.farm) && Enum.IsDefined(typeof(Method), p.fishery) &&
            (p.camp != Method.None || (p.farm == Method.None && p.fishery == Method.None)) &&
            (!p.fishers || p.fishery != Method.None) && (!p.farmers || p.farm != Method.None) &&
            (p.farm == Method.None ? p.farmBuiltDay == 0 : p.farmBuiltDay >= 1 && p.farmBuiltDay <= p.day) &&
            p.lastCatch >= 0 && p.lastCatch <= p.day && p.lastHarvest >= 0 && p.lastHarvest <= p.day &&
            CrewCount(p) <= StaffCapacityFor(p) && (!p.logging || p.camp != Method.None) && (!p.cutters || p.logging) &&
            (!p.sawyers || p.shop != Method.None) && p.trust >= 0 && p.trust <= 100 && p.helperHunger >= 0 && p.helperHunger <= 2 &&
            (!p.repairAccepted || p.metVillage) && (!p.dockRepaired || p.repairAccepted) && p.yardOpen == p.dockRepaired &&
            (!p.helperGranted || p.dockRepaired) && (!p.hasHelper || p.helperGranted) && ValidCamp(p) &&
            p.day >= 1 && p.day <= CampaignDays + 1 && p.pickedBushes >= 0 && p.pickedBushes <= 3 && distance.ContainsKey(p.cell) &&
            p.hours >= 0 && p.hours <= DailyHours && p.food >= 0 && p.wood >= 0 && p.stage >= 0 && p.stage <= 3 &&
            GameSaveStorage.IsFinite(p.shiftSeconds) && p.shiftSeconds >= 0;
    }

    void OnApplicationQuit() { if (playing) Save(); }
    void OnApplicationPause(bool paused) { if (paused && playing) Save(); }

    bool saveFailed;
    void Save()
    {
        if (resolvingHours) return;
        if (restoring)
        {
            saveAfterRestore = true;
            return;
        }
        if (newerPrimary)
        {
            saveFailed = true;
            return;
        }
        try
        {
            if (Shore?.singleTribeLayout == true) SyncWarehouseTotals();
            progress.worldState = voyage.CaptureVoyage();
            GameSaveStorage.Write(savePath, progress, preserveBackup);
            preserveBackup = false;
            saveFailed = false;
        }
        catch (Exception ex) { saveFailed = true; Debug.LogWarning("Story save: " + ex.Message); }
    }

    void Hud()
    {
        if (progress.day > CampaignDays)
        {
            modal = true;
            panel.Show("Метеорит", "Время экспедиции истекло.", true);
            panel.Action("В меню", () => SceneManager.LoadScene(gameObject.scene.name));
            return;
        }
        if (progress.hours == 0) { EndDay(progress.day); return; }
        modal = false; lastUiFrame = Time.frameCount;
        if (progress.stage == 1 || progress.stage == 2)
        {
            bool survey = progress.stage == 1;
            panel.Show("Берег пробуждения · " + progress.hours + " ч",
                (survey ? "Осмотрите берег, чтобы найти припасы." : "В роще можно набрать сухие ветки для лагеря.") +
                "\nДерево: " + progress.wood + "   Еда: " + progress.food +
                (saveFailed ? "\nНе удалось сохранить игру." : ""), false);
            panel.Action(survey ? "Осмотреть берег" : "К роще", () => OpenSite(survey ? beach : grove));
            panel.Action("Журнал", Journal);
            return;
        }
        string goal = progress.camp == Method.None ? "Выберите поляну и поставьте лагерь." :
            !progress.logging ? "Откройте хозяйство, чтобы поставить лесозаготовку." :
            progress.shop == Method.None ? "Поставьте мастерскую для производства досок." :
            progress.boards < 8 ? "Назначьте бригады и накопите 8 досок." : "Первые 8 досок для плота готовы.";
        if (StaffUsed > 0) goal += "\n" + (CanProduce ? "Идёт производственная смена." : "Смена ожидает сырья или нового дня.");
        if (!string.IsNullOrEmpty(delivery)) goal += "\n" + delivery;
        string status = "День " + progress.day + " · До метеорита: " + (CampaignDays + 1 - progress.day) + " дн.";
        status += "   ·   " + progress.hours + " ч";
        int wood = progress.wood;
        panel.Show(status, goal + "\nДерево: " + wood + "   Еда: " + progress.food + (progress.stage == 3 ? "\nДоски: " + progress.boards + "   След: " + progress.trace : "") + (progress.metVillage ? "\nДоверие: " + progress.trust + (progress.hasHelper ? " · Помощник: 1" : "") : "") + (saveFailed ? "\nНе удалось сохранить игру." : ""), false);
        panel.Action("Строительство", CampMenu);
        if (progress.camp != Method.None) panel.Action("Хозяйство", Industry);
        if (progress.stage >= 2)
        {
            panel.Action("Деревня", () => OpenSite(village,true));
            panel.Action("Припасы", Supplies);
            panel.Action("Ночлег", Forecast);
        }
        if (progress.stage > 0) panel.Action("Журнал", Journal);
    }

    bool Picked(int i) => (progress.pickedBushes & (1 << i)) != 0;

    void RefreshFruit()
    {
        for (int i = 0; i < fruit.Length; i++) fruit[i].gameObject.SetActive(!Picked(i));
    }

    void Supplies()
    {
        modal = true;
        panel.Show("Припасы", "Выберите место. Запасы поступят на общий склад.", true);
        for (int i = 0; i < bushes.Length; i++)
        {
            int index = i;
            if (!Picked(i)) panel.Action("Куст " + (i + 1) + " · ягоды", () => OpenSite(bushes[index]));
        }
        panel.Action("Рыбалка на берегу", () => OpenSite(beach));
        panel.Action("Заготовить дерево", () => { if (cameraRig != null) cameraRig.FocusAt(world.CellPosition(grove)); Forage(grove,-1); });
        panel.Action("Назад", Hud);
    }

    void SurveyBeach()
    {
        modal = true;
        panel.Show("Осмотр берега", "С берега видна тропа к деревьям. Потратьте час, чтобы найти место для сбора веток.", true);
        panel.Action("Осмотреть · 1 час", () =>
        {
            if (progress.stage != 1 || progress.hours < 1) return;
            progress.hours--;
            progress.stage = 2;
            FinishWork();
        });
        panel.Action("Позже", Hud);
    }

    void Forage(int cell, int bush)
    {
        bool berries = bush >= 0;
        bool wood = cell == grove;
        modal = true;
        if (berries && Picked(bush))
        {
            panel.Show("Пустой куст", "Ягоды снова созреют утром.", true);
            panel.Action("На остров", Hud);
            return;
        }
        bool firstWood = wood && progress.stage == 2;
        int gain = berries ? Balance.ForageBerryYield : wood ? Balance.ForageWoodYield : Balance.ForageFishYield;
        panel.Show(berries ? "Ягодный куст" : wood ? "Роща" : "Рыбалка",
            wood ? "Заготовить сухие ветки для лагеря." : berries ? "Спелых ягод хватит на три порции." : "У берега можно поймать рыбу вручную.", true);
        panel.Action($"{Balance.ForageHours} час → " + gain + (wood ? " дерева" : " еды"), () =>
        {
            if (!modal || progress.hours < Balance.ForageHours || (berries && Picked(bush)) || (firstWood && progress.stage != 2)) return;
            if (wood) progress.wood += gain;
            else progress.food += gain;
            if (berries) progress.pickedBushes |= 1 << bush;
            progress.hours -= Balance.ForageHours;
            RefreshFruit();
            if (firstWood)
            {
                progress.stage = 3;
                Save();
                ShowStoryPage("legacy.firstWood", true);
                panel.Action(Dialogues.Get("legacy.firstWood").Answer("continue"), Hud);
                return;
            }
            FinishWork();
        });
        panel.Action("Позже", Hud);
    }

    void FinishWork()
    {
        if (progress.hours == 0) { EndDay(progress.day); return; }
        Save(); Hud();
    }

    void Forecast()
    {
        modal = true;
        int day = progress.day;
        string ration = progress.food > 0 ? $"Провизии для лагеря хватит. Завтра будет {DailyHours} часов." : $"Еды нет. Завтра у лагеря будет {UnfedDailyHours} часов.";
        panel.Show("Перед ночью", "В запасе: " + progress.food + " еды. Лагерю на ночь нужна 1. " + ration + (progress.hasHelper ? " Помощнику нужна ещё 1. " + (progress.food >= 2 ? "Еды хватит обоим." : "Помощник останется без ужина.") : "") +
            " Осталось часов сегодня: " + progress.hours + ".", true);
        panel.Action("Завершить день", () => EndDay(day));
        panel.Action("Остаться", Hud);
    }

    void EndDay(int day)
    {
        if (progress.day != day || day > CampaignDays) return;
        progress.shiftSeconds = 0;
        bool fed = progress.food > 0;
        if (fed) progress.food--;
        string helperReport = "";
        if (progress.hasHelper)
        {
            if (progress.food > 0) { progress.food--; progress.helperHunger = 0; helperReport = " Ужин помощника: −1 еда."; }
            else if (++progress.helperHunger >= 2)
            {
                progress.hasHelper = false;
                if (StaffUsed > StaffCapacity)
                    foreach (Job job in new[] {Job.Farm,Job.Fishing,Job.Sawing,Job.Logging})
                        if (Assigned(job)) { SetJob(job,false); break; }
                helperReport = " Помощник вторую ночь голодал и вернулся в деревню.";
                RefreshVillage();
            }
            else helperReport = " Помощник остался без ужина.";
        }
        int tide = progress.fishery == Method.None ? 2 : 4;
        if (day == 1) progress.food += tide;
        progress.hours = fed ? DailyHours : UnfedDailyHours;
        progress.day++;
        progress.pickedBushes = 0;
        RefreshFruit();
        Save();
        modal = true;
        string report = fed ? "Питание лагеря: −1 еда." : "В лагере закончилась еда.";
        report += helperReport;
        if (day == 1) report += " Щедрый прилив принёс " + tide + " еды.";
        report += " В запасе: " + progress.food + ".";
        if (progress.day <= CampaignDays) report += " На новый день: " + progress.hours + " ч.";
        if (saveFailed) report += " Не удалось сохранить игру.";
        panel.Show("Ночь " + day, report, true);
        panel.Action("Продолжить", Hud);
    }

    void Journal()
    {
        modal = true;
        panel.Show("Журнал экспедиции","Освободить коллег из плена.\nНайти части машины в трёх древних сооружениях: 0/3.\nВернуться на площадку стартового острова." + (progress.stage == 1 ? "\n\nОсмотреть берег." : progress.stage == 2 ? "\n\nСобрать первые ветки в роще." : "\n\n" + VillageQuest()),true);
        panel.Action("На остров", Hud);
    }

    void Update()
    {
        if (playing && Shore != null)
        {
            TickShore(Time.deltaTime);
            UpdateShiftLighting(1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
        }
        if (!playing || modal) { CancelWorldPointer(); return; }
        if (Shore == null) TickIndustry(Time.deltaTime);
        if (modal || Time.frameCount <= lastUiFrame || !WorldPointer.TryRead(out var pointer))
        {
            CancelWorldPointer();
            return;
        }

        if (viewingExpedition) voyage.HandleWorldPointer(pointer);
        else HandleWorldPointer(pointer);
    }

    void HandleWorldPointer(WorldPointer pointer)
    {
        bool blocked = view == null || cameraRig?.IsChangingScale == true ||
            !view.pixelRect.Contains(pointer.Position) || WorldPointer.IsOverUi(pointer.Position);
        bool picked = world.TryPickFromScreen(view, pointer.Position, blocked, out int cell);
        if (settlement != null)
            settlement.ShowHover(plannedBuilding == Building.None && picked &&
                (!IsVillageDecoration(cell) || !IsExplored(cell)) ? cell : -1);
        if (plannedBuilding != Building.None)
            UpdateBuildPreview(picked && IsExplored(cell) ? cell : -1);

        if (worldClick.Update(pointer, blocked))
        {
            Ray ray = view.ScreenPointToRay(pointer.Position);
            if (plannedBuilding == Building.None && TryBoardShip(ray)) return;
            if (picked) OpenSite(cell);
            else panel.ClearMapSelection();
        }
    }

    void CancelWorldPointer()
    {
        worldClick.Cancel();
        voyage?.CancelCampaignPointer();
        if (settlement != null) settlement.ClearHover();
    }

    void OnDisable()
    {
        CancelWorldPointer();
        Shader.SetGlobalVector("_VillageFireGlow", Vector4.zero);
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused) CancelWorldPointer();
    }

    void OpenSite(int target,bool explicitVillage = false)
    {
        if (Shore?.singleTribeLayout == true && !CanUseTutorialCell(target)) return;
        if (IsVillageDecoration(target) && IsExplored(target)) return;
        panel.ClearMapSelection();
        if (viewingExpedition) return;
        int island = world.IslandId(beach);
        if (island >= 0 && (world.IsLand(target) ? world.IslandId(target) != island :
                !world.Neighbors(target).Any(n => world.IslandId(n) == island))) return;
        if (explored != null && !world.IsLand(target) && !IsRevealedCoast(target)) return;
        if (OpenUnexplored(target)) return;
        if (!distance.ContainsKey(target))
        {
            if (Shore?.singleTribeLayout == true && Shore.step >= ShoreStep.Crew && plannedBuilding == Building.None &&
                !world.IsLand(target) && world.Neighbors(target).Any(distance.ContainsKey)) OpenWorkHex(target);
            return;
        }
        if (plannedBuilding != Building.None && !CanConfirmBuilding(plannedBuilding, target)) return;
        if (Shore?.singleTribeLayout == true && Shore.step == ShoreStep.Wake)
            return;
        if (cameraRig != null) cameraRig.FocusAt(world.CellPosition(target));
        progress.cell = target;
        if (world.IsLand(target)) settlement.MovePlayerAnchor(target);
        if (Shore != null) { SelectShore(target); return; }
        if (progress.stage == 1)
        {
            if (target == beach) SurveyBeach();
            return;
        }
        if (progress.stage == 2)
        {
            if (target == grove) Forage(grove, -1);
            return;
        }
        if (progress.camp != Method.None && (target == farmSite || target == fishingSite)) { FoodSite(target == farmSite); return; }
        if (target == grove && progress.logging) { Industry(); return; }
        if (target == platform) { Journal(); return; }
        if (progress.stage >= 2 && target == village && (village != beach || explicitVillage)) VisitVillage();
        else if (progress.stage == 3 && clearing.Contains(target)) VisitLot(target);
        else if (progress.stage >= 2)
        {
            int bush = Array.IndexOf(bushes, target);
            if (target == beach || target == grove || bush >= 0) Forage(target, bush);
        }
    }

}
