# WindowsPet — Changelog

## v0.4.1 — UTF-8 Soul & Crash Hardening (2026-03-22)

### Breaking Changes
- **VocabSize**: 100 → 261 (256 byte values + 5 special tokens). Old checkpoints are automatically migrated on load.

### Changed

#### UTF-8 Byte-Level Tokenizer
- **SoulTokenizer** — Complete rewrite from ASCII character-level (printable 32-126) to UTF-8 byte-level tokenizer. Every byte 0x00-0xFF maps to token IDs 5-260. Chinese, emoji, and all Unicode text now tokenize correctly instead of being silently dropped.
- **SoulModelConfig** — VocabSize changed from 100 to 261. Added `OldVocabSize = 100` constant. `FirstCharToken` renamed to `FirstByteToken` (old name kept as `[Obsolete]` alias).
- **SoulDialogue** — MaxReplyLength increased from 80 to 120 tokens (multibyte characters need more tokens).

#### Checkpoint Migration
- **SoulNetwork.LoadCheckpoint()** — Detects old VocabSize=100 checkpoints and migrates tokenEmbed and dialogueHead tensors to the new VocabSize=261 layout. Old weights are preserved in their original positions; new byte slots start with random initialization.

#### Crash Hardening — Neural Model
- **Ops.Softmax()** — Clamped exp arguments to [-80, 0], guarded total against zero, per-element NaN check, handles all-negative-infinity maxVal.
- **Ops.CrossEntropy()** — Target index clamped to valid range, NaN/Inf guard on log.
- **Ops.EmbeddingLookup()** — Index clamped to valid range.
- **SoulNetwork.ForwardToken()** — Token and position IDs clamped to valid ranges.
- **SoulNetwork.ForwardSequence()** — Sequences truncated to BlockSize.

#### Crash Hardening — Training & Consolidation
- **SoulTrainer.TrainNeural()** — Wrapped in try/catch, NaN/Inf loss check before updating stats, diagnostic logging of token counts and loss per step.
- **SoulTrainer.AdamStep()** — Adam buffer size mismatch auto-recovery (re-creates buffers after vocab change), per-gradient NaN/Inf skip, per-update NaN/Inf guard.
- **SoulTrainer.ClipGradients()** — NaN/Inf gradients zeroed with diagnostic logging.
- **SoulConsolidation.ConsolidateStep()** — Full try/catch returning -1 on failure.
- **SoulConsolidation training methods** — Null-safe strings, token length checks, empty hiddens check, NaN guard on returned loss.

#### Crash Hardening — Soul Core & Engine
- **SoulCore.TeachKnowledge()** — Empty input validation, try/catch, diagnostic logging.
- **SoulCore.TeachReplyCorrection()** — Empty target validation, try/catch.
- **SoulCore.ApproveReply()** — try/catch.
- **SoulCore.ImportKnowledge()** — Per-entry try/catch, empty content check.
- **LifeEngine.SendDialogue()** — try/catch returning "miu...?" on failure.
- **LifeEngine.Teach() / TeachReply()** — try/catch, null-safe string handling.
- **SoulDialogue.BuildStateVector()** / **BuildStateVectorFromEpisode()** — All values clamped to [0,1], NaN sweep at end.
- **SoulDialogue.GenerateReply()** — Full try/catch, NaN check on logits mid-generation, skip special tokens in output.
- **SoulDialogue.ComputeDialogueLoss()** — Full try/catch, null/empty forward result checks, target vocab range validation.

#### Crash Hardening — Persistence & UX
- **App.xaml.cs** — Soul data files loaded with `SafeLoadAsync()` (per-file recovery: corrupted file logs error, returns default, does not crash app). Checkpoint load wrapped in try/catch (re-creates model from scratch on failure). Individual try/catch for checkpoint and knowledge saves.
- **JsonPersistenceService** — Atomic save via write-to-temp-then-rename. Corrupted JSON files are backed up with `.corrupt-{timestamp}` suffix before returning default. All logging changed from `Console.WriteLine` to `Debug.WriteLine`.
- **PetWindow** — Dialogue input, Teach, TeachReply, and ApproveReply all wrapped in try/catch. Teaching failures show user-facing MessageBox instead of crashing. Dialogue failures show "miu...?" speech bubble.

---

## v0.4.0 — Local Digital Soul (2026-03-22)

