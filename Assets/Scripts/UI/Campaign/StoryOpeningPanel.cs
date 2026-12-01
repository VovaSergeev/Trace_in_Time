using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using UnityEngine.EventSystems;

public sealed partial class StoryOpeningPanel : MonoBehaviour
{
    [SerializeField] private RectTransform card;
    [SerializeField] private Text title, body;
    [SerializeField] private RectTransform prologueRoot;
    [SerializeField] private TMPro.TextMeshProUGUI[] prologuePages;
    [SerializeField] private RawImage keeperPortrait, elderPortrait, heroPortrait;
    [SerializeField, Tooltip("Иллюстрация финальной кат-сцены. Назначьте Texture на объекте в префабе.")]
    private RawImage expeditionCutsceneArt;
    [SerializeField] private AspectRatioFitter expeditionCutsceneAspect;
    [SerializeField] private Text expeditionCutsceneCaption;
    [SerializeField] private Button expeditionCutsceneClose;
    [SerializeField] private GameObject nightOverlay;
    [SerializeField] private RectTransform dialogueDivider;
    [SerializeField] private Sprite interfaceParchment;
    [SerializeField] private TMPro.TextMeshProUGUI prologueCaption;
    [SerializeField] private RectTransform startMenu;
    [SerializeField] private Button startCampaign, continueCampaign, newCampaign, quitGame;
    RectTransform stockBar, commands, buildDock;
    RectTransform catalogGrid;
    LayoutElement keeperCardSize;
    bool contrastCardButtons;
    Coroutine prologueTimer;
    [SerializeField, Min(.2f), Tooltip("Сколько секунд держать колёсико для пропуска диалога.")]
    private float dialogueSkipSeconds = .65f;
    private UnityAction skipDialogue;
    private float skipHeldFrom = -1f;
    private bool skipConsumed;

    internal void AllowDialogueSkip(UnityAction skip) => skipDialogue = skip;

    private void Update()
    {
#if ENABLE_INPUT_SYSTEM
        bool held = UnityEngine.InputSystem.Mouse.current?.middleButton.isPressed == true;
#elif ENABLE_LEGACY_INPUT_MANAGER
        bool held = Input.GetMouseButton(2);
#else
        bool held = false;
#endif
        HandleDialogueSkip(held, Time.unscaledTime);
    }

    private void HandleDialogueSkip(bool held, float now)
    {
        if (!held)
        {
            skipHeldFrom = -1f;
            skipConsumed = false;
            return;
        }
        if (skipDialogue == null || skipConsumed) return;
        if (skipHeldFrom < 0f) skipHeldFrom = now;
        if (now - skipHeldFrom < dialogueSkipSeconds) return;
        skipConsumed = true;
        skipDialogue();
    }

    sealed class Notice
    {
        public RectTransform rect;
        public UnityEngine.UI.Image background;
        public CanvasGroup group;
        public UnityEngine.UI.RawImage icon;
        public UnityEngine.UI.Text label;
        public Camera camera;
        public Vector3 place;
        public int lane;
        public float startedAt;
    }

    const float NoticeLifetime = 2.1f;
    readonly List<Notice> activeNotices = new List<Notice>();
    readonly Stack<Notice> availableNotices = new();
    readonly Queue<(Camera camera, Vector3 place, string caption, string icon, bool arrival)> pendingNotices = new();
    static Sprite stoneButton, buttonParchment;
    [SerializeField] private Sprite traceFootprint;
    static readonly Color Ink = new Color32(24,16,12,255);
    static readonly Color LedgerWash = new Color32(110,77,46,29);
    static readonly Color Amber = new Color32(248,195,99,255);



    [SerializeField] private Sprite illustratedFrame;
    void Frame(Image image)
    {
        image.sprite = illustratedFrame;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 2.6f;
        image.color = Color.white;
    }

    void PlateSkin(Image image)
    {
        image.sprite = interfaceParchment;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 1.25f;
        image.color = Color.white;
    }

