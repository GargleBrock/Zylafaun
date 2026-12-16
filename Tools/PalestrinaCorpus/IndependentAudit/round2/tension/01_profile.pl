#!/usr/bin/perl
# Round-2 verifier `tension`: profile of tension_slices.csv.
# Findings 6 (eight-voice row) and 10 (Ceiling by distinct pitches), plus column vocabularies.
use strict; use warnings;
my $f = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/tension_slices.csv';
open(my $fh, '<', $f) or die "cannot open $f: $!";
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
print "columns: @cols\n";
my (%class, %qual, %inv, %beat, %ceil_by_dp, %vo_ticks, %vo_tt, %vo_n, %files, %attacks);
my ($rows, $ticks, $tt) = (0, 0, 0);
my %ceil_vals;
while (my $l = <$fh>) {
    $l =~ s/\r?\n$//; next unless length $l;
    my @a = split /,/, $l, -1;
    $rows++;
    my $d = $a[$ix{DurTicks}]; my $t = $a[$ix{Tension}]; my $c = $a[$ix{Ceiling}];
    $ticks += $d; $tt += $d * $t;
    $files{$a[$ix{File}]}++;
    $class{$a[$ix{Class}]} += $d; $qual{$a[$ix{Quality}]}++; $inv{$a[$ix{Inversion}]}++;
    $beat{$a[$ix{BeatClass}]} += $d;
    $ceil_by_dp{$a[$ix{DistinctPitches}]}{$c}++;
    $ceil_vals{$c}++;
    my $v = $a[$ix{Voices}];
    $vo_ticks{$v} += $d; $vo_tt{$v} += $d * $t; $vo_n{$v}++;
    $attacks{$a[$ix{Attacks}]}++;
}
close $fh;
printf "rows %d  files %d  sounding ticks %d (= %.1f quarters)  mean tension %.4f\n", $rows, scalar(keys %files), $ticks, $ticks/192, $tt/$ticks;
print "Class (ticks share): ", join(', ', map { sprintf "%s=%.2f%%", $_, 100*$class{$_}/$ticks } sort keys %class), "\n";
print "Quality counts: ", join(', ', map { "'$_'=$qual{$_}" } sort keys %qual), "\n";
print "Inversion counts: ", join(', ', map { "'$_'=$inv{$_}" } sort keys %inv), "\n";
print "BeatClass (ticks share): ", join(', ', map { sprintf "%s=%.2f%%", $_, 100*$beat{$_}/$ticks } sort keys %beat), "\n";
print "Ceiling values: ", join(', ', map { "'$_'=$ceil_vals{$_}" } sort keys %ceil_vals), "\n";
print "--- Ceiling by DistinctPitches (Finding 10) ---\n";
for my $dp (sort { $a <=> $b } keys %ceil_by_dp) {
    print "  distinct pitches $dp: ", join(', ', map { "$_ x $ceil_by_dp{$dp}{$_}" } sort keys %{$ceil_by_dp{$dp}}), "\n";
}
print "--- Mean tension by Voices sounding (Finding 6) ---\n";
for my $v (sort { $a <=> $b } keys %vo_ticks) {
    printf "  %d voices: %d slices, %.2f%% of sounding time, mean tension %.2f\n", $v, $vo_n{$v}, 100*$vo_ticks{$v}/$ticks, $vo_tt{$v}/$vo_ticks{$v};
}
print "Attacks counts: ", join(', ', map { "$_=$attacks{$_}" } sort { $a <=> $b } keys %attacks), "\n";
