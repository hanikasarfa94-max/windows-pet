using System.Timers;
using WindowsPet.Domain.Enums;
using WindowsPet.Domain.Models;
using WindowsPet.Engine.Systems;

namespace WindowsPet.Engine;

public class LifeEngine : ILifeEngine, IDisposable
{
    private readonly object _lock = new();
    private readonly System.Timers.Timer _timer;
    private readonly Random _random = new();

    private PetState _state;
    private PetDNA _dna;
    private List<MemoryItem> _memories;
    private SoulCore? _soulCore;
    private PetGoal? _currentGoal;
    private PetBehavior? _currentBehavior;
    private LlmModulation? _modulation;
    private DateTime _lastTick;
    private double _modulationElapsed;
    private double _batchTrainTimer;
    private double _screenWidth = 1920;
    private double _screenHeight = 1080;
    private double _mouseX;
    private double _mouseY;
    private double _mouseAttentionTimer;
    private bool _mouseAttentionActive;
    private bool _walkingToNestForGoal;
    private bool _isInDeepSleep;

    private const double BatchTrainInterval = 300.0; // Run batch training every 5 minutes
    private const double DeepSleepConsolidationInterval = 0.5;

    public event Action<PetState>? StateChanged;
    public event Action<string>? Utterance;
    public event Action<SoulIntent>? SoulIntentChanged;
    public event Action<string>? DialogueReply;

    // ── Dialogue tracking ─────────────────────────────────────
    private string? _lastUserDialogue;
    private string? _lastCreatureReply;
    private double _consolidationTimer;

    public PetState CurrentState
    {
        get { lock (_lock) { return _state; } }
    }

    public PetDNA DNA
    {
        get { lock (_lock) { return _dna; } }
    }

    public List<MemoryItem> Memories
    {
        get { lock (_lock) { return _memories; } }
    }

    public SoulCore? Soul
    {
        get { lock (_lock) { return _soulCore; } }
    }

    public bool IsRunning { get; private set; }
    public bool IsInDeepSleep
    {
        get { lock (_lock) { return _isInDeepSleep; } }
    }

    /// <summary>
    /// External LLM dialogue provider. When set, dialogue is routed through the LLM
    /// for real conversational replies. The delegate receives (userText, state, dna, soul, seed, memories)
    /// and returns a Task&lt;string?&gt;. Null means LLM didn't produce a reply (fall back to neural/rule).
    /// </summary>
    public Func<string, PetState, PetDNA, SoulState, SoulSeed, List<MemoryItem>, Task<string?>>? LlmDialogueProvider { get; set; }

    public LifeEngine(PetDNA dna, PetState state, List<MemoryItem> memories)
    {
        _dna = dna;
        _state = state;
        _memories = memories;
        _lastTick = DateTime.UtcNow;

        _timer = new System.Timers.Timer(100); // 10 ticks per second
        _timer.Elapsed += OnTimerElapsed;
        _timer.AutoReset = true;
    }

    /// <summary>
    /// Attach the soul to this body. Call after construction, before Start().
    /// </summary>
    public void AttachSoul(SoulCore soul)
    {
        lock (_lock)
        {
            _soulCore = soul;
            // Sync initial soul state to body
            _soulCore.SyncToBodyState(_state);
        }
    }

    public void Start()
    {
        if (IsRunning) return;

        lock (_lock)
        {
            _lastTick = DateTime.UtcNow;
            _state.SessionStart = DateTime.UtcNow;
            IsRunning = true;
        }

        _timer.Start();
        MemorySystem.RecordEvent(_memories, "session", "engine started", 0.1);
    }

    public void Stop()
    {
        if (!IsRunning) return;

        _timer.Stop();
        IsRunning = false;
        MemorySystem.RecordEvent(_memories, "session", "engine stopped", 0.0);
    }

    public void Tick()
    {
        if (!IsRunning) return;
        PerformTick();
    }

    public void Feed()
    {
        SoulIntent? soulIntent = null;
        string? utteranceLine = null;

        lock (_lock)
        {
            _state.Hunger = Math.Clamp(_state.Hunger - 0.4, 0.0, 1.0);
            _state.Mood = Math.Clamp(_state.Mood + 0.1, 0.0, 1.0);
            _state.LastFed = DateTime.UtcNow;
            _state.LastInteraction = DateTime.UtcNow;
            _state.IsEating = true;
            _state.CurrentAnimation = AnimationState.Eat;

            MemorySystem.RecordEvent(_memories, "interaction", "was fed", 0.6);

            // Soul processes this interaction
            if (_soulCore != null)
            {
                soulIntent = _soulCore.ProcessInteraction("feed", _state);
                _soulCore.SyncToBodyState(_state);
                utteranceLine = soulIntent.Expression;
            }
            else
            {
                _state.Comfort = Math.Clamp(_state.Comfort + 0.1, 0.0, 1.0);
                _state.Attachment = Math.Clamp(_state.Attachment + 0.05, 0.0, 1.0);
            }

            // Chance of utterance on feeding
            if (utteranceLine == null && _random.NextDouble() < 0.4)
            {
                string[] feedLines = { "*munch*", "nom nom", "miu~!", "*purr*", "miu miu" };
                utteranceLine = feedLines[_random.Next(feedLines.Length)];
            }
        }

        if (utteranceLine != null) Utterance?.Invoke(utteranceLine);
        if (soulIntent != null) SoulIntentChanged?.Invoke(soulIntent);
        StateChanged?.Invoke(_state);
    }

