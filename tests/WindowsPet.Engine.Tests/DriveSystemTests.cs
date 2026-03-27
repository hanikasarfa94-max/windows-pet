using WindowsPet.Domain.Enums;
using WindowsPet.Domain.Models;
using WindowsPet.Engine.Systems;
using Xunit;
using PetDriveType = WindowsPet.Domain.Enums.DriveType;

namespace WindowsPet.Engine.Tests;

public class DriveSystemTests
{
    private static PetDNA DefaultDna() => PetDNA.CreateDefault();
    private static PetState DefaultState() => PetState.CreateDefault();

    // ── UpdateDrives ────────────────────────────────────────────────

    [Fact]
    public void UpdateDrives_HungerIncreasesOverTime()
    {
        var state = DefaultState();
        var dna = DefaultDna();
        double hungerBefore = state.Hunger;

        DriveSystem.UpdateDrives(state, dna, deltaSeconds: 10.0);

        Assert.True(state.Hunger > hungerBefore,
            $"Hunger should increase from {hungerBefore} but was {state.Hunger}");
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(5.0)]
    [InlineData(60.0)]
    public void UpdateDrives_HungerIncreasesProportionallyWithTime(double delta)
    {
        var state = DefaultState();
        var dna = DefaultDna();
        double hungerBefore = state.Hunger;

        DriveSystem.UpdateDrives(state, dna, delta);

        double expectedIncrease = dna.HungerRate * delta;
        double actualIncrease = state.Hunger - hungerBefore;

        // If not clamped, the increase should match the rate * delta
        if (hungerBefore + expectedIncrease <= 1.0)
        {
            Assert.Equal(expectedIncrease, actualIncrease, precision: 8);
        }
        else
        {
            // Clamped at 1.0
            Assert.Equal(1.0, state.Hunger, precision: 8);
        }
    }

    [Fact]
    public void UpdateDrives_EnergyDecreasesWhenAwake()
    {
        var state = DefaultState();
        state.IsAsleep = false;
        var dna = DefaultDna();
        double energyBefore = state.Energy;

        DriveSystem.UpdateDrives(state, dna, deltaSeconds: 10.0);

        Assert.True(state.Energy < energyBefore,
            $"Energy should decrease when awake, was {energyBefore} now {state.Energy}");
    }

    [Fact]
    public void UpdateDrives_EnergyIncreasesWhenSleeping()
    {
        var state = DefaultState();
        state.IsAsleep = true;
        state.CurrentGoal = GoalType.Sleep; // UpdateDrives sets IsAsleep based on goal
        state.Energy = 0.3;
        var dna = DefaultDna();
        double energyBefore = state.Energy;

        DriveSystem.UpdateDrives(state, dna, deltaSeconds: 10.0);

        // After UpdateDrives, IsAsleep is recalculated from CurrentGoal.
        // Since CurrentGoal == Sleep, IsAsleep remains true on next call.
        // But the energy calc happens before the flag update, using the IsAsleep value at entry.
        Assert.True(state.Energy > energyBefore,
            $"Energy should increase when sleeping, was {energyBefore} now {state.Energy}");
    }

    [Fact]
    public void UpdateDrives_BoredomIncreasesOverTime()
    {
        var state = DefaultState();
        state.CurrentGoal = GoalType.Idle; // Not exploring or playing
        var dna = DefaultDna();
        double boredomBefore = state.Boredom;

        DriveSystem.UpdateDrives(state, dna, deltaSeconds: 10.0);

        Assert.True(state.Boredom > boredomBefore,
            $"Boredom should increase, was {boredomBefore} now {state.Boredom}");
    }

    [Fact]
    public void UpdateDrives_BoredomDecreasesWhenExploring()
    {
        var state = DefaultState();
        state.CurrentGoal = GoalType.Explore;
        state.Boredom = 0.5;
        var dna = DefaultDna();

        DriveSystem.UpdateDrives(state, dna, deltaSeconds: 10.0);

        Assert.True(state.Boredom < 0.5,
            $"Boredom should decrease while exploring, was 0.5 now {state.Boredom}");
    }

