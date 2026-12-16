#!/usr/bin/perl
# Compare slices.csv with tension_slices.csv: class counts, row alignment (Start/Dur/Class per file).
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/';
open my $a, '<', $dir.'slices.csv' or die $!;
open my $b, '<', $dir.'tension_slices.csv' or die $!;
my $ha = <$a>; $ha =~ s/^\x{EF}\x{BB}\x{BF}//; chomp $ha; my @HA = split /,/, $ha; my %ia; $ia{$HA[$_]} = $_ for 0..$#HA;
my $hb = <$b>; $hb =~ s/^\x{EF}\x{BB}\x{BF}//; chomp $hb; my @HB = split /,/, $hb; my %ib; $ib{$HB[$_]} = $_ for 0..$#HB;
my (%ca, %cb); my ($n, $mism, $voicesMism, $attMism) = (0,0,0,0); my @ex;
while (1) {
    my $la = <$a>; my $lb = <$b>;
    last unless defined $la && defined $lb;
    chomp $la; chomp $lb;
    my @A = split /,/, $la, -1; my @B = split /,/, $lb, -1;
    $n++;
    $ca{$A[$ia{Class}]}++; $cb{$B[$ib{Class}]}++;
    if ($A[0] ne $B[0] || $A[$ia{StartTick}] != $B[$ib{Start}] || $A[$ia{DurTicks}] != $B[$ib{DurTicks}] || $A[$ia{Class}] ne $B[$ib{Class}]) {
        $mism++; push @ex, "$n: $la ## $lb" if @ex < 5;
    }
    $voicesMism++ if $A[$ia{Voices}] != $B[$ib{Voices}];
    $attMism++ if $A[$ia{Attacks}] != $B[$ib{Attacks}];
}
print "rows compared=$n mismatched(file/start/dur/class)=$mism voicesMism=$voicesMism attacksMism=$attMism\n";
print "slices.csv Class: ", join(' | ', map {"$_=$ca{$_}"} sort keys %ca), "\n";
print "tension_slices Class: ", join(' | ', map {"$_=$cb{$_}"} sort keys %cb), "\n";
print "$_\n" for @ex;
