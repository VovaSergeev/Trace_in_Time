using UnityEngine;

public sealed partial class StoryOpening
{
    [SerializeField, Tooltip("Календарь, пороги Следа и требования сюжетных этапов.")]
    private CampaignConfig campaignConfig;

    private CampaignConfig.Values campaign;
    private CampaignConfig.Values Campaign => campaign ??= campaignConfig != null ? campaignConfig.Settings : CampaignConfig.Defaults;
    private GameBalanceConfig.Values Balance => voyage != null ? voyage.Balance : GameBalanceConfig.Defaults;
    private int CampaignDays => Campaign.CampaignDays;
    private int DailyHours => Campaign.DailyHours;
    private int UnfedDailyHours => Mathf.Min(DailyHours, 10);
    private int TraceLimit => Campaign.TraceLimit;
    private float CampaignHourSeconds => Campaign.CampaignHourSeconds;
    private float CampaignDaySeconds => Campaign.ClockHoursPerDay * CampaignHourSeconds;
}
