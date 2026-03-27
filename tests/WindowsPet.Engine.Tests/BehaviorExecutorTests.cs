using WindowsPet.Domain.Enums;
using WindowsPet.Domain.Models;
using WindowsPet.Engine.Systems;
using Xunit;

namespace WindowsPet.Engine.Tests;

public class BehaviorExecutorTests
{
    private static PetDNA DefaultDna() => PetDNA.CreateDefault();
    private static PetState DefaultState() => PetState.CreateDefault();

    private static PetGoal MakeGoal(GoalType type, double duration = 5.0)
    {
        return new PetGoal
        {
            Type = type,
            Priority = 0.5,
            Duration = duration,
            ElapsedTime = 0,
            Reason = "test"
        };
    }

    // ── CreateBehavior ──────────────────────────────────────────────

    [Fact]
    public void CreateBehavior_EatGoal_ProducesEatAnimationWithNoMovement()
    {
        var goal = MakeGoal(GoalType.Eat);
        var state = DefaultState();
        var dna = DefaultDna();

        var behavior = BehaviorExecutor.CreateBehavior(goal, state, dna);

        Assert.Equal(AnimationState.Eat, behavior.Animation);
        Assert.Equal(0.0, behavior.SpeedX);
        Assert.Equal(0.0, behavior.SpeedY);
    }

    [Fact]
    public void CreateBehavior_WanderGoal_ProducesWalkAnimationWithMovement()
    {
        var goal = MakeGoal(GoalType.Wander);
        var state = DefaultState();
        var dna = DefaultDna();

        // Run multiple times since speed direction is random
        bool foundMovement = false;
        for (int i = 0; i < 20; i++)
        {
            var behavior = BehaviorExecutor.CreateBehavior(goal, state, dna);
            Assert.Equal(AnimationState.Walk, behavior.Animation);

            if (Math.Abs(behavior.SpeedX) > 0.01 || Math.Abs(behavior.SpeedY) > 0.01)
            {
                foundMovement = true;
            }
        }

        Assert.True(foundMovement, "Wander behavior should have non-zero speed");
    }

    [Fact]
    public void CreateBehavior_SleepGoal_ProducesSleepAnimationWithNoMovement()
    {
        var goal = MakeGoal(GoalType.Sleep);
        var state = DefaultState();
        var dna = DefaultDna();

        var behavior = BehaviorExecutor.CreateBehavior(goal, state, dna);

        Assert.Equal(AnimationState.Sleep, behavior.Animation);
        Assert.Equal(0.0, behavior.SpeedX);
        Assert.Equal(0.0, behavior.SpeedY);
    }

    [Fact]
    public void CreateBehavior_RestGoal_ProducesSitAnimationWithNoMovement()
    {
        var goal = MakeGoal(GoalType.Rest);
        var state = DefaultState();
        var dna = DefaultDna();

        var behavior = BehaviorExecutor.CreateBehavior(goal, state, dna);

        Assert.Equal(AnimationState.Sit, behavior.Animation);
        Assert.Equal(0.0, behavior.SpeedX);
        Assert.Equal(0.0, behavior.SpeedY);
    }

    [Fact]
    public void CreateBehavior_ExploreGoal_ProducesWalkAnimationWithMovement()
    {
        var goal = MakeGoal(GoalType.Explore);
        var state = DefaultState();
        var dna = DefaultDna();

        bool foundMovement = false;
        for (int i = 0; i < 20; i++)
        {
            var behavior = BehaviorExecutor.CreateBehavior(goal, state, dna);
            Assert.Equal(AnimationState.Walk, behavior.Animation);

            if (Math.Abs(behavior.SpeedX) > 0.01 || Math.Abs(behavior.SpeedY) > 0.01)
                foundMovement = true;
        }

        Assert.True(foundMovement, "Explore behavior should have non-zero speed");
    }

    [Fact]
    public void CreateBehavior_PlayGoal_ProducesPlayAnimation()
    {
        var goal = MakeGoal(GoalType.Play);
        var state = DefaultState();
        var dna = DefaultDna();

        var behavior = BehaviorExecutor.CreateBehavior(goal, state, dna);

        // Play can produce Pounce, Run, or Roll
        Assert.True(
            behavior.Animation == AnimationState.Run ||
            behavior.Animation == AnimationState.Pounce ||
            behavior.Animation == AnimationState.Roll,
            $"Expected Run, Pounce, or Roll but got {behavior.Animation}");
    }

