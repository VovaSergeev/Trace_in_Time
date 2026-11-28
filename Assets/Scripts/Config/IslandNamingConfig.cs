using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Archipelago/Имена островов", fileName = "IslandNamingConfig")]
public sealed class IslandNamingConfig : ScriptableObject
{
    [Serializable]
    internal sealed class Values
    {
        [SerializeField, Tooltip("Первые корни островных названий. При пустом списке используются последние корни. Порядок влияет на имена по сиду.")]
        private string[] nameStarts =
        {
            "Аль", "Брай", "Вед", "Гар", "Дор", "Зар", "Кай", "Лин",
            "Мер", "Нор", "Оль", "Ран", "Сей", "Тар", "Ур", "Фен"
        };
        [SerializeField, Tooltip("Последние корни островных названий. При пустом списке используются первые корни. Порядок влияет на имена по сиду.")]
        private string[] nameEnds =
        {
            "ара", "вик", "гор", "дан", "ида", "мар", "нар", "рин",
            "са", "тай", "тер", "тор", "уна", "фар", "хта", "эль"
        };

        private const string UnnamedIsland = "Безымянный остров";

        internal string NameFor(uint index)
        {
            if (nameStarts.Length == 0)
                return nameEnds.Length > 0 ? nameEnds[index % (uint)nameEnds.Length] : UnnamedIsland;
            if (nameEnds.Length == 0)
                return nameStarts[index % (uint)nameStarts.Length];

            ulong combinations = (ulong)nameStarts.Length * (ulong)nameEnds.Length;
            ulong slot = index % combinations;
            return nameStarts[slot / (ulong)nameEnds.Length] + nameEnds[slot % (ulong)nameEnds.Length];
        }

        internal Values Validated(ConfigValidation check)
        {
            var copy = (Values)MemberwiseClone();
            copy.nameStarts = ValidRoots(nameStarts, nameof(nameStarts), check);
            copy.nameEnds = ValidRoots(nameEnds, nameof(nameEnds), check);

            if (copy.nameStarts.Length == 0)
                check.Report(nameof(nameStarts), "0 корней",
                    copy.nameEnds.Length == 0 ? UnnamedIsland : nameof(nameEnds), "пустой набор допустим", false);
            if (copy.nameEnds.Length == 0 && copy.nameStarts.Length > 0)
                check.Report(nameof(nameEnds), "0 корней", nameof(nameStarts), "пустой набор допустим", false);
            return copy;
        }

        private static string[] ValidRoots(string[] roots, string field, ConfigValidation check)
        {
            if (roots == null || roots.Length == 0) return Array.Empty<string>();
            var values = Array.FindAll(roots, root => !string.IsNullOrWhiteSpace(root));
            if (values.Length != roots.Length)
                check.Report(field, roots.Length, values.Length, "пропущены пустые строки");
            return values;
        }
    }

    [SerializeField, Tooltip("Параметры этого профиля.")]
    private Values settings = new Values();

    internal static readonly Values Defaults = new Values().Validated(new ConfigValidation(nameof(IslandNamingConfig)));
    [NonSerialized] private Values validated;

    internal Values Settings => validated ??= settings != null
        ? settings.Validated(new ConfigValidation(nameof(IslandNamingConfig), this))
        : Defaults;

    private void OnValidate() => validated = null;
}
