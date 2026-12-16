#!/usr/bin/perl
# §2.9 "above 11.5" under more definitions: (c) mean over events of the per-event above-fraction;
# (d) slices overlapping the event taken whole (full slice durations); (e) share of events whose time-weighted max/any slice is above.
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/';
my %rows;
{
    open my $fh, '<', $dir.'tension_slices.csv' or die $!;
    my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/[\r\n]+$//;
    my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
    while (my $l = <$fh>) {
        $l =~ s/[\r\n]+$//; next unless length $l;
        my @c = split /,/, $l, -1;
        push @{$rows{$c[0]}}, [$c[$i{Start}]+0, $c[$i{Start}]+$c[$i{DurTicks}], $c[$i{Tension}]+0];
    }
    close $fh;
    $_ = [ sort { $a->[0] <=> $b->[0] } @$_ ] for values %rows;
}
my (%n, %fracSum, %wholeW, %wholeAb, %wholeS, %anyAb, %allAb, %startAb, %nEv, %Wt, %Abge, %Ab114, %Abgt, %SlN, %SlAb, %SlFrac, %EvW, %EvWAb);
open my $fh, '<', $dir.'dissonance_events.csv' or die $!;
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/[\r\n]+$//;
my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
while (my $l = <$fh>) {
    $l =~ s/[\r\n]+$//; next unless length $l;
    my @c = split /,/, $l, -1;
    my $k = $c[$i{Kind}]; my $r = $rows{$c[0]} or next;
    my ($a,$b) = ($c[$i{Tick}]+0, $c[$i{Tick}]+$c[$i{DurTicks}]);
    my ($lo,$hi)=(0,$#$r); my $idx=@$r; while($lo<=$hi){my $m=int(($lo+$hi)/2); if($r->[$m][1]>$a){$idx=$m;$hi=$m-1}else{$lo=$m+1}}
    my ($w,$ab,$ww,$wab,$ws,$any,$all,$first,$abge,$ab114) = (0,0,0,0,0,0,1,undef,0,0);
    for (my $j=$idx; $j<@$r; $j++) { my ($st,$en,$t)=@{$r->[$j]}; last if $st>=$b; my $ov=($en<$b?$en:$b)-($st>$a?$st:$a); next if $ov<=0;
        my $up = $t > 11.5+1e-9; $w+=$ov; $ab+=$ov if $up; $abge+=$ov if $t >= 11.5-1e-9; $ab114+=$ov if $t > 11.1+1e-9; $ww += $en-$st; $wab += $en-$st if $up; $ws += $t*($en-$st); $any=1 if $up; $all=0 unless $up; $first = $up unless defined $first; }
    next unless $w;
    $n{$k}++; $fracSum{$k} += $ab/$w; $wholeW{$k} += $ww; $wholeAb{$k} += $wab; $wholeS{$k} += $ws; $anyAb{$k} += $any; $allAb{$k} += $all; $startAb{$k} += $first;
    $Wt{$k} += $w; $Abge{$k} += $abge; $Ab114{$k} += $ab114; $Abgt{$k} += $ab;
    # (f) slice-count weighted; (g) time-weighted share of events whose mean > 11.5; (i) ticks of the event's own DurTicks as weight on the indicator mean>11.5
    my ($nsl, $nslAb) = (0,0);
    for (my $j=$idx; $j<@$r; $j++) { my ($st,$en,$t)=@{$r->[$j]}; last if $st>=$b; my $ov=($en<$b?$en:$b)-($st>$a?$st:$a); next if $ov<=0; $nsl++; $nslAb++ if $t > 11.5+1e-9; }
    $SlN{$k} += $nsl; $SlAb{$k} += $nslAb; $SlFrac{$k} += $nslAb/$nsl;
    my $m = $ws ? 0 : 0; my ($w2,$s2)=(0,0); for (my $j=$idx; $j<@$r; $j++) { my ($st,$en,$t)=@{$r->[$j]}; last if $st>=$b; my $ov=($en<$b?$en:$b)-($st>$a?$st:$a); next if $ov<=0; $w2+=$ov; $s2+=$t*$ov; }
    $EvW{$k} += $w2; $EvWAb{$k} += $w2 if $s2/$w2 > 11.5+1e-9;
}
print "\n-- more variants --\n";
printf "%-20s | %9s %9s | %9s\n", 'kind', 'sliceCnt%', 'sliceFrac%', 'twEvMean%';
for my $k (sort { $n{$b} <=> $n{$a} } keys %n) { printf "%-20s | %8.1f%% %8.1f%% | %8.1f%%\n", $k, 100*$SlAb{$k}/$SlN{$k}, 100*$SlFrac{$k}/$n{$k}, 100*$EvWAb{$k}/$EvW{$k}; }
printf "%-20s %6s | %9s | %9s %8s | %7s %7s %8s | %7s %7s %7s\n", 'kind', 'n', 'meanFrac%', 'wholeAb%', 'wholeMean', 'any%', 'all%', 'start%', 'tw>11.5', 'tw>=11.5', 'tw>11.1';
for my $k (sort { $n{$b} <=> $n{$a} } keys %n) {
    printf "%-20s %6d | %8.1f%% | %8.1f%% %8.2f | %6.1f%% %6.1f%% %7.1f%% | %6.1f%% %6.1f%% %6.1f%%\n", $k, $n{$k}, 100*$fracSum{$k}/$n{$k}, 100*$wholeAb{$k}/$wholeW{$k}, $wholeS{$k}/$wholeW{$k}, 100*$anyAb{$k}/$n{$k}, 100*$allAb{$k}/$n{$k}, 100*$startAb{$k}/$n{$k}, 100*$Abgt{$k}/$Wt{$k}, 100*$Abge{$k}/$Wt{$k}, 100*$Ab114{$k}/$Wt{$k};
}
print "doc above%: passive-hold 97.3 cambiata 98.5 irregular-hold 95.9 passing 87.1 agent 93.3 entered-from-rest 85.5 suspension 75.3 neighbor 69.1 anticipation 69.7 other-struck 68.7 appoggiatura 63.5 escape 60.9\n";
