#!/usr/bin/perl
# §8.2 motion types from notes.csv.
# A dyad TRANSITION: a tick t at which at least one voice of a pair attacks a note, while both voices were sounding immediately before t
# (held, or a previous note ending exactly at t) and both sound at t. Every pair of voices in the movement is examined.
# "Moved" has two candidate readings: ATTACK (the voice attacks at t) and PITCH (the voice's pitch changes at t). Under PITCH, a transition
# with no pitch change in either voice (a re-struck dyad) is not counted; both-moved = both pitches change, oblique = exactly one.
# Both-moved classes: contrary (opposite directions); similar (same direction); among similar, PARALLEL under three readings:
#   generic : both intervals a 3rd (3 or 4 semitones mod 12) -> parallel 3rds/10ths; 8 or 9 -> 6ths; 5 -> 4ths; 7 -> 5ths; 0 mod 12 (non-zero) -> 8ves; both 0 -> unison doubling
#   strict12: as generic but the two intervals must be equal mod 12 (M3 -> M3 or M10, never M3 -> m3)
#   exact   : the two intervals must be equal in semitones (M3 -> M3 only; a 3rd to a 10th is not parallel)
use strict; use warnings;
my $res = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub p { sprintf('%.3f%%', 100*shift) }
my (%cnt, %chain, %hid); my ($curf, %v);
sub classes { my ($p1b,$p2b,$p1a,$p2a) = @_; my ($d1,$d2) = ($p1a-$p1b, $p2a-$p2b);
  return ('both-restrike')x3 if $d1 == 0 && $d2 == 0; return ('one-restrike')x3 if $d1 == 0 || $d2 == 0;
  return ('contrary')x3 if ($d1 > 0) != ($d2 > 0);
  my ($ib,$ia) = (abs($p1b-$p2b), abs($p1a-$p2a)); my ($mb,$ma) = ($ib % 12, $ia % 12);
  return ('unison-doubling')x3 if $ib == 0 && $ia == 0;
  my $gen = 'similar'; my $fam = sub { my $m = shift; return $m == 0 ? 'par-8ve' : $m == 7 ? 'par-5th' : $m == 5 ? 'par-4th' : ($m == 3 || $m == 4) ? 'par-3rd' : ($m == 8 || $m == 9) ? 'par-6th' : 'similar' };
  my ($fb,$fa) = ($fam->($mb), $fam->($ma)); $gen = $fb if $fb eq $fa && $fb ne 'similar';
  my $s12 = ($mb == $ma && $fb ne 'similar') ? $fb : 'similar';
  my $ex = ($ib == $ia && $fb ne 'similar') ? $fb : 'similar';
  return ($gen, $s12, $ex); }
sub flush { my $f = shift; return unless $f; my @ranks = sort { $a <=> $b } keys %v; @{$v{$_}} = sort { $a->[0] <=> $b->[0] } @{$v{$_}} for @ranks;
  for my $i (0..$#ranks) { for my $j ($i+1..$#ranks) { my ($A,$B) = ($v{$ranks[$i]}, $v{$ranks[$j]}); my $adj = ($j == $i+1) ? 'adj' : 'non';
    my %t; $t{$_->[0]} = 1 for @$A, @$B; my @ticks = sort { $a <=> $b } keys %t; my ($a,$b) = (0,0);
    my %seq; # chain sequences: "<reading>-all" (every pitch-changing transition, obliques included) and "<reading>-both" (both-moved only)
    for my $t (@ticks) { while ($a < @$A && $A->[$a][1] <= $t) { $a++ } while ($b < @$B && $B->[$b][1] <= $t) { $b++ }
      last if $a >= @$A || $b >= @$B; my $na = $A->[$a]; my $nb = $B->[$b]; next if $na->[0] > $t || $nb->[0] > $t;
      my $attA = $na->[0] == $t; my $attB = $nb->[0] == $t; next unless $attA || $attB;
      my $befA = $attA ? ($a > 0 && $A->[$a-1][1] == $t ? $A->[$a-1] : undef) : $na; my $befB = $attB ? ($b > 0 && $B->[$b-1][1] == $t ? $B->[$b-1] : undef) : $nb;
      next unless $befA && $befB;
      my ($p1b,$p2b,$p1a,$p2a) = ($befA->[2], $befB->[2], $na->[2], $nb->[2]);
      $cnt{"$adj trans"}++; $cnt{"ALL trans"}++;
      my ($gen,$s12,$ex) = classes($p1b,$p2b,$p1a,$p2a);
      if ($attA && $attB) { $cnt{"A both-moved"}++; $cnt{"A gen $gen"}++ } else { $cnt{"A oblique"}++ }
      my $ch = ($p1a != $p1b) + ($p2a != $p2b);
      if ($ch == 2) { $cnt{"P both-moved"}++; $cnt{"P gen $gen"}++; $cnt{"P s12 $s12"}++; $cnt{"P ex $ex"}++;
        push @{$seq{'gen-all'}}, $gen; push @{$seq{'gen-both'}}, $gen; push @{$seq{'s12-all'}}, $s12; push @{$seq{'s12-both'}}, $s12; push @{$seq{'ex-all'}}, $ex; push @{$seq{'ex-both'}}, $ex;
        # hidden perfect intervals: similar motion (not parallel under the given reading) arriving on a perfect interval, with a leap
        my $ma = abs($p1a-$p2a) % 12; my $ia = abs($p1a-$p2a); my $lW = abs($p1a-$p1b) > 2; my $lS = ($p1a > $p2a ? abs($p1a-$p1b) : abs($p2a-$p2b)) > 2;
        for my $rd (['gen',$gen], ['s12',$s12], ['ex',$ex]) { next unless $rd->[1] eq 'similar';
          for my $arr (['P1/P5/P8', ($ma == 0 || $ma == 7)], ['P5/P8 (no unison)', ($ma == 7 || ($ma == 0 && $ia > 0))], ['P5 only', $ma == 7], ['P8 only', ($ma == 0 && $ia > 0)], ['P1/P4/P5/P8', ($ma == 0 || $ma == 5 || $ma == 7)]) { next unless $arr->[1];
            $hid{"$rd->[0] | $arr->[0] | written-upper leaps"}++ if $lW; $hid{"$rd->[0] | $arr->[0] | higher-sounding leaps"}++ if $lS; $hid{"$rd->[0] | $arr->[0] | either leaps"}++ if $lW || abs($p2a-$p2b) > 2; } } }
      elsif ($ch == 1) { $cnt{"P oblique"}++; push @{$seq{$_}}, 'obl' for qw(gen-all s12-all ex-all); } else { $cnt{"P restrike"}++; } }
    for my $lab (keys %seq) { my $run = 0; my $prev = '';
      for my $c (@{$seq{$lab}}, 'END') { if (($c eq 'par-3rd' || $c eq 'par-6th') && ($run == 0 || $c eq $prev)) { $run++; $prev = $c; }
        else { if ($run >= 1) { $chain{$lab}{$run}++ } $run = ($c eq 'par-3rd' || $c eq 'par-6th') ? 1 : 0; $prev = $c; } } } } }
  %v = (); }
