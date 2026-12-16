#!/usr/bin/perl
# Finding 18 (and Table 5's evaded count): from cadences.csv, the gaps between consecutive completed
# (not evaded) cadences of one movement, in quarters; the median over all gaps and over 4..64 only.
use strict; use warnings;
my $f = shift or die "usage: f18_gaps.pl cadences.csv\n";
open my $in, '<', $f or die "$f: $!";
my $hdr = <$in>; $hdr =~ s/^\xEF\xBB\xBF//; $hdr =~ s/\r?\n$//;
my @h = split /,/, $hdr; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
my (%done, %susp); my ($rows, $completed, $evaded) = (0, 0, 0);
while (<$in>) {
    s/\r?\n$//; next unless length; my @v = split /,/, $_, -1; $rows++;
    my ($file, $tick, $evd, $sp) = map { $v[$ix{$_}] } qw(File Tick Evaded Susp); $susp{$sp}++;
    next if $sp eq 'None';   # suspension cadences only (section 2.7's 9,806 completed / 16,725 evaded)
    if ($evd eq 'True') { $evaded++ } else { $completed++; push @{$done{$file}}, $tick }
}
printf "cadence rows %d (all detected); suspension cadences: completed %d, evaded %d; Susp values: %s\n", $rows, $completed, $evaded, join(', ', map { "$_=$susp{$_}" } sort keys %susp);
my @gaps;
for my $file (keys %done) { my @t = sort { $a <=> $b } @{$done{$file}}; push @gaps, ($t[$_] - $t[$_-1]) / 192 for 1..$#t }
sub pct { my ($p, @s) = @_; $s[int($p * (@s - 1) + 0.5)] }
sub med { my @s = @_; my $n = @s; $n % 2 ? $s[($n-1)/2] : ($s[$n/2-1] + $s[$n/2]) / 2 }
my @s = sort { $a <=> $b } @gaps;
printf "all gaps: n %d, median %g, p10 %g, p90 %g, max %g; movements with a completed cadence %d\n", scalar(@s), med(@s), pct(0.1, @s), pct(0.9, @s), $s[-1], scalar(keys %done);
my @r = grep { $_ >= 4 && $_ <= 64 } @s;  printf "gaps 4..64 q inclusive: n %d, median %g\n", scalar(@r), med(@r);
my @r2 = grep { $_ > 4 && $_ < 64 } @s;   printf "gaps strictly inside (4, 64): n %d, median %g\n", scalar(@r2), med(@r2);
