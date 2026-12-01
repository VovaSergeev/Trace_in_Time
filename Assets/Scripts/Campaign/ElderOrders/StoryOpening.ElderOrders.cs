using System;
using System.Linq;
using UnityEngine;
using static ElderOrderDefinition;
using static StoryProgress;

public sealed partial class StoryOpening
{
    [SerializeField, Tooltip("Каталог ежедневных поручений старейшины. Порядок записей влияет на выбор по сиду.")]
    private ElderOrderCatalog elderOrderCatalog;
    private ElderOrders elderOrders;

    private ElderOrders DailyOrders => elderOrders ??= LoadDailyOrders();

    private ElderOrders LoadDailyOrders()
    {
        if (elderOrderCatalog == null)
            Debug.LogWarning("[ElderOrders] Каталог поручений не назначен в сцене.", this);
        var definitions = elderOrderCatalog != null ? elderOrderCatalog.Orders : Array.Empty<ElderOrderDefinition>();
        return new ElderOrders(definitions, OrderBalanceAmount, message => Debug.LogWarning(message, this));
    }

    private int OrderBalanceAmount(Quantity source) => source switch
    {
        Quantity.SupperOrderFish => Balance.SupperOrderFish,
        Quantity.NetsOrderFish => Balance.NetsOrderFish,
        Quantity.FirewoodOrderLogs => Balance.FirewoodOrderLogs,
        Quantity.PlanksOrderBoards => Balance.PlanksOrderBoards,
        Quantity.SailclothOrderCloth => Balance.SailclothOrderCloth,
        _ => throw new ArgumentOutOfRangeException(nameof(source))
    };

    private static Cargo OrderCargo(Resource resource) => resource switch
    {
        Resource.Logs => Cargo.Logs,
        Resource.Fish => Cargo.Fish,
        Resource.Boards => Cargo.Boards,
        Resource.Flax => Cargo.Flax,
        Resource.Rope => Cargo.Rope,
        Resource.Canvas => Cargo.Canvas,
        Resource.Resin => Cargo.Resin,
        Resource.Stone => Cargo.Stone,
        _ => throw new ArgumentOutOfRangeException(nameof(resource))
    };

    private int OrderStock(Resource resource) => StockBalance(OrderCargo(resource));

    private static ElderOrders.State OrderState(ShoreState state) =>
        new(state.dailyOrder, state.offerDay, state.completedQuestDay, state.orderAccepted);

    private void ApplyOrderState(ElderOrders.State state)
    {
        Shore.dailyOrder = state.Id;
        Shore.offerDay = state.OfferDay;
        Shore.completedQuestDay = state.CompletedDay;
        Shore.orderAccepted = state.Accepted;
    }

    private bool OrderHasRoom => PromisedPlaces < FirstIslandWorkerLimit;

    private bool ValidDailyOrder(ShoreState state) =>
        DailyOrders.IsValid(OrderState(state)) && state.questRecruits >= 0 && state.waitingRecruits >= 0 &&
        (long)state.questRecruits + state.waitingRecruits <= FirstIslandWorkerLimit - Balance.InitialResidents &&
        state.offerDay >= 0 && state.offerDay <= CampaignDays &&
        state.completedQuestDay >= 0 && state.completedQuestDay <= CampaignDays;

    private void RefreshDailyOrder()
    {
        var current = OrderState(Shore);
        bool settled = Shore.step == ShoreStep.Settled;
        bool forest = (settled || Shore.hasMill) && distance.Keys.Any(AvailableForest);
        var context = new ElderOrders.DayContext(progress.day, world.Seed, OrderHasRoom, settled, Shore.hasMill,
            Shore.flaxSite > 0, forest || Shore.woodQueue.Count > 0, forest || progress.wood >= MillLogReserve + MillInput,
            HasCraftWorkshop && (Shore.flaxSite > 0 || Shore.flax >= Balance.CraftFlaxPerItem * Balance.CanvasBatch));
        ApplyOrderState(DailyOrders.Refresh(current, context, OrderStock));
    }

    private void ShowDailyOrder()
    {
        modal = true;
        worldClick.Cancel();
        var page = Dialogues.Get("elder.daily");
        string waiting = Shore.waitingRecruits > 0
            ? StoryDialogueData.Fill(page.Answer("1"), ("waitingRecruits", Shore.waitingRecruits), ("beds", Beds), ("residents", Residents), ("food", progress.food))
            : "";
        var state = OrderState(Shore);
        bool room = OrderHasRoom;
        if (!room || state.CompletedDay == progress.day || !DailyOrders.TryGet(state.Id, out var request))
        {
            string status = !room
                ? StoryDialogueData.Fill(page.Answer("2"), ("firstIslandWorkerLimit", FirstIslandWorkerLimit))
                : page.Answer("3");
            panel.Show(page.Answer("4"), status + waiting, true);
        }
        else
        {
            string message = string.IsNullOrWhiteSpace(request.Request) ? "" : request.Request + "\n\n";
            foreach (var cost in request.Costs)
                message += StoryDialogueData.Fill(page.Answer("5"), ("resource", CargoNames[(int)OrderCargo(cost.Resource)]),
                    ("cargo", OrderStock(cost.Resource)), ("count", cost.Amount));
            if (request.Reward == Reward.Worker) message += page.Answer("6");
            panel.Show(request.Title, message + waiting, true);
            if (state.Accepted)
                panel.Action(page.Answer("7"), DeliverDailyOrder).interactable = DailyOrders.CanDeliver(state, progress.day, room, OrderStock);
            else
                panel.Action(page.Answer("8"), AcceptDailyOrder);
        }
        panel.ElderPortrait();
        panel.Action(page.Answer("9"), ShowShore);
    }

    private void AcceptDailyOrder()
    {
        if (!DailyOrders.TryAccept(OrderState(Shore), progress.day, OrderHasRoom, out var accepted)) return;
        ApplyOrderState(accepted);
        AudioManager.QuestReceived();
        Save();
        ShowDailyOrder();
    }

    private void DeliverDailyOrder()
    {
        if (!DailyOrders.TryDeliver(OrderState(Shore), progress.day, OrderHasRoom, OrderStock, out var completed, out var order)) return;


        if (order.Delivery == Delivery.SpendResources)
            foreach (var cost in order.Costs)
                StockBalance(OrderCargo(cost.Resource)) -= cost.Amount;
        ApplyOrderState(completed);
        if (order.Reward == Reward.Worker) Shore.waitingRecruits++;
        AudioManager.QuestCompleted();
        AdmitWaitingRecruits();
        Save();
        ShowDailyOrder();
    }
}