    [Fact]
    public void CreateBehavior_SeekAttentionGoal_ProducesLookAnimation()
    {
        var goal = MakeGoal(GoalType.SeekAttention);
        var state = DefaultState();
        state.PositionX = 100; // Far from nest at 960
        state.PositionY = 100;
        var dna = DefaultDna();

        var behavior = BehaviorExecutor.CreateBehavior(goal, state, dna);

        Assert.Equal(AnimationState.Look, behavior.Animation);
    }

    [Fact]
    public void CreateBehavior_ReturnToNest_MovesTowardNest()
    {
        var goal = MakeGoal(GoalType.ReturnToNest);
        var state = DefaultState();
        state.PositionX = 100;
        state.PositionY = 100;
        var dna = DefaultDna();

        var behavior = BehaviorExecutor.CreateBehavior(goal, state, dna);

        // Nest is at 960, 540 -- pet is at 100, 100
        // Speed should point toward nest (positive X and positive Y)
        Assert.True(behavior.SpeedX > 0, "Should move right toward nest");
        Assert.True(behavior.SpeedY > 0, "Should move down toward nest");
    }

    [Fact]
    public void CreateBehavior_DurationMatchesGoalDuration()
    {
        var goal = MakeGoal(GoalType.Eat, duration: 7.5);
        var state = DefaultState();
        var dna = DefaultDna();

        var behavior = BehaviorExecutor.CreateBehavior(goal, state, dna);

        Assert.Equal(7.5, behavior.Duration);
    }

    [Fact]
    public void CreateBehavior_ElapsedTimeStartsAtZero()
    {
        var goal = MakeGoal(GoalType.Wander);
        var state = DefaultState();
        var dna = DefaultDna();

        var behavior = BehaviorExecutor.CreateBehavior(goal, state, dna);

        Assert.Equal(0.0, behavior.ElapsedTime);
    }

    // ── ExecuteBehavior ─────────────────────────────────────────────

    [Fact]
    public void ExecuteBehavior_PositionStaysWithinScreenBounds()
    {
        var behavior = new PetBehavior
        {
            Animation = AnimationState.Walk,
            SpeedX = 500.0,  // Very fast
            SpeedY = 500.0,
            Duration = 100.0,
            ElapsedTime = 0
        };
        var state = DefaultState();
        state.PositionX = 1900; // Near right edge
        state.PositionY = 1060; // Near bottom edge

        BehaviorExecutor.ExecuteBehavior(behavior, state, deltaSeconds: 5.0,
            screenWidth: 1920, screenHeight: 1080);

        Assert.InRange(state.PositionX, 50.0, 1870.0); // margin = 50
        Assert.InRange(state.PositionY, 50.0, 1030.0);
    }

    [Fact]
    public void ExecuteBehavior_PositionStaysWithinScreenBounds_LeftTop()
    {
        var behavior = new PetBehavior
        {
            Animation = AnimationState.Walk,
            SpeedX = -500.0,
            SpeedY = -500.0,
            Duration = 100.0,
            ElapsedTime = 0
        };
        var state = DefaultState();
        state.PositionX = 60;
        state.PositionY = 60;

        BehaviorExecutor.ExecuteBehavior(behavior, state, deltaSeconds: 5.0,
            screenWidth: 1920, screenHeight: 1080);

        Assert.InRange(state.PositionX, 50.0, 1870.0);
        Assert.InRange(state.PositionY, 50.0, 1030.0);
    }

    [Fact]
    public void ExecuteBehavior_FacingDirectionMatchesMovementRight()
    {
        var behavior = new PetBehavior
        {
            Animation = AnimationState.Walk,
            SpeedX = 20.0,
            SpeedY = 0,
            Duration = 10.0,
            ElapsedTime = 0
        };
        var state = DefaultState();
        state.Facing = FacingDirection.Left; // Start facing left

        BehaviorExecutor.ExecuteBehavior(behavior, state, deltaSeconds: 1.0,
            screenWidth: 1920, screenHeight: 1080);

        Assert.Equal(FacingDirection.Right, state.Facing);
    }

    [Fact]
    public void ExecuteBehavior_FacingDirectionMatchesMovementLeft()
    {
        var behavior = new PetBehavior
        {
            Animation = AnimationState.Walk,
            SpeedX = -20.0,
            SpeedY = 0,
            Duration = 10.0,
            ElapsedTime = 0
        };
        var state = DefaultState();
        state.Facing = FacingDirection.Right; // Start facing right

        BehaviorExecutor.ExecuteBehavior(behavior, state, deltaSeconds: 1.0,
            screenWidth: 1920, screenHeight: 1080);

        Assert.Equal(FacingDirection.Left, state.Facing);
    }

