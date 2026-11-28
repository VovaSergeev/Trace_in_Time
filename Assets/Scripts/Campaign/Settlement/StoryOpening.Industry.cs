using UnityEngine;
using static StoryProgress;

public sealed partial class StoryOpening
{
    float ShiftSeconds => Balance.IndustryShiftSeconds;
    string delivery;

    int StaffCapacity => StaffCapacityFor(progress);
    int StaffCapacityFor(StoryProgress state) => state.hasHelper ? Balance.HelperStaffCapacity : Balance.SoloStaffCapacity;
    enum Job { Logging, Sawing, Fishing, Farm }
    static int CrewCount(StoryProgress p) => (p.cutters ? 1 : 0) + (p.sawyers ? 1 : 0) + (p.fishers ? 1 : 0) + (p.farmers ? 1 : 0);
    int StaffUsed => CrewCount(progress);

    void Industry()
    {
        modal = true;
        string forest = progress.logging ? (progress.cutters ? "бригада рубит лес" : "свободно") : "не построена";
        string sawmill = progress.shop == Method.None ? "не построена" : progress.sawyers ? "бригада пилит доски" : "свободно";
        int cost = progress.shop == Method.Future ? Balance.FutureWorkshopInput : Balance.LocalWorkshopInput;
        panel.Show("Хозяйство", "Склад: " + progress.wood + " дерева · " + progress.boards + " досок\nБригады: " + StaffUsed + "/" + StaffCapacity +
            $"\nЛесозаготовка: {forest}. Мастерская: {sawmill}.\nСмена на карте: {ShiftSeconds} секунд и {Balance.IndustryShiftHours} игровой час. Заготовка даёт {Balance.LegacyLoggingYield} дерева, мастерская перерабатывает {cost} дерева в {Balance.WorkshopBoardOutput} доски. В окнах управления смена приостановлена.", true);
        if (!progress.logging)
            Option("Лесозаготовка у рощи",Balance.LoggingSiteLogs,Balance.LoggingSiteHours,0, () =>
            {
                if (progress.logging || progress.camp == Method.None || !BuildLogging()) return false;
                progress.logging = true;
                return true;
            });
        else Assign(Job.Logging);
        if (progress.shop != Method.None) Assign(Job.Sawing);
        panel.Action("Продовольствие",FoodMenu);
        if (StaffCapacity == Balance.SoloStaffCapacity && progress.shop != Method.None)
            panel.Action("В деревню за второй бригадой", () => OpenSite(village,true));
        panel.Action("К карте",Hud);
    }

    bool BuildLogging()
    {
        var model = CreateCampaignBuilding(loggingModel, 0, "Лесозаготовка", grove);
        if (!model) return false;
        model.name = "Лесозаготовка";
        if (loggingModel == null) model.transform.localScale *= .78f;
        return true;
    }

    bool Assigned(Job job) => job switch {
        Job.Logging => progress.cutters, Job.Sawing => progress.sawyers,
        Job.Fishing => progress.fishers, _ => progress.farmers
    };

    void SetJob(Job job,bool active)
    {
        switch (job)
        {
            case Job.Logging: progress.cutters = active; break;
            case Job.Sawing: progress.sawyers = active; break;
            case Job.Fishing: progress.fishers = active; break;
            case Job.Farm: progress.farmers = active; break;
        }
    }

    void Assign(Job job)
    {
        bool active = Assigned(job);
        string name = job switch { Job.Logging => "лесозаготовка", Job.Sawing => "мастерская", Job.Fishing => "рыбалка", _ => "ферма" };
        var button = panel.Action((active ? "Снять бригаду · " : "Назначить · ") + name, () =>
        {
            if (active != Assigned(job) || (!active && StaffUsed >= StaffCapacity)) return;
            SetJob(job,!active);
            progress.shiftSeconds = 0;
            Save();
            if (job == Job.Farm || job == Job.Fishing) FoodSite(job == Job.Farm); else Industry();
        });
        button.interactable = active || StaffUsed < StaffCapacity;
    }

    void TickIndustry(float delta)
    {
        if (StaffUsed == 0 || progress.day > CampaignDays || progress.hours < Balance.IndustryShiftHours) return;
        int input = progress.shop == Method.Future ? Balance.FutureWorkshopInput : Balance.LocalWorkshopInput;
        if (!CanProduce) return;
        progress.shiftSeconds += delta;
        if (progress.shiftSeconds < ShiftSeconds) return;
        progress.shiftSeconds = 0;
        int produced = progress.cutters ? Balance.LegacyLoggingYield : 0;
        progress.wood += produced;
        delivery = produced > 0 ? $"Лесозаготовка: +{Balance.LegacyLoggingYield} дерева." : "";
        if (progress.sawyers && progress.wood >= input)
        {
            progress.wood -= input; progress.boards += Balance.WorkshopBoardOutput;
            delivery += " Мастерская: +4 доски.";
        }
        DeliverFood();
        progress.hours -= Balance.IndustryShiftHours;
        FinishWork();
    }
}
