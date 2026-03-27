# WindowsPet — Function Reference

## WindowsPet.Domain

### Enums

#### `AnimationState`
`Idle | Walk | Sit | Sleep | Eat | Look | Run | Stretch | Yawn | Purr | Lick | Pounce | Roll | Hiss`

#### `DriveType`
`Hunger | Sleep | Curiosity | Attachment | Comfort | Boredom`

#### `GoalType`
`Idle | Wander | Eat | Rest | Sleep | Explore | SeekAttention | ReturnToNest | Play | Groom`

#### `FacingDirection`
`Left | Right`

#### `MoodType`
`Content | Happy | Sad | Anxious | Playful | Sleepy | Hungry | Lonely`

#### `UserMode`
`Normal | Quiet | Affectionate`

### Models

#### `PetDNA`
Immutable personality. Created once at birth.
- `string Name`
- `double BaseCuriosity` — innate exploration tendency (0-1)
- `double BaseSociability` — innate social need (0-1)
- `double BaseEnergy` — energy capacity modifier (0-1)
- `double HungerRate` — hunger growth per second (0.001-0.01)
- `double EnergyDecayRate` — energy drain per second
- `double BoredomRate` — boredom growth per second
- `double FavoriteNestX, FavoriteNestY` — home position
- `DateTime BornAt`
- `string Personality` — short descriptor
- `static PetDNA CreateDefault()` — returns balanced defaults

#### `PetState`
Mutable runtime state. Updated every tick.
- `double Hunger, Energy, Mood, Boredom, Attachment, Trust, Comfort, Arousal` — all 0-1
- `bool IsInNest` — whether cat is near the nest
- `UserMode UserMode` — Normal, Quiet, or Affectionate
- `double PositionX, PositionY` — screen coordinates
- `FacingDirection Facing`
- `AnimationState CurrentAnimation`
- `GoalType CurrentGoal`
- `MoodType CurrentMood`
- `bool IsAsleep, IsEating`
- `DateTime LastFed, LastPetted, LastInteraction, SessionStart`
- `long TotalTicksLived`
- `int DaysSurvived`
- `static PetState CreateDefault()` — moderate starting values

#### `PetGoal`
A selected behavioral goal with duration.
- `GoalType Type`
- `double Priority`
- `double Duration` — total seconds
- `double ElapsedTime`
- `bool IsComplete` — true when ElapsedTime >= Duration
- `string? Reason` — human-readable reason

#### `PetBehavior`
Frame-by-frame execution plan for a goal.
- `AnimationState Animation`
- `double SpeedX, SpeedY` — pixels per second
- `double Duration, ElapsedTime`
- `bool IsComplete`
- `string? Utterance`

#### `MemoryItem`
A recorded interaction or event.
- `DateTime Timestamp`
- `string EventType` — "fed", "petted", "called", "explored", etc.
- `string Detail`
- `double EmotionalValence` — -1 (negative) to +1 (positive)

#### `Inventory`
Collection of items.
- `List<InventoryEntry> Items`
- `void AddItem(string name, int count = 1)`
- `bool RemoveItem(string name, int count = 1)`
- `bool HasItem(string name)`
- `int GetCount(string name)`

#### `AppSettings`
Application configuration.
- `double TicksPerSecond` — default 10
- `bool ShowDebugWindow` — default true
- `double PetScale` — default 2.0
- `bool EnableUtterances` — default true
- `bool TopMost` — default true

#### `LlmSettings`
LLM provider configuration.
- `bool EnableLlm` — default false
- `string Provider` — "deepseek" or "none"
- `string ApiKey` — NOT stored in JSON, stored separately
- `string BaseUrl` — default "https://api.deepseek.com"
- `string Model` — default "deepseek-chat"
- `int TimeoutSeconds` — default 30
- `double PollIntervalSeconds` — default 60

#### `LlmModulation`
Structured LLM output for behavior modulation.
- `double GoalBias` — goal priority shift (-1 to 1)
- `double MoodShift` — mood nudge (-1 to 1)
- `double CuriosityBias` — exploration bias (-1 to 1)
- `double SocialBias` — social seeking bias (-1 to 1)
- `double InitiativeBias` — spontaneous action bias (-1 to 1)
- `string? SpeechIntent` — suggested utterance, max 12 chars
- `double DurationSec` — modulation lifespan (10-120)
- `static LlmModulation NoOp()` — neutral modulation

