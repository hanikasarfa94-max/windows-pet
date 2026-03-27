namespace WindowsPet.Engine.SoulModel;

/// <summary>
/// Tensor operations with automatic differentiation.
/// Each operation computes the forward pass and records
/// a closure for the backward pass (chain rule).
///
/// This is the beating heart of the soul's learning capability.
/// Every gradient flows through these operations.
///
/// Spirit: microgpt — the most atomic operations needed for a transformer.
/// Everything else is just efficiency.
/// </summary>
public static class Ops
{
    // ── Matrix Multiply ───────────────────────────────────────

    /// <summary>
    /// Matrix multiply: C = A @ B
    /// A: (M, K), B: (K, N) → C: (M, N)
    /// Backward: dA += dC @ B^T, dB += A^T @ dC
    /// </summary>
    public static Tensor MatMul(Tensor a, Tensor b)
    {
        int M = a.Rows, K = a.Cols, N = b.Cols;
        var c = new Tensor(M, N);

        for (int i = 0; i < M; i++)
            for (int j = 0; j < N; j++)
            {
                double sum = 0;
                int ai = i * K;
                for (int k = 0; k < K; k++)
                    sum += a.Data[ai + k] * b.Data[k * N + j];
                c.Data[i * N + j] = sum;
            }

        c._parents = new List<Tensor> { a, b };
        c._backward = () =>
        {
            for (int i = 0; i < M; i++)
                for (int k = 0; k < K; k++)
                {
                    double gradA = 0;
                    int ai = i * K + k;
                    for (int j = 0; j < N; j++)
                    {
                        double gc = c.Grad[i * N + j];
                        gradA += gc * b.Data[k * N + j];
                        b.Grad[k * N + j] += a.Data[ai] * gc;
                    }
                    a.Grad[ai] += gradA;
                }
        };

        return c;
    }

    // ── Vector-Matrix Multiply ────────────────────────────────

    /// <summary>
    /// Vector times matrix: y = x @ W^T (linear layer forward)
    /// x: (1, K), W: (N, K) → y: (1, N)
    /// This is the standard linear(x, W) operation.
    /// </summary>
    public static Tensor Linear(Tensor x, Tensor w)
    {
        int K = x.Cols, N = w.Rows;
        var y = new Tensor(1, N);

        for (int j = 0; j < N; j++)
        {
            double sum = 0;
            int wj = j * K;
            for (int k = 0; k < K; k++)
                sum += x.Data[k] * w.Data[wj + k];
            y.Data[j] = sum;
        }

        y._parents = new List<Tensor> { x, w };
        y._backward = () =>
        {
            for (int j = 0; j < N; j++)
            {
                double gy = y.Grad[j];
                int wj = j * K;
                for (int k = 0; k < K; k++)
                {
                    x.Grad[k] += gy * w.Data[wj + k];
                    w.Grad[wj + k] += gy * x.Data[k];
                }
            }
        };

        return y;
    }

    // ── Element-wise Addition ─────────────────────────────────

    /// <summary>
    /// Element-wise addition: C = A + B (same shape)
    /// </summary>
    public static Tensor Add(Tensor a, Tensor b)
    {
        var c = new Tensor(a.Rows, a.Cols);
        for (int i = 0; i < a.Length; i++)
            c.Data[i] = a.Data[i] + b.Data[i];

        c._parents = new List<Tensor> { a, b };
        c._backward = () =>
        {
            for (int i = 0; i < a.Length; i++)
            {
                a.Grad[i] += c.Grad[i];
                b.Grad[i] += c.Grad[i];
            }
        };

        return c;
    }

    /// <summary>
    /// Add a bias vector to each row: C[i,:] = A[i,:] + bias[:]
    /// A: (M, N), bias: (1, N) → C: (M, N)
    /// </summary>
    public static Tensor AddBias(Tensor a, Tensor bias)
    {
        var c = new Tensor(a.Rows, a.Cols);
        for (int i = 0; i < a.Rows; i++)
            for (int j = 0; j < a.Cols; j++)
                c[i, j] = a[i, j] + bias.Data[j];

        c._parents = new List<Tensor> { a, bias };
        c._backward = () =>
        {
            for (int i = 0; i < a.Rows; i++)
                for (int j = 0; j < a.Cols; j++)
                {
                    a.Grad[i * a.Cols + j] += c.Grad[i * a.Cols + j];
                    bias.Grad[j] += c.Grad[i * a.Cols + j];
                }
        };

        return c;
    }

    // ── ReLU Activation ───────────────────────────────────────

    /// <summary>
    /// Element-wise ReLU: y[i] = max(0, x[i])
    /// </summary>
    public static Tensor ReLU(Tensor x)
    {
        var y = new Tensor(x.Rows, x.Cols);
        for (int i = 0; i < x.Length; i++)
            y.Data[i] = Math.Max(0, x.Data[i]);

        y._parents = new List<Tensor> { x };
        y._backward = () =>
        {
            for (int i = 0; i < x.Length; i++)
                if (x.Data[i] > 0)
                    x.Grad[i] += y.Grad[i];
        };

        return y;
    }

