#!/usr/bin/perl
# §2.6 movement deciles, quarter-grid autocorrelation, opening/closing cells; §2.11 per-movement level and regression; T10 openings.
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/';
my (%rows, %fileEnd, %fileStart);
{
    open my $fh, '<', $dir.'tension_slices.csv' or die $!;
    my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/[\r\n]+$//;
    my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
    while (my $l = <$fh>) {
        $l =~ s/[\r\n]+$//; next unless length $l;
        my @c = split /,/, $l, -1;
        my ($s,$d) = ($c[$i{Start}]+0, $c[$i{DurTicks}]+0);
        push @{$rows{$c[0]}}, [$s, $s+$d, $c[$i{Tension}]+0, $c[$i{Class}], $c[$i{Voices}]+0, $c[$i{MovementPos}]+0, $c[$i{DistinctPitches}]+0];
        $fileEnd{$c[0]} = $s+$d if !defined $fileEnd{$c[0]} || $s+$d > $fileEnd{$c[0]};
        $fileStart{$c[0]} = $s if !defined $fileStart{$c[0]} || $s < $fileStart{$c[0]};
    }
    close $fh;
    $_ = [ sort { $a->[0] <=> $b->[0] } @$_ ] for values %rows;
}
my @files = sort keys %rows; my $NF = @files;
print "files=$NF\n";

# ---- §2.6 deciles ----
my (%dS, %dW, %dT, %dS2, %dW2, %dT2);
for my $f (@files) {
    my $span = $fileEnd{$f};
    for my $r (@{$rows{$f}}) {
        my ($s,$e,$t,$cl,$v,$pos) = @$r;
        # (a) bucket by MovementPos of the slice start
        my $dec = int($pos*10); $dec = 9 if $dec > 9;
        $dS{$dec} += $t*($e-$s); $dW{$dec} += $e-$s; $dT{$dec} += $e-$s if $cl eq 'T';
        # (b) exact time partition of [0, span) into tenths
        for my $k (0..9) {
            my ($a,$b) = ($span*$k/10, $span*($k+1)/10);
            my $ov = ($e < $b ? $e : $b) - ($s > $a ? $s : $a); next if $ov <= 0;
            $dS2{$k} += $t*$ov; $dW2{$k} += $ov; $dT2{$k} += $ov if $cl eq 'T';
        }
    }
}
print "\n== §2.6 deciles (a: by MovementPos of slice start; b: exact time partition) ==\n";
print "a mean: ", join(' ', map { sprintf("%.2f", $dS{$_}/$dW{$_}) } 0..9), "\n";
print "a triad%: ", join(' ', map { sprintf("%.2f", 100*$dT{$_}/$dW{$_}) } 0..9), "\n";
print "b mean: ", join(' ', map { sprintf("%.2f", $dS2{$_}/$dW2{$_}) } 0..9), "\n";
print "b triad%: ", join(' ', map { sprintf("%.2f", 100*$dT2{$_}/$dW2{$_}) } 0..9), "\n";
exit 0 if $ARGV[0] && $ARGV[0] eq 'deciles-only';

