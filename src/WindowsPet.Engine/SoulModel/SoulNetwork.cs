using static WindowsPet.Engine.SoulModel.SoulModelConfig;

namespace WindowsPet.Engine.SoulModel;

/// <summary>
/// The soul's neural network — a small transformer with multiple output heads.
///
/// Architecture (GPT-2 style, following microgpt):
///   Token Embedding + Position Embedding + State Projection
///   → RMSNorm → [TransformerBlock × NLayer] → Output Heads
///
/// Each TransformerBlock:
///   → RMSNorm → Multi-Head Self-Attention → Residual
///   → RMSNorm → MLP (fc1 → ReLU → fc2) → Residual
///
/// Output Heads (all share the same backbone):
///   - DialogueHead: next-token prediction → vocab logits
///   - BodyHead: body intent selection → intent logits
///   - RelationHead: relationship delta prediction → tanh outputs
///   - MemoryHead: memory decisions → sigmoid outputs
///
/// The same network produces dialogue, body behavior, relationship
/// changes, and memory decisions. The soul is unified.
///
/// ~36K parameters. Trains locally in pure C#. No dependencies.
/// The user owns every weight. Every gradient is transparent.
/// </summary>
public class SoulNetwork
{
    private readonly Random _rng;

    // ── Embedding parameters ──────────────────────────────────
    public Tensor TokenEmbed;    // (VocabSize, NEmbedding)
    public Tensor PosEmbed;      // (BlockSize, NEmbedding)
    public Tensor StateProject;  // (StateDim, NEmbedding) — projects soul state into embedding space

    // ── Transformer layer parameters ──────────────────────────
    public Tensor[] AttnWQ;  // (NEmbedding, NEmbedding) per layer
    public Tensor[] AttnWK;
    public Tensor[] AttnWV;
    public Tensor[] AttnWO;
    public Tensor[] MlpW1;   // (MLPHidden, NEmbedding) per layer
    public Tensor[] MlpW2;   // (NEmbedding, MLPHidden) per layer

    // ── Output head parameters ────────────────────────────────
    public Tensor DialogueHead;   // (VocabSize, NEmbedding)
    public Tensor BodyHead;       // (NumIntents, NEmbedding)
    public Tensor RelationHead;   // (NumRelationOutputs, NEmbedding)
    public Tensor MemoryHead;     // (NumMemoryOutputs, NEmbedding)

    // ── All parameters (flat list for optimizer) ──────────────
    private List<Tensor>? _allParams;

    // ── KV cache for autoregressive generation ────────────────
    private List<Tensor>?[] _keyCache;
    private List<Tensor>?[] _valCache;

    public SoulNetwork(Random? rng = null, int? seed = null)
    {
        _rng = rng ?? new Random(seed ?? 42);

        // Initialize all parameters with small random weights
        TokenEmbed = Tensor.Randn(VocabSize, NEmbedding, InitStd, _rng);
        PosEmbed = Tensor.Randn(BlockSize, NEmbedding, InitStd, _rng);
        StateProject = Tensor.Randn(StateDim, NEmbedding, InitStd, _rng);

        AttnWQ = new Tensor[NLayer];
        AttnWK = new Tensor[NLayer];
        AttnWV = new Tensor[NLayer];
        AttnWO = new Tensor[NLayer];
        MlpW1 = new Tensor[NLayer];
        MlpW2 = new Tensor[NLayer];

        for (int i = 0; i < NLayer; i++)
        {
            AttnWQ[i] = Tensor.Randn(NEmbedding, NEmbedding, InitStd, _rng);
            AttnWK[i] = Tensor.Randn(NEmbedding, NEmbedding, InitStd, _rng);
            AttnWV[i] = Tensor.Randn(NEmbedding, NEmbedding, InitStd, _rng);
            AttnWO[i] = Tensor.Randn(NEmbedding, NEmbedding, InitStd, _rng);
            MlpW1[i] = Tensor.Randn(MLPHidden, NEmbedding, InitStd, _rng);
            MlpW2[i] = Tensor.Randn(NEmbedding, MLPHidden, InitStd, _rng);
        }

        DialogueHead = Tensor.Randn(VocabSize, NEmbedding, InitStd, _rng);
        BodyHead = Tensor.Randn(NumIntents, NEmbedding, InitStd, _rng);
        RelationHead = Tensor.Randn(NumRelationOutputs, NEmbedding, InitStd * 0.5, _rng);
        MemoryHead = Tensor.Randn(NumMemoryOutputs, NEmbedding, InitStd * 0.5, _rng);

        _keyCache = new List<Tensor>?[NLayer];
        _valCache = new List<Tensor>?[NLayer];
    }

