#!/usr/bin/perl
# Profile dissonance_events.csv: Kind counts, Struck, DurTicks distribution per Kind (median in quarters).
use strict; use warnings;
my $f = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/dissonance_events.csv';
open my $fh, '<', $f or die $!;
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/[\r\n]+$//;
my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
my (%kind, %struck, %durs, %files, %bc, %tickmod); my $n = 0;
while (my $l = <$fh>) {
    $l =~ s/[\r\n]+$//; next unless length $l;
    my @c = split /,/, $l, -1;
    $n++;
    my $k = $c[$i{Kind}];
    $kind{$k}++;
    $struck{"$k|$c[$i{Struck}]"}++;
    push @{$durs{$k}}, $c[$i{DurTicks}];
    $files{$c[$i{File}]}++;
    $bc{$c[$i{BeatClass}]}++;
    $tickmod{$c[$i{Tick}] % 96}++;
}
print "rows=$n files=", scalar(keys %files), "\n";
print "BeatClass: ", join(' | ', map {"$_=$bc{$_}"} sort keys %bc), "\n";
print "Tick mod 96: ", join(' | ', map {"$_=$tickmod{$_}"} sort {$a<=>$b} keys %tickmod), "\n";
for my $k (sort { $kind{$b} <=> $kind{$a} } keys %kind) {
    my @d = sort {$a<=>$b} @{$durs{$k}};
    my $med = $d[int(@d/2)]; my $medlo = $d[int((@d-1)/2)];
    my ($mn,$mx) = ($d[0], $d[-1]);
    my $st = $struck{"$k|True"} // 0; my $he = $struck{"$k|False"} // 0;
    printf "%-20s n=%6d struck=%6d held=%6d medDurTicks=%d/%d (q=%.2f) min=%d max=%d\n", $k, $kind{$k}, $st, $he, $medlo, $med, $med/192, $mn, $mx;
}
