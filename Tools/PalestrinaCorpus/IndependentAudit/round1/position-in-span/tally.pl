#!/usr/bin/perl
# tally.pl <csv> <col> [<col> ...] - value distribution of the named columns (top 40 values each)
use strict; use warnings;
my ($file, @want) = @ARGV;
open(my $fh, '<', $file) or die "$file: $!";
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n//;
my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
for (@want) { die "no column $_ (have: @cols)" unless exists $ix{$_} }
my %t; my $rows = 0;
while (my $l = <$fh>) { $l =~ s/\r?\n//; my @f = split /,/, $l, -1; $rows++; $t{$_}{ $f[$ix{$_}] }++ for @want }
print "rows: $rows\n";
for my $c (@want) {
  my $h = $t{$c}; my @k = sort { $h->{$b} <=> $h->{$a} } keys %$h;
  print "== $c (", scalar(@k), " distinct)\n";
  my $i = 0; for (@k) { printf "  %-24s %d\n", ($_ eq '' ? '(empty)' : $_), $h->{$_}; last if ++$i >= 40 }
}
