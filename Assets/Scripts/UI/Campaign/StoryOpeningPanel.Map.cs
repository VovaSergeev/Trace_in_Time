using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public sealed partial class StoryOpeningPanel
{
    RectTransform mapActions, mapBadge;
    Text mapCaption;
    GameObject scoutTag;
    Camera badgeCamera;
    Vector3 badgePlace;
    Image progressRing;
    GameObject selectionBoundary;
    public void SetSelectionBoundary(GameObject boundary) => selectionBoundary = boundary;
    bool restoreCard;
    CanvasGroup busyHud;

    public void ClearMapSelection()
    {
        HideSelectionBoundary();
        ClearMapRows();
        if (mapActions != null)
        {
            mapActions.gameObject.SetActive(false);
            closeMapActions.onClick.RemoveAllListeners();
            closeMapActions.gameObject.SetActive(false);
        }
        if (mapBadge != null) mapBadge.gameObject.SetActive(false);
        if (scoutTag != null) scoutTag.SetActive(false);
        discoverCell.onClick.RemoveAllListeners();
        scoutCaption.onClick.RemoveAllListeners();
        mapBadge = mapActions = null;
        mapCaption = null;
        scoutTag = null;
        progressRing = null;
        if (busyHud != null) { busyHud.interactable = true; busyHud.blocksRaycasts = true; busyHud = null; }
        if (restoreCard && card != null) card.gameObject.SetActive(true);
        restoreCard = false;
    }

    void HideSelectionBoundary()
    {
        if (selectionBoundary != null) selectionBoundary.SetActive(false);
        selectionBoundary = null;
    }

    void PrepareMapSelection()
    {
        ClearMapSelection();
        restoreCard = card.gameObject.activeSelf;
        card.gameObject.SetActive(false);
    }

    public void MapActions(Camera camera, Vector3 place,string caption)
    {
        PrepareMapSelection();
        mapActions = mapActionsPanel;
        mapCaption = mapActionTitle;
        mapActions.gameObject.SetActive(true);
        MapCaption(caption);
        PlaceBadge(camera, place, workBadge, workBadgeProgress);
    }

    public void MapClose(UnityAction close)
    {
        BindAction(closeMapActions, close);
        closeMapActions.gameObject.SetActive(true);
    }

    public Button MapWorkAction(string label, int hours, bool available, UnityAction work, string resource = null, int amount = 0)
    {
        var slot = TakeAction(mapActions,label,work);
        var text = slot.caption;
        text.color = available ? workEnabled : workDisabled;
        text.fontSize = 14;
        text.alignment = TextAnchor.MiddleLeft;
        text.rectTransform.offsetMin = new Vector2(8,0);
        text.rectTransform.offsetMax = new Vector2(available ? -44 : -70,0);
        if (resource != null)
        {
            SetIcon(slot.icon,resource,8,0,29);
            text.rectTransform.offsetMin = new Vector2(43,16);
            text.rectTransform.offsetMax = new Vector2(-51,0);
            slot.gain.text = "+" + amount;
            slot.gain.gameObject.SetActive(true);
        }
        ApplyHourChip(slot,hours,available);
        slot.layout.preferredHeight = 48;
        slot.button.interactable = available;
        return slot.button;
    }

    public Button HourAction(string label, int hours, bool available, UnityAction clicked)
    {
        var slot = TakeAction(mapActions != null ? mapActions : card,label,clicked);
        slot.caption.rectTransform.offsetMax = new Vector2(-52,0);
        ApplyHourChip(slot,hours,available);
        slot.button.interactable = available;
        return slot.button;
    }

    private void ApplyHourChip(ActionSlot slot, int hours, bool available)
    {
        slot.cost.text = available ? $"{hours} ч" : $"! {hours} ч";
        slot.timeChip.color = available ? timeAvailable : timeShort;
        slot.timeChip.gameObject.SetActive(true);
    }

    public void TradeIcons(Button button, string give, int price, string receive, int amount)
    {
        var slot = slotByButton[button];
        slot.caption.text = "→";
        slot.caption.fontSize = 19;
        slot.caption.alignment = TextAnchor.MiddleLeft;
        slot.caption.rectTransform.offsetMin = new Vector2(85,0);
        slot.offeredIcon.texture = IconTexture(give);
        slot.receivedIcon.texture = IconTexture(receive);
        slot.offered.text = price.ToString();
        slot.received.text = amount.ToString();
        slot.offeredIcon.gameObject.SetActive(true);
        slot.receivedIcon.gameObject.SetActive(true);
        slot.offered.gameObject.SetActive(true);
        slot.received.gameObject.SetActive(true);
    }

    public void CrewHud(long free, int residents, UnityAction open)
    {
        var slot = TakeAction(commands != null ? commands : card,$"Свободно: {free}",open);
        slot.layout.preferredWidth = Mathf.Max(226, slot.caption.preferredWidth + 106);
        for (int i = 0; i < Mathf.Min(3, slot.residents.Length); i++)
        {
            var face = slot.residents[i];
            var rect = face.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(29 + i * 21, 0);
            rect.sizeDelta = new Vector2(19, 22);
            face.color = i < free ? workerFree : i < residents ? workerBusy : new Color(1f,1f,1f,.3f);
            face.gameObject.SetActive(true);
        }
        var text = slot.caption;
        text.alignment = TextAnchor.MiddleRight;
        text.rectTransform.offsetMin = new Vector2(89, stoneHud ? 4 : 0);
        text.rectTransform.offsetMax = new Vector2(stoneHud ? -15 : -6, stoneHud ? -4 : 0);
    }

    public bool HasMapActions => mapActions != null;
    internal bool HasScoutBadge => scoutTag != null && scoutTag.activeInHierarchy;
    internal bool IsMapWorkInProgress => mapActions != null && busyHud != null;
    [SerializeField] private Sprite[] crewPortraits;

    public void MapCrewRow(int count, long free, string resource, int? forecast, bool canRemove, bool canAdd, UnityAction remove, UnityAction add, string crewNote)
    {
        int visible = Mathf.Min(count,3);
        for (int i=0; i<crewRow.tokens.Length; i++)
        {
            var token = crewRow.tokens[i];
            bool invite = i == visible;
            token.gameObject.SetActive(i < visible || invite && canAdd);
            if (i > visible) continue;
            crewRow.portraits[i].sprite = crewPortraits[invite ? 3 : i];
            token.interactable = invite ? canAdd : canRemove;
            BindAction(token,invite ? add : remove);
        }

        bool showNote = !string.IsNullOrEmpty(crewNote);
        crewRow.root.GetComponent<LayoutElement>().preferredHeight = showNote ? 100 : 80;
        crewRow.hint.rectTransform.anchoredPosition = new Vector2(0, showNote ? -31 : -23);
        crewRow.hint.rectTransform.sizeDelta = new Vector2(207, showNote ? 34 : 20);
        crewRow.hint.text = $"Назначено: {count} · Свободно: {free}" + (showNote ? $"\n{crewNote}" : "");
        if (forecast.HasValue) crewRow.forecast.text = $"{resource} · ≈{forecast.Value} к рассвету";
        crewRow.root.SetAsLastSibling();
        crewRow.root.gameObject.SetActive(true);
        crewRow.forecast.transform.SetAsLastSibling();
        crewRow.forecast.gameObject.SetActive(forecast.HasValue);
    }

    public void MapCaption(string caption) { if (mapCaption != null) mapCaption.text = caption; }

    void PlaceBadge(Camera camera, Vector3 place, RectTransform badge, Image progress)
    {
        mapBadge = badge;
        badgeCamera = camera;
        badgePlace = place;
        progressRing = progress;
        progressRing.fillAmount = 0;
        mapBadge.gameObject.SetActive(true);
        PositionMapBadge();
    }

    void PositionMapBadge()
    {
        if (mapBadge == null || badgeCamera == null) return;
        Vector3 screen = badgeCamera.WorldToScreenPoint(badgePlace);
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,screen,null,out var local);
        Rect bounds = ((RectTransform)transform).rect;
        local.x = Mathf.Clamp(local.x,bounds.xMin + 85,bounds.xMax - 85);
        local.y = Mathf.Clamp(local.y + 30,bounds.yMin + 76,bounds.yMax - 100);
        mapBadge.anchoredPosition = local;
        if (mapActions != null && mapActions.gameObject.activeSelf)
        {
            Vector2 half = mapActions.rect.size * .5f;
            float above = local.y + 22 + half.y;
            float y = above + half.y < bounds.yMax - 65 ? above : local.y - 22 - half.y;
            mapActions.anchoredPosition = new Vector2(
                Mathf.Clamp(local.x,bounds.xMin + half.x + 8,bounds.xMax - half.x - 8),
                Mathf.Clamp(y,bounds.yMin + half.y + 64,bounds.yMax - half.y - 65));
        }
    }

    public void ScoutBadge(Camera camera, Vector3 place,bool available,int hours,UnityAction scout)
    {
        PrepareMapSelection();
        PlaceBadge(camera, place, scoutBadge, scoutBadgeProgress);
        scoutBadgeEye.color = available ? Amber : Color.gray;
        discoverCell.interactable = scoutCaption.interactable = available;
        BindAction(discoverCell, scout);
        BindAction(scoutCaption, scout);
        scoutCaption.GetComponentInChildren<Text>(true).text = available ? $"Осмотреть · {hours} ч" : $"Нужно {hours} ч";
        scoutTag = scoutCaption.gameObject;
        scoutTag.SetActive(true);
    }

    public void StartMapProgress()
    {
        if (mapActions != null) mapActions.gameObject.SetActive(false);
        if (scoutTag != null) scoutTag.SetActive(false);
        busyHud = GetComponent<CanvasGroup>();
        busyHud.interactable = false;
        busyHud.blocksRaycasts = false;
    }

    public void MapProgress(float amount) { if (progressRing != null) progressRing.fillAmount = amount; }



}
