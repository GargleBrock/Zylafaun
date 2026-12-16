namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// An attribute's time shape (ruling D456, 2026-11-06, which replaced the ten fixed
    /// glyph shapes of 2026-07-12): how the attribute's value runs across the span it is
    /// applied to. His words: "Its options should be none, constant, and curve." Each value
    /// maps to a small glyph (Views/Controls/BasicCurveShapeGlyphs) drawn on sketch palette
    /// buttons. A sketch saved with one of the retired names reads with no shape.
    /// </summary>
    public enum BasicCurveShape
    {
        /// <summary>The attribute has no time shape: time is not relevant to it. Drawn
        /// as a period, the mark the retired "not relevant" shape used.</summary>
        None,

        /// <summary>The value holds the same across the whole span. Drawn as a straight
        /// line.</summary>
        Constant,

        /// <summary>
        /// The value follows a curve drawn in the function lane
        /// (<see cref="ZyAttribute.TimeCurve"/>); until one is drawn, it is drawn when the
        /// attribute is applied. The curve's height scales into the range each atom
        /// carries (int64Range or doubleRange): the bottom of the lane is the range's low
        /// end, the top its high end. An attribute's own Curve scales into the attribute's
        /// own range in the same way (D533 second amendment); under Both that range is
        /// 0.0 to 1.0 (D456 seventh amendment).
        /// </summary>
        Curve,
    }
}