### Philosophy Change

This is not "a cat with AI features." This is **a local digital soul that currently inhabits a cat body.** The soul contains a real trainable neural network. The user raising the creature IS the training process.

### Added

#### Soul Neural Network (Pure C#, No Dependencies)
- **Tensor** — Autograd tensor with computation graph and chain rule backward pass (inspired by micrograd)
- **Ops** — 16 differentiable tensor operations: MatMul, Linear, Add, ReLU, RMSNorm, Softmax, CrossEntropy, MSELoss, EmbeddingLookup, Scale, Concat, Slice, Tanh, Sigmoid, Sum, AddBias
- **SoulModelConfig** — Hyperparameters: NEmbedding=32, NHead=4, NLayer=2, BlockSize=128, VocabSize=100 (later expanded to 261 in v0.4.1), StateDim=30, ~36K total parameters
- **SoulNetwork** — Full transformer with token/position embeddings, state projection, multi-head self-attention, MLP blocks, residual connections, KV cache for autoregressive generation
- **Four output heads** sharing the same backbone:
  - **DialogueHead** — next-token prediction (character-level text generation)
  - **BodyHead** — body intent classification (11 intent types)
  - **RelationHead** — relationship delta prediction (tanh-bounded)
  - **MemoryHead** — memory decisions: should remember, salience, valence (sigmoid-bounded)
- **SoulTokenizer** — Character-level tokenizer mapping ASCII 32-126 to tokens 5-99, with special tokens PAD/BOS/EOS/SEP/STATE
- **SoulDialogue** — Autoregressive dialogue generation with temperature-controlled sampling, expression generation, dialogue loss computation, state vector building (30-dim encoding of soul + body + seed)

#### Real Gradient-Based Training
- Forward pass through transformer → multi-head loss → backward pass via automatic differentiation → gradient clipping → Adam optimizer
- Every user interaction triggers immediate micro-training (both rule-based and neural)
- Teaching corrections get 3x dialogue weight, user approvals get 1.5x
- Learning rate decay over training steps (min 10% of initial)
- Blended decision-making: rule-based primary during warmup (first 20 steps), then neural model blended in

#### Dialogue System
- Click cat → inline TextBox input appears near body
- Type message → soul generates reply through neural model (character by character)
- Reply appears as speech bubble near the cat (duration scaled by text length)
- Soul's emotional state shapes the response through the 30-dim state vector
- Fallback to rule-based expressions if model not warmed up

#### Teaching System
- Right-click → Teach submenu:
  - **Teach knowledge** — provide question + answer pairs (TeachDialog)
  - **Teach this reply** — correct a previous reply with target (TeachReplyDialog)
  - **Good reply!** — approve and reinforce the last reply
  - **Import .txt knowledge** — load text files parsed into Q&A training data
- **KnowledgeEntry** model — question, answer, styleHint, source, trainCount, topic
- Knowledge entries become training data during both immediate training and sleep consolidation

#### Sleep / Dream / Consolidation
- **SoulConsolidation** — sleep is part of the learning architecture, not just animation
- Incremental consolidation: one training step every 2 seconds during sleep
- Episode replay: important episodes selected by |valence| + recency + hasText
- Knowledge integration: taught Q&A entries trained during sleep (30% of steps)
- Memory consolidation: unreinforced memories decay, reinforced memories strengthen, faded memories removed
- Relationship tendency drift: aggregate experience shifts willingness, approach, follow preferences
- After sleep: creature wakes up slightly changed — different dialogue, shifted preferences

#### New UI Components
- **Speech bubble** — Border with TextBlock near cat body for dialogue replies
- **Inline dialogue input** — TextBox near cat for typing messages
- **TeachDialog** — WPF dialog for teaching Q&A pairs
- **TeachReplyDialog** — WPF dialog for correcting replies

#### New Persistence
- **soul-model.json** — Neural model checkpoint (~36K parameters, <300KB)
- **soul-knowledge.json** — Taught knowledge entries

