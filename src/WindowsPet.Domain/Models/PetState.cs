using System.Text.Json.Serialization;
using WindowsPet.Domain.Enums;

namespace WindowsPet.Domain.Models;

public class PetState
{
    [JsonPropertyName("hunger")]
    public double Hunger { get; set; }

    [JsonPropertyName("energy")]
    public double Energy { get; set; }

    [JsonPropertyName("mood")]
    public double Mood { get; set; }

    [JsonPropertyName("boredom")]
    public double Boredom { get; set; }

    [JsonPropertyName("attachment")]
    public double Attachment { get; set; }

    [JsonPropertyName("trust")]
    public double Trust { get; set; }

    [JsonPropertyName("comfort")]
    public double Comfort { get; set; }

    [JsonPropertyName("arousal")]
    public double Arousal { get; set; }

    [JsonPropertyName("isInNest")]
    public bool IsInNest { get; set; }

    [JsonPropertyName("userMode")]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public UserMode UserMode { get; set; }

    [JsonPropertyName("positionX")]
    public double PositionX { get; set; }

    [JsonPropertyName("positionY")]
    public double PositionY { get; set; }

    [JsonPropertyName("facing")]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public FacingDirection Facing { get; set; }

    [JsonPropertyName("currentAnimation")]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public AnimationState CurrentAnimation { get; set; }

    [JsonPropertyName("currentGoal")]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public GoalType CurrentGoal { get; set; }

    [JsonPropertyName("currentMood")]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public MoodType CurrentMood { get; set; }

    [JsonPropertyName("isAsleep")]
    public bool IsAsleep { get; set; }

    [JsonPropertyName("isEating")]
    public bool IsEating { get; set; }

    [JsonPropertyName("lastFed")]
    public DateTime LastFed { get; set; }

    [JsonPropertyName("lastPetted")]
    public DateTime LastPetted { get; set; }

    [JsonPropertyName("lastInteraction")]
    public DateTime LastInteraction { get; set; }

    [JsonPropertyName("sessionStart")]
    public DateTime SessionStart { get; set; }

    [JsonPropertyName("totalTicksLived")]
    public long TotalTicksLived { get; set; }

    [JsonPropertyName("daysSurvived")]
    public int DaysSurvived { get; set; }

    public static PetState CreateDefault()
    {
        var now = DateTime.UtcNow;
        return new PetState
        {
            Hunger = 0.3,
            Energy = 0.8,
            Mood = 0.7,
            Boredom = 0.2,
            Attachment = 0.1,
            Trust = 0.3,
            Comfort = 0.6,
            Arousal = 0.2,
            IsInNest = false,
            UserMode = UserMode.Normal,
            PositionX = 960,
            PositionY = 540,
            Facing = FacingDirection.Right,
            CurrentAnimation = AnimationState.Idle,
            CurrentGoal = GoalType.Idle,
            CurrentMood = MoodType.Content,
            IsAsleep = false,
            IsEating = false,
            LastFed = now,
            LastPetted = now,
            LastInteraction = now,
            SessionStart = now,
            TotalTicksLived = 0,
            DaysSurvived = 0
        };
    }
}
