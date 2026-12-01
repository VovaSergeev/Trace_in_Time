using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class VoyageMapView : MonoBehaviour
{
    [SerializeField] private IslandVoyage voyage;
    [SerializeField] private UnityEngine.UI.Button open, close, save, newMap, resetView;
    [SerializeField] private RectTransform overlay, shipMarker, campaignMarker;
    [SerializeField] private UnityEngine.UI.RawImage mapImage;
    [SerializeField] private AspectRatioFitter mapAspect;
    [SerializeField] private TMP_Text exploredText, statusText, discoveries;
    private int journalVersion = -1;

    private int lastExplored = -1, lastCell = -1, lastTarget = -1, lastWidth, lastHeight;
    private string lastStatus, lastTargetName;

    internal Rect ClosedButtonRect
    {
        get
        {
            if (!open.gameObject.activeInHierarchy) return Rect.zero;
            var rect = (RectTransform)open.transform;
            Vector2 min = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.min));
            Vector2 max = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.max));
            return Rect.MinMaxRect(min.x, Screen.height - max.y, max.x, Screen.height - min.y);
        }
    }

    private void Awake()
    {
        open.onClick.AddListener(() => { voyage.SetMapOpen(true); AudioManager.MapOpen(); });
        close.onClick.AddListener(() => { voyage.SetMapOpen(false); AudioManager.MapClose(); });
        save.onClick.AddListener(voyage.Save);
        newMap.onClick.AddListener(voyage.NewVoyage);
        resetView.onClick.AddListener(voyage.ResetCameraView);
    }

    internal void RefreshVisibility()
    {
        bool ready = voyage.isActiveAndEnabled && voyage.IsReady;
        bool visible = ready && voyage.IsMapOpen;
        SetVisible(open.gameObject, ready && !voyage.InCampaign && !voyage.IsMapOpen);
        SetVisible(overlay.gameObject, visible);
        if (discoveries != null)
            SetVisible(discoveries.gameObject, visible && !voyage.InCampaign);
        if (campaignMarker != null)
            SetVisible(campaignMarker.gameObject, visible && voyage.CampaignMapTargetCell >= 0);
        SetVisible(save.gameObject, !voyage.InCampaign);
        SetVisible(newMap.gameObject, !voyage.InCampaign);
        SetVisible(resetView.gameObject, !voyage.InCampaign);
    }

    private void LateUpdate()
    {
        RefreshVisibility();
        if (!overlay.gameObject.activeInHierarchy) return;

        int width = voyage.world.Width, height = voyage.world.Height;
        bool resized = width != lastWidth || height != lastHeight;
        if (resized)
        {
            lastWidth = width;
            lastHeight = height;
            mapAspect.aspectRatio = (float)width / height;
        }

        var texture = voyage.ReadMapTexture();
        if (mapImage.texture != texture) mapImage.texture = texture;
        if (discoveries != null && !voyage.InCampaign && journalVersion != voyage.JournalVersion)
        {
            journalVersion = voyage.JournalVersion;
            discoveries.text = "<b>Открытые места</b>\n" + voyage.DiscoveryJournal(compact: true);
        }
        int cell = voyage.MapShipCell;
        if (resized || cell != lastCell)
        {
            lastCell = cell;
            PlaceMarker(shipMarker, cell, width, height);
        }
        int target = voyage.CampaignMapTargetCell;
        if (campaignMarker != null && target >= 0 && (resized || target != lastTarget))
        {
            PlaceMarker(campaignMarker, target, width, height);
            lastTarget = target;
        }

        int explored = voyage.ExploredCellCount;
        if (resized || explored != lastExplored)
        {
            lastExplored = explored;
            exploredText.text = $"Исследовано: {100f * explored / (width * height):0}%";
        }
        string targetName = voyage.CampaignTargetName;
        if (voyage.MapStatus != lastStatus || targetName != lastTargetName)
        {
            lastStatus = voyage.MapStatus;
            lastTargetName = targetName;
            statusText.text = string.IsNullOrEmpty(targetName) ? lastStatus : $"Цель: {targetName}\n{lastStatus}";
        }
    }

    private static void PlaceMarker(RectTransform marker, int cell, int width, int height)
    {
        marker.anchorMin = marker.anchorMax =
            new Vector2((cell % width + 0.5f) / width, (cell / width + 0.5f) / height);
    }

    private static void SetVisible(GameObject target, bool visible)
    {
        if (target.activeSelf != visible) target.SetActive(visible);
    }
}
