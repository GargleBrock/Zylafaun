#!/usr/bin/perl
# Round 2 `voice-crossing`: does the printed trio (median 3q / p90 12q / 18.6% > breve) hide in
# the RANK-frame episodes file under any subset?  Equal-named is my own normalization.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub norm { my $n = lc shift; $n =~ s/\s+//g; $n =~ s/(\d+|i{1,3}|iv|v)$//; $n }
open my $fh, '<', "$R/crossing_rank_episodes.csv" or die;
my $hdr = <$fh>; $hdr =~ s/^\xEF\xBB\xBF//; $hdr =~ s/\r?\n$//; my @c = split /,/, $hdr; my %ix; $ix{$c[$_]} = $_ for 0..$#c;
my @rows; while (<$fh>) { s/\r?\n$//; push @rows, [split /,/, $_, -1]; } close $fh;
printf "rank episodes: %d\n", scalar @rows;
sub stats {
    my ($label, @q) = @_; my $n = @q; return printf "%-50s n=0\n", $label unless $n;
    my @s = sort { $a <=> $b } @q;
    my ($m1,$m2) = $n % 2 ? ($s[($n-1)/2]) x 2 : ($s[$n/2-1], $s[$n/2]);
    my $nr = $s[int(0.9*$n+0.999999)-1]; my $h = 0.9*($n-1); my $lo = int($h); my $t7 = $s[$lo] + ($lo < $n-1 ? ($h-$lo)*($s[$lo+1]-$s[$lo]) : 0);
    my $gt = grep { $_ > 8 } @s; my $ge = grep { $_ >= 8 } @s;
    my $flag = ''; $flag .= ' [18.6 hit]' if abs(100*$gt/$n-18.6) < 0.06 || abs(100*$ge/$n-18.6) < 0.06;
    $flag .= ' [med3]' if $m1 == 3 && $m2 == 3; $flag .= ' [p90=12]' if $nr == 12 || abs($t7-12) < 0.5;
    printf "%-50s n=%6d med=%s/%s p90 nr=%g t7=%.2f  >8q %.2f%% (%d)  >=8q %.2f%%%s\n", $label, $n, $m1, $m2, $nr, $t7, 100*$gt/$n, $gt, 100*$ge/$n, $flag;
}
my ($iK,$iU,$iL,$iQ,$iT) = @ix{qw(PairKind UpperVoice LowerVoice DurQuarters DurTicks)};
my $bad = grep { abs($_->[$iT]/192 - $_->[$iQ]) > 0.01 } @rows; print "DurTicks/192 != DurQuarters: $bad\n";
my %kinds; $kinds{$_->[$iK]}++ for @rows; print "PairKind: ", join(', ', map {"$_=$kinds{$_}"} sort keys %kinds), "\n";
for my $k ('*', sort keys %kinds) { for my $e ('*', 'equal', 'unequal') {
    my @l = grep { ($k eq '*' || $_->[$iK] eq $k) && ($e eq '*' || (norm($_->[$iU]) eq norm($_->[$iL])) == ($e eq 'equal')) } @rows;
    stats("rank kind=$k names=$e", map { $_->[$iQ] } @l);
}}
# by normalized pair name, unequal adjacent, the big ones
my %byp; push @{$byp{norm($_->[$iU]).'/'.norm($_->[$iL])}}, $_->[$iQ] for grep { $_->[$iK] eq 'adjacent' && norm($_->[$iU]) ne norm($_->[$iL]) } @rows;
for (sort { @{$byp{$b}} <=> @{$byp{$a}} } keys %byp) { last if @{$byp{$_}} < 100; stats("rank adjacent unequal pair $_", @{$byp{$_}}); }
# §8.1 row checks: median length & depth
my $iD = $ix{MaxDepthSemis};
for my $k (sort keys %kinds) { for my $e ('equal','unequal') {
    my @l = grep { $_->[$iK] eq $k && (norm($_->[$iU]) eq norm($_->[$iL])) == ($e eq 'equal') } @rows; next unless @l;
    my @d = sort { $a <=> $b } map { $_->[$iD] } @l; my $n = @d;
    printf "§8.1 %s %s: episodes %d, median depth %s/%s\n", $k, $e, $n, $d[int(($n-1)/2)], $d[int($n/2)];
}}
