using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

public partial class IslandVoyage : MonoBehaviour
{
    public HexWorldGenerator world;
    public Transform ship;
    public Camera worldCamera;
    [Min(0.1f)] public float speed = 6f;
    [Min(0f)] public float visionRadius = 5f;
    public float shipHeight = 0.8f;
    [Min(1f)] public float autosaveSeconds = 15f;


    internal const int SaveVersion = 4;

    [Serializable]
    public class SaveData
    {
        public int version = SaveVersion;
        public string terrainSignature;
        public int width, height, seed;
        public float hexSize;
        public Vector3 shipPosition;
        public float shipHeading;
        public int currentCell;
        public List<int> meadows = new List<int>();
        public List<Discovery> discoveries = new List<Discovery>();
        public List<int> explored = new List<int>();
        public List<int> route = new List<int>();
        public IslandSettlement.State settlement;
    }

    private IslandSettlement settlement;
    internal IslandSettlement Settlement => settlement;
    internal HexWorldGenerator World => world;
    internal Camera WorldCamera => worldCamera;
    internal bool HasShip => ship != null;
    internal Vector3 ShipPosition => ship.position;

    internal void SetShipVisible(bool visible) => ship.gameObject.SetActive(visible);

    private Renderer[] shipRenderers;

    internal bool HitsShip(Ray ray) => HitsBoat(shipRenderers, ray);

    internal static bool HitsBoat(Renderer[] renderers, Ray ray)
    {
        if (renderers == null) return false;
        foreach (var part in renderers)
            if (part != null && part.enabled && part.gameObject.activeInHierarchy && part.bounds.IntersectRay(ray))
                return true;
        return false;
    }

    internal void PlaceCampaignShip(Vector3 berth)
    {
        ship.position = berth + Vector3.up * shipHeight;
        SetShipVisible(true);
    }

    internal void MoorCampaignShip(int cell)
    {
        route.Clear();
        currentCell = shipMapCell = cell;
        PlaceCampaignShip(world.CellPosition(cell));
        if (settlement != null && settlement.IsAshore)
            settlement.SetPlayerAnchor(settlement.PlayerCell, cell);
    }

    internal void ShowSailingView(VoyageCamera view) => view?.StartSailingView(ship, world);

    public bool IsReady => ready && world != null && world.IsReady;
    public bool IsSailing => route.Count > 0;
    public int CurrentCell => currentCell;
    public int NavigationStart => route.Count > 0 ? route.Peek() : currentCell;
    private readonly HashSet<int> explored = new HashSet<int>();
    private readonly Queue<int> route = new Queue<int>();
    private int currentCell;
    private Texture2D minimap;
    private VoyageCamera cameraRig;
    private float saveTimer;
    private bool ready;
    private WorldClickGesture worldClick;
    private bool allowSaving = true;
    private int shipMapCell;
    private bool mapOpen;
    private int mapInputFrame = -1;
    [SerializeField] private VoyageMapView mapView;

    [Header("Палитра карты мира")]
    [SerializeField] private Color mapWater = new Color(.10f,.37f,.43f);
    [SerializeField] private Color mapSand = new Color(.86f,.72f,.48f);
    [SerializeField] private Color mapGrass = new Color(.52f,.66f,.36f);
    [SerializeField] private Color mapForest = new Color(.19f,.39f,.26f);
    [SerializeField] private Color mapStone = new Color(.47f,.53f,.50f);
    [SerializeField] private Color mapMountain = new Color(.81f,.82f,.74f);
    [SerializeField, Tooltip("Цвет моря под туманом на карте мира.")] private Color mapSeaFog = new Color32(17,27,37,255);
    [SerializeField, Tooltip("Цвет силуэта неразведанной суши.")] private Color mapLandFog = new Color32(31,41,45,255);
    [SerializeField, Tooltip("Цвет береговой линии под туманом.")] private Color mapShoreFog = new Color32(57,67,64,255);
    [SerializeField, Tooltip("Рисовать контуры неразведанной суши.")] private bool showUnknownIslandOutlines = true;