#### `SoulSeed`
Initial temperament prior. Created once at birth, not modified.
- `string Id` — unique identifier
- `DateTime CreatedAt`
- `double ApproachTendency` — approach vs withdraw (0-1)
- `double Nervousness` — anxiety sensitivity (0-1)
- `double Curiosity` — novelty seeking (0-1)
- `double BondingSpeed` — attachment formation rate (0-1)
- `double Expressiveness` — utterance frequency tendency (0-1)
- `double Resilience` — recovery from negative events (0-1)
- `double NestAffinity` — home gravity (0-1)
- `static SoulSeed CreateDefault()` — randomized starting temperament

#### `SoulState`
Current learned state of the soul. Evolves through interaction.
- **Relationship**: `double Trust, Attachment, Comfort, Tension, Willingness, Repairability`
- **Body-usage prefs**: `double DirectApproach, RoamPreference, FollowPreference, MotionPreference, NestReturnSpeed`
- **Expression**: `Dictionary<string, List<string>> LearnedExpressions`, `Dictionary<string, int> UserPhraseHistory`
- **Model weights**: `Dictionary<string, double> ActionWeights`, `Dictionary<string, double> ResponseWeights`
- **Neural training state**: `int AdamStep`, `int ConsolidationCount`, `DateTime LastConsolidatedAt`, `int TotalModelTrainSteps`, `double AverageTrainLoss`, `bool UseNeuralModel`
- **Tracking**: `int TotalEpisodes, TotalPositiveEvents, TotalNegativeEvents`, `double EmotionalValence`, `DateTime LastTrainedAt`
- `static SoulState CreateDefault()`

#### `SoulMemoryEntry`
Rich soul memory with emotional salience.
- `string Id, Category, Tag, Summary`
- `double Valence` — emotional valence (-1 to 1)
- `double Salience` — importance, decays over time (0-1)
- `int ReinforceCount` — times reinforced
- `double TrustAtTime, AttachmentAtTime` — relationship snapshot

#### `SoulEpisode`
Complete interaction episode — fundamental training data unit.
- `string Id, UserAction, UserText?`
- **State before**: `HungerBefore, EnergyBefore, MoodBefore, TrustBefore, AttachmentBefore, ComfortBefore, ArousalBefore, TensionBefore`
- **Context**: `WasInNest, CurrentGoalBefore, CurrentMoodBefore, SecondsSinceLastInteraction`
- **Result**: `SoulReaction, ExpressionOutput?`
- **Dialogue**: `DialogueReply?` — neural model reply, `TargetReply?` — teaching correction target, `UserApproved` — user approved this reply, `StyleHint?` — style guidance
- **Neural predictions**: `IntendedBodyIntent?`, `IntentIntensity`, `ShouldRemember`, `PredictedSalience`
- **Deltas**: `TrustDelta, AttachmentDelta, ComfortDelta, TensionDelta, ValenceDelta`
- `bool Trained` — consumed by rule-based trainer
- `bool ModelTrained` — consumed by neural trainer

#### `SoulIntent`
Abstract intent from soul to body.
- `string Type` — "approach", "retreat", "stay", "seekComfort", "observe", "express", "followBriefly", "remainDistant", "guardNote", "respondSoftly", "idle"
- `double Intensity` — strength of desire (0-1)
- `string? Expression` — optional utterance
- `double DurationHint` — suggested duration in seconds
- `double EmotionalTone` — feeling about this intent (-1 to 1)
- `bool Consumed` — whether body has consumed this intent

#### `KnowledgeEntry`
A piece of taught knowledge — question-answer pair as training data.
- `string Id` — 8-char hex identifier
- `string Question` — the question or prompt
- `string Answer` — the target answer
- `string? StyleHint` — optional style guidance (e.g., "explain simply")
- `string Source` — "direct", "correction", or "import"
- `int TrainCount` — times used in training
- `DateTime CreatedAt`
- `string? Topic` — optional category tag

---

## WindowsPet.Engine

