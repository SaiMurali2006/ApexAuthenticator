using Apex.App;
using Apex.Design;

namespace ApexPass.Core;

// What makes this app ApexPass, whatever system it runs on.
public static class ApexPassApp
{
    public static AppIdentity Identity { get; } = new(EntryVault.App, "#7C73FF", "passwords", "item");
    public static AppMark Mark { get; } = new LetterMark();

    // A bold "P".
    private sealed class LetterMark : AppMark
    {
        public override string PathData => "F0 M9.2,6.9 L17.4,6.9 A6.3,6.3 0 0 1 17.4,19.5 L13.9,19.5 L13.9,25.1 L9.2,25.1 Z M13.9,11 L17.1,11 A2.2,2.2 0 0 1 17.1,15.4 L13.9,15.4 Z";

        protected override Func<float, float, bool> Shape(float margin, float side)
        {
            float left = MathF.Round(margin + side * 0.2875f), top = MathF.Round(margin + side * 0.215f), bottom = MathF.Round(margin + side * 0.785f);
            float stem = MathF.Max(1, MathF.Round(side * 0.147f)), outer = MathF.Round(side * 0.394f) / 2, inner = outer - MathF.Max(1, MathF.Round(side * 0.128f));
            float bend = left + side * 0.256f, middle = top + outer;

            return (x, y) =>
            {
                if (x < left || y < top || y >= bottom) return false;
                return x < left + stem || (Within(x, y, outer) && !Within(x, y, inner));
            };

            bool Within(float x, float y, float radius) =>
                x <= bend ? MathF.Abs(y - middle) <= radius : (x - bend) * (x - bend) + (y - middle) * (y - middle) <= radius * radius;
        }
    }
}
