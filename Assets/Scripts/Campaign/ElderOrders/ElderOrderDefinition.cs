using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Archipelago/Поручения/Поручение старейшины", fileName = "ElderOrder")]
public sealed class ElderOrderDefinition : ScriptableObject
{
    internal enum Resource { Logs, Fish, Boards, Flax, Rope, Canvas, Resin, Stone }
    internal enum Quantity { Fixed, SupperOrderFish, NetsOrderFish, FirewoodOrderLogs, PlanksOrderBoards, SailclothOrderCloth }
    internal enum Condition { Always, Settled, MillBuilt, FlaxYardBuilt, CanvasAvailable }
    internal enum Supply { None, ForestOrQueuedLogs, ForestOrMillStock }
    internal enum Reward { Worker, None }
    internal enum Delivery { SpendResources, CheckStockOnly }

    [Serializable]
    internal struct Requirement
    {
        [SerializeField, Tooltip("Что должно быть на складе при сдаче поручения.")]
        private Resource resource;
        [SerializeField, Min(1), Tooltip("Сколько единиц требуется, если источник количества — Fixed.")]
        private int amount;
        [SerializeField, Tooltip("Fixed берёт число из этого ассета. Остальные варианты нужны для совместимости со старыми ценами GameBalance.")]
        private Quantity quantitySource;

        internal Resource Kind => resource;
        internal int Amount => amount;
        internal Quantity Source => quantitySource;
    }

    [SerializeField, Min(1), Tooltip("Уникальный постоянный номер. Уже выпущенный номер нельзя менять или использовать повторно.")]
    private int id;
    [SerializeField, Tooltip("Заголовок поручения в окне старейшины.")]
    private string title;
    [SerializeField, TextArea(2, 4), Tooltip("Просьба старейшины над списком запасов. Пустое поле оставляет только требования и награду.")]
    private string request;
    [SerializeField, Tooltip("Заявки на склад. Один и тот же ресурс указывается только один раз.")]
    private Requirement[] requirements = Array.Empty<Requirement>();
    [SerializeField, Tooltip("Когда поручение попадает в ежедневный выбор.")]
    private Condition appearance;
    [SerializeField, Tooltip("Дополнительное условие для старых поручений: нужный запас уже есть или его можно получить. None оставляет только Appearance.")]
    private Supply additionalSupply;
    [SerializeField, Tooltip("Worker добавляет одного работника в очередь на заселение. None отключает награду.")]
    private Reward reward;
    [SerializeField, Tooltip("Spend Resources списывает запасы. Check Stock Only проверяет запас и оставляет его на складе.")]
    private Delivery delivery;

    internal int Id => id;
    internal string Title => title;
    internal string Request => request;
    internal Requirement[] Requirements => requirements;
    internal Condition Appearance => appearance;
    internal Supply AdditionalSupply => additionalSupply;
    internal Reward Grant => reward;
    internal Delivery Completion => delivery;
}
