# cells.pl — print the cells of my_duration_mix.csv that the findings turn on, beside the printed table.
use strict; use warnings;
require "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/position-in-span/common.pl";
our ($OUT);
my %m; open(my $fh, '<', "$OUT/my_duration_mix.csv") or die; my $h = <$fh>;
while (<$fh>) { s/\r?\n$//; my @f = split /,/; $m{join '|', @f[0..5]} = [ @f[6..$#f] ] } close $fh;
# printed table 1 (document lines 1370-1383)
my %printed = ('decile|0' => [47535,38.8,43.9,16.2,1.0,3.05], 'decile|1' => [55505,28.9,49.9,20.1,1.1,2.60], 'decile|2' => [60091,29.2,49.7,19.9,1.2,2.63],
 'decile|3' => [61778,27.6,49.9,21.2,1.2,2.57], 'decile|4' => [53586,28.1,46.8,23.6,1.6,2.55], 'decile|5' => [74195,28.1,50.2,20.6,1.1,2.59], 'decile|6' => [66493,28.6,48.3,21.7,1.4,2.60],
 'decile|7' => [66784,27.5,48.2,23.0,1.3,2.54], 'decile|8' => [67684,31.9,44.0,22.1,2.0,2.62], 'decile|9' => [69487,43.8,40.8,13.1,2.2,3.43],
 'bucket|0-2' => [26401,61.2,28.9,9.2,0.7,4.81], 'bucket|2-4' => [18703,8.4,74.8,10.0,6.8,2.00], 'bucket|4-8' => [59732,47.5,30.0,20.5,2.0,2.82], 'bucket|8+' => [520333,28.7,49.1,21.0,1.2,2.63]);
my @cells = (map({ "decile|$_" } 0..9), 'bucket|0-2', 'bucket|2-4', 'bucket|4-8', 'bucket|8+');
sub row { my ($conv, $rd, $cell, $g, $dc) = @_; my $r = $m{"$conv|$rd|$cell|$g|$dc"} or return 'missing'; return sprintf '%7d  %5.2f %5.2f %5.2f %5.2f  %.3f', @$r[0..5] }
print "== TABLE 1 (All, included): printed | S (today's frame) | H (motet at half scale)\n";
for my $c (@cells) { my $p = $printed{$c}; printf "%-11s printed %7d  %5.1f %5.1f %5.1f %5.1f  %.2f | S %s | H %s\n", $c, @$p, row('S', 'written', $c, 'All', 'included'), row('H', 'written', $c, 'All', 'included') }
print "\n== Boundary conventions (All, included, written): A next-span | B ending-span | S analyzer\n";
for my $c ('decile|0', 'decile|9', 'bucket|0-2', 'bucket|2-4', 'bucket|4-8', 'bucket|8+') { printf "%-11s A %s | B %s | S %s\n", $c, map { row($_, 'written', $c, 'All', 'included') } qw(A B S) }
print "\n== TABLE 2 syncope per 100 notes (All, included). Columns: narrow/W1 stated/W1 narrow/W2 stated/W2 (W2 = metre-aware weak minim)\n";
for my $rd ('written', 'tie-merged') { for my $conv (qw(S B A)) { print "  $rd, convention $conv\n";
    for my $c (@cells) { my $r = $m{"$conv|$rd|$c|All|included"}; printf "    %-11s n %7d  %5.2f %5.2f %5.2f %5.2f\n", $c, $r->[0], @$r[6..9] } } }
print "\n== By voice position (written, S): crotchet-or-shorter % per decile, and n (sum of decile cells / sum of bucket cells)\n";
for my $conv (qw(S B A H)) { for my $g ('outer-top', 'internal', 'outer-bottom') { my ($nd, $nb) = (0, 0); my @sh;
    for my $d (0..9) { my $r = $m{"$conv|written|decile|$d|$g|included"}; $nd += $r->[0]; push @sh, $r->[12] } for my $b ('0-2', '2-4', '4-8', '8+') { $nb += $m{"$conv|written|bucket|$b|$g|included"}[0] }
    printf "  %s %-13s deciles n=%d buckets n=%d : %s\n", $conv, $g, $nd, $nb, join(' ', @sh) } }
print "\n== Mean duration by position per decile (S)\n";
for my $g ('outer-top', 'internal', 'outer-bottom') { printf "  %-13s %s\n", $g, join(' ', map { $m{"S|written|decile|$_|$g|included"}[5] } 0..9) }
print "\n== TABLE 7 episodes per 100 notes (All, included): S | H ; by position S\n";
for my $c (@cells) { printf "  %-11s S %s (%d/%d) | H %s (%d/%d) | A %s | B %s\n", $c, $m{"S|written|$c|All|included"}[11], $m{"S|written|$c|All|included"}[10], $m{"S|written|$c|All|included"}[0],
    $m{"H|written|$c|All|included"}[11], $m{"H|written|$c|All|included"}[10], $m{"H|written|$c|All|included"}[0], $m{"A|written|$c|All|included"}[11], $m{"B|written|$c|All|included"}[11] }
for my $g ('outer-top', 'internal', 'outer-bottom') { my ($e, $n) = (0, 0); for my $b ('0-2', '2-4', '4-8', '8+') { $e += $m{"S|written|bucket|$b|$g|included"}[10]; $n += $m{"S|written|bucket|$b|$g|included"}[0] } printf "  by position %-13s %.2f (%d/%d)\n", $g, 100 * $e / $n, $e, $n }
print "\n== Declamatory excluded (S, written, All): n, shares, mean\n";
for my $c (@cells) { printf "  %-11s %s\n", $c, row('S', 'written', $c, 'All', 'excluded') }
