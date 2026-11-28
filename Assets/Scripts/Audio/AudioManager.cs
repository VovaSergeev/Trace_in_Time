using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(-100)]
public sealed class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Sources")]
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioSource musicSource;

    [Header("Background Music")]
    [SerializeField] private AudioClip backgroundMusic;
    [SerializeField, Range(0f, 1f)] private float backgroundMusicVolume = 0.35f;
    [SerializeField, Min(0f)] private float musicFadeSeconds = 1f;

    [Header("UI")]
    [SerializeField] private AudioClip buttonHover;
    [SerializeField] private AudioClip buttonClick;
    [SerializeField] private AudioClip menuOpen;
    [SerializeField] private AudioClip menuClose;

    [Header("Dialogue")]
    [SerializeField] private AudioClip dialogueStart;
    [SerializeField] private AudioClip dialogueAdvance;
    [SerializeField] private AudioClip dialogueEnd;
    [SerializeField, Tooltip("Короткий звук при появлении текста диалога.")]
    private AudioClip dialogueTyping;
    [SerializeField, Range(0f, 1f), Tooltip("Громкость печати относительно общей громкости эффектов.")]
    private float dialogueTypingVolume = 1f;

    [Header("Quests")]
    [SerializeField] private AudioClip questReceived;
    [SerializeField] private AudioClip questCompleted;

    [Header("Сбор ресурсов и верфь")]
    [SerializeField, Tooltip("Удар топора при подтверждённой рубке.")]
    private AudioClip woodChop;
    [SerializeField, Tooltip("Заброс после подтверждения ручной рыбалки.")]
    private AudioClip fishingCast;
    [SerializeField, Tooltip("Успешный улов с берега или у рыбаков.")]
    private AudioClip fishCaught;
    [SerializeField, Tooltip("Сбор смолы с доступной поляны.")]
    private AudioClip resinGather;
    [SerializeField, Tooltip("Завершённый заказ на верфи.")]
    private AudioClip yardOrder;

    [Header("World Actions")]
    [SerializeField] private AudioClip construction;
    [SerializeField] private AudioClip constructionFailed;
    [SerializeField] private AudioClip removal;
    [SerializeField] private AudioClip resourceGain;
    [SerializeField] private AudioClip resourceSpend;
    [SerializeField] private AudioClip shipDeparture;
    [SerializeField] private AudioClip mapOpen;
    [SerializeField] private AudioClip mapClose;

    [Header("Levels")]
    [SerializeField, Range(0f, 1f)] private float sfxVolume = 1f;

    private Coroutine musicFade;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        if (sfxSource == null) sfxSource = gameObject.AddComponent<AudioSource>();
        if (musicSource == null) musicSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        musicSource.playOnAwake = false;
        musicSource.loop = true;

        PlayBackgroundMusic();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void PlayBackgroundMusic()
    {
        if (musicSource == null || backgroundMusic == null) return;
        if (musicSource.clip == backgroundMusic)
        {
            if (!musicSource.isPlaying) musicSource.Play();
            return;
        }
        if (musicFade != null) StopCoroutine(musicFade);
        musicFade = StartCoroutine(FadeToMusic(backgroundMusic));
    }

    public void StopBackgroundMusic()
    {
        if (musicFade != null) StopCoroutine(musicFade);
        musicFade = StartCoroutine(FadeMusicToVolume(0f, true));
    }

    private IEnumerator FadeToMusic(AudioClip clip)
    {
        yield return FadeMusicToVolume(0f, false);
        musicSource.clip = clip;
        musicSource.volume = 0f;
        musicSource.Play();
        yield return FadeMusicToVolume(backgroundMusicVolume, false);
        musicFade = null;
    }

    private IEnumerator FadeMusicToVolume(float target, bool stopAfter)
    {
        float start = musicSource.volume;
        float elapsed = 0f;
        float duration = Mathf.Max(0f, musicFadeSeconds);
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            musicSource.volume = Mathf.Lerp(start, target, duration <= 0f ? 1f : elapsed / duration);
            yield return null;
        }
        musicSource.volume = target;
        if (stopAfter && musicSource.isPlaying) musicSource.Stop();
    }

    private static void Sfx(AudioClip clip, float volume = 1f)
    {
        if (Instance == null || Instance.sfxSource == null || clip == null) return;
        Instance.sfxSource.PlayOneShot(clip, Instance.sfxVolume * Mathf.Clamp01(volume));
    }

    public static void DialogueTyping()
    {
        if (Instance != null) Sfx(Instance.dialogueTyping, Instance.dialogueTypingVolume);
    }

    public static void WoodChop() => Sfx(Instance?.woodChop);
    public static void FishCaught() => Sfx(Instance?.fishCaught);
    public static void ResinGather() => Sfx(Instance?.resinGather);
    public static void YardOrder() => Sfx(Instance?.yardOrder);

    public static void ManualFishingCaught()
    {
        var audio = Instance;
        if (audio == null) return;
        if (audio.fishingCast == null)
        {
            FishCaught();
            return;
        }

        Sfx(audio.fishingCast);
        if (audio.fishCaught != null)
            audio.StartCoroutine(audio.PlayCatchAfterCast(audio.fishingCast.length));
    }

    private IEnumerator PlayCatchAfterCast(float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        FishCaught();
    }

    public static void ButtonHover() => Sfx(Instance?.buttonHover);
    public static void ButtonClick() => Sfx(Instance?.buttonClick);
    public static void MenuOpen() => Sfx(Instance?.menuOpen);
    public static void MenuClose() => Sfx(Instance?.menuClose);
    public static void DialogueStart() => Sfx(Instance?.dialogueStart);
    public static void DialogueAdvance() => Sfx(Instance?.dialogueAdvance);
    public static void DialogueEnd() => Sfx(Instance?.dialogueEnd);
    public static void QuestReceived() => Sfx(Instance?.questReceived);
    public static void QuestCompleted() => Sfx(Instance?.questCompleted);
    public static void Construction() => Sfx(Instance?.construction);
    public static void ConstructionFailed() => Sfx(Instance?.constructionFailed);
    public static void Removal() => Sfx(Instance?.removal);
    public static void ResourceGain() => Sfx(Instance?.resourceGain);
    public static void ResourceSpend() => Sfx(Instance?.resourceSpend);
    public static void ShipDeparture() => Sfx(Instance?.shipDeparture);
    public static void MapOpen() => Sfx(Instance?.mapOpen);
    public static void MapClose() => Sfx(Instance?.mapClose);

    public static void AddButtonFeedback(Button button)
    {
        if (button == null || button.GetComponent<UIButtonFeedback>() != null) return;
        button.gameObject.AddComponent<UIButtonFeedback>();
    }
}