    [Fact]
    public void ExecuteBehavior_SlowSpeedDoesNotChangeFacing()
    {
        var behavior = new PetBehavior
        {
            Animation = AnimationState.Walk,
            SpeedX = 0.3, // Below the 0.5 threshold
            SpeedY = 0,
            Duration = 10.0,
            ElapsedTime = 0
        };
        var state = DefaultState();
        state.Facing = FacingDirection.Left;

        BehaviorExecutor.ExecuteBehavior(behavior, state, deltaSeconds: 1.0,
            screenWidth: 1920, screenHeight: 1080);

        Assert.Equal(FacingDirection.Left, state.Facing); // Unchanged
    }

    [Fact]
    public void ExecuteBehavior_BehaviorCompletesAfterDuration()
    {
        var behavior = new PetBehavior
        {
            Animation = AnimationState.Eat,
            SpeedX = 0,
            SpeedY = 0,
            Duration = 3.0,
            ElapsedTime = 0
        };
        var state = DefaultState();

        Assert.False(behavior.IsComplete);

        // Advance past the duration
        BehaviorExecutor.ExecuteBehavior(behavior, state, deltaSeconds: 3.5,
            screenWidth: 1920, screenHeight: 1080);

        Assert.True(behavior.IsComplete,
            $"Behavior should be complete after elapsed ({behavior.ElapsedTime}) >= duration ({behavior.Duration})");
    }

    [Fact]
    public void ExecuteBehavior_ElapsedTimeAdvances()
    {
        var behavior = new PetBehavior
        {
            Animation = AnimationState.Idle,
            SpeedX = 0,
            SpeedY = 0,
            Duration = 10.0,
            ElapsedTime = 0
        };
        var state = DefaultState();

        BehaviorExecutor.ExecuteBehavior(behavior, state, deltaSeconds: 2.0,
            screenWidth: 1920, screenHeight: 1080);

        Assert.Equal(2.0, behavior.ElapsedTime, precision: 8);
    }

    [Fact]
    public void ExecuteBehavior_UpdatesAnimationOnState()
    {
        var behavior = new PetBehavior
        {
            Animation = AnimationState.Run,
            SpeedX = 50.0,
            SpeedY = 0,
            Duration = 5.0,
            ElapsedTime = 0
        };
        var state = DefaultState();
        state.CurrentAnimation = AnimationState.Idle;

        BehaviorExecutor.ExecuteBehavior(behavior, state, deltaSeconds: 0.5,
            screenWidth: 1920, screenHeight: 1080);

        Assert.Equal(AnimationState.Run, state.CurrentAnimation);
    }

    [Fact]
    public void ExecuteBehavior_BouncesOffScreenEdge()
    {
        var behavior = new PetBehavior
        {
            Animation = AnimationState.Walk,
            SpeedX = 100.0,
            SpeedY = 0,
            Duration = 100.0,
            ElapsedTime = 0
        };
        var state = DefaultState();
        state.PositionX = 1860; // Near right edge (margin = 50, boundary = 1870)

        BehaviorExecutor.ExecuteBehavior(behavior, state, deltaSeconds: 1.0,
            screenWidth: 1920, screenHeight: 1080);

        // Position should be clamped and speed reversed
        Assert.True(behavior.SpeedX < 0,
            $"SpeedX should be reversed after hitting right edge, got {behavior.SpeedX}");
    }

    [Fact]
    public void ExecuteBehavior_MovesPositionBySpeedTimesDelta()
    {
        var behavior = new PetBehavior
        {
            Animation = AnimationState.Walk,
            SpeedX = 10.0,
            SpeedY = 5.0,
            Duration = 10.0,
            ElapsedTime = 0
        };
        var state = DefaultState();
        double startX = state.PositionX;
        double startY = state.PositionY;

        BehaviorExecutor.ExecuteBehavior(behavior, state, deltaSeconds: 2.0,
            screenWidth: 1920, screenHeight: 1080);

        Assert.Equal(startX + 20.0, state.PositionX, precision: 8);
        Assert.Equal(startY + 10.0, state.PositionY, precision: 8);
    }
}