### `ILifeEngine`
Main engine interface.
- `event Action<PetState>? StateChanged` — fired every tick
- `event Action<string>? Utterance` — fired when pet speaks
- `event Action<SoulIntent>? SoulIntentChanged` — fired when soul generates new intent
- `event Action<string>? DialogueReply` — fired when soul generates a dialogue reply
- `PetState CurrentState { get; }`
- `PetDNA DNA { get; }`
- `List<MemoryItem> Memories { get; }`
- `SoulCore? Soul { get; }` — attached soul (null if no soul)
- `bool IsRunning { get; }`
- `void Start()` — begins tick loop
- `void Stop()` — stops tick loop
- `void Tick()` — manual tick for testing
- `void Feed()` — feed interaction
- `void Pet()` — pet interaction (soul-dependent acceptance)
- `void Call()` — call interaction (speed modulated by soul)
- `void Play()` — play interaction
- `void Talk(string? userText = null)` — talk interaction, optional user text for phrase learning
- `void Scare()` — scare interaction (soul determines retreat)
- `void ReturnToNest()` — send cat home (speed modulated by soul)
- `void SetUserMode(UserMode mode)` — set Normal/Quiet/Affectionate
- `void NotifyMousePosition(double x, double y)` — feed cursor position
- `void SetLlmModulation(LlmModulation modulation)` — apply LLM bias
- `PetGoal? GetCurrentGoal()` — current goal
- `string SendDialogue(string userText)` — send dialogue message, returns soul's reply
- `void Teach(string question, string answer, string? styleHint = null)` — teach Q&A pair
- `void TeachReply(string question, string currentReply, string targetReply, string? styleHint = null)` — correct a reply
- `void ApproveLastReply()` — reinforce the last reply
- `int ImportKnowledge(string content, string? topic = null)` — import text as knowledge, returns entry count

### `LifeEngine : ILifeEngine`
Full implementation.
- Constructor: `LifeEngine(PetDNA dna, PetState state, List<MemoryItem> memories)`
- `void AttachSoul(SoulCore soul)` — attach soul to body, call before Start()

### Systems

#### `DriveSystem` (static)
- `void UpdateDrives(PetState state, PetDNA dna, double deltaSeconds)` — decay/recover drives
- `Dictionary<DriveType, double> CalculateUrgencies(PetState state, PetDNA dna)` — urgency scores
- `void UpdateMood(PetState state, double deltaSeconds)` — derive mood from drives
- `void UpdateComfortArousal(PetState state, PetDNA dna, double deltaSeconds)` — comfort/arousal dynamics

#### `GoalSelector` (static)
- `PetGoal SelectGoal(Dictionary<DriveType, double> urgencies, PetState state, PetDNA dna, LlmModulation? modulation, SoulIntent? soulIntent = null)` — utility-based goal selection with soul intent bias and jitter

#### `BehaviorExecutor` (static)
- `PetBehavior CreateBehavior(PetGoal goal, PetState state, PetDNA dna)` — map goal to movement/animation
- `void ExecuteBehavior(PetBehavior behavior, PetState state, double deltaSeconds, double screenWidth, double screenHeight)` — frame update

#### `UtteranceGenerator` (static)
- `string? TryGenerateUtterance(PetState state, PetGoal? goal, LlmModulation? modulation, SoulState? soulState = null)` — occasional speech, uses soul-learned expressions when available

