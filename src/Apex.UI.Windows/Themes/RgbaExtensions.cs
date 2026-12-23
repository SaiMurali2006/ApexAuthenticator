using Apex.Design;
using Windows.UI;

namespace Apex.UI;

public static class RgbaExtensions
{
    public static Color ToColor(this Rgba color) => Color.FromArgb(color.A, color.R, color.G, color.B);
}
