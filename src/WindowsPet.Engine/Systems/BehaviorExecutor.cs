using WindowsPet.Domain.Enums;
using WindowsPet.Domain.Models;

namespace WindowsPet.Engine.Systems;

public static class BehaviorExecutor
{
    private static readonly Random _random = new();

    public static PetBehavior CreateBehavior(PetGoal goal, PetState state, PetDNA dna)
    {
        return goal.Type switch
        {
            GoalType.Idle => CreateIdleBehavior(goal),
            GoalType.Wander => CreateWanderBehavior(goal),
            GoalType.Eat => CreateEatBehavior(goal),
            GoalType.Rest => CreateRestBehavior(goal),
            GoalType.Sleep => CreateSleepBehavior(goal),
            GoalType.Explore => CreateExploreBehavior(goal, dna),
            GoalType.SeekAttention => CreateSeekAttentionBehavior(goal, state, dna),
            GoalType.ReturnToNest => CreateReturnToNestBehavior(goal, state, dna),
            GoalType.Play => CreatePlayBehavior(goal, dna),
            GoalType.Groom => CreateGroomBehavior(goal),
            _ => CreateIdleBehavior(goal)
        };
    }

    public static void ExecuteBehavior(
        PetBehavior behavior,
        PetState state,
        double deltaSeconds,
        double screenWidth,
        double screenHeight)
    {
        const double margin = 50.0;

        // Move position by speed
        state.PositionX += behavior.SpeedX * deltaSeconds;
        state.PositionY += behavior.SpeedY * deltaSeconds;

        // Update facing direction based on horizontal movement
        if (behavior.SpeedX > 0.5)
            state.Facing = FacingDirection.Right;
        else if (behavior.SpeedX < -0.5)
            state.Facing = FacingDirection.Left;

        // Clamp position within screen bounds with margin
        state.PositionX = Math.Clamp(state.PositionX, margin, screenWidth - margin);
        state.PositionY = Math.Clamp(state.PositionY, margin, screenHeight - margin);

        // If hitting screen edges, reverse horizontal speed to bounce back
        if (state.PositionX <= margin || state.PositionX >= screenWidth - margin)
        {
            behavior.SpeedX = -behavior.SpeedX;
        }
        if (state.PositionY <= margin || state.PositionY >= screenHeight - margin)
        {
            behavior.SpeedY = -behavior.SpeedY;
        }

        // Update animation state on pet
        state.CurrentAnimation = behavior.Animation;

        // Advance elapsed time
        behavior.ElapsedTime += deltaSeconds;
    }

    private static PetBehavior CreateIdleBehavior(PetGoal goal)
    {
        // Randomly choose between Idle and Sit
        AnimationState anim = _random.NextDouble() > 0.5 ? AnimationState.Idle : AnimationState.Sit;
        return new PetBehavior
        {
            Animation = anim,
            SpeedX = 0,
            SpeedY = 0,
            Duration = goal.Duration,
            ElapsedTime = 0
        };
    }

    private static PetBehavior CreateWanderBehavior(PetGoal goal)
    {
        double angle = _random.NextDouble() * Math.PI * 2;
        double speed = 15.0 + _random.NextDouble() * 25.0; // Slow wandering 15-40 px/s
        return new PetBehavior
        {
            Animation = AnimationState.Walk,
            SpeedX = Math.Cos(angle) * speed,
            SpeedY = Math.Sin(angle) * speed * 0.3, // Less vertical movement
            Duration = goal.Duration,
            ElapsedTime = 0
        };
    }

    private static PetBehavior CreateEatBehavior(PetGoal goal)
    {
        return new PetBehavior
        {
            Animation = AnimationState.Eat,
            SpeedX = 0,
            SpeedY = 0,
            Duration = goal.Duration,
            ElapsedTime = 0
        };
    }

    private static PetBehavior CreateRestBehavior(PetGoal goal)
    {
        return new PetBehavior
        {
            Animation = AnimationState.Sit,
            SpeedX = 0,
            SpeedY = 0,
            Duration = goal.Duration,
            ElapsedTime = 0
        };
    }

