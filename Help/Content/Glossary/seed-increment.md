# Seed increment

**Kind:** Zylafaun's own term

A seed increment is one count added to a piece's seed when the counterpoint agent's search cannot finish the piece. The agent marks the phrase where the search most often found no note it could write. It keeps the music before that phrase exactly as it was written, and writes the rest again with the seed incremented by one. With the incremented seed the search chooses other notes wherever its choices are weighed. If the piece fails again in a later phrase, the music before that later phrase is kept and the seed is incremented again. If it fails in the same phrase, the seed is incremented again and the rest is written again from the same place.

A piece's seed may be incremented eight times. The first four increments draw only the notes anew: the plan of the piece stays as it was first drawn (the tones each cadence asks for, where the points of imitation enter, the bridges and rests between phrases). The last four increments draw that plan anew as well. The chant and its division into phrases are never drawn anew.

The increments are not recorded anywhere, and they do not need to be. The same seed always fails in the same place, and each increment is worked out from the seed and the increment's number alone, so the same seed always gives the same piece. A search that was stopped by its computing-time allowance does not increment the seed, because on another machine that stop would fall in another place.

When the eight increments are spent and the piece is still not finished, the piece is written again from its first state with the older means: for the last close, the lowest voice coming from the fifth above the final. If that fails too, the piece is reported as not finished and the music written so far is shown in the piano roll.

Measured on 72 seeds in each of the four modes Dorian, Phrygian, Lydian and Mixolydian, the increments finished 271 of 288 pieces where 252 were finished before them. Most of the pieces they finished needed one increment.

**In Zylafaun:** No window sets it. The Inspector log holds one line for each increment, beginning "Seed increment", with the bar where the search laboured and the bar before which the music was kept, and a line when the piece is finished after increments.

**See also:** Cadence / Cadential / Cadence Pattern / Cadential turn, Imitation / Point of imitation / Subject (fugal/imitative), Last-close procedure / LowestVoiceFirst / MajorThirdFirst

**Sources:** Zylafaun's own vocabulary; counts from Zylafaun's own measurement
