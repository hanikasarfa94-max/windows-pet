# WindowsPet — State Machine & Drive System

## Drive System

The pet has eight internal drives, each a double value from 0.0 to 1.0:

| Drive | 0.0 Means | 1.0 Means | Growth Rate | Satisfied By |
|-------|-----------|-----------|-------------|-------------|
| Hunger | Full | Starving | DNA.HungerRate/tick | Feeding |
| Energy | Exhausted | Fully rested | -DNA.EnergyDecayRate/tick (or +rate when sleeping) | Sleeping |
| Mood | Sad | Happy | Derived from other drives | Petting, positive interactions |
| Boredom | Entertained | Bored out of mind | DNA.BoredomRate/tick | Exploring, playing |
| Attachment | Stranger | Bonded | Grows with interaction, decays slowly | Any interaction |
| Trust | Wary | Trusting | Grows very slowly with positive interactions | Consistent gentle interaction |
| Comfort | Unsafe | Safe & cozy | Drifts toward safety baseline | Being in nest, being petted |
| Arousal | Calm | Overstimulated | Drifts toward baseline | Decays naturally, reduced by petting |

### Drive Decay Rules

```
Each tick (0.1 seconds):
  hunger += dna.HungerRate * deltaSeconds

  if sleeping:
    energy += dna.EnergyDecayRate * 2 * deltaSeconds  (recovery)
  else:
    energy -= dna.EnergyDecayRate * deltaSeconds

  boredom += dna.BoredomRate * deltaSeconds
  (reduced if currently exploring or playing)

  if time_since_last_interaction > 30 seconds:
    attachment -= 0.001 * deltaSeconds

  comfort drifts toward: 0.8 (in nest), 0.4 (outside) + trust bonus
  arousal drifts toward: 0.1 + boredom * 0.2 (or 0.6 during play)

  All values clamped to [0.0, 1.0]
```

## Goal State Machine

### Goal Types

```
┌─────────┐     ┌─────────┐     ┌─────────┐
│  Idle   │────▶│ Wander  │────▶│ Explore │
└─────────┘     └─────────┘     └─────────┘
     │               │               │
     ▼               ▼               ▼
┌─────────┐     ┌─────────┐     ┌─────────┐
│   Eat   │     │  Rest   │     │  Play   │
└─────────┘     └─────────┘     └─────────┘
     │               │               │
     ▼               ▼               ▼
┌─────────┐     ┌─────────┐     ┌─────────┐
│  Sleep  │     │  Groom  │     │ SeekAtt │
└─────────┘     └─────────┘     └─────────┘
                                     │
                                     ▼
                              ┌──────────────┐
                              │ ReturnToNest │
                              └──────────────┘
```

### Goal Selection

Goals are NOT a strict state machine. Any goal can follow any other based on urgency scoring:

```
1. Calculate urgency for each DriveType
2. Map DriveType to candidate GoalTypes:
   - Hunger → Eat
   - Sleep  → Sleep (if energy critical), Rest (if moderate)
   - Curiosity → Explore, Wander
   - Attachment → SeekAttention
   - Comfort → ReturnToNest
   - Boredom → Play, Groom
3. Apply UserMode biases (Quiet/Affectionate)
4. Apply LLM modulation biases (if active)
5. Apply Soul Intent biases (if soul is attached)
   - Soul intent maps to goal preferences:
     approach → SeekAttention, retreat → ReturnToNest,
     seekComfort → ReturnToNest/Rest/Sleep, observe → Idle,
     followBriefly → SeekAttention, remainDistant → Explore/Wander
   - Bias strength = intent.intensity * 0.4
6. Add random jitter (±0.075) for organic feel
7. Select highest-scoring goal
8. Assign duration based on goal type
```

### Goal → Behavior → Animation Mapping

| Goal | Animation | Movement | Duration |
|------|-----------|----------|----------|
| Idle | Idle or Sit (random) | None | 3-8s |
| Wander | Walk | Slow random direction | 5-15s |
| Eat | Eat | None (stays in place) | 3-5s |
| Rest | Walk→Sit | Walk to nest first if away, then sit | 5-10s |
| Sleep | Walk→Sleep | Walk to nest first, then sleep | 10-30s |
| Explore | Walk | Faster random, changes direction | 8-20s |
| SeekAttention | Look | Slowly toward nest/center | 5-10s |
| ReturnToNest | Walk | Toward nest position | Until arrived |
| Play | Pounce/Run/Roll (random) | Fast random bursts | 5-12s |
| Groom | Lick | None | 3-6s |

## Animation States (14)