    bool mapPaletteDirty;
    private void OnValidate() => mapPaletteDirty = true;
    [SerializeField] private ShipWake shipWake;
    internal int MapShipCell => shipMapCell;
    internal int CampaignMapTargetCell { get; set; } = -1;
    internal int ExploredCellCount => explored.Count;
    internal string MapStatus => status;
    internal bool InCampaign => campaignMode;
    internal event Action<bool> MapVisibilityChanged;
    public bool IsMapOpen => mapOpen;
    public bool BlocksWorldInput => mapOpen || mapInputFrame == Time.frameCount;
    private string status = "Выберите клетку воды, чтобы проложить курс";
    private string SavePath
    {
        get
        {
#if UNITY_EDITOR
            string verificationPath = UnityEditor.SessionState.GetString("Voyage.VerificationSavePath", "");
            if (!string.IsNullOrEmpty(verificationPath)) return verificationPath;
#endif
            return Path.Combine(Application.persistentDataPath, "archipelago-voyage-v4.json");
        }
    }
    private int Id(int q, int r) => r * world.Width + q;
    private HexTileData Tile(int id) => world.GetTile(id % world.Width, id / world.Width);
    private Vector3 Position(int id) => Tile(id).worldPosition + Vector3.up * shipHeight;
    private bool Water(int id) => id >= 0 && id < world.Width * world.Height && Tile(id).type == HexTileType.Water;

    public Rect ControlsRect => BlocksWorldInput
        ? new Rect(0, 0, Screen.width, Screen.height)
        : mapView != null ? mapView.ClosedButtonRect : Rect.zero;

    public void SetMapOpen(bool open)
    {
        if (open && (!IsReady || campaignMode && settlement?.IsAshore != false && CampaignMapTargetCell < 0)) return;
        if (mapOpen == open) return;
        mapOpen = open;
        mapInputFrame = Time.frameCount;
        worldClick.Cancel();
        if (settlement != null) settlement.ClearHover();
        if (mapView != null) mapView.RefreshVisibility();
        MapVisibilityChanged?.Invoke(open);
    }
    [SerializeField, Tooltip("Баланс разведки и кампании. Настройки скорости корабля остаются на этом компоненте.")]
    private GameBalanceConfig balanceConfig;

    private GameBalanceConfig.Values balance;
    internal GameBalanceConfig.Values Balance => balance ??= GameBalanceConfig.Resolve(balanceConfig, visionRadius, islandSight, this);

    private bool campaignMode;
    internal event Action CampaignAutosave;
    private void Awake()
    {
        if (world == null || ship == null)
        {
            Debug.LogError("IslandVoyage: assign World and Ship in Inspector.");
            enabled = false;
            return;
        }
        shipRenderers = ship.GetComponentsInChildren<Renderer>(true);
        settlement = GetComponent<IslandSettlement>();
        if (worldCamera == null) worldCamera = Camera.main;
        if (worldCamera != null) cameraRig = worldCamera.GetComponent<VoyageCamera>();
        speed = float.IsFinite(speed) ? Mathf.Max(0.1f, speed) : 6f;
        visionRadius = Balance.ShipVisionRadius;
        naming = islandNamingConfig != null ? islandNamingConfig.Settings : IslandNamingConfig.Defaults;
        autosaveSeconds = float.IsFinite(autosaveSeconds) ? Mathf.Max(1f, autosaveSeconds) : 15f;
    }

    private void Start()
    {
        if (campaignMode || !enabled) return;
        if (!Load())
        {
            if (!world.IsReady) world.BeginArchipelago(world.Seed);
            SetUpFog();
            currentCell = Id(world.SpawnCell.x, world.SpawnCell.y);
            ship.position = Position(currentCell);
        }
        ready = true;
        Reveal();
        if (settlement?.IsAshore != true) cameraRig?.StartSailingView(ship, world);
    }