    public void Pet()
    {
        string? utteranceLine = null;
        SoulIntent? soulIntent = null;

        lock (_lock)
        {
            _state.LastInteraction = DateTime.UtcNow;

            // Soul processes petting — it determines if the pet succeeds or fails
            if (_soulCore != null)
            {
                soulIntent = _soulCore.ProcessInteraction("pet", _state);
                _soulCore.SyncToBodyState(_state);

                if (soulIntent.EmotionalTone < 0)
                {
                    // Soul rejected the pet
                    _state.CurrentAnimation = AnimationState.Hiss;
                    _state.Arousal = Math.Clamp(_state.Arousal + 0.1, 0.0, 1.0);
                    MemorySystem.RecordEvent(_memories, "interaction", "flinched from pet (soul rejected)", -0.1);
                    string[] flinchLines = { "miu...!", "*flinch*", "nn...", "mi..!" };
                    utteranceLine = soulIntent.Expression ?? flinchLines[_random.Next(flinchLines.Length)];
                }
                else
                {
                    // Soul accepted the pet
                    double trustFactor = 0.5 + _state.Trust * 0.5;
                    _state.Mood = Math.Clamp(_state.Mood + 0.2 * trustFactor, 0.0, 1.0);
                    _state.Arousal = Math.Clamp(_state.Arousal - 0.1, 0.0, 1.0);
                    _state.LastPetted = DateTime.UtcNow;
                    _state.CurrentAnimation = AnimationState.Purr;
                    MemorySystem.RecordEvent(_memories, "interaction", "was petted", 0.8);

                    if (soulIntent.Expression != null)
                        utteranceLine = soulIntent.Expression;
                    else if (_random.NextDouble() < 0.5)
                    {
                        string[] petLines = { "*purr*", "nyaa~", "miu~", "mrrp!", "miu miu~", "*purr purr*" };
                        utteranceLine = petLines[_random.Next(petLines.Length)];
                    }
                }
            }
            else
            {
                // Fallback without soul
                if (_state.Trust < 0.15 || (_state.Arousal > 0.8 && _state.Mood < 0.3))
                {
                    _state.CurrentAnimation = AnimationState.Hiss;
                    _state.Arousal = Math.Clamp(_state.Arousal + 0.1, 0.0, 1.0);
                    MemorySystem.RecordEvent(_memories, "interaction", "flinched from pet (low trust)", -0.1);
                    string[] flinchLines = { "miu...!", "*flinch*", "nn...", "mi..!" };
                    utteranceLine = flinchLines[_random.Next(flinchLines.Length)];
                }
                else
                {
                    double trustFactor = 0.5 + _state.Trust * 0.5;
                    _state.Mood = Math.Clamp(_state.Mood + 0.2 * trustFactor, 0.0, 1.0);
                    _state.Attachment = Math.Clamp(_state.Attachment + 0.1, 0.0, 1.0);
                    _state.Trust = Math.Clamp(_state.Trust + 0.05, 0.0, 1.0);
                    _state.Comfort = Math.Clamp(_state.Comfort + 0.15, 0.0, 1.0);
                    _state.Arousal = Math.Clamp(_state.Arousal - 0.1, 0.0, 1.0);
                    _state.LastPetted = DateTime.UtcNow;
                    _state.CurrentAnimation = AnimationState.Purr;
                    MemorySystem.RecordEvent(_memories, "interaction", "was petted", 0.8);
                    if (_random.NextDouble() < 0.5)
                    {
                        string[] petLines = { "*purr*", "nyaa~", "miu~", "mrrp!", "miu miu~", "*purr purr*" };
                        utteranceLine = petLines[_random.Next(petLines.Length)];
                    }
                }
            }
        }

        if (utteranceLine != null) Utterance?.Invoke(utteranceLine);
        if (soulIntent != null) SoulIntentChanged?.Invoke(soulIntent);
        StateChanged?.Invoke(_state);
    }