#### `SoulCore`
The soul — the real creature. Interprets interactions, forms memories, generates dialogue, produces abstract intents.
- Constructor: `SoulCore(SoulSeed seed, SoulState soul, List<SoulMemoryEntry> memories, List<SoulEpisode> episodes)`
- **Properties**: `SoulState State`, `SoulSeed Seed`, `List<SoulMemoryEntry> Memories`, `List<SoulEpisode> Episodes`, `SoulIntent? CurrentIntent`, `SoulNetwork? Model`, `SoulDialogue? Dialogue`, `SoulTokenizer? Tokenizer`, `SoulConsolidation? Consolidation`, `List<KnowledgeEntry>? Knowledge`, `bool IsModelWarmedUp`
- `void AttachModel(SoulNetwork model, SoulTokenizer tokenizer, List<KnowledgeEntry>? knowledge = null)` — attach neural model and components
- `void Tick(PetState bodyState, double deltaSeconds)` — passive updates, intent re-evaluation
- `SoulIntent ProcessInteraction(string userAction, PetState bodyState, string? userText = null)` — process user action, returns reactive intent
- `void SyncToBodyState(PetState bodyState)` — sync soul relationship state to body
- `string GenerateDialogueReply(string userText, PetState bodyState)` — generate neural dialogue reply with fallback
- `void TeachKnowledge(string question, string answer, string? styleHint = null)` — teach Q&A pair
- `void TeachReplyCorrection(string question, string currentReply, string targetReply, string? styleHint = null)` — correct reply with target
- `void ApproveReply(string question, string reply)` — approve and reinforce a reply
- `int ImportKnowledge(string content, string? topic = null)` — parse text into knowledge entries
- `void RunConsolidation(List<SoulMemoryEntry> memories)` — full sleep consolidation
- `double RunConsolidationStep()` — single incremental consolidation step (for sleep ticks)

#### `SoulTrainer` (static)
Real gradient-based training with rule-based complement.
- `void TrainOnEpisode(SoulState soul, SoulSeed seed, SoulEpisode episode, SoulNetwork? model = null, SoulDialogue? dialogue = null, SoulTokenizer? tokenizer = null)` — immediate micro-training (rule-based + neural)
- `int TrainBatch(SoulState soul, SoulSeed seed, List<SoulEpisode> episodes, SoulNetwork? model = null, SoulDialogue? dialogue = null, SoulTokenizer? tokenizer = null, int maxBatch = 20)` — batch training on untrained episodes
- `void AdamStep(List<Tensor> parameters, SoulState soul)` — Adam optimizer step with learning rate decay
- `Dictionary<int, (double[] m, double[] v)> SaveAdamState()` — save optimizer state for persistence
- `void LoadAdamState(Dictionary<int, (double[] m, double[] v)> state)` — restore optimizer state

#### `SoulConsolidation`
Sleep/dream consolidation — the soul learns during sleep.
- Constructor: `SoulConsolidation(SoulNetwork model, SoulDialogue dialogue, SoulTokenizer tokenizer, Random? rng = null)`
- **Properties**: `bool IsConsolidating`, `double Progress`, `int StepsCompleted`, `double LastConsolidationLoss`
- `ConsolidationResult Consolidate(SoulState soul, SoulSeed seed, List<SoulMemoryEntry> memories, List<SoulEpisode> episodes, List<KnowledgeEntry>? knowledge = null, int maxSteps = -1)` — full consolidation cycle
- `double ConsolidateStep(SoulState soul, SoulSeed seed, List<SoulEpisode> episodes, List<KnowledgeEntry>? knowledge = null)` — single incremental step (returns loss or -1)

#### `ConsolidationResult`
- `bool Success`
- `int EpisodesReplayed`
- `int StepsCompleted`
- `double AverageLoss`

#### `MemorySystem` (static)
- `void RecordEvent(List<MemoryItem> memories, string eventType, string detail, double valence)` — add memory (FIFO 100)
- `List<MemoryItem> GetRecentMemories(List<MemoryItem> memories, int count = 10)` — query recent
- `double CalculateOverallSentiment(List<MemoryItem> memories, int recentCount = 20)` — average valence

---

## WindowsPet.Engine.SoulModel

### `Tensor`
Tensor with automatic differentiation support. Inspired by micrograd — transparent, local, user-owned.
- `double[] Data` — flat row-major storage
- `double[] Grad` — gradient of loss w.r.t. this tensor
- `int Rows, Cols` — shape
- `bool RequiresGrad` — whether this is a learnable parameter
- `int Length` — total element count
- `double this[int row, int col]` — 2D indexer
- `double this[int i]` — flat indexer
- `void Backward()` — backpropagate gradients via topological sort + chain rule
- `void ZeroGrad()` — zero all gradients
- `double[] CloneData()` — clone for checkpointing
- `void LoadData(double[] source)` — load from checkpoint
- `static Tensor Zeros(int rows, int cols)` — zero-filled tensor
- `static Tensor Randn(int rows, int cols, double std, Random rng)` — Gaussian random init
- `static Tensor FromData(double[] data, int rows, int cols)` — from existing data

