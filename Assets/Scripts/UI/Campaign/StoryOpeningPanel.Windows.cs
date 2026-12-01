using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class StoryOpeningPanel
{
    [Header("Island panels")]
    [SerializeField] private RectTransform shiftClock, speedClock, campaignClock, endShift;
    [SerializeField] private Text shiftTime, campaignTime;
    [SerializeField] private Button speedControl, pauseCampaign, campaignSpeed, endShiftButton;
    [SerializeField] private Image[] shiftHourCells;
    [SerializeField] private Color hourRemaining, hourSpent;

    [Header("Building catalog")]
    [SerializeField] private RectTransform buildingGrid;
    [SerializeField] private Button closeCatalog, openYard;
    [SerializeField] private BlueprintSlot[] blueprints;
    private readonly Dictionary<string, BlueprintSlot> blueprintByKey = new();
    [SerializeField] private Color blueprintAvailable, blueprintLocked, lockedIllustration;

    [System.Serializable]
    private sealed class BlueprintSlot
    {
        public string key;
        public Button button;
        public Text caption, price, warning;
        public RawImage picture, logs, boards, stone;
        public Text stonePrice;
    }

    [Header("Shipyard")]
    [SerializeField] private RectTransform yardObjective, yardSteps, yardDrawing, yardProgress, smallElderPortrait;
    [SerializeField] private Button closeYard, yardLedger;
    [SerializeField] private Text[] yardMilestones, yardStageMarks;
    [SerializeField] private Image[] yardStageTiles;
    [SerializeField] private Text yardProgressNumber;
    [SerializeField] private RectTransform yardProgressFill;
    [SerializeField] private Color finishedStage, currentStage, waitingStage;

    private static void BindCaption(Button button, string caption, UnityEngine.Events.UnityAction action)
    {
        button.GetComponentInChildren<Text>(true).text = caption;
        BindAction(button, action);
    }

    private void ClearFixedClocks()
    {
        shiftClock.gameObject.SetActive(false);
        speedClock.gameObject.SetActive(false);
        campaignClock.gameObject.SetActive(false);
        endShiftButton.onClick.RemoveAllListeners();
        endShiftButton.gameObject.SetActive(false);
        endShift.gameObject.SetActive(false);
    }

    private void ClearFixedCardWidgets()
    {
        closeCatalog.gameObject.SetActive(false);
        openYard.gameObject.SetActive(false);
        buildingGrid.gameObject.SetActive(false);
        warehouseGrid.gameObject.SetActive(false);
        closeYard.gameObject.SetActive(false);
        yardLedger.gameObject.SetActive(false);
        yardObjective.gameObject.SetActive(false);
        yardSteps.gameObject.SetActive(false);
        yardDrawing.gameObject.SetActive(false);
        yardProgress.gameObject.SetActive(false);
        smallElderPortrait.gameObject.SetActive(false);
        foreach (var slot in blueprints)
        {
            slot.button.onClick.RemoveAllListeners();
            var events = slot.button.GetComponent<UnityEngine.EventSystems.EventTrigger>();
            events.triggers.Clear();
            events.enabled = false;
            slot.button.gameObject.SetActive(false);
        }
    }
}