    // ── RMS Normalization ─────────────────────────────────────

    /// <summary>
    /// RMS normalization (used instead of LayerNorm, following GPT-2 simplification).
    /// x: (1, D) → y: (1, D)
    /// </summary>
    public static Tensor RMSNorm(Tensor x)
    {
        int D = x.Cols;
        double ms = 0;
        for (int i = 0; i < D; i++)
            ms += x.Data[i] * x.Data[i];
        ms /= D;
        double scale = 1.0 / Math.Sqrt(ms + 1e-5);

        var y = new Tensor(1, D);
        for (int i = 0; i < D; i++)
            y.Data[i] = x.Data[i] * scale;

        y._parents = new List<Tensor> { x };
        y._backward = () =>
        {
            // d(rmsnorm)/dx_i = scale * (delta_ij - x_i * x_j / (D * (ms + eps)))
            double invD = 1.0 / D;
            for (int i = 0; i < D; i++)
            {
                double sum = 0;
                for (int j = 0; j < D; j++)
                    sum += y.Grad[j] * x.Data[j];
                x.Grad[i] += scale * (y.Grad[i] - x.Data[i] * sum * scale * scale * invD);
            }
        };

        return y;
    }

    // ── Softmax ───────────────────────────────────────────────

    /// <summary>
    /// Softmax over a row vector: p[i] = exp(x[i]) / sum(exp(x[j]))
    /// x: (1, N) → p: (1, N)
    /// </summary>
    public static Tensor Softmax(Tensor x)
    {
        int N = x.Cols;
        double maxVal = double.NegativeInfinity;
        for (int i = 0; i < N; i++)
            if (x.Data[i] > maxVal) maxVal = x.Data[i];

        // Guard: if all values are -inf, use uniform
        if (double.IsNegativeInfinity(maxVal)) maxVal = 0;

        var p = new Tensor(1, N);
        double total = 0;
        for (int i = 0; i < N; i++)
        {
            double expVal = Math.Exp(Math.Clamp(x.Data[i] - maxVal, -80.0, 0.0));
            p.Data[i] = expVal;
            total += expVal;
        }
        // Guard against division by zero
        if (total < 1e-30) total = 1e-30;
        for (int i = 0; i < N; i++)
        {
            p.Data[i] /= total;
            // Guard individual probabilities
            if (double.IsNaN(p.Data[i]) || double.IsInfinity(p.Data[i]))
                p.Data[i] = 1.0 / N;
        }

        p._parents = new List<Tensor> { x };
        p._backward = () =>
        {
            // Jacobian: dp_i/dx_j = p_i * (delta_ij - p_j)
            double dot = 0;
            for (int i = 0; i < N; i++)
                dot += p.Grad[i] * p.Data[i];
            for (int i = 0; i < N; i++)
                x.Grad[i] += p.Data[i] * (p.Grad[i] - dot);
        };

        return p;
    }

    // ── Cross-Entropy Loss ────────────────────────────────────

    /// <summary>
    /// Cross-entropy loss: L = -log(probs[target])
    /// probs: (1, N) from Softmax, target: index
    /// Returns scalar tensor (1, 1).
    /// </summary>
    public static Tensor CrossEntropy(Tensor probs, int target)
    {
        // Clamp target to valid range
        target = Math.Clamp(target, 0, probs.Cols - 1);
        double p = Math.Max(probs.Data[target], 1e-10);
        double logp = -Math.Log(p);
        // Guard against NaN/Inf loss
        if (double.IsNaN(logp) || double.IsInfinity(logp)) logp = 20.0;
        var loss = new Tensor(new[] { logp }, 1, 1);

        loss._parents = new List<Tensor> { probs };
        loss._backward = () =>
        {
            // d(-log(p_t))/dp_i = -1/p_t if i==t, else 0
            probs.Grad[target] += -1.0 / p * loss.Grad[0];
        };

        return loss;
    }

    // ── Mean Squared Error ────────────────────────────────────

    /// <summary>
    /// MSE loss: L = mean((pred - target)^2)
    /// pred: (1, N), target: double[]
    /// Returns scalar tensor (1, 1).
    /// </summary>
    public static Tensor MSELoss(Tensor pred, double[] target)
    {
        int N = pred.Cols;
        double sum = 0;
        for (int i = 0; i < N; i++)
        {
            double diff = pred.Data[i] - target[i];
            sum += diff * diff;
        }
        var loss = new Tensor(new[] { sum / N }, 1, 1);

        loss._parents = new List<Tensor> { pred };
        loss._backward = () =>
        {
            double scale = 2.0 / N * loss.Grad[0];
            for (int i = 0; i < N; i++)
                pred.Grad[i] += scale * (pred.Data[i] - target[i]);
        };

        return loss;
    }

