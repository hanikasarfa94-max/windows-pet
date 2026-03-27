using WindowsPet.Domain.Enums;
using WindowsPet.Domain.Models;
using PetDriveType = WindowsPet.Domain.Enums.DriveType;

namespace WindowsPet.Engine.Systems;

public static class GoalSelector
{
    private static readonly Random _random = new();

    public static PetGoal SelectGoal(
        Dictionary<PetDriveType, double> urgencies,
        PetState state,
        PetDNA dna,
        LlmModulation? modulation,
        SoulIntent? soulIntent = null)
    {
        var candidates = new List<(GoalType goal, double score, string reason)>();

        // Map drive urgencies to goal candidates
        if (urgencies.TryGetValue(PetDriveType.Hunger, out double hungerUrg))
        {
            candidates.Add((GoalType.Eat, hungerUrg, "feeling hungry"));
        }

        if (urgencies.TryGetValue(PetDriveType.Sleep, out double sleepUrg))
        {
            if (state.Energy < 0.15)
            {
                candidates.Add((GoalType.Sleep, sleepUrg + 0.3, "exhausted..."));
            }
            else
            {
                candidates.Add((GoalType.Rest, sleepUrg * 0.7, "a bit tired"));
                candidates.Add((GoalType.Sleep, sleepUrg, "tired..."));
            }
        }

        if (urgencies.TryGetValue(PetDriveType.Curiosity, out double curiosityUrg))
        {
            candidates.Add((GoalType.Explore, curiosityUrg, "bored, going exploring"));
            candidates.Add((GoalType.Wander, curiosityUrg * 0.6, "wandering around"));
        }

        if (urgencies.TryGetValue(PetDriveType.Attachment, out double attachUrg))
        {
            candidates.Add((GoalType.SeekAttention, attachUrg, "looking for company"));
        }

        if (urgencies.TryGetValue(PetDriveType.Comfort, out double comfortUrg))
        {
            candidates.Add((GoalType.ReturnToNest, comfortUrg, "heading home"));
        }

        if (urgencies.TryGetValue(PetDriveType.Boredom, out double boredomUrg))
        {
            candidates.Add((GoalType.Play, boredomUrg * 0.8, "feeling playful!"));
            candidates.Add((GoalType.Groom, boredomUrg * 0.4, "time to groom"));
        }

        // Always have idle as a low-priority fallback
        candidates.Add((GoalType.Idle, 0.1, "just chilling"));

        // Apply UserMode biases
        if (state.UserMode == UserMode.Quiet)
        {
            // Quiet mode: strongly bias toward calm, near-nest goals
            for (int i = 0; i < candidates.Count; i++)
            {
                var (goal, score, reason) = candidates[i];
                double adjusted = goal switch
                {
                    GoalType.Idle => score + 0.4,
                    GoalType.Rest => score + 0.35,
                    GoalType.Sleep => score + 0.3,
                    GoalType.ReturnToNest => score + 0.3,
                    GoalType.Groom => score + 0.2,
                    // Suppress active/noisy goals
                    GoalType.Play => score * 0.3,
                    GoalType.Explore => score * 0.4,
                    GoalType.Wander => score * 0.5,
                    GoalType.SeekAttention => score * 0.4,
                    _ => score
                };
                candidates[i] = (goal, Math.Max(0, adjusted), reason);
            }
        }
        else if (state.UserMode == UserMode.Affectionate)
        {
            // Affectionate mode: boost social and active goals
            for (int i = 0; i < candidates.Count; i++)
            {
                var (goal, score, reason) = candidates[i];
                double adjusted = goal switch
                {
                    GoalType.SeekAttention => score + 0.2,
                    GoalType.Play => score + 0.15,
                    GoalType.Wander => score + 0.1,
                    _ => score
                };
                candidates[i] = (goal, Math.Max(0, adjusted), reason);
            }
        }

        // Apply LLM modulation biases
        if (modulation != null)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                var (goal, score, reason) = candidates[i];
                double adjusted = score;

                // GoalBias boosts exploration and wandering goals
                if (goal == GoalType.Explore || goal == GoalType.Wander)
                    adjusted += modulation.CuriosityBias * 0.3;

                // SocialBias boosts attention-seeking
                if (goal == GoalType.SeekAttention)
                    adjusted += modulation.SocialBias * 0.3;

                // InitiativeBias boosts active goals
                if (goal == GoalType.Play || goal == GoalType.Explore)
                    adjusted += modulation.InitiativeBias * 0.2;

                // General goal bias shifts everything
                adjusted += modulation.GoalBias * 0.1;

                candidates[i] = (goal, Math.Max(0, adjusted), reason);
            }
        }

        // Apply Soul Intent biases — the soul's abstract desires influence goal selection
        if (soulIntent != null && !soulIntent.Consumed)
        {
            double soulWeight = soulIntent.Intensity * 0.4; // Soul influence strength
            for (int i = 0; i < candidates.Count; i++)
            {
                var (goal, score, reason) = candidates[i];
                double adjusted = score;

                adjusted += soulIntent.Type switch
                {
                    "approach" when goal == GoalType.SeekAttention => soulWeight,
                    "approach" when goal == GoalType.Wander => soulWeight * 0.3,
                    "retreat" when goal == GoalType.ReturnToNest => soulWeight,
                    "retreat" when goal == GoalType.Idle => soulWeight * 0.3,
                    "stay" when goal == GoalType.Idle => soulWeight * 0.5,
                    "stay" when goal == GoalType.Rest => soulWeight * 0.3,
                    "seekComfort" when goal == GoalType.ReturnToNest => soulWeight * 0.8,
                    "seekComfort" when goal == GoalType.Rest => soulWeight * 0.4,
                    "seekComfort" when goal == GoalType.Sleep => soulWeight * 0.3,
                    "observe" when goal == GoalType.Idle => soulWeight * 0.5,
                    "observe" when goal == GoalType.SeekAttention => soulWeight * 0.3,
                    "followBriefly" when goal == GoalType.SeekAttention => soulWeight * 0.6,
                    "followBriefly" when goal == GoalType.Wander => soulWeight * 0.3,
                    "remainDistant" when goal == GoalType.Explore => soulWeight * 0.4,
                    "remainDistant" when goal == GoalType.Wander => soulWeight * 0.3,
                    "remainDistant" when goal == GoalType.SeekAttention => -soulWeight * 0.5,
                    "guardNote" when goal == GoalType.ReturnToNest => soulWeight * 0.6,
                    "guardNote" when goal == GoalType.Idle => soulWeight * 0.3,
                    "respondSoftly" when goal == GoalType.Idle => soulWeight * 0.4,
                    "idle" => 0,
                    _ => 0
                };

                candidates[i] = (goal, Math.Max(0, adjusted), reason);
            }
        }

        // Add random jitter to prevent robotic behavior
        for (int i = 0; i < candidates.Count; i++)
        {
            var (goal, score, reason) = candidates[i];
            double jitter = (_random.NextDouble() - 0.5) * 0.15;
            candidates[i] = (goal, Math.Max(0, score + jitter), reason);
        }

        // Sort by score descending and pick the top candidate
        candidates.Sort((a, b) => b.score.CompareTo(a.score));
        var selected = candidates[0];

        // Determine duration based on goal type
        double duration = selected.goal switch
        {
            GoalType.Idle => RandomRange(3.0, 8.0),
            GoalType.Wander => RandomRange(5.0, 15.0),
            GoalType.Eat => RandomRange(3.0, 5.0),
            GoalType.Rest => RandomRange(5.0, 10.0),
            GoalType.Sleep => RandomRange(10.0, 30.0),
            GoalType.Explore => RandomRange(8.0, 20.0),
            GoalType.SeekAttention => RandomRange(5.0, 12.0),
            GoalType.ReturnToNest => RandomRange(5.0, 15.0),
            GoalType.Play => RandomRange(4.0, 10.0),
            GoalType.Groom => RandomRange(3.0, 7.0),
            _ => RandomRange(3.0, 8.0)
        };

        return new PetGoal
        {
            Type = selected.goal,
            Priority = selected.score,
            Duration = duration,
            ElapsedTime = 0,
            Reason = selected.reason
        };
    }

    private static double RandomRange(double min, double max)
    {
        return min + _random.NextDouble() * (max - min);
    }
}
