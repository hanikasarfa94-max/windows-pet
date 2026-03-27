using WindowsPet.Domain.Models;
using WindowsPet.Engine.Systems;
using Xunit;

namespace WindowsPet.Engine.Tests;

public class MemorySystemTests
{
    // ── RecordEvent ─────────────────────────────────────────────────

    [Fact]
    public void RecordEvent_AddsMemoryToList()
    {
        var memories = new List<MemoryItem>();

        MemorySystem.RecordEvent(memories, "test", "something happened", 0.5);

        Assert.Single(memories);
        Assert.Equal("test", memories[0].EventType);
        Assert.Equal("something happened", memories[0].Detail);
        Assert.Equal(0.5, memories[0].EmotionalValence, precision: 8);
    }

    [Fact]
    public void RecordEvent_SetsTimestamp()
    {
        var memories = new List<MemoryItem>();
        var before = DateTime.UtcNow;

        MemorySystem.RecordEvent(memories, "test", "detail", 0.0);

        var after = DateTime.UtcNow;
        Assert.InRange(memories[0].Timestamp, before, after);
    }

    [Fact]
    public void RecordEvent_ClampsValenceToNegativeOne()
    {
        var memories = new List<MemoryItem>();

        MemorySystem.RecordEvent(memories, "test", "very negative", -5.0);

        Assert.Equal(-1.0, memories[0].EmotionalValence, precision: 8);
    }

    [Fact]
    public void RecordEvent_ClampsValenceToPositiveOne()
    {
        var memories = new List<MemoryItem>();

        MemorySystem.RecordEvent(memories, "test", "very positive", 5.0);

        Assert.Equal(1.0, memories[0].EmotionalValence, precision: 8);
    }

    [Fact]
    public void RecordEvent_MemoriesCappedAt100()
    {
        var memories = new List<MemoryItem>();

        // Add 110 memories
        for (int i = 0; i < 110; i++)
        {
            MemorySystem.RecordEvent(memories, "event", $"item {i}", 0.1);
        }

        Assert.Equal(100, memories.Count);
    }

    [Fact]
    public void RecordEvent_OldestMemoriesRemovedFirst()
    {
        var memories = new List<MemoryItem>();

        for (int i = 0; i < 105; i++)
        {
            MemorySystem.RecordEvent(memories, "event", $"item {i}", 0.1);
        }

        // The first 5 items (0-4) should be removed, oldest remaining is "item 5"
        Assert.Equal("item 5", memories[0].Detail);
        Assert.Equal("item 104", memories[^1].Detail);
        Assert.Equal(100, memories.Count);
    }

    [Fact]
    public void RecordEvent_MultipleEventsPreserveOrder()
    {
        var memories = new List<MemoryItem>();

        MemorySystem.RecordEvent(memories, "first", "detail1", 0.1);
        MemorySystem.RecordEvent(memories, "second", "detail2", 0.2);
        MemorySystem.RecordEvent(memories, "third", "detail3", 0.3);

        Assert.Equal(3, memories.Count);
        Assert.Equal("first", memories[0].EventType);
        Assert.Equal("second", memories[1].EventType);
        Assert.Equal("third", memories[2].EventType);
    }

    // ── GetRecentMemories ───────────────────────────────────────────

    [Fact]
    public void GetRecentMemories_ReturnsCorrectCount()
    {
        var memories = new List<MemoryItem>();
        for (int i = 0; i < 20; i++)
        {
            MemorySystem.RecordEvent(memories, "event", $"item {i}", 0.1);
        }

        var recent = MemorySystem.GetRecentMemories(memories, count: 5);

        Assert.Equal(5, recent.Count);
    }

    [Fact]
    public void GetRecentMemories_ReturnsMostRecentItems()
    {
        var memories = new List<MemoryItem>();
        for (int i = 0; i < 20; i++)
        {
            MemorySystem.RecordEvent(memories, "event", $"item {i}", 0.1);
        }

        var recent = MemorySystem.GetRecentMemories(memories, count: 3);

        Assert.Equal("item 17", recent[0].Detail);
        Assert.Equal("item 18", recent[1].Detail);
        Assert.Equal("item 19", recent[2].Detail);
    }

    [Fact]
    public void GetRecentMemories_ReturnsAllWhenFewerThanCount()
    {
        var memories = new List<MemoryItem>();
        MemorySystem.RecordEvent(memories, "event", "only one", 0.5);

        var recent = MemorySystem.GetRecentMemories(memories, count: 10);

        Assert.Single(recent);
        Assert.Equal("only one", recent[0].Detail);
    }

