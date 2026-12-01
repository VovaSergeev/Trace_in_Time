using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif


public class IslandSettlement : MonoBehaviour
{
    public GameObject[] buildPrefabs = new GameObject[0];
    public string[] buildNames = { "Дом", "Ферма", "Башня", "Дерево" };
    [Serializable] public class PlacedObject
    {
        public int cell;
        public string prefab;
        public int rotation;
    }
    [Serializable] public class State
    {
        public List<PlacedObject> buildings = new List<PlacedObject>();
        public int islandCell = -1, shoreCell = -1, dockCell = -1, pendingLand = -1;
        public Vector3 cameraFocus;
        public List<int> clearedCells = new List<int>();
    }
    public enum Tool { Select, Build, Remove }
    public Tool CurrentTool { get; private set; }
    [Header("Island mode text")]
    [TextArea(2, 4)] public string islandEnterText = "Остров доступен. Перемещайте камеру мышью и выбирайте гексы";
    [TextArea(2, 4)] public string islandExitText = "Камера следует за кораблём. Выберите воду или другой остров";
    [Tooltip("Reference to the TMP text element that should display the current island/ship status.")]
    public TMPro.TextMeshProUGUI statusText;
    [SerializeField, Tooltip("Обычный плейсхолдер для сюжетных построек без назначенной модели.")]
    private GameObject storyHousePlaceholder;
    [SerializeField, Tooltip("Использовать высоту модели дома из префаба, сохраняя её смещение относительно клетки.")]
    private bool useAuthoredHousePivot;
    [SerializeField] private string[] buildKeys = Array.Empty<string>();
    public bool IsAshore => islandCell >= 0;
    internal int PlayerCell => islandCell;
    internal bool OwnsLand(int cell) => IsAshore && (World.IslandId(islandCell) >= 0
        ? World.IslandId(cell) == World.IslandId(islandCell) : island.Contains(cell));
    public int SelectedCell { get; private set; } = -1;
    public int HoveredCell { get; private set; } = -1;
    public int BuildingCount => placed.Count;
    private string message = "Выберите берег — корабль подойдёт для высадки";
    public string Message
    {
        get => message;
        private set
        {
            if (message == value) return;
            message = value;
            if (statusText != null) statusText.text = value;
            InteractionFeedback?.Invoke(value);
        }
    }
    private IslandVoyage voyage;
    private HexWorldGenerator World => voyage.World;
    private HexNatureLayer Nature => World.GetComponent<HexNatureLayer>();
    private readonly Dictionary<int, PlacedObject> placed = new Dictionary<int, PlacedObject>();
    private readonly Dictionary<int, GameObject> instances = new Dictionary<int, GameObject>();
    private readonly HashSet<int> island = new HashSet<int>();
    private int islandCell = -1, shoreCell = -1, dockCell = -1, pendingLand = -1;
    private int prefabIndex, rotation;
    [Header("Scene indicators")]
    [SerializeField] private Transform layer;
    [SerializeField] private LineRenderer hoverOutline, selectionOutline;
    private GameObject ghost;
    private Material ghostMaterial;
    [SerializeField] private IslandSettlementView settlementView;
    private Vector2 rightPressPosition;
    private bool rightGestureMoved;
    [SerializeField] private VoyageCamera cameraRig;
    private bool inTransition => cameraRig != null && cameraRig.IsChangingScale;

    private void Awake()
    {
        voyage = GetComponent<IslandVoyage>();
        if (cameraRig == null && voyage.WorldCamera != null) cameraRig = voyage.WorldCamera.GetComponent<VoyageCamera>();
    }
    private void Start() { EnsureRuntime(); }
    private void EnsureRuntime()
    {
        if (voyage == null) voyage = GetComponent<IslandVoyage>();
        if (ghostMaterial == null) ghostMaterial = new Material(Shader.Find("Sprites/Default"));
    }

