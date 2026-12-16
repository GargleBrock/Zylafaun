#!/usr/bin/perl
# Round-2 verifier `cadence-and-line`. Findings 6, 7, 8, 9 from notes.csv.
# A voice = (File, Rank); a phrase = PhraseIndex within the voice; an interval =
# two consecutive notes of the same phrase, in semitones.
# F6: steps (1-2) up/down; leaps up/down under three definitions (>=3, >=5, >=3 excluding 12).
# F7: top voice (Position outer-top), phrases of >= 4 notes: approach to the FIRST
#     touch of the maximum (phrase-initial / step / leap), also to the LAST touch;
#     departure from the first and from the last touch (step / leap / phrase-final).
#     Minimum: time-position deciles. Everything that could be "18.1%".
# F8: per top voice, the movement ceiling (max pitch of the voice); is the first
#     phrase touching it the voice's first phrase? Position of that phrase, with
#     (a) all phrases and (b) phrases of >= 4 notes as the population; also the
#     time position of the first ceiling touch.
# F9: all positions, phrases >= 4 notes: time position vs note-index position of
#     the peak (first touch); count of phrases where they differ, under several
#     rounding rules and also for the last touch.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
open my $in, '<', "$R/notes.csv" or die; my $h = <$in>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %c; $c{$h[$_]} = $_ for 0..$#h;

my %F6; my %F7; my @F7minpos; my %F8 = (first_all=>0, first_q=>0, n=>0); my (@F8pos_all, @F8pos_q, @F8time, @F8time_mv); my %F9; my $F9n = 0;
my %seen;
my $curKey = ''; my @voice;   # notes of the current voice: [on, dur, pitch, phrase, pos]

