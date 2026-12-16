# Search Replay

The counterpoint agents' search, replayed in the piano roll.

When an Audit in the Counterpoint Agent Studio composes **two or more free voices** in one-to-one writing, the joint voice search engine writes them by search: at each onset it lists the pitches the rules allow, places the best surviving candidate, and — where a later onset finds no allowed pitch — backtracks, removing placed notes and trying different ones. Search Replay records that work while the Audit runs and plays it back here at any speed, forward or backward. Nothing musical is different for having been recorded: the recording only observes, and the audited piece is identical with or without it.

## What the picture shows

- The finished piece dims, and the **given** voices — the cantus firmus, and the drone where the texture carries one — stay at full strength: they are the material the search worked against.
- Notes appear one at a time in their voices' channel colors as the search places them, and disappear again wherever the search backtracked.
- Where a whole construction attempt failed, an entire voice (or the outer pair) dissolves and is rebuilt from the beginning — the engine's automatic outer-voice rebuild: after a failed linear attempt the outer voices are written again together, interleaved, and the replay shows each attempt in full.
- The outlined column is the onset currently being decided.
- The short dashes inside that column are pitches the engine considered there and refused: **gray** = wrong side of the cantus (the texture placed this voice strictly above or strictly below it); **red** = the pair grammar refused it (an illegal dissonance against another sounding voice); **purple** = an obligation restricted this onset (a promised down-step resolution left only two allowed pitches, or conflicted); **orange** = the whole-sonority tension test refused it, or (in florid writing) the melodic vocabulary did — a tritone, a seventh, or a move beyond the octave from the voice's own previous note is refused outright.
- The dashed **amber** vertical line is the backtracking floor: under the agent's SeamBacktrackingLimit, the search may not unwind to any point earlier than this.

## The transport

The transport strip is the topmost lane of the piano roll, above the measure-number lane. One press of a step button is always **one visible change** — one note appears, or one note disappears. The **Left and Right arrow keys** do exactly what the ◀ and ▶ buttons do, wherever you are in the window. Play runs the changes at the Speed setting: from a quarter step per second (one change every four seconds) up to 12 steps per second, adjustable in quarter-step increments; the first change is applied the moment Play is pressed, and pressing Play at the very end starts the replay over from the beginning. The Position slider scrubs to any step, backward included, exactly.

Every move of the replay cursor — a step button, an arrow key, a play step, or a scrub — **sounds all the voices standing at the current onset**: the given voices' notes sounding at that time together with the provisionally placed notes. While the replay moves, the view **follows the working point**: whenever the column being decided drifts out of the middle of the visible area, the roll scrolls to bring it back — sideways for time, up and down for the pitch being written.

## The readout window

The step-by-step readout appears in its own small window — the **Search Replay Readout**, a modeless DialogLite with a light gray background and black text — which opens when a replay loads and can be dragged anywhere. It names the search phase (voices are written in order: the topmost voice first, then the bottommost, then the inner voices together), the voice being written, the step number, how many notes stand placed, and the current phrase's summed tension. At the last step it also says how the run ended — solved, or a dead end with its cause. Closing the readout window only hides the text; the replay itself keeps running. It opens again with the next replay.

## When no replay appears

- A single-free-voice or florid audit composes through a different path that Search Replay does not cover; after such an Audit the Inspector's SearchReplay line says so.
- Closing the replay discards it — run Audit again for a new one.
- Replays are never saved into audit records. A stored audit can still be given a fresh replay in a later build, because re-deploying its embedded agent with its seed reproduces the search exactly.
