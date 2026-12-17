# Span / Span marker

**Kind:** Zylafaun's own term

- A **span** is a half-open region of the piece — from a start position up to but not including an end position — measured in chronons, the program's exact integer metric positions. A span says where in the score a rule, generator, or override applies: a passage, not a number of seconds.
- A **span marker** is the stored form of a region with endpoints: two linked ChronLines, an opening and a closing endpoint sharing a span identifier. The pair shares its content tags; the extent is the distance between the endpoints, each endpoint itself durationless.

**In Zylafaun:** Spans mark regions of a composition, such as an idiom's reach, or a passage edited by hand, which is then kept from regeneration until the edit is cleared. The main window help page describes spans and span markers.

**See also:** Chronon / ChronLine / ChronLevel / ChronOrigin / ChrononSpan

**Sources:** Zylafaun's own vocabulary