    // ── Embedding Lookup ──────────────────────────────────────

    /// <summary>
    /// Look up a row from an embedding table.
    /// table: (V, D), index: int → row: (1, D)
    /// </summary>
    public static Tensor EmbeddingLookup(Tensor table, int index)
    {
        int D = table.Cols;
        // Clamp index to valid range
        index = Math.Clamp(index, 0, table.Rows - 1);
        var row = new Tensor(1, D);
        int offset = index * D;
        Array.Copy(table.Data, offset, row.Data, 0, D);

        row._parents = new List<Tensor> { table };
        row._backward = () =>
        {
            for (int i = 0; i < D; i++)
                table.Grad[offset + i] += row.Grad[i];
        };

        return row;
    }

    // ── Scale ─────────────────────────────────────────────────

    /// <summary>
    /// Scalar multiply: y = x * scalar
    /// </summary>
    public static Tensor Scale(Tensor x, double scalar)
    {
        var y = new Tensor(x.Rows, x.Cols);
        for (int i = 0; i < x.Length; i++)
            y.Data[i] = x.Data[i] * scalar;

        y._parents = new List<Tensor> { x };
        y._backward = () =>
        {
            for (int i = 0; i < x.Length; i++)
                x.Grad[i] += y.Grad[i] * scalar;
        };

        return y;
    }

    // ── Concatenate ───────────────────────────────────────────

    /// <summary>
    /// Concatenate two row vectors: [a | b]
    /// a: (1, A), b: (1, B) → c: (1, A+B)
    /// </summary>
    public static Tensor Concat(Tensor a, Tensor b)
    {
        int A = a.Cols, B = b.Cols;
        var c = new Tensor(1, A + B);
        Array.Copy(a.Data, 0, c.Data, 0, A);
        Array.Copy(b.Data, 0, c.Data, A, B);

        c._parents = new List<Tensor> { a, b };
        c._backward = () =>
        {
            for (int i = 0; i < A; i++)
                a.Grad[i] += c.Grad[i];
            for (int i = 0; i < B; i++)
                b.Grad[i] += c.Grad[A + i];
        };

        return c;
    }

    // ── Slice ─────────────────────────────────────────────────

    /// <summary>
    /// Slice columns from a row vector.
    /// x: (1, N), start..start+len → y: (1, len)
    /// </summary>
    public static Tensor Slice(Tensor x, int start, int len)
    {
        var y = new Tensor(1, len);
        Array.Copy(x.Data, start, y.Data, 0, len);

        y._parents = new List<Tensor> { x };
        y._backward = () =>
        {
            for (int i = 0; i < len; i++)
                x.Grad[start + i] += y.Grad[i];
        };

        return y;
    }

    // ── Tanh ──────────────────────────────────────────────────

    /// <summary>
    /// Element-wise tanh: y[i] = tanh(x[i])
    /// Useful for bounding outputs to [-1, 1] (relationship deltas).
    /// </summary>
    public static Tensor Tanh(Tensor x)
    {
        var y = new Tensor(x.Rows, x.Cols);
        for (int i = 0; i < x.Length; i++)
            y.Data[i] = Math.Tanh(x.Data[i]);

        y._parents = new List<Tensor> { x };
        y._backward = () =>
        {
            for (int i = 0; i < x.Length; i++)
                x.Grad[i] += y.Grad[i] * (1.0 - y.Data[i] * y.Data[i]);
        };

        return y;
    }

    // ── Sigmoid ───────────────────────────────────────────────

    /// <summary>
    /// Element-wise sigmoid: y[i] = 1 / (1 + exp(-x[i]))
    /// Useful for memory decisions (remember/forget).
    /// </summary>
    public static Tensor Sigmoid(Tensor x)
    {
        var y = new Tensor(x.Rows, x.Cols);
        for (int i = 0; i < x.Length; i++)
        {
            double s = 1.0 / (1.0 + Math.Exp(-x.Data[i]));
            y.Data[i] = s;
        }

        y._parents = new List<Tensor> { x };
        y._backward = () =>
        {
            for (int i = 0; i < x.Length; i++)
                x.Grad[i] += y.Grad[i] * y.Data[i] * (1.0 - y.Data[i]);
        };

        return y;
    }

    // ── Sum ───────────────────────────────────────────────────

    /// <summary>
    /// Sum all elements to a scalar: L = sum(x)
    /// </summary>
    public static Tensor Sum(Tensor x)
    {
        double s = 0;
        for (int i = 0; i < x.Length; i++)
            s += x.Data[i];
        var loss = new Tensor(new[] { s }, 1, 1);

        loss._parents = new List<Tensor> { x };
        loss._backward = () =>
        {
            for (int i = 0; i < x.Length; i++)
                x.Grad[i] += loss.Grad[0];
        };

        return loss;
    }
}
