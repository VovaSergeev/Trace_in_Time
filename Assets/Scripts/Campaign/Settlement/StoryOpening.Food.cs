using System.Linq;
using UnityEngine;
using static StoryProgress;

public sealed partial class StoryOpening
{
    int fishingSite = -1, farmSite = -1;
    Transform fishingPier;

    void LocateFoodSites(bool singleTribe = false)
    {
        if (singleTribe)
        {
            fishingSite = reservedFishingShore;
            farmSite = -1;
            return;
        }
        var free = distance.Keys.Where(c => c != beach && c != village && c != keeper && c != platform &&
            c != grove && !bushes.Contains(c) && !clearing.Contains(c)).OrderBy(c => distance[c]).ThenBy(c => c).ToList();
        fishingSite = free.Where(c => world.Neighbors(c).Any(n => !world.IsLand(n))).DefaultIfEmpty(-1).First();
        farmSite = free.Where(c => c != fishingSite && (world.GetTile(c % world.Width,c / world.Width).type == HexTileType.Grass || world.GetTile(c % world.Width,c / world.Width).type == HexTileType.Forest))
            .OrderBy(c => world.GetTile(c % world.Width,c / world.Width).type == HexTileType.Grass ? 0 : 1).ThenBy(c => distance[c]).ThenBy(c => c)
            .DefaultIfEmpty(-1).First();
    }

    bool DrawFoodBuilding(bool farm)
    {
        if (farm)
        {
            var building = CreateCampaignBuilding(farmModel, 1, "Ферма поселения", farmSite);
            if (building == null) return false;
            building.name = "Ферма поселения";
        }
        else
        {
            fishingPier ??= CreateCampaignVisual(portModel, "Рыбацкий причал", fishingSite) ??
                Piece("Рыбацкий причал", fishingSite, PrimitiveType.Cube, new Color(.54f,.36f,.22f),.7f,.13f);
            PositionPort(fishingPier, fishingSite, portModel == null);
        }
        return true;
    }

    void PositionPort(Transform model, int cell, bool placeholder)
    {
        int sea = world.Neighbors(cell).Where(n => !world.IsLand(n)).DefaultIfEmpty(-1).First();
        Vector3 center = world.CellPosition(cell);
        Vector3 heading = sea < 0 ? Vector3.forward : world.CellPosition(sea) - center;
        heading.y = 0;
        heading.Normalize();
        model.rotation = Quaternion.LookRotation(heading);
        if (placeholder) model.localScale = new Vector3(.65f,.13f,1.55f) * world.HexSize;
        model.position = center + (heading * .6f + Vector3.up * (placeholder ? .065f : 0f)) * world.HexSize;
    }

    void FoodMenu()
    {
        modal = true;
        panel.Show("Продовольствие","На складе: " + progress.food + " еды. Бригад занято: " + StaffUsed + "/" + StaffCapacity +
            ". Каждый промысел даёт одну поставку в сутки за смену на открытой карте.",true);
        panel.Action("Рыбацкий причал", () => FoodSite(false)).interactable = fishingSite >= 0;
        panel.Action("Ферма", () => FoodSite(true)).interactable = farmSite >= 0;
        panel.Action("Назад", Industry);
    }

    void FoodSite(bool farm)
    {
        modal = true;
        int cell = farm ? farmSite : fishingSite;
        if (cameraRig != null) cameraRig.FocusAt(world.CellPosition(cell));
        Method method = farm ? progress.farm : progress.fishery;
        string title = farm ? "Ферма" : "Рыбацкий причал";
        if (method == Method.None)
        {
            string description = farm ? "Участок под поле будет расчищен. Первый урожай со следующего дня. Местная ферма даёт 7 еды за смену, будущая — 10."
                : "Берег. Улов доступен в день постройки. Местный причал даёт 5 еды за смену, будущий — 7.";
            panel.Show(title,description + "\nНа складе: " + progress.wood + " дерева · " + progress.hours + " ч.",true);
            Option("Местный способ",farm ? Balance.FarmLogs : Balance.FisheryLogs,farm ? Balance.FarmHours : Balance.FisheryHours,0,() => Build(Method.Local));
            Option("По чертежу",farm ? Balance.FarmLogs : Balance.FisheryLogs,farm ? Balance.FarmHours : Balance.FisheryHours,farm ? Campaign.FarmFutureTrace : Campaign.FisheryFutureTrace,() => Build(Method.Future));
        }
        else
        {
            string readiness = farm && progress.day == progress.farmBuiltDay ? "Посевы взойдут завтра." :
                (farm ? progress.lastHarvest : progress.lastCatch) == progress.day ? "Сегодня запас уже собран." : "Готово к смене.";
            panel.Show(title,readiness + " Поставка: " + FoodYield(farm) + " еды. Занято бригад: " + StaffUsed + "/" + StaffCapacity + ".",true);
            Assign(farm ? Job.Farm : Job.Fishing);
            if (method == Method.Local)
                Option("Переоснастить",Balance.FoodRefitLogs,Balance.FoodRefitHours,farm ? Campaign.FarmFutureTrace : Campaign.FisheryFutureTrace, () =>
                {
                    if ((farm ? progress.farm : progress.fishery) != Method.Local) return false;
                    if (farm) progress.farm = Method.Future; else progress.fishery = Method.Future;
                    return true;
                });
        }
        panel.Action("К промыслам",FoodMenu);
        panel.Action("К карте",Hud);

        bool Build(Method variant)
        {
            if (cell < 0 || progress.camp == Method.None || (farm ? progress.farm : progress.fishery) != Method.None || !DrawFoodBuilding(farm)) return false;
            if (farm) { progress.farm = variant; progress.farmBuiltDay = progress.day; } else progress.fishery = variant;
            return true;
        }
    }

    int FoodYield(bool farm) => farm ? (progress.farm == Method.Future ? Balance.FutureFarmYield : Balance.LocalFarmYield) : (progress.fishery == Method.Future ? Balance.FutureFisheryYield : Balance.LocalFisheryYield);
    bool CanFish => progress.fishers && progress.lastCatch != progress.day;
    bool CanHarvest => progress.farmers && progress.day > progress.farmBuiltDay && progress.lastHarvest != progress.day;
    bool CanProduce => progress.cutters || (progress.sawyers && progress.wood >= (progress.shop == Method.Future ? Balance.FutureWorkshopInput : Balance.LocalWorkshopInput)) || CanFish || CanHarvest;

    void DeliverFood()
    {
        if (CanFish)
        {
            progress.lastCatch = progress.day;
            progress.food += FoodYield(false);
            delivery += " Улов: +" + FoodYield(false) + " еды.";
        }
        if (CanHarvest)
        {
            progress.lastHarvest = progress.day;
            progress.food += FoodYield(true);
            delivery += " Урожай: +" + FoodYield(true) + " еды.";
        }
    }
}
