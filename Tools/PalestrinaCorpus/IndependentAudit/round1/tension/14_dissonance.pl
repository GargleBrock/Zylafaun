#!/usr/bin/perl
# §2.9 dissonance figures priced in tension: join dissonance_events.csv to tension_slices.csv over each event's span.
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
sub window {
    my ($r, $a, $b) = @_;
    my ($w, $s, $ab) = (0,0,0);
    my ($lo, $hi) = (0, scalar(@$r)-1); my $idx = scalar @$r;
    while ($lo <= $hi) { my $m = int(($lo+$hi)/2); if ($r->[$m][1] > $a) { $idx = $m; $hi = $m-1 } else { $lo = $m+1 } }
    for (my $k = $idx; $k < @$r; $k++) {
        my ($st, $en, $t) = @{$r->[$k]};
        last if $st >= $b;
        my $ov = ($en < $b ? $en : $b) - ($st > $a ? $st : $a);
        next if $ov <= 0;
        $w += $ov; $s += $t*$ov; $ab += $ov if $t > 11.5+1e-9;
    }
    return ($w, $s, $ab);
}
my (%n, %durs, %means, %W, %S, %AB, %nAbove, %nMissing, %wmed);
open my $fh, '<', $dir.'dissonance_events.csv' or die $!;
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/[\r\n]+$//;
my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
while (my $l = <$fh>) {
    $l =~ s/[\r\n]+$//; next unless length $l;
    my @c = split /,/, $l, -1;
    my $k = $c[$i{Kind}]; my $r = $rows{$c[0]};
    $n{$k}++; push @{$durs{$k}}, $c[$i{DurTicks}]/192;
    unless ($r) { $nMissing{$k}++; next; }
    my ($w,$s,$ab) = window($r, $c[$i{Tick}]+0, $c[$i{Tick}]+$c[$i{DurTicks}]);
    unless ($w) { $nMissing{$k}++; next; }
    my $m = $s/$w; push @{$means{$k}}, $m; $W{$k} += $w; $S{$k} += $s; $AB{$k} += $ab; $nAbove{$k}++ if $m > 11.5+1e-9;
    push @{$wmed{$k}}, [$m, $w];
}
sub med { my @s = sort {$a<=>$b} @{$_[0]}; my $n=@s; return $n%2 ? $s[($n-1)/2] : ($s[$n/2-1]+$s[$n/2])/2; }
printf "%-20s %6s %6s | %7s %7s | %7s %7s | %7s %7s | %s\n", 'kind', 'n', 'medDur', 'meanEv', 'meanTW', 'medEv', 'medTW', 'abTime%', 'abEv%', 'missing';
for my $k (sort { $S{$b}/$W{$b} <=> $S{$a}/$W{$a} } keys %n) {
    my $m = $means{$k}; my $ev = 0; $ev += $_ for @$m; $ev /= @$m;
    # time-weighted median of per-event means (weight = event sounding ticks)
    my @sw = sort { $a->[0] <=> $b->[0] } @{$wmed{$k}}; my $tot=0; $tot += $_->[1] for @sw; my $cum=0; my $twmed;
    for (@sw) { $cum += $_->[1]; if ($cum >= $tot/2) { $twmed = $_->[0]; last; } }
    printf "%-20s %6d %6.2f | %7.2f %7.2f | %7.2f %7.2f | %7.1f %7.1f | %d\n", $k, $n{$k}, med($durs{$k}), $ev, $S{$k}/$W{$k}, med($m), $twmed, 100*$AB{$k}/$W{$k}, 100*$nAbove{$k}/scalar(@$m), $nMissing{$k}//0;
}