    private void Outline(LineRenderer line, int cell)
    {
        if (line == null) return;
        line.gameObject.SetActive(cell >= 0);
        if (cell < 0) return;
        float width = ReferenceEquals(line, hoverOutline) ? 0.06f : 0.045f;
        line.startWidth = line.endWidth = width * World.HexSize;
        Vector3 p = World.CellPosition(cell) + Vector3.up * 0.025f;
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f;
            line.SetPosition(i, p + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * World.HexSize * 0.97f);
        }
    }
    public bool BlocksPointer(Vector2 screenPoint) => isActiveAndEnabled && voyage != null &&
        !voyage.IsMapOpen && (IsAshore || HasPendingLanding) &&
        settlementView != null && settlementView.Contains(screenPoint);

    private Vector2 IslandCenter()
    {
        Vector2 center = Vector2.zero;
        foreach (int cell in island)
        {
            Vector3 pos = World.CellPosition(cell);
            center += new Vector2(pos.x, pos.z);
        }
        return island.Count > 0 ? center / island.Count : Vector2.zero;
    }
    private float IslandRadius(Vector2 center)
    {
        float radius = 0f;
        foreach (int cell in island)
        {
            Vector3 pos = World.CellPosition(cell);
            float d = (new Vector2(pos.x, pos.z) - center).magnitude;
            radius = Mathf.Max(radius, d);
        }
        return radius;
    }
    public Vector3 ClampToIsland(Vector3 point, float padding = 1.5f)
    {
        if (!IsAshore || island.Count == 0) return point;
        Vector2 center = IslandCenter();
        Vector2 target = new Vector2(point.x, point.z);
        Vector2 offset = target - center;
        float limit = IslandRadius(center) + padding;
        if (offset.sqrMagnitude <= limit * limit) return point;
        if (offset.sqrMagnitude > 0.0001f)
            target = center + offset.normalized * limit;
        else
            target = center;
        return new Vector3(target.x, point.y, target.y);
    }
    public void ClearHover()
    {
        HoveredCell = -1;
        if (hoverOutline != null) hoverOutline.gameObject.SetActive(false);
        if (ghost != null) ghost.SetActive(false);
    }
    internal void ShowHover(int cell)
    {
        if (cell < 0) { ClearHover(); return; }
        EnsureRuntime();
        HoveredCell = cell;
        Outline(hoverOutline, cell);
    }

    public void HandlePointer(int cell, bool clicked)
    {
        if (IsAshore && !OwnsLand(cell))
        {
            ClearHover();
            if (clicked)
                Message = !World.IsLand(cell) ? "Для плавания нажмите «К кораблю»"
                    : voyage.CanLandOn(cell) ? "Этот остров нужно посетить на корабле" : LandingUnavailable;
            return;
        }
        ShowHover(cell);
        if (CurrentTool == Tool.Build && IsAshore && buildPrefabs.Length > 0)
        {
            if (ghost == null) ghost = MakeObject(prefabIndex, true);
            if (ghost != null)
            {
                ghost.SetActive(true);
                ghost.transform.position = World.CellPosition(cell) + Vector3.up * 0.018f;
                ghost.transform.rotation = Quaternion.Euler(0, rotation * 60, 0);
                ghostMaterial.color = CanBuild(cell) ? new Color(0.15f, 1f, 0.65f, 0.5f) : new Color(1f, 0.25f, 0.2f, 0.5f);
            }
        }
        else if (ghost != null) ghost.SetActive(false);
        if (!clicked) return;
        SelectedCell = cell;
        if (IsAshore && !voyage.IsLandRevealed(cell))
        {
            voyage.ExploreIslandCell(cell, World.IslandId(islandCell));
            Message = voyage.IsLandRevealed(cell) ? "Окрестности разведаны" : "Сначала исследуйте соседние клетки";
            return;
        }
        Outline(selectionOutline, cell);
        if (IsAshore) MovePlayerAnchor(cell);
        if (CurrentTool == Tool.Build) { TryPlace(cell, prefabIndex, rotation); return; }
        if (CurrentTool == Tool.Remove) { RemoveAt(cell); return; }
        if (!World.IsLand(cell))
        {
            if (IsAshore) Message = "Для плавания нажмите «К кораблю»";
            else
            {
                pendingLand = -1;
                if (voyage.SailTo(cell)) Message = "Корабль идёт по курсу";
            }
            return;
        }
        if (!IsAshore) RequestLanding(cell);
        else if (placed.ContainsKey(cell)) Message = "Клетка занята: " + DisplayName(placed[cell].prefab);
        else Message = "Клетка свободна. Выберите объект для строительства";
    }
    public bool RequestLanding(int target)
    {
        EnsureRuntime();
        if (IsAshore || !World.IsLand(target)) return false;
        if (!voyage.CanLandOn(target))
        {
            Message = LandingUnavailable;
            return false;
        }
        int targetId = World.IslandId(target);
        IEnumerable<int> coastCells = targetId >= 0 ? World.Islands[targetId].Coast : World.LandRegion(target);
        int[] distances = new int[World.Width * World.Height];
        for (int i = 0; i < distances.Length; i++) distances[i] = -1;
        int start = voyage.NavigationStart;
        var queue = new Queue<int>();
        queue.Enqueue(start); distances[start] = 0;
        while (queue.Count > 0)
        {
            int cell = queue.Dequeue();
            foreach (int next in World.Neighbors(cell))
                if (!World.IsLand(next) && distances[next] < 0)
                { distances[next] = distances[cell] + 1; queue.Enqueue(next); }
        }
        int coast = -1, water = -1;
        float best = float.PositiveInfinity;
        foreach (int land in coastCells)
            foreach (int neighbor in World.Neighbors(land))
                if (!World.IsLand(neighbor) && distances[neighbor] >= 0)
                {
                    float score = (World.CellPosition(land) - World.CellPosition(target)).magnitude * 2f
                        + distances[neighbor] * World.HexSize;
                    if (score < best) { best = score; coast = land; water = neighbor; }
                }
        if (coast < 0 || !voyage.SailTo(water))
        { Message = "К этому берегу нет морского пути"; return false; }
        pendingLand = coast;
        dockCell = water;
        Message = LandingMessage;
        return true;
    }
    private const string LandingMessage = "Корабль идёт к берегу. Затем откроется управление островом";
    private const string LandingUnavailable = "Высадка на этот остров недоступна в демо";

    public void StartTransitionToIsland(int cell)
    {
        if (inTransition || IsAshore || voyage.IsSailing || !World.IsLand(cell)) return;
        if (!voyage.CanLandOn(cell))
        {
            pendingLand = -1;
            Message = LandingUnavailable;
            return;
        }

        if (!System.Linq.Enumerable.Contains(World.Neighbors(cell), voyage.CurrentCell)) return;
        Disembark(cell);
    }

    internal event Action<int> Landed;
    internal event Action Boarded;
    internal event Action<string> InteractionFeedback;

    internal void SetPlayerAnchor(int cell, int dock)
    {
        islandCell = shoreCell = cell;
        dockCell = dock;
        pendingLand = -1;
        island.Clear();
        island.UnionWith(World.LandRegion(cell));
    }

    internal void MovePlayerAnchor(int cell)
    {
        if (OwnsLand(cell)) islandCell = cell;
    }

    private void Disembark(int cell)
    {
        SetPlayerAnchor(cell, dockCell);
        if (cameraRig != null)
        {
            Vector3 center = World.CellPosition(cell);
            var bounds = new Bounds(center, Vector3.zero);
            foreach (int land in island) bounds.Encapsulate(World.CellPosition(land));
            int id = World.IslandId(cell);
            Vector3 inland = id >= 0 ? World.CellPosition(World.Islands[id].CenterCell) - center : bounds.center - center;
            cameraRig.FrameShore(bounds, center, inland, World.HexSize);
        }
        voyage.VisitIsland(cell, placed.ContainsKey(cell));
        voyage.RevealAround(World.CellPosition(cell));
        Message = islandEnterText;
        Landed?.Invoke(cell);
    }
    private void Update()
    {
        if (voyage == null || !voyage.IsReady || layer == null) return;
        if (inTransition) return;
        if (pendingLand >= 0 && !voyage.IsSailing && voyage.CurrentCell == dockCell)
        {
            StartTransitionToIsland(pendingLand);
            return;
        }
        if (voyage.BlocksWorldInput) return;
        bool cancel = false;
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
            cancel |= RightGestureIsClick(Mouse.current.position.ReadValue(), Mouse.current.rightButton.wasPressedThisFrame,
                Mouse.current.rightButton.isPressed, Mouse.current.rightButton.wasReleasedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
        cancel |= RightGestureIsClick(Input.mousePosition, Input.GetMouseButtonDown(1), Input.GetMouseButton(1), Input.GetMouseButtonUp(1));
#endif
        if (cancel) { CurrentTool = Tool.Select; pendingLand = -1; ClearHover(); }
    }
    public bool RightGestureIsClick(Vector2 pointer, bool pressed, bool held, bool released)
    {
        if (pressed) { rightPressPosition = pointer; rightGestureMoved = false; }
        if ((held || released) && (pointer - rightPressPosition).sqrMagnitude > 36f) rightGestureMoved = true;
        return released && !rightGestureMoved;
    }

    public void BoardShip()
    {
        if (!IsAshore || inTransition) return;
        Message = islandExitText;
        BoardShipImmediate();
    }

    private void BoardShipImmediate()
    {
        islandCell = -1;
        CurrentTool = Tool.Select;
        voyage.ShowSailingView(cameraRig);
        ClearHover();
        Message = islandExitText;
        Boarded?.Invoke();
    }
    public bool CanBuild(int cell) => OwnsLand(cell) && voyage.IsLandRevealed(cell) && !World.IsMountain(cell) && !placed.ContainsKey(cell);
    public bool TryPlace(int cell, int index, int turns = 0)
    {
        EnsureRuntime();
        if (index < 0 || index >= buildPrefabs.Length || buildPrefabs[index] == null) return false;
        if (!CanBuild(cell)) { Message = World.IsMountain(cell) ? "Горный участок: здесь нельзя строить" : "Нужен свободный гекс на выбранном острове"; AudioManager.ConstructionFailed(); return false; }
        placed[cell] = new PlacedObject { cell = cell, prefab = BuildingKey(index), rotation = ((turns % 6) + 6) % 6 };
        var go = MakeObject(index, false);
        go.transform.position = World.CellPosition(cell) + Vector3.up * 0.015f;
        go.transform.rotation = Quaternion.Euler(0, placed[cell].rotation * 60, 0);
        instances[cell] = go;
        if (Nature != null) Nature.ClearForBuilding(cell);
        Message = "Поставлено: " + DisplayName(placed[cell].prefab);
        AudioManager.Construction();
        return true;
    }
    public bool RemoveAt(int cell)
    {
        if (!OwnsLand(cell) || !placed.Remove(cell)) return false;
        if (instances.TryGetValue(cell, out GameObject go)) { go.SetActive(false); Destroy(go); instances.Remove(cell); }
        Message = "Объект убран"; AudioManager.Removal(); return true;
    }
    public GameObject StoryModel(int index, int cell, bool preview)
    {
        EnsureRuntime();
        var model = index == 0 && storyHousePlaceholder != null
            ? MakeObject(storyHousePlaceholder, preview) : MakeObject(index, preview);
        if (model == null) return null;
        model.transform.position = World.CellPosition(cell) + Vector3.up * 0.015f;
        if (!preview && Nature != null) Nature.ClearForBuilding(cell);
        return model;
    }

    private GameObject MakeObject(int index, bool preview)
    {
        if (index < 0 || index >= buildPrefabs.Length || buildPrefabs[index] == null) return null;
        bool usePrefabPivot = useAuthoredHousePivot && BuildingKey(index) == "house";
        return MakeObject(buildPrefabs[index], preview, usePrefabPivot);
    }

    private GameObject MakeObject(GameObject prefab, bool preview, bool usePrefabPivot = false)
    {
        if (prefab == null) return null;
        var root = new GameObject(preview ? "Placement preview" : prefab.name);
        root.transform.SetParent(layer, false);
        var model = Instantiate(prefab, root.transform);
        foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>()) behaviour.enabled = false;
        foreach (var collider in model.GetComponentsInChildren<Collider>()) collider.enabled = false;
        var renderers = model.GetComponentsInChildren<Renderer>();
        if (usePrefabPivot) root.transform.localScale = Vector3.one * World.HexSize;
        else if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            float scale = Mathf.Min(World.HexSize * 1.35f / Mathf.Max(bounds.size.x, bounds.size.z, 0.001f),
                World.HexSize * 1.65f / Mathf.Max(bounds.size.y, 0.001f));
            model.transform.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            root.transform.localScale = Vector3.one * scale;
        }
        if (preview)
            foreach (var renderer in renderers)
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = ghostMaterial;
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        return root;
    }
    private string DisplayName(string prefab)
    {
        for (int i = 0; i < buildPrefabs.Length; i++)
            if (buildPrefabs[i] != null && BuildingKey(i) == prefab)
                return i < buildNames.Length ? buildNames[i] : prefab;
        return prefab;
    }
    internal void OnVoyageDestinationChanged(int destination)
    {
        if (pendingLand >= 0 && destination != dockCell) pendingLand = -1;
    }

    public State CaptureState() => new State { buildings = new List<PlacedObject>(placed.Values), islandCell = islandCell,
        shoreCell = shoreCell, dockCell = dockCell, pendingLand = pendingLand,
        cameraFocus = cameraRig?.FocusPoint ?? Vector3.zero,
        clearedCells = Nature != null ? Nature.ClearedCells() : new List<int>() };
    private string BuildingKey(int index) => index < buildKeys.Length && !string.IsNullOrWhiteSpace(buildKeys[index])
        ? buildKeys[index] : buildPrefabs[index].name;

    private int FindBuilding(string key)
    {
        for (int i = 0; i < buildPrefabs.Length; i++)
            if (buildPrefabs[i] != null && BuildingKey(i) == key) return i;
        return -1;
    }

    public bool ValidateState(State state, int destination)
    {
        if (state == null) return true;
        if (state.buildings == null || state.buildings.Count > World.Width * World.Height
            || !GameSaveStorage.IsFinite(state.cameraFocus)) return false;
        if (state.clearedCells != null) foreach (int cell in state.clearedCells) if (!World.IsLand(cell)) return false;
        var seen = new HashSet<int>();
        foreach (var item in state.buildings)
        {
            if (item == null || !World.IsLand(item.cell) || !seen.Add(item.cell)
                || item.rotation < 0 || item.rotation > 5) return false;
            if (FindBuilding(item.prefab) < 0) return false;
        }
        if (state.pendingLand != -1)
        {
            if (state.islandCell != -1 || state.dockCell != destination || !World.IsLand(state.pendingLand))
                return false;
            foreach (int neighbor in World.Neighbors(state.pendingLand))
                if (neighbor == destination) return !World.IsLand(destination);
            return false;
        }
        if (state.islandCell < 0) return state.islandCell == -1;
        if (!World.IsLand(state.islandCell) || !World.IsLand(state.shoreCell)
            || state.dockCell < 0 || state.dockCell >= World.Width * World.Height || World.IsLand(state.dockCell)) return false;
        return state.dockCell == destination && World.IslandId(state.shoreCell) == World.IslandId(state.islandCell);
    }
    public void RestoreState(State state)
    {
        ResetForWorld();
        if (state == null) return;
        foreach (var item in state.buildings)
        {
            int index = FindBuilding(item.prefab);
            var go = MakeObject(index, false);
            go.transform.position = World.CellPosition(item.cell) + Vector3.up * 0.015f;
            go.transform.rotation = Quaternion.Euler(0, item.rotation * 60, 0);
            placed[item.cell] = item; instances[item.cell] = go;
        }
        if (Nature != null)
        {
            var cleared = new HashSet<int>(state.clearedCells ?? new List<int>());
            foreach (var item in state.buildings) cleared.Add(item.cell);
            Nature.SetCleared(cleared);
        }
        dockCell = state.dockCell;
        pendingLand = state.pendingLand >= 0 && voyage.CanLandOn(state.pendingLand) ? state.pendingLand : -1;
        if (pendingLand >= 0) Message = LandingMessage;
        if (state.islandCell >= 0 && voyage.CanLandOn(state.islandCell))
        {
            Disembark(state.shoreCell);
            islandCell = state.islandCell;
            cameraRig?.FocusAt(state.cameraFocus);
        }
    }
    public void ResetForWorld()
    {
        EnsureRuntime();
        foreach (var go in instances.Values) if (go != null) { go.SetActive(false); Destroy(go); }
        placed.Clear(); instances.Clear(); island.Clear();
        if (Nature != null) Nature.SetCleared(null);
        islandCell = shoreCell = dockCell = pendingLand = -1;
        SelectedCell = HoveredCell = -1; CurrentTool = Tool.Select;
        if (ghost != null) { ghost.SetActive(false); Destroy(ghost); ghost = null; }
        Outline(hoverOutline, -1); Outline(selectionOutline, -1);
        voyage.ShowSailingView(cameraRig);
        Message = "Выберите берег — корабль подойдёт для высадки";
    }
    internal bool HasPendingLanding => pendingLand >= 0;
    internal bool IsTransitioning => inTransition;
    internal int SelectedBuildPrefab => prefabIndex;
    internal void CancelLanding() => pendingLand = -1;
    internal void SelectTool(Tool tool)
    {
        if (IsAshore || tool == Tool.Select) CurrentTool = tool;
    }
    internal void RotateBuilding() => rotation = (rotation + 1) % 6;

    internal void SelectBuilding(int index)
    {
        if (!IsAshore) return;
        if (index < 0 || index >= buildPrefabs.Length || buildPrefabs[index] == null) return;
        prefabIndex = index;
        CurrentTool = Tool.Build;
        if (ghost != null)
        {
            Destroy(ghost);
            ghost = null;
        }
    }

    private void OnDestroy()
    {
        if (ghostMaterial != null) Destroy(ghostMaterial);
    }
}