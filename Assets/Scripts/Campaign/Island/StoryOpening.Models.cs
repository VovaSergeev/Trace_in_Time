using UnityEngine;

public sealed partial class StoryOpening
{
    [Header("Префабы · постройки")]
    [SerializeField, Tooltip("Порт целиком. Локальная ось +Z направлена к воде, основание модели на Y = 0.")]
    private GameObject portModel;
    [SerializeField, Tooltip("Рабочая рыбацкая верфь на прибрежной клетке.")]
    private GameObject fisheryWorksModel;
    [SerializeField, Tooltip("Склад целиком, включая стены, крышу и ящики, если они нужны.")]
    private GameObject warehouseModel;
    [SerializeField, Tooltip("Объект костра, размещённый в сцене.")]
    private Transform campfireScene;
    [SerializeField, Min(.1f), Tooltip("Размер костра относительно гекса.")]
    private float campfireFootprint = .78f;
    [SerializeField, Min(0f), Tooltip("Множитель света костра на земле и объектах ночью.")]
    private float campfireBrightness = 1.6f;
    [SerializeField, Tooltip("Рынок целиком, включая навес и прилавок.")]
    private GameObject marketModel;
    [SerializeField, Tooltip("Машина времени на сюжетной площадке. При пустом поле используется прежний каменный круг.")]
    private GameObject timeMachineModel;
    [SerializeField, Tooltip("Дом, строящийся в кампании.")]
    private GameObject settlementHouseModel;
    [SerializeField, Tooltip("Дом старейшины в поселении.")]
    private GameObject elderHouseModel;
    [SerializeField, Tooltip("Обычный дом племени в старых сохранениях.")]
    private GameObject villageHouseModel;
    [SerializeField, Tooltip("Дом народа Камышей.")]
    private GameObject reedHouseModel;
    [SerializeField, Tooltip("Дом народа Дубов.")]
    private GameObject oakHouseModel;
    [SerializeField, Tooltip("Лагерь на поляне.")]
    private GameObject campModel;
    [SerializeField, Tooltip("Мастерская на поляне.")]
    private GameObject workshopModel;
    [SerializeField, Tooltip("Мастерская поселения, включая наковальню.")]
    private GameObject craftWorkshopModel;
    [SerializeField, Tooltip("Пильня для изготовления досок из брёвен.")]
    private GameObject sawmillModel;
    [SerializeField, Tooltip("Лесопилка для рубки леса в радиусе.")] private GameObject loggingCampModel;
    [SerializeField, Tooltip("Постройка лесозаготовки у рощи.")]
    private GameObject loggingModel;
    [SerializeField, Tooltip("Ферма в старом режиме поселения.")]
    private GameObject farmModel;
    [SerializeField, Tooltip("Льняной двор целиком.")]
    private GameObject flaxYardModel;
    [SerializeField, Tooltip("Настил и постройки каменоломни целиком.")]
    private GameObject quarryModel;
    [SerializeField, Tooltip("Деревенский причал до ремонта.")]
    private GameObject damagedDockModel;
    [SerializeField, Tooltip("Деревенский причал после ремонта.")]
    private GameObject repairedDockModel;

    [Header("Префабы · транспорт")]
    [SerializeField, Tooltip("Модель груза на маршруте доставки.")]
    private GameObject cargoModel;

    [Header("Префабы · верфь")]
    [SerializeField, Tooltip("Верфь до ремонта. Для сценового причала местная +Z смотрит в море, центр XZ на клетке, ватерлиния на Y = 0.")]
    private GameObject damagedYardModel;
    [SerializeField, Min(.1f), Tooltip("Ширина сломанного причала по самой длинной стороне, в долях размера гекса.")]
    private float damagedYardFootprint = 1.65f;
    [SerializeField, Tooltip("Верфь до первого заказа.")]
    private GameObject emptyYardModel;
    [SerializeField, Tooltip("Верфь с готовым стапелем.")]
    private GameObject slipwayModel;
    [SerializeField, Tooltip("Верфь с корпусом судна.")]
    private GameObject hullYardModel;
    [SerializeField, Tooltip("Верфь с мачтой и парусом.")]
    private GameObject riggedYardModel;
    [SerializeField, Tooltip("Верфь после смоления.")]
    private GameObject sealedYardModel;
    [SerializeField, Tooltip("Вид верфи после спуска. Основной корабль берётся из IslandVoyage.")]
    private GameObject launchedYardModel;

    [Header("Префабы · окружение")]
    [SerializeField, Tooltip("Модель рощи в старом режиме поселения.")]
    private GameObject groveModel;
    [SerializeField, Tooltip("Ягодный куст.")]
    private GameObject berryBushModel;
    [SerializeField, Tooltip("Отдельная модель ягод. Игра скрывает её после сбора.")]
    private GameObject berriesModel;
    [SerializeField, Tooltip("Эффект дыма над поселением целиком.")]
    private GameObject villageSmokeModel;
    [SerializeField, Tooltip("Пень на месте добычи смолы.")]
    private GameObject resinStumpModel;
    [SerializeField, Tooltip("Отдельный видимый запас смолы.")]
    private GameObject resinModel;
    [SerializeField, Tooltip("Дощатый настил на клетке целиком. Локальная ось +Z направлена к складу.")]
    private GameObject plankPathModel;

    private Transform CreateCampaignVisual(GameObject prefab, string label, int cell)
    {
        if (prefab == null) return null;

        if (TakeLandmark(label + " (модель)", cell, out var placed))
        {
            placed.localScale *= world.HexSize;
            return placed;
        }
        if (IsFixedModel(label)) return null;

        var instance = Instantiate(prefab, transform, false);
        instance.name = label;
        Transform model = instance.transform;
        model.localScale *= world.HexSize;
        model.position = world.CellPosition(cell);
        foreach (var collider in instance.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        TrackLandmark(instance, cell);
        return model;
    }

    private static bool TryGetModelBounds(Transform model, out Bounds bounds)
    {
        bounds = default;
        if (model == null) return false;
        bool found = false;
        foreach (var part in model.GetComponentsInChildren<Renderer>(true))
        {
            if (!part.enabled) continue;
            if (found) bounds.Encapsulate(part.bounds);
            else bounds = part.bounds;
            found = true;
        }
        return found;
    }

    private GameObject CreateCampaignBuilding(GameObject prefab, int fallbackIndex, string label, int cell, bool ghost = false)
    {
        var model = CreateCampaignVisual(prefab, label, cell);
        if (model == null)
        {
            var fallback = settlement != null ? settlement.StoryModel(fallbackIndex, cell, ghost) : null;
            if (fallback != null && !ghost) TrackRemovableVisual(fallback,cell,label);
            return fallback;
        }

        if (!ghost)
            world.GetComponent<HexNatureLayer>()?.ClearForBuilding(cell);
        return model.gameObject;
    }

    private GameObject PlacementModel(Building building) => building switch
    {
        Building.Port => portModel,
        Building.FisheryWorks => fisheryWorksModel,
        Building.House => settlementHouseModel,
        Building.Mill => sawmillModel,
        Building.LoggingCamp => loggingCampModel,
        Building.CraftWorkshop => craftWorkshopModel,
        Building.Planks => plankPathModel,
        Building.Warehouse => warehouseModel,
        Building.Flax => flaxYardModel,
        Building.Quarry => quarryModel,
        _ => null
    };
}
