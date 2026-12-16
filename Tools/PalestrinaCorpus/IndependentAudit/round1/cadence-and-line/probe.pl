#!/usr/bin/perl
# probe.pl -- look at the shape of notes.csv: Position values, Beat values, path shapes, PhraseIndex behaviour
use strict; use warnings;
my $f = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/notes.csv";
open(my $fh, '<', $f) or die $!;
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; chomp $hdr;
my @h = split /,/, $hdr; print "HEADER: @h\n";
my (%pos, %beatkind, %dur, %topdir, %rankpos);
my $n = 0; my %beatsample;
while (my $l = <$fh>) {
  chomp $l; $n++;
  my @c = split /,/, $l;
  my ($file,$voice,$rank,$position,$on,$dur,$pitch,$name,$meas,$beat,$pi,$si) = @c;
  $pos{$position}++;
  my $bk = ($beat =~ /^\d+$/) ? 'int' : ($beat =~ /^\d+\.\d+$/ ? 'frac' : 'other');
  $beatkind{$bk}++;
  $beatsample{$beat}++ if $bk ne 'int';
  $dur{$dur}++;
  my ($top) = $file =~ /^([^\\\/]+)/; $topdir{$top}++;
  $rankpos{"$rank|$position"}++;
}
print "rows=$n\n";
print "Position: ", join(", ", map {"$_=$pos{$_}"} sort keys %pos), "\n";
print "Beat kinds: ", join(", ", map {"$_=$beatkind{$_}"} sort keys %beatkind), "\n";
my @bs = sort { $beatsample{$b} <=> $beatsample{$a} } keys %beatsample;
print "Non-integer beat samples (top 15): ", join(", ", map {"$_=$beatsample{$_}"} @bs[0..($#bs<14?$#bs:14)]), "\n";
print "Top dirs: ", join(", ", map {"$_=$topdir{$_}"} sort keys %topdir), "\n";
my @ds = sort { $dur{$b} <=> $dur{$a} } keys %dur;
print "Durations (all): ", join(", ", map {"$_=$dur{$_}"} sort { $a <=> $b } keys %dur), "\n";
print "rank|position (first 30): ", join("; ", map {"$_=$rankpos{$_}"} (sort keys %rankpos)[0..29]), "\n";
