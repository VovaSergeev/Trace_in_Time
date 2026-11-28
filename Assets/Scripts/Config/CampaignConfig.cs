using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Archipelago/Правила кампании", fileName = "CampaignConfig")]
public sealed class CampaignConfig : ScriptableObject
{
    [Serializable]
    internal sealed class Values
    {
        [Header("Календарь")]
        [SerializeField, Tooltip("Последний игровой день. На следующем рассвете кампания завершается.")] private int campaignDays = 31;
        [SerializeField, Tooltip("Часы, доступные игроку за рабочий день.")] private int dailyHours = 12;
        [SerializeField, Tooltip("Реальных секунд симуляции в одном игровом часе.")] private float campaignHourSeconds = 10f;
        [SerializeField, Tooltip("Полная продолжительность календарных суток в игровых часах.")] private int clockHoursPerDay = 24;
        [SerializeField, Tooltip("Время рассвета на циферблате.")] private int dawnHour = 6;
        [SerializeField, Tooltip("Игровых часов от рассвета до заката.")] private int sunsetAfterDawnHours = 14;

        [Header("След")]
        [SerializeField, Tooltip("Значение Следа, на котором Хранитель завершает путь героя.")] private int traceLimit = 100;
        [SerializeField, Tooltip("След за постройку рыбацкого причала.")] private int portTrace = 5;
        [SerializeField, Tooltip("След за постройку дома.")] private int houseTrace = 2;
        [SerializeField, Tooltip("След за постройку лесопилки.")] private int millTrace = 10;
        [SerializeField, Tooltip("След за открытие каменоломни.")] private int quarryTrace = 15;
        [SerializeField, Tooltip("След за добавление клетки дощатого настила.")] private int plankPathTrace = 1;
        [SerializeField, Tooltip("След за другие постройки каталога.")] private int otherBuildingTrace = 3;
        [SerializeField, Tooltip("След за смоление корпуса.")] private int sealHullTrace = 5;
        [SerializeField, Tooltip("След за установку фермы по чертежу или её переоснащение.")] private int farmFutureTrace = 5;
        [SerializeField, Tooltip("След за установку промысла по чертежу или его переоснащение.")] private int fisheryFutureTrace = 4;
        [SerializeField, Tooltip("След за постройку лагеря по чертежу.")] private int campFutureTrace = 2;
        [SerializeField, Tooltip("След за постройку мастерской по чертежу или её переоснащение.")] private int workshopFutureTrace = 6;

        [Header("Восстановление верфи")]
        [SerializeField, Tooltip("Брёвна для поручения по восстановлению верфи.")] private int repairLogs = 4;
        [SerializeField, Tooltip("Игровых часов на заготовку дерева для восстановления верфи.")] private int repairWoodHours = 2;
        [SerializeField, Tooltip("Игровых часов, выделенных на заготовку камня в сохранённом этапе ремонта.")] private int repairStoneHours = 3;
        [SerializeField, Tooltip("Игровых часов на передачу материалов старейшине.")] private int repairDeliveryHours = 1;
        [SerializeField, Tooltip("Доверие за завершение ремонта верфи.")] private int repairTrust = 15;
        [SerializeField, Tooltip("Объём одиночной работы до сюжетного перехода к разговору о языке.")] private float soloWorkForLanguage = 6f;

        [Header("Постройка корабля")]
        [SerializeField, Tooltip("Игровых часов на этап постройки корабля в племенном поселении.")] private int yardStageHours = 1;
        [SerializeField, Tooltip("Камень для опор каркаса.")] private int yardSupportStone = 6;
        [SerializeField, Tooltip("Брёвна для стапеля в старой ветке верфи.")] private int yardLegacySlipwayLogs = 4;
        [SerializeField, Tooltip("Доски для корпуса.")] private int yardHullBoards = 24;
        [SerializeField, Tooltip("Канаты для мачты и паруса.")] private int yardRiggingRope = 8;
        [SerializeField, Tooltip("Парусина для мачты и паруса.")] private int yardSailcloth = 4;
        [SerializeField, Tooltip("Смола для герметизации корпуса.")] private int yardSealResin = 4;
        [SerializeField, Tooltip("Рыба для провианта перед спуском корабля.")] private int yardProvisionsFish = 8;
        [SerializeField, Tooltip("Минимум активных секунд перед спуском в ветке верфи с таймером.")] private float minimumLaunchSeconds = 600f;

        internal int CampaignDays => campaignDays;
        internal int DailyHours => dailyHours;
        internal float CampaignHourSeconds => campaignHourSeconds;
        internal int ClockHoursPerDay => clockHoursPerDay;
        internal int DawnHour => dawnHour;
        internal int SunsetAfterDawnHours => sunsetAfterDawnHours;
        internal int TraceLimit => traceLimit;
        internal int PortTrace => portTrace;
        internal int HouseTrace => houseTrace;
        internal int MillTrace => millTrace;
        internal int QuarryTrace => quarryTrace;
        internal int PlankPathTrace => plankPathTrace;
        internal int OtherBuildingTrace => otherBuildingTrace;
        internal int SealHullTrace => sealHullTrace;
        internal int FarmFutureTrace => farmFutureTrace;
        internal int FisheryFutureTrace => fisheryFutureTrace;
        internal int CampFutureTrace => campFutureTrace;
        internal int WorkshopFutureTrace => workshopFutureTrace;
        internal int RepairLogs => repairLogs;
        internal int RepairWoodHours => repairWoodHours;
        internal int RepairStoneHours => repairStoneHours;
        internal int RepairDeliveryHours => repairDeliveryHours;
        internal int RepairTrust => repairTrust;
        internal float SoloWorkForLanguage => soloWorkForLanguage;
        internal int YardStageHours => yardStageHours;
        internal int YardSupportStone => yardSupportStone;
        internal int YardLegacySlipwayLogs => yardLegacySlipwayLogs;
        internal int YardHullBoards => yardHullBoards;
        internal int YardRiggingRope => yardRiggingRope;
        internal int YardSailcloth => yardSailcloth;
        internal int YardSealResin => yardSealResin;
        internal int YardProvisionsFish => yardProvisionsFish;
        internal float MinimumLaunchSeconds => minimumLaunchSeconds;

