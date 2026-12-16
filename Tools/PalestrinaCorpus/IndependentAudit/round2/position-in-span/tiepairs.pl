# tiepairs.pl — findings 4, 5, 6 from tie_ambiguity_pairs.csv (+ notes.csv durations via file_meta / scan).
use strict; use warnings;
require "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/position-in-span/common.pl";
our ($MOTET);
my $meta = load_meta();
my ($fh, $ix) = open_csv('tie_ambiguity_pairs.csv');
my ($n, $nmot, %beat, %beatstrong, %merged, %std, %mergedstd, $cant, $susp, $atcad, %class, %class32, %beatbymetre);
while (<$fh>) { s/\r?\n$//; my @f = split /,/, $_, -1; $n++; my $file = $f[$ix->{File}]; $nmot++ if $file =~ /$MOTET/;
    my $b = $f[$ix->{SecondBeat}]; my $strong = $f[$ix->{SecondOnStrongQuarter}]; $beat{$b}++; $beatstrong{"$b|$strong"}++;
    my $barq = $meta->{$file}{bar} / 192; $beatbymetre{$barq}{$b}++;
    # tactus classes from the beat (1-based quarter in the bar): barline = 1; strong minim = 1 or 5 (4/2), 1 (3/2, 2/2); weak minim = other odd integer beats; off = anything else
    my $cl; if ($b != int($b)) { $cl = 'off (sub-quarter)' } elsif ($b % 2 == 0) { $cl = 'off (odd quarter)' } elsif ($b == 1) { $cl = 'barline' } elsif ($b == 5 && $barq == 8) { $cl = 'strong minim mid-bar' } else { $cl = 'weak minim' }
    $class{$cl}++;
    my $mq = $f[$ix->{MergedDurQ}]; $merged{$mq}++; $std{$f[$ix->{MergedIsStandardValue}]}++; $mergedstd{"$mq|$f[$ix->{MergedIsStandardValue}]"}++;
    $cant++ if $f[$ix->{IsCantizansAtArrival}] eq 'True'; $susp++ if $f[$ix->{SecondIsSuspension}] eq 'True'; $atcad++ if $f[$ix->{AtCadenceArrival}] eq 'True';
}
close $fh;
print "pairs: $n (motet $nmot; without the motet ", $n - $nmot, ")\n";
printf "cantizans at arrival: %d (%.2f%%); second is suspension: %d (%.2f%%); at cadence arrival: %d (%.2f%%)\n", $cant, 100 * $cant / $n, $susp, 100 * $susp / $n, $atcad, 100 * $atcad / $n;
print "== SecondBeat distribution (beat => count, share, of which SecondOnStrongQuarter True)\n";
for my $b (sort { $a <=> $b } keys %beat) { printf "   beat %-5s %6d  %5.2f%%  strong-flag True %d\n", $b, $beat{$b}, 100 * $beat{$b} / $n, $beatstrong{"$b|True"} // 0 }
print "== by metre (bar quarters => beat counts)\n"; for my $bq (sort keys %beatbymetre) { print "   bar ${bq}q: ", join(' ', map { "$_=$beatbymetre{$bq}{$_}" } sort { $a <=> $b } keys %{$beatbymetre{$bq}}), "\n" }
print "== tactus classes of the second note\n"; for (sort keys %class) { printf "   %-22s %6d  %5.2f%%\n", $_, $class{$_}, 100 * $class{$_} / $n }
my $on_tactus = $n - ($class{'off (sub-quarter)'} // 0) - ($class{'off (odd quarter)'} // 0);
printf "   strong minims (beat 1 + beat 5 of 4/2) %.2f%%; weak minims %.2f%%; off the tactus %.2f%%; barline alone %.2f%%\n", 100 * (($class{barline} // 0) + ($class{'strong minim mid-bar'} // 0)) / $n, 100 * ($class{'weak minim'} // 0) / $n, 100 * ($n - $on_tactus) / $n, 100 * ($class{barline} // 0) / $n;
my $off_grid_doc = 0; for my $b (keys %beat) { $off_grid_doc += $beat{$b} unless $b == 1 || $b == 2 || $b == 3 || $b == 4 } printf "   document's 'off-grid' (not beats 1-4): %.2f%%; of which beats 5 and 7: %.2f points\n", 100 * $off_grid_doc / $n, 100 * (($beat{5} // 0) + ($beat{7} // 0)) / $n;
print "== merged value: MergedIsStandardValue flag\n"; printf "   %s %d (%.2f%%)\n", $_, $std{$_}, 100 * $std{$_} / $n for sort keys %std;
print "== merged duration (quarters) => count, flagged standard?\n"; for my $mq (sort { $a <=> $b } keys %merged) { printf "   %5s  %6d  std True %d False %d\n", $mq, $merged{$mq}, $mergedstd{"$mq|True"} // 0, $mergedstd{"$mq|False"} // 0 }
# alternative 'written' sets: (a) the flag's set; (b) every duration that occurs in notes.csv (from scan: 0.5,0.67,1,1.33,1.5,2,2.67,3,4,5,5.33,6,8,12,16,24,29,40)
my %written_any = map { $_ => 1 } (0.5, 1, 1.5, 2, 3, 4, 6, 8, 12, 16, 24); # standard note values written in the corpus (>= 12 occurrences each)
my %written_common = map { $_ => 1 } (0.5, 1, 1.5, 2, 3, 4, 6, 8, 12, 16, 24, 2.67, 1.33, 0.67, 5.33, 5, 29, 40); # literally every duration in notes.csv
my ($unw_any, $unw_all) = (0, 0); for my $mq (keys %merged) { $unw_any += $merged{$mq} unless $written_any{$mq}; $unw_all += $merged{$mq} unless $written_common{$mq} }
printf "   unwritten if 'written' = standard values incl. dotted breve and 24q: %d (%.2f%%); if 'written' = any duration occurring in notes.csv: %d (%.2f%%)\n", $unw_any, 100 * $unw_any / $n, $unw_all, 100 * $unw_all / $n;
