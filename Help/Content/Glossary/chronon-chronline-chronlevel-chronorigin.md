# Chronon / ChronLine / ChronLevel / ChronOrigin / ChrononSpan

**Kind:** Zylafaun's own term

The vocabulary of Zylafaun's time model. The name Chronon is borrowed from physics, where it names a proposed indivisible unit of time.

- Chronon: the program's atomic time unit — a fixed-precision unsigned integer. All positions and durations are counted on this grid; the number of chronons per whole note is fixed at the document level.
- ChrononSpan: an extent measured in chronons — a length of time on the grid.
- ChronLine: a distinguished instant on the chronon axis, a vertical cut across the timeline. It is the general positional-division primitive: a barline is the special case of a metric ChronLine at measure level, a marker is a ChronLine carrying content, and a span is two linked ChronLines. A ChronLine is neutral in itself; what it means is carried by its tags.
- ChronLevel: a ChronLine's rank in the division hierarchy — Fine (sub-measure, beat level), Measure (the barline level), or Coarse (phrase, section, hypermeasure).
- ChronOrigin: how a ChronLine came to exist — Authored (hand-placed or imported, stable across meter changes, hand-editable) or Derived (regenerated from a meter, replaced when the meter changes).

**In Zylafaun:** This is the foundation of the whole time model: the piano roll, the playback machinery, the event properties, and the marker lanes all measure in chronons, and every barline, marker, and span in a channel's event stream is a ChronLine with a level and an origin.

**See also:** Bar / Barline, Span / Span marker, Tempo / BPM / Tempo Map

**Sources:** Zylafaun's own vocabulary