### `Ops` (static)
Tensor operations with backward pass closures. Every gradient flows through these.
- `Tensor MatMul(Tensor a, Tensor b)` — matrix multiply with gradient
- `Tensor Linear(Tensor input, Tensor weight)` — linear transform (= MatMul)
- `Tensor Add(Tensor a, Tensor b)` — element-wise add
- `Tensor AddBias(Tensor input, Tensor bias)` — add bias vector
- `Tensor ReLU(Tensor x)` — ReLU activation
- `Tensor RMSNorm(Tensor x)` — RMS normalization
- `Tensor Softmax(Tensor logits)` — softmax activation
- `Tensor CrossEntropy(Tensor probs, int target)` — cross-entropy loss for classification
- `Tensor MSELoss(Tensor pred, double[] target)` — mean squared error loss
- `Tensor EmbeddingLookup(Tensor embedTable, int tokenId)` — embedding lookup with gradient
- `Tensor Scale(Tensor x, double scalar)` — scalar multiplication
- `Tensor Concat(Tensor a, Tensor b)` — concatenate tensors
- `Tensor Slice(Tensor x, int start, int length)` — slice columns
- `Tensor Tanh(Tensor x)` — tanh activation
- `Tensor Sigmoid(Tensor x)` — sigmoid activation
- `Tensor Sum(Tensor x)` — sum to scalar

### `SoulModelConfig` (static)
Hyperparameters for the soul's neural network.
- **Network**: `NEmbedding=32`, `NHead=4`, `HeadDim=8`, `NLayer=2`, `MLPHidden=128`, `BlockSize=128`
- **Vocabulary**: `VocabSize=100`, `PAD=0`, `BOS=1`, `EOS=2`, `SEP=3`, `STATE=4`, `FirstCharToken=5`
- **State encoding**: `StateDim=30` — 30-dimensional soul + body + seed state vector
- **Output heads**: `NumIntents=11`, `NumRelationOutputs=6`, `NumMemoryOutputs=3`
- **Training**: `InitStd=0.08`, `DefaultLR=0.005`, `Beta1=0.9`, `Beta2=0.99`, `AdamEps=1e-8`, `DialogueLR=0.008`, `RelationLR=0.003`, `MaxGradNorm=1.0`
- **Consolidation**: `ConsolidationSteps=50`, `ReplayFraction=0.3`
- `string[] IntentTypes` — intent type names array
- `int IntentToIndex(string intent)` — intent name to index
- `string IndexToIntent(int index)` — index to intent name

### `SoulTokenizer`
Character-level tokenizer. Maps ASCII 32-126 to token IDs 5-99.
- `int[] Encode(string text)` — string to token IDs
- `string Decode(int[] tokens)` — token IDs to string
- `char? DecodeToken(int token)` — single token to char (null for special tokens)
- `int[] PrepareDialogueSequence(string context, string response, int maxLen = -1)` — `[BOS, STATE, ctx..., SEP, resp..., EOS]`
- `int[] PrepareInferencePrefix(string context, int maxLen = -1)` — `[BOS, STATE, ctx..., SEP]`

