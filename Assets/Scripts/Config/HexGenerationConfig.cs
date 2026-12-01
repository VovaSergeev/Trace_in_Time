using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Archipelago/Генерация мира", fileName = "HexGenerationConfig")]
public sealed class HexGenerationConfig : ScriptableObject
{
    internal enum Compatibility { Standard, Main, Preview, SceneFallback }


    [SerializeField, HideInInspector] private Compatibility compatibility;
    [Serializable]
    internal sealed class Values
    {
        [Header("Размеры карты")]
        [SerializeField, Tooltip("Ширина прямоугольной сетки в гексах.")] private int mapWidth = 18;
        [SerializeField, Tooltip("Высота прямоугольной сетки в гексах.")] private int mapHeight = 18;

        [Header("Острова")]
        [SerializeField, Tooltip("Число участков суши, размещаемых генератором.")] private int islandCount = 6;
        [SerializeField, Tooltip("Нижняя граница радиуса острова в мировых единицах.")] private float minIslandRadius = 3.5f;
        [SerializeField, Tooltip("Верхняя граница радиуса острова в мировых единицах.")] private float maxIslandRadius = 8f;
        [SerializeField, Tooltip("Вклад острова в высоту рельефа в старом генераторе.")] private float islandStrength = 1.25f;
        [SerializeField, Tooltip("Неровность берегового контура.")] private float islandIrregularity = 0.8f;

        [Header("Скальные группы")]
        [SerializeField, Tooltip("Минимум отдельных групп скал на острове.")] private int minRockGroups = 4;
        [SerializeField, Tooltip("Максимум отдельных групп скал на острове.")] private int maxRockGroups = 5;
        [SerializeField, Tooltip("Максимум соседних скальных клеток в одной группе.")] private int maxRockGroupSize = 5;

        [Header("Высоты")]
        [SerializeField, Tooltip("Доля максимальной высоты, занятая морем в старом генераторе.")] private float seaLevel = 0.35f;
        [SerializeField, Tooltip("Верхняя высота рельефа.")] private float maxHeight = 2.5f;
        [SerializeField, Tooltip("Порог воды.")] private float waterHeight = -0.1f;
        [SerializeField, Tooltip("Порог песка. В едином мире это также базовая высота кромки.")] private float sandHeight = 0.3f;
        [SerializeField, Tooltip("Порог травы в старом генераторе.")] private float grassHeight = 0.8f;
        [SerializeField, Tooltip("Порог леса в старом генераторе.")] private float forestHeight = 1.5f;
        [SerializeField, Tooltip("Порог каменной зоны в старом генераторе.")] private float stoneHeight = 2.2f;

        [Header("Сид")]
        [SerializeField, Tooltip("Исходный сид при первом создании мира без сохранения. При загрузке используется сид сохранения.")] private int seed = 100000000;
        [SerializeField, Tooltip("Включительная нижняя граница случайных сидов новой кампании и сброса мира.")] private int randomSeedMin = 100000000;
        [SerializeField, Tooltip("Исключительная верхняя граница случайных сидов новой кампании и сброса мира.")] private int randomSeedMaxExclusive = 1000000000;

        internal int MapWidth => mapWidth;
        internal int MapHeight => mapHeight;
        internal int IslandCount => islandCount;
        internal float MinIslandRadius => minIslandRadius;
        internal float MaxIslandRadius => maxIslandRadius;
        internal float IslandStrength => islandStrength;
        internal float IslandIrregularity => islandIrregularity;
        internal int MinRockGroups => minRockGroups;
        internal int MaxRockGroups => maxRockGroups;
        internal int MaxRockGroupSize => maxRockGroupSize;
        internal float SeaLevel => seaLevel;
        internal float MaxHeight => maxHeight;
        internal float WaterHeight => waterHeight;
        internal float SandHeight => sandHeight;
        internal float GrassHeight => grassHeight;
        internal float ForestHeight => forestHeight;
        internal float StoneHeight => stoneHeight;
        internal int Seed => seed;
        internal int RandomSeedMin => randomSeedMin;
        internal int RandomSeedMaxExclusive => randomSeedMaxExclusive;

        internal static Values FromComponent(int width, int height, int count, float radiusMin, float radiusMax,
            float strength, float irregularity, float sea, float heightLimit, float water, float sand, float grass,
            float forest, float stone, int initialSeed)
        {
            return new Values {
                mapWidth = width, mapHeight = height, islandCount = count, minIslandRadius = radiusMin,
                maxIslandRadius = radiusMax, islandStrength = strength, islandIrregularity = irregularity,
                seaLevel = sea, maxHeight = heightLimit, waterHeight = water, sandHeight = sand,
                grassHeight = grass, forestHeight = forest, stoneHeight = stone, seed = initialSeed
            };
        }