    [Fact]
    public void GetRecentMemories_ReturnsEmptyListForEmptyMemories()
    {
        var memories = new List<MemoryItem>();

        var recent = MemorySystem.GetRecentMemories(memories, count: 10);

        Assert.Empty(recent);
    }

    [Fact]
    public void GetRecentMemories_DefaultCountIsTen()
    {
        var memories = new List<MemoryItem>();
        for (int i = 0; i < 20; i++)
        {
            MemorySystem.RecordEvent(memories, "event", $"item {i}", 0.1);
        }

        var recent = MemorySystem.GetRecentMemories(memories);

        Assert.Equal(10, recent.Count);
    }

    [Fact]
    public void GetRecentMemories_ReturnsNewListNotReference()
    {
        var memories = new List<MemoryItem>();
        MemorySystem.RecordEvent(memories, "event", "test", 0.1);

        var recent = MemorySystem.GetRecentMemories(memories, count: 10);

        // Modifying the returned list should not affect the original
        recent.Clear();
        Assert.Single(memories);
    }

    // ── CalculateOverallSentiment ───────────────────────────────────

    [Fact]
    public void CalculateOverallSentiment_EmptyMemoriesReturnsZero()
    {
        var memories = new List<MemoryItem>();

        double sentiment = MemorySystem.CalculateOverallSentiment(memories);

        Assert.Equal(0.0, sentiment, precision: 8);
    }

    [Fact]
    public void CalculateOverallSentiment_AveragesValence()
    {
        var memories = new List<MemoryItem>();
        MemorySystem.RecordEvent(memories, "good", "detail", 0.8);
        MemorySystem.RecordEvent(memories, "bad", "detail", -0.2);

        double sentiment = MemorySystem.CalculateOverallSentiment(memories);

        // (0.8 + -0.2) / 2 = 0.3
        Assert.Equal(0.3, sentiment, precision: 8);
    }

    [Fact]
    public void CalculateOverallSentiment_AllPositiveReturnsPositive()
    {
        var memories = new List<MemoryItem>();
        for (int i = 0; i < 5; i++)
        {
            MemorySystem.RecordEvent(memories, "good", "detail", 0.6);
        }

        double sentiment = MemorySystem.CalculateOverallSentiment(memories);

        Assert.Equal(0.6, sentiment, precision: 8);
    }

    [Fact]
    public void CalculateOverallSentiment_AllNegativeReturnsNegative()
    {
        var memories = new List<MemoryItem>();
        for (int i = 0; i < 5; i++)
        {
            MemorySystem.RecordEvent(memories, "bad", "detail", -0.4);
        }

        double sentiment = MemorySystem.CalculateOverallSentiment(memories);

        Assert.Equal(-0.4, sentiment, precision: 8);
    }

    [Fact]
    public void CalculateOverallSentiment_OnlyConsidersRecentCount()
    {
        var memories = new List<MemoryItem>();

        // Add 10 negative memories
        for (int i = 0; i < 10; i++)
        {
            MemorySystem.RecordEvent(memories, "bad", "old", -1.0);
        }

        // Add 5 positive memories
        for (int i = 0; i < 5; i++)
        {
            MemorySystem.RecordEvent(memories, "good", "new", 1.0);
        }

        // With recentCount=5, only the 5 positive memories should be averaged
        double sentiment = MemorySystem.CalculateOverallSentiment(memories, recentCount: 5);

        Assert.Equal(1.0, sentiment, precision: 8);
    }

    [Fact]
    public void CalculateOverallSentiment_DefaultRecentCountIsTwenty()
    {
        var memories = new List<MemoryItem>();

        // Add 30 memories, first 10 negative, last 20 all +0.5
        for (int i = 0; i < 10; i++)
        {
            MemorySystem.RecordEvent(memories, "old", "detail", -1.0);
        }
        for (int i = 0; i < 20; i++)
        {
            MemorySystem.RecordEvent(memories, "recent", "detail", 0.5);
        }

        double sentiment = MemorySystem.CalculateOverallSentiment(memories);

        // Default count = 20, so only the last 20 (+0.5 each)
        Assert.Equal(0.5, sentiment, precision: 8);
    }

    [Fact]
    public void CalculateOverallSentiment_SingleMemory()
    {
        var memories = new List<MemoryItem>();
        MemorySystem.RecordEvent(memories, "event", "detail", 0.75);

        double sentiment = MemorySystem.CalculateOverallSentiment(memories);

        Assert.Equal(0.75, sentiment, precision: 8);
    }
}
