using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public sealed partial class StoryOpeningPanel
{
    [Serializable]
    private sealed class ActionSlot
    {
        public Button button;
        public Text caption, cost, gain, offered, received;
        public LayoutElement layout;
        public Image timeChip, progress, trace;
        public RawImage icon, offeredIcon, receivedIcon;
        public Image[] residents;
    }

    [Serializable]
    private sealed class StatusSlot
    {
        public Image background, progress;
        public Text label, amount, stone;
        public RawImage icon;
    }

    [Serializable]
    private sealed class WorkerSlot
    {
        public GameObject root;
        public Text label, output, count, stone;
        public RawImage icon;
        public Button remove, add;
    }

    [Serializable]
    private sealed class ChainSlot
    {
        public GameObject root;
        public Text[] steps, arrows;
    }

    [Serializable]
    private sealed class CrewSlot
    {
        public RectTransform root;
        public Button[] tokens;
        public Image[] portraits;
        public Text hint, forecast;
    }

    [Header("Reusable rows")]
    [SerializeField] private ActionSlot[] cardActions, islandActions, workActions;
    [SerializeField] private StatusSlot[] statusRows;
    [SerializeField] private WorkerSlot[] workers;
    [SerializeField] private ChainSlot[] chains;
    [SerializeField] private CrewSlot crewRow;

    [Header("Row appearance")]
    [SerializeField] private Color actionSurface, contrastInk, traceTint, happinessTint;
    [SerializeField] private Color materialReady, materialMissing, yardOrderInk, yardOrderSurface;
    [SerializeField] private Color timeAvailable, timeShort, workerFree, workerBusy, workEnabled, workDisabled;
    [SerializeField] private ColorBlock actionColors, contrastColors;

    private readonly Dictionary<Button, ActionSlot> slotByButton = new();
    private int usedCardActions, usedIslandActions, usedWorkActions, usedStatus, usedWorkers, usedChains;

    private void PrepareRows()
    {
        foreach (var slots in new[] { cardActions, islandActions, workActions })
        foreach (var slot in slots)
            slotByButton.Add(slot.button,slot);
    }

    private void ClearRows()
    {
        ClearActions(cardActions, ref usedCardActions);
        ClearActions(islandActions, ref usedIslandActions);
        for (int i=0; i<usedStatus; i++) statusRows[i].background.gameObject.SetActive(false);
        for (int i=0; i<usedWorkers; i++)
        {
            var row = workers[i];
            row.root.SetActive(false);
            row.add.onClick.RemoveAllListeners();
            row.remove.onClick.RemoveAllListeners();
        }
        for (int i=0; i<usedChains; i++) chains[i].root.SetActive(false);
        usedStatus = usedWorkers = usedChains = 0;
    }

    private void ClearMapRows()
    {
        ClearActions(workActions, ref usedWorkActions);
        crewRow.root.gameObject.SetActive(false);
        crewRow.forecast.gameObject.SetActive(false);
        foreach (var token in crewRow.tokens) token.onClick.RemoveAllListeners();
    }

    private static void ClearActions(ActionSlot[] slots, ref int used)
    {
        for (int i=0; i<used; i++)
        {
            slots[i].button.onClick.RemoveAllListeners();
            slots[i].button.gameObject.SetActive(false);
        }
        used = 0;
    }

    private static T Next<T>(T[] slots, ref int used)
    {
        if (used == slots.Length)
            throw new InvalidOperationException($"Campaign UI has no free {typeof(T).Name} on this panel.");
        return slots[used++];
    }

    private void SkinActionButton(Button button, bool stone, bool dialogue = false)
    {
        button.colors = stone ? actionColors : contrastColors;
        if (stone)
        {
            ApplyHudStone(button.image);
            return;
        }

        ApplyParchment(button.image, 3.5f);
        button.image.color = dialogue ? Color.Lerp(actionSurface, Color.black, .08f) : actionSurface;
    }

    private ActionSlot TakeAction(Transform parent, string label, UnityAction clicked)
    {
        var slot = parent == mapActions ? Next(workActions, ref usedWorkActions)
            : parent == commands ? Next(islandActions, ref usedIslandActions)
            : Next(cardActions, ref usedCardActions);
        var button = slot.button;
        button.interactable = true;
        bool stone = stoneHud && parent == commands;
        SkinActionButton(button, stone, contrastCardButtons && parent == card);
        var caption = slot.caption;
        caption.text = label;
        caption.fontSize = parent == commands ? 22 : 20;
        caption.alignment = TextAnchor.MiddleCenter;
        caption.color = contrastInk;
        slot.gain.color = slot.offered.color = slot.received.color = caption.color;
        caption.rectTransform.anchorMin = Vector2.zero;
        caption.rectTransform.anchorMax = Vector2.one;
        caption.rectTransform.offsetMin = stone ? new Vector2(15,4) : Vector2.zero;
        caption.rectTransform.offsetMax = stone ? new Vector2(-15,-4) : Vector2.zero;
        caption.resizeTextForBestFit = stone;
        caption.resizeTextMinSize = 16;
        caption.resizeTextMaxSize = caption.fontSize;
        slot.layout.preferredHeight = label.Contains("\n") ? 56 : 42;
        slot.layout.preferredWidth = -1;
        slot.icon.gameObject.SetActive(false);
        slot.timeChip.gameObject.SetActive(false);
        slot.gain.gameObject.SetActive(false);
        slot.trace.gameObject.SetActive(false);
        slot.progress.gameObject.SetActive(false);
        slot.offeredIcon.gameObject.SetActive(false);
        slot.receivedIcon.gameObject.SetActive(false);
        slot.offered.gameObject.SetActive(false);
        slot.received.gameObject.SetActive(false);
        foreach (var face in slot.residents) face.gameObject.SetActive(false);
        BindAction(button, clicked);
        button.transform.SetAsLastSibling();
        button.gameObject.SetActive(true);
        if (parent == commands && !commands.gameObject.activeSelf)
            commands.gameObject.SetActive(true);
        return slot;
    }

    private Button CreateAction(Transform parent, string caption, UnityAction clicked) => TakeAction(parent, caption, clicked).button;

    public Button Action(string caption, UnityAction clicked) => CreateAction(mapActions != null ? mapActions : card, caption, clicked);

    public void Decorate(Button button, string key)
    {
        var slot = slotByButton[button];
        SetIcon(slot.icon,key,10,0,32);
        slot.caption.alignment = TextAnchor.MiddleLeft;
        slot.caption.rectTransform.offsetMin = new Vector2(52, stoneHud ? 4 : 0);
    }

    private void SetIcon(RawImage icon, string key, float x, float y, float size)
    {
        icon.texture = IconTexture(key);
        icon.rectTransform.anchoredPosition = new Vector2(x,y);
        icon.rectTransform.sizeDelta = Vector2.one * size;
        icon.gameObject.SetActive(true);
    }

    public void Command(string label, UnityAction click, int width, string icon = null)
    {
        var slot = TakeAction(commands != null ? commands : card,label,click);
        if (icon != null) Decorate(slot.button,icon);
        if (commands != null)
            slot.layout.preferredWidth = Mathf.Max(width,slot.caption.preferredWidth + (icon == null ? 32 : stoneHud ? 82 : 64));
    }

    public void TraceCommand(int value, int maximum, UnityAction open)
    {
        var slot = TakeAction(commands != null ? commands : card, $"След {value}/{maximum}", open);
        slot.layout.preferredWidth = Mathf.Max(180, slot.caption.preferredWidth + 70);
        slot.caption.rectTransform.offsetMin = new Vector2(48,4);
        slot.caption.rectTransform.offsetMax = new Vector2(-14,-4);
        if (!traceFootprint) return;
        var icon = slot.trace;
        var backdrop = slot.progress;
        Stamp(backdrop);
        Stamp(icon);
        backdrop.transform.SetSiblingIndex(icon.transform.GetSiblingIndex());
        backdrop.color = new Color(.19f,.12f,.22f,.55f);
        backdrop.type = Image.Type.Simple;
        icon.color = new Color(.76f,.32f,.92f);
        icon.type = Image.Type.Filled;
        icon.fillMethod = Image.FillMethod.Vertical;
        icon.fillOrigin = (int)Image.OriginVertical.Bottom;
        icon.fillAmount = Mathf.Clamp01((float)value / maximum);

        void Stamp(Image view)
        {
            view.sprite = traceFootprint;
            var rect = view.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0,.5f);
            rect.pivot = new Vector2(.5f,.5f);
            rect.anchoredPosition = new Vector2(28,0);
            rect.sizeDelta = new Vector2(23,34);
            view.gameObject.SetActive(true);
        }
    }

    private static void SetProgress(Image progress, int value, int maximum, Color tint)
    {
        progress.color = tint;
        progress.rectTransform.anchorMax = new Vector2(Mathf.Clamp01((float)value / maximum),0);
        progress.gameObject.SetActive(true);
    }

    private void ShowResource(string key, RawImage icon, Text stone)
    {
        var texture = IconTexture(key);
        stone.gameObject.SetActive(key == "Stone" && texture == null);
        icon.gameObject.SetActive(texture != null);
        icon.texture = texture;
    }

    private StatusSlot FillStatus(string label, string amount, string icon, Color background)
    {
        var row = Next(statusRows, ref usedStatus);
        row.label.text = label;
        row.amount.text = amount;
        row.label.rectTransform.anchoredPosition = new Vector2(icon == null ? 12 : 48,0);
        row.background.color = background;
        row.progress.gameObject.SetActive(false);
        ShowResource(icon,row.icon,row.stone);
        row.background.transform.SetAsLastSibling();
        row.background.gameObject.SetActive(true);
        return row;
    }

    public RectTransform StatusRow(string label, string amount, string icon = null) => FillStatus(label,amount,icon,LedgerWash).background.rectTransform;

    public void MaterialStatus(string label, string amount, string icon, bool enough) =>
        FillStatus(label,amount,icon,enough ? materialReady : materialMissing);

    public void StatusBar(string label, int value, int maximum, Color tint)
    {
        var row = FillStatus(label,$"{value} / {maximum}",null,LedgerWash);
        SetProgress(row.progress,value,maximum,tint);
    }

    public void StyleYardOrder(Button button)
    {
        ApplyParchment(button.image, 4f);
        button.image.color = yardOrderSurface;
        slotByButton[button].caption.color = yardOrderInk;
    }

    internal int WorkerRowCapacity => workers.Length;

    public void WorkerRow(string label, string key, string rate, int count, bool canRemove, bool canAdd, UnityAction remove, UnityAction add)
    {
        var row = Next(workers, ref usedWorkers);
        ShowResource(key,row.icon,row.stone);
        row.label.text = label;
        bool hasRate = rate.Length > 0;
        row.label.rectTransform.anchoredPosition = new Vector2(47, hasRate ? 9 : 0);
        row.output.text = rate;
        row.output.gameObject.SetActive(hasRate);
        row.count.text = count.ToString();
        row.remove.interactable = canRemove;
        row.add.interactable = canAdd;
        BindAction(row.remove,remove);
        BindAction(row.add,add);
        row.root.transform.SetAsLastSibling();
        row.root.SetActive(true);
    }

    public void Chain(params string[] steps)
    {
        var row = Next(chains, ref usedChains);
        for (int i=0; i<row.steps.Length; i++)
        {
            bool active = i<steps.Length;
            row.steps[i].transform.parent.gameObject.SetActive(active);
            if (active) row.steps[i].text = steps[i];
            if (i>0) row.arrows[i-1].gameObject.SetActive(active);
        }
        row.root.transform.SetAsLastSibling();
        row.root.SetActive(true);
    }
}
