using Apex.App;
using Apex.Design;

namespace ApexPass.Core;

// What makes this app ApexPass, whatever system it runs on.
public static class ApexPassApp
{
    public static AppIdentity Identity { get; } = new(EntryVault.App, "#7C73FF", "passwords", "item");
    // A keyhole: what is inside is locked away.
    public static AppMark Mark { get; } = new("M17.46,19.68 L17.95,22.85 C17.97,22.94 17.94,23.03 17.88,23.1 C17.83,23.16 17.74,23.2 17.66,23.2 L14.34,23.2 C14.26,23.2 14.17,23.16 14.12,23.1 C14.06,23.03 14.03,22.94 14.05,22.85 L14.54,19.68 C13.79,19.06 13.51,18.04 13.83,17.13 C14.16,16.21 15.03,15.6 16,15.6 C16.97,15.6 17.84,16.21 18.17,17.13 C18.49,18.04 18.21,19.06 17.46,19.68 Z");
}
