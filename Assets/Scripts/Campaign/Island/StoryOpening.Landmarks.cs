using System.Collections.Generic;
using UnityEngine;

public sealed partial class StoryOpening
{
    [SerializeField] private Transform villageAnchor;
    [SerializeField] private Transform fixedLandmarks;
    [SerializeField, Tooltip("Объект сломанного причала, размещённый в сцене.")]
    private Transform damagedYardScene;
    [SerializeField] private Light campfireLight;

    private readonly Dictionary<string, Queue<Transform>> landmarkSlots = new();

    private void PrepareFixedLandmarks()
    {
        landmarkSlots.Clear();
        if (fixedLandmarks == null) return;
        foreach (Transform slot in fixedLandmarks)
        {
            slot.gameObject.SetActive(false);
            if (slot == campfireScene || slot == damagedYardScene) continue;
            if (!landmarkSlots.TryGetValue(slot.name, out var slots))
                landmarkSlots.Add(slot.name, slots = new Queue<Transform>());
            slots.Enqueue(slot);
        }
        fixedLandmarks.gameObject.SetActive(true);
    }

    private bool TakeLandmark(string key, int cell, out Transform model)
    {
        model = null;
        if (!landmarkSlots.TryGetValue(key, out var slots) || slots.Count == 0) return false;
        model = slots.Dequeue();
        model.position = world.CellPosition(cell);
        model.gameObject.SetActive(true);
        TrackLandmark(model.gameObject, cell);
        return true;
    }

    private static bool IsFixedModel(string label) => label is
        "Дом старейшины" or "Старейшина" or "Помощник племени" or "Машина времени" or
        "Рынок" or "Дым над деревней" or "Смоляной пень" or "Смола" or
        "Лесоруб племени" or "Рабочий племени";
}