    public void Call()
    {
        SoulIntent? soulIntent = null;
        string? utteranceLine = null;

        lock (_lock)
        {
            _state.LastInteraction = DateTime.UtcNow;

            if (_soulCore != null)
            {
                soulIntent = _soulCore.ProcessInteraction("call", _state);
                _soulCore.SyncToBodyState(_state);
                utteranceLine = soulIntent.Expression;
            }
            else
            {
                _state.Attachment = Math.Clamp(_state.Attachment + 0.05, 0.0, 1.0);
            }

            // Set goal to move toward center screen (where the caller is)
            // Soul intent modulates speed: high directApproach = faster response
            double speed = 50.0;
            if (_soulCore != null)
            {
                speed = 30.0 + _soulCore.State.DirectApproach * 30.0;
            }

            double centerX = _screenWidth / 2.0;
            double centerY = _screenHeight / 2.0;
            double dx = centerX - _state.PositionX;
            double dy = centerY - _state.PositionY;
            double dist = Math.Sqrt(dx * dx + dy * dy);

            if (dist > 10.0)
            {
                _currentGoal = new PetGoal
                {
                    Type = GoalType.SeekAttention,
                    Priority = 0.9,
                    Duration = Math.Min(dist / speed + 1.0, 15.0),
                    ElapsedTime = 0,
                    Reason = "called over"
                };

                _currentBehavior = new PetBehavior
                {
                    Animation = AnimationState.Walk,
                    SpeedX = (dx / dist) * speed,
                    SpeedY = (dy / dist) * speed,
                    Duration = _currentGoal.Duration,
                    ElapsedTime = 0
                };

                _state.CurrentGoal = GoalType.SeekAttention;
            }

            MemorySystem.RecordEvent(_memories, "interaction", "was called", 0.4);

            if (utteranceLine == null && _random.NextDouble() < 0.3)
            {
                string[] callLines = { "miu!", "mrrp!", "miu~!", "*trot trot*" };
                utteranceLine = callLines[_random.Next(callLines.Length)];
            }
        }

        if (utteranceLine != null) Utterance?.Invoke(utteranceLine);
        if (soulIntent != null) SoulIntentChanged?.Invoke(soulIntent);
        StateChanged?.Invoke(_state);
    }

    public void Play()
    {
        SoulIntent? soulIntent = null;
        string? utteranceLine = null;

        lock (_lock)
        {
            _state.Boredom = Math.Clamp(_state.Boredom - 0.3, 0.0, 1.0);
            _state.Mood = Math.Clamp(_state.Mood + 0.15, 0.0, 1.0);
            _state.Energy = Math.Clamp(_state.Energy - 0.1, 0.0, 1.0);
            _state.LastInteraction = DateTime.UtcNow;

            if (_soulCore != null)
            {
                soulIntent = _soulCore.ProcessInteraction("play", _state);
                _soulCore.SyncToBodyState(_state);
                utteranceLine = soulIntent.Expression;
            }

            _currentGoal = new PetGoal
            {
                Type = GoalType.Play,
                Priority = 0.9,
                Duration = 5.0 + _random.NextDouble() * 5.0,
                ElapsedTime = 0,
                Reason = "playing with owner!"
            };
            _currentBehavior = BehaviorExecutor.CreateBehavior(_currentGoal, _state, _dna);
            _state.CurrentGoal = GoalType.Play;
            _state.CurrentAnimation = AnimationState.Pounce;

            MemorySystem.RecordEvent(_memories, "interaction", "played together", 0.7);

            if (utteranceLine == null && _random.NextDouble() < 0.5)
            {
                string[] playLines = { "miu~!", "*zoom*", "miu miu!", "nyaa~!", "*pounce*", "miu!!" };
                utteranceLine = playLines[_random.Next(playLines.Length)];
            }
        }

        if (utteranceLine != null) Utterance?.Invoke(utteranceLine);
        if (soulIntent != null) SoulIntentChanged?.Invoke(soulIntent);
        StateChanged?.Invoke(_state);
    }