### `SoulNetwork`
The soul's neural network — a small transformer with multiple output heads (~36K params).
- **Embedding parameters**: `Tensor TokenEmbed` (VocabSize×NEmbedding), `Tensor PosEmbed` (BlockSize×NEmbedding), `Tensor StateProject` (StateDim×NEmbedding)
- **Per-layer parameters** (×NLayer): `Tensor[] AttnWQ, AttnWK, AttnWV, AttnWO` (NEmbedding×NEmbedding), `Tensor[] MlpW1` (MLPHidden×NEmbedding), `Tensor[] MlpW2` (NEmbedding×MLPHidden)
- **Output heads**: `Tensor DialogueHead` (VocabSize×NEmbedding), `Tensor BodyHead` (NumIntents×NEmbedding), `Tensor RelationHead` (NumRelationOutputs×NEmbedding), `Tensor MemoryHead` (NumMemoryOutputs×NEmbedding)
- `List<Tensor> Parameters()` — flat list of all learnable parameters
- `int NumParameters()` — total parameter count (~36K)
- `void ZeroGrad()` — zero all parameter gradients
- `void ResetCache()` — reset KV cache before new generation
- `Tensor ForwardToken(int tokenId, int posId, double[]? stateVec = null, bool useCache = true)` — forward one token, returns hidden state (1×NEmbedding)
- `Tensor GetDialogueLogits(Tensor hidden)` — next-token logits from hidden state
- `Tensor GetBodyIntentLogits(Tensor hidden)` — body intent logits
- `Tensor GetRelationDeltas(Tensor hidden)` — relationship deltas (tanh-bounded)
- `Tensor GetMemoryDecisions(Tensor hidden)` — memory decisions (sigmoid-bounded)
- `SoulForwardResult ForwardSequence(int[] tokens, double[] stateVec)` — full forward for training
- `Dictionary<string, double[]> SaveCheckpoint()` — save all parameter data
- `void LoadCheckpoint(Dictionary<string, double[]> checkpoint)` — load from checkpoint

### `SoulForwardResult`
Result of a forward pass through the full sequence.
- `List<Tensor> Hiddens` — hidden state at each position
- `int[] Tokens` — the input tokens

### `SoulDialogue`
Dialogue generation through the soul's neural network. The same model that moves the body also speaks.
- Constructor: `SoulDialogue(SoulNetwork model, SoulTokenizer tokenizer, Random? rng = null)`
- `double Temperature` — generation temperature (default 0.7)
- `int MaxReplyLength` — max chars per reply (default 80)
- `string GenerateReply(string userInput, double[] soulStateVec)` — autoregressive character-level generation
- `string? GenerateExpression(string context, double[] soulStateVec)` — short expression (1-3 words, temperature 0.5, max 20 chars)
- `Tensor ComputeDialogueLoss(SoulForwardResult forward)` — cross-entropy loss after SEP position
- `static double[] BuildStateVector(SoulState soul, SoulSeed seed, PetState body)` — build 30-dim state vector from live state
- `static double[] BuildStateVectorFromEpisode(SoulEpisode ep, SoulSeed seed)` — build state vector from episode snapshot

---

## WindowsPet.Renderer

#### `SpriteFrame`
- `int Width, Height`
- `Color?[,] Pixels` — null = transparent

#### `AnimationSequence`
- `AnimationState State`
- `List<SpriteFrame> Frames`
- `double FrameDuration` — seconds per frame
- `bool Loop`

#### `PixelCatSprites` (static)
- `Dictionary<AnimationState, AnimationSequence> CreateAllAnimations()` — programmatic 24x24 pixel cat art for all 14 states

#### `PixelNestSprites` (static)
- `SpriteFrame CreateNestFrame()` — programmatic 32x20 pixel nest/basket art

#### `AnimationController`
- `AnimationState CurrentState`
- `void SetAnimation(AnimationState state)` — switch animation
- `SpriteFrame GetCurrentFrame()` — current frame
- `void Update(double deltaSeconds)` — advance playback
- `SpriteFrame? GetCurrentFrameFlipped(FacingDirection facing)` — horizontal flip

#### `PetRenderer`
- `PetRenderer(double scale = 2.0)`
- `WriteableBitmap RenderFrame(SpriteFrame frame, FacingDirection facing, double scale)` — render to bitmap

---

## WindowsPet.Infrastructure

