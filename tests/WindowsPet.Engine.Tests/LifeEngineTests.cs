using WindowsPet.Domain.Enums;
using WindowsPet.Domain.Models;
using WindowsPet.Engine.Systems;
using Xunit;

namespace WindowsPet.Engine.Tests;

public class LifeEngineTests : IDisposable
{
    private readonly PetDNA _dna;
    private readonly PetState _state;
    private readonly List<MemoryItem> _memories;
    private readonly LifeEngine _engine;

    public LifeEngineTests()
    {
        _dna = PetDNA.CreateDefault();
        _state = PetState.CreateDefault();
        _memories = new List<MemoryItem>();
        _engine = new LifeEngine(_dna, _state, _memories);
    }

    public void Dispose()
    {
        _engine.Dispose();
    }

    // ── Tick ─────────────────────────────────────────────────────────

    [Fact]
    public void Tick_AdvancesState()
    {
        _engine.Start();
        long ticksBefore = _engine.CurrentState.TotalTicksLived;

        _engine.Tick();

        Assert.True(_engine.CurrentState.TotalTicksLived > ticksBefore,
            "TotalTicksLived should increase after a tick");
    }

    [Fact]
    public void Tick_DoesNothingWhenNotRunning()
    {
        // Engine not started
        long ticksBefore = _engine.CurrentState.TotalTicksLived;

        _engine.Tick();

        Assert.Equal(ticksBefore, _engine.CurrentState.TotalTicksLived);
    }

    [Fact]
    public void Tick_FiresStateChangedEvent()
    {
        _engine.Start();
        bool eventFired = false;
        _engine.StateChanged += _ => eventFired = true;

        _engine.Tick();

        Assert.True(eventFired, "StateChanged event should fire on tick");
    }

    [Fact]
    public void Tick_SelectsGoalOnFirstTick()
    {
        _engine.Start();

        Assert.Null(_engine.GetCurrentGoal());

        _engine.Tick();

        Assert.NotNull(_engine.GetCurrentGoal());
    }

    [Fact]
    public void Tick_UpdatesDrivesOverMultipleTicks()
    {
        _engine.Start();
        double hungerBefore = _engine.CurrentState.Hunger;

        for (int i = 0; i < 20; i++)
        {
            _engine.Tick();
        }

        // Hunger should have increased over 20 ticks
        Assert.True(_engine.CurrentState.Hunger > hungerBefore,
            $"Hunger should increase over multiple ticks: was {hungerBefore}, now {_engine.CurrentState.Hunger}");
    }

    // ── Feed ─────────────────────────────────────────────────────────

    [Fact]
    public void Feed_ReducesHunger()
    {
        _state.Hunger = 0.8;

        _engine.Feed();

        Assert.True(_engine.CurrentState.Hunger < 0.8,
            $"Feed should reduce hunger from 0.8, got {_engine.CurrentState.Hunger}");
    }

    [Fact]
    public void Feed_HungerDoesNotGoBelowZero()
    {
        _state.Hunger = 0.1;

        _engine.Feed();

        Assert.InRange(_engine.CurrentState.Hunger, 0.0, 1.0);
    }

    [Fact]
    public void Feed_RecordsMemory()
    {
        _engine.Feed();

        Assert.Contains(_memories, m => m.EventType == "interaction" && m.Detail == "was fed");
    }

    [Fact]
    public void Feed_FiresStateChangedEvent()
    {
        bool eventFired = false;
        _engine.StateChanged += _ => eventFired = true;

        _engine.Feed();

        Assert.True(eventFired, "StateChanged should fire on Feed");
    }

    [Fact]
    public void Feed_SetsMoodIncrease()
    {
        _state.Mood = 0.5;

        _engine.Feed();

        Assert.True(_engine.CurrentState.Mood >= 0.5,
            "Mood should not decrease after feeding");
    }

    // ── Pet ──────────────────────────────────────────────────────────

    [Fact]
    public void Pet_IncreasesMood()
    {
        _state.Mood = 0.5;
        double moodBefore = _state.Mood;

        _engine.Pet();

        Assert.True(_engine.CurrentState.Mood > moodBefore,
            $"Mood should increase after petting, was {moodBefore} now {_engine.CurrentState.Mood}");
    }

    [Fact]
    public void Pet_IncreasesAttachment()
    {
        _state.Attachment = 0.2;
        double attachBefore = _state.Attachment;

        _engine.Pet();

        Assert.True(_engine.CurrentState.Attachment > attachBefore,
            $"Attachment should increase after petting, was {attachBefore} now {_engine.CurrentState.Attachment}");
    }

    [Fact]
    public void Pet_IncreasesTrust()
    {
        _state.Trust = 0.3;
        double trustBefore = _state.Trust;

        _engine.Pet();

        Assert.True(_engine.CurrentState.Trust > trustBefore,
            $"Trust should increase after petting, was {trustBefore} now {_engine.CurrentState.Trust}");
    }

    [Fact]
    public void Pet_RecordsMemory()
    {
        _engine.Pet();

        Assert.Contains(_memories, m => m.EventType == "interaction" && m.Detail == "was petted");
    }

    [Fact]
    public void Pet_MoodClampedAtOne()
    {
        _state.Mood = 0.95;

        _engine.Pet();

        Assert.InRange(_engine.CurrentState.Mood, 0.0, 1.0);
    }

    // ── Start / Stop ─────────────────────────────────────────────────

