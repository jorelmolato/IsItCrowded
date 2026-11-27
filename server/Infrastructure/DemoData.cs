using IsItCrowded.Domain;

namespace IsItCrowded.Infrastructure;

internal static class DemoData
{
    public static readonly Place[] Places =
    [
        new("demo-solenad", "Solenad", "Nuvali, Santa Rosa, Laguna", "Shopping & dining", "Demo"),
        new("demo-lakeside", "Nuvali Lakeside", "Nuvali, Santa Rosa, Laguna", "Outdoors", "Demo"),
        new("demo-republ1c", "Republ1c Wakepark", "Nuvali, Calamba, Laguna", "Activities", "Demo"),
        new("demo-monochrome", "The Monochrome", "Nuvali, Santa Rosa, Laguna", "Events", "Demo")
    ];
}
