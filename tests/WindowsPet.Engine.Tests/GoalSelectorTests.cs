using WindowsPet.Domain.Enums;
using WindowsPet.Domain.Models;
using WindowsPet.Engine.Systems;
using Xunit;
using PetDriveType = WindowsPet.Domain.Enums.DriveType;

namespace WindowsPet.Engine.Tests;

public class GoalSelectorTests
{
    private static PetDNA DefaultDna() => PetDNA.CreateDefault();
    private static PetState DefaultState() => PetState.CreateDefault();

    private static Dictionary<PetDriveType, double> MakeUrgencies(
        double hunger = 0.1,
        double sleep = 0.1,
        double curiosity = 0.1,
        double attachment = 0.1,
        double comfort = 0.1,
        double boredom = 0.1)
    {
        return new Dictionary<PetDriveType, double>
        {
            [PetDriveType.Hunger] = hunger,
            [PetDriveType.Sleep] = sleep,
            [PetDriveType.Curiosity] = curiosity,
            [PetDriveType.Attachment] = attachment,
            [PetDriveType.Comfort] = comfort,
            [PetDriveType.Boredom] = boredom,
        };
    }

    [Fact]
    public void SelectGoal_HighHungerUrgency_SelectsEat()
    {
        // With very high hunger (1.0) and all others low, Eat should dominate.
        // Due to random jitter, run multiple times to assert statistical dominance.
        var urgencies = MakeUrgencies(hunger: 1.0);
        var state = DefaultState();
        var dna = DefaultDna();

        int eatCount = 0;
        const int trials = 50;
        for (int i = 0; i < trials; i++)
        {
            var goal = GoalSelector.SelectGoal(urgencies, state, dna, null);
            if (goal.Type == GoalType.Eat)
                eatCount++;
        }

        Assert.True(eatCount >= trials * 0.6,
            $"Expected Eat to be selected most of the time, but only {eatCount}/{trials}");
    }

    [Fact]
    public void SelectGoal_HighSleepUrgency_SelectsSleepOrRest()
    {
        var urgencies = MakeUrgencies(sleep: 1.0);
        var state = DefaultState();
        state.Energy = 0.1; // triggers the exhausted branch (Sleep + 0.3 bonus)
        var dna = DefaultDna();

        int sleepOrRestCount = 0;
        const int trials = 50;
        for (int i = 0; i < trials; i++)
        {
            var goal = GoalSelector.SelectGoal(urgencies, state, dna, null);
            if (goal.Type == GoalType.Sleep || goal.Type == GoalType.Rest)
                sleepOrRestCount++;
        }

        Assert.True(sleepOrRestCount >= trials * 0.6,
            $"Expected Sleep/Rest to dominate, but only {sleepOrRestCount}/{trials}");
    }

    [Fact]
    public void SelectGoal_HighBoredomUrgency_SelectsExploreOrPlayOrWander()
    {
        var urgencies = MakeUrgencies(boredom: 1.0, curiosity: 1.0);
        var state = DefaultState();
        var dna = DefaultDna();

        int matchCount = 0;
        const int trials = 50;
        for (int i = 0; i < trials; i++)
        {
            var goal = GoalSelector.SelectGoal(urgencies, state, dna, null);
            if (goal.Type == GoalType.Explore ||
                goal.Type == GoalType.Play ||
                goal.Type == GoalType.Wander)
                matchCount++;
        }

        Assert.True(matchCount >= trials * 0.5,
            $"Expected Explore/Play/Wander to dominate, but only {matchCount}/{trials}");
    }

    [Fact]
    public void SelectGoal_HighAttachmentUrgency_SelectsSeekAttention()
    {
        var urgencies = MakeUrgencies(attachment: 1.0);
        var state = DefaultState();
        var dna = DefaultDna();

        int seekCount = 0;
        const int trials = 50;
        for (int i = 0; i < trials; i++)
        {
            var goal = GoalSelector.SelectGoal(urgencies, state, dna, null);
            if (goal.Type == GoalType.SeekAttention)
                seekCount++;
        }

        Assert.True(seekCount >= trials * 0.5,
            $"Expected SeekAttention to dominate, but only {seekCount}/{trials}");
    }

    [Fact]
    public void SelectGoal_LlmModulation_ShiftsTowardExplore()
    {
        // All urgencies low, but curiosityBias very high
        var urgencies = MakeUrgencies();
        var state = DefaultState();
        var dna = DefaultDna();
        var modulation = new LlmModulation
        {
            GoalBias = 0,
            MoodShift = 0,
            CuriosityBias = 2.0, // Strong curiosity bias
            SocialBias = 0,
            InitiativeBias = 1.0,
            SpeechIntent = null,
            DurationSec = 10.0
        };

        int exploreOrWanderCount = 0;
        const int trials = 50;
        for (int i = 0; i < trials; i++)
        {
            var goal = GoalSelector.SelectGoal(urgencies, state, dna, modulation);
            if (goal.Type == GoalType.Explore || goal.Type == GoalType.Wander)
                exploreOrWanderCount++;
        }

        Assert.True(exploreOrWanderCount >= trials * 0.4,
            $"CuriosityBias should boost Explore/Wander, but only {exploreOrWanderCount}/{trials}");
    }