sub median { my @s = sort { $a <=> $b } @_; return @s % 2 ? $s[$#s/2] : ($s[@s/2-1] + $s[@s/2]) / 2 }
sub r3 { sprintf '%.3f', shift } sub r2 { sprintf '%.2f', shift }

sub flush_voice {
  return unless @voice;
  my $pos = $voice[0][4];
  # split into phrases
  my %ph; push @{$ph{$_->[3]}}, $_ for @voice;
  my @pidx = sort { $a <=> $b } keys %ph;
  my $vmax = (sort { $b <=> $a } map { $_->[2] } @voice)[0];
  my $firstPhraseTouching; my $firstPhraseTouchingQ; my $qcount = 0; my $qordinal = -1; my $firstTouchTick; my ($vStart, $vEnd) = ($voice[0][0], $voice[-1][0]);
  my $ordinal = -1;
  for my $pi (@pidx) {
    my @n = @{$ph{$pi}}; $ordinal++;
    my $isQ = @n >= 4; $qordinal++ if $isQ;
    # ---- F6: intervals
    for my $i (1..$#n) {
      my $d = $n[$i][2] - $n[$i-1][2]; my $a = abs $d;
      next if $a == 0;
      my $dir = $d > 0 ? 'up' : 'down';
      $F6{"step|$dir"}++ if $a <= 2;
      $F6{"leap>=3|$dir"}++ if $a >= 3;
      $F6{"leap>=5|$dir"}++ if $a >= 5;
      $F6{"leap>=3 not 8ve|$dir"}++ if $a >= 3 && $a != 12;
      $F6{"third|$dir"}++ if $a == 3 || $a == 4;
    }
    # ---- F8 bookkeeping (top voice only)
    if ($pos eq 'outer-top') {
      my $touches = grep { $_->[2] == $vmax } @n;
      if ($touches && !defined $firstPhraseTouching) { $firstPhraseTouching = $ordinal; ($firstTouchTick) = map { $_->[0] } grep { $_->[2] == $vmax } @n }
      if ($touches && $isQ && !defined $firstPhraseTouchingQ) { $firstPhraseTouchingQ = $qordinal }
    }
    next unless $isQ;
    $qcount++;
    # ---- peak geometry
    my $max = (sort { $b <=> $a } map { $_->[2] } @n)[0];
    my $min = (sort { $a <=> $b } map { $_->[2] } @n)[0];
    my ($fi) = grep { $n[$_][2] == $max } 0..$#n;           # first touch index
    my ($li) = grep { $n[$_][2] == $max } reverse 0..$#n;   # last touch index
    my ($fmi) = grep { $n[$_][2] == $min } 0..$#n;
    my ($lmi) = grep { $n[$_][2] == $min } reverse 0..$#n;
    my $span = $n[-1][0] - $n[0][0];
    my $tpos  = $span ? ($n[$fi][0] - $n[0][0]) / $span : 0;
    my $tposL = $span ? ($n[$li][0] - $n[0][0]) / $span : 0;
    my $ipos  = $fi / (@n - 1);
    my $iposL = $li / (@n - 1);
    my $tmin  = $span ? ($n[$fmi][0] - $n[0][0]) / $span : 0;
    # ---- F9 (all positions)
    $F9n++;
    $F9{'exact, first touch'}++ if $tpos != $ipos;
    $F9{'3 decimals, first touch'}++ if r3($tpos) ne r3($ipos);
    $F9{'2 decimals, first touch'}++ if r2($tpos) ne r2($ipos);
    $F9{'exact, last touch'}++ if $tposL != $iposL;
    $F9{'3 decimals, last touch'}++ if r3($tposL) ne r3($iposL);
    $F9{'|diff| > 0.001'}++ if abs($tpos - $ipos) > 0.001;
    $F9{'|diff| > 0.005'}++ if abs($tpos - $ipos) > 0.005;
    $F9{'|diff| > 0.01'}++ if abs($tpos - $ipos) > 0.01;
    $F9{'|diff| >= 0.01'}++ if abs($tpos - $ipos) >= 0.01;
    $F9{'time(first) vs index(last)'}++ if $tpos != $iposL;
    $F9{'3 dec, time(first) vs index(last)'}++ if r3($tpos) ne r3($iposL);
    $F9{'exact, first touch, time span incl. last duration'}++ if (($n[-1][0] + $n[-1][1] - $n[0][0]) ? ($n[$fi][0] - $n[0][0]) / ($n[-1][0] + $n[-1][1] - $n[0][0]) : 0) != $ipos;
    $F9{'exact, first touch, index/n'}++ if $tpos != $fi / @n;
    # ---- F7 (top voice only)
    next unless $pos eq 'outer-top';
    $F7{n}++;
    # approach to the first touch
    if ($fi == 0) { $F7{'approach first: phrase-initial'}++ } else { my $a = abs($n[$fi][2] - $n[$fi-1][2]); $F7{ $a <= 2 ? 'approach first: step' : 'approach first: leap' }++ }
    if ($li == 0) { $F7{'approach last: phrase-initial'}++ } else { my $a = abs($n[$li][2] - $n[$li-1][2]); $F7{ $a == 0 ? 'approach last: repeat' : $a <= 2 ? 'approach last: step' : 'approach last: leap' }++ }
    if ($fi == $#n) { $F7{'depart first: phrase-final'}++ } else { my $a = abs($n[$fi+1][2] - $n[$fi][2]); $F7{ $a == 0 ? 'depart first: repeat' : $a <= 2 ? 'depart first: step' : 'depart first: leap' }++ }
    if ($li == $#n) { $F7{'depart last: phrase-final'}++ } else { my $a = abs($n[$li+1][2] - $n[$li][2]); $F7{ $a <= 2 ? 'depart last: step' : 'depart last: leap' }++ }
    # minimum
    if ($lmi == $#n) { $F7{'min depart last: phrase-final'}++ } else { my $a = abs($n[$lmi+1][2] - $n[$lmi][2]); $F7{ $a <= 2 ? 'min depart last: step' : 'min depart last: leap' }++ }
    if ($fmi == 0) { $F7{'min approach first: phrase-initial'}++ } else { my $a = abs($n[$fmi][2] - $n[$fmi-1][2]); $F7{ $a <= 2 ? 'min approach first: step' : 'min approach first: leap' }++ }
    $F7{'min time pos >= 0.9'}++ if $tmin >= 0.9;
    $F7{'min time pos < 0.1'}++ if $tmin < 0.1;
    $F7{'max time pos < 0.1'}++ if $tpos < 0.1;
    $F7{'max time pos >= 0.9'}++ if $tpos >= 0.9;
    $F7{'max touched once'}++ if $fi == $li;
    push @F7minpos, $tmin;
  }
  if ($pos eq 'outer-top') {
    $F8{n}++;
    $F8{first_all}++ if $firstPhraseTouching == 0;
    $F8{first_q}++ if defined $firstPhraseTouchingQ && $firstPhraseTouchingQ == 0;
    $F8{noQ}++ unless defined $firstPhraseTouchingQ;
    push @F8pos_all, @pidx > 1 ? $firstPhraseTouching / (@pidx - 1) : 0;
    push @F8pos_q, $qcount > 1 ? $firstPhraseTouchingQ / ($qcount - 1) : 0 if defined $firstPhraseTouchingQ;
    push @F8time, ($vEnd > $vStart) ? ($firstTouchTick - $vStart) / ($vEnd - $vStart) : 0;
    $F8{ceiling_in_first_q_phrase_counted_all}++ if defined $firstPhraseTouchingQ && $firstPhraseTouchingQ == 0 && $firstPhraseTouching == 0;
  }
  @voice = ();
}

while (my $l = <$in>) {
  $l =~ s/\r?\n$//; my @r = split /,/, $l, -1;
  my ($file,$rank,$pos,$on,$dur,$pitch,$ph) = @r[$c{File},$c{Rank},$c{Position},$c{OnTick},$c{DurTicks},$c{Pitch},$c{PhraseIndex}];
  my $k = "$file|$rank";
  if ($k ne $curKey) { flush_voice(); die "voice $k not contiguous" if $seen{$k}++; $curKey = $k }
  push @voice, [$on, $dur, $pitch, $ph, $pos];
}
flush_voice(); close $in;

print "== FINDING 6: direction of steps and leaps (within-phrase intervals, all voices)\n";
for my $cls ('step', 'third', 'leap>=3', 'leap>=5', 'leap>=3 not 8ve') { my ($u,$d) = ($F6{"$cls|up"}, $F6{"$cls|down"}); printf "  %-16s up %7d (%.1f%%)  down %7d (%.1f%%)\n", $cls, $u, 100*$u/($u+$d), $d, 100*$d/($u+$d) }

print "\n== FINDING 7: top voice, phrases of >= 4 notes: n = $F7{n}\n";
for my $k (sort grep { $_ ne 'n' } keys %F7) { printf "  %-36s %6d  %5.1f%%\n", $k, $F7{$k}, 100*$F7{$k}/$F7{n} }
printf "  median time position of the minimum (first touch): %.3f\n", median(@F7minpos);

print "\n== FINDING 8: top voices n = $F8{n}\n";
printf "  first phrase touching the ceiling is the voice's FIRST phrase (all phrases):        %d = %.1f%%\n", $F8{first_all}, 100*$F8{first_all}/$F8{n};
printf "  first QUALIFYING phrase touching the ceiling is the first qualifying phrase:        %d = %.1f%%\n", $F8{first_q}, 100*$F8{first_q}/$F8{n};
printf "  voices with no qualifying phrase touching the ceiling: %d\n", $F8{noQ}//0;
printf "  median ordinal position of the first ceiling phrase, among ALL phrases:            %.3f\n", median(@F8pos_all);
printf "  median ordinal position of the first ceiling phrase, among qualifying phrases:     %.3f\n", median(@F8pos_q);
printf "  median TIME position of the first ceiling touch within the voice's onset span:     %.3f\n", median(@F8time);
my @s = sort { $a <=> $b } @F8pos_all; printf "  (all-phrase ordinal position: p25 %.3f, mean %.3f)\n", $s[int(@s/4)], eval { my $t=0; $t+=$_ for @s; $t/@s };

print "\n== FINDING 9: peak time-position vs note-index position, all positions, phrases >= 4 notes: n = $F9n\n";
printf "  %-48s %6d\n", $_, $F9{$_} for sort { $F9{$b} <=> $F9{$a} } keys %F9;