    public void Talk(string? userText = null)
    {
        string utteranceLine;
        SoulIntent? soulIntent = null;

        lock (_lock)
        {
            _state.LastInteraction = DateTime.UtcNow;
            _state.CurrentAnimation = AnimationState.Look;

            // Briefly pause current behavior so the cat "looks at you"
            _currentGoal = new PetGoal
            {
                Type = GoalType.Idle,
                Priority = 0.8,
                Duration = 2.0 + _random.NextDouble() * 2.0,
                ElapsedTime = 0,
                Reason = "chatting"
            };
            _currentBehavior = new PetBehavior
            {
                Animation = AnimationState.Look,
                SpeedX = 0,
                SpeedY = 0,
                Duration = _currentGoal.Duration,
                ElapsedTime = 0
            };

            MemorySystem.RecordEvent(_memories, "interaction", "talked to", 0.3);

            if (_soulCore != null)
            {
                soulIntent = _soulCore.ProcessInteraction("talk", _state, userText);
                _soulCore.SyncToBodyState(_state);
            }
            else
            {
                _state.Attachment = Math.Clamp(_state.Attachment + 0.05, 0.0, 1.0);
            }

            // Try soul expression first, then fallback to mood-based
            if (soulIntent?.Expression != null)
            {
                utteranceLine = soulIntent.Expression;
            }
            else
            {
                var mood = _state.CurrentMood;
                string[] talkLines = mood switch
                {
                    MoodType.Happy => new[] { "miu~!", "miu miu!", "nyaa~!", "*purr purr*", "mrrrp!", "miu♪" },
                    MoodType.Sad => new[] { "miu...", "...", "mm...", "miu..", "*quiet miu*" },
                    MoodType.Hungry => new[] { "miu! miu!", "miuuu...", "miu..food?", "*miu miu*", "miu!" },
                    MoodType.Sleepy => new[] { "mi...u...", "zzz..miu", "*yaaawn*", "miu..zzz", "mm..miu" },
                    MoodType.Playful => new[] { "miu miu~!", "miu!", "nyaa~!", "*miu miu miu*", "miu!!" },
                    MoodType.Lonely => new[] { "...miu?", "miu!", "miu..here!", "*miu*", "miu~" },
                    MoodType.Anxious => new[] { "mi..miu?", "...miu", "*fidget*", "miu...?" },
                    _ => new[] { "miu~", "mrrp!", "miu", "miu miu", "nyaa~", "*purr*", "miu!" }
                };
                utteranceLine = talkLines[_random.Next(talkLines.Length)];
            }
        }

        Utterance?.Invoke(utteranceLine);
        if (soulIntent != null) SoulIntentChanged?.Invoke(soulIntent);
        StateChanged?.Invoke(_state);
    }

    public void Scare()
    {
        SoulIntent? soulIntent = null;
        string? utteranceLine = null;

        lock (_lock)
        {
            _state.Mood = Math.Clamp(_state.Mood - 0.15, 0.0, 1.0);
            _state.LastInteraction = DateTime.UtcNow;
            _state.CurrentAnimation = AnimationState.Hiss;

            if (_soulCore != null)
            {
                soulIntent = _soulCore.ProcessInteraction("scare", _state);
                _soulCore.SyncToBodyState(_state);
                utteranceLine = soulIntent.Expression;
            }
            else
            {
                _state.Trust = Math.Clamp(_state.Trust - 0.05, 0.0, 1.0);
            }

            // Briefly set to idle goal so the hiss animation plays
            _currentGoal = new PetGoal
            {
                Type = GoalType.Idle,
                Priority = 0.9,
                Duration = 2.0 + _random.NextDouble() * 2.0,
                ElapsedTime = 0,
                Reason = "startled!"
            };
            _currentBehavior = new PetBehavior
            {
                Animation = AnimationState.Hiss,
                SpeedX = 0,
                SpeedY = 0,
                Duration = _currentGoal.Duration,
                ElapsedTime = 0
            };

            _state.Arousal = Math.Clamp(_state.Arousal + 0.2, 0.0, 1.0);

            MemorySystem.RecordEvent(_memories, "interaction", "was scared", -0.3);

            if (utteranceLine == null)
            {
                string[] scareLines = { "MIIIU!", "*hiss*", "MROW!", "!!", "miu!!!", "*hissss*" };
                utteranceLine = scareLines[_random.Next(scareLines.Length)];
            }
        }

        if (utteranceLine != null) Utterance?.Invoke(utteranceLine);
        if (soulIntent != null) SoulIntentChanged?.Invoke(soulIntent);
        StateChanged?.Invoke(_state);

        // Soul or trust determines if cat retreats
        bool shouldRetreat = _soulCore != null
            ? soulIntent?.Type == "retreat" || soulIntent?.Type == "seekComfort"
            : _state.Trust < 0.4;

        if (shouldRetreat)
        {
            ReturnToNest();
        }
    }

    public void ReturnToNest()
    {
        SoulIntent? soulIntent = null;
        string? utteranceLine = null;

        lock (_lock)
        {
            _state.LastInteraction = DateTime.UtcNow;

            if (_soulCore != null)
            {
                soulIntent = _soulCore.ProcessInteraction("return", _state);
                _soulCore.SyncToBodyState(_state);
                utteranceLine = soulIntent.Expression;
            }

            double dx = _dna.FavoriteNestX - _state.PositionX;
            double dy = _dna.FavoriteNestY - _state.PositionY;
            double dist = Math.Sqrt(dx * dx + dy * dy);

            // Soul's nest return speed preference modulates actual speed
            double speed = 40.0;
            if (_soulCore != null)
            {
                speed = 25.0 + _soulCore.State.NestReturnSpeed * 30.0;
            }

            _currentGoal = new PetGoal
            {
                Type = GoalType.ReturnToNest,
                Priority = 1.0,
                Duration = Math.Min(dist / speed + 1.0, 20.0),
                ElapsedTime = 0,
                Reason = "called home"
            };

            double speedX = dist > 5.0 ? (dx / dist) * speed : 0;
            double speedY = dist > 5.0 ? (dy / dist) * speed : 0;

            _currentBehavior = new PetBehavior
            {
                Animation = AnimationState.Walk,
                SpeedX = speedX,
                SpeedY = speedY,
                Duration = _currentGoal.Duration,
                ElapsedTime = 0
            };

            _state.CurrentGoal = GoalType.ReturnToNest;
            MemorySystem.RecordEvent(_memories, "interaction", "called home", 0.3);

            if (utteranceLine == null && _random.NextDouble() < 0.4)
            {
                string[] lines = { "miu~", "*trot trot*", "miu..home", "miu~.." };
                utteranceLine = lines[_random.Next(lines.Length)];
            }
        }

        if (utteranceLine != null) Utterance?.Invoke(utteranceLine);
        if (soulIntent != null) SoulIntentChanged?.Invoke(soulIntent);
        StateChanged?.Invoke(_state);
    }

