namespace Zylafaun.Models.Resources
{
    /// <summary>
    /// Authoritative resource types referenced by surface spans.
    /// </summary>
    public enum ResourceKind
    {
        Foundation = 0,     // Foundation-level resources (modes, tonics, global context)
        Structural = 1,     // Structural-level resources (phrases, sections, cadences)
        Motif = 2,
        Progression = 3,
        Cadence = 4,
        Role = 5,
        TempoAbstraction = 6,
        Melody = 7,
        MetricalProfile = 8
    }
}