    /// <summary>Get all learnable parameters as a flat list.</summary>
    public List<Tensor> Parameters()
    {
        if (_allParams != null) return _allParams;

        _allParams = new List<Tensor>
        {
            TokenEmbed, PosEmbed, StateProject,
            DialogueHead, BodyHead, RelationHead, MemoryHead
        };
        for (int i = 0; i < NLayer; i++)
        {
            _allParams.Add(AttnWQ[i]);
            _allParams.Add(AttnWK[i]);
            _allParams.Add(AttnWV[i]);
            _allParams.Add(AttnWO[i]);
            _allParams.Add(MlpW1[i]);
            _allParams.Add(MlpW2[i]);
        }
        return _allParams;
    }

    /// <summary>Total number of trainable parameters.</summary>
    public int NumParameters()
        => Parameters().Sum(p => p.Length);

    /// <summary>Zero all parameter gradients.</summary>
    public void ZeroGrad()
    {
        foreach (var p in Parameters())
            p.ZeroGrad();
    }

    /// <summary>Reset the KV cache (call before new generation).</summary>
    public void ResetCache()
    {
        for (int i = 0; i < NLayer; i++)
        {
            _keyCache[i] = new List<Tensor>();
            _valCache[i] = new List<Tensor>();
        }
    }

    // ── Forward pass ──────────────────────────────────────────

    /// <summary>
    /// Forward one token through the transformer.
    /// Returns the hidden state (1, NEmbedding) at this position.
    ///
    /// If stateVec is provided and this is the STATE token position,
    /// the state vector gets projected and added to the embedding.
    ///
    /// Uses KV cache for efficient autoregressive generation.
    /// </summary>
    public Tensor ForwardToken(int tokenId, int posId, double[]? stateVec = null, bool useCache = true)
    {
        // Clamp tokenId to valid range to prevent index-out-of-range
        tokenId = Math.Clamp(tokenId, 0, VocabSize - 1);

        // 1. Token embedding + position embedding
        var tokEmb = Ops.EmbeddingLookup(TokenEmbed, tokenId);
        var posEmb = Ops.EmbeddingLookup(PosEmbed, Math.Clamp(posId, 0, BlockSize - 1));
        var x = Ops.Add(tokEmb, posEmb);

        // 2. If this is the STATE token and we have a state vector, inject it
        if (tokenId == STATE && stateVec != null)
        {
            var stateT = new Tensor(stateVec, 1, StateDim);
            var stateEmb = Ops.Linear(stateT, StateProject);
            x = Ops.Add(x, stateEmb);
        }

        // 3. Initial RMSNorm
        x = Ops.RMSNorm(x);

        // 4. Transformer blocks
        for (int li = 0; li < NLayer; li++)
        {
            // ── Multi-Head Self-Attention ──
            var xRes = x;
            x = Ops.RMSNorm(x);

            var q = Ops.Linear(x, AttnWQ[li]);
            var k = Ops.Linear(x, AttnWK[li]);
            var v = Ops.Linear(x, AttnWV[li]);

            // Store in KV cache
            if (useCache)
            {
                _keyCache[li] ??= new List<Tensor>();
                _valCache[li] ??= new List<Tensor>();
                _keyCache[li]!.Add(k);
                _valCache[li]!.Add(v);
            }

            // Attention over all cached keys/values
            var keys = useCache ? _keyCache[li]! : new List<Tensor> { k };
            var vals = useCache ? _valCache[li]! : new List<Tensor> { v };

            var xAttn = MultiHeadAttention(q, keys, vals);
            var projected = Ops.Linear(xAttn, AttnWO[li]);
            x = Ops.Add(projected, xRes);

            // ── MLP block ──
            xRes = x;
            x = Ops.RMSNorm(x);
            x = Ops.Linear(x, MlpW1[li]);
            x = Ops.ReLU(x);
            x = Ops.Linear(x, MlpW2[li]);
            x = Ops.Add(x, xRes);
        }

        return x;
    }

