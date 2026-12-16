#!/usr/bin/perl
# diss.pl -- recompute the section 4 event table and the ornament-by-position table from
# dissonance_events.csv and notes.csv; cross-check the analyzer's BeatClass against a metric class
# derived independently from bars.tsv (meter.pl).
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
my $OUT = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/dissonance-rhythm-sonority";
sub header { my ($fh) = @_; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %i; $i{$h[$_]} = $_ for 0..$#h; return %i; }
sub pct { my ($a, $b) = @_; return $b ? sprintf("%.2f%%", 100*$a/$b) : 'n/a'; }

# bars
my %bar; open my $B, '<', "$OUT/bars.tsv" or die; <$B>;
while (<$B>) { chomp; my ($f, $m, $s, $len) = split /\t/; $bar{$f}{$m} = [$s, $len]; } close $B;
sub beatClass {   # (file, measure, tick) -> strong|weak|off|?
    my ($f, $m, $t) = @_; my $b = $bar{$f}{$m} or return '?nobar';
    my ($s, $len) = @$b; my $q = ($t - $s) / 192;
    return '?outside' if $q < 0 || $q >= $len/192;
    return 'off' if abs($q - int($q + 0.5)) > 1e-6; $q = int($q + 0.5);
    return 'off' if $q % 2;
    my $minims = $len / 384;
    if ($minims == 3 || $minims == 1) { return $q == 0 ? 'strong' : 'weak'; }
    return ($q % 4 == 0) ? 'strong' : 'weak';
}
my %map = ('strong-quarter' => 'strong', 'weak-quarter' => 'weak', 'off-quarter' => 'off');

# notes per position / rank
my (%notesPos, %notesRank); my $notes = 0;
open my $N, '<', "$R/notes.csv" or die; my %ni = header($N);
while (<$N>) { my @f = split /,/, $_, -1; $notes++; $notesPos{$f[$ni{Position}]}++; $notesRank{$f[$ni{Rank}]}++; } close $N;

open my $D, '<', "$R/dissonance_events.csv" or die; my %i = header($D);
my ($n, %struck, %kindN, %kindBeat, %kindBeatMine, %kindDur, %ornPos, %ornRank, %mismatch, %mismatchKind, %mineClass);
my %orn = map { $_ => 1 } qw(passing neighbor cambiata escape);
while (my $l = <$D>) {
    $l =~ s/\r?\n$//; my @f = split /,/, $l, -1; $n++;
    my ($file, $kind, $bc, $dur, $tick, $meas, $pos, $rank) = @f[ $i{File}, $i{Kind}, $i{BeatClass}, $i{DurTicks}, $i{Tick}, $i{Measure}, $i{Position}, $i{Rank} ];
    $struck{$f[$i{Struck}]}++; $kindN{$kind}++; $kindBeat{$kind}{$map{$bc}}++; push @{$kindDur{$kind}}, $dur;
    my $mine = beatClass($file, $meas, $tick); $kindBeatMine{$kind}{$mine}++; $mineClass{$mine}++;
    if ($mine ne $map{$bc}) { $mismatch{"$map{$bc}->$mine"}++; $mismatchKind{$kind}++; }
    if ($orn{$kind}) { $ornPos{$pos}++; $ornRank{$rank}++; }
}
close $D;
printf "events %d over %d notes = %.2f per 100 notes; struck %d, held %d\n", $n, $notes, 100*$n/$notes, $struck{True}, $struck{False};
print "\nkind table (analyzer BeatClass column):\n";
printf "%-22s %7s %8s %7s %7s %7s\n", 'kind', 'n', 'med q', 'strong', 'weak', 'off';
for my $k (sort { $kindN{$b} <=> $kindN{$a} } keys %kindN) {
    my @d = sort { $a <=> $b } @{$kindDur{$k}}; my $med = @d % 2 ? $d[$#d/2] : ($d[@d/2-1] + $d[@d/2]) / 2;
    my $t = $kindN{$k}; my $h = $kindBeat{$k};
    printf "%-22s %7d %8.2f %7s %7s %7s\n", $k, $t, $med/192, pct($h->{strong}//0,$t), pct($h->{weak}//0,$t), pct($h->{off}//0,$t);
}
print "\nkind table (my BeatClass from bars.tsv):\n";
for my $k (sort { $kindN{$b} <=> $kindN{$a} } keys %kindN) {
    my $t = $kindN{$k}; my $h = $kindBeatMine{$k};
    printf "%-22s %7d %7s %7s %7s  other: %s\n", $k, $t, pct($h->{strong}//0,$t), pct($h->{weak}//0,$t), pct($h->{off}//0,$t), join(',', map { "$_=$h->{$_}" } grep { !/^(strong|weak|off)$/ } keys %$h);
}
print "\nmy class totals: ", join(', ', map { "$_ $mineClass{$_}" } sort keys %mineClass), "\n";
my $mm = 0; $mm += $_ for values %mismatch; printf "mismatches analyzer vs mine: %d of %d (%s): %s\n", $mm, $n, pct($mm,$n), join(', ', map { "$_ $mismatch{$_}" } sort keys %mismatch);
print "mismatches by kind: ", join(', ', map { "$_ $mismatchKind{$_}" } sort keys %mismatchKind), "\n";
print "\nornaments (passing+neighbor+cambiata+escape) by position:\n";
for my $p (qw(outer-top internal outer-bottom)) { printf "  %-13s ornaments %6d notes %7d per100 %.3f\n", $p, $ornPos{$p}//0, $notesPos{$p}, 100*($ornPos{$p}//0)/$notesPos{$p}; }
print "ornaments by rank:\n";
for my $r (sort { $a <=> $b } keys %notesRank) { printf "  rank %d ornaments %6d notes %7d per100 %.3f\n", $r, $ornRank{$r}//0, $notesRank{$r}, 100*($ornRank{$r}//0)/$notesRank{$r}; }
printf "cambiata per 100 notes: %.3f\n", 100*$kindN{cambiata}/$notes;
my $tot = 0; $tot += $kindN{$_} for keys %kindN; print "sum of kinds: $tot\n";
