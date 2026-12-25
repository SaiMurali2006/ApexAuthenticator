using Apex.App;
using Apex.Design;

namespace ApexAuth.Core;

// What makes this app ApexAuth, whatever system it runs on.
public static class ApexAuthApp
{
    public static AppIdentity Identity { get; } = new(AccountVault.App, "#7C73FF", "codes", "account");
    // A tick: the code is right.
    public static AppMark Mark { get; } = new("M13.05,18.69 L15.03,20.53 L19.08,16.15 C19.55,15.64 20.34,15.61 20.85,16.08 C21.36,16.55 21.39,17.34 20.92,17.85 L16.02,23.15 C15.79,23.39 15.48,23.54 15.15,23.55 C14.81,23.56 14.49,23.44 14.25,23.21 L11.35,20.51 C10.84,20.04 10.81,19.25 11.29,18.75 C11.76,18.24 12.55,18.21 13.05,18.69 Z");
}
