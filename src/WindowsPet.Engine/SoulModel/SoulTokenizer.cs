using System.Text;

namespace WindowsPet.Engine.SoulModel;

/// <summary>
/// UTF-8 byte-level tokenizer for the soul's language model.
///
/// Maps every byte (0x00-0xFF) to token IDs 5-260.
/// Special tokens: PAD(0), BOS(1), EOS(2), SEP(3), STATE(4).
///
/// The creature's vocabulary is raw bytes, not characters.
/// This means it can learn ANY text — Chinese, emoji, names,
/// emotions, and its own unique expressions — without loss.
///
/// UTF-8 encoding means a Chinese character becomes 3 bytes (3 tokens),
/// ASCII stays 1 byte (1 token). The model learns byte-level patterns.
/// </summary>
public class SoulTokenizer
{
    /// <summary>Encode a string into UTF-8 byte token IDs.</summary>
    public int[] Encode(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return Array.Empty<int>();

        byte[] bytes;
        try
        {
            bytes = Encoding.UTF8.GetBytes(text);
        }
        catch
        {
            return Array.Empty<int>();
        }

        var tokens = new int[bytes.Length];
        for (int i = 0; i < bytes.Length; i++)
            tokens[i] = bytes[i] + SoulModelConfig.FirstByteToken;

        return tokens;
    }

    /// <summary>Decode token IDs back to a UTF-8 string.</summary>
    public string Decode(int[]? tokens)
    {
        if (tokens == null || tokens.Length == 0)
            return string.Empty;

        var bytes = new List<byte>(tokens.Length);
        foreach (int t in tokens)
        {
            int byteVal = t - SoulModelConfig.FirstByteToken;
            if (byteVal >= 0 && byteVal <= 255)
                bytes.Add((byte)byteVal);
            // Special tokens (0-4) are silently skipped
        }

        if (bytes.Count == 0)
            return string.Empty;

        try
        {
            return Encoding.UTF8.GetString(bytes.ToArray());
        }
        catch
        {
            // If we somehow have invalid UTF-8 bytes, fall back to Latin1
            try { return Encoding.Latin1.GetString(bytes.ToArray()); }
            catch { return string.Empty; }
        }
    }

    /// <summary>Whether a token ID represents a byte (not a special token).</summary>
    public bool IsByteToken(int token)
        => token >= SoulModelConfig.FirstByteToken && token < SoulModelConfig.VocabSize;

    /// <summary>Whether a token ID is valid (special or byte).</summary>
    public bool IsValidToken(int token)
        => token >= 0 && token < SoulModelConfig.VocabSize;

    /// <summary>
    /// Prepare a dialogue training sequence:
    /// [BOS] [STATE] context_tokens [SEP] response_tokens [EOS]
    ///
    /// Returns empty array if both context and response encode to nothing.
    /// Truncates safely to fit within maxLen (default: BlockSize).
    /// </summary>
    public int[] PrepareDialogueSequence(string? context, string? response, int maxLen = -1)
    {
        if (maxLen < 0) maxLen = SoulModelConfig.BlockSize;

        var ctxTokens = Encode(context);
        var respTokens = Encode(response);

        // If both encode to nothing, return minimal valid sequence
        if (ctxTokens.Length == 0 && respTokens.Length == 0)
            return new[] { SoulModelConfig.BOS, SoulModelConfig.STATE,
                          SoulModelConfig.SEP, SoulModelConfig.EOS };

        // Reserve space for special tokens: BOS + STATE + SEP + EOS = 4
        int available = maxLen - 4;
        if (available <= 0)
            return new[] { SoulModelConfig.BOS, SoulModelConfig.STATE,
                          SoulModelConfig.SEP, SoulModelConfig.EOS };

        // Truncate context first (keep more response for training)
        int ctxLen = Math.Min(ctxTokens.Length, Math.Max(1, available / 2));
        int respLen = Math.Min(respTokens.Length, available - ctxLen);

        var seq = new List<int>(ctxLen + respLen + 4);
        seq.Add(SoulModelConfig.BOS);
        seq.Add(SoulModelConfig.STATE);
        for (int i = ctxTokens.Length - ctxLen; i < ctxTokens.Length; i++)
            seq.Add(ctxTokens[i]);
        seq.Add(SoulModelConfig.SEP);
        for (int i = 0; i < respLen; i++)
            seq.Add(respTokens[i]);
        seq.Add(SoulModelConfig.EOS);

        return seq.ToArray();
    }

    /// <summary>
    /// Prepare a context-only sequence for inference:
    /// [BOS] [STATE] context_tokens [SEP]
    /// The model will generate response tokens autoregressively.
    ///
    /// Always returns at least [BOS, STATE, SEP] even for empty input.
    /// </summary>
    public int[] PrepareInferencePrefix(string? context, int maxLen = -1)
    {
        if (maxLen < 0) maxLen = SoulModelConfig.BlockSize / 2;

        var ctxTokens = Encode(context);
        int ctxLen = Math.Min(ctxTokens.Length, Math.Max(0, maxLen - 3));

        var seq = new List<int>(ctxLen + 3);
        seq.Add(SoulModelConfig.BOS);
        seq.Add(SoulModelConfig.STATE);
        for (int i = Math.Max(0, ctxTokens.Length - ctxLen); i < ctxTokens.Length; i++)
            seq.Add(ctxTokens[i]);
        seq.Add(SoulModelConfig.SEP);

        return seq.ToArray();
    }
}
