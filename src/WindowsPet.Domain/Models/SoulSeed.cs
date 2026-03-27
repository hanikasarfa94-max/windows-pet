using System.Text.Json.Serialization;

namespace WindowsPet.Domain.Models;

/// <summary>
/// The initial prior / temperament seed of the soul.
/// Not a fixed destiny — just the starting point from which
/// the soul grows through interaction and training.
/// Think of it as "what the creature was like before it met anyone."
/// </summary>
public class SoulSeed
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];

    [JsonPropertyName("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // ── Initial temperament priors (0.0–1.0) ──

    /// <summary>How readily the soul approaches vs withdraws.</summary>
    [JsonPropertyName("approachTendency")]
    public double ApproachTendency { get; set; } = 0.5;

    /// <summary>How easily the soul becomes anxious or tense.</summary>
    [JsonPropertyName("nervousness")]
    public double Nervousness { get; set; } = 0.3;

    /// <summary>How much the soul seeks novelty and exploration.</summary>
    [JsonPropertyName("curiosity")]
    public double Curiosity { get; set; } = 0.5;

    /// <summary>How quickly the soul forms attachment bonds.</summary>
    [JsonPropertyName("bondingSpeed")]
    public double BondingSpeed { get; set; } = 0.4;

    /// <summary>How expressive the soul is (utterance frequency tendency).</summary>
    [JsonPropertyName("expressiveness")]
    public double Expressiveness { get; set; } = 0.5;

    /// <summary>How quickly the soul recovers from negative experiences.</summary>
    [JsonPropertyName("resilience")]
    public double Resilience { get; set; } = 0.5;

    /// <summary>How strongly the soul gravitates toward its nest/home.</summary>
    [JsonPropertyName("nestAffinity")]
    public double NestAffinity { get; set; } = 0.5;

    public static SoulSeed CreateDefault()
    {
        var rng = new Random();
        // Each soul starts slightly different
        return new SoulSeed
        {
            ApproachTendency = 0.4 + rng.NextDouble() * 0.2,
            Nervousness = 0.2 + rng.NextDouble() * 0.2,
            Curiosity = 0.4 + rng.NextDouble() * 0.2,
            BondingSpeed = 0.3 + rng.NextDouble() * 0.2,
            Expressiveness = 0.4 + rng.NextDouble() * 0.2,
            Resilience = 0.4 + rng.NextDouble() * 0.2,
            NestAffinity = 0.4 + rng.NextDouble() * 0.2,
        };
    }
}
