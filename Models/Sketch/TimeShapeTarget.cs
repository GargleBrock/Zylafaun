namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// What carries an attribute's time shapes (D456 first amendment, his words
    /// 2026-11-29: "An attribute either has no time shapes at all, or a global time shape
    /// or one or more of its atoms have time shapes. The 3 are mutually exclusive. Options
    /// for applying time shapes are None, Attribute, Atoms"; sixth amendment, his words
    /// 2026-12-15: "Both the attribute and atoms can have a time shape, but if atoms have a
    /// time shape, then the attribute Time shape, if it has one, must have a floating point
    /// domain extent of 0.0 to 1.0 and it necessarily modulates the values of all atoms T
    /// deltas simultaneously"). It is not stored: it is read from what is set
    /// (<see cref="ZyAttribute.TimeShapeTarget"/>), so it can never disagree with the
    /// shapes themselves.
    /// </summary>
    public enum TimeShapeTarget
    {
        /// <summary>No time shape at all: neither the attribute nor any atom has one.</summary>
        None,

        /// <summary>The attribute's own time shape, Constant or Curve, over all of it; no atom has one.</summary>
        Attribute,

        /// <summary>One or more atoms have time shapes of their own; the attribute has none.</summary>
        Atoms,

        /// <summary>
        /// One or more atoms have time shapes of their own, AND the attribute has its own
        /// Curve, from 0.0 at its lane's bottom to 1.0 at its top, which modulates the
        /// values of all the shaped atoms at once (<see cref="ZyAttribute.ModulationAt"/>).
        /// </summary>
        Both,
    }
}
