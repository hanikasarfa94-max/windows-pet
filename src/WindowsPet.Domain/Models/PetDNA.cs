using System.Text.Json.Serialization;

namespace WindowsPet.Domain.Models;

public class PetDNA
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = "Pixel";

    [JsonPropertyName("baseCuriosity")]
    public double BaseCuriosity { get; set; }

    [JsonPropertyName("baseSociability")]
    public double BaseSociability { get; set; }

    [JsonPropertyName("baseEnergy")]
    public double BaseEnergy { get; set; }

    [JsonPropertyName("hungerRate")]
    public double HungerRate { get; set; }

    [JsonPropertyName("energyDecayRate")]
    public double EnergyDecayRate { get; set; }

    [JsonPropertyName("boredomRate")]
    public double BoredomRate { get; set; }

    [JsonPropertyName("favoriteNestX")]
    public double FavoriteNestX { get; set; }

    [JsonPropertyName("favoriteNestY")]
    public double FavoriteNestY { get; set; }

    [JsonPropertyName("bornAt")]
    public DateTime BornAt { get; set; }

    [JsonPropertyName("personality")]
    public string Personality { get; set; } = "curious wanderer";

    public static PetDNA CreateDefault()
    {
        return new PetDNA
        {
            Name = "Pixel",
            BaseCuriosity = 0.5,
            BaseSociability = 0.5,
            BaseEnergy = 0.7,
            HungerRate = 0.003,
            EnergyDecayRate = 0.002,
            BoredomRate = 0.004,
            FavoriteNestX = 960,
            FavoriteNestY = 540,
            BornAt = DateTime.UtcNow,
            Personality = "curious wanderer"
        };
    }
}
