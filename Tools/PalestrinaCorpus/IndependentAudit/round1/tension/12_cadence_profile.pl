#!/usr/bin/perl
# §2.4 cadence profile by quarter bin (-8..+4) and §2.5 between-cadence spans, from cadences.csv + tension_slices.csv.
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/';
my %rows; my %fileEnd;
{
    open my $fh, '<', $dir.'tension_slices.csv' or die $!;
    my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/[\r\n]+$//;
    my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
    while (my $l = <$fh>) {
        $l =~ s/[\r\n]+$//; next unless length $l;
        my @c = split /,/, $l, -1;
        push @{$rows{$c[0]}}, [$c[$i{Start}]+0, $c[$i{Start}]+$c[$i{DurTicks}], $c[$i{Tension}]+0, $c[$i{Class}] eq 'T' ? 1 : 0];
        my $e = $c[$i{Start}]+$c[$i{DurTicks}]; $fileEnd{$c[0]} = $e if !defined $fileEnd{$c[0]} || $e > $fileEnd{$c[0]};
    }
    close $fh;
    $_ = [ sort { $a->[0] <=> $b->[0] } @$_ ] for values %rows;
}
# cadences
my (%cad, $completed, $evaded, $plain, %cadDedup);
{
    open my $fh, '<', $dir.'cadences.csv' or die $!;
    my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/[\r\n]+$//;
    my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
    while (my $l = <$fh>) {
        $l =~ s/[\r\n]+$//; next unless length $l;
        my @c = split /,/, $l, -1;
        my $susp = $c[$i{Susp}] ne 'None';
        if ($c[$i{Evaded}] eq 'True') { $evaded++; next; }
        if (!$susp) { $plain++; next; }
        $completed++;
        push @{$cad{$c[0]}}, $c[$i{Tick}]+0;
        $cadDedup{"$c[0]|$c[$i{Tick}]"}++;
    }
    close $fh;
}
printf "completed suspension cadences=%d (distinct file|tick=%d) evaded=%d plain=%d ; evaded share of kernels=%.2f%%\n", $completed, scalar(keys %cadDedup), $evaded, $plain, 100*$evaded/($evaded+$completed);

# window stats: time-weighted over slices overlapping [a,b)
sub window {   # returns (sounding ticks, sum T*ticks, ticks above 11.5, triad ticks)
    my ($r, $a, $b) = @_;
    my ($w, $s, $ab, $tr) = (0,0,0,0);
    # binary search for first slice with end > a
    my ($lo, $hi) = (0, scalar(@$r)-1); my $idx = scalar @$r;
    while ($lo <= $hi) { my $m = int(($lo+$hi)/2); if ($r->[$m][1] > $a) { $idx = $m; $hi = $m-1 } else { $lo = $m+1 } }
    for (my $k = $idx; $k < @$r; $k++) {
        my ($st, $en, $t, $isT) = @{$r->[$k]};
        last if $st >= $b;
        my $ov = ($en < $b ? $en : $b) - ($st > $a ? $st : $a);
        next if $ov <= 0;
        $w += $ov; $s += $t*$ov; $ab += $ov if $t > 11.5+1e-9; $tr += $ov if $isT;
    }
    return ($w, $s, $ab, $tr);
}

print "\n== §2.4 cadence profile: bin b = quarter [Tick+192b, Tick+192(b+1)) ==\n";
my (%W, %S, %AB, %TR, %Wc, %Sc, %Nc);  # pooled time-weighted; and per-cadence mean averaged
for my $file (keys %cad) {
    my $r = $rows{$file} or next;
    for my $tick (@{$cad{$file}}) {
        for my $b (-8..4) {
            my ($w,$s,$ab,$tr) = window($r, $tick+192*$b, $tick+192*($b+1));
            next unless $w > 0;
            $W{$b} += $w; $S{$b} += $s; $AB{$b} += $ab; $TR{$b} += $tr;
            $Sc{$b} += $s/$w; $Nc{$b}++;
        }
    }
}
printf "%-6s %8s %8s %8s %8s %8s\n", 'bin', 'meanT', 'above%', 'triad%', 'n', 'meanPerCad';
for my $b (-8..4) { printf "%-6d %8.2f %8.1f %8.1f %8d %8.2f\n", $b, $S{$b}/$W{$b}, 100*$AB{$b}/$W{$b}, 100*$TR{$b}/$W{$b}, $Nc{$b}, $Sc{$b}/$Nc{$b}; }

