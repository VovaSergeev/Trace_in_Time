using UnityEngine;
using UnityEngine.UI;

public sealed partial class StoryOpeningPanel
{
    [Header("Island HUD")]
    [SerializeField] private RectTransform islandStockPanel, islandCommandPanel, islandBuildPanel;
    [SerializeField] private Button openWarehouse, openConstruction, exitToMenu;
    bool stoneHud;

    [Header("Map")]
    [SerializeField] private RectTransform mapActionsPanel, workBadge, scoutBadge, noticeLayer;
    [SerializeField] private Text mapActionTitle;
    [SerializeField] private Button closeMapActions, discoverCell, scoutCaption;
    [SerializeField] private Image workBadgeProgress, scoutBadgeProgress, scoutBadgeEye;

    internal void BindCampaignExit(UnityEngine.Events.UnityAction exit)
    {
        bool finaleVisible = expeditionCutsceneArt != null && expeditionCutsceneArt.gameObject.activeSelf;
        BindMenuButton(exitToMenu, finaleVisible ? null : exit);
    }

    private void ClearIslandHud()
    {
        stoneHud = false;
        islandStockPanel.gameObject.SetActive(false);
        islandCommandPanel.gameObject.SetActive(false);
        islandBuildPanel.gameObject.SetActive(false);
        openConstruction.onClick.RemoveAllListeners();
        openConstruction.gameObject.SetActive(false);
        openWarehouse.onClick.RemoveAllListeners();
    }

}
