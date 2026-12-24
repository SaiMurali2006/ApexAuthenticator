namespace Apex.UI;

// One line of a card's menu.
public sealed record ItemAction(string Text, string Glyph, Action Run, bool Destructive = false, bool StartsGroup = false);
