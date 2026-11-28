using UnityEngine;
using UnityEngine.UI;

public sealed partial class StoryOpeningPanel
{
    [Header("Island HUD")]
    [SerializeField] private RectTransform islandStockPanel, islandCommandPanel, islandBuildPanel;
    [SerializeField] private Button openWarehouse, openConstruction;

    [Header("Map")]
    [SerializeField] private RectTransform mapActionsPanel, workBadge, scoutBadge, noticeLayer;
    [SerializeField] private Text mapActionTitle;
    [SerializeField] private Button closeMapActions, discoverCell, scoutCaption;
    [SerializeField] private Image workBadgeProgress, scoutBadgeProgress, scoutBadgeEye;

    private void ClearIslandHud()
    {
        if (stockBar != null) stockBar.gameObject.SetActive(false);
        if (commands != null) commands.gameObject.SetActive(false);
        if (buildDock != null) buildDock.gameObject.SetActive(false);
        openConstruction.onClick.RemoveAllListeners();
        openConstruction.gameObject.SetActive(false);
        openWarehouse.onClick.RemoveAllListeners();
    }

}