    [Fact]
    public void Start_SetsIsRunningTrue()
    {
        Assert.False(_engine.IsRunning);

        _engine.Start();

        Assert.True(_engine.IsRunning);
    }

    [Fact]
    public void Stop_SetsIsRunningFalse()
    {
        _engine.Start();
        Assert.True(_engine.IsRunning);

        _engine.Stop();

        Assert.False(_engine.IsRunning);
    }

    [Fact]
    public void Start_RecordsSessionMemory()
    {
        _engine.Start();

        Assert.Contains(_memories, m => m.EventType == "session" && m.Detail.Contains("started"));
    }

    [Fact]
    public void Stop_RecordsSessionMemory()
    {
        _engine.Start();
        _engine.Stop();

        Assert.Contains(_memories, m => m.EventType == "session" && m.Detail.Contains("stopped"));
    }

    [Fact]
    public void Start_CalledTwice_DoesNotDoubleStart()
    {
        _engine.Start();
        _engine.Start(); // Should not throw or record duplicate

        Assert.True(_engine.IsRunning);
        // Only one "started" memory
        int startCount = _memories.Count(m => m.Detail.Contains("started"));
        Assert.Equal(1, startCount);
    }

    // ── StateChanged event ───────────────────────────────────────────

    [Fact]
    public void StateChanged_FiredOnFeed()
    {
        PetState? receivedState = null;
        _engine.StateChanged += s => receivedState = s;

        _engine.Feed();

        Assert.NotNull(receivedState);
    }

    [Fact]
    public void StateChanged_FiredOnPet()
    {
        PetState? receivedState = null;
        _engine.StateChanged += s => receivedState = s;

        _engine.Pet();

        Assert.NotNull(receivedState);
    }

    [Fact]
    public void StateChanged_FiredOnTick()
    {
        _engine.Start();
        int fireCount = 0;
        _engine.StateChanged += _ => fireCount++;

        _engine.Tick();
        _engine.Tick();
        _engine.Tick();

        Assert.Equal(3, fireCount);
    }

    // ── Multiple ticks with extreme drives ────────────────────────────

    [Fact]
    public void MultipleTicks_WithExtremeHunger_ProducesEatGoal()
    {
        _engine.Start();
        _state.Hunger = 0.95;

        bool foundEat = false;
        for (int i = 0; i < 50; i++)
        {
            _engine.Tick();
            var goal = _engine.GetCurrentGoal();
            if (goal?.Type == GoalType.Eat)
            {
                foundEat = true;
                break;
            }
        }

        Assert.True(foundEat, "Extreme hunger should eventually produce Eat goal");
    }

    [Fact]
    public void MultipleTicks_WithExhaustLowEnergy_ProducesSleepGoal()
    {
        _engine.Start();
        _state.Energy = 0.05;

        bool foundSleep = false;
        for (int i = 0; i < 50; i++)
        {
            _engine.Tick();
            var goal = _engine.GetCurrentGoal();
            if (goal?.Type == GoalType.Sleep || goal?.Type == GoalType.Rest)
            {
                foundSleep = true;
                break;
            }
        }

        Assert.True(foundSleep, "Very low energy should eventually produce Sleep or Rest goal");
    }

    [Fact]
    public void MultipleTicks_GoalChangesWhenCompleted()
    {
        // Set drives so that a short goal (Idle or Eat) is likely
        _state.Hunger = 0.9;  // High hunger → short Eat goal (3-5s)
        _state.Boredom = 0.0; // Low boredom → no long Explore
        _engine.Start();

        // Tick enough times that the first goal completes
        GoalType? firstGoalType = null;
        bool goalChanged = false;

        for (int i = 0; i < 150; i++)
        {
            Thread.Sleep(50); // Allow real time to pass for deltaSeconds
            _engine.Tick();
            var goal = _engine.GetCurrentGoal();
            if (goal != null)
            {
                if (firstGoalType == null)
                {
                    firstGoalType = goal.Type;
                }
                else if (goal.Type != firstGoalType)
                {
                    goalChanged = true;
                    break;
                }
            }
        }

        Assert.True(goalChanged,
            $"Goal should change after completion over many ticks. First goal was {firstGoalType}");
    }

    // ── SetLlmModulation ──────────────────────────────────────────────

    [Fact]
    public void SetLlmModulation_AppliesMoodShift()
    {
        _state.Mood = 0.5;

        _engine.SetLlmModulation(new LlmModulation
        {
            GoalBias = 0,
            MoodShift = 0.3,
            CuriosityBias = 0,
            SocialBias = 0,
            InitiativeBias = 0,
            DurationSec = 10.0
        });

        Assert.Equal(0.8, _engine.CurrentState.Mood, precision: 8);
    }

    [Fact]
    public void SetLlmModulation_MoodClampedAtOne()
    {
        _state.Mood = 0.9;

        _engine.SetLlmModulation(new LlmModulation
        {
            MoodShift = 0.5,
            DurationSec = 10.0
        });

        Assert.Equal(1.0, _engine.CurrentState.Mood, precision: 8);
    }

    // ── Call ──────────────────────────────────────────────────────────

    [Fact]
    public void Call_IncreasesAttachment()
    {
        _state.Attachment = 0.2;

        _engine.Call();

        Assert.True(_engine.CurrentState.Attachment > 0.2,
            "Attachment should increase after calling the pet");
    }

    [Fact]
    public void Call_RecordsMemory()
    {
        _engine.Call();

        Assert.Contains(_memories, m => m.Detail == "was called");
    }
}