    internal void StartCampaign(int landing, int berth, int destination, string destinationName, SaveData snapshot)
    {
        campaignMode = true;
        campaignHomeIsland = world.IslandId(landing);
        SetCampaignDestination(world.IslandId(destination), destinationName);
        mapPaletteDirty = true;
        ready = true;
        if (snapshot != null) RestoreVoyage(snapshot);
        else
        {
            SetUpFog();
            currentCell = shipMapCell = berth;
            ship.position = Position(berth);
            route.Clear();
            explored.Clear();
            settlement.SetPlayerAnchor(landing, berth);
            VisitIsland(landing, true);
        }
        settlement.enabled = true;
        enabled = true;
        if (!settlement.IsAshore) cameraRig?.StartSailingView(ship, world);
        Reveal();
    }

    internal void CancelCampaignPointer() => worldClick.Cancel();

    private void Update()
    {
        if (!IsReady) return;
        if (!campaignMode)
        {
            if (WorldPointer.TryRead(out var pointer)) HandleWorldPointer(pointer);
            else
            {
                worldClick.Cancel();
                if (settlement != null) settlement.ClearHover();
            }
        }
        if (route.Count > 0)
        {
            AdvanceShip(Time.deltaTime);
            Reveal();
        }
        saveTimer += Time.deltaTime;
        if (saveTimer >= autosaveSeconds)
        {
            if (campaignMode) CampaignAutosave?.Invoke();
            else Save();
            saveTimer = 0;
        }
    }

