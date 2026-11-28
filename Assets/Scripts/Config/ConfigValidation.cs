using System.Globalization;
using UnityEngine;

internal readonly struct ConfigValidation
{

    internal const float MinimumPositive = .01f;

    private readonly string config;
    private readonly Object context;

    internal ConfigValidation(string config, Object context = null)
    {
        this.config = config;
        this.context = context;
    }

    internal int Range(int input, string field, int min, int max)
    {
        int result = Mathf.Clamp(input, min, max);
        if (result != input) Report(field, input, result, $"допустимый диапазон {min}..{max}");
        return result;
    }

    internal int AtLeast(int input, string field, int min = 0)
    {
        int result = Mathf.Max(input, min);
        if (result != input) Report(field, input, result, $"минимум {min}");
        return result;
    }

    internal float Range(float input, string field, float min, float max, string reason = null)
    {
        float result = float.IsNaN(input) ? min : Mathf.Clamp(input, min, max);
        if (result != input)
            Report(field, input, result, reason ?? $"допустимый диапазон {Number(min)}..{Number(max)}");
        return result;
    }

    internal float AtLeast(float input, string field, float min = 0f)
    {
        if (float.IsPositiveInfinity(input))
            return Range(input, field, min, min, "требуется конечное значение");
        return Range(input, field, min, float.MaxValue,
            $"требуется конечное значение не меньше {Number(min)}");
    }

    internal float Positive(float input, string field)
    {
        if (float.IsFinite(input) && input > 0f) return input;
        Report(field, input, MinimumPositive, "требуется конечное значение больше 0");
        return MinimumPositive;
    }

    internal void Report(string field, object input, object result, string reason, bool warning = true)
    {
        string message = $"[ConfigValidation] {config}.{field} | вход {Format(input)} | зажато {Format(result)} | причина {reason}";
        if (warning) Debug.LogWarning(message, context);
        else Debug.Log(message, context);
    }

    private static string Number(float value) => value.ToString("R", CultureInfo.InvariantCulture);

    private static string Format(object value) => value is float number ? Number(number)
        : value is System.IFormattable item ? item.ToString(null, CultureInfo.InvariantCulture)
        : value?.ToString() ?? "null";
}