# ---- quarter grid from tension_quarters.csv ----
my %Q;
{
    open my $fh, '<', $dir.'tension_quarters.csv' or die $!;
    my $hdr = <$fh>;
    while (my $l = <$fh>) { $l =~ s/[\r\n]+$//; next unless length $l; my ($f,$q,$t) = split /,/, $l; $Q{$f}[$q] = $t+0; }
    close $fh;
}
# how was the grid built? compare with slice-derived quarter means (silence as 0 over 192 ticks)
{
    my ($cmp, $mis, $misSound) = (0,0,0); my @ex;
    for my $f (@files) {
        my $r = $rows{$f}; my $nq = scalar @{$Q{$f}};
        my $k = 0;
        for my $q (0..$nq-1) {
            my ($a,$b) = ($q*192, ($q+1)*192); my ($w,$s) = (0,0);
            while ($k > 0 && $r->[$k-1][1] > $a) { $k-- }
            for (my $j = $k; $j < @$r; $j++) { my ($st,$en,$t) = @{$r->[$j]}; last if $st >= $b; my $ov = ($en<$b?$en:$b)-($st>$a?$st:$a); next if $ov<=0; $w+=$ov; $s+=$t*$ov; }
            while ($k < @$r && $r->[$k][1] <= $b) { $k++ }
            my $full = $s/192; my $sound = $w ? $s/$w : 0;
            $cmp++;
            $mis++ if abs($full - $Q{$f}[$q]) > 0.0051;
            $misSound++ if abs($sound - $Q{$f}[$q]) > 0.0051;
            push @ex, sprintf("%s q=%d grid=%.3f full=%.3f sound=%.3f w=%d", $f, $q, $Q{$f}[$q], $full, $sound, $w) if abs($full - $Q{$f}[$q]) > 0.0051 && @ex < 6;
        }
    }
    print "\n== tension_quarters.csv construction check: compared=$cmp; mismatches vs silence-as-zero-over-192 = $mis; vs sounding-only mean = $misSound\n";
    print "$_\n" for @ex;
}

# ---- autocorrelation ----
print "\n== autocorrelation on the quarter grid, lags 1..12 ==\n";
for my $variant ('all rows', 'drop final row') {
    my (%num, %den, %sumW, %rUnw, %nUnw, %pearson);
    for my $f (@files) {
        my @x = @{$Q{$f}}; pop @x if $variant eq 'drop final row';
        my $n = @x; next if $n < 14;
        my $m = 0; $m += $_ for @x; $m /= $n;
        my $v = 0; $v += ($_-$m)**2 for @x; next if $v == 0;
        for my $k (1..12) {
            my $c = 0; $c += ($x[$_]-$m)*($x[$_+$k]-$m) for 0..$n-$k-1;
            my $r = $c/$v;
            $num{$k} += $r*$n; $sumW{$k} += $n; $rUnw{$k} += $r; $nUnw{$k}++;
            # Pearson between lagged subseries
            my @a = @x[0..$n-$k-1]; my @b = @x[$k..$n-1];
            my ($ma,$mb)=(0,0); $ma+=$_ for @a; $mb+=$_ for @b; $ma/=@a; $mb/=@b;
            my ($sab,$saa,$sbb)=(0,0,0); for (0..$#a) { $sab+=($a[$_]-$ma)*($b[$_]-$mb); $saa+=($a[$_]-$ma)**2; $sbb+=($b[$_]-$mb)**2; }
            my $p = ($saa>0 && $sbb>0) ? $sab/sqrt($saa*$sbb) : 0; $pearson{$k} += $p*$n;
        }
    }
    printf "%s: ACF length-weighted: %s\n", $variant, join(' ', map { sprintf("%.2f", $num{$_}/$sumW{$_}) } 1..12);
    printf "%s: ACF unweighted:      %s\n", $variant, join(' ', map { sprintf("%.2f", $rUnw{$_}/$nUnw{$_}) } 1..12);
    printf "%s: Pearson weighted:    %s\n", $variant, join(' ', map { sprintf("%.2f", $pearson{$_}/$sumW{$_}) } 1..12);
}

# ---- opening and closing cells ----
print "\n== opening: mean over movements of the quarter-grid tension at quarters 0..11 ==\n";
{
    my (@s, @n);
    for my $f (@files) { for my $q (0..11) { next unless defined $Q{$f}[$q]; $s[$q] += $Q{$f}[$q]; $n[$q]++; } }
    print join(' ', map { sprintf("%.2f", $s[$_]/$n[$_]) } 0..11), "  (n at q0=$n[0], q11=$n[11])\n";
}
print "== closing: counting back from the last sounding quarter (L = floor((lastEnd-1)/192)) ==\n";
{
    my (@s, @n, @s2, @n2, @s3, @n3);
    for my $f (@files) {
        my $L = int(($fileEnd{$f}-1)/192);
        for my $k (0..11) { my $q = $L-$k; next if $q < 0; $s[$k] += $Q{$f}[$q]; $n[$k]++; }
        my $L2 = scalar(@{$Q{$f}}) - 1;   # the last grid row
        for my $k (0..11) { my $q = $L2-$k; next if $q < 0; $s2[$k] += $Q{$f}[$q]; $n2[$k]++; }
        my $L3 = $L2; while ($L3 > 0 && $Q{$f}[$L3] == 0) { $L3-- }   # last nonzero row
        for my $k (0..11) { my $q = $L3-$k; next if $q < 0; $s3[$k] += $Q{$f}[$q]; $n3[$k]++; }
    }
    print "from last sounding quarter: ", join(' ', map { sprintf("%.2f", $s[$_]/$n[$_]) } 0..11), "\n";
    print "from last grid row:         ", join(' ', map { sprintf("%.2f", $s2[$_]/$n2[$_]) } 0..11), "\n";
    print "from last nonzero row:      ", join(' ', map { sprintf("%.2f", $s3[$_]/$n3[$_]) } 0..11), "\n";
}

# ---- §2.11 per movement ----
print "\n== §2.11 per-movement level ==\n";
my (@mt, @mv, @mx, %byVoices);
for my $f (@files) {
    my ($w,$s,$sv,$sx) = (0,0,0,0);
    for my $r (@{$rows{$f}}) { my $d = $r->[1]-$r->[0]; $w+=$d; $s+=$r->[2]*$d; $sv+=$r->[4]*$d; $sx+=$d if $r->[3] eq 'X'; }
    push @mt, $s/$w; push @mv, $sv/$w; push @mx, $sx/$w;
}
sub med { my @s = sort {$a<=>$b} @{$_[0]}; my $n=@s; return $n%2 ? $s[($n-1)/2] : ($s[$n/2-1]+$s[$n/2])/2; }
sub mean { my $s=0; $s+=$_ for @{$_[0]}; $s/@{$_[0]} }
sub sd { my ($a,$ddof)=@_; my $m=mean($a); my $v=0; $v+=($_-$m)**2 for @$a; sqrt($v/(@$a-$ddof)) }
sub corr { my ($a,$b)=@_; my ($ma,$mb)=(mean($a),mean($b)); my ($sab,$saa,$sbb)=(0,0,0); for (0..$#$a) { $sab+=($a->[$_]-$ma)*($b->[$_]-$mb); $saa+=($a->[$_]-$ma)**2; $sbb+=($b->[$_]-$mb)**2; } $sab/sqrt($saa*$sbb) }
my @sorted = sort {$a<=>$b} @mt;
printf "per-movement mean tension: median=%.2f min=%.2f max=%.2f sd(pop)=%.2f sd(sample)=%.2f mean=%.2f\n", med(\@mt), $sorted[0], $sorted[-1], sd(\@mt,0), sd(\@mt,1), mean(\@mt);
printf "r(mean tension, mean voices)=%.3f  r(mean tension, X share)=%.3f  r(voices, X share)=%.3f\n", corr(\@mt,\@mv), corr(\@mt,\@mx), corr(\@mv,\@mx);
# OLS: t = b0 + b1 v + b2 x  (normal equations)
{
    my $n = @mt; my ($Sv,$Sx,$St,$Svv,$Sxx,$Svx,$Svt,$Sxt)=(0)x8;
    for (0..$n-1) { my ($v,$x,$t)=($mv[$_],$mx[$_],$mt[$_]); $Sv+=$v; $Sx+=$x; $St+=$t; $Svv+=$v*$v; $Sxx+=$x*$x; $Svx+=$v*$x; $Svt+=$v*$t; $Sxt+=$x*$t; }
    # solve 3x3: [n Sv Sx; Sv Svv Svx; Sx Svx Sxx] b = [St; Svt; Sxt]
    my @A = ([$n,$Sv,$Sx,$St],[$Sv,$Svv,$Svx,$Svt],[$Sx,$Svx,$Sxx,$Sxt]);
    for my $c (0..2) { my $p = $c; for my $r2 ($c+1..2) { $p = $r2 if abs($A[$r2][$c]) > abs($A[$p][$c]); } @A[$c,$p] = @A[$p,$c];
        for my $r2 (0..2) { next if $r2==$c; my $fct = $A[$r2][$c]/$A[$c][$c]; $A[$r2][$_] -= $fct*$A[$c][$_] for 0..3; } }
    my @b = map { $A[$_][3]/$A[$_][$_] } 0..2;
    my ($ssr,$sst)=(0,0); my $mt_ = mean(\@mt);
    for (0..$n-1) { my $pred = $b[0]+$b[1]*$mv[$_]+$b[2]*$mx[$_]; $ssr += ($mt[$_]-$pred)**2; $sst += ($mt[$_]-$mt_)**2; }
    printf "OLS: mean tension = %.2f + %.2f * voices + %.2f * Xshare ; residual sd(pop)=%.2f sd(n-3)=%.2f ; R^2=%.3f (doc 88%%) ; 1-(0.54/1.56)^2=%.3f\n", @b, sqrt($ssr/$n), sqrt($ssr/($n-3)), 1-$ssr/$sst, 1-(0.54/1.56)**2;
}

# ---- T10 openings ----
print "\n== T10 openings ==\n";
{
    my ($v1,$dp1,$u,$noT)=(0,0,0,0); my @firstT;
    for my $f (@files) {
        my $r = $rows{$f}; my $first = $r->[0];
        $v1++ if $first->[4] == 1; $dp1++ if $first->[6] == 1; $u++ if $first->[3] eq 'U';
        my $found; for my $s (@$r) { if ($s->[3] eq 'T') { $found = $s->[0]; last; } }
        if (defined $found) { push @firstT, $found/192; } else { $noT++; }
    }
    printf "first slice: Voices==1 %d (%.1f%%); DistinctPitches==1 %d (%.1f%%); Class U %d (%.1f%%)\n", $v1, 100*$v1/$NF, $dp1, 100*$dp1/$NF, $u, 100*$u/$NF;
    my @s = sort {$a<=>$b} @firstT; my $r9 = 0.9*($#s); my $lo=int($r9);
    printf "first complete triad: median=%.1f q p90=%.1f q max=%.1f q (n=%d, movements with no triad=%d)\n", med(\@firstT), $s[$lo]+($r9-$lo)*($s[$lo+1>$#s?$#s:$lo+1]-$s[$lo]), $s[-1], scalar @firstT, $noT;
    # also: first slice with Voices==1 at tick 0?
    my $late = grep { $rows{$_}[0][0] > 0 } @files; print "movements whose first slice starts after tick 0: $late\n";
}