    public void EnterDeepSleep()
    {
        lock (_lock)
        {
            _isInDeepSleep = true;
            _mouseAttentionActive = false;
            _mouseAttentionTimer = 0;
            _modulation = null;
            _modulationElapsed = 0;

            if (_state.IsInNest)
            {
                ForceSleepBehaviorNoLock();
            }
            else
            {
                ForceReturnToNestForDeepSleepNoLock();
            }

            MemorySystem.RecordEvent(_memories, "interaction", "entered deep sleep", 0.2);
        }

        Utterance?.Invoke("zzz... deep sleep");
        StateChanged?.Invoke(_state);
    }

    public void WakeFromDeepSleep()
    {
        lock (_lock)
        {
            if (!_isInDeepSleep) return;

            _isInDeepSleep = false;
            _consolidationTimer = 0;
            _walkingToNestForGoal = false;

            _state.IsAsleep = false;
            _currentGoal = new PetGoal
            {
                Type = GoalType.Idle,
                Priority = 0.8,
                Duration = 2.0 + _random.NextDouble() * 2.0,
                ElapsedTime = 0,
                Reason = "woke up from deep sleep"
            };
            _currentBehavior = BehaviorExecutor.CreateBehavior(_currentGoal, _state, _dna);
            _state.CurrentGoal = GoalType.Idle;

            MemorySystem.RecordEvent(_memories, "interaction", "woke from deep sleep", 0.2);
        }

        Utterance?.Invoke("miu~ awake");
        StateChanged?.Invoke(_state);
    }

    public void SetUserMode(UserMode mode)
    {
        lock (_lock)
        {
            _state.UserMode = mode;
        }
    }

    public void NotifyMousePosition(double mouseX, double mouseY)
    {
        lock (_lock)
        {
            _mouseX = mouseX;
            _mouseY = mouseY;
        }
    }

    public void SetLlmModulation(LlmModulation modulation)
    {
        lock (_lock)
        {
            _modulation = modulation;
            _modulationElapsed = 0;

            // Apply immediate mood shift
            if (modulation.MoodShift != 0)
            {
                _state.Mood = Math.Clamp(_state.Mood + modulation.MoodShift, 0.0, 1.0);
            }
        }
    }

    public PetGoal? GetCurrentGoal()
    {
        lock (_lock)
        {
            return _currentGoal;
        }
    }

    private void OnTimerElapsed(object? sender, ElapsedEventArgs e)
    {
        PerformTick();
    }

