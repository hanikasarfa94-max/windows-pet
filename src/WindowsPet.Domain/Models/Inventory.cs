using System.Text.Json.Serialization;

namespace WindowsPet.Domain.Models;

public class InventoryEntry
{
    [JsonPropertyName("itemName")]
    public string ItemName { get; set; } = string.Empty;

    [JsonPropertyName("count")]
    public int Count { get; set; }

    [JsonPropertyName("acquiredAt")]
    public DateTime AcquiredAt { get; set; }
}

public class Inventory
{
    [JsonPropertyName("entries")]
    public List<InventoryEntry> Entries { get; set; } = new();

    public void AddItem(string itemName, int count = 1)
    {
        var existing = Entries.Find(e => e.ItemName == itemName);
        if (existing != null)
        {
            existing.Count += count;
        }
        else
        {
            Entries.Add(new InventoryEntry
            {
                ItemName = itemName,
                Count = count,
                AcquiredAt = DateTime.UtcNow
            });
        }
    }

    public bool RemoveItem(string itemName, int count = 1)
    {
        var existing = Entries.Find(e => e.ItemName == itemName);
        if (existing == null || existing.Count < count)
            return false;

        existing.Count -= count;
        if (existing.Count <= 0)
            Entries.Remove(existing);

        return true;
    }

    public bool HasItem(string itemName)
    {
        return Entries.Exists(e => e.ItemName == itemName && e.Count > 0);
    }

    public int GetCount(string itemName)
    {
        var existing = Entries.Find(e => e.ItemName == itemName);
        return existing?.Count ?? 0;
    }
}