| State | Frames | Duration/frame | Loop | Used By |
|-------|--------|----------------|------|---------|
| Idle | 2 | 0.5s | Yes | Idle goal, play pause |
| Walk | 4 | 0.15s | Yes | Wander, Explore, ReturnToNest, Call |
| Sit | 1 | 1.0s | No | Rest, Idle fallback |
| Sleep | 2 | 0.8s | Yes | Sleep goal |
| Eat | 2 | 0.35s | Yes | Eat goal, Feed interaction |
| Look | 2 | 0.6s | Yes | SeekAttention goal |
| Run | 4 | 0.1s | Yes | Play goal |
| Stretch | 2 | 0.5s | Yes | After sleep transition |
| Yawn | 2 | 0.6s | Yes | Sleepy mood |
| Purr | 2 | 0.45s | Yes | Pet interaction |
| Lick | 2 | 0.5s | Yes | Groom goal |
| Pounce | 2 | 0.35s | Yes | Play goal |
| Roll | 2 | 0.4s | Yes | Play goal |
| Hiss | 2 | 0.4s | Yes | Scare interaction |

## Interaction Effects

### Feed
```
hunger -= 0.4, mood += 0.1, comfort += 0.1, attachment += 0.05
Memory: "fed" valence +0.6
40% chance of utterance
```

### Pet (trust-dependent)
```
if trust < 0.15 or (arousal > 0.8 and mood < 0.3):
  FLINCH — arousal += 0.1, shows Hiss animation
  Memory: "flinched from pet" valence -0.1
else:
  trustFactor = 0.5 + trust * 0.5
  mood += 0.2 * trustFactor
  attachment += 0.1, trust += 0.05, comfort += 0.15, arousal -= 0.1
  Memory: "petted" valence +0.8
  50% chance of utterance
```

### Play
```
boredom -= 0.3, mood += 0.15, energy -= 0.1
Sets Play goal with Pounce animation
Memory: "played together" valence +0.7
50% chance of utterance
```

### Call
```
attachment += 0.05
Cat walks toward screen center
Memory: "called" valence +0.4
30% chance of utterance
```

### Talk
```
attachment += 0.05
Always generates mood-appropriate utterance
Memory: "talked to" valence +0.3
```

### Scare
```
mood -= 0.15, trust -= 0.05, arousal += 0.2
Triggers Hiss animation for 2-4 seconds
Memory: "scared" valence -0.3
Always generates utterance
If trust < 0.4: cat automatically retreats to nest
```

### Return to Nest
```
Cat walks home to nest position
Memory: "called home" valence +0.3
40% chance of utterance
```

## Mouse Attention System

The cat has layered attention to the cursor:

```
if UserMode != Quiet:
  if mouse distance < 300px and > 30px and not sleeping:
    attention timer increases

    after 3s (or 1s in Affectionate mode):
      2% chance per tick to look toward cursor

    in Affectionate mode with high attachment:
      15% chance to briefly follow cursor (max 4s)
      follow speed: 15 px/s (gentle drift, not chase)
```

## User Modes

| Mode | Mouse Following | Goal Bias | Set Via |
|------|:---:|:---:|:---:|
| Normal | Occasional glance | Normal | Default |
| Quiet | None | Strong bias: Idle, Rest, Sleep, ReturnToNest, Groom. Suppresses: Play, Explore, Wander | Nest right-click |
| Affectionate | More responsive | Boost: SeekAttention, Play, Wander | Nest right-click |

## Nest Behavior

```
isInNest = distance(position, nestPosition) < 60px

While in nest:
  comfort += 0.002/s (slow comfort gain)

Cat returns to nest when:
  - comfort urgency is high (far from nest)
  - user clicks "Return to Nest" / "Call Home"
  - after being scared (if trust is low)
  - goal selector picks ReturnToNest
```

## Memo System

Lightweight notes stored in the nest:

```
MemoItem:
  id: string (8-char hex)
  text: string (max 140 chars)
  createdAt: DateTime
  reminded: bool

Stored in memos.json
Managed via NestWindow context menu
```

## Mood Derivation

```
if sleeping:                      → Sleepy
else if hunger > 0.75:            → Hungry
else if energy < 0.25:            → Sleepy
else if lonely (no interaction 120s + attachment > 0.3): → Lonely
else if boredom > 0.7 + energy > 0.5: → Playful
else if mood < 0.3:               → Sad
else if mood > 0.7 + boredom < 0.3: → Happy
else if boredom > 0.5:            → Anxious
else:                              → Content

Mood target = 0.5
  + (1 - hunger) * 0.15
  + energy * 0.12
  + (1 - boredom) * 0.12
  + attachment * 0.08
  + comfort * 0.1
  + trust * 0.08

mood smoothly approaches target: mood += (target - mood) * 0.05
```

