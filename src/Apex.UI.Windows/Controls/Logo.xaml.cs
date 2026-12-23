using Apex.Design;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;

namespace Apex.UI;

// The app's mark as sharp vector art. Looks the same as the icon that AppMark draws.
public sealed partial class Logo : UserControl
{
    public Logo() => InitializeComponent();

    public AppMark Mark { set => Shape.Data = (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), value.PathData); }
}
