using Apex.App;
using Apex.Design;

namespace ApexAuth.Core;

// What makes this app ApexAuth, whatever system it runs on.
public static class ApexAuthApp
{
    public static AppIdentity Identity { get; } = new(AccountVault.App, "#7C73FF", "codes", "account");
    public static AppMark Mark { get; } = new LetterMark();

    // A bold "A".
    private sealed class LetterMark : AppMark
    {
        public override string PathData => "F0 M13.1,6.9 L18.9,6.9 L25.8,25.1 L21,25.1 L19.3,20.6 L12.7,20.6 L11,25.1 L6.2,25.1 Z M16,11.8 L18.3,17.8 L13.7,17.8 Z";

        protected override Func<float, float, bool> Shape(float margin, float side)
        {
            float center = margin + side / 2, top = MathF.Round(margin + side * 0.215f), bottom = MathF.Round(margin + side * 0.785f), height = bottom - top;
            float barTop = MathF.Round(top + height * 0.6f), barBottom = barTop + MathF.Max(1, MathF.Round(height * 0.15f));
            float halfTop = side * 0.09f, halfBottom = side * 0.305f, leg = side * 0.148f;

            return (x, y) =>
            {
                if (y < top || y >= bottom) return false;
                var half = halfTop + (halfBottom - halfTop) * (y - top) / height;
                var distance = MathF.Abs(x - center);
                return distance <= half && (distance > half - leg || (y >= barTop && y < barBottom));
            };
        }
    }
}
