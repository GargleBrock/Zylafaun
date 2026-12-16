#!/usr/bin/perl
# Finding 5: what Table 4 reads from today's positional_entries.csv -- rest-class shares by the
# Imitative flag, the "breve or more" share, and the median rest before a non-opening entry.
use strict; use warnings;
my $f = shift or die "usage: f05b_table4.pl positional_entries.csv\n";
open my $in, '<', $f or die "$f: $!";
my $hdr = <$in>; $hdr =~ s/^\xEF\xBB\xBF//; $hdr =~ s/\r?\n$//;
my @h = split /,/, $hdr; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
my (%n, %cls, %rest);
while (<$in>) {
    s/\r?\n$//; next unless length; my @v = split /,/, $_, -1;
    my ($im, $rc, $rt, $mo) = map { $v[$ix{$_}] } qw(Imitative RestClass RestTicks MovementOpening);
    for my $g ('all', $im eq 'True' ? 'imitative' : 'free') {
        $n{$g}++; $cls{$g}{$rc}++;
        push @{$rest{$g}}, $rt / 192 unless $mo eq 'True';
    }
}
my @classes = do { my %s; $s{$_}++ for map { keys %$_ } values %cls; sort keys %s };
print "rest classes present: @classes\n";
for my $g ('all', 'imitative', 'free') {
    printf "%-10s n %6d  ", $g, $n{$g};
    printf "%s %.1f%%  ", $_, 100 * ($cls{$g}{$_} // 0) / $n{$g} for @classes;
    my $breve_plus = 0; $breve_plus += $cls{$g}{$_} // 0 for grep { $_ eq 'breve' || $_ eq 'longer' } @classes;
    my @r = sort { $a <=> $b } @{$rest{$g}}; my $k = @r;
    my $med = $k % 2 ? $r[($k-1)/2] : ($r[$k/2-1] + $r[$k/2]) / 2;
    printf " | breve or more %.1f%% | median rest before a non-opening entry %g q (n %d)\n", 100 * $breve_plus / $n{$g}, $med, $k;
    my %hist; $hist{$_ >= 16 ? '16+' : $_}++ for @r;
    print "           rest histogram (q: count): ", join(' ', map { "$_:$hist{$_}" } sort { ($a eq '16+') <=> ($b eq '16+') || $a <=> $b } keys %hist), "\n";
}