    /// <summary>
    /// Multi-head self-attention.
    /// q: (1, NEmbedding), keys/values: list of (1, NEmbedding)
    /// </summary>
    private Tensor MultiHeadAttention(Tensor q, List<Tensor> keys, List<Tensor> values)
    {
        int T = keys.Count;
        var headOutputs = new List<Tensor>();

        for (int h = 0; h < NHead; h++)
        {
            int hs = h * HeadDim;

            // Extract this head's q slice
            var qH = Ops.Slice(q, hs, HeadDim);

            // Compute attention scores against all keys
            var attnLogits = new Tensor(1, T);
            var attnLogitParts = new List<(Tensor qh, Tensor kh, int t)>();

            for (int t = 0; t < T; t++)
            {
                var kH = Ops.Slice(keys[t], hs, HeadDim);
                // dot product: q_h . k_h / sqrt(d)
                double dot = 0;
                for (int j = 0; j < HeadDim; j++)
                    dot += qH.Data[j] * kH.Data[j];
                attnLogits.Data[t] = dot / Math.Sqrt(HeadDim);
                attnLogitParts.Add((qH, kH, t));
            }

            // Softmax
            var attnWeights = Ops.Softmax(attnLogits);

            // Weighted sum of values
            var headOut = new Tensor(1, HeadDim);
            for (int t = 0; t < T; t++)
            {
                var vH = Ops.Slice(values[t], hs, HeadDim);
                for (int j = 0; j < HeadDim; j++)
                    headOut.Data[j] += attnWeights.Data[t] * vH.Data[j];
            }

            // Set up backward for the attention computation
            // (simplified: gradient flows through softmax → logits → q,k,v)
            headOut._parents = new List<Tensor> { attnWeights };
            for (int t = 0; t < T; t++)
            {
                var vH = Ops.Slice(values[t], hs, HeadDim);
                headOut._parents.Add(vH);
            }

            var capturedAttnWeights = attnWeights;
            var capturedParts = attnLogitParts;
            headOut._backward = () =>
            {
                // dL/d(attnWeights[t]) += sum_j headOut.Grad[j] * vH[t][j]
                for (int t = 0; t < T; t++)
                {
                    var vH = Ops.Slice(values[t], hs, HeadDim);
                    for (int j = 0; j < HeadDim; j++)
                    {
                        capturedAttnWeights.Grad[t] += headOut.Grad[j] * vH.Data[j];
                        vH.Grad[j] += headOut.Grad[j] * capturedAttnWeights.Data[t];
                    }
                }

                // Backprop through softmax (already handled by Softmax backward)
                // Then through dot products to q and k
                for (int t = 0; t < T; t++)
                {
                    var (qh, kh, _) = capturedParts[t];
                    double scale = 1.0 / Math.Sqrt(HeadDim);
                    for (int j = 0; j < HeadDim; j++)
                    {
                        double dLogit = attnLogits.Grad[t] * scale;
                        qh.Grad[j] += dLogit * kh.Data[j];
                        kh.Grad[j] += dLogit * qh.Data[j];
                    }
                }
            };

            headOutputs.Add(headOut);
        }

        // Concatenate heads
        var result = headOutputs[0];
        for (int h = 1; h < NHead; h++)
            result = Ops.Concat(result, headOutputs[h]);

        return result;
    }

    // ── Output heads ──────────────────────────────────────────

    /// <summary>Get next-token logits from hidden state.</summary>
    public Tensor GetDialogueLogits(Tensor hidden)
        => Ops.Linear(hidden, DialogueHead);

    /// <summary>Get body intent logits from hidden state.</summary>
    public Tensor GetBodyIntentLogits(Tensor hidden)
        => Ops.Linear(hidden, BodyHead);

    /// <summary>Get relationship deltas from hidden state (tanh-bounded).</summary>
    public Tensor GetRelationDeltas(Tensor hidden)
        => Ops.Tanh(Ops.Linear(hidden, RelationHead));

    /// <summary>Get memory decisions from hidden state (sigmoid-bounded).</summary>
    public Tensor GetMemoryDecisions(Tensor hidden)
        => Ops.Sigmoid(Ops.Linear(hidden, MemoryHead));

    // ── Unified forward for training ──────────────────────────

    /// <summary>
    /// Full forward pass for training on a dialogue sequence.
    /// Returns per-position hidden states for all output heads.
    ///
    /// tokens: [BOS, STATE, ctx..., SEP, resp..., EOS]
    /// stateVec: soul + body state vector
    /// </summary>
    public SoulForwardResult ForwardSequence(int[] tokens, double[] stateVec)
    {
        ResetCache();

        // Truncate to BlockSize to prevent context overflow
        int len = Math.Min(tokens.Length, BlockSize);

        var hiddens = new List<Tensor>();
        for (int pos = 0; pos < len; pos++)
        {
            var h = ForwardToken(tokens[pos], pos, stateVec, useCache: true);
            hiddens.Add(h);
        }

        // If tokens were truncated, return the truncated slice
        var usedTokens = len < tokens.Length ? tokens[..len] : tokens;

        return new SoulForwardResult
        {
            Hiddens = hiddens,
            Tokens = usedTokens,
        };
    }