    internal static bool ApplyParchment(Image image,float edgeScale)
    {
        if (image == null) return false;
        if (buttonParchment == null)
        {
            var art = Resources.Load<Texture2D>("HarborIcons/InterfaceParchment");
            if (art == null) return false;
            buttonParchment = Sprite.Create(art, new Rect(0,0,art.width,art.height), new Vector2(.5f,.5f),
                100, 0, SpriteMeshType.FullRect, new Vector4(art.width * .022f,art.height * .048f,art.width * .022f,art.height * .048f));
        }
        image.sprite = buttonParchment;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = edgeScale;
        image.color = Color.white;
        return true;
    }

    static void ApplyHudStone(Image image)
    {
        if (stoneButton == null) stoneButton = Resources.Load<Sprite>("HarborIcons/StoneButton");
        if (stoneButton == null) return;
        image.sprite = stoneButton;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 8f;
        image.color = Color.white;
    }

    void SkinHudButton(Button button)
    {
        SkinActionButton(button, stoneHud);
        var label = button.GetComponentInChildren<Text>(true);
        if (label == null) return;
        label.color = contrastInk;
        label.resizeTextForBestFit = stoneHud;
        label.resizeTextMinSize = Mathf.Min(14, label.fontSize);
        label.resizeTextMaxSize = label.fontSize;
    }

    internal static Color ParchmentInk => Ink;

    void OnDisable()
    {
        StopPrologueTimer();
        HideSelectionBoundary();
        for (int i = activeNotices.Count - 1; i >= 0; i--) ReleaseNotice(i);
        pendingNotices.Clear();
    }



    [SerializeField] private Text[] stockValues;
    void Awake()
    {
        PrepareRows();
        BindIconsAndWarehouse();
        foreach (RectTransform slot in noticeLayer)
            availableNotices.Push(new Notice
            {
                rect = slot,
                background = slot.GetComponent<Image>(),
                group = slot.GetComponent<CanvasGroup>(),
                icon = slot.GetComponentInChildren<RawImage>(true),
                label = slot.GetComponentInChildren<Text>(true)
            });
        keeperCardSize = card.GetComponent<LayoutElement>();
        foreach (var slot in blueprints) blueprintByKey.Add(slot.key, slot);
    }

    internal void MainMenu(UnityAction start, UnityAction resume, UnityAction restart, UnityAction quit)
    {
        BindCampaignExit(null);
        Show(string.Empty, string.Empty, true);
        card.gameObject.SetActive(false);
        BindMenuButton(startCampaign, start);
        BindMenuButton(continueCampaign, resume);
        BindMenuButton(newCampaign, restart);
        BindMenuButton(quitGame, quit);
        startMenu.gameObject.SetActive(true);
    }

    private static void BindMenuButton(Button button, UnityAction action)
    {
        button.onClick.RemoveAllListeners();
        if (action != null) button.onClick.AddListener(action);
        button.gameObject.SetActive(action != null);
    }

    void StopPrologueTimer()
    {
        if (prologueTimer == null) return;
        StopCoroutine(prologueTimer);
        prologueTimer = null;
    }

    IEnumerator AdvancePrologueAfter(float seconds, UnityAction advance)
    {
        yield return new WaitForSecondsRealtime(seconds);
        prologueTimer = null;
        advance();
    }

    Image worldTintImage;
    Color worldTint;
    bool showingNightSummary;

    internal void TintWorld(Color target, float blend)
    {
        Color next = Color.Lerp(worldTint, target, blend);
        if (worldTint == next) return;
        worldTint = next;
        ApplyWorldTint();
    }

    public void SetNightOverlay(bool visible)
    {
        showingNightSummary = visible;
        ApplyWorldTint();
        if (noticeLayer != null) noticeLayer.gameObject.SetActive(!visible);
    }

    void ApplyWorldTint()
    {
        if (nightOverlay == null) return;
        if (worldTintImage == null) worldTintImage = nightOverlay.GetComponent<Image>();
        Color tint = showingNightSummary && worldTint.a < .63f
            ? new Color(.025f,.045f,.11f,.63f) : worldTint;
        worldTintImage.color = tint;
        worldTintImage.raycastTarget = showingNightSummary;
        nightOverlay.SetActive(showingNightSummary || tint.a > .005f);
    }

