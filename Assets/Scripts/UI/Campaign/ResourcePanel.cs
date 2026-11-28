
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ResourcePanel : MonoBehaviour
{
    public enum ResourceType
    {
        Amount,  
        Unique   
    }

    [Serializable]
    public class Resource
    {
        [Header("Основные настройки")]
        public string id;
        public string displayName;
        public ResourceType type;

        [Header("Количественный ресурс")]
        public int amount;
        public TMP_Text amountText;

        [Header("Единичный ресурс")]
        public bool owned;
        public Image icon;
        public Sprite checkSprite;
        public Sprite crossSprite;
    }

    [Header("Список ресурсов")]
    public List<Resource> resources = new List<Resource>();

    [Header("Настройки")]
    public bool preventNegative = true;

    private Dictionary<string, Resource> resourceDictionary =
        new Dictionary<string, Resource>();

    private void Awake()
    {
        InitializeResources();
        UpdateAllUI();
    }





    private void InitializeResources()
    {
        resourceDictionary.Clear();

        foreach (Resource resource in resources)
        {
            if (string.IsNullOrEmpty(resource.id))
            {
                Debug.LogWarning("Resource has empty ID!", this);
                continue;
            }

            if (resourceDictionary.ContainsKey(resource.id))
            {
                Debug.LogWarning(
                    $"Duplicate resource ID: {resource.id}", this);
                continue;
            }

            resourceDictionary.Add(resource.id, resource);
        }
    }





    public void AddResource(Resource resource)
    {
        if (resource == null || string.IsNullOrEmpty(resource.id))
            return;

        if (resourceDictionary.ContainsKey(resource.id))
        {
            Debug.LogWarning($"Resource already exists: {resource.id}");
            return;
        }

        resources.Add(resource);
        resourceDictionary.Add(resource.id, resource);

        UpdateResourceUI(resource.id);
    }

    public void RemoveResource(string id)
    {
        if (!resourceDictionary.TryGetValue(id, out Resource resource))
            return;

        resources.Remove(resource);
        resourceDictionary.Remove(id);
    }





    public void AddAmount(string id, int value)
    {
        if (!TryGetResource(id, ResourceType.Amount, out Resource resource))
            return;

        resource.amount += value;

        if (preventNegative)
            resource.amount = Mathf.Max(0, resource.amount);

        UpdateResourceUI(resource);
    }

    public void RemoveAmount(string id, int value)
    {
        AddAmount(id, -Mathf.Abs(value));
    }

    public void SetAmount(string id, int value)
    {
        if (!TryGetResource(id, ResourceType.Amount, out Resource resource))
            return;

        resource.amount = preventNegative ? Mathf.Max(0, value) : value;

        UpdateResourceUI(resource);
    }

    public int GetAmount(string id)
    {
        if (!TryGetResource(id, ResourceType.Amount, out Resource resource))
            return 0;

        return resource.amount;
    }





    public void SetOwned(string id, bool value)
    {
        if (!TryGetResource(id, ResourceType.Unique, out Resource resource))
            return;

        resource.owned = value;

        UpdateResourceUI(resource);
    }

    public void GiveUnique(string id)
    {
        SetOwned(id, true);
    }

    public void RemoveUnique(string id)
    {
        SetOwned(id, false);
    }

    public bool HasResource(string id)
    {
        if (!TryGetResource(id, ResourceType.Unique, out Resource resource))
            return false;

        return resource.owned;
    }





    public void UpdateAllUI()
    {
        foreach (Resource resource in resources)
        {
            UpdateResourceUI(resource.id);
        }
    }

    private void UpdateResourceUI(string id)
    {
        if (resourceDictionary.TryGetValue(id, out Resource resource))
            UpdateResourceUI(resource);
    }

    private void UpdateResourceUI(Resource resource)
    {

        if (resource.type == ResourceType.Amount)
        {
            if (resource.amountText != null)
                resource.amountText.text = resource.amount.ToString();
        }
        else if (resource.type == ResourceType.Unique)
        {
            if (resource.icon != null)
            {
                resource.icon.sprite = resource.owned
                    ? resource.checkSprite
                    : resource.crossSprite;
            }
        }
    }





    private bool TryGetResource(
        string id,
        ResourceType expectedType,
        out Resource resource)
    {
        if (resourceDictionary.TryGetValue(id, out resource))
        {
            if (resource.type == expectedType)
                return true;

            Debug.LogWarning(
                $"Resource '{id}' has wrong type! Expected: {expectedType}");
        }

        return false;
    }
}
