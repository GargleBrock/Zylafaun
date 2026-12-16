#!/usr/bin/perl
# §2.1 distribution, §2.2 metric grid, §2.3 attack simultaneity, §2.11 per-voice means,
# T15 threshold, triad table check, §4(b) ceilings, §4(c) ceiling raises. All from tension_slices.csv.
use strict; use warnings;
my $f = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/tension_slices.csv';
open my $fh, '<', $f or die $!;
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/[\r\n]+$//;
my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
my (@T, @D, @CL, @Q, @INV, @BC, @AT, @V, @DP, @CE, @IB);
while (my $l = <$fh>) {
    $l =~ s/[\r\n]+$//; next unless length $l;
    my @c = split /,/, $l, -1;
    push @T, $c[$i{Tension}]+0; push @D, $c[$i{DurTicks}]+0; push @CL, $c[$i{Class}];
    push @Q, $c[$i{Quality}]; push @INV, $c[$i{Inversion}]; push @BC, $c[$i{BeatClass}];
    push @AT, $c[$i{Attacks}]+0; push @V, $c[$i{Voices}]+0; push @DP, $c[$i{DistinctPitches}]+0;
    push @CE, ($c[$i{Ceiling}] eq 'Infinity' ? 9e9 : $c[$i{Ceiling}]+0); push @IB, $c[$i{InBlock}];
}
close $fh;
my $N = scalar @T; my $W = 0; $W += $_ for @D;
printf "slices=%d total ticks=%d quarters=%.1f minims=%.1f\n", $N, $W, $W/192, $W/384;

sub wstats {   # indices -> weighted mean, sd, percentiles, max
    my ($idx, $ps) = @_;
    my ($w, $s, $s2) = (0,0,0);
    for my $k (@$idx) { $w += $D[$k]; $s += $T[$k]*$D[$k]; $s2 += $T[$k]*$T[$k]*$D[$k]; }
    return undef if $w == 0;
    my $mean = $s/$w; my $var = $s2/$w - $mean*$mean; $var = 0 if $var < 0;
    my @sorted = sort { $T[$a] <=> $T[$b] } @$idx;
    my %pct; my $cum = 0; my @want = @$ps; my $max = $T[$sorted[-1]];
    for my $k (@sorted) {
        $cum += $D[$k];
        while (@want && $cum >= $want[0]*$w - 1e-9) { $pct{shift @want} = $T[$k]; }
        last unless @want;
    }
    return { w=>$w, mean=>$mean, sd=>sqrt($var), pct=>\%pct, max=>$max };
}
sub share_above { my ($idx, $thr) = @_; my ($w,$a)=(0,0); for my $k (@$idx) { $w+=$D[$k]; $a+=$D[$k] if $T[$k] > $thr + 1e-9; } return $w ? 100*$a/$w : undef; }

my @all = 0..$N-1;
my @ps = (0.10,0.25,0.50,0.75,0.90,0.99);
print "\n== §2.1 distribution ==\n";
for my $name ('all sounding time', 'measurable only (DistinctPitches>=2)') {
    my @idx = $name =~ /^all/ ? @all : grep { $DP[$_] >= 2 } @all;
    my $st = wstats(\@idx, \@ps);
    printf "%-38s mean=%.2f sd=%.2f p10=%.2f p25=%.2f p50=%.2f p75=%.2f p90=%.2f p99=%.2f max=%.2f\n", $name, $st->{mean}, $st->{sd}, map({ $st->{pct}{$_} } @ps), $st->{max};
}
my @one = grep { $DP[$_] < 2 } @all; my $w1 = 0; $w1 += $D[$_] for @one;
printf "fewer than two distinct pitches: %d slices, %.2f%% of sounding time (doc 1.9%%, 3,001)\n", scalar(@one), 100*$w1/$W;
printf "above 11.5 (flat): %.2f%% of sounding time (doc 19.5%%)\n", share_above(\@all, 11.5);
my ($wc) = (0); for my $k (@all) { $wc += $D[$k] if $T[$k] > $CE[$k] + 1e-9; }
printf "above cardinality-aware Ceiling column: %.2f%% (doc 18.6%%)\n", 100*$wc/$W;

