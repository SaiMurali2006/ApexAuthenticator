namespace ApexPass.Core;

public sealed record GeneratorOptions
{
    public bool Words { get; init; }

    public int Length { get; init; } = 20;
    public bool Capitals { get; init; } = true;
    public bool Digits { get; init; } = true;
    public bool Symbols { get; init; } = true;
    // Leaves out characters that look alike, such as l, I, 1, O and 0.
    public bool EasyToRead { get; init; }

    public int WordCount { get; init; } = 6;
    public string Separator { get; init; } = "-";
    public bool CapitaliseWords { get; init; } = true;
    public bool AddDigit { get; init; } = true;
}

public static class PasswordGenerator
{
    public const int MinLength = 8, MaxLength = 64, MinWords = 4, MaxWords = 12;

    public static string Create(GeneratorOptions options) => throw new NotImplementedException();

    // How hard the result is to guess, from the number of possible results.
    public static double Bits(GeneratorOptions options) => throw new NotImplementedException();
}
