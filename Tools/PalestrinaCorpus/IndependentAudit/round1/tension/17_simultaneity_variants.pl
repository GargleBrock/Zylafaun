#!/usr/bin/perl
# §2.3 / T6: "share at or below the ceiling" by attack count, under four definitions.
use strict; use warnings;
my $f = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/tension_slices.csv';
open my $fh, '<', $f or die $!;
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/[\r\n]+$//;
my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
my (%n, %w, %wle, %wlec, %nle, %nlec, %sumT, %sumTw);
while (my $l = <$fh>) {
    $l =~ s/[\r\n]+$//; next unless length $l;
    my @c = split /,/, $l, -1;
    my $at = $c[$i{Attacks}]; next if $at == 0; my $g = $at >= 5 ? '5+' : $at;
    my ($t,$d) = ($c[$i{Tension}]+0, $c[$i{DurTicks}]+0); my $ce = $c[$i{Ceiling}] eq 'Infinity' ? 9e9 : $c[$i{Ceiling}]+0;
    $n{$g}++; $w{$g} += $d; $sumT{$g} += $t; $sumTw{$g} += $t*$d;
    if ($t <= 11.5+1e-9) { $wle{$g} += $d; $nle{$g}++; }
    if ($t <= $ce+1e-9) { $wlec{$g} += $d; $nlec{$g}++; }
}
printf "%-4s %7s | %8s %8s | %10s %10s | %10s %10s\n", 'k', 'events', 'meanEv', 'meanTW', 'ev<=11.5', 'tw<=11.5', 'ev<=Ceil', 'tw<=Ceil';
for my $g (1,2,3,4,'5+') {
    printf "%-4s %7d | %8.2f %8.2f | %9.2f%% %9.2f%% | %9.2f%% %9.2f%%  resid(tw<=Ceil)=%.3f\n", $g, $n{$g}, $sumT{$g}/$n{$g}, $sumTw{$g}/$w{$g}, 100*$nle{$g}/$n{$g}, 100*$wle{$g}/$w{$g}, 100*$nlec{$g}/$n{$g}, 100*$wlec{$g}/$w{$g}, 1-$wlec{$g}/$w{$g};
}
print "doc: 67.5 77.7 87.6 94.2 98.7 ; old linear approx 0.68+0.075(k-1): ", join(' ', map { sprintf("%.3f", 0.68+0.075*($_-1)) } 1..5), "\n";
