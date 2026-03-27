namespace WindowsPet.Engine.SoulModel;

/// <summary>
/// A tensor with automatic differentiation support.
/// Inspired by micrograd/microgpt — transparent, local, understandable.
///
/// Unlike micrograd's scalar Value, this operates on matrices
/// for efficiency while keeping the same spirit:
///   - every operation records itself in a computation graph
///   - calling Backward() propagates gradients via the chain rule
///   - the user owns every parameter and can inspect everything
///
/// This is not a toy. The same architecture scales to real models.
/// We just keep the dimensions small because we train locally.
/// </summary>
public class Tensor
{
    /// <summary>Flat row-major data storage.</summary>
    public double[] Data;

    /// <summary>Gradient of loss w.r.t. this tensor, same shape.</summary>
    public double[] Grad;

    public int Rows;
    public int Cols;

    /// <summary>Backward closure — computes gradients w.r.t. parents.</summary>
    internal Action? _backward;

    /// <summary>Parent tensors in the computation graph.</summary>
    internal List<Tensor>? _parents;

    /// <summary>Whether this tensor is a learnable parameter (needs gradient).</summary>
    public bool RequiresGrad { get; set; }

    public Tensor(int rows, int cols)
    {
        Rows = rows;
        Cols = cols;
        Data = new double[rows * cols];
        Grad = new double[rows * cols];
    }

    public Tensor(double[] data, int rows, int cols)
    {
        Rows = rows;
        Cols = cols;
        Data = data;
        Grad = new double[rows * cols];
    }

    /// <summary>Create a tensor filled with zeros.</summary>
    public static Tensor Zeros(int rows, int cols)
        => new(rows, cols);

    /// <summary>Create a tensor with Gaussian random initialization.</summary>
    public static Tensor Randn(int rows, int cols, double std, Random rng)
    {
        var t = new Tensor(rows, cols) { RequiresGrad = true };
        for (int i = 0; i < t.Data.Length; i++)
            t.Data[i] = NextGaussian(rng) * std;
        return t;
    }

    /// <summary>Create from existing data (for loading checkpoints).</summary>
    public static Tensor FromData(double[] data, int rows, int cols)
    {
        var t = new Tensor(rows, cols) { RequiresGrad = true };
        Array.Copy(data, t.Data, Math.Min(data.Length, t.Data.Length));
        return t;
    }

    // ── Backward pass ─────────────────────────────────────────

    /// <summary>
    /// Backpropagate gradients through the computation graph.
    /// Call on the final loss tensor (must be scalar: 1x1).
    /// </summary>
    public void Backward()
    {
        // Topological sort
        var topo = new List<Tensor>();
        var visited = new HashSet<Tensor>(ReferenceEqualityComparer.Instance);

        void BuildTopo(Tensor v)
        {
            if (visited.Add(v))
            {
                if (v._parents != null)
                    foreach (var p in v._parents)
                        BuildTopo(p);
                topo.Add(v);
            }
        }

        BuildTopo(this);

        // Seed gradient of loss = 1.0
        if (Data.Length == 1)
            Grad[0] = 1.0;
        else
            Array.Fill(Grad, 1.0);

        // Backward in reverse topological order
        for (int i = topo.Count - 1; i >= 0; i--)
            topo[i]._backward?.Invoke();
    }

    /// <summary>Zero all gradients in the computation graph.</summary>
    public void ZeroGrad()
    {
        Array.Clear(Grad, 0, Grad.Length);
    }

    // ── Indexers ──────────────────────────────────────────────

    public double this[int row, int col]
    {
        get => Data[row * Cols + col];
        set => Data[row * Cols + col] = value;
    }

    public double this[int i]
    {
        get => Data[i];
        set => Data[i] = value;
    }

    public int Length => Data.Length;

    // ── Serialization helpers ─────────────────────────────────

    /// <summary>Clone data for checkpoint saving.</summary>
    public double[] CloneData() => (double[])Data.Clone();

    /// <summary>Load data from checkpoint.</summary>
    public void LoadData(double[] source)
    {
        Array.Copy(source, Data, Math.Min(source.Length, Data.Length));
    }

    // ── Utility ───────────────────────────────────────────────

    /// <summary>Box-Muller transform for Gaussian random numbers.</summary>
    private static double NextGaussian(Random rng)
    {
        double u1 = 1.0 - rng.NextDouble();
        double u2 = rng.NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
    }

    public override string ToString()
        => $"Tensor({Rows}x{Cols}, len={Length})";
}