## Soul System

### Soul Architecture

```
┌─────────────────────────────────────────────────────────────┐
│                     LOCAL DIGITAL SOUL                       │
│                                                             │
│  ┌──────────────────────────────────────────────────────┐   │
│  │              Soul Neural Network                      │   │
│  │         (Transformer, ~36K parameters)                │   │
│  │                                                       │   │
│  │  Token Embedding + Position Embedding + State Proj    │   │
│  │  → RMSNorm → [TransformerBlock × 2] → Output Heads   │   │
│  │                                                       │   │
│  │  ┌──────────┐ ┌──────────┐ ┌──────────┐ ┌────────┐  │   │
│  │  │ Dialogue │ │  Body    │ │ Relation │ │ Memory │  │   │
│  │  │  Head    │ │  Head    │ │  Head    │ │  Head  │  │   │
│  │  │(speaks)  │ │(intents) │ │(feelings)│ │(recall)│  │   │
│  │  └──────────┘ └──────────┘ └──────────┘ └────────┘  │   │
│  └──────────────────────────────────────────────────────┘   │
│                                                             │
│  ┌───────────┐  ┌────────────┐  ┌─────────────┐            │
│  │ SoulSeed  │  │ SoulState  │  │ SoulMemory  │            │
│  │ (initial  │  │ (learned   │  │ (rich       │            │
│  │  prior)   │  │  state)    │  │  memories)  │            │
│  └───────────┘  └────────────┘  └─────────────┘            │
│                                                             │
│  ┌────────────┐  ┌─────────────┐  ┌──────────────────┐     │
│  │ Knowledge  │  │  Episodes   │  │  Consolidation   │     │
│  │ (taught)   │  │ (training)  │  │  (sleep/dream)   │     │
│  └────────────┘  └─────────────┘  └──────────────────┘     │
│                                                             │
│  Output: SoulIntent (abstract desire) + Dialogue (speech)   │
└─────────────────────────────────────────────────────────────┘
         │                              │
         ▼                              ▼
┌─────────────────────┐    ┌──────────────────────┐
│   Body Host Layer   │    │   Speech Bubbles     │
│   (Pixel Cat Body)  │    │   (Inline Dialogue)  │
│   - GoalSelector    │    │   - Click to talk    │
│   - Behavior        │    │   - Teaching menu    │
│   - Animation       │    │   - Reply correction │
│   - Movement        │    │   - Knowledge import │
└─────────────────────┘    └──────────────────────┘
```

### Soul Interaction Flow

```
User Action (feed/pet/play/scare/...)
  │
  ▼
SoulCore.ProcessInteraction()
  │
  ├─ InterpretAction() — what does this mean? (uses learned action weights)
  ├─ ApplyRelationshipUpdate() — trust, attachment, comfort, tension, willingness
  ├─ FormMemory() — create rich memory with salience
  │   └─ Neural model MemoryHead influences salience (if warmed up)
  ├─ LearnPhrase() — if user text provided, track repetition
  ├─ GenerateIntent() — blended rule-based + neural (see below)
  ├─ RecordEpisode() — save episode for training
  └─ SoulTrainer.TrainOnEpisode() — immediate micro-training (rule + neural)
```

### Dialogue Flow

```
User clicks cat → inline TextBox input appears near body
  │
  ▼
User types message, presses Enter
  │
  ▼
LifeEngine.SendDialogue(userText)
  │
  ├─ SoulCore.ProcessInteraction("talk", bodyState, userText)
  │   └─ Records episode, updates relationship, forms memory
  │
  ├─ SoulCore.GenerateDialogueReply(userText, bodyState)
  │   │
  │   ├─ Build 30-dim state vector from soul + body + seed state
  │   ├─ SoulDialogue.GenerateReply(userInput, stateVec)
  │   │   ├─ Tokenize: [BOS, STATE, ctx..., SEP]
  │   │   ├─ Forward prefix through transformer (builds context via KV cache)
  │   │   ├─ Autoregressive generation loop:
  │   │   │   ├─ GetDialogueLogits(hidden) → vocab logits
  │   │   │   ├─ Apply temperature (0.7)
  │   │   │   ├─ Softmax → probability distribution
  │   │   │   ├─ Sample next token
  │   │   │   ├─ Stop on EOS/PAD or max length (80 chars)
  │   │   │   └─ Feed token back, advance position
  │   │   └─ Decode token IDs to string
  │   │
  │   └─ If model not warmed up: fallback to rule-based expression
  │
  └─ Fire DialogueReply event → speech bubble appears near cat
```

