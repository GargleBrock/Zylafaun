#!/usr/bin/perl
# probe4_motet.pl -- the motet's cadence rows: how many, and could they account for the document's small count differences?
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
open(my $fh, '<', "$R/cadences.csv") or die $!;
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; chomp $hdr; my @h = split /,/, $hdr;
my (%k);
while (my $l = <$fh>) {
  next unless $l =~ /\.mid,/;
  chomp $l; my @c = split /,/, $l, -1; my %r; $r{$h[$_]} = $c[$_] for 0..$#h;
  $k{rows}++;
  if ($r{Evaded} eq 'True') { $k{evaded}++; my $e = $r{EvasionKind}; $e =~ s/\(.*//; $k{"evaded:$e"}++; next; }
  if ($r{Susp} eq 'None') { $k{plain}++; $k{plainPFFS}++ if $r{PhraseFinal} eq 'True' || $r{FullStop} eq 'True'; next; }
  $k{completed}++; $k{"lenq=$r{SuspLenQ}"}++; $k{"beat=$r{Beat}"}++; $k{"orn=$r{Ornament}"}++; $k{"susp=$r{Susp}"}++;
}
print "$_ = $k{$_}\n" for sort keys %k;
