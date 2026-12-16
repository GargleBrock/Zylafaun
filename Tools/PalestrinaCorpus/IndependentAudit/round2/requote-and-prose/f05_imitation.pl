#!/usr/bin/perl
# Finding 5: positional_entries.csv (Table 4's population) against imitation_entries.csv (section 9's).
# Reads a point of imitation as a Cluster holding two or more entries of one movement; joins the two
# files on File+Rank+Tick and cross-tabulates Table 4's Imitative flag against membership of a point.
use strict; use warnings;
my ($pos, $imi) = @ARGV;
die "usage: f05_imitation.pl positional_entries.csv imitation_entries.csv\n" unless $pos && $imi;

open my $in, '<', $imi or die "$imi: $!";
my $hdr = <$in>; $hdr =~ s/^\xEF\xBB\xBF//; $hdr =~ s/\r?\n$//;
my @h = split /,/, $hdr; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
my (%size, %key2cluster, %clusterTicks); my $rows = 0;
while (<$in>) {
    s/\r?\n$//; next unless length; my @v = split /,/, $_, -1; $rows++;
    my ($f, $r, $t, $c) = ($v[$ix{File}], $v[$ix{Rank}], $v[$ix{Tick}], $v[$ix{Cluster}]);
    my $ck = "$f\t$c"; $size{$ck}++; $key2cluster{"$f\t$r\t$t"} = $ck; push @{$clusterTicks{$ck}}, $t;
}
close $in;
my ($points, $participating, $single) = (0, 0, 0);
for my $ck (keys %size) { if ($size{$ck} >= 2) { $points++; $participating += $size{$ck} } else { $single++ } }
printf "imitation_entries rows %d; clusters %d; points (clusters of >= 2 entries) %d holding %d entries (%.2f%% of rows); singletons %d\n",
    $rows, scalar(keys %size), $points, $participating, 100*$participating/$rows, $single;
my @sz = sort { $a <=> $b } map { $size{$_} } grep { $size{$_} >= 2 } keys %size;
printf "entries per point: median %d, max %d\n", $sz[int(@sz/2)], $sz[-1];
my ($maxgap, %gapHist) = (0);
for my $ck (keys %clusterTicks) {
    my @t = sort { $a <=> $b } @{$clusterTicks{$ck}};
    for my $i (1..$#t) {
        my $g = $t[$i] - $t[$i-1]; $maxgap = $g if $g > $maxgap;
        $gapHist{ $g <= 6144 ? 'up to 32 q' : ($g <= 12288 ? '32 to 64 q' : 'over 64 q') }++;
    }
}
printf "consecutive gaps inside a cluster: max %d ticks = %.1f quarters; %s\n", $maxgap, $maxgap/192,
    join(', ', map { "$_: " . ($gapHist{$_} // 0) } ('up to 32 q', '32 to 64 q', 'over 64 q'));

open my $pin, '<', $pos or die "$pos: $!";
$hdr = <$pin>; $hdr =~ s/^\xEF\xBB\xBF//; $hdr =~ s/\r?\n$//;
@h = split /,/, $hdr; my %px; $px{$h[$_]} = $_ for 0..$#h;
my (%tab, %flag); my $prow = 0;
while (<$pin>) {
    s/\r?\n$//; next unless length; my @v = split /,/, $_, -1; $prow++;
    my ($f, $r, $t, $im) = ($v[$px{File}], $v[$px{Rank}], $v[$px{Tick}], $v[$px{Imitative}]);
    $flag{$im}++;
    my $ck = $key2cluster{"$f\t$r\t$t"};
    my $status = !defined $ck ? 'not in imitation_entries' : ($size{$ck} >= 2 ? 'in a point' : 'singleton');
    $tab{"$im\t$status"}++;
}
printf "positional_entries rows %d; Imitative flag: %s\n", $prow, join(', ', map { "$_=$flag{$_}" } sort keys %flag);
printf "  Imitative=%-5s and %-25s %6d\n", split(/\t/, $_), $tab{$_} for sort keys %tab;