    internal void HandleWorldPointer(WorldPointer pointer)
    {
        Vector2 position = pointer.Position;
        bool overUi = ControlsRect.Contains(new Vector2(position.x, Screen.height - position.y))
            || (settlement != null && settlement.BlocksPointer(position))
            || WorldPointer.IsOverUi(position);
        bool cameraDrag = cameraRig != null && (cameraRig.IsCameraDragging || cameraRig.IsChangingScale);
        bool blocked = overUi || cameraDrag;
        bool clicked = worldClick.Update(pointer, blocked);

        if (clicked && worldCamera != null && settlement?.IsAshore == true)
        {
            Ray ray = worldCamera.ScreenPointToRay(position);
            if (campaignMode && settlement.CurrentTool == IslandSettlement.Tool.Select && HitsShip(ray))
            {
                settlement.BoardShip();
                if (!settlement.IsAshore) CampaignAutosave?.Invoke();
                return;
            }

        }
        if (world.TryPickFromScreen(worldCamera, position, blocked, out int targetCell))
        {
            if (settlement != null) settlement.HandlePointer(targetCell, clicked);
            else if (clicked) SailTo(targetCell);
        }
        else if (settlement != null && !cameraDrag) settlement.ClearHover();
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) worldClick.Cancel();
    }

    private void OnDisable() => worldClick.Cancel();

    private void AdvanceShip(float elapsed)
    {
        const float arrivalTolerance = 0.0001f;
        float remainingDistance = speed * elapsed;
        Vector3 position = ship.position;

        while (route.Count > 0 && remainingDistance > 0f)
        {
            Vector3 target = Position(route.Peek());
            float distance = Vector3.Distance(position, target);
            if (distance > remainingDistance + arrivalTolerance)
            {
                position = Vector3.MoveTowards(position, target, remainingDistance);
                break;
            }

            position = target;
            remainingDistance = Mathf.Max(0f, remainingDistance - distance);
            currentCell = route.Dequeue();
        }
        ship.position = position;

        if (route.Count == 0)
            return;

        Vector3 direction = Position(route.Peek()) - position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.0001f)
            ship.rotation = Quaternion.Slerp(ship.rotation, Quaternion.LookRotation(direction),
                1f - Mathf.Exp(-4f * elapsed));
    }

    private int Nearest(Vector3 point) => world.TryGetCell(point, out int cell) ? cell : currentCell;
    private IEnumerable<int> Neighbors(int cell) => world.Neighbors(cell);
    public bool SailTo(int target)
    {
        if (!IsReady || settlement?.IsAshore == true || !Water(target)) { status = "Выберите клетку воды"; return false; }

        int start = route.Count > 0 ? route.Peek() : currentCell;
        var path = FindWaterPath(start, target);
        if (path == null) { status = "Морского пути нет"; return false; }
        bool moving = route.Count > 0;
        route.Clear();
        if (moving) route.Enqueue(start);
        foreach (int cell in path) route.Enqueue(cell);
        settlement?.OnVoyageDestinationChanged(target);
        status = "Корабль идёт по курсу";
        return true;
    }

    private List<int> FindWaterPath(int start, int goal)
        => HexRouteSearch.FindFewestSteps(start, goal, Neighbors, Water);

    private void Reveal()
    {
        int previous = shipMapCell;
        shipMapCell = Nearest(ship.position);
        if (previous == shipMapCell && positionChecked == shipMapCell) return;
        DiscoverNearbyIslands(shipMapCell);
        RevealAround(ship.position);
    }

    public void RevealAround(Vector3 point)
    {
        if (!IsReady || !GameSaveStorage.IsFinite(point)) return;
        int center = Nearest(point);
        int radius = Mathf.CeilToInt(visionRadius / world.HexSize) + 2;
        bool changed = false;
        point.y = 0;
        for (int q = Mathf.Max(0, center % world.Width - radius); q <= Mathf.Min(world.Width - 1, center % world.Width + radius); q++)
            for (int r = Mathf.Max(0, center / world.Width - radius); r <= Mathf.Min(world.Height - 1, center / world.Width + radius); r++)
            {
                int cell = Id(q, r);
                if (!world.IsLand(cell) && (Tile(cell).worldPosition - point).sqrMagnitude <= visionRadius * visionRadius)
                    changed |= MarkMapCell(cell);
            }
        if (changed) mapDirty = true;
    }
    private bool mapDirty;
    private bool MarkMapCell(int cell)
    {
        if (!explored.Add(cell)) return false;
        if (HasMapTexture) minimap.SetPixel(cell % world.Width, cell / world.Width, MapCellColor(cell));
        mapDirty = true;
        return true;
    }

    bool HasMapTexture => minimap != null && minimap.width == world.Width && minimap.height == world.Height;

    internal Texture2D ReadMapTexture()
    {
        if (!HasMapTexture)
        {
            if (minimap != null) Destroy(minimap);
            minimap = new Texture2D(world.Width, world.Height, TextureFormat.RGBA32, false)
            {
                name = "Карта архипелага",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            RefreshMap();
        }
        else if (mapPaletteDirty) RefreshMap();
        else if (mapDirty)
        {
            minimap.Apply();
            mapDirty = false;
        }
        return minimap;
    }
    Color RevealedMapColor(HexTileType tile) => tile switch
    {
        HexTileType.Sand => mapSand,
        HexTileType.Grass => mapGrass,
        HexTileType.Forest => mapForest,
        HexTileType.Stone => mapStone,
        HexTileType.Mountain => mapMountain,
        _ => mapWater
    };

    private Color MapCellColor(int cell)
    {
        if (campaignMode && (campaignDestinationIsland < 0 || world.IslandId(cell) != campaignDestinationIsland))
            return mapSeaFog;

        if (explored.Contains(cell)) return RevealedMapColor(Tile(cell).type);
        return (campaignMode || showUnknownIslandOutlines) && world.IsLand(cell) ? mapLandFog : mapSeaFog;
    }

    private void RefreshMap()
    {
        if (!HasMapTexture) return;
        var pixels = new Color32[world.Width * world.Height];
        for (int cell = 0; cell < pixels.Length; cell++) pixels[cell] = MapCellColor(cell);
        foreach (var island in world.Islands)
        {
            if (campaignMode ? island.Id != campaignDestinationIsland : !showUnknownIslandOutlines) continue;
            foreach (int cell in island.Coast)
                if (!explored.Contains(cell)) pixels[cell] = mapShoreFog;
        }
        minimap.SetPixels32(pixels);
        minimap.Apply();
        mapDirty = false;
        mapPaletteDirty = false;
    }

    public void ResetCameraView()
    {
        if (worldCamera == null) return;
        if (cameraRig == null) return;
        if (settlement?.IsAshore == true)
        {
            cameraRig.FocusAt(world.CellPosition(settlement.PlayerCell));
            status = "Камера в текущем поселении";
            return;
        }
        cameraRig.StartSailingView(ship, world);
        status = "Камера над кораблём";
    }

    public void Save()
    {
        if (!IsReady || campaignMode) return;
        if (!allowSaving) { status = "Old save protected; use New voyage"; return; }
        SaveData data = CaptureVoyage();
        try
        {
            GameSaveStorage.Write(SavePath, data, false);
            status = "Сохранено";
        }
        catch (Exception e) { Debug.LogError("Save failed: " + e.Message); status = "Save failed"; }
    }

    internal SaveData CaptureVoyage() => new SaveData {
        terrainSignature = world.TerrainSignature, width = world.Width, height = world.Height,
        seed = world.Seed, hexSize = world.HexSize, shipPosition = ship.position, shipHeading = ship.eulerAngles.y,
        currentCell = currentCell, explored = new List<int>(explored), route = new List<int>(route),
        settlement = settlement != null ? settlement.CaptureState() : null,
        meadows = world.CaptureMeadows(), discoveries = new List<Discovery>(DiscoveredIslands)
    };

    private bool Load()
    {
        if (!File.Exists(SavePath) && !File.Exists(SavePath + ".bak")) return false;
        if (TryLoad(SavePath)) return true;
        if (TryLoad(SavePath + ".bak"))
        {
            allowSaving = false;
            status = "Загружена резервная копия. Первичное сохранение защищено.";
            return true;
        }
        allowSaving = false;
        status = "Сохранение не читается. Можно начать новое плавание.";
        return false;
    }

    private bool TryLoad(string path)
    {
        try
        {
            var record = GameSaveStorage.Read(path);
            if (record == null) return false;
            var data = ReadSnapshot(record);
            if (!TryLoadTerrain(data, () => true)) throw new InvalidDataException("Invalid voyage state.");
            RestoreVoyage(data);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("Could not load save: " + e.Message);
            return false;
        }
    }

    internal static SaveData ReadSnapshot(JObject record)
    {
        if (GameSaveStorage.Version(record) != SaveVersion)
            throw new InvalidDataException("Unsupported voyage save version.");
        GameSaveStorage.CheckMapHeader(record, "terrainSignature");
        GameSaveStorage.Require(record, "currentCell", JTokenType.Integer);
        GameSaveStorage.Require(record, "shipPosition", JTokenType.Object);
        GameSaveStorage.Require(record, "explored", JTokenType.Array);
        GameSaveStorage.Require(record, "route", JTokenType.Array);
        GameSaveStorage.Require(record, "meadows", JTokenType.Array);
        GameSaveStorage.Require(record, "discoveries", JTokenType.Array);
        GameSaveStorage.Require(record, "settlement", JTokenType.Object);
        return GameSaveStorage.Deserialize<SaveData>(record);
    }

    internal bool TryLoadTerrain(SaveData data, Func<bool> validateMode)
    {
        if (data == null || data.width != world.Width || data.height != world.Height ||
            !Mathf.Approximately(data.hexSize, world.HexSize) ||
            !world.TryGetTerrainVersion(data.terrainSignature, out var version) ||
            version != HexWorldGenerator.GenerationVersion.UnifiedArchipelago) return false;
        return world.TryRestoreArchipelago(data.seed, () => ValidateVoyage(data) && validateMode(), data.meadows);
    }

    private void RestoreVoyage(SaveData data)
    {
        SetUpFog();
        shipWake?.ResetWake();
        currentCell = data.currentCell;
        shipMapCell = Nearest(data.shipPosition);
        ship.position = data.shipPosition;
        ship.rotation = Quaternion.Euler(0f, data.shipHeading, 0f);
        explored.Clear();
        explored.UnionWith(data.explored);
        foreach (var entry in data.discoveries) discoveries.Add(entry.islandId, entry);
        JournalVersion++;
        RevealLand(data.explored);
        route.Clear();
        foreach (int cell in data.route) route.Enqueue(cell);
        settlement?.RestoreState(data.settlement);
    }

    private bool ValidateVoyage(SaveData data)
    {
        foreach (int cell in data.explored)
            if (cell < 0 || cell >= world.Width * world.Height)
                throw new InvalidDataException("Invalid explored cell.");
        if (!Water(data.currentCell) || !GameSaveStorage.IsFinite(data.shipPosition) || !float.IsFinite(data.shipHeading))
            throw new InvalidDataException("Invalid ship cell or position.");

        var visited = new HashSet<int>();
        foreach (var entry in data.discoveries)
            if (entry == null || entry.islandId < 0 || entry.islandId >= world.Islands.Count ||
                !visited.Add(entry.islandId) || string.IsNullOrWhiteSpace(entry.name) ||
                (entry.visited && string.IsNullOrWhiteSpace(entry.observations)))
                throw new InvalidDataException("Invalid discovered island.");
        foreach (int cell in data.meadows)
            if (!world.IsLand(cell) || Tile(cell).type != HexTileType.Forest)
                throw new InvalidDataException("Invalid changed terrain cell.");

        int last = data.currentCell;
        foreach (int next in data.route)
        {
            bool adjacent = false;
            foreach (int neighbor in Neighbors(last)) if (neighbor == next) adjacent = true;
            if (!Water(next) || !adjacent) throw new InvalidDataException("Invalid saved route.");
            last = next;
        }
        Vector3 a = Position(data.currentCell);
        Vector3 b = data.route.Count > 0 ? Position(data.route[0]) : a;
        Vector3 edge = b - a;
        float t = edge.sqrMagnitude > 0 ? Mathf.Clamp01(Vector3.Dot(data.shipPosition - a, edge) / edge.sqrMagnitude) : 0;
        if (!((data.shipPosition - (a + edge * t)).sqrMagnitude <= 0.01f))
            throw new InvalidDataException("Ship position is outside saved route.");
        if (settlement != null && !settlement.ValidateState(data.settlement, last))
            throw new InvalidDataException("Invalid settlement state.");
        return true;
    }

    internal void NewVoyage()
    {

        try
        {
            string suffix = "." + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff") + ".archive";
            if (File.Exists(SavePath)) File.Copy(SavePath, SavePath + suffix);
            if (File.Exists(SavePath + ".bak")) File.Copy(SavePath + ".bak", SavePath + ".bak" + suffix);
        }
        catch (Exception e) { Debug.LogError(e.Message); status = "Could not archive old save"; return; }
        world.BeginArchipelago(world.RollCampaignSeed());
        SetUpFog();
        if (settlement != null) settlement.ResetForWorld();
        route.Clear();
        explored.Clear();
        currentCell = Id(world.SpawnCell.x, world.SpawnCell.y);
        ship.position = Position(currentCell);
        allowSaving = true;
        saveTimer = 0f;
        Reveal();
        RefreshMap();
        cameraRig?.StartSailingView(ship, world);
        Save();
    }

    private void OnApplicationPause(bool paused) { if (paused) Save(); }
    private void OnApplicationQuit() { Save(); }
    private void OnDestroy()
    {
        if (minimap != null) Destroy(minimap);
        DestroyFog();
    }
}
