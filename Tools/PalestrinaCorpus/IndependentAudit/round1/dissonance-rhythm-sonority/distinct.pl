#!/usr/bin/perl
# distinct.pl <csv> <col> [<col> ...]  -- tabulate distinct values (count) of named columns
use strict; use warnings;
my ($file, @cols) = @ARGV;
open my $fh, '<', $file or die "cannot open $file: $!";
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/^\xEF\xBB\xBF//; $hdr =~ s/\r?\n$//;
my @h = split /,/, $hdr;
my %idx; $idx{$h[$_]} = $_ for 0..$#h;
for my $c (@cols) { die "no column $c in $file (have: @h)\n" unless exists $idx{$c}; }
my %tab; my $n = 0;
while (my $line = <$fh>) {
    $line =~ s/\r?\n$//;
    my @f = split /,/, $line, -1;
    $n++;
    for my $c (@cols) { $tab{$c}{ $f[$idx{$c}] // '' }++; }
}
print "rows: $n\n";
for my $c (@cols) {
    print "== $c (", scalar(keys %{$tab{$c}}), " distinct)\n";
    my @k = sort { $tab{$c}{$b} <=> $tab{$c}{$a} } keys %{$tab{$c}};
    my $shown = 0;
    for my $k (@k) { printf "  %-40s %d\n", "'$k'", $tab{$c}{$k}; last if ++$shown >= 40; }
}