    private void PerformTick()
    {
        string? utteranceLine = null;

        lock (_lock)
        {
            // 1. Calculate deltaSeconds
            DateTime now = DateTime.UtcNow;
            double deltaSeconds = (now - _lastTick).TotalSeconds;
            _lastTick = now;

            // Cap delta to prevent huge jumps (e.g., after breakpoint or system sleep)
            deltaSeconds = Math.Min(deltaSeconds, 1.0);

            // 2. Update drives
            DriveSystem.UpdateDrives(_state, _dna, deltaSeconds);

            // 2b. Soul tick — passive updates, intent re-evaluation
            if (_soulCore != null)
            {
                _soulCore.Tick(_state, deltaSeconds);
                _soulCore.SyncToBodyState(_state);

                // Periodic batch training
                _batchTrainTimer += deltaSeconds;
                if (_batchTrainTimer >= BatchTrainInterval)
                {
                    _batchTrainTimer = 0;
                    SoulTrainer.TrainBatch(
                        _soulCore.State, _soulCore.Seed, _soulCore.Episodes,
                        _soulCore.Model, _soulCore.Dialogue, _soulCore.Tokenizer);
                }

                // Sleep consolidation: train the neural model during sleep
                if (_state.IsAsleep && _soulCore.Consolidation != null)
                {
                    _consolidationTimer += deltaSeconds;
                    // Deep sleep trains faster, normal sleep trains gently.
                    double interval = _isInDeepSleep ? DeepSleepConsolidationInterval : 2.0;
                    if (_consolidationTimer >= interval)
                    {
                        _consolidationTimer = 0;
                        int steps = _isInDeepSleep ? 3 : 1;
                        for (int i = 0; i < steps; i++)
                            _soulCore.RunConsolidationStep();
                    }
                }
                else
                {
                    _consolidationTimer = 0;
                }
            }

            // 3. Expire LLM modulation if needed
            if (_modulation != null)
            {
                _modulationElapsed += deltaSeconds;
                if (_modulation.DurationSec > 0 && _modulationElapsed >= _modulation.DurationSec)
                {
                    _modulation = null;
                    _modulationElapsed = 0;
                }
            }

            // 4. Goal control
            bool goalChanged = false;
            if (_isInDeepSleep)
            {
                if (_state.IsInNest)
                {
                    if (_currentGoal?.Type != GoalType.Sleep || _currentBehavior == null)
                    {
                        ForceSleepBehaviorNoLock();
                        goalChanged = true;
                    }
                }
                else
                {
                    if (_currentGoal?.Type != GoalType.ReturnToNest || _currentBehavior == null)
                    {
                        ForceReturnToNestForDeepSleepNoLock();
                        goalChanged = true;
                    }
                }
            }
            else if (_currentGoal == null || _currentGoal.IsComplete)
            {
                var urgencies = DriveSystem.CalculateUrgencies(_state, _dna);
                var soulIntent = _soulCore?.CurrentIntent;
                PetGoal newGoal = GoalSelector.SelectGoal(urgencies, _state, _dna, _modulation, soulIntent);

                _currentGoal = newGoal;
                _state.CurrentGoal = newGoal.Type;
                goalChanged = true;

                // 5. Create behavior for new goal
                // Sleep and Rest should happen at the nest — walk there first if not already near
                if ((newGoal.Type == GoalType.Sleep || newGoal.Type == GoalType.Rest) && !_state.IsInNest)
                {
                    // Phase 1: walk to nest, then the tick loop will switch to actual sleep/rest
                    _currentBehavior = BehaviorExecutor.CreateBehavior(
                        new PetGoal { Type = GoalType.ReturnToNest, Duration = newGoal.Duration, Reason = "heading to nest" },
                        _state, _dna);
                    _walkingToNestForGoal = true;
                }
                else
                {
                    _currentBehavior = BehaviorExecutor.CreateBehavior(_currentGoal, _state, _dna);
                    _walkingToNestForGoal = false;
                }
            }

            // 4b. If walking to nest for Sleep/Rest and arrived, switch to actual behavior
            if (!_isInDeepSleep && _walkingToNestForGoal && _state.IsInNest && _currentGoal != null)
            {
                _currentBehavior = BehaviorExecutor.CreateBehavior(_currentGoal, _state, _dna);
                _walkingToNestForGoal = false;
            }

            // 5b. Try utterance on goal change
            if (goalChanged)
            {
                utteranceLine = UtteranceGenerator.TryGenerateUtterance(_state, _currentGoal, _modulation, _soulCore?.State);
                if (utteranceLine != null && _currentBehavior != null)
                {
                    _currentBehavior.Utterance = utteranceLine;
                }
            }

            // 6. Execute behavior
            if (_currentBehavior != null)
            {
                BehaviorExecutor.ExecuteBehavior(_currentBehavior, _state, deltaSeconds, _screenWidth, _screenHeight);

                // If behavior is complete but goal isn't, create a new behavior
                // (useful for Play which alternates animations)
                if (_currentBehavior.IsComplete && _currentGoal != null && !_currentGoal.IsComplete)
                {
                    if (_currentGoal.Type == GoalType.Play)
                    {
                        // Alternate between Run and Idle for play
                        _currentBehavior = BehaviorExecutor.CreateBehavior(_currentGoal, _state, _dna);
                        if (_currentBehavior.Animation == AnimationState.Run)
                        {
                            // Sometimes switch to brief idle pause during play
                            if (_random.NextDouble() < 0.3)
                            {
                                _currentBehavior.Animation = AnimationState.Idle;
                                _currentBehavior.SpeedX = 0;
                                _currentBehavior.SpeedY = 0;
                                _currentBehavior.Duration = 0.5 + _random.NextDouble() * 1.0;
                            }
                        }
                    }
                    else
                    {
                        _currentBehavior = BehaviorExecutor.CreateBehavior(_currentGoal, _state, _dna);
                    }
                }

                // Advance goal elapsed time
                if (_currentGoal != null)
                {
                    _currentGoal.ElapsedTime += deltaSeconds;
                }
            }

            // 7. Update mood
            DriveSystem.UpdateMood(_state, deltaSeconds);

            // 7b. Update comfort and arousal
            DriveSystem.UpdateComfortArousal(_state, _dna, deltaSeconds);

            // 7c. Check nest proximity
            {
                double ndx = _dna.FavoriteNestX - _state.PositionX;
                double ndy = _dna.FavoriteNestY - _state.PositionY;
                double nestDist = Math.Sqrt(ndx * ndx + ndy * ndy);
                _state.IsInNest = nestDist < 60.0;
                if (_state.IsInNest)
                {
                    _state.Comfort = Math.Clamp(_state.Comfort + 0.002 * deltaSeconds, 0.0, 1.0);
                }
            }

            // 7d. Mouse attention (layered, not constant)
            if (!_isInDeepSleep && _state.UserMode != UserMode.Quiet)
            {
                double mdx = _mouseX - _state.PositionX;
                double mdy = _mouseY - _state.PositionY;
                double mouseDist = Math.Sqrt(mdx * mdx + mdy * mdy);

                // Occasionally look toward cursor if close and conditions fit
                if (mouseDist < 300 && mouseDist > 30 && !_state.IsAsleep)
                {
                    _mouseAttentionTimer += deltaSeconds;
                    bool shouldNotice = _state.Attachment > 0.3 &&
                                        _state.UserMode == UserMode.Affectionate
                                        ? _mouseAttentionTimer > 1.0
                                        : _mouseAttentionTimer > 3.0;

                    if (shouldNotice && _random.NextDouble() < 0.02)
                    {
                        // Face the cursor
                        if (mdx > 0) _state.Facing = FacingDirection.Right;
                        else _state.Facing = FacingDirection.Left;

                        // Small chance to briefly follow (only in Affectionate mode with high attachment)
                        if (_state.UserMode == UserMode.Affectionate &&
                            _state.Attachment > 0.5 &&
                            !_mouseAttentionActive &&
                            _random.NextDouble() < 0.15)
                        {
                            _mouseAttentionActive = true;
                            _mouseAttentionTimer = 0;
                        }
                    }
                }
                else
                {
                    _mouseAttentionTimer = 0;
                    _mouseAttentionActive = false;
                }

                // If actively following mouse, apply gentle drift toward it (time-limited)
                if (_mouseAttentionActive && _currentBehavior != null)
                {
                    _mouseAttentionTimer += deltaSeconds;
                    if (_mouseAttentionTimer > 4.0) // Stop after 4 seconds max
                    {
                        _mouseAttentionActive = false;
                        _mouseAttentionTimer = 0;
                    }
                    else
                    {
                        double mdx2 = _mouseX - _state.PositionX;
                        double mdy2 = _mouseY - _state.PositionY;
                        double md2 = Math.Sqrt(mdx2 * mdx2 + mdy2 * mdy2);
                        if (md2 > 40)
                        {
                            double followSpeed = 15.0;
                            _state.PositionX += (mdx2 / md2) * followSpeed * deltaSeconds;
                            _state.PositionY += (mdy2 / md2) * followSpeed * deltaSeconds;
                        }
                    }
                }
            }

            // 8. Increment TotalTicksLived and update DaysSurvived
            _state.TotalTicksLived++;
            _state.DaysSurvived = (int)(DateTime.UtcNow - _dna.BornAt).TotalDays;
        }

        // Fire events outside the lock to prevent deadlocks
        if (utteranceLine != null)
        {
            Utterance?.Invoke(utteranceLine);
        }

        StateChanged?.Invoke(_state);
    }

