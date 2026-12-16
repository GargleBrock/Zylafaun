# scan.pl — one pass over notes.csv: per-movement bar length (ticks), note count, first onset,
# last note end, voice count; corpus duration histogram. Writes file_meta.csv.
use strict; use warnings;
require "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/position-in-span/common.pl";
our ($RES, $OUT);

my ($fh, $ix) = open_csv('notes.csv');
my (%notes, %first, %last, %voices, %barlen, %dur, %barstart);
while (<$fh>) { s/\r?\n$//; my @f = split /,/;
    my ($file, $rank, $on, $d, $meas, $beat) = @f[$ix->{File}, $ix->{Rank}, $ix->{OnTick}, $ix->{DurTicks}, $ix->{Measure}, $ix->{Beat}];
    $notes{$file}++; $dur{$d}++; $voices{$file}{$rank} = 1;
    $first{$file} = $on if !defined $first{$file} || $on < $first{$file};
    my $end = $on + $d; $last{$file} = $end if !defined $last{$file} || $end > $last{$file};
    # bar start tick implied by the Beat column (1-based quarters within the bar)
    my $bs = $on - ($beat - 1) * 192; $bs = int($bs + 0.5);
    $barstart{$file}{$meas} = $bs unless defined $barstart{$file}{$meas};
}
close $fh;
# bar length = modal difference between consecutive measures' bar starts
for my $file (keys %barstart) { my $bs = $barstart{$file}; my @m = sort { $a <=> $b } keys %$bs; my %diff;
    for my $i (1..$#m) { next unless $m[$i] == $m[$i-1] + 1; $diff{ $bs->{$m[$i]} - $bs->{$m[$i-1]} }++ }
    my ($mode) = sort { $diff{$b} <=> $diff{$a} || $a <=> $b } keys %diff; $barlen{$file} = $mode // 1536 }
open(my $o, '>', "$OUT/file_meta.csv") or die;
print $o "File,Notes,BarTicks,FirstOnset,LastEnd,Voices\n";
for my $file (sort keys %notes) { printf $o "%s,%d,%d,%d,%d,%d\n", $file, $notes{$file}, $barlen{$file}, $first{$file}, $last{$file}, scalar keys %{$voices{$file}} }
close $o;
my %bl; $bl{$barlen{$_}}++ for keys %barlen;
print "movements: ", scalar(keys %notes), "  notes: ", eval { my $s = 0; $s += $_ for values %notes; $s }, "\n";
print "bar lengths (ticks => movements): ", join(', ', map { "$_ => $bl{$_}" } sort { $a <=> $b } keys %bl), "\n";
print "duration histogram (ticks  count  quarters):\n";
printf "  %5d  %7d  %.2fq\n", $_, $dur{$_}, $_ / 192 for sort { $a <=> $b } keys %dur;
