using WindowsPet.Domain.Enums;

namespace WindowsPet.Renderer;

/// <summary>
/// Manages animation playback: tracks the current state, frame index, and
/// timing, and provides the correct <see cref="SpriteFrame"/> on demand.
/// </summary>
public sealed class AnimationController
{
    private readonly Dictionary<AnimationState, AnimationSequence> _animations;
    private AnimationSequence _current;

    /// <summary>The animation state currently playing.</summary>
    public AnimationState CurrentState => _current.State;

    /// <summary>Zero-based index of the frame being displayed.</summary>
    public int CurrentFrameIndex { get; private set; }

    /// <summary>Elapsed time within the current frame (seconds).</summary>
    public double FrameTimer { get; private set; }

    /// <summary>True when a non-looping animation has finished all frames.</summary>
    public bool IsFinished { get; private set; }

    /// <summary>Full dictionary of loaded animations (read-only access).</summary>
    public IReadOnlyDictionary<AnimationState, AnimationSequence> Animations => _animations;

    public AnimationController()
    {
        _animations = PixelCatSprites.CreateAllAnimations();
        _current = _animations[AnimationState.Idle];
    }

    /// <summary>
    /// Switch to a new animation state. If the requested state is already
    /// playing the call is ignored unless <paramref name="forceRestart"/> is true.
    /// </summary>
    public void SetAnimation(AnimationState state, bool forceRestart = false)
    {
        if (state == _current.State && !forceRestart)
            return;

        if (!_animations.TryGetValue(state, out var seq))
            return; // unknown state – stay on current

        _current = seq;
        CurrentFrameIndex = 0;
        FrameTimer = 0;
        IsFinished = false;
    }

    /// <summary>Returns the sprite frame that should be rendered right now.</summary>
    public SpriteFrame GetCurrentFrame()
    {
        return _current.Frames[CurrentFrameIndex];
    }

    /// <summary>
    /// Returns the current frame optionally flipped for the given facing
    /// direction. Sprites are authored facing right; when
    /// <paramref name="facing"/> is <see cref="FacingDirection.Left"/> the
    /// frame is horizontally mirrored.
    /// </summary>
    public SpriteFrame GetCurrentFrameFlipped(FacingDirection facing)
    {
        var frame = GetCurrentFrame();
        return facing == FacingDirection.Left ? frame.FlipHorizontal() : frame;
    }

    /// <summary>
    /// Advance the animation timer by <paramref name="deltaSeconds"/>.
    /// Automatically advances frames and handles looping / finishing.
    /// </summary>
    public void Update(double deltaSeconds)
    {
        if (IsFinished)
            return;

        FrameTimer += deltaSeconds;

        while (FrameTimer >= _current.FrameDuration)
        {
            FrameTimer -= _current.FrameDuration;
            CurrentFrameIndex++;

            if (CurrentFrameIndex >= _current.Frames.Count)
            {
                if (_current.Loop)
                {
                    CurrentFrameIndex = 0;
                }
                else
                {
                    CurrentFrameIndex = _current.Frames.Count - 1;
                    IsFinished = true;
                    FrameTimer = 0;
                    return;
                }
            }
        }
    }
}
