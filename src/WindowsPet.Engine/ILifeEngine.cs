using WindowsPet.Domain.Enums;
using WindowsPet.Domain.Models;
using WindowsPet.Engine.Systems;

namespace WindowsPet.Engine;

public interface ILifeEngine
{
    event Action<PetState>? StateChanged;
    event Action<string>? Utterance;
    event Action<SoulIntent>? SoulIntentChanged;

    /// <summary>Fired when the soul generates a dialogue reply.</summary>
    event Action<string>? DialogueReply;

    PetState CurrentState { get; }
    PetDNA DNA { get; }
    List<MemoryItem> Memories { get; }
    SoulCore? Soul { get; }
    bool IsRunning { get; }
    bool IsInDeepSleep { get; }

    void Start();
    void Stop();
    void Tick();
    void Feed();
    void Pet();
    void Call();
    void Play();
    void Talk(string? userText = null);
    void Scare();
    void ReturnToNest();
    void EnterDeepSleep();
    void WakeFromDeepSleep();
    void SetUserMode(UserMode mode);
    void NotifyMousePosition(double mouseX, double mouseY);
    void SetLlmModulation(LlmModulation modulation);
    PetGoal? GetCurrentGoal();

    // ── Dialogue ──────────────────────────────────────────────

    /// <summary>Send a dialogue message to the creature. Returns the reply.</summary>
    string SendDialogue(string userText);

    /// <summary>Send a dialogue message to the creature (async, supports LLM). Returns the reply.</summary>
    Task<string> SendDialogueAsync(string userText);

    // ── Teaching ──────────────────────────────────────────────

    /// <summary>Teach the creature a question-answer pair.</summary>
    void Teach(string question, string answer, string? styleHint = null);

    /// <summary>Correct a reply: provide question, current reply, and target reply.</summary>
    void TeachReply(string question, string currentReply, string targetReply, string? styleHint = null);

    /// <summary>Mark the last reply as good (reinforces the pattern).</summary>
    void ApproveLastReply();

    /// <summary>Import knowledge from text content. Returns number of entries created.</summary>
    int ImportKnowledge(string content, string? topic = null);
}
