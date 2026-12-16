#!/usr/bin/perl
# colcount.pl FILE COLUMN  -- count the distinct values of one column of a CSV (streamed).
# Strips a UTF-8 BOM and CR; naive comma split; warns if a row's field count differs from the header's.
use strict; use warnings;
my ($f, $col, $exclude) = @ARGV;   # optional third argument: skip rows whose File column matches this pattern
open my $in, '<', $f or die "$f: $!";
my $hdr = <$in>; $hdr =~ s/^\xEF\xBB\xBF//; $hdr =~ s/\r?\n$//;
my @h = split /,/, $hdr;
my %ix; $ix{$h[$_]} = $_ for 0..$#h;
die "no column '$col' in header: $hdr\n" unless exists $ix{$col};
my %c; my ($n, $bad) = (0, 0);
while (<$in>) {
    s/\r?\n$//; next unless length;
    my @v = split /,/, $_, -1;
    next if defined $exclude && exists $ix{File} && $v[$ix{File}] =~ /$exclude/;
    $bad++ if @v != @h;
    $c{$v[$ix{$col}]}++; $n++;
}
print "rows $n (field-count mismatches: $bad)\n";
printf "%s\t%d\n", $_, $c{$_} for sort { $c{$b} <=> $c{$a} || $a cmp $b } keys %c;
