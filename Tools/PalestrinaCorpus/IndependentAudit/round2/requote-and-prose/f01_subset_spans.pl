#!/usr/bin/perl
# Finding 1: distribution of DurQuarters in subset_spans.csv (reduced-texture spans).
# Median stated in quarters, in 4/2 bars (8 quarters) and in old 4/4 transcription bars (4 quarters).
use strict; use warnings;
my $f = shift or die "usage: f01_subset_spans.pl subset_spans.csv\n";
open my $in, '<', $f or die "$f: $!";
my $hdr = <$in>; $hdr =~ s/^\xEF\xBB\xBF//; $hdr =~ s/\r?\n$//;
my @h = split /,/, $hdr; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
die "no DurQuarters column\n" unless exists $ix{DurQuarters};
my @d;
while (<$in>) { s/\r?\n$//; next unless length; my @v = split /,/, $_, -1; push @d, $v[$ix{DurQuarters}] + 0; }
close $in;
@d = sort { $a <=> $b } @d;
my $n = @d;
my $med = $n % 2 ? $d[($n-1)/2] : ($d[$n/2-1] + $d[$n/2]) / 2;
my $p90 = $d[int(0.9 * ($n-1) + 0.5)];
printf "spans %d  min %g  median %g  (two middle values %g, %g)  p90 %g  max %g\n",
    $n, $d[0], $med, $d[int(($n-1)/2)], $d[int($n/2)], $p90, $d[-1];
printf "median = %.3f bars of 4/2 (8 q per bar); = %.3f bars of the old 4/4 transcription (4 q per bar)\n", $med/8, $med/4;
my $ge16 = grep { $_ >= 16 } @d;
printf "spans >= 16 q (two 4/2 bars): %d; shorter: %d\n", $ge16, $n - $ge16;
my %hist; $hist{$_}++ for @d;
print "histogram (q:count) up to 48 q: ", join(' ', map { "$_:$hist{$_}" } grep { $_ <= 48 } sort { $a <=> $b } keys %hist), "\n";