    // ════════════════════════════════════════════════════════════
    // Dialogue — the soul speaks through the body
    // ════════════════════════════════════════════════════════════

    public string SendDialogue(string userText)
    {
        // Sync version: only uses local neural model (no LLM)
        return SendDialogueInternal(userText, llmReply: null);
    }

    public async Task<string> SendDialogueAsync(string userText)
    {
        // Try LLM dialogue first (outside the lock — it's async I/O)
        string? llmReply = null;
        if (LlmDialogueProvider != null && _soulCore != null)
        {
            try
            {
                SoulState soul;
                SoulSeed seed;
                PetState stateCopy;
                PetDNA dna;
                List<MemoryItem> memories;

                lock (_lock)
                {
                    soul = _soulCore.State;
                    seed = _soulCore.Seed;
                    stateCopy = _state;
                    dna = _dna;
                    memories = _memories;
                }

                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                llmReply = await Task.Run(() =>
                    LlmDialogueProvider(userText, stateCopy, dna, soul, seed, memories), cts.Token);
            }
            catch (Exception llmEx)
            {
                System.Diagnostics.Debug.WriteLine($"[LifeEngine] LLM dialogue failed: {llmEx.Message}");
            }
        }

        return SendDialogueInternal(userText, llmReply);
    }

    private string SendDialogueInternal(string userText, string? llmReply)
    {
        string reply;
        SoulIntent? soulIntent = null;

        try
        {
            lock (_lock)
            {
                _state.LastInteraction = DateTime.UtcNow;
                _state.CurrentAnimation = AnimationState.Look;

                _lastUserDialogue = userText;

                if (_soulCore != null)
                {
                    soulIntent = _soulCore.ProcessInteraction("talk", _state, userText);
                    _soulCore.SyncToBodyState(_state);
                }

                if (!string.IsNullOrWhiteSpace(llmReply))
                {
                    reply = llmReply;
                }
                else if (_soulCore != null)
                {
                    reply = _soulCore.GenerateDialogueReply(userText, _state);
                }
                else
                {
                    reply = "miu~?";
                }

                _lastCreatureReply = reply;

                _currentGoal = new PetGoal
                {
                    Type = GoalType.Idle, Priority = 0.8,
                    Duration = 3.0 + _random.NextDouble() * 2.0,
                    Reason = "chatting"
                };
                _currentBehavior = new PetBehavior
                {
                    Animation = AnimationState.Look,
                    Duration = _currentGoal.Duration,
                };

                var truncText = string.IsNullOrEmpty(userText) ? "" : userText[..Math.Min(30, userText.Length)];
                MemorySystem.RecordEvent(_memories, "interaction", $"talked: {truncText}", 0.3);
            }

            DialogueReply?.Invoke(reply);
            if (soulIntent != null) SoulIntentChanged?.Invoke(soulIntent);
            StateChanged?.Invoke(_state);

            return reply;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[LifeEngine] SendDialogue failed: {ex.Message}\n{ex.StackTrace}");
            return "miu...?";
        }
    }