    public void Show(string heading,string message,bool centered,bool contrastActions = false)
    {
        SetNightOverlay(false);
        startMenu.gameObject.SetActive(false);
        ClearMapSelection();
        StopPrologueTimer();
        contrastCardButtons = contrastActions;
        ClearIslandHud();
        ClearRows();
        ClearFixedClocks();
        ClearFixedCardWidgets();
        skipDialogue = null;
        skipHeldFrom = -1f;
        prologueRoot.gameObject.SetActive(false);
        prologueRoot.GetComponent<Button>().onClick.RemoveAllListeners();
        stockBar = commands = buildDock = null;
        keeperPortrait.gameObject.SetActive(false);
        elderPortrait.gameObject.SetActive(false);
        if (heroPortrait != null) heroPortrait.gameObject.SetActive(false);
        if (expeditionCutsceneClose != null) expeditionCutsceneClose.onClick.RemoveAllListeners();
        if (expeditionCutsceneArt != null) expeditionCutsceneArt.gameObject.SetActive(false);
        dialogueDivider.gameObject.SetActive(false);
        prologueCaption.transform.parent.gameObject.SetActive(false);
        foreach (var page in prologuePages) page.transform.parent.gameObject.SetActive(false);
        System.Array.Clear(shownStock, 0, shownStock.Length);
        catalogGrid = null;
        if (keeperCardSize != null)
        {
            keeperCardSize.minHeight = -1;
            var keeperLayout = card.GetComponent<VerticalLayoutGroup>();
            keeperLayout.padding = new RectOffset(18,18,14,14);
            keeperLayout.childAlignment = TextAnchor.UpperLeft;
            body.fontSize = 22;
        }
        card.gameObject.SetActive(true);
        PlateSkin(card.GetComponent<Image>());
        card.anchorMin = card.anchorMax = card.pivot = centered ? new Vector2(.5f,.5f) : new Vector2(0,1);
        card.anchoredPosition = centered ? Vector2.zero : new Vector2(12,-12);
        var bounds = (RectTransform)transform;
        card.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,Mathf.Min(centered ? 550 : 366, Mathf.Max(220,bounds.rect.width - 24)));
        title.alignment = centered ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
        title.fontSize = 26; title.text = heading; body.text = message;
    }

    internal void ExpeditionCutscene(string line, UnityAction close)
    {
        Show(string.Empty, line, true, contrastActions: true);
        if (expeditionCutsceneArt == null || expeditionCutsceneArt.texture == null ||
            expeditionCutsceneCaption == null || expeditionCutsceneClose == null)
        {
            Action("В главное меню", close);
            return;
        }

        card.gameObject.SetActive(false);
        BindCampaignExit(null);
        for (int i = activeNotices.Count - 1; i >= 0; i--) ReleaseNotice(i);
        pendingNotices.Clear();
        var illustration = expeditionCutsceneArt.texture;
        expeditionCutsceneAspect.aspectRatio = (float)illustration.width / illustration.height;
        expeditionCutsceneCaption.text = line;
        BindAction(expeditionCutsceneClose, close);
        expeditionCutsceneArt.gameObject.SetActive(true);
    }

    public void StoryDialogue(string speaker,string line,bool elder = false)
    {
        Show(speaker,line,true,contrastActions: true);
        var portrait = speaker == "Герой" && heroPortrait != null && heroPortrait.texture != null
            ? heroPortrait : elder ? elderPortrait : keeperPortrait;
        ShowDialoguePortrait(portrait);
    }

    private void ShowDialoguePortrait(RawImage portrait)
    {
        float width = Mathf.Min(800,((RectTransform)transform).rect.width - 24);
        if (width < 460) return;
        card.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
        int portraitWidth = Mathf.RoundToInt(width * .29f);
        var layout = card.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(28,portraitWidth + 28,24,24);
        layout.childAlignment = TextAnchor.MiddleLeft;
        keeperCardSize.minHeight = 310;
        title.alignment = TextAnchor.MiddleLeft;
        body.fontSize = 24;



        portrait.rectTransform.anchoredPosition = new Vector2(-(portraitWidth * .5f + 13),0);
        if (portrait == heroPortrait)
        {
            float ratio = (float)portrait.texture.width / portrait.texture.height;
            float artWidth = Mathf.Min(portraitWidth - 12f, 275f * ratio);
            portrait.rectTransform.sizeDelta = new Vector2(artWidth, artWidth / ratio);
        }
        portrait.gameObject.SetActive(true);

        dialogueDivider.offsetMin = new Vector2(-portraitWidth-12,22);
        dialogueDivider.offsetMax = new Vector2(-portraitWidth-11,-22);
        dialogueDivider.gameObject.SetActive(true);
    }

    public void PrologueFrame(int index, string caption, float seconds, UnityAction next, UnityAction skip)
    {
        Show("", "", true);
        card.gameObject.SetActive(false);
        if (index >= 0 && index < prologuePages.Length)
        {
            var text = prologuePages[index];
            text.text = caption;
            text.transform.parent.gameObject.SetActive(true);
        }
        else
        {
            prologueCaption.text = caption;
            prologueCaption.transform.parent.gameObject.SetActive(true);
        }
        prologueRoot.gameObject.SetActive(true);

        var advanceButton = prologueRoot.GetComponent<Button>();
        bool advanced = false;
        void Advance()
        {
            if (advanced) return;
            advanced = true;
            next();
        }
        advanceButton.onClick.AddListener(Advance);
        AllowDialogueSkip(skip);

        if (isActiveAndEnabled && Application.isPlaying)
            prologueTimer = StartCoroutine(AdvancePrologueAfter(seconds,Advance));
    }



    public void IslandHud(UnityAction openStocks, bool mainScreen = false)
    {
        stoneHud = mainScreen;
        SkinHudButton(openWarehouse);
        stockBar = islandStockPanel;
        card.anchoredPosition = new Vector2(12, stockBar.offsetMin.y - 14);
        commands = islandCommandPanel;
        buildDock = islandBuildPanel;
        buildDock.anchoredPosition = endShift.anchoredPosition;
        BindAction(openWarehouse, openStocks);
        stockBar.gameObject.SetActive(true);
        commands.gameObject.SetActive(usedIslandActions > 0);
        buildDock.gameObject.SetActive(openConstruction.gameObject.activeSelf);
    }

    public void HideIslandCard() => card.gameObject.SetActive(false);

    public void MapNotice(Camera camera, Vector3 place, string caption, string icon, bool arrival)
    {
        if (!isActiveAndEnabled || camera == null ||
            (expeditionCutsceneArt != null && expeditionCutsceneArt.gameObject.activeSelf)) return;
        var viewport = camera.WorldToViewportPoint(place);
        if (viewport.z <= 0 || viewport.x < 0 || viewport.x > 1 || viewport.y < 0 || viewport.y > 1) return;

        if (availableNotices.Count == 0)
        {
            pendingNotices.Enqueue((camera, place, caption, icon, arrival));
            return;
        }

        var view = availableNotices.Pop();
        int lane = 0;
        while (NoticeLaneOccupied(place, lane)) lane++;
        view.camera = camera;
        view.place = place;
        view.lane = lane;
        view.startedAt = Time.unscaledTime;
        view.background.color = arrival ? new Color(.91f,.97f,.84f) : Color.white;
        view.icon.texture = IconTexture(icon, harborOnly: true);
        view.label.text = caption;
        view.rect.sizeDelta = new Vector2(Mathf.Clamp(view.label.preferredWidth + 48, 100, 290), 34);
        view.rect.SetAsLastSibling();
        PositionNotice(view, 0);
        view.rect.gameObject.SetActive(true);
        activeNotices.Add(view);
    }

    bool NoticeLaneOccupied(Vector3 place, int lane)
    {
        foreach (var view in activeNotices)
            if (view.lane == lane && (view.place - place).sqrMagnitude < 1f)
                return true;
        return false;
    }



    void LateUpdate()
    {
        PositionMapBadge();
        float now = Time.unscaledTime;
        for (int i = activeNotices.Count - 1; i >= 0; i--)
        {
            var notice = activeNotices[i];
            float age = now - notice.startedAt;
            if (notice.camera == null || age >= NoticeLifetime)
                ReleaseNotice(i);
            else
                PositionNotice(notice, age);
        }
        while (pendingNotices.Count > 0 && availableNotices.Count > 0)
        {
            var item = pendingNotices.Dequeue();
            MapNotice(item.camera, item.place, item.caption, item.icon, item.arrival);
        }
    }

    void PositionNotice(Notice notice, float age)
    {
        Vector3 screen = notice.camera.WorldToScreenPoint(notice.place);
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screen, null, out Vector2 pos);
        notice.rect.anchoredPosition = pos + new Vector2(0, 14 + notice.lane * 36 + age * 23);
        float pop = Mathf.Clamp01(age * 7);
        notice.rect.localScale = Vector3.one * EaseNoticeScale(pop, .82f, 1f - .82f);
        notice.group.alpha = screen.z > 0 ? Mathf.Min(pop, Mathf.Clamp01((NoticeLifetime - age) / .8f)) : 0;
    }

    void ReleaseNotice(int index)
    {
        var notice = activeNotices[index];
        activeNotices.RemoveAt(index);
        notice.camera = null;
        notice.rect.gameObject.SetActive(false);
        availableNotices.Push(notice);
    }


    // Source and copyright notices are in Docs/Godot-Easing-LICENSE.txt.
    static float EaseNoticeScale(float progress, float start, float change)
    {
        return change * Mathf.Sin(progress * (Mathf.PI / 2f)) + start;
    }

    internal void ShowStocks(int wood,int fish,int boards,int resin,int stone)
    {
        if (stockBar == null) return;
        SetStock(0, wood);
        SetStock(1, fish);
        SetStock(2, boards);
        SetStock(3, resin);
        SetStock(4, stone);
    }

    readonly int?[] shownStock = new int?[5];

    void SetStock(int index, int value)
    {
        if (shownStock[index] == value) return;
        shownStock[index] = value;
        stockValues[index].text = value.ToString();
    }

    public void ElderPortrait() => ShowDialoguePortrait(elderPortrait);

    public void ShoreDayHud(int day, int hours, int campaignDays, int dailyHours, string dawnCaption, UnityAction confirmEndDay, bool showDawn = true, string phase = null)
    {
        shiftClock.GetComponent<Image>().enabled = stockBar == null;
        shiftTime.text = $"День {day} из {campaignDays}   ·   {hours}/{dailyHours} ч" + (phase == null ? "" : $"   ·   {phase}");
        for (int i = 0; i < shiftHourCells.Length; i++)
        {
            var hour = shiftHourCells[i];
            hour.gameObject.SetActive(i < dailyHours);
            if (i >= dailyHours) continue;
            var rect = hour.rectTransform;
            rect.anchorMin = new Vector2(.06f + i * .88f / dailyHours, 0);
            rect.anchorMax = new Vector2(.06f + (i + 1) * .88f / dailyHours, 0);
            rect.offsetMin = new Vector2(1,5);
            rect.offsetMax = new Vector2(-1,11);
            hour.color = i < hours ? hourRemaining : hourSpent;
        }
        shiftClock.gameObject.SetActive(true);
        endShift.gameObject.SetActive(showDawn);
        endShiftButton.gameObject.SetActive(showDawn);
        if (showDawn)
        {
            SkinHudButton(endShiftButton);
            BindCaption(endShiftButton, dawnCaption, confirmEndDay);
        }
        if (buildDock != null)
        {
            float shift = showDawn ? endShift.rect.width + 16f : 0f;
            buildDock.anchoredPosition = endShift.anchoredPosition - Vector2.right * shift;
        }
    }

    public void ClockButton(int day, string speed, UnityAction action)
    {
        BindCaption(speedControl, $"День {day}   ·   {speed}", action);
        speedClock.gameObject.SetActive(true);
    }

    public Text CampaignClock(string caption, string pause, string speed, UnityAction togglePause, UnityAction changeSpeed)
    {
        campaignTime.text = caption;
        BindCaption(pauseCampaign, pause, togglePause);
        BindCaption(campaignSpeed, speed, changeSpeed);
        campaignClock.gameObject.SetActive(true);
        return campaignTime;
    }

    public void ConstructionButton(UnityAction openCatalog)
    {
        if (buildDock == null)
        {
            Action("Строительство",openCatalog);
            return;
        }
        SkinHudButton(openConstruction);
        BindAction(openConstruction, openCatalog);
        openConstruction.gameObject.SetActive(true);
        buildDock.gameObject.SetActive(true);
    }

    internal enum YardBadge { Pending, Current, Complete }

    internal void DockShipyard(int completed, YardBadge[] badges, bool[] milestonesReached, UnityAction ledger, UnityAction close)
    {
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(1,.5f);
        card.anchoredPosition = new Vector2(-12,0);
        card.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,302);
        title.alignment = TextAnchor.MiddleLeft;
        title.fontSize = 20;
        Frame(card.GetComponent<Image>());

        BindAction(yardLedger, ledger);
        BindAction(closeYard, close);
        yardLedger.gameObject.SetActive(true);
        closeYard.gameObject.SetActive(true);
        if (stockBar != null)
        {
            for (int i = 0; i < yardMilestones.Length; i++)
                yardMilestones[i].text = milestonesReached[i] ? "✓" : "○";
            yardObjective.gameObject.SetActive(true);
        }
        yardDrawing.gameObject.SetActive(true);
        yardProgressNumber.text = $"{completed} / {badges.Length}";
        yardProgressFill.anchorMax = new Vector2(Mathf.Clamp01((float)completed / badges.Length), 0);
        yardProgress.gameObject.SetActive(true);
        for (int i = 0; i < yardStageTiles.Length; i++)
        {
            var badge = badges[i];
            yardStageTiles[i].color = badge == YardBadge.Complete ? finishedStage
                : badge == YardBadge.Current ? currentStage : waitingStage;
            yardStageMarks[i].text = badge == YardBadge.Complete ? "✓" : badge == YardBadge.Current ? "●" : "";
        }
        yardSteps.gameObject.SetActive(true);
    }

    public void DockCatalog(UnityAction close)
    {
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f,0);
        card.anchoredPosition = new Vector2(0,12);
        card.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,814);
        title.alignment = TextAnchor.MiddleLeft;
        Frame(card.GetComponent<Image>());

        BindAction(closeCatalog, close);
        closeCatalog.gameObject.SetActive(true);
        catalogGrid = buildingGrid;
        catalogGrid.gameObject.SetActive(true);
    }

    public Button Blueprint(string name, string icon, int cost, bool boards, bool available, bool lethal, string details, UnityAction select, int stoneCost)
    {
        var slot = blueprintByKey[icon];
        var button = slot.button;
        slot.caption.text = name;
        slot.price.text = cost.ToString();
        if (slot.stone != null && slot.stonePrice != null)
        {
            slot.stonePrice.text = stoneCost.ToString();
            slot.stone.gameObject.SetActive(stoneCost > 0);
            slot.stonePrice.gameObject.SetActive(stoneCost > 0);
        }
        slot.warning.fontSize = lethal ? 12 : 17;
        slot.warning.text = lethal ? "Гибель" : "!";
        slot.warning.gameObject.SetActive(!available || lethal);
        slot.picture.color = available ? Color.white : lockedIllustration;
        slot.boards.gameObject.SetActive(boards);
        slot.logs.gameObject.SetActive(!boards);
        button.image.color = available ? blueprintAvailable : blueprintLocked;
        button.interactable = available;
        BindAction(button, select);

        string idleHint = body.text;
        var events = button.GetComponent<EventTrigger>();
        events.triggers.Clear();
        events.enabled = true;
        void Hint(EventTriggerType type, string message)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ => { if (catalogGrid != null) body.text = message; });
            events.triggers.Add(entry);
        }
        Hint(EventTriggerType.PointerEnter, details);
        Hint(EventTriggerType.PointerExit, idleHint);
        Hint(EventTriggerType.Select, details);
        Hint(EventTriggerType.Deselect, idleHint);
        button.gameObject.SetActive(true);
        return button;
    }

    public void SetBody(string message) => body.text = message;

    private static void BindAction(Button button, UnityAction clicked)
    {
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() =>
        {
            if (button.isActiveAndEnabled && button.IsInteractable())
                clicked?.Invoke();
        });
    }
}