    // ── Checkpoint save/load ──────────────────────────────────

    /// <summary>Save all parameter data to a flat dictionary.</summary>
    public Dictionary<string, double[]> SaveCheckpoint()
    {
        var checkpoint = new Dictionary<string, double[]>
        {
            ["tokenEmbed"] = TokenEmbed.CloneData(),
            ["posEmbed"] = PosEmbed.CloneData(),
            ["stateProject"] = StateProject.CloneData(),
            ["dialogueHead"] = DialogueHead.CloneData(),
            ["bodyHead"] = BodyHead.CloneData(),
            ["relationHead"] = RelationHead.CloneData(),
            ["memoryHead"] = MemoryHead.CloneData(),
        };

        for (int i = 0; i < NLayer; i++)
        {
            checkpoint[$"layer{i}.attnWQ"] = AttnWQ[i].CloneData();
            checkpoint[$"layer{i}.attnWK"] = AttnWK[i].CloneData();
            checkpoint[$"layer{i}.attnWV"] = AttnWV[i].CloneData();
            checkpoint[$"layer{i}.attnWO"] = AttnWO[i].CloneData();
            checkpoint[$"layer{i}.mlpW1"] = MlpW1[i].CloneData();
            checkpoint[$"layer{i}.mlpW2"] = MlpW2[i].CloneData();
        }

        return checkpoint;
    }

    /// <summary>
    /// Load parameters from a checkpoint dictionary.
    /// Handles migration from old VocabSize=100 checkpoints to new VocabSize=261:
    /// mismatched tokenEmbed/dialogueHead arrays are loaded partially (old weights
    /// fill the first N rows, new rows keep random init).
    /// </summary>
    public void LoadCheckpoint(Dictionary<string, double[]> checkpoint)
    {
        if (checkpoint.TryGetValue("tokenEmbed", out var te))
        {
            if (te.Length == OldVocabSize * NEmbedding && TokenEmbed.Length == VocabSize * NEmbedding)
            {
                // Migrate: copy old rows into new larger tensor (rows 0..OldVocabSize-1)
                Array.Copy(te, TokenEmbed.Data, te.Length);
                System.Diagnostics.Debug.WriteLine(
                    $"[Soul] Migrated tokenEmbed from {OldVocabSize} to {VocabSize} vocab");
            }
            else
            {
                TokenEmbed.LoadData(te);
            }
        }

        if (checkpoint.TryGetValue("posEmbed", out var pe)) PosEmbed.LoadData(pe);
        if (checkpoint.TryGetValue("stateProject", out var sp)) StateProject.LoadData(sp);

        if (checkpoint.TryGetValue("dialogueHead", out var dh))
        {
            if (dh.Length == OldVocabSize * NEmbedding && DialogueHead.Length == VocabSize * NEmbedding)
            {
                Array.Copy(dh, DialogueHead.Data, dh.Length);
                System.Diagnostics.Debug.WriteLine(
                    $"[Soul] Migrated dialogueHead from {OldVocabSize} to {VocabSize} vocab");
            }
            else
            {
                DialogueHead.LoadData(dh);
            }
        }

        if (checkpoint.TryGetValue("bodyHead", out var bh)) BodyHead.LoadData(bh);
        if (checkpoint.TryGetValue("relationHead", out var rh)) RelationHead.LoadData(rh);
        if (checkpoint.TryGetValue("memoryHead", out var mh)) MemoryHead.LoadData(mh);

        for (int i = 0; i < NLayer; i++)
        {
            if (checkpoint.TryGetValue($"layer{i}.attnWQ", out var wq)) AttnWQ[i].LoadData(wq);
            if (checkpoint.TryGetValue($"layer{i}.attnWK", out var wk)) AttnWK[i].LoadData(wk);
            if (checkpoint.TryGetValue($"layer{i}.attnWV", out var wv)) AttnWV[i].LoadData(wv);
            if (checkpoint.TryGetValue($"layer{i}.attnWO", out var wo)) AttnWO[i].LoadData(wo);
            if (checkpoint.TryGetValue($"layer{i}.mlpW1", out var w1)) MlpW1[i].LoadData(w1);
            if (checkpoint.TryGetValue($"layer{i}.mlpW2", out var w2)) MlpW2[i].LoadData(w2);
        }
    }
}

/// <summary>Result of a forward pass through the full sequence.</summary>
public class SoulForwardResult
{
    /// <summary>Hidden state at each position.</summary>
    public List<Tensor> Hiddens { get; set; } = new();

    /// <summary>The input tokens.</summary>
    public int[] Tokens { get; set; } = Array.Empty<int>();
}