### Teaching Interaction Flow

```
Right-click cat → Teach submenu
  │
  ├─ "Teach knowledge..."
  │   └─ TeachDialog opens → user enters Question + Answer + StyleHint
  │       └─ LifeEngine.Teach(q, a, style)
  │           └─ SoulCore.TeachKnowledge(q, a, style)
  │               ├─ Creates KnowledgeEntry (source: "direct")
  │               ├─ Creates training episode with Q as context, A as target
  │               └─ SoulTrainer.TrainOnEpisode() — immediate neural training
  │
  ├─ "Teach this reply..."
  │   └─ TeachReplyDialog opens → shows Q + current reply, user enters target
  │       └─ LifeEngine.TeachReply(q, current, target, style)
  │           └─ SoulCore.TeachReplyCorrection(q, current, target, style)
  │               ├─ Creates KnowledgeEntry (source: "correction")
  │               ├─ Creates episode with TargetReply set (3x dialogue weight)
  │               └─ SoulTrainer.TrainOnEpisode() — trains with correction emphasis
  │
  ├─ "Good reply!"
  │   └─ LifeEngine.ApproveLastReply()
  │       └─ SoulCore.ApproveReply(lastQuestion, lastReply)
  │           ├─ Creates episode with UserApproved=true (1.5x dialogue weight)
  │           └─ SoulTrainer.TrainOnEpisode() — reinforces the pattern
  │
  └─ "Import .txt knowledge..."
      └─ File dialog → select .txt file
          └─ LifeEngine.ImportKnowledge(fileContent, topic)
              └─ SoulCore.ImportKnowledge(content, topic)
                  ├─ Parses text into Q&A pairs (source: "import")
                  │   ├─ Lines with "?" → question, next line → answer
                  │   └─ Plain text → "tell me about [first words]" → chunk
                  └─ Returns number of entries created
```

### Neural Model Training Pipeline

```
Every interaction → SoulTrainer.TrainOnEpisode():
  │
  ├─ Rule-based training (fast, complementary):
  │   ├─ Update action weight: action:context → valence (LR=0.05)
  │   ├─ Update response weight: action:response → outcome (LR=0.03)
  │   └─ Update body-usage preferences (LR=0.02)
  │
  └─ Neural training (real gradient descent):
      ├─ Build state vector from episode
      ├─ Tokenize: [BOS, STATE, ctx..., SEP, resp..., EOS]
      ├─ Forward pass through transformer
      ├─ Compute multi-head losses:
      │   ├─ DialogueLoss: cross-entropy (next-token prediction after SEP)
      │   │   Weight: 1.0 (3.0 for corrections)
      │   ├─ IntentLoss: cross-entropy (body intent classification)
      │   │   Weight: 0.5 (0.1 for corrections)
      │   └─ RelationLoss: MSE (relationship delta prediction)
      │       Weight: 0.3 (0.1 for corrections)
      ├─ Backward pass (automatic differentiation via chain rule)
      ├─ Gradient clipping (max norm = 1.0)
      └─ Adam optimizer step (lr=0.005, β1=0.9, β2=0.99, with decay)

Every 5 minutes → TrainBatch():
  - Re-process untrained episodes (max 20)
  - Adjust global tendencies from aggregate positive/negative ratio

Neural model warmup:
  - First 20 training steps: rule-based system is primary
  - After warmup: neural predictions blended with rule-based (0.4 neural weight)
```

### Intent Generation (Blended)

```
GenerateIntent(userAction, interpretation, bodyState):
  │
  ├─ Rule-based intent (always computed):
  │   └─ Uses learned response weights + interpretation valence
  │       → selects intent type, intensity, expression
  │
  ├─ Neural intent (if model warmed up):
  │   ├─ Build state vector
  │   ├─ Forward through transformer
  │   ├─ BodyHead → intent logits → softmax → probabilities
  │   └─ Select intent with highest probability
  │
  └─ Blend:
      ├─ If not warmed up: use rule-based only
      └─ If warmed up: intent type from neural (if confident),
         intensity = rule * 0.6 + neural * 0.4
```

### Soul Training (Rule-Based Detail)

```
Episode → TrainRuleBased():
  1. Update action weight: action:context → valence (LR=0.05)
  2. Update response weight: action:response → outcome signal (LR=0.03)
  3. Update body-usage preferences (LR=0.02):
     - directApproach, roamPreference, followPreference
     - motionPreference, nestReturnSpeed

AdjustGlobalTendencies() (after batch):
  - If >70% positive: willingness ↑, directApproach ↑
  - If <30% positive: willingness ↓, nestReturnSpeed ↑
  - If >5 scares in recent 50: repairability ↓
```

