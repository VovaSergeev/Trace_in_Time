using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class IslandSettlementView : MonoBehaviour
{
    [SerializeField] private IslandVoyage voyage;
    [SerializeField] private IslandSettlement settlement;
    [SerializeField] private RectTransform panel;
    [SerializeField] private UnityEngine.UI.Button cancelLanding, board, selectCell, rotate, remove;
    [SerializeField] private UnityEngine.UI.Button[] build;

    private bool displayedAshore;
    private IslandSettlement.Tool displayedTool;
    private int displayedPrefab = -1;

    internal bool Contains(Vector2 screenPoint) => panel.gameObject.activeInHierarchy &&
        RectTransformUtility.RectangleContainsScreenPoint(panel, screenPoint);

    private void Awake()
    {
        cancelLanding.onClick.AddListener(settlement.CancelLanding);
        board.onClick.AddListener(settlement.BoardShip);
        selectCell.onClick.AddListener(() => settlement.SelectTool(IslandSettlement.Tool.Select));
        rotate.onClick.AddListener(settlement.RotateBuilding);
        remove.onClick.AddListener(() => settlement.SelectTool(IslandSettlement.Tool.Remove));

        for (int i = 0; i < build.Length; i++)
        {
            int index = i;
            var button = build[i];
            if (index < settlement.buildPrefabs.Length && settlement.buildPrefabs[index] != null)
            {
                string label = index < settlement.buildNames.Length
                    ? settlement.buildNames[index]
                    : settlement.buildPrefabs[index].name;
                button.GetComponentInChildren<TMP_Text>(true).text = label + " · бесплатно";
                button.onClick.AddListener(() => settlement.SelectBuilding(index));
            }
        }
    }

    private void LateUpdate()
    {
        bool ashore = settlement.IsAshore;
        bool show = settlement.isActiveAndEnabled && voyage.IsReady && !voyage.IsMapOpen &&
            (ashore || settlement.HasPendingLanding);
        if (panel.gameObject.activeSelf != show) panel.gameObject.SetActive(show);
        if (!show) return;

        float height = ashore ? 370f : 58f;
        if (panel.sizeDelta.y != height) panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);

        SetVisible(cancelLanding, !ashore);
        SetVisible(board, ashore);
        board.interactable = !settlement.IsTransitioning;
        SetVisible(selectCell, ashore);
        SetVisible(rotate, ashore);
        SetVisible(remove, ashore);

        int selection = settlement.SelectedBuildPrefab;
        var tool = settlement.CurrentTool;
        bool refreshColor = displayedAshore != ashore || displayedTool != tool || displayedPrefab != selection;
        displayedAshore = ashore;
        displayedTool = tool;
        displayedPrefab = selection;

        for (int i = 0; i < build.Length; i++)
        {
            var button = build[i];
            SetVisible(button, ashore && i < settlement.buildPrefabs.Length && settlement.buildPrefabs[i] != null);
            if (refreshColor)
                button.image.color = tool == IslandSettlement.Tool.Build && selection == i
                    ? new Color(0.35f, 0.9f, 0.7f)
                    : Color.white;
        }
    }

    private static void SetVisible(UnityEngine.UI.Button button, bool visible)
    {
        if (button.gameObject.activeSelf != visible) button.gameObject.SetActive(visible);
    }
}