#### `IPersistenceService`
- `string DataDirectory { get; }`
- `Task SaveStateAsync(PetState state)` / `Task<PetState?> LoadStateAsync()`
- `Task SaveDnaAsync(PetDNA dna)` / `Task<PetDNA?> LoadDnaAsync()`
- `Task SaveMemoriesAsync(List<MemoryItem> memories)` / `Task<List<MemoryItem>> LoadMemoriesAsync()`
- `Task SaveInventoryAsync(Inventory inventory)` / `Task<Inventory?> LoadInventoryAsync()`
- `Task SaveSettingsAsync(AppSettings settings)` / `Task<AppSettings> LoadSettingsAsync()`
- `Task SaveLlmSettingsAsync(LlmSettings settings)` / `Task<LlmSettings> LoadLlmSettingsAsync()`
- `Task SaveSoulSeedAsync(SoulSeed seed)` / `Task<SoulSeed?> LoadSoulSeedAsync()`
- `Task SaveSoulStateAsync(SoulState state)` / `Task<SoulState?> LoadSoulStateAsync()`
- `Task SaveSoulMemoriesAsync(List<SoulMemoryEntry> memories)` / `Task<List<SoulMemoryEntry>> LoadSoulMemoriesAsync()`
- `Task SaveSoulEpisodesAsync(List<SoulEpisode> episodes)` / `Task<List<SoulEpisode>> LoadSoulEpisodesAsync()`
- `Task AppendSoulEpisodeAsync(SoulEpisode episode)` — append single episode to JSONL file
- `Task SaveApiKeyAsync(string key)` / `Task<string?> LoadApiKeyAsync()`
- `Task SaveModelCheckpointAsync(Dictionary<string, double[]> checkpoint)` / `Task<Dictionary<string, double[]>?> LoadModelCheckpointAsync()` — neural model weights
- `Task SaveKnowledgeAsync(List<KnowledgeEntry> knowledge)` / `Task<List<KnowledgeEntry>> LoadKnowledgeAsync()` — taught knowledge entries

#### `JsonPersistenceService : IPersistenceService`
JSON file implementation. Data directory: `%LOCALAPPDATA%/WindowsPet/`

| File | Content |
|------|---------|
| pet-state.json | Runtime body state |
| pet-dna.json | Fixed personality traits |
| memories.json | Body-level memories |
| memos.json | User notes in nest |
| settings.json | App configuration |
| soul-seed.json | Immutable initial temperament |
| soul-state.json | Learned soul state + training metadata |
| soul-memories.json | Rich soul memories with salience |
| soul-episodes.jsonl | Training episodes (JSONL, max 1000) |
| soul-model.json | Neural model checkpoint (~36K params) |
| soul-knowledge.json | Taught knowledge entries |
| llm-settings.json | LLM provider settings |
| api-key.dat | LLM API key (obfuscated) |

---

## WindowsPet.Llm

#### `ILlmProvider`
- `string ProviderName { get; }`
- `Task<LlmModulation> GetModulationAsync(PetState state, PetDNA dna, List<MemoryItem> recentMemories, CancellationToken ct)` — get modulation
- `Task<bool> TestConnectionAsync(CancellationToken ct)` — verify connectivity

#### `NoOpProvider : ILlmProvider`
Returns `LlmModulation.NoOp()`. Always "connected".

#### `DeepSeekProvider : ILlmProvider`
OpenAI-compatible HTTP provider.
- Constructor: `DeepSeekProvider(LlmSettings settings)`
- Endpoint: `{BaseUrl}/v1/chat/completions`
- Uses Bearer token auth
- System prompt instructs structured JSON output
- Parses response into LlmModulation
- Falls back to NoOp on parse failure

#### `LlmService`
Polling manager.
- `ILlmProvider Provider { get; set; }`
- `event Action<LlmModulation>? ModulationReceived`
- `event Action<string>? Error`
- `void Start(PetState stateRef, PetDNA dna, List<MemoryItem> memories)` — begin polling
- `void Stop()` — stop polling
- `static ILlmProvider CreateProvider(LlmSettings settings)` — factory method

---

## WindowsPet.App

#### `App.xaml.cs`
Startup: loads state → creates engine → creates SoulNetwork → loads checkpoint → creates SoulTokenizer → attaches model to soul → creates windows → starts engine. Auto-saves every 30s including model checkpoint and knowledge.

#### `PetWindow`
Transparent borderless topmost window. Shows sprite + speech bubble + inline dialogue input. Click to talk, right-click menu with teaching, drag to move.

#### `TeachDialog`
WPF dialog for teaching Q&A pairs. Fields: Question, Answer, StyleHint.

#### `TeachReplyDialog`
WPF dialog for correcting replies. Shows: Question, CurrentReply (read-only). Fields: TargetReply, StyleHint.

#### `ControlWindow`
Debug window with 4 tabs: Status (drive bars, buttons), Memories (list), LLM Settings (provider config, test button), Settings (scale, toggles).
