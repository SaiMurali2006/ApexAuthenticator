using Microsoft.UI.Xaml.Controls;

namespace ApexAuth.Controls;

// Depleting ring; turns to the danger colour at 5 seconds or less. Animated on the compositor, not by a UI-thread timer.
public sealed partial class CountdownRing : UserControl
{
    public void Run(TimeSpan period, double remainingFraction) => throw new NotImplementedException();
    public void Stop() => throw new NotImplementedException();
}