    // ════════════════════════════════════════════════════════════
    // Teaching — the user shapes the soul
    // ════════════════════════════════════════════════════════════

    public void Teach(string question, string answer, string? styleHint = null)
    {
        try
        {
            lock (_lock)
            {
                _soulCore?.TeachKnowledge(question, answer, styleHint);
                _state.LastInteraction = DateTime.UtcNow;
                var truncQ = string.IsNullOrEmpty(question) ? "" : question[..Math.Min(30, question.Length)];
                MemorySystem.RecordEvent(_memories, "teaching", $"taught: {truncQ}", 0.5);
            }

            Utterance?.Invoke("miu~! *listens*");
            StateChanged?.Invoke(_state);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[LifeEngine] Teach failed: {ex.Message}\n{ex.StackTrace}");
        }
    }

    public void TeachReply(string question, string currentReply, string targetReply, string? styleHint = null)
    {
        try
        {
            lock (_lock)
            {
                _soulCore?.TeachReplyCorrection(question, currentReply, targetReply, styleHint);
                _state.LastInteraction = DateTime.UtcNow;
                var truncQ = string.IsNullOrEmpty(question) ? "" : question[..Math.Min(30, question.Length)];
                MemorySystem.RecordEvent(_memories, "teaching", $"corrected reply for: {truncQ}", 0.6);
            }

            Utterance?.Invoke("miu! *learns*");
            StateChanged?.Invoke(_state);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[LifeEngine] TeachReply failed: {ex.Message}\n{ex.StackTrace}");
        }
    }

    public void ApproveLastReply()
    {
        lock (_lock)
        {
            if (_lastUserDialogue != null && _lastCreatureReply != null && _soulCore != null)
            {
                _soulCore.ApproveReply(_lastUserDialogue, _lastCreatureReply);
                MemorySystem.RecordEvent(_memories, "teaching", "reply approved", 0.4);
            }
        }

        Utterance?.Invoke("*purr*");
    }

    public int ImportKnowledge(string content, string? topic = null)
    {
        int count;
        lock (_lock)
        {
            count = _soulCore?.ImportKnowledge(content, topic) ?? 0;
            if (count > 0)
                MemorySystem.RecordEvent(_memories, "teaching", $"imported {count} knowledge entries", 0.5);
        }

        if (count > 0)
            Utterance?.Invoke($"miu~! *{count} learned*");

        return count;
    }

    public void Dispose()
    {
        Stop();
        _timer.Dispose();
    }

    private void ForceReturnToNestForDeepSleepNoLock()
    {
        double dx = _dna.FavoriteNestX - _state.PositionX;
        double dy = _dna.FavoriteNestY - _state.PositionY;
        double dist = Math.Sqrt(dx * dx + dy * dy);
        double speed = _soulCore != null
            ? 25.0 + _soulCore.State.NestReturnSpeed * 30.0
            : 40.0;

        _currentGoal = new PetGoal
        {
            Type = GoalType.ReturnToNest,
            Priority = 1.0,
            Duration = Math.Min(dist / Math.Max(1.0, speed) + 1.0, 20.0),
            ElapsedTime = 0,
            Reason = "heading to nest for deep sleep"
        };

        _currentBehavior = BehaviorExecutor.CreateBehavior(_currentGoal, _state, _dna);
        _state.CurrentGoal = GoalType.ReturnToNest;
    }

    private void ForceSleepBehaviorNoLock()
    {
        _walkingToNestForGoal = false;
        _currentGoal = new PetGoal
        {
            Type = GoalType.Sleep,
            Priority = 1.0,
            Duration = 60.0,
            ElapsedTime = 0,
            Reason = "deep sleep training"
        };
        _currentBehavior = BehaviorExecutor.CreateBehavior(_currentGoal, _state, _dna);
        _state.CurrentGoal = GoalType.Sleep;
        _state.CurrentAnimation = AnimationState.Sleep;
    }
}