print "\n== §2.5 spans between consecutive completed suspension cadences ==\n";
my (@spanQ, @integ, @dens, %tenthS, %tenthW, %tenthSc, %tenthN); my ($nAll, $nKept, $nZero) = (0,0,0);
my %gapHist;
for my $file (keys %cad) {
    my $r = $rows{$file} or next;
    my @ticks = sort { $a <=> $b } keys %{{ map { $_ => 1 } @{$cad{$file}} }};   # distinct arrival ticks
    for my $k (1..$#ticks) {
        my ($a, $b) = ($ticks[$k-1], $ticks[$k]); my $q = ($b-$a)/192; $nAll++;
        $nZero++ if $q == 0;
        $gapHist{$q < 4 ? '<4' : $q <= 64 ? '4-64' : '>64'}++;
        next unless $q >= 4 && $q <= 64;
        $nKept++; push @spanQ, $q;
        my ($w,$s) = window($r, $a, $b); push @integ, $s/192; push @dens, $w ? $s/$w : 0;
        for my $t (0..9) {
            my ($w2,$s2) = window($r, $a + ($b-$a)*$t/10, $a + ($b-$a)*($t+1)/10);
            next unless $w2 > 0; $tenthS{$t} += $s2; $tenthW{$t} += $w2; $tenthSc{$t} += $s2/$w2; $tenthN{$t}++;
        }
    }
}
sub med { my @s = sort {$a<=>$b} @{$_[0]}; my $n=@s; return $n%2 ? $s[($n-1)/2] : ($s[$n/2-1]+$s[$n/2])/2; }
sub pctl { my ($arr,$p)=@_; my @s = sort {$a<=>$b} @$arr; my $r=$p*(@s-1); my $lo=int($r); my $hi=$lo+1>$#s?$#s:$lo+1; return $s[$lo]+($r-$lo)*($s[$hi]-$s[$lo]); }
printf "consecutive pairs=%d (zero-length %d); kept with 4<=q<=64: %d (doc 7,056); gap classes: %s\n", $nAll, $nZero, $nKept, join(' ', map {"$_=$gapHist{$_}"} sort keys %gapHist);
printf "span length: median=%.1f q min=%.1f max=%.1f\n", med(\@spanQ), (sort {$a<=>$b} @spanQ)[0], (sort {$b<=>$a} @spanQ)[0];
print "tenth means (pooled time-weighted): ", join(' ', map { sprintf("%.2f", $tenthS{$_}/$tenthW{$_}) } 0..9), "\n";
print "tenth means (mean of per-span tenth means): ", join(' ', map { sprintf("%.2f", $tenthSc{$_}/$tenthN{$_}) } 0..9), "\n";
printf "integrated tension*quarters: median=%.0f p10=%.0f p90=%.0f\n", med(\@integ), pctl(\@integ,0.1), pctl(\@integ,0.9);
printf "density per quarter: median=%.2f p10=%.2f p90=%.2f\n", med(\@dens), pctl(\@dens,0.1), pctl(\@dens,0.9);
# linear fit of tenth means against p = (t+0.5)/10 and p = t/10 and p=(t+1)/10
for my $off (0.5, 0, 1) {
    my (@x,@y); for my $t (0..9) { push @x, ($t+$off)/10; push @y, $tenthS{$t}/$tenthW{$t}; }
    my ($mx,$my)=(0,0); $mx+=$_ for @x; $my+=$_ for @y; $mx/=10; $my/=10;
    my ($sxy,$sxx)=(0,0); for (0..9) { $sxy += ($x[$_]-$mx)*($y[$_]-$my); $sxx += ($x[$_]-$mx)**2; }
    my $slope=$sxy/$sxx; my $icpt=$my-$slope*$mx;
    printf "linear fit with p=(t+%.1f)/10: %.2f + %.2f p\n", $off, $icpt, $slope;
}
