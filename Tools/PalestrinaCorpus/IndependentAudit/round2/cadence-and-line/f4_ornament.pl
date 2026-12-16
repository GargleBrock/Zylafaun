#!/usr/bin/perl
# Round-2 verifier `cadence-and-line`. Finding 4: "Ornamented with the
# lower-neighbor pair (-1, -3, -1 relative to the final) and its variants: ~13%".
# Groups the Ornament figures of the 9,806 completed suspension cadences under
# several readings of "variant" and prints each share; also the 14-commonest cover.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
open my $in, '<', "$R/cadences.csv" or die; my $h = <$in>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %c; $c{$h[$_]} = $_ for 0..$#h;
my %orn; my $N = 0;
while (my $l = <$in>) { $l =~ s/\r?\n$//; my @r = split /,/, $l, -1; next unless $r[$c{Evaded}] eq 'False' && $r[$c{Susp}] ne 'None'; $orn{$r[$c{Ornament}]}++; $N++ }
close $in;
my %g;
for my $o (keys %orn) {
  my @p = map { (split /:/)[0] } split / /, $o;      # pitch offsets relative to the final
  my $n = $orn{$o};
  my $plain = (@p == 1 && ($p[0] == -1 || $p[0] == -2) && ($o eq '-1:4' || $o eq '-2:4'));
  my $single = (@p == 1);
  $g{'plain -1:4 / -2:4'} += $n if $plain;
  $g{'single-note figure, any length'} += $n if $single;
  $g{'not plain (everything but -1:4 / -2:4)'} += $n unless $plain;
  $g{'multi-note figure (2+ notes)'} += $n unless $single;
  # strict lower-neighbour pair: exactly three notes, (x, x-2, x), x a step below
  $g{'strict 3-note (x, x-2, x), x in {-1,-2}'} += $n if @p == 3 && ($p[0] == -1 || $p[0] == -2) && $p[1] == $p[0]-2 && $p[2] == $p[0];
  # loose 3-note: (step below, third below, step below)
  $g{'loose 3-note (step, third, step below)'} += $n if @p == 3 && $p[0] >= -2 && $p[0] <= -1 && $p[1] >= -4 && $p[1] <= -3 && $p[2] >= -2 && $p[2] <= -1;
  # exact (-1,-3,-1) only, any durations
  $g{'exactly (-1,-3,-1), any durations'} += $n if @p == 3 && $p[0] == -1 && $p[1] == -3 && $p[2] == -1;
  # contains the sub-sequence (step below, third below, step below) anywhere
  my $has = 0; for my $i (0..$#p-2) { $has = 1 if $p[$i] >= -2 && $p[$i] <= -1 && $p[$i+1] >= -4 && $p[$i+1] <= -3 && $p[$i+2] >= -2 && $p[$i+2] <= -1 }
  $g{'contains (step, third, step below) anywhere'} += $n if $has;
  # any figure that dips to the third below (-3 or -4) at some point
  $g{'any figure visiting -3 or -4'} += $n if grep { $_ == -3 || $_ == -4 } @p;
}
printf "N = %d completed suspension cadences, %d distinct figures\n\n", $N, scalar keys %orn;
printf "%-48s %6d  %6.2f%%\n", $_, $g{$_}, 100*$g{$_}/$N for sort { $g{$b} <=> $g{$a} } keys %g;
my @top = sort { $orn{$b} <=> $orn{$a} } keys %orn; my $cum = 0;
print "\ncumulative cover of the commonest figures:\n";
for my $i (0..19) { $cum += $orn{$top[$i]}; printf "  %2d  %-28s %5d  cum %5d = %.2f%%\n", $i+1, $top[$i], $orn{$top[$i]}, $cum, 100*$cum/$N }
