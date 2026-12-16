#!/usr/bin/perl
# Round 2 verifier `sonority-sequence` -- finding 8 (vintage of the motet) and a tick check
# for finding 10's duplicate-name class (dyad entries looked up in today's slices.csv).
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $MOTET = 'Palestrina_Curated_MIDI\Motets\Sicut_cervus_and_Sitivit_anima_mea.mid';

my ($sk_max, $sk_n, $sk_dur) = (0,0,0);
open my $fh, '<', "$R/skeleton_entries.csv" or die $!; <$fh>;
while (my $line = <$fh>) {
    $line =~ s/\r?\n$//; my @f = split /,/, $line; next unless $f[0] eq $MOTET;
    $sk_n++; $sk_dur += $f[6]; my $end = $f[5]+$f[6]; $sk_max = $end if $end > $sk_max;
}
close $fh;
printf "motet in skeleton_entries (August): %d entries, last end tick %d (%.1f breves of 1536), mean entry %.0f ticks\n", $sk_n, $sk_max, $sk_max/1536, $sk_dur/$sk_n;

my ($nt_max, $nt_n, $nt_meas) = (0,0,0);
open $fh, '<', "$R/notes.csv" or die $!; <$fh>;
while (my $line = <$fh>) {
    $line =~ s/\r?\n$//; my @f = split /,/, $line; next unless $f[0] eq $MOTET;
    $nt_n++; my $end = $f[4]+$f[5]; $nt_max = $end if $end > $nt_max; $nt_meas = $f[8] if $f[8] > $nt_meas;
}
close $fh;
printf "motet in notes.csv (today): %d notes, last end tick %d (%.1f breves), last measure %d (%.0f ticks per bar)\n", $nt_n, $nt_max, $nt_max/1536, $nt_meas, $nt_max/$nt_meas;

# dyad entries of the duplicate-name class: the raw slice at that tick in today's slices
my %want;
open $fh, '<', 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/sonority-sequence/dup_name_entries.csv' or die $!; <$fh>;
while (my $line = <$fh>) { $line =~ s/\r?\n$//; my ($f,$c,$b,$s,$d) = split /,/, $line; $want{$b}{"$f|$s"} = $d; }
close $fh;
my %pcs; my ($sl_max) = (0);
open $fh, '<', "$R/slices.csv" or die $!; my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @H = split /,/, $h;
my %ix; $ix{$H[$_]} = $_ for 0..$#H;
while (my $line = <$fh>) {
    $line =~ s/\r?\n$//; my @f = split /,/, $line;
    if ($f[0] eq $MOTET) { my $end = $f[1]+$f[2]; $sl_max = $end if $end > $sl_max; }
    my $k = "$f[0]|$f[1]";
    for my $b (keys %want) { $pcs{$b}{$k} = "$f[$ix{Pcs}] / $f[$ix{Class}]" if exists $want{$b}{$k}; }
}
close $fh;
printf "motet in slices.csv (today): last end tick %d (%.1f breves)\n", $sl_max, $sl_max/1536;
for my $b (sort keys %want) {
    my $n = scalar keys %{$want{$b}}; my $found = 0; my %sets;
    for my $k (keys %{$want{$b}}) { if (exists $pcs{$b}{$k}) { $found++; $sets{$pcs{$b}{$k}}++; } }
    print "\n'C Major Seventh' tagged $b: $n entries, $found start on a raw slice boundary today; raw slice pitch-class sets at those starts:\n";
    printf "  %4d  %s\n", $sets{$_}, $_ for (sort { $sets{$b} <=> $sets{$a} } keys %sets)[0..(scalar(keys %sets)<8 ? scalar(keys %sets)-1 : 7)];
}