### Sleep / Dream / Consolidation

```
Cat enters Sleep goal
  │
  ▼
LifeEngine tick loop (during sleep):
  │
  ├─ Consolidation timer: one step every 2 seconds
  │   └─ SoulCore.RunConsolidationStep()
  │       └─ SoulConsolidation.ConsolidateStep()
  │           ├─ 70% chance: replay a weighted-random episode
  │           │   ├─ Weight by: |valence| × 0.4 + recency × 0.3 + hasText × 0.3
  │           │   ├─ Forward + backward pass through transformer
  │           │   ├─ Compute dialogue + intent + relation losses
  │           │   └─ Adam optimizer step
  │           └─ 30% chance: train on random knowledge entry
  │               ├─ Forward: [BOS, STATE, question..., SEP, answer..., EOS]
  │               ├─ Dialogue loss only (no intent/relation)
  │               └─ Adam optimizer step
  │
  └─ Full consolidation (on sleep end):
      └─ SoulConsolidation.Consolidate() (up to 50 steps):
          ├─ Phase 1: Episode replay (2/3 of budget)
          │   └─ Select top episodes by importance score, train each
          ├─ Phase 2: Knowledge integration (1/3 of budget)
          │   └─ Train on random subset of knowledge entries
          ├─ Phase 3: Memory consolidation
          │   ├─ Decay salience of old unreinforced memories (×0.95)
          │   ├─ Strengthen frequently reinforced memories (+0.02)
          │   ├─ Further fade very old low-salience memories (×0.9)
          │   └─ Remove completely faded memories (salience < 0.02)
          ├─ Phase 4: Relationship tendency drift
          │   ├─ If avg valence > 0.1: willingness ↑, directApproach ↑
          │   ├─ If avg valence < -0.1: willingness ↓, nestReturnSpeed ↑
          │   └─ If trust growing: followPreference ↑
          └─ Increment consolidationCount, update lastConsolidatedAt

After sleep: creature wakes up slightly changed
  - Dialogue patterns may differ
  - Preferences may have shifted
  - Knowledge more deeply integrated
  - Faded memories removed
```

### Relationship Learning

| State | Range | Grows From | Shrinks From |
|-------|-------|------------|--------------|
| Trust | 0-1 | Gentle repeated interaction | Scare, rejected pet |
| Attachment | 0-1 | Any positive interaction | Time without interaction |
| Comfort | 0-1 | Being in nest, being petted | Scare, being far from nest |
| Tension | 0-1 | Scare, rejected interaction | Time (resilience-modulated), positive events |
| Willingness | 0-1 | High trust+attachment+comfort | Low trust, high tension |
| Repairability | 0.1-1 | Positive interactions (slowly) | Repeated negative events |

### Body-Usage Learning

| Preference | Low (0.0) | High (1.0) | Learned From |
|-----------|-----------|------------|--------------|
| DirectApproach | Hesitate | Approach directly | Positive approach outcomes |
| RoamPreference | Stay near nest | Roam widely | Good outcomes while exploring |
| FollowPreference | Stay independent | Follow user | Good outcomes from following |
| MotionPreference | Use sound/expression | Use movement | Good outcomes from motion responses |
| NestReturnSpeed | Slow return | Quick return | Scare events, nest comfort |

### Expression Learning

```
User says "hello kitty" → tracked in UserPhraseHistory
User says "hello kitty" again → count = 2
User says "hello kitty" third time → count = 3, learned as Talk expression
User says "hello kitty" fifth time → count = 5, also learned as General expression
Soul uses learned expressions 20% of the time during utterance generation
Max 20 expressions per context, 15 general expressions
```

## Persistence

On auto-save (every 30 seconds) and app exit:
- PetState → pet-state.json (includes comfort, arousal, isInNest, userMode)
- PetDNA → pet-dna.json
- Memories → memories.json
- Memos → memos.json
- Settings → settings.json (includes nest position)
- LLM Settings → llm-settings.json
- API Key → api-key.dat (obfuscated)
- SoulSeed → soul-seed.json (created once, immutable prior)
- SoulState → soul-state.json (relationship, preferences, weights, expressions, training metadata)
- SoulMemories → soul-memories.json (rich memories with salience)
- SoulEpisodes → soul-episodes.jsonl (training data, one JSON per line, max 1000)
- **SoulModel → soul-model.json** (neural network checkpoint, ~36K parameters)
- **Knowledge → soul-knowledge.json** (taught Q&A entries)