### Changed
- **SoulCore**: Major rewrite integrating neural model. Added AttachModel(), GenerateDialogueReply(), TeachKnowledge(), TeachReplyCorrection(), ApproveReply(), ImportKnowledge(), RunConsolidation(), RunConsolidationStep(). Neural model memory head influences memory salience. Blended rule + neural intent generation.
- **SoulTrainer**: Rewritten for both rule-based AND neural gradient training. Added TrainNeural() with multi-head loss, AdamStep() with Adam optimizer, gradient clipping. Preserved all original rule-based training.
- **SoulState**: Added AdamStep, ConsolidationCount, LastConsolidatedAt, TotalModelTrainSteps, AverageTrainLoss, UseNeuralModel fields
- **SoulEpisode**: Added DialogueReply, TargetReply, UserApproved, StyleHint, IntendedBodyIntent, IntentIntensity, ShouldRemember, PredictedSalience, ModelTrained fields
- **ILifeEngine**: Added DialogueReply event, SendDialogue(), Teach(), TeachReply(), ApproveLastReply(), ImportKnowledge()
- **LifeEngine**: Added dialogue handling, teaching delegation, sleep consolidation in tick loop (one step every 2s during sleep), updated batch training to pass neural model components
- **PetWindow**: Added speech bubble, inline dialogue input, Teach submenu (4 items). Click opens dialogue input.
- **IPersistenceService**: Added SaveModelCheckpointAsync/LoadModelCheckpointAsync, SaveKnowledgeAsync/LoadKnowledgeAsync
- **JsonPersistenceService**: Added soul-model.json and soul-knowledge.json persistence
- **App.xaml.cs**: Creates SoulNetwork, loads checkpoint, creates SoulTokenizer, attaches model to SoulCore. SaveAllStateAsync now includes model checkpoint and knowledge.
- All 4 docs updated for v0.4.0

---

## v0.3.0 — Soul Core (2026-03-22)

### Added

#### Soul Architecture — The Core Product
The body is now just a host. The Soul is the real creature.

- **SoulSeed** — Initial temperament prior (not fixed destiny). Each soul starts slightly different with randomized approachTendency, nervousness, curiosity, bondingSpeed, expressiveness, resilience, nestAffinity.
- **SoulState** — Learned state that evolves through interaction. Includes relationship (trust, attachment, comfort, tension, willingness, repairability), body-usage preferences, learned expressions, and model weights.
- **SoulMemoryEntry** — Rich memories with emotional salience, reinforcement counting, and relationship snapshots. Memories decay in salience over time unless reinforced.
- **SoulEpisode** — Complete interaction episodes capturing full context: state before, user action, context, soul reaction, outcome deltas. Stored in JSONL format for training.
- **SoulIntent** — Abstract intent output from soul to body. Types: approach, retreat, stay, seekComfort, observe, express, followBriefly, remainDistant, guardNote, respondSoftly, idle.

#### Soul Core Engine
- **SoulCore** — Main soul engine. Interprets interactions, forms memories, updates relationship state, produces abstract intents. Runs passive tick for tension decay, valence drift, and intent re-evaluation.
- **SoulTrainer** — Local incremental training module (micrograd spirit). Updates action weights, response weights, and body-usage preferences from interaction episodes. Batch training every 5 minutes for aggregate tendency adjustment.

#### Local Training System
- Every user interaction becomes training data (feed, pet, play, scare, call, talk, return, memo, drag)
- Action weights: learned (action, context) → valence associations
- Response weights: learned (action, response) → preference strengths
- Body-usage preferences drift based on positive/negative outcome patterns
- Aggregate tendency adjustment from recent episode history

#### Relationship Learning
- Trust, attachment, comfort, tension updated by soul interpretation of each interaction
- Willingness derived from overall relationship health
- Repairability degrades with repeated negative events (can partially recover)
- Soul determines if petting is accepted (replaces simple trust threshold)
- Soul determines if cat retreats after scare (replaces simple trust < 0.4 check)

#### Body-Usage Learning
- DirectApproach: approach directly vs hesitate (learned from approach outcomes)
- RoamPreference: roam widely vs stay near nest (learned from exploration outcomes)
- FollowPreference: follow user briefly vs stay independent
- MotionPreference: use movement vs use sound/expression
- NestReturnSpeed: return to nest quickly vs stay exposed (learned from scare events)
- Call speed modulated by soul's directApproach preference
- ReturnToNest speed modulated by soul's nestReturnSpeed preference

#### Expression Learning
- User phrases tracked in UserPhraseHistory
- After 3 repetitions: learned as context-specific expression (Talk)
- After 5 repetitions: also learned as general expression
- Soul-learned expressions used 20% of the time during utterance generation
- Max 20 per context, 15 general

