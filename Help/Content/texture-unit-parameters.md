# Texture Parameters

This dialog sets the parameters of **one texture unit** on the contrapuntal timeline
(opened by double-clicking the unit). Together with the timeline itself, these values
define the named style agent saved in the agent library.

## Idiom

The grammar of legal sound the counterpoint is written in. Modal Counterpoint is the
one idiom built today; further idioms appear here as they are added.

## Dissonance method

The method used to tell which vertical intervals are dissonant. The SimpleLookup
(the default) looks each simultaneous pair up in the style's interval table at the
instant it sounds; the GrammarParser reads the same table and makes a dissonance's
legality depend on voice leading and metric position.

## Free voices

How many free voices sound above and below the given voice. You set these here;
the composition system may override them when it deploys the agent. The absolute
limit is four per side. Each free voice is composed as its own run against the
given voice, in its own register, and the voices are then judged together for
inter-voice obligations (parallels, spacing).

## Rule weights

Every rule of the idiom is a slider, never an on/off switch:

- **0** — the rule is off.
- **1** — the default hardness.
- **100** — effectively a hard rule.

Grayed-out sliders are rules that belong to the full catalogue but are not yet wired
into the idiom; they show the target rule set and have no effect. Rules marked
"(3+ voices)" only apply once more than two voices are in play.

Values you leave at the default are not stored; the unit inherits the agent's
defaults for them.
