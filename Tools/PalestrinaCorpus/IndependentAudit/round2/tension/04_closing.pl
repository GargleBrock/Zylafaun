#!/usr/bin/perl
# Round-2 verifier `tension`: Finding 4 — §2.6 lines 286–290 and T11 (lines 508–513).
# Opening cells 0..11 (mean over movements) and closing cells −0..−11 under three anchors:
#   N  last grid quarter whose Tension is nonzero
#   S  last SOUNDING quarter (from tension_slices: the quarter holding the last sounding tick)
#   G  last row of the quarter grid for the movement
# Also reports how the grid relates to the slices (grid length vs last sounding quarter).
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/';
my (%end, %firstStart);
{
    open(my $fh, '<', $dir.'tension_slices.csv') or die $!;
    my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
    my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
    while (my $l = <$fh>) {
        $l =~ s/\r?\n$//; next unless length $l;
        my @a = split /,/, $l, -1;
        my $f = $a[$ix{File}]; my $e = $a[$ix{Start}] + $a[$ix{DurTicks}];
        $end{$f} = $e if !defined $end{$f} || $e > $end{$f};
        $firstStart{$f} = $a[$ix{Start}] if !defined $firstStart{$f} || $a[$ix{Start}] < $firstStart{$f};
    }
    close $fh;
}
my %q; # file -> array of tension by quarter index
{
    open(my $fh, '<', $dir.'tension_quarters.csv') or die $!;
    my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
    while (my $l = <$fh>) {
        $l =~ s/\r?\n$//; next unless length $l;
        my ($f, $qi, $t) = split /,/, $l, -1;
        $q{$f}[$qi] = $t;
    }
    close $fh;
}
my $nfiles = scalar keys %q;
print "files on the grid: $nfiles\n";
# grid vs slices
my (%rel, $zeroTailFiles, $cells);
my (@openSum, @N, @S, @G, @NminusS);
my %tailLenHist; my %lastValHist;
for my $f (sort keys %q) {
    my @v = @{$q{$f}}; $cells += @v;
    my $lastGrid = $#v;
    my $lastSound = int(($end{$f} - 1) / 192);
    my $lastNZ = $lastGrid; while ($lastNZ >= 0 && $v[$lastNZ] == 0) { $lastNZ--; }
    $rel{$lastGrid - $lastSound}++;
    my $tail = $lastSound - $lastNZ; $tailLenHist{$tail}++;
    for my $k (0..11) { $openSum[$k] += $v[$k] if defined $v[$k]; }
    for my $k (0..11) {
        $N[$k] += $v[$lastNZ - $k] if $lastNZ - $k >= 0;
        $S[$k] += $v[$lastSound - $k] if $lastSound - $k >= 0;
        $G[$k] += $v[$lastGrid - $k] if $lastGrid - $k >= 0;
    }
    $lastValHist{$v[$lastSound]}++;
}
print "grid cells: $cells\n";
print "last grid quarter minus last sounding quarter, histogram: ", join(', ', map { "$_: $rel{$_}" } sort { $a <=> $b } keys %rel), "\n";
print "trailing zero-tension cells after the last nonzero cell, up to the last sounding quarter (histogram): ", join(', ', map { "$_: $tailLenHist{$_}" } sort { $a <=> $b } keys %tailLenHist), "\n";
my $nz = 0; $nz += $tailLenHist{$_} for grep { $_ > 0 } keys %tailLenHist;
print "movements whose last sounding quarter has tension 0: $nz of $nfiles\n";
print "value of the last sounding quarter, top values: ", join(', ', map { "$_ x $lastValHist{$_}" } (sort { $lastValHist{$b} <=> $lastValHist{$a} } keys %lastValHist)[0..7]), "\n";
printf "opening quarters 0..11 (mean over %d movements): %s\n", $nfiles, join(' ', map { sprintf "%.2f", $openSum[$_]/$nfiles } 0..11);
printf "closing -0..-11 from last NONZERO quarter:   %s\n", join(' ', map { sprintf "%.2f", $N[$_]/$nfiles } 0..11);
printf "closing -0..-11 from last SOUNDING quarter:  %s\n", join(' ', map { sprintf "%.2f", $S[$_]/$nfiles } 0..11);
printf "closing -0..-11 from last GRID row:          %s\n", join(' ', map { sprintf "%.2f", $G[$_]/$nfiles } 0..11);
