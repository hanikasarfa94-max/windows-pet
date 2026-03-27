using WindowsPet.Domain.Enums;
using WindowsPet.Domain.Models;

namespace WindowsPet.Engine.Systems;

public static class UtteranceGenerator
{
    private static readonly Random _random = new();

    private static readonly Dictionary<MoodType, string[]> MoodUtterances = new()
    {
        [MoodType.Content] = new[] { "~", "miu", "mrrp", "*purr*", "miu~" },
        [MoodType.Happy] = new[] { "miu!", "miu~!", "*purr*", "mrrp!", "miu miu~" },
        [MoodType.Sad] = new[] { "miu...", "...", "mm...", "miu.." },
        [MoodType.Anxious] = new[] { "mi..u?", "...", "*fidget*", "miu...?" },
        [MoodType.Playful] = new[] { "miu!", "miu miu!", "nyaa!", "*bounce*", "miu~!" },
        [MoodType.Sleepy] = new[] { "zzz..", "*yawn*", "mi..u..zzz", "zzz..." },
        [MoodType.Hungry] = new[] { "miu...", "miu! miu!", "miuuu...", "*miu*" },
        [MoodType.Lonely] = new[] { "...miu?", "miu...", "*look around*", "miu~?" }
    };

    private static readonly Dictionary<GoalType, string[]> GoalUtterances = new()
    {
        [GoalType.Idle] = new[] { "...", "miu", "~" },
        [GoalType.Wander] = new[] { "*trot trot*", "miu~", "~" },
        [GoalType.Eat] = new[] { "*munch*", "nom nom", "miu~" },
        [GoalType.Rest] = new[] { "*stretch*", "miu..~", "mm~" },
        [GoalType.Sleep] = new[] { "zzz..", "zzz...", "*snore*" },
        [GoalType.Explore] = new[] { "miu!", "miu?", "!", "miu~?" },
        [GoalType.SeekAttention] = new[] { "miu!", "miu~!", "mrrp!", "miu miu" },
        [GoalType.ReturnToNest] = new[] { "miu~", "*trot*", "miu..home" },
        [GoalType.Play] = new[] { "miu~!", "miu miu!", "miu!", "*zoom*" },
        [GoalType.Groom] = new[] { "*lick lick*", "miu~", "*grooming*" }
    };

    public static string? TryGenerateUtterance(PetState state, PetGoal? goal, LlmModulation? modulation,
        SoulState? soulState = null)
    {
        // If modulation has a speech intent, always use it
        if (modulation?.SpeechIntent != null)
        {
            string intent = modulation.SpeechIntent;
            modulation.SpeechIntent = null; // Consume the speech intent
            return intent;
        }

        // Soul expressiveness modulates utterance chance
        double utteranceChance = 0.05;
        if (soulState != null)
        {
            // Willingness and learned expressiveness increase chance
            utteranceChance = 0.03 + soulState.Willingness * 0.04;
        }

        if (_random.NextDouble() > utteranceChance)
        {
            return null;
        }

        // Try soul-learned expressions first (20% chance if available)
        if (soulState != null && _random.NextDouble() < 0.2)
        {
            string? learned = TryGetLearnedExpression(soulState, goal);
            if (learned != null) return learned;
        }

        // Pick from goal-specific pool first, then mood pool
        string[] pool;
        if (goal != null && GoalUtterances.TryGetValue(goal.Type, out string[]? goalPool))
        {
            // 60% chance to use goal pool, 40% mood pool
            if (_random.NextDouble() < 0.6)
            {
                pool = goalPool;
            }
            else
            {
                pool = GetMoodPool(state.CurrentMood);
            }
        }
        else
        {
            pool = GetMoodPool(state.CurrentMood);
        }

        return pool[_random.Next(pool.Length)];
    }

    private static string? TryGetLearnedExpression(SoulState soulState, PetGoal? goal)
    {
        // Try goal-specific learned expressions
        if (goal != null)
        {
            string goalTag = goal.Type.ToString().ToLowerInvariant();
            if (soulState.LearnedExpressions.TryGetValue(goalTag, out var goalExprs) && goalExprs.Count > 0)
            {
                return goalExprs[_random.Next(goalExprs.Count)];
            }
        }

        // Try general learned expressions
        if (soulState.LearnedExpressions.TryGetValue("general", out var generalExprs) && generalExprs.Count > 0)
        {
            return generalExprs[_random.Next(generalExprs.Count)];
        }

        return null;
    }

    private static string[] GetMoodPool(MoodType mood)
    {
        if (MoodUtterances.TryGetValue(mood, out string[]? pool))
        {
            return pool;
        }
        return new[] { "...", "~", "hmm" };
    }
}
