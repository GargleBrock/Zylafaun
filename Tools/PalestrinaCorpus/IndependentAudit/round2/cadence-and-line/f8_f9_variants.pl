#!/usr/bin/perl
# Round-2 verifier `cadence-and-line`. Second pass for Findings 8 and 9.
# F8 (top voice, 1,319 voices): more readings of "the movement's highest phrase is
#   its first in 43.7% (median position 0.17)":
#   ceiling = max over ALL the voice's notes, or over its qualifying (>= 4-note) phrases only;
#   "first" = ordinal 0 among all phrases / among qualifying phrases;
#   position = ordinal/(count-1), ordinal/count, the phrase's start tick as a fraction of
#   the voice's onset span, and the first-touch time; medians of each.
#   Also the median of movement_extrema.csv's MaxPos for outer-top rows.
# F9 (all positions, qualifying phrases): sweep of |time - index| > t for t from 0.0005 to 0.005.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub median { my @s = sort { $a <=> $b } @_; return @s % 2 ? $s[$#s/2] : ($s[@s/2-1] + $s[@s/2]) / 2 }
open my $in, '<', "$R/notes.csv" or die; my $h = <$in>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %c; $c{$h[$_]} = $_ for 0..$#h;
my $curKey = ''; my @voice; my %F8; my %P; my %F9; my $F9n = 0; my @thr = (0.0005, 0.001, 0.0015, 0.002, 0.0025, 0.003, 0.0035, 0.004, 0.005);
sub flush {
  return unless @voice;
  my $pos = $voice[0][4];
  my %ph; push @{$ph{$_->[3]}}, $_ for @voice; my @pidx = sort { $a <=> $b } keys %ph;
  my @q = grep { @{$ph{$_}} >= 4 } @pidx;
  # F9
  for my $pi (@q) {
    my @n = @{$ph{$pi}}; my $max = (sort { $b <=> $a } map { $_->[2] } @n)[0];
    my ($fi) = grep { $n[$_][2] == $max } 0..$#n; my $span = $n[-1][0] - $n[0][0];
    my $t = $span ? ($n[$fi][0] - $n[0][0]) / $span : 0; my $i = $fi / (@n - 1); $F9n++;
    for my $th (@thr) { $F9{$th}++ if abs($t - $i) > $th }
    $F9{'rounded 3dp differ by >= 0.002'}++ if abs(sprintf('%.3f',$t) - sprintf('%.3f',$i)) >= 0.0015;
  }
  if ($pos eq 'outer-top') {
    my $vmax = (sort { $b <=> $a } map { $_->[2] } @voice)[0];
    my $qmax = @q ? (sort { $b <=> $a } map { $_->[2] } map { @{$ph{$_}} } @q)[0] : undef;
    my ($vs, $ve) = ($voice[0][0], $voice[-1][0]);
    # ordinal of the first phrase touching the ceiling, four ways
    my ($oA) = grep { grep { $_->[2] == $vmax } @{$ph{$pidx[$_]}} } 0..$#pidx;                 # all phrases, ceiling = voice max
    my ($oQ) = grep { grep { $_->[2] == $vmax } @{$ph{$q[$_]}} } 0..$#q;                          # qualifying phrases, ceiling = voice max
    my ($oQQ) = defined $qmax ? grep { grep { $_->[2] == $qmax } @{$ph{$q[$_]}} } 0..$#q : ();    # qualifying phrases, ceiling = qualifying max
    my ($oAQ) = defined $qmax ? grep { grep { $_->[2] == $qmax } @{$ph{$pidx[$_]}} } 0..$#pidx : (); # all phrases, ceiling = qualifying max
    $F8{n}++;
    $F8{'first: all phrases, voice max'}++ if $oA == 0;
    $F8{'first: qualifying phrases, voice max'}++ if defined $oQ && $oQ == 0;
    $F8{'first: qualifying phrases, qualifying max'}++ if defined $oQQ && $oQQ == 0;
    $F8{'first: all phrases, qualifying max'}++ if defined $oAQ && $oAQ == 0;
    push @{$P{'ordinal/(count-1), all phrases, voice max'}}, @pidx > 1 ? $oA/(@pidx-1) : 0;
    push @{$P{'ordinal/count, all phrases, voice max'}}, $oA/@pidx;
    push @{$P{'ordinal/(count-1), qualifying, voice max'}}, @q > 1 ? $oQ/(@q-1) : 0 if defined $oQ;
    push @{$P{'ordinal/count, qualifying, voice max'}}, $oQ/@q if defined $oQ;
    push @{$P{'ordinal/(count-1), qualifying, qualifying max'}}, @q > 1 ? $oQQ/(@q-1) : 0 if defined $oQQ;
    push @{$P{'ordinal/count, qualifying, qualifying max'}}, $oQQ/@q if defined $oQQ;
    push @{$P{'(ordinal+1)/count, qualifying, voice max'}}, ($oQ+1)/@q if defined $oQ;
    push @{$P{'(ordinal+1)/count, all, voice max'}}, ($oA+1)/@pidx;
    my $startA = $ph{$pidx[$oA]}[0][0]; push @{$P{'start tick of first ceiling phrase / voice span (all)'}}, $ve > $vs ? ($startA-$vs)/($ve-$vs) : 0;
    if (defined $oQ) { my $startQ = $ph{$q[$oQ]}[0][0]; push @{$P{'start tick of first ceiling phrase / voice span (qualifying)'}}, $ve > $vs ? ($startQ-$vs)/($ve-$vs) : 0 }
    my ($ft) = map { $_->[0] } grep { $_->[2] == $vmax } @voice; push @{$P{'first ceiling touch time / voice span'}}, $ve > $vs ? ($ft-$vs)/($ve-$vs) : 0;
    # mean-of-positions too
  }
  @voice = ();
}
while (my $l = <$in>) {
  $l =~ s/\r?\n$//; my @r = split /,/, $l, -1;
  my $k = "$r[$c{File}]|$r[$c{Rank}]";
  if ($k ne $curKey) { flush(); $curKey = $k }
  push @voice, [@r[$c{OnTick},$c{DurTicks},$c{Pitch},$c{PhraseIndex},$c{Position}]];
}
flush(); close $in;
print "== FINDING 8 variants (top voices n = $F8{n}); document: 43.7%, median position 0.17\n";
for my $k (sort grep { /^first/ } keys %F8) { printf "  %-50s %4d = %.2f%%\n", $k, $F8{$k}, 100*$F8{$k}/$F8{n} }
print "  medians of the position of the first ceiling phrase:\n";
printf "  %-62s %.3f   (n %d)\n", $_, median(@{$P{$_}}), scalar @{$P{$_}} for sort keys %P;
# movement_extrema.csv MaxPos
open my $me, '<', "$R/movement_extrema.csv" or die; my $mh = <$me>; $mh =~ s/^\x{EF}\x{BB}\x{BF}//; $mh =~ s/\r?\n$//; my @mh = split /,/, $mh; my %mc; $mc{$mh[$_]} = $_ for 0..$#mh;
my (@mp, @mt, @ptm); my $once = 0; my $single = 0;
while (my $l = <$me>) { $l =~ s/\r?\n$//; my @r = split /,/, $l, -1; next unless $r[$mc{Position}] eq 'outer-top'; push @mp, $r[$mc{MaxPos}]; push @mt, $r[$mc{MaxTouches}]; push @ptm, $r[$mc{PhrasesTouchingMax}]; $once++ if $r[$mc{MaxTouches}] == 1; $single++ if $r[$mc{PhrasesTouchingMax}] == 1 }
close $me;
printf "  movement_extrema.csv (2026-08-19), outer-top: median MaxPos %.3f, median MaxTouches %d, touched once %d, within a single phrase %d\n", median(@mp), median(@mt), $once, $single;
print "\n== FINDING 9 sweep (n = $F9n; document 29,642)\n";
printf "  |time - index| > %-6s : %d\n", $_, $F9{$_} for @thr;
printf "  %s : %d\n", 'rounded 3dp differ by >= 0.002', $F9{'rounded 3dp differ by >= 0.002'};
