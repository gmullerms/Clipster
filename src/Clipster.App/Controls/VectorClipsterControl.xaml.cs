using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using Clipster.Core.Models;

namespace Clipster.App.Controls;

public partial class VectorClipsterControl : UserControl
{
    private Storyboard? _currentStoryboard;
    private AnimationState _currentState = AnimationState.Idle;

    public event EventHandler? AnimationCompleted;

    public VectorClipsterControl()
    {
        InitializeComponent();
        Loaded += (_, _) => PlayState(AnimationState.Idle);
    }

    public void PlayState(AnimationState state)
    {
        _currentState = state;
        _currentStoryboard?.Stop(this);
        ResetTransforms();

        var storyboardKey = state switch
        {
            AnimationState.Idle => "IdleAnimation",
            AnimationState.Thinking => "ThinkingAnimation",
            AnimationState.Greeting => "GreetingAnimation",
            AnimationState.Talking => "TalkingAnimation",
            AnimationState.Pointing => "PointingAnimation",
            AnimationState.Confused => "ConfusedAnimation",
            AnimationState.Celebrating => "CelebratingAnimation",
            AnimationState.Looking => "LookingAnimation",
            _ => "IdleAnimation"
        };

        if (Resources[storyboardKey] is Storyboard sb)
        {
            _currentStoryboard = sb;

            // For one-shot animations, listen for completion
            if (state != AnimationState.Idle && state != AnimationState.Thinking && state != AnimationState.Looking)
            {
                EventHandler? handler = null;
                handler = (_, _) =>
                {
                    sb.Completed -= handler;
                    AnimationCompleted?.Invoke(this, EventArgs.Empty);
                };
                sb.Completed += handler;
            }

            sb.Begin(this, true);
        }
    }

    public void SetEyeOffset(double offsetX, double offsetY)
    {
        if (_currentState != AnimationState.Idle) return;
        LeftPupilPos.X = offsetX;
        LeftPupilPos.Y = offsetY;
        RightPupilPos.X = offsetX;
        RightPupilPos.Y = offsetY;
    }

    public void StopAnimation()
    {
        _currentStoryboard?.Stop(this);
        ResetTransforms();
    }

    private void OnCharacterMouseEnter(object sender, MouseEventArgs e)
    {
        if (Resources["HoverEnterAnimation"] is Storyboard sb)
            sb.Begin(this, true);
    }

    private void OnCharacterMouseLeave(object sender, MouseEventArgs e)
    {
        if (Resources["HoverLeaveAnimation"] is Storyboard sb)
            sb.Begin(this, true);
    }

    private void ResetTransforms()
    {
        BodyPos.X = 0;
        BodyPos.Y = 0;
        BodyRotation.Angle = 0;
        BodyScale.ScaleX = 1;
        BodyScale.ScaleY = 1;
        LeftPupilPos.X = 0;
        LeftPupilPos.Y = 0;
        RightPupilPos.X = 0;
        RightPupilPos.Y = 0;
        LeftEyeScale.ScaleY = 1;
        RightEyeScale.ScaleY = 1;
        LeftArmRotation.Angle = 0;
        RightArmRotation.Angle = 0;
        LeftBrowPos.Y = 0;
        RightBrowPos.Y = 0;
        MouthScale.ScaleX = 1;
        MouthScale.ScaleY = 0.55;
        Shadow.Opacity = 0.28;
        AmbientAura.Opacity = 0.5;
        Sparkle1.Opacity = 0;
        Sparkle2.Opacity = 0;
        Sparkle3.Opacity = 0;
        Sparkle4.Opacity = 0;
    }
}
