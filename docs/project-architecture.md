# WindowsPet — Project Architecture

## Overview

WindowsPet is a **local digital soul** that currently inhabits a pixel cat body on Windows. This is not "a cat with AI features." This is "a local digital soul that currently inhabits a cat body."

The **Soul** is the real creature. It contains a trainable neural network (transformer architecture) that learns through every interaction. The body is only a host — an action API that the soul inhabits. The same soul produces dialogue, body behavior, relationship changes, and memory decisions through a unified model.

The user is not merely using the creature. The user is **raising, teaching, and training its soul locally**.

## Core Concept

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

## Solution Structure

```
WindowsPet.sln
├── src/
│   ├── WindowsPet.Domain/        # Pure domain models, enums, no dependencies
│   ├── WindowsPet.Engine/        # Life engine, soul model, training
│   │   ├── Systems/              # SoulCore, SoulTrainer, SoulConsolidation
│   │   └── SoulModel/            # Neural network: Tensor, Ops, SoulNetwork
│   ├── WindowsPet.Renderer/      # WPF pixel sprite rendering, animation
│   ├── WindowsPet.Infrastructure/ # JSON persistence, model checkpoints
│   ├── WindowsPet.Llm/           # Optional external LLM integration
│   └── WindowsPet.App/           # WPF application, windows, UI
├── tests/
│   └── WindowsPet.Engine.Tests/  # xUnit tests
└── docs/
    ├── project-architecture.md   # This file
    ├── function-reference.md     # API and class reference
    ├── state-machine.md          # State machine and drive documentation
    └── changelog.md              # Version history
```

## Soul Neural Network

The soul contains a real trainable transformer neural network, implemented in pure C# with no external dependencies. Inspired by microgpt/micrograd — transparent, local-first, user-owned.

### Architecture

- **Autograd system**: Tensor operations with automatic differentiation via computation graph and chain rule
- **Transformer blocks**: RMSNorm → Multi-Head Self-Attention → Residual → MLP → Residual
- **Multiple output heads** sharing the same backbone:
  - **DialogueHead**: Next-token prediction → character-level text generation
  - **BodyHead**: Body intent selection → approach/retreat/stay/seekComfort/etc.
  - **RelationHead**: Relationship delta prediction → trust/attachment/comfort changes
  - **MemoryHead**: Memory decisions → should remember? salience? valence?

### Dimensions

| Parameter | Value | Purpose |
|-----------|-------|---------|
| NEmbedding | 32 | Network width |
| NHead | 4 | Attention heads |
| NLayer | 2 | Transformer depth |
| BlockSize | 128 | Max context length |
| VocabSize | 100 | Character tokens + special tokens |
| StateDim | 30 | Soul + body state vector size |
| Total params | ~36,000 | Fits in <300KB |

### Training

Training uses real gradient descent with the Adam optimizer:
1. Forward pass through transformer
2. Multi-head loss computation (cross-entropy + MSE)
3. Backward pass via automatic differentiation
4. Gradient clipping for stability
5. Adam optimizer parameter update

Every user interaction becomes training data. The user raising the creature IS the training process.

## Body / Soul Separation

The body and soul are separate layers with a clear interface:

**Soul layer** (SoulCore + SoulNetwork):
- Real trainable neural model
- Memory + relationship + preference + expression learning
- Dialogue generation through the same model
- Outputs abstract intent (SoulIntent) + speech text
- Never directly controls animation or sprite frames

**Body layer** (current pixel cat):
- Movement, idle, sleep, eat, return to nest
- Exposes capabilities as an action interface (ILifeEngine)
- Handles frame-by-frame animation and screen position
- The cat body is only the first host

## Interaction Model

### Daily Dialogue
- Click the cat → inline input appears near the body
- Type a message → soul generates a reply through the neural model
- Reply appears as a speech bubble near the cat
- The soul's emotional state shapes the response

### Teaching
- Right-click → Teach submenu:
  - **Teach knowledge**: Provide question + answer pairs
  - **Teach this reply**: Correct a previous reply (question + current + target)
  - **Good reply!**: Approve and reinforce the last reply
  - **Import .txt knowledge**: Load text files as training data

### Interaction → Soul Processing
1. Action interpreted in context (using learned weights)
2. Relationship state updated (trust, attachment, comfort, tension)
3. Neural model memory head decides salience
4. Training episode recorded
5. Neural model + rule-based immediate training
6. Abstract intent generated (blended rule + neural)
7. Dialogue reply generated if applicable

## Sleep / Dream / Consolidation

Sleep is not just animation. Sleep is part of the learning architecture.

While awake:
- The creature interacts and gathers episodes
- Immediate micro-training after each interaction

During sleep:
- Consolidation runs incrementally (one step every 2 seconds of sleep)
- Important episodes are replayed as training data
- Knowledge entries are integrated
- Memory salience is consolidated (reinforced memories strengthen, old ones fade)
- Relationship tendencies drift based on aggregate experience
- The neural model's weights update

After sleep:
- The creature wakes up slightly changed
- Its dialogue may be subtly different
- Its preferences may have shifted

## Persistence

State is auto-saved every 30 seconds and on application exit:

| File | Content |
|------|---------|
| pet-state.json | Runtime body state (drives, position, animation) |
| pet-dna.json | Fixed personality traits |
| memories.json | Body-level memories |
| memos.json | User notes in nest |
| settings.json | App configuration |
| soul-seed.json | Immutable initial temperament (created once) |
| soul-state.json | Learned soul state (relationship, preferences, weights, training metadata) |
| soul-memories.json | Rich soul memories with salience |
| soul-episodes.jsonl | Training episodes (one JSON per line, max 1000) |
| **soul-model.json** | Neural model checkpoint (~36K parameters) |
| **soul-knowledge.json** | Taught knowledge entries |
| llm-settings.json | Optional LLM provider settings |
| api-key.dat | LLM API key (obfuscated) |

## Key Design Decisions

1. **Soul is the core product**: Not a pet with AI — a local digital soul inhabiting a cat body
2. **Real neural network**: Transformer with autograd, not just weight tables
3. **Pure C#, no dependencies**: Every gradient is transparent, user-owned
4. **Unified model**: Same network produces dialogue, body behavior, relationships, and memory decisions
5. **Real training**: Adam optimizer, gradient descent, backpropagation via chain rule
6. **Sleep = learning**: Consolidation replays episodes and trains the model
7. **Teachable**: Users can directly teach knowledge, correct replies, import text
8. **Character-level dialogue**: The soul generates text character by character
9. **Blended decision-making**: Neural model + rule-based system work together
10. **Body is a host**: The current pixel cat is only the first body the soul inhabits
11. **Local-first**: Works fully without any external API
12. **Nest as anchor**: The nest is safety, rest, comfort, and memory anchor
13. **Micrograd spirit**: Transparent, understandable, minimal, but not toy
14. **Incremental learning**: Every interaction trains, sleep consolidates
15. **User raises the soul**: Interaction IS the training process