        private static float PreviousHeight(float height) =>
            BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(height) - 1);

        private static float NextHeight(float height) =>
            height == 0f ? float.Epsilon : BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(height) + 1);

        private void ValidateHeights(ConfigValidation check, Compatibility mode)
        {
            bool fromScene = mode == Compatibility.SceneFallback;
            bool keepWater = ((mode == Compatibility.Main || fromScene) && waterHeight == -.22f) ||
                ((mode == Compatibility.Preview || fromScene) && waterHeight == -.46f) ||
                (fromScene && waterHeight == -.1f);
            bool keepStone = (mode == Compatibility.Preview || fromScene)
                && maxHeight == 2.5f && stoneHeight == 2.63f;


            float minimumHeight = BitConverter.Int32BitsToSingle(4);
            maxHeight = check.AtLeast(maxHeight, nameof(maxHeight), minimumHeight);
            float forestCeiling = keepStone ? maxHeight : PreviousHeight(maxHeight);
            float grassCeiling = PreviousHeight(forestCeiling);
            float sandCeiling = PreviousHeight(grassCeiling);
            const string ordering = "пороги должны строго возрастать и быть в диапазоне высот";

            if (!keepWater)
                waterHeight = check.Range(waterHeight, nameof(waterHeight), 0f, PreviousHeight(sandCeiling), ordering);
            sandHeight = check.Range(sandHeight, nameof(sandHeight), waterHeight < 0f ? 0f : NextHeight(waterHeight), sandCeiling, ordering);
            grassHeight = check.Range(grassHeight, nameof(grassHeight), NextHeight(sandHeight), grassCeiling, ordering);
            forestHeight = check.Range(forestHeight, nameof(forestHeight), NextHeight(grassHeight), forestCeiling, ordering);
            if (!keepStone)
                stoneHeight = check.Range(stoneHeight, nameof(stoneHeight), NextHeight(forestHeight), maxHeight, ordering);
            seaLevel = check.Range(seaLevel, nameof(seaLevel), 0f, maxHeight);
        }

        internal Values Validated(ConfigValidation check, Compatibility mode)
        {
            var copy = (Values)MemberwiseClone();
            bool fromScene = mode == Compatibility.SceneFallback;
            copy.mapWidth = check.Range(mapWidth, nameof(mapWidth), fromScene && mapWidth == 18 ? 18 : 20, 500);
            copy.mapHeight = check.Range(mapHeight, nameof(mapHeight), fromScene && mapHeight == 18 ? 18 : 20, 500);
            copy.islandCount = check.Range(islandCount, nameof(islandCount), 1, 50);
            copy.minIslandRadius = check.Range(minIslandRadius, nameof(minIslandRadius), 1f, 100f);
            copy.maxIslandRadius = check.Range(maxIslandRadius, nameof(maxIslandRadius), copy.minIslandRadius, 100f);
            copy.islandStrength = check.AtLeast(islandStrength, nameof(islandStrength));
            copy.islandIrregularity = check.AtLeast(islandIrregularity, nameof(islandIrregularity));
            copy.minRockGroups = check.Range(minRockGroups, nameof(minRockGroups), 1, 20);
            copy.maxRockGroups = check.Range(maxRockGroups, nameof(maxRockGroups), copy.minRockGroups, 20);
            copy.maxRockGroupSize = check.Range(maxRockGroupSize, nameof(maxRockGroupSize), 1, 12);
            copy.ValidateHeights(check, mode);
            copy.randomSeedMin = check.Range(randomSeedMin, nameof(randomSeedMin), int.MinValue, int.MaxValue - 2);
            copy.randomSeedMaxExclusive = check.AtLeast(randomSeedMaxExclusive, nameof(randomSeedMaxExclusive), copy.randomSeedMin + 2);
            return copy;
        }
    }

    [SerializeField, Tooltip("Параметры этого профиля.")]
    private Values settings = new Values();

    private static readonly Values Defaults = new Values().Validated(
        new ConfigValidation(nameof(HexGenerationConfig)), Compatibility.SceneFallback);
    [NonSerialized] private Values validated;

    internal Values Settings => validated ??= settings != null
        ? settings.Validated(new ConfigValidation(nameof(HexGenerationConfig), this), compatibility)
        : Defaults;

    internal static Values ResolveComponent(Values values, UnityEngine.Object context)
    {
        return values.Validated(new ConfigValidation(nameof(HexGenerationConfig), context), Compatibility.SceneFallback);
    }

    private void OnValidate() => validated = null;
}
