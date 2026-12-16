#!/usr/bin/perl
# probe2.pl -- distinct file names, Credo_81_c voices, gap histogram 192..1535, slices row count, cadences.csv value sets
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
my (%files, %credo, %gaps);
my ($pkey, $pon, $pdur) = ('', 0, 0);
open(my $fh, '<', "$R/notes.csv") or die $!; <$fh>;
while (my $l = <$fh>) {
  chomp $l;
  my ($file,$voice,$rank,$position,$on,$dur,$pitch,$name,$meas,$beat,$pi,$si) = split /,/, $l;
  $files{$file}++;
  $credo{"$voice|$rank|$position"}++ if $file =~ /Credo_81_c/;
  my $key = "$file|$rank";
  if ($key eq $pkey) { my $g = $on - ($pon + $pdur); $gaps{$g}++ if $g >= 192 && $g < 1536; }
  ($pkey, $pon, $pdur) = ($key, $on, $dur);
}
close $fh;
my @f = sort keys %files;
print "distinct files = ", scalar(@f), "\n";
print "first 40 file names:\n"; print "  $_\n" for @f[0..39];
my %stem; for (@f) { my ($b) = /([^\\\/]+)\.krn$/; next unless $b; $b =~ s/_(\d+)(_[a-z])?$//; $stem{$b}++; }
print "kern basename stems (after stripping _NN[_x]): ", join(", ", map {"$_=$stem{$_}"} sort keys %stem), "\n";
print "Credo_81_c voices: ", join("; ", map {"$_=$credo{$_}"} sort keys %credo), "\n";
print "gap histogram 192..1535: ", join(", ", map {"$_: $gaps{$_}"} sort { $a <=> $b } keys %gaps), "\n";
my $slices = 0; open($fh, '<', "$R/slices.csv") or die $!; <$fh>; while (<$fh>) { $slices++ if /\S/; } close $fh;
print "slices.csv data rows = $slices\n";
# cadences.csv value sets
open($fh, '<', "$R/cadences.csv") or die $!;
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; chomp $hdr; my @h = split /,/, $hdr;
my %vals; my $rows = 0;
while (my $l = <$fh>) { chomp $l; $rows++; my @c = split /,/, $l, -1; for my $i (0..$#h) { next if $h[$i] =~ /^(File|Tick|Measure|CantizansVoice|TenorizansVoice|BassVoice)$/; $vals{$h[$i]}{$c[$i]}++; } }
close $fh;
print "cadences rows = $rows\n";
for my $col (@h) { next unless $vals{$col}; my $hv = $vals{$col}; my @k = sort { $hv->{$b} <=> $hv->{$a} } keys %$hv; my $show = @k > 25 ? 25 : @k; print "$col (", scalar(@k), " values): ", join(", ", map {"[$_]=$hv->{$_}"} @k[0..$show-1]), "\n"; }