print "\n== §2.1 by class ==\n";
my %byclass; push @{$byclass{$CL[$_]}}, $_ for @all;
for my $c (sort { 0 } qw(T X D-imperfect D-open U D-dissonant)) {
    my $st = wstats($byclass{$c}, [0.5,0.9]);
    printf "%-12s share=%.2f%% mean=%.2f median=%.2f p90=%.2f max=%.2f slices=%d\n", $c, 100*$st->{w}/$W, $st->{mean}, $st->{pct}{0.5}, $st->{pct}{0.9}, $st->{max}, scalar @{$byclass{$c}};
}
my @tri = @{$byclass{T}}; my $wT = 0; $wT += $D[$_] for @tri;
my $wTle = 0; $wTle += $D[$_] for grep { $T[$_] <= 11.5 + 1e-9 } @tri;
printf "complete-triad time at or below 11.5: %.2f%% (doc 96.2%%)\n", 100*$wTle/$wT;
print "\n== triad quality / inversion (share of triad time; distinct tension values) ==\n";
my (%qw, %qiw, %qiv, %qiAbove);
for my $k (@tri) { $qw{$Q[$k]} += $D[$k]; $qiw{"$Q[$k]|$INV[$k]"} += $D[$k]; $qiv{"$Q[$k]|$INV[$k]"}{$T[$k]} += $D[$k]; $qiAbove{"$Q[$k]|$INV[$k]"} += $D[$k] if $T[$k] > 11.5+1e-9; }
for my $q (sort keys %qw) { printf "%-4s %.3f%% of triad time = %.3f%% of all sounding time\n", $q, 100*$qw{$q}/$wT, 100*$qw{$q}/$W; }
for my $qi (sort keys %qiw) {
    my @vals = sort { $a <=> $b } keys %{$qiv{$qi}};
    printf "%-12s %.3f%% of triad time, %.3f%% of its quality; above 11.5 = %.3f%% of all time; values: %s\n", $qi, 100*$qiw{$qi}/$wT, 100*$qiw{$qi}/$qw{(split /\|/, $qi)[0]}, 100*$qiAbove{$qi}/$W, join(' ', map { sprintf("%.2f(%.1f%%)", $_, 100*$qiv{$qi}{$_}/$qiw{$qi}) } @vals);
}
{ my @dim = grep { $Q[$_] eq 'dim' } @tri; my $st = wstats(\@dim, [0.5]); printf "diminished mean=%.2f (doc 14.8)\n", $st->{mean}; }
my $wTab = 0; $wTab += $D[$_] for grep { $T[$_] > 11.5+1e-9 } @tri;
printf "triad time above 11.5: %.2f%% of triad time = %.2f%% of all sounding time (doc T15 says '3.8%% of all sounding time')\n", 100*$wTab/$wT, 100*$wTab/$W;

print "\n== §2.2 metric grid ==\n";
my %bybc; push @{$bybc{$BC[$_]}}, $_ for @all;
my $wAbove = 0; $wAbove += $D[$_] for grep { $T[$_] > 11.5+1e-9 } @all;
for my $b (qw(strong weak off)) {
    my $st = wstats($bybc{$b}, [0.9]);
    my $ab = 0; $ab += $D[$_] for grep { $T[$_] > 11.5+1e-9 } @{$bybc{$b}};
    printf "%-7s share=%.2f%% mean=%.2f p90=%.2f above11.5=%.2f%% ; share of all above-ceiling time=%.2f%%\n", $b, 100*$st->{w}/$W, $st->{mean}, $st->{pct}{0.9}, 100*$ab/$st->{w}, 100*$ab/$wAbove;
    my @struck = grep { $AT[$_] >= 1 } @{$bybc{$b}}; my $sts = wstats(\@struck, [0.9]);
    printf "   struck only: mean=%.2f above=%.2f%% (n=%d)\n", $sts->{mean}, share_above(\@struck, 11.5), scalar @struck;
}
{ my @s = grep { $AT[$_] >= 1 } @all; my @r = grep { $AT[$_] == 0 } @all;
  my $a = wstats(\@s, [0.5]); my $b = wstats(\@r, [0.5]);
  printf "struck (Attacks>=1): mean=%.2f above=%.2f%% n=%d ; released (Attacks=0): mean=%.2f above=%.2f%% n=%d\n", $a->{mean}, share_above(\@s,11.5), scalar @s, $b->{mean}, share_above(\@r,11.5), scalar @r;
  # event-weighted alternative
  my ($se,$sa,$re,$ra)=(0,0,0,0); $se+=$T[$_] for @s; $sa++ for grep {$T[$_]>11.5+1e-9} @s; $re+=$T[$_] for @r; $ra++ for grep {$T[$_]>11.5+1e-9} @r;
  printf "   event-weighted: struck mean=%.2f above=%.2f%% ; released mean=%.2f above=%.2f%%\n", $se/@s, 100*$sa/@s, $re/@r, 100*$ra/@r;
}

