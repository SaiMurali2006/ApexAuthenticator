using Microsoft.UI.Xaml;

namespace ApexAuth.Motion;

// Composition-only animations. Every method is a no-op (end state applied) when Windows animations are off.
public static class Springs
{
    public static bool Enabled => throw new NotImplementedException();
    // Fade + rise + spring to rest. delay staggers lists.
    public static void Enter(UIElement element, float fromY = 14, float fromScale = 1f, TimeSpan delay = default) => throw new NotImplementedException();
    public static Task ExitAsync(UIElement element, float toY = 8) => throw new NotImplementedException();
    // Attach once: squish on press, bouncy release; optional hover lift.
    public static void AttachPress(UIElement element, float pressedScale = 0.94f, float hoverLift = 0f) => throw new NotImplementedException();
    public static void Pulse(UIElement element) => throw new NotImplementedException();
    public static void Shake(UIElement element) => throw new NotImplementedException();
}