#### Soul Persistence
- soul-seed.json — Immutable initial prior (created once)
- soul-state.json — Current learned state (auto-saved)
- soul-memories.json — Rich memories with salience
- soul-episodes.jsonl — Training episodes (one JSON per line, max 1000)

### Changed
- ILifeEngine: added SoulIntentChanged event, Soul property, Talk now accepts optional userText
- LifeEngine: added AttachSoul() method, soul tick in main loop, batch training timer
- GoalSelector.SelectGoal: added optional SoulIntent parameter for intent-based goal biasing
- UtteranceGenerator.TryGenerateUtterance: added optional SoulState parameter, uses learned expressions
- All interactions (Feed, Pet, Play, Call, Talk, Scare, ReturnToNest) now process through SoulCore
- Soul is authoritative for trust/attachment/comfort (synced to body state after each interaction)
- IPersistenceService: added soul save/load methods
- JsonPersistenceService: added soul persistence with JSONL episode storage
- App.xaml.cs: loads/saves soul data, creates SoulCore, attaches to engine

---

## v0.2.1 — Behavior Polish (2026-03-22)

### Fixed
- **Call Home bug**: Nest "Call Home" now correctly sends cat to nest (was sending to screen center)
- **Mood numeric value**: Mood now updates continuously for all mood types, not just Content
- **Sleep/Rest at nest**: Cat walks to nest before sleeping or resting, instead of sleeping wherever it is
- **Scare increases arousal**: Scare now properly increases arousal (+0.2) and triggers nest retreat when trust < 0.4

### Added
- **UserMode goal biases**: Quiet mode strongly biases toward Idle/Rest/Sleep/ReturnToNest; Affectionate mode boosts social and active goals
- **Double-click nest**: Double-clicking the nest calls the cat home (in-world interaction, no menu needed)
- **Two-phase Sleep/Rest**: Cat walks home first, then begins sleeping/resting once it arrives at the nest

---

## v0.2.0 — Nest, Big Cat & Living World (2026-03-22)

### Added

#### Bigger Cat
- Upgraded sprites from 16x16 to 24x24 pixel art with more detail
- Default render scale increased from 2x to 4x (96x96 pixels on screen)
- Added new palette colors: Dark (outline), Paw (paw pads)

#### New Animation States (14 total, +4 new)
- **Lick** — cat licking its paw, used by Groom goal
- **Pounce** — cat crouching and leaping, used by Play goal
- **Roll** — cat rolling on its back, used by Play goal
- **Hiss** — cat arching back with mouth open, used by Scare interaction

#### Nest/Home System
- NestWindow — visible cozy basket sprite on the desktop (32x20 pixel art, scale 4)
- Nest is the cat's home base, rest/sleep anchor, and interaction point
- Cat knows nest position (DNA.FavoriteNestX/Y)
- Nest is draggable — moving it updates the cat's home coordinates
- Nest right-click menu: Call Home, Leave Food, Leave Note, View Notes, Quiet/Affectionate Mode, Return to Nest
- IsInNest state tracked (distance < 60px from nest center)
- Comfort slowly increases while in nest

#### New Internal States
- **Comfort** (0.0-1.0) — safety/coziness, increases in nest, from petting
- **Arousal** (0.0-1.0) — stimulation level, increases from play/scare, decays naturally
- **IsInNest** — whether the cat is near its home
- **UserMode** — Normal, Quiet, or Affectionate

#### New Interactions
- **Play** (right-click) — reduces boredom, triggers Pounce/Run/Roll animations
- **Talk** (right-click) — cat speaks mood-appropriate line, always responds
- **Scare** (right-click) — triggers Hiss, reduces trust/mood
- **Return to Nest** (right-click cat or nest) — cat walks home
- **Go Home** — available on both cat and nest right-click menus
- **Status** (right-click) — shows all drives, mood, nest status, mode, days alive

#### Trust-Dependent Petting
- If trust < 0.15 or (arousal > 0.8 and mood < 0.3), petting FAILS
- Cat flinches (Hiss animation), arousal increases
- Otherwise, effectiveness scales with trust (0.5-1.0 multiplier)

#### Mouse Attention System
- Cat notices cursor position (tracked every 200ms via Win32 GetCursorPos)
- Layered attention: occasionally looks toward cursor if close (< 300px)
- In Affectionate mode: more responsive, may briefly follow cursor (max 4s)
- In Quiet mode: no mouse following at all
- Never constant — depends on attachment, mood, and random chance

