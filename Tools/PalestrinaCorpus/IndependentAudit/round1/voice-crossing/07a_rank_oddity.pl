#!/usr/bin/perl
# 07a_rank_oddity.pl -- the file whose Rank column is not dense, and the frame check under alternative readings.
# Independent audit, round 1, auditor "voice-crossing".
use strict; use warnings;
my $f = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/notes.csv';
open my $fh, '<', $f or die; my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
my %V;
while (my $l = <$fh>) { $l =~ s/\r?\n$//; next if $l eq ''; my @v = split /,/, $l, -1;
  my $vv = $V{$v[$ix{File}]}{$v[$ix{ScoreIndex}]} ||= { rank=>$v[$ix{Rank}], name=>$v[$ix{Voice}], pos=>$v[$ix{Position}], cnt=>0, sumP=>0, ticks=>0, sumPT=>0, lo=>999, hi=>0 };
  $vv->{cnt}++; $vv->{sumP} += $v[$ix{Pitch}]; $vv->{ticks} += $v[$ix{DurTicks}]; $vv->{sumPT} += $v[$ix{Pitch}]*$v[$ix{DurTicks}];
  $vv->{lo} = $v[$ix{Pitch}] if $v[$ix{Pitch}] < $vv->{lo}; $vv->{hi} = $v[$ix{Pitch}] if $v[$ix{Pitch}] > $vv->{hi}; }
close $fh;
my ($agreeStrict, $agreeOrder, $agreeOrderTies) = (0,0,0);
for my $file (sort keys %V) {
  my @sis = sort { $a <=> $b } keys %{$V{$file}}; my $n = @sis;
  my %ranks; $ranks{$V{$file}{$_}{rank}}++ for @sis;
  my $dense = 1; for my $i (0..$n-1) { $dense = 0 unless $ranks{$i}; }
  unless ($dense) { print "NON-DENSE RANK: $file\n"; for my $si (@sis) { my $vv = $V{$file}{$si};
    printf "   si %d rank %s name %-14s pos %-13s notes %5d mean(count) %.3f mean(time) %.3f range %d..%d\n", $si, $vv->{rank}, $vv->{name}, $vv->{pos}, $vv->{cnt}, $vv->{sumP}/$vv->{cnt}, $vv->{sumPT}/$vv->{ticks}, $vv->{lo}, $vv->{hi}; } }
  my $strict = 1; $strict = 0 for grep { $V{$file}{$_}{rank} != $_ } @sis; $agreeStrict += $strict;
  # order reading: sort voices by Rank (ties by ScoreIndex) and ask whether that order equals score order
  my @byRank = sort { $V{$file}{$a}{rank} <=> $V{$file}{$b}{rank} || $a <=> $b } @sis;
  my $ord = 1; for my $i (0..$n-1) { $ord = 0 if $byRank[$i] != $i; } $agreeOrder += $ord;
  # mean-pitch reading: order by count-weighted mean pitch (my own), equal to score order?
  my @byMean = sort { $V{$file}{$b}{sumP}/$V{$file}{$b}{cnt} <=> $V{$file}{$a}{sumP}/$V{$file}{$a}{cnt} || $a <=> $b } @sis;
  my $om = 1; for my $i (0..$n-1) { $om = 0 if $byMean[$i] != $i; } $agreeOrderTies += $om;
}
printf "frame check: Rank==ScoreIndex for all voices: %d; order-by-Rank equals score order: %d; order-by-my-count-weighted-mean-pitch equals score order: %d (doc: 816)\n", $agreeStrict, $agreeOrder, $agreeOrderTies;
