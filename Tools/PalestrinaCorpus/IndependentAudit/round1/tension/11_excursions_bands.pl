#!/usr/bin/perl
# §2.7 excursions above the ceiling (flat 11.5 and the Ceiling column), gaps; §2.8 band dwells and transitions.
use strict; use warnings;
my $f = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/tension_slices.csv';
open my $fh, '<', $f or die $!;
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/[\r\n]+$//;
my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
my %rows;  # file -> list of [start, dur, tension, ceiling]
my $W = 0;
while (my $l = <$fh>) {
    $l =~ s/[\r\n]+$//; next unless length $l;
    my @c = split /,/, $l, -1;
    my $ce = $c[$i{Ceiling}] eq 'Infinity' ? 9e9 : $c[$i{Ceiling}]+0;
    push @{$rows{$c[0]}}, [$c[$i{Start}]+0, $c[$i{DurTicks}]+0, $c[$i{Tension}]+0, $ce];
    $W += $c[$i{DurTicks}];
}
close $fh;
my $minims = $W/384;
printf "files=%d total minims=%.1f\n", scalar(keys %rows), $minims;

sub pctl { my ($arr, $p) = @_; my @s = sort {$a<=>$b} @$arr; my $n = @s; return undef unless $n; my $r = $p*($n-1); my $lo = int($r); my $hi = $lo+1 > $n-1 ? $n-1 : $lo+1; return $s[$lo] + ($r-$lo)*($s[$hi]-$s[$lo]); }
sub med { my $arr = shift; my @s = sort {$a<=>$b} @$arr; my $n=@s; return $n%2 ? $s[($n-1)/2] : ($s[$n/2-1]+$s[$n/2])/2; }

for my $mode ('flat', 'ceiling') {
    my (@lens, @gaps, $count, $breaks); $count = 0; $breaks = 0;
    for my $file (sort keys %rows) {
        my @r = sort { $a->[0] <=> $b->[0] } @{$rows{$file}};
        my ($inRun, $runStart, $runEnd, $prevEnd, $lastExcEnd) = (0, 0, 0, undef, undef);
        for my $s (@r) {
            my ($st, $du, $t, $ce) = @$s;
            my $above = $mode eq 'flat' ? ($t > 11.5 + 1e-9) : ($t > $ce + 1e-9);
            my $contig = defined $prevEnd && $st == $prevEnd;
            $breaks++ if defined $prevEnd && !$contig;
            if ($inRun && (!$contig || !$above)) {
                push @lens, ($runEnd - $runStart)/192; $count++;
                $inRun = 0; $lastExcEnd = $runEnd;
            }
            if ($above && !$inRun) {
                push @gaps, ($st - $lastExcEnd)/192 if defined $lastExcEnd;
                $inRun = 1; $runStart = $st;
            }
            $runEnd = $st + $du if $above;
            $prevEnd = $st + $du;
        }
        if ($inRun) { push @lens, ($runEnd - $runStart)/192; $count++; }
    }
    my $le2 = grep { $_ <= 2 + 1e-9 } @lens; my $le1 = grep { $_ <= 1 + 1e-9 } @lens;
    printf "\n== excursions, %s ceiling ==\n", $mode;
    printf "count=%d per 100 minims=%.2f per 100 quarters=%.2f median=%.2f q p90=%.2f q max=%.2f q  <=1 minim: %.2f%%  <=1 crotchet: %.2f%%  >1 minim: %.2f%%  (contiguity breaks seen=%d)\n",
        $count, 100*$count/$minims, 100*$count/($W/192), med(\@lens), pctl(\@lens,0.9), (sort {$b<=>$a} @lens)[0], 100*$le2/@lens, 100*$le1/@lens, 100*(1-$le2/@lens), $breaks;
    printf "gaps (n=%d): median=%.2f q p10=%.2f q p90=%.2f q mean=%.2f\n", scalar @gaps, med(\@gaps), pctl(\@gaps,0.1), pctl(\@gaps,0.9), eval { my $s=0; $s+=$_ for @gaps; $s/@gaps };
    # length histogram in quarters (top 12)
    my %hist; $hist{sprintf("%.2f",$_)}++ for @lens;
    print "length histogram (q: count): ", join(' ', map { "$_:$hist{$_}" } (sort {$a<=>$b} keys %hist)[0..(keys %hist > 14 ? 14 : (keys %hist)-1)]), "\n";
}

# ---- §2.8 bands ----
sub band { my $t = shift; return $t < 2 ? 0 : $t < 5 ? 1 : $t <= 11.5+1e-9 ? 2 : $t <= 20+1e-9 ? 3 : 4; }
my @bn = qw(open imperfect triadic charged acute);
my (%dwell, %dwellW, %trans, %transChange, %transTchange, %bandTime);
for my $file (sort keys %rows) {
    my @r = sort { $a->[0] <=> $b->[0] } @{$rows{$file}};
    my ($prevBand, $prevEnd, $prevT, $runStart, $runEnd, $runBand);
    for my $s (@r) {
        my ($st, $du, $t) = @$s; my $b = band($t);
        $bandTime{$b} += $du;
        my $contig = defined $prevEnd && $st == $prevEnd;
        if ($contig) {
            $trans{$prevBand}{$b}++;
            $transChange{$prevBand}{$b}++ if $b != $prevBand;
            $transTchange{$prevBand}{$b}++ if abs($t - $prevT) > 1e-9;
        }
        if (defined $runBand && $contig && $b == $runBand) { $runEnd = $st + $du; }
        else {
            if (defined $runBand) { push @{$dwell{$runBand}}, ($runEnd-$runStart)/192; }
            $runBand = $b; $runStart = $st; $runEnd = $st + $du;
        }
        $prevBand = $b; $prevEnd = $st + $du; $prevT = $t;
    }
    push @{$dwell{$runBand}}, ($runEnd-$runStart)/192 if defined $runBand;
}
print "\n== §2.8 bands: share of time, median dwell (quarters), dwell runs ==\n";
for my $b (0..4) {
    my @d = @{$dwell{$b}};
    # duration-weighted median dwell too
    my @s = sort {$a<=>$b} @d; my $tot=0; $tot+=$_ for @s; my $cum=0; my $wmed;
    for (@s) { $cum += $_; if ($cum >= $tot/2) { $wmed = $_; last; } }
    printf "%-10s share=%.2f%% runs=%d median dwell=%.2f q (dur-weighted median %.2f q) mean=%.2f q\n", $bn[$b], 100*$bandTime{$b}/$W, scalar @d, med(\@d), $wmed, $tot/@d;
}
for my $name ('all contiguous pairs', 'pairs where band changes', 'pairs where tension changes') {
    my $m = $name =~ /^all/ ? \%trans : $name =~ /band/ ? \%transChange : \%transTchange;
    print "\n-- transition matrix: $name (row %) --\n";
    for my $a (0..4) {
        my $tot = 0; $tot += $m->{$a}{$_} // 0 for 0..4;
        printf "%-10s %s  (n=%d)\n", $bn[$a], join(' ', map { sprintf("%5.1f", 100*($m->{$a}{$_}//0)/$tot) } 0..4), $tot;
    }
}
