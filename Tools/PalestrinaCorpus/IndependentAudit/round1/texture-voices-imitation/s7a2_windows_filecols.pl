#!/usr/bin/perl
# §7.2 table from the triad_runs.csv window columns, for the block set "pre and post windows each hold >= 1 attack event"
# (PreAttackDensity > 0 and PostAttackDensity > 0), the reading that reproduces the table's attack figures; plus the old-bound count.
use strict; use warnings;
my $res = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub mean { my $s = 0; $s += $_ for @_; return @_ ? $s/@_ : 0; }
open my $T, '<', "$res/triad_runs.csv" or die; my $h = <$T>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; $h =~ tr/\r//d; my @hd = split /,/, $h; my %ix; $ix{$hd[$_]} = $_ for 0..$#hd;
my (@blocks, @sb);
while (<$T>) { chomp; tr/\r//d; my @c = split /,/; push @blocks, \@c if $c[$ix{IsBlock}] eq 'True'; push @sb, \@c if $c[$ix{DurQuarters}] >= 4; }
close $T;
for my $set (['breve blocks', \@blocks], ['semibreve-minimum runs (old bound)', \@sb]) { my ($lab, $arr) = @$set;
  my @sel = grep { $_->[$ix{PreAttackDensity}] > 0 && $_->[$ix{PostAttackDensity}] > 0 } @$arr;
  printf "\n%s with >= 1 attack in both the pre and the post window: n = %d of %d\n", $lab, scalar(@sel), scalar(@$arr);
  for my $w (qw(AttackDensity MeanSimul Simul3Share MeanVoices)) { my ($mp,$md,$mo) = map { my $k = $_; mean(map { $_->[$ix{"$k$w"}] } @sel) } qw(Pre Dur Post);
    printf "  %-14s before %.4f  during %.4f  after %.4f  | per-block delta in %+.4f out %+.4f\n", $w, $mp, $md, $mo, mean(map { $_->[$ix{"Dur$w"}] - $_->[$ix{"Pre$w"}] } @sel), mean(map { $_->[$ix{"Post$w"}] - $_->[$ix{"Dur$w"}] } @sel); } }