open my $N, '<', "$res/notes.csv" or die; my $h = <$N>;
while (<$N>) { chomp; tr/\r//d; next unless length; my @c = split /,/; my ($f,$rank,$on,$du,$pitch) = @c[0,2,4,5,6];
  if (defined $curf && $f ne $curf) { flush($curf) } $curf = $f; push @{$v{$rank}}, [$on, $on+$du, $pitch]; }
flush($curf); close $N;
my $tot = $cnt{"ALL trans"};
printf "transitions (any attack, both voices sounding before and after): %d (adjacent pairs %d, non-adjacent %d)\n", $tot, $cnt{'adj trans'}, $cnt{'non trans'};
printf "\nATTACK reading: oblique %d (%s), both attack %d (%s) of which both-restrike %d, one-restrike %d\n", $cnt{"A oblique"}, p($cnt{"A oblique"}/$tot), $cnt{"A both-moved"}, p($cnt{"A both-moved"}/$tot), $cnt{"A gen both-restrike"}||0, $cnt{"A gen one-restrike"}||0;
my $totP = $tot - ($cnt{"P restrike"}||0); my $bm = $cnt{"P both-moved"};
printf "\nPITCH reading: transitions with a pitch change %d (re-struck dyads excluded: %d); oblique %d = %s; both-moved %d = %s\n", $totP, $cnt{"P restrike"}||0, $cnt{"P oblique"}, p($cnt{"P oblique"}/$totP), $bm, p($bm/$totP);
for my $rd (['gen','generic (3rd->3rd of either size)'], ['s12','strict mod 12 (same interval size, compound allowed)'], ['ex','exact semitones']) { printf "  parallel reading %s:\n", $rd->[1];
  for my $c (qw(contrary similar par-3rd par-6th par-4th par-5th par-8ve unison-doubling)) { my $k = "P $rd->[0] $c"; printf "    %-16s %7d  %s of both-moved\n", $c, $cnt{$k}||0, p(($cnt{$k}||0)/$bm); }
  my $pp = ($cnt{"P $rd->[0] par-5th"}||0) + ($cnt{"P $rd->[0] par-8ve"}||0); printf "    parallel perfect (5th+8ve) %d = %s; per thousand 5ths %.3f, 8ves %.3f\n", $pp, p($pp/$bm), 1000*($cnt{"P $rd->[0] par-5th"}||0)/$bm, 1000*($cnt{"P $rd->[0] par-8ve"}||0)/$bm; }
print "\nhidden perfect intervals (similar motion into a perfect interval with a leap), by parallel reading | arrival set | which voice leaps:\n";
for my $k (sort keys %hid) { printf "  %-60s %d\n", $k, $hid{$k}; }
print "\nchains of parallel 3rds/6ths (length = number of consecutive parallel motions in one voice pair; '-all' = an intervening oblique motion breaks the chain, '-both' = only both-moved motions are in the sequence):\n";
for my $lab (sort keys %chain) { my $hh = $chain{$lab}; my $ge2 = 0; $ge2 += $hh->{$_} for grep { $_ >= 2 } keys %$hh; my $max = (sort { $b <=> $a } keys %$hh)[0]; printf "  %-9s chains>=2: %5d; max %d; by length: %s\n", $lab, $ge2, $max, join(', ', map { "$_ x$hh->{$_}" } sort { $a <=> $b } keys %$hh); }
