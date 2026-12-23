using Microsoft.UI.Xaml;

namespace ApexAuth.Motion;

// Lets a control style ask for the press spring: <Setter Property="motion:Bounce.Press" Value="0.95"/>
public static class Bounce
{
    public static readonly DependencyProperty PressProperty =
        DependencyProperty.RegisterAttached("Press", typeof(double), typeof(Bounce), new PropertyMetadata(1.0, OnPressChanged));

    public static double GetPress(DependencyObject element) => (double)element.GetValue(PressProperty);
    public static void SetPress(DependencyObject element, double value) => element.SetValue(PressProperty, value);

    private static void OnPressChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        Springs.AttachPress((UIElement)d, (float)(double)e.NewValue);
}