    [Fact]
    public void UpdateDrives_BoredomDecreasesWhenPlaying()
    {
        var state = DefaultState();
        state.CurrentGoal = GoalType.Play;
        state.Boredom = 0.5;
        var dna = DefaultDna();

        DriveSystem.UpdateDrives(state, dna, deltaSeconds: 10.0);

        Assert.True(state.Boredom < 0.5,
            $"Boredom should decrease while playing, was 0.5 now {state.Boredom}");
    }

    [Fact]
    public void UpdateDrives_ValuesClampedToZeroOne_UpperBound()
    {
        var state = DefaultState();
        state.Hunger = 0.99;
        state.Boredom = 0.99;
        var dna = DefaultDna();

        // Large delta to push values over 1.0
        DriveSystem.UpdateDrives(state, dna, deltaSeconds: 1000.0);

        Assert.InRange(state.Hunger, 0.0, 1.0);
        Assert.InRange(state.Energy, 0.0, 1.0);
        Assert.InRange(state.Boredom, 0.0, 1.0);
    }

    [Fact]
    public void UpdateDrives_ValuesClampedToZeroOne_LowerBound()
    {
        var state = DefaultState();
        state.Energy = 0.01;
        state.Boredom = 0.01;
        state.CurrentGoal = GoalType.Explore; // Boredom multiplier is negative
        state.IsAsleep = false;
        var dna = DefaultDna();

        DriveSystem.UpdateDrives(state, dna, deltaSeconds: 1000.0);

        Assert.InRange(state.Hunger, 0.0, 1.0);
        Assert.InRange(state.Energy, 0.0, 1.0);
        Assert.InRange(state.Boredom, 0.0, 1.0);
    }

    // ── CalculateUrgencies ──────────────────────────────────────────

    [Fact]
    public void CalculateUrgencies_HighHungerProducesHighHungerUrgency()
    {
        var state = DefaultState();
        state.Hunger = 0.9;
        var dna = DefaultDna();

        var urgencies = DriveSystem.CalculateUrgencies(state, dna);

        Assert.True(urgencies[PetDriveType.Hunger] >= 0.7,
            $"High hunger (0.9) should produce high urgency, got {urgencies[PetDriveType.Hunger]}");
    }

    [Fact]
    public void CalculateUrgencies_LowEnergyProducesHighSleepUrgency()
    {
        var state = DefaultState();
        state.Energy = 0.1;
        var dna = DefaultDna();

        var urgencies = DriveSystem.CalculateUrgencies(state, dna);

        Assert.True(urgencies[PetDriveType.Sleep] >= 0.7,
            $"Low energy (0.1) should produce high sleep urgency, got {urgencies[PetDriveType.Sleep]}");
    }

    [Fact]
    public void CalculateUrgencies_HighBoredomProducesHighBoredomUrgency()
    {
        var state = DefaultState();
        state.Boredom = 0.9;
        var dna = DefaultDna();

        var urgencies = DriveSystem.CalculateUrgencies(state, dna);

        Assert.True(urgencies[PetDriveType.Boredom] >= 0.7,
            $"High boredom should produce high boredom urgency, got {urgencies[PetDriveType.Boredom]}");
    }

    [Fact]
    public void CalculateUrgencies_ContainsAllDriveTypes()
    {
        var state = DefaultState();
        var dna = DefaultDna();

        var urgencies = DriveSystem.CalculateUrgencies(state, dna);

        Assert.Contains(PetDriveType.Hunger, urgencies.Keys);
        Assert.Contains(PetDriveType.Sleep, urgencies.Keys);
        Assert.Contains(PetDriveType.Curiosity, urgencies.Keys);
        Assert.Contains(PetDriveType.Attachment, urgencies.Keys);
        Assert.Contains(PetDriveType.Comfort, urgencies.Keys);
        Assert.Contains(PetDriveType.Boredom, urgencies.Keys);
    }

