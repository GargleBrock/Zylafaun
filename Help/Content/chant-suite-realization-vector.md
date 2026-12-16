# Realization Vector

One slider deciding how the suite's words are made, between two ends:

- **Stochastic** — each word made by the **Profile** or the **Walker**, as the
  Profile / Walker button in the Mode & Mode Framework lane says.
- **Centonization** — each word drawn whole from the **word store**: real chant
  words of the mode, cut loose from the corpus, chosen by their place in the
  phrase (an opening word, an interior word, a mid-phrase close, the chant's
  last word).

In between, the slider sets the share of words drawn from the store; the line
under it reads both shares, for example "Stochastic 50% · Centonization 50%".
A new suite starts in the middle.

**The word store.** Each stored word keeps only its notes, its syllable
grouping, one of the four places above and its mode — never the chant it came
from or its neighbours — and identical words are kept once with a count. A word
that is a quarter or more of its chant's notes is not stored. The rhythm style
times a stored word exactly as it times a made one. A recitation word is drawn
from the stored words that recite on the mode's reciting tone, a melismatic one
from words with a long melisma, and so on.

**How a stored word follows the note before it.** Inside a phrase, the move from
the previous word's last note to the stored word's first note is drawn first, as
often as real chant makes that move across a word join after the same move
before it: after a third down, for example, the next word starts a third up about
one time in four. A stored word starting with that move is then drawn. Words made
by the Profile or the Walker follow the note before them the same way.

**When the store has nothing to give.** The word is made as at the Stochastic
end when its kind has no stored counterpart (a verse, a Cauda, a Preparatio and
the like), when its mode holds few stored closes (fewer than 30 different words
of that place — modes 4, 5 and 6 at the chant's last word, mode 6 at a
mid-phrase close; there the cadence cells close the phrase), or when no stored
word starts within a fifth of the note before it without making a tritone with it.

**Corpus Fitting**, the third corner of the old triangle, is retired and gone
from the program.

**The same slider elsewhere.** The Chant Unit, Phrase and Word Editor dialogs
carry the same slider. Once one is set it overrides this one for its own words:
a word's slider wins over its phrase's, a phrase's over its unit's, a unit's
over the suite's.

OK lands the value; it takes effect at the next Generate and is kept in the
recipe on Save Asset.