#### User Modes
- **Normal** — default behavior
- **Quiet** — cat stays calm, no mouse following
- **Affectionate** — cat more responsive to cursor, may follow briefly
- Toggled via NestWindow context menu

#### Memo/Note Support
- Leave notes in the nest (max 140 chars)
- View notes with timestamps
- Notes persisted in memos.json
- NoteDialog — simple input window
- Memo indicator on nest shows unread count

#### Feed Improvements
- Feed now also increases comfort (+0.1) and attachment (+0.05)

#### Play Goal Animation Variety
- Play goal now alternates between Pounce (40%), Run (30%), and Roll (30%)
- Groom goal now uses Lick animation instead of Sit

#### Control Window Updates
- Added Comfort and Arousal progress bars

### Changed
- PetState: added Comfort, Arousal, IsInNest, UserMode fields
- AppSettings: added NestPositionX, NestPositionY, NestScale, default PetScale 4.0
- DriveSystem.UpdateMood: now takes deltaSeconds parameter
- DriveSystem: added UpdateComfortArousal method
- Mood target now includes Comfort and Trust factors
- App.xaml.cs: creates NestWindow, loads/saves memos

### Fixed
- Updated all tests for UpdateMood signature change

---

## v0.1.0 — Initial Prototype (2026-03-21)

### Added

#### Solution Structure
- Created Visual Studio solution with 6 projects + 1 test project
- WindowsPet.Domain (net8.0) — pure models
- WindowsPet.Engine (net8.0) — life simulation
- WindowsPet.Renderer (net8.0-windows) — WPF sprite rendering
- WindowsPet.Infrastructure (net8.0) — JSON persistence
- WindowsPet.Llm (net8.0) — optional LLM integration
- WindowsPet.App (net8.0-windows) — WPF application
- WindowsPet.Engine.Tests (net8.0) — xUnit tests

#### Domain Models
- PetDNA — fixed personality traits
- PetState — mutable runtime state with 6 drives
- PetGoal — goal with duration and priority
- PetBehavior — frame-by-frame execution plan
- MemoryItem — timestamped interaction memory
- Inventory — item collection
- AppSettings — application configuration
- LlmSettings — LLM provider configuration
- LlmModulation — structured LLM output

#### Life Engine
- 10 tick/second life loop
- Drive system: hunger, energy, mood, boredom, attachment, trust
- Utility-based goal selection with random jitter
- Behavior executor with screen boundary enforcement
- Weak-language utterance generator
- Memory system (FIFO 100 items)
- Feed, Pet, Call interactions

#### Renderer
- 16x16 programmatic pixel cat sprites
- 10 animation states: idle, walk, sit, sleep, eat, look, run, stretch, yawn, purr
- Animation controller with frame advancement
- WriteableBitmap renderer with configurable scale
- Horizontal flip for facing direction

#### Persistence
- JSON file persistence in %LOCALAPPDATA%/WindowsPet/
- Auto-save every 30 seconds
- Save on exit
- State continuity across restarts
- Separate API key storage with obfuscation

#### LLM Integration
- ILlmProvider abstraction
- NoOpProvider (default, no API needed)
- DeepSeekProvider (OpenAI-compatible)
- LlmService polling manager
- LLM modulation: goalBias, moodShift, curiosityBias, socialBias, initiativeBias, speechIntent, durationSec
- UI for LLM settings with Test Connection button
- API key stored separately from settings
- App works fully without LLM

#### UI
- Transparent borderless pet window
- Right-click context menu (Feed, Pet, Call, Settings, Exit)
- Double-click to pet
- Drag to reposition
- Control/debug window with 4 tabs
- Drive status bars
- Memory viewer
- LLM settings panel
- App settings panel

#### Documentation
- docs/project-architecture.md
- docs/function-reference.md
- docs/state-machine.md
- docs/changelog.md

#### Tests
- DriveSystem tests (decay, clamping, urgency)
- GoalSelector tests (drive-to-goal mapping, LLM modulation)
- BehaviorExecutor tests (animation mapping, boundary enforcement)
- MemorySystem tests (recording, capacity, sentiment)
- LifeEngine integration tests (tick, interactions, events)