    private static PetBehavior CreateSleepBehavior(PetGoal goal)
    {
        return new PetBehavior
        {
            Animation = AnimationState.Sleep,
            SpeedX = 0,
            SpeedY = 0,
            Duration = goal.Duration,
            ElapsedTime = 0
        };
    }

    private static PetBehavior CreateExploreBehavior(PetGoal goal, PetDNA dna)
    {
        double angle = _random.NextDouble() * Math.PI * 2;
        double speed = 40.0 + _random.NextDouble() * 40.0 + dna.BaseCuriosity * 20.0; // Faster exploration
        return new PetBehavior
        {
            Animation = AnimationState.Walk,
            SpeedX = Math.Cos(angle) * speed,
            SpeedY = Math.Sin(angle) * speed * 0.3,
            Duration = goal.Duration,
            ElapsedTime = 0
        };
    }

    private static PetBehavior CreateSeekAttentionBehavior(PetGoal goal, PetState state, PetDNA dna)
    {
        // Slowly approach the nest (where the user presumably is)
        double dx = dna.FavoriteNestX - state.PositionX;
        double dy = dna.FavoriteNestY - state.PositionY;
        double dist = Math.Sqrt(dx * dx + dy * dy);

        double speed = 20.0;
        double speedX = 0;
        double speedY = 0;
        if (dist > 5.0)
        {
            speedX = (dx / dist) * speed;
            speedY = (dy / dist) * speed;
        }

        return new PetBehavior
        {
            Animation = AnimationState.Look,
            SpeedX = speedX,
            SpeedY = speedY,
            Duration = goal.Duration,
            ElapsedTime = 0
        };
    }

    private static PetBehavior CreateReturnToNestBehavior(PetGoal goal, PetState state, PetDNA dna)
    {
        double dx = dna.FavoriteNestX - state.PositionX;
        double dy = dna.FavoriteNestY - state.PositionY;
        double dist = Math.Sqrt(dx * dx + dy * dy);

        double speed = 35.0;
        double speedX = 0;
        double speedY = 0;
        if (dist > 5.0)
        {
            speedX = (dx / dist) * speed;
            speedY = (dy / dist) * speed;
        }

        return new PetBehavior
        {
            Animation = AnimationState.Walk,
            SpeedX = speedX,
            SpeedY = speedY,
            Duration = goal.Duration,
            ElapsedTime = 0
        };
    }

    private static PetBehavior CreatePlayBehavior(PetGoal goal, PetDNA dna)
    {
        // Alternate between Pounce, Run, and Roll for play
        double roll = _random.NextDouble();
        AnimationState anim;
        double speed;

        if (roll < 0.4)
        {
            anim = AnimationState.Pounce;
            speed = 50.0 + _random.NextDouble() * 30.0 + dna.BaseEnergy * 15.0;
        }
        else if (roll < 0.7)
        {
            anim = AnimationState.Run;
            speed = 60.0 + _random.NextDouble() * 40.0 + dna.BaseEnergy * 20.0;
        }
        else
        {
            // Roll on the ground (no movement)
            return new PetBehavior
            {
                Animation = AnimationState.Roll,
                SpeedX = 0,
                SpeedY = 0,
                Duration = goal.Duration,
                ElapsedTime = 0
            };
        }

        double angle = _random.NextDouble() * Math.PI * 2;
        return new PetBehavior
        {
            Animation = anim,
            SpeedX = Math.Cos(angle) * speed,
            SpeedY = Math.Sin(angle) * speed * 0.3,
            Duration = goal.Duration,
            ElapsedTime = 0
        };
    }

    private static PetBehavior CreateGroomBehavior(PetGoal goal)
    {
        return new PetBehavior
        {
            Animation = AnimationState.Lick,
            SpeedX = 0,
            SpeedY = 0,
            Duration = goal.Duration,
            ElapsedTime = 0
        };
    }
}
