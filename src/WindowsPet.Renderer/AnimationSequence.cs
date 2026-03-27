using WindowsPet.Domain.Enums;

namespace WindowsPet.Renderer;

/// <summary>
/// A sequence of sprite frames that form an animation for a given state.
/// </summary>
public sealed class AnimationSequence
{
    /// <summary>The animation state this sequence represents.</summary>
    public AnimationState State { get; }

    /// <summary>Ordered list of frames in the animation.</summary>
    public List<SpriteFrame> Frames { get; }

    /// <summary>Duration of each frame in seconds.</summary>
    public double FrameDuration { get; }

    /// <summary>Whether the animation loops continuously.</summary>
    public bool Loop { get; }

    public AnimationSequence(AnimationState state, List<SpriteFrame> frames, double frameDuration, bool loop)
    {
        State = state;
        Frames = frames ?? throw new ArgumentNullException(nameof(frames));
        FrameDuration = frameDuration;
        Loop = loop;
    }
}