    [Fact]
    public void CalculateUrgencies_AllValuesInZeroOneRange()
    {
        var state = DefaultState();
        state.Hunger = 0.95;
        state.Energy = 0.05;
        state.Boredom = 0.95;
        var dna = DefaultDna();

        var urgencies = DriveSystem.CalculateUrgencies(state, dna);

        foreach (var kvp in urgencies)
        {
            Assert.InRange(kvp.Value, 0.0, 1.0);
        }
    }

    // ── UpdateMood ──────────────────────────────────────────────────

    [Fact]
    public void UpdateMood_SleepingPetIsSleepy()
    {
        var state = DefaultState();
        state.IsAsleep = true;

        DriveSystem.UpdateMood(state, 0.1);

        Assert.Equal(MoodType.Sleepy, state.CurrentMood);
    }

    [Fact]
    public void UpdateMood_HighHungerProducesHungryMood()
    {
        var state = DefaultState();
        state.Hunger = 0.8;
        state.IsAsleep = false;

        DriveSystem.UpdateMood(state, 0.1);

        Assert.Equal(MoodType.Hungry, state.CurrentMood);
    }

    [Fact]
    public void UpdateMood_LowEnergyProducesSleepyMood()
    {
        var state = DefaultState();
        state.Energy = 0.2;
        state.Hunger = 0.3; // Not hungry enough to trigger Hungry
        state.IsAsleep = false;

        DriveSystem.UpdateMood(state, 0.1);

        Assert.Equal(MoodType.Sleepy, state.CurrentMood);
    }

    [Fact]
    public void UpdateMood_LowMoodProducesSadMood()
    {
        var state = DefaultState();
        state.Mood = 0.2;
        state.IsAsleep = false;
        state.Hunger = 0.3;
        state.Energy = 0.5;
        state.Boredom = 0.3;
        state.Attachment = 0.1;
        state.LastInteraction = DateTime.UtcNow; // Recent interaction, no lonely

        DriveSystem.UpdateMood(state, 0.1);

        Assert.Equal(MoodType.Sad, state.CurrentMood);
    }

    [Fact]
    public void UpdateMood_HighMoodLowBoredomProducesHappyMood()
    {
        var state = DefaultState();
        state.Mood = 0.8;
        state.IsAsleep = false;
        state.Hunger = 0.3;
        state.Energy = 0.6;
        state.Boredom = 0.2;
        state.Attachment = 0.1;
        state.LastInteraction = DateTime.UtcNow;

        DriveSystem.UpdateMood(state, 0.1);

        Assert.Equal(MoodType.Happy, state.CurrentMood);
    }

    [Fact]
    public void UpdateMood_HighBoredomHighEnergyProducesPlayfulMood()
    {
        var state = DefaultState();
        state.Boredom = 0.8;
        state.Energy = 0.7;
        state.IsAsleep = false;
        state.Hunger = 0.3;
        state.Mood = 0.5;
        state.Attachment = 0.1;
        state.LastInteraction = DateTime.UtcNow;

        DriveSystem.UpdateMood(state, 0.1);

        Assert.Equal(MoodType.Playful, state.CurrentMood);
    }

    [Fact]
    public void UpdateMood_DefaultStateProducesContentOrHappy()
    {
        var state = DefaultState();
        // Default: Hunger=0.3, Energy=0.8, Mood=0.7, Boredom=0.2
        state.LastInteraction = DateTime.UtcNow;

        DriveSystem.UpdateMood(state, 0.1);

        // With Mood=0.7 and Boredom=0.2, should be Happy
        Assert.True(
            state.CurrentMood == MoodType.Happy || state.CurrentMood == MoodType.Content,
            $"Expected Happy or Content but got {state.CurrentMood}");
    }
}