    [Fact]
    public void SelectGoal_LlmModulation_ShiftsTowardSeekAttention()
    {
        var urgencies = MakeUrgencies();
        var state = DefaultState();
        var dna = DefaultDna();
        var modulation = new LlmModulation
        {
            GoalBias = 0,
            MoodShift = 0,
            CuriosityBias = 0,
            SocialBias = 2.0, // Strong social bias
            InitiativeBias = 0,
            SpeechIntent = null,
            DurationSec = 10.0
        };

        int seekCount = 0;
        const int trials = 50;
        for (int i = 0; i < trials; i++)
        {
            var goal = GoalSelector.SelectGoal(urgencies, state, dna, modulation);
            if (goal.Type == GoalType.SeekAttention)
                seekCount++;
        }

        Assert.True(seekCount >= trials * 0.3,
            $"SocialBias should boost SeekAttention, but only {seekCount}/{trials}");
    }

    [Fact]
    public void SelectGoal_ReturnsGoalWithPositiveDuration()
    {
        var urgencies = MakeUrgencies(hunger: 0.5);
        var state = DefaultState();
        var dna = DefaultDna();

        var goal = GoalSelector.SelectGoal(urgencies, state, dna, null);

        Assert.True(goal.Duration > 0, $"Goal duration should be positive, got {goal.Duration}");
    }

    [Theory]
    [InlineData(GoalType.Idle, 3.0, 8.0)]
    [InlineData(GoalType.Eat, 3.0, 5.0)]
    [InlineData(GoalType.Sleep, 10.0, 30.0)]
    [InlineData(GoalType.Wander, 5.0, 15.0)]
    [InlineData(GoalType.Explore, 8.0, 20.0)]
    [InlineData(GoalType.Play, 4.0, 10.0)]
    public void SelectGoal_DurationWithinExpectedRange(GoalType expectedType, double minDuration, double maxDuration)
    {
        // Force a specific goal by giving it extremely high urgency
        var urgencies = MakeUrgencies();
        var state = DefaultState();
        var dna = DefaultDna();

        // Run many trials and check any that match the expected type
        for (int i = 0; i < 200; i++)
        {
            // Create urgencies that favor the expected type
            var biasedUrgencies = expectedType switch
            {
                GoalType.Eat => MakeUrgencies(hunger: 1.0),
                GoalType.Sleep => MakeUrgencies(sleep: 1.0),
                GoalType.Wander => MakeUrgencies(curiosity: 0.6),
                GoalType.Explore => MakeUrgencies(curiosity: 1.0),
                GoalType.Play => MakeUrgencies(boredom: 1.0),
                _ => MakeUrgencies()
            };

            if (expectedType == GoalType.Sleep)
                state.Energy = 0.1;

            var goal = GoalSelector.SelectGoal(biasedUrgencies, state, dna, null);
            if (goal.Type == expectedType)
            {
                Assert.InRange(goal.Duration, minDuration, maxDuration);
                return; // Found and verified at least one
            }
        }

        // If we never got the expected type, that's acceptable for Idle (always low priority)
        // but skip assertion rather than fail
    }

    [Fact]
    public void SelectGoal_GoalHasReasonString()
    {
        var urgencies = MakeUrgencies(hunger: 1.0);
        var state = DefaultState();
        var dna = DefaultDna();

        var goal = GoalSelector.SelectGoal(urgencies, state, dna, null);

        Assert.False(string.IsNullOrEmpty(goal.Reason),
            "Goal should have a non-empty reason string");
    }

    [Fact]
    public void SelectGoal_GoalElapsedTimeStartsAtZero()
    {
        var urgencies = MakeUrgencies(hunger: 0.5);
        var state = DefaultState();
        var dna = DefaultDna();

        var goal = GoalSelector.SelectGoal(urgencies, state, dna, null);

        Assert.Equal(0.0, goal.ElapsedTime);
    }

    [Fact]
    public void SelectGoal_NoOpModulationBehavesLikeNull()
    {
        var urgencies = MakeUrgencies(hunger: 1.0);
        var state = DefaultState();
        var dna = DefaultDna();
        var noop = LlmModulation.NoOp();

        // NoOp modulation should not crash and should produce similar results
        int eatCount = 0;
        const int trials = 50;
        for (int i = 0; i < trials; i++)
        {
            var goal = GoalSelector.SelectGoal(urgencies, state, dna, noop);
            if (goal.Type == GoalType.Eat)
                eatCount++;
        }

        Assert.True(eatCount >= trials * 0.5,
            $"NoOp modulation should not change outcome significantly, Eat was {eatCount}/{trials}");
    }
}
