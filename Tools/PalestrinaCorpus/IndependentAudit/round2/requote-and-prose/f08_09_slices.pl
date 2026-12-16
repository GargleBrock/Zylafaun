#!/usr/bin/perl
# Findings 7, 8, 9: one pass over slices.csv. Counts the slices (297,556 or 297,565?), finds each
# movement's first slice (how many open on one voice; how many on class U), and sums diminished-triad
# time by inversion (90.2% or 90.3% first inversion?).
use strict; use warnings;
my $f = shift or die "usage: f08_09_slices.pl slices.csv\n";
open my $in, '<', $f or die "$f: $!";
my $hdr = <$in>; $hdr =~ s/^\xEF\xBB\xBF//; $hdr =~ s/\r?\n$//;
my @h = split /,/, $hdr; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
my $rows = 0; my (%firstTick, %firstVoices, %firstClass);
my ($soundTicks, $allTicks, $triadTicks, $dimTicks) = (0, 0, 0, 0); my (%dimInv, %dimInvSlices, %classTicks, %dimRuns);
my ($prevFile, $prevDim) = ('', 0);
while (<$in>) {
    s/\r?\n$//; next unless length; my @v = split /,/, $_, -1; $rows++;
    my ($file, $st, $dur, $voices, $class, $qual, $inv) = map { $v[$ix{$_}] } qw(File StartTick DurTicks Voices Class Quality Inversion);
    if (!defined $firstTick{$file} || $st < $firstTick{$file}) { $firstTick{$file} = $st; $firstVoices{$file} = $voices; $firstClass{$file} = $class }
    $classTicks{$class} += $dur; $allTicks += $dur; $soundTicks += $dur if $voices > 0;
    if ($class eq 'T') {
        $triadTicks += $dur;
        if ($qual eq 'dim') { $dimTicks += $dur; $dimInv{$inv} += $dur; $dimInvSlices{$inv}++ }
    }
}
printf "slices %d; movements %d; all ticks %d; sounding ticks (Voices > 0) %d\n", $rows, scalar(keys %firstTick), $allTicks, $soundTicks;
my $n = keys %firstTick;
my $one = grep { $firstVoices{$_} == 1 } keys %firstTick;
my $u   = grep { $firstClass{$_} eq 'U' } keys %firstTick;
printf "first slice with ONE voice sounding: %d of %d = %.1f%%\n", $one, $n, 100*$one/$n;
printf "first slice of class U (single pitch class): %d of %d = %.1f%%\n", $u, $n, 100*$u/$n;
my %fv; $fv{$firstVoices{$_}}++ for keys %firstTick;
print "first-slice voice counts: ", join(', ', map { "$_ voices: $fv{$_}" } sort { $a <=> $b } keys %fv), "\n";
my %fc; $fc{$firstClass{$_}}++ for keys %firstTick;
print "first-slice classes: ", join(', ', map { "$_: $fc{$_}" } sort keys %fc), "\n";
print "class time shares of sounding time: ", join(', ', map { sprintf "%s %.1f%%", $_, 100*$classTicks{$_}/$soundTicks } sort keys %classTicks), "\n";
printf "triad ticks %d; diminished %d = %.1f quarters = %.2f%% of triad time = %.2f%% of sounding time\n",
    $triadTicks, $dimTicks, $dimTicks/192, 100*$dimTicks/$triadTicks, 100*$dimTicks/$soundTicks;
print "diminished time by inversion: ", join('; ', map { sprintf "%s %.1f q = %.2f%% (%d slices)", $_, $dimInv{$_}/192, 100*$dimInv{$_}/$dimTicks, $dimInvSlices{$_} } sort keys %dimInv), "\n";
