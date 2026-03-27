using WindowsPet.Domain.Models;

namespace WindowsPet.Engine.Systems;

public static class MemorySystem
{
    private const int MaxMemories = 100;

    public static void RecordEvent(List<MemoryItem> memories, string eventType, string detail, double valence)
    {
        var item = new MemoryItem
        {
            Timestamp = DateTime.UtcNow,
            EventType = eventType,
            Detail = detail,
            EmotionalValence = Math.Clamp(valence, -1.0, 1.0)
        };

        memories.Add(item);

        // Keep only the last MaxMemories entries (FIFO)
        while (memories.Count > MaxMemories)
        {
            memories.RemoveAt(0);
        }
    }

    public static List<MemoryItem> GetRecentMemories(List<MemoryItem> memories, int count = 10)
    {
        if (memories.Count <= count)
        {
            return new List<MemoryItem>(memories);
        }

        return memories.GetRange(memories.Count - count, count);
    }

    public static double CalculateOverallSentiment(List<MemoryItem> memories, int recentCount = 20)
    {
        if (memories.Count == 0)
        {
            return 0.0; // Neutral if no memories
        }

        var recent = memories.Count <= recentCount
            ? memories
            : memories.GetRange(memories.Count - recentCount, recentCount);

        double sum = 0;
        foreach (var item in recent)
        {
            sum += item.EmotionalValence;
        }

        return sum / recent.Count;
    }
}
