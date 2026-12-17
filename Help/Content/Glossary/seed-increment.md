# Seed increment

**Kind:** Zylafaun's own term

A seed increment is one count added to a piece's seed when the counterpoint agent cannot finish the piece. The music before the phrase where it failed is kept as it was, and the rest is generated again with the seed incremented by one. If the piece fails again in a later phrase, the music before that later phrase is kept and the seed is incremented again; if it fails in the same phrase, the seed is incremented again and the rest is generated again from the same place.

A piece's seed may be incremented eight times. The first four increments draw only the notes anew: the plan of the piece stays as it was first drawn (the tones each cadence asks for, where the points of imitation enter, the bridges and rests between phrases). The last four increments draw that plan anew as well. The chant and its division into phrases are never drawn anew. The same seed always gives the same piece. A piece stopped because its computing time ran out is not tried again this way.

When the eight increments are spent and the piece is still not finished, the piece is generated again from its first state with the lowest voice coming to the last chord from the fifth above the final. If that fails too, the piece is reported as not finished and the music generated so far is shown in the piano roll.

**In Zylafaun:** No window sets it. The Inspector log holds one line for each increment, beginning "Seed increment", with the bar where the search laboured and the bar before which the music was kept, and a line when the piece is finished after increments.

**See also:** Cadence / Cadential / Cadence Pattern / Cadential turn, Imitation / Point of imitation / Subject (fugal/imitative), Last-close procedure / LowestVoiceFirst / MajorThirdFirst

**Sources:** Zylafaun's own vocabulary; counts from Zylafaun's own measurement