print "\n== §2.3 attack simultaneity ==\n";
my %byat; for my $k (@all) { next if $AT[$k] == 0; my $g = $AT[$k] >= 5 ? '5+' : $AT[$k]; push @{$byat{$g}}, $k; }
my $totev = 0; $totev += scalar @{$byat{$_}} for keys %byat;
print "events total=$totev (doc 296,509)\n";
for my $g (1,2,3,4,'5+') {
    my @idx = @{$byat{$g}}; my $n = scalar @idx;
    my ($se, $le, $lc, $lcw) = (0,0,0,0); my $st = wstats(\@idx,[0.5]);
    for my $k (@idx) { $se += $T[$k]; $le++ if $T[$k] <= 11.5+1e-9; $lc++ if $T[$k] <= $CE[$k]+1e-9; }
    printf "k=%-3s events=%d  event-mean=%.2f dur-mean=%.2f  <=11.5: %.1f%% (resid %.3f)  <=Ceiling col: %.1f%%\n", $g, $n, $se/$n, $st->{mean}, 100*$le/$n, 1-$le/$n, 100*$lc/$n;
}

print "\n== §2.11 per number of voices sounding (duration-weighted mean) ==\n";
my %byv; push @{$byv{$V[$_]}}, $_ for @all;
for my $v (sort {$a<=>$b} keys %byv) { my $st = wstats($byv{$v},[0.5]); printf "voices=%d mean=%.2f share=%.2f%% slices=%d\n", $v, $st->{mean}, 100*$st->{w}/$W, scalar @{$byv{$v}}; }

print "\n== T15 threshold between T and X (duration-weighted balanced accuracy) ==\n";
my @X = @{$byclass{X}}; my $wX = 0; $wX += $D[$_] for @X;
my %tT; $tT{$T[$_]} += $D[$_] for @tri; my %tX; $tX{$T[$_]} += $D[$_] for @X;
my %vals = (%tT, %tX); my ($best, $bestAcc) = (undef, -1); my %acc;
my ($cT, $cX) = (0,0);
for my $v (sort {$a<=>$b} keys %vals) {
    $cT += $tT{$v} // 0; $cX += $tX{$v} // 0;  # T at or below v, X at or below v
    my $acc = 0.5*($cT/$wT) + 0.5*(1 - $cX/$wX); $acc{$v} = $acc;
    if ($acc > $bestAcc) { $bestAcc = $acc; $best = $v; }
}
printf "best threshold (T <= thr, X > thr): %.2f balanced accuracy %.2f%%\n", $best, 100*$bestAcc;
for my $thr (10.6, 10.7, 11.1, 11.5) {
    my ($a,$b)=(0,0); $a += $D[$_] for grep { $T[$_] <= $thr+1e-9 } @tri; $b += $D[$_] for grep { $T[$_] > $thr+1e-9 } @X;
    printf "thr=%.1f: triad time <= thr %.2f%%, X time > thr %.2f%%, balanced %.2f%%\n", $thr, 100*$a/$wT, 100*$b/$wX, 50*($a/$wT + $b/$wX);
}

print "\n== §4(c) ceiling raises: newly admitted share of all sounding time (11.5 < T <= R) ==\n";
for my $R (12.5, 14.0, 15.0, 15.5) {
    my %w; my $tot = 0;
    for my $k (@all) { next unless $T[$k] > 11.5+1e-9 && $T[$k] <= $R+1e-9; $w{$CL[$k]} += $D[$k]; $tot += $D[$k]; }
    printf "R=%.1f newly admitted=%.2f%%  X=%.2f  T=%.2f  other classes: %s\n", $R, 100*$tot/$W, 100*($w{X}//0)/$W, 100*($w{T}//0)/$W, join(' ', map { sprintf("%s=%.3f", $_, 100*$w{$_}/$W) } grep { $_ ne 'X' && $_ ne 'T' } sort keys %w);
}

print "\n== band shares (§2.8) ==\n";
my %band; for my $k (@all) { my $t = $T[$k]; my $b = $t < 2 ? 'open' : $t < 5 ? 'imperfect' : $t <= 11.5+1e-9 ? 'triadic' : $t <= 20+1e-9 ? 'charged' : 'acute'; $band{$b} += $D[$k]; }
printf "%-10s %.2f%%\n", $_, 100*$band{$_}/$W for qw(open imperfect triadic charged acute);
my %band2; for my $k (@all) { my $t = $T[$k]; my $b = $t < 2 ? 'open' : $t < 5 ? 'imperfect' : $t < 11.5-1e-9 ? 'triadic' : $t < 20-1e-9 ? 'charged' : 'acute'; $band2{$b} += $D[$k]; }
print "(upper bounds exclusive instead): ", join(' ', map { sprintf("%s=%.2f%%", $_, 100*$band2{$_}/$W) } qw(open imperfect triadic charged acute)), "\n";
