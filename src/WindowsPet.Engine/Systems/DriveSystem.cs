using WindowsPet.Domain.Enums;
using WindowsPet.Domain.Models;
using PetDriveType = WindowsPet.Domain.Enums.DriveType;

namespace WindowsPet.Engine.Systems;

public static class DriveSystem
{
    public static void UpdateDrives(PetState state, PetDNA dna, double deltaSeconds)
    {
        // Hunger always increases over time
        state.Hunger = Math.Clamp(state.Hunger + dna.HungerRate * deltaSeconds, 0.0, 1.0);

        // Energy decreases when awake, increases when sleeping
        if (state.IsAsleep)
        {
            state.Energy = Math.Clamp(state.Energy + dna.EnergyDecayRate * 2.0 * deltaSeconds, 0.0, 1.0);
        }
        else
        {
            state.Energy = Math.Clamp(state.Energy - dna.EnergyDecayRate * deltaSeconds, 0.0, 1.0);
        }

        // Boredom increases over time, reduced when exploring or playing
        double boredomMultiplier = 1.0;
        if (state.CurrentGoal == GoalType.Explore || state.CurrentGoal == GoalType.Play)
        {
            boredomMultiplier = -0.5; // Boredom decreases during fun activities
        }
        state.Boredom = Math.Clamp(state.Boredom + dna.BoredomRate * boredomMultiplier * deltaSeconds, 0.0, 1.0);

        // Attachment slowly decays if not interacted with
        double secondsSinceInteraction = (DateTime.UtcNow - state.LastInteraction).TotalSeconds;
        if (secondsSinceInteraction > 30.0)
        {
            double decayRate = 0.001 * deltaSeconds;
            state.Attachment = Math.Clamp(state.Attachment - decayRate, 0.0, 1.0);
        }

        // Update eating/sleeping flags based on current goal
        state.IsEating = state.CurrentGoal == GoalType.Eat;
        state.IsAsleep = state.CurrentGoal == GoalType.Sleep;
    }

    public static Dictionary<PetDriveType, double> CalculateUrgencies(PetState state, PetDNA dna)
    {
        var urgencies = new Dictionary<PetDriveType, double>();

        // Hunger urgency rises sharply when hunger > 0.7
        double hungerUrgency = state.Hunger;
        if (state.Hunger > 0.7)
        {
            hungerUrgency = 0.7 + (state.Hunger - 0.7) * 3.0; // Sharp rise
        }
        urgencies[PetDriveType.Hunger] = Math.Clamp(hungerUrgency, 0.0, 1.0);

        // Sleep urgency rises when energy < 0.3
        double sleepUrgency = 1.0 - state.Energy;
        if (state.Energy < 0.3)
        {
            sleepUrgency = 0.7 + (0.3 - state.Energy) * 3.0; // Sharp rise
        }
        urgencies[PetDriveType.Sleep] = Math.Clamp(sleepUrgency, 0.0, 1.0);

        // Curiosity based on boredom + dna.BaseCuriosity
        double curiosityUrgency = (state.Boredom * 0.6) + (dna.BaseCuriosity * 0.4);
        urgencies[PetDriveType.Curiosity] = Math.Clamp(curiosityUrgency, 0.0, 1.0);

        // Attachment urgency based on time since last interaction
        double secondsSinceInteraction = (DateTime.UtcNow - state.LastInteraction).TotalSeconds;
        double attachmentUrgency = Math.Min(secondsSinceInteraction / 120.0, 1.0) * dna.BaseSociability;
        urgencies[PetDriveType.Attachment] = Math.Clamp(attachmentUrgency, 0.0, 1.0);

        // Comfort based on distance from nest
        double dx = state.PositionX - dna.FavoriteNestX;
        double dy = state.PositionY - dna.FavoriteNestY;
        double distFromNest = Math.Sqrt(dx * dx + dy * dy);
        double comfortUrgency = Math.Min(distFromNest / 500.0, 1.0) * 0.5;
        urgencies[PetDriveType.Comfort] = Math.Clamp(comfortUrgency, 0.0, 1.0);

        // Boredom urgency
        urgencies[PetDriveType.Boredom] = Math.Clamp(state.Boredom, 0.0, 1.0);

        return urgencies;
    }

    public static void UpdateComfortArousal(PetState state, PetDNA dna, double deltaSeconds)
    {
        // Comfort slowly drifts toward a baseline based on safety
        double comfortTarget = state.IsInNest ? 0.8 : 0.4;
        if (state.Trust > 0.5) comfortTarget += 0.1;
        state.Comfort += (comfortTarget - state.Comfort) * 0.01 * deltaSeconds;
        state.Comfort = Math.Clamp(state.Comfort, 0.0, 1.0);

        // Arousal decays toward baseline over time
        double arousalDecay = 0.005 * deltaSeconds;
        double arousalTarget = 0.1 + state.Boredom * 0.2;
        if (state.CurrentGoal == GoalType.Play) arousalTarget = 0.6;
        state.Arousal += (arousalTarget - state.Arousal) * 0.02 * deltaSeconds;
        state.Arousal = Math.Clamp(state.Arousal, 0.0, 1.0);
    }

    public static void UpdateMood(PetState state, double deltaSeconds)
    {
        // Derive mood type from combination of drives
        double secondsSinceInteraction = (DateTime.UtcNow - state.LastInteraction).TotalSeconds;

        if (state.IsAsleep)
            state.CurrentMood = MoodType.Sleepy;
        else if (state.Hunger > 0.75)
            state.CurrentMood = MoodType.Hungry;
        else if (state.Energy < 0.25)
            state.CurrentMood = MoodType.Sleepy;
        else if (secondsSinceInteraction > 120.0 && state.Attachment > 0.3)
            state.CurrentMood = MoodType.Lonely;
        else if (state.Boredom > 0.7 && state.Energy > 0.5)
            state.CurrentMood = MoodType.Playful;
        else if (state.Mood < 0.3)
            state.CurrentMood = MoodType.Sad;
        else if (state.Mood > 0.7 && state.Boredom < 0.3)
            state.CurrentMood = MoodType.Happy;
        else if (state.Boredom > 0.5)
            state.CurrentMood = MoodType.Anxious;
        else
            state.CurrentMood = MoodType.Content;

        // Always update the numeric mood value based on drives
        double moodTarget = 0.5;
        moodTarget += (1.0 - state.Hunger) * 0.15;
        moodTarget += state.Energy * 0.12;
        moodTarget += (1.0 - state.Boredom) * 0.12;
        moodTarget += state.Attachment * 0.08;
        moodTarget += state.Comfort * 0.1;
        moodTarget += state.Trust * 0.08;

        // Smoothly approach target mood
        state.Mood += (moodTarget - state.Mood) * 0.05;
        state.Mood = Math.Clamp(state.Mood, 0.0, 1.0);
    }
}