        internal Values Validated(ConfigValidation check)
        {
            var copy = (Values)MemberwiseClone();
            copy.campaignDays = check.Range(campaignDays, nameof(campaignDays), 1, 999);
            copy.dailyHours = check.Range(dailyHours, nameof(dailyHours), 1, 24);
            copy.campaignHourSeconds = check.Positive(campaignHourSeconds, nameof(campaignHourSeconds));
            copy.clockHoursPerDay = check.Range(clockHoursPerDay, nameof(clockHoursPerDay), 2, 24);
            copy.dawnHour = check.Range(dawnHour, nameof(dawnHour), 0, 23);
            copy.sunsetAfterDawnHours = check.Range(sunsetAfterDawnHours, nameof(sunsetAfterDawnHours), 1, copy.clockHoursPerDay - 1);
            copy.traceLimit = check.AtLeast(traceLimit, nameof(traceLimit), 1);
            copy.portTrace = check.Range(portTrace, nameof(portTrace), 0, copy.traceLimit);
            copy.houseTrace = check.Range(houseTrace, nameof(houseTrace), 0, copy.traceLimit);
            copy.millTrace = check.Range(millTrace, nameof(millTrace), 0, copy.traceLimit);
            copy.quarryTrace = check.Range(quarryTrace, nameof(quarryTrace), 0, copy.traceLimit);
            copy.plankPathTrace = check.Range(plankPathTrace, nameof(plankPathTrace), 0, copy.traceLimit);
            copy.otherBuildingTrace = check.Range(otherBuildingTrace, nameof(otherBuildingTrace), 0, copy.traceLimit);
            copy.sealHullTrace = check.Range(sealHullTrace, nameof(sealHullTrace), 0, copy.traceLimit);
            copy.farmFutureTrace = check.Range(farmFutureTrace, nameof(farmFutureTrace), 0, copy.traceLimit);
            copy.fisheryFutureTrace = check.Range(fisheryFutureTrace, nameof(fisheryFutureTrace), 0, copy.traceLimit);
            copy.campFutureTrace = check.Range(campFutureTrace, nameof(campFutureTrace), 0, copy.traceLimit);
            copy.workshopFutureTrace = check.Range(workshopFutureTrace, nameof(workshopFutureTrace), 0, copy.traceLimit);
            copy.repairLogs = check.AtLeast(repairLogs, nameof(repairLogs));
            copy.repairWoodHours = check.AtLeast(repairWoodHours, nameof(repairWoodHours), 1);
            copy.repairStoneHours = check.AtLeast(repairStoneHours, nameof(repairStoneHours), 1);
            copy.repairDeliveryHours = check.AtLeast(repairDeliveryHours, nameof(repairDeliveryHours), 1);
            copy.repairTrust = check.Range(repairTrust, nameof(repairTrust), 0, 100);
            copy.soloWorkForLanguage = check.AtLeast(soloWorkForLanguage, nameof(soloWorkForLanguage));
            copy.yardStageHours = check.AtLeast(yardStageHours, nameof(yardStageHours), 1);
            copy.yardSupportStone = check.AtLeast(yardSupportStone, nameof(yardSupportStone));
            copy.yardLegacySlipwayLogs = check.AtLeast(yardLegacySlipwayLogs, nameof(yardLegacySlipwayLogs));
            copy.yardHullBoards = check.AtLeast(yardHullBoards, nameof(yardHullBoards));
            copy.yardRiggingRope = check.AtLeast(yardRiggingRope, nameof(yardRiggingRope));
            copy.yardSailcloth = check.AtLeast(yardSailcloth, nameof(yardSailcloth));
            copy.yardSealResin = check.AtLeast(yardSealResin, nameof(yardSealResin));
            copy.yardProvisionsFish = check.AtLeast(yardProvisionsFish, nameof(yardProvisionsFish));
            copy.minimumLaunchSeconds = check.Positive(minimumLaunchSeconds, nameof(minimumLaunchSeconds));
            return copy;
        }
    }

    [SerializeField, Tooltip("Параметры этого профиля.")]
    private Values settings = new Values();

    private static readonly ConfigValidation DefaultValidation = new ConfigValidation(nameof(CampaignConfig));
    internal static readonly Values Defaults = new Values().Validated(DefaultValidation);
    [NonSerialized] private Values validated;

    internal Values Settings => validated ??= settings != null
        ? settings.Validated(new ConfigValidation(nameof(CampaignConfig), this))
        : Defaults;

    private void OnValidate() => validated = null;
}
