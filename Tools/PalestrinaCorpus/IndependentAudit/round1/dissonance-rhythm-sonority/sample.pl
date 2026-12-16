#!/usr/bin/perl
# sample.pl <csv> <N> [col=value ...]  -- print up to N rows matching all filters (col=value, or col>=number)
use strict; use warnings;
my ($file, $N, @filt) = @ARGV;
open my $fh, '<', $file or die "cannot open $file: $!";
my $hdr = <$fh>; $hdr =~ s/^\xEF\xBB\xBF//; $hdr =~ s/\r?\n$//;
my @h = split /,/, $hdr;
my %idx; $idx{$h[$_]} = $_ for 0..$#h;
my @tests;
for my $f (@filt) {
    if ($f =~ /^(\w+)>=(.+)$/) { my ($c,$v)=($1,$2); die "no col $c" unless exists $idx{$c}; push @tests, sub { $_[0][$idx{$c}] ne '' && $_[0][$idx{$c}] >= $v }; }
    elsif ($f =~ /^(\w+)=(.*)$/) { my ($c,$v)=($1,$2); die "no col $c" unless exists $idx{$c}; push @tests, sub { $_[0][$idx{$c}] eq $v }; }
    else { die "bad filter $f" }
}
print "$hdr\n";
my $shown = 0;
while (my $line = <$fh>) {
    $line =~ s/\r?\n$//;
    my @f = split /,/, $line, -1;
    my $ok = 1; for my $t (@tests) { unless ($t->(\@f)) { $ok = 0; last } }
    next unless $ok;
    print "$line\n";
    last if ++$shown >= $N;
}
