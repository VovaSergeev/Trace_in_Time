using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Archipelago/Поручения/Каталог старейшины", fileName = "ElderOrderCatalog")]
public sealed class ElderOrderCatalog : ScriptableObject
{
    [SerializeField, Tooltip("Поручения в том порядке, в котором они участвуют в выборе по сиду. Добавляйте новые записи в конец.")]
    private ElderOrderDefinition[] orders = Array.Empty<ElderOrderDefinition>();

    internal IReadOnlyList<ElderOrderDefinition> Orders => orders;
}
