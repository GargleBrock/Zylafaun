#!/usr/bin/perl
# §2.5 variants: gap histogram at the filter edges; tenth means by quarter-grid cells (tension_quarters.csv) assigned to tenths;
# tenth means by slice-start assignment. §2.7 gap CDF around 12-13 quarters.
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/';
my %Q;
{ open my $fh, '<', $dir.'tension_quarters.csv' or die $!; my $hdr = <$fh>;
  while (my $l = <$fh>) { $l =~ s/[\r\n]+$//; next unless length $l; my ($f,$q,$t) = split /,/, $l; $Q{$f}[$q] = $t+0; } close $fh; }
my %rows;
{ open my $fh, '<', $dir.'tension_slices.csv' or die $!;
  my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/[\r\n]+$//; my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
  while (my $l = <$fh>) { $l =~ s/[\r\n]+$//; next unless length $l; my @c = split /,/, $l, -1;
    push @{$rows{$c[0]}}, [$c[$i{Start}]+0, $c[$i{Start}]+$c[$i{DurTicks}], $c[$i{Tension}]+0]; }
  close $fh; $_ = [ sort { $a->[0] <=> $b->[0] } @$_ ] for values %rows; }
my %cad;
{ open my $fh, '<', $dir.'cadences.csv' or die $!;
  my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/[\r\n]+$//; my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
  while (my $l = <$fh>) { $l =~ s/[\r\n]+$//; next unless length $l; my @c = split /,/, $l, -1;
    next if $c[$i{Evaded}] eq 'True' || $c[$i{Susp}] eq 'None'; $cad{$c[0]}{$c[$i{Tick}]+0} = 1; }
  close $fh; }
my %gapHist; my (%tS,%tN,%sS,%sW);
for my $f (keys %cad) {
    my @ticks = sort { $a<=>$b } keys %{$cad{$f}};
    for my $k (1..$#ticks) {
        my ($a,$b) = ($ticks[$k-1], $ticks[$k]); my $q = ($b-$a)/192;
        $gapHist{$q}++ if $q < 8 || ($q > 60 && $q < 72);
        next unless $q >= 4 && $q <= 64;
        # quarter cells: q index from floor(a/192) to floor((b-1)/192)
        my $qa = int($a/192); my $qb = int(($b-1)/192);
        for my $qi ($qa..$qb) { my $pos = ($qi*192 - $a)/($b-$a); $pos = 0 if $pos < 0; my $t = int($pos*10); $t = 9 if $t > 9; next unless defined $Q{$f}[$qi]; $tS{$t} += $Q{$f}[$qi]; $tN{$t}++; }
        # slices by start position
        for my $s (@{$rows{$f}}) { next if $s->[1] <= $a; last if $s->[0] >= $b; my $pos = (($s->[0] > $a ? $s->[0] : $a) - $a)/($b-$a); my $t = int($pos*10); $t = 9 if $t > 9; my $d = ($s->[1] < $b ? $s->[1] : $b) - ($s->[0] > $a ? $s->[0] : $a); $sS{$t} += $s->[2]*$d; $sW{$t} += $d; }
    }
}
print "gap histogram near the edges (quarters: count): ", join(' ', map { "$_:$gapHist{$_}" } sort { $a<=>$b } keys %gapHist), "\n";
print "tenth means by quarter cells (unweighted cells): ", join(' ', map { sprintf("%.2f", $tS{$_}/$tN{$_}) } 0..9), "\n";
print "tenth means by slice start position (time-weighted): ", join(' ', map { sprintf("%.2f", $sS{$_}/$sW{$_}) } 0..9), "\n";
print "doc: 7.98 9.41 9.95 10.16 10.63 10.41 11.09 11.40 12.20 11.96\n";

# §2.7 gap CDF
my @gaps;
for my $f (keys %rows) {
    my ($inRun,$lastEnd,$prevEnd);
    for my $s (@{$rows{$f}}) { my ($st,$en,$t)=@$s; my $above = $t > 11.5+1e-9; my $contig = defined $prevEnd && $st == $prevEnd;
        if ($inRun && (!$contig || !$above)) { $inRun = 0; }
        if ($above && !$inRun) { push @gaps, ($st-$lastEnd)/192 if defined $lastEnd; $inRun = 1; }
        $lastEnd = $en if $above; $prevEnd = $en; }
}
my @s = sort {$a<=>$b} @gaps; my $n = @s;
for my $v (12, 12.5, 13) { my $c = grep { $_ <= $v+1e-9 } @s; printf "gap CDF at %.1f q: %.4f\n", $v, $c/$n; }
printf "gap p90 nearest-rank: %.2f ; index 0.9*(n-1)=%.1f -> values %.2f %.2f\n", $s[int(0.9*$n+0.5)-1], 0.9*($n-1), $s[int(0.9*($n-1))], $s[int(0.9*($n-1))+1];
