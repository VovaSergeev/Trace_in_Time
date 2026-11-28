using UnityEngine;

[DisallowMultipleComponent]
public class SmoothOscillator : MonoBehaviour
{
    public enum TransitionType
    {
        Cosine,
        Triangle,
        CustomCurve
    }

    [Header("Scale Oscillation")]
    public bool scaleEnabled = true;

    [Header("Scale X")]
    public bool scaleXEnabled = true;
    public float scaleXAmplitude = 0.2f;
    public float scaleXSpeed = 1f;
    public TransitionType scaleXTransitionType = TransitionType.Cosine;
    public AnimationCurve scaleXCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

    [Header("Scale Y")]
    public bool scaleYEnabled = true;
    public float scaleYAmplitude = 0.2f;
    public float scaleYSpeed = 1f;
    public TransitionType scaleYTransitionType = TransitionType.Cosine;
    public AnimationCurve scaleYCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

    [Header("Sway Rotation")]
    public bool swayEnabled = true;
    public float swayAngle = 15f;
    public float swaySpeed = 1f;
    public TransitionType swayTransitionType = TransitionType.Cosine;
    public AnimationCurve swayCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

    [Header("Independent Time")]
    public float independentTimeScale = 1f;

    private Vector3 initialScale;
    private Quaternion initialRotation;
    private float independentTime;

    private void Awake()
    {
        initialScale = transform.localScale;
        initialRotation = transform.localRotation;
    }

    private void Update()
    {
        independentTime += Time.unscaledDeltaTime * independentTimeScale;

        Vector3 targetScale = initialScale;

        if (scaleEnabled)
        {
            if (scaleXEnabled)
            {
                float xT = EvaluateOscillation(independentTime, scaleXSpeed, scaleXTransitionType, scaleXCurve);
                targetScale.x = initialScale.x + scaleXAmplitude * (xT * 2f - 1f);
            }

            if (scaleYEnabled)
            {
                float yT = EvaluateOscillation(independentTime, scaleYSpeed, scaleYTransitionType, scaleYCurve);
                targetScale.y = initialScale.y + scaleYAmplitude * (yT * 2f - 1f);
            }

            transform.localScale = targetScale;
        }

        if (swayEnabled)
        {
            float swayT = EvaluateOscillation(independentTime, swaySpeed, swayTransitionType, swayCurve);
            float angle = Mathf.Lerp(-swayAngle, swayAngle, swayT);
            transform.localRotation = initialRotation * Quaternion.AngleAxis(angle, Vector3.forward);
        }
    }

    private float EvaluateOscillation(float time, float speed, TransitionType transitionType, AnimationCurve curve)
    {
        float phase = time * speed;
        switch (transitionType)
        {
            case TransitionType.Cosine:
                return (Mathf.Cos(phase) + 1f) * 0.5f;
            case TransitionType.Triangle:
                return Mathf.PingPong(phase / Mathf.PI, 1f);
            case TransitionType.CustomCurve:
                float t = Mathf.PingPong(phase / Mathf.PI, 1f);
                return curve.Evaluate(t);
            default:
                return (Mathf.Cos(phase) + 1f) * 0.5f;
        }
    }
}
