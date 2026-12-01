using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public sealed partial class StoryOpeningPanel
{
    [Header("Warehouse")]
    [SerializeField] private RectTransform warehouseGrid;
    [SerializeField] private StockSlot[] warehouseSlots;
    [SerializeField] private Color normalStock, fullStock;

    [Header("Icons")]
    [SerializeField] private IconSlot[] icons;

    private readonly Dictionary<string, StockSlot> stocksByKey = new();
    private readonly Dictionary<string, IconSlot> iconsByKey = new();

    [System.Serializable]
    private sealed class StockSlot
    {
        public string key;
        public RectTransform root;
        public Text amount, delivery;
    }

    [System.Serializable]
    private sealed class IconSlot
    {
        public string key;
        public Texture2D brief, harbor;
    }

    private void BindIconsAndWarehouse()
    {
        foreach (var slot in warehouseSlots) stocksByKey.Add(slot.key, slot);
        foreach (var icon in icons) iconsByKey.Add(icon.key, icon);
    }

    private Texture2D IconTexture(string key, bool harborOnly = false)
    {
        if (string.IsNullOrEmpty(key)) return null;
        string building = key.StartsWith("Building.", System.StringComparison.Ordinal)
            ? key.Substring("Building.".Length)
            : key is "House" or "Warehouse" or "Mill" or "Port" or "Planks" ? key : null;
        if (building != null && blueprintByKey.TryGetValue(building, out var model) &&
            model.picture.texture is Texture2D preview)
            return preview;
        if (!iconsByKey.TryGetValue(key, out var art)) return null;
        return harborOnly ? art.harbor : art.brief != null ? art.brief : art.harbor;
    }

    public void StockGrid()
    {
        foreach (var slot in warehouseSlots) slot.root.gameObject.SetActive(false);
        warehouseGrid.gameObject.SetActive(true);
    }

    public void StockTile(string key, int quantity, string delivery, bool soldOut)
    {
        var slot = stocksByKey[key];
        slot.amount.text = quantity.ToString();
        slot.amount.color = soldOut ? fullStock : normalStock;
        slot.delivery.text = delivery;
        slot.delivery.gameObject.SetActive(delivery != null);
        slot.root.gameObject.SetActive(true);
    }
}