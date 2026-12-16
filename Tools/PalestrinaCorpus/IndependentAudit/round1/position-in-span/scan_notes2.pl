#!/usr/bin/perl
# scan_notes2.pl - examine the within-voice ordering anomalies and the voice keys in notes.csv
use strict; use warnings;
my $res = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
open(my $fh, '<', "$res/notes.csv") or die $!;
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n//;
my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
my (%fv, %fvr, %fr, %fs); my $shown = 0; my @prev; my %sameon; my %unsortedkind;
my ($pairsRank, $pairsScore, $sameRank, $sameScore) = (0,0,0,0);
my %chordsInVoice;
while (my $l = <$fh>) {
  $l =~ s/\r?\n//; my @f = split /,/, $l, -1;
  my ($file, $voice, $rank, $on, $dur, $pitch, $si) = @f[$ix{File}, $ix{Voice}, $ix{Rank}, $ix{OnTick}, $ix{DurTicks}, $ix{Pitch}, $ix{ScoreIndex}];
  $fv{"$file|$voice"}++; $fvr{"$file|$voice|$rank"}++; $fr{"$file|$rank"}++; $fs{"$file|$si"}++;
  if (@prev && $prev[0] eq $file && $prev[1] eq $voice) {
    if ($on < $prev[3]) {
      $unsortedkind{ $prev[2] == $rank ? 'same-rank' : 'rank-changes' }++;
      if ($shown < 8) { print "UNSORTED: prev=@prev[1..6]  cur=$voice,$rank,$on,$dur,$pitch,$si\n"; $shown++ }
    }
    $sameon{$file}++ if $on == $prev[3];
    if ($prev[2] == $rank) { $pairsRank++; $sameRank++ if $pitch == $prev[5] && $on == $prev[3] + $prev[4] }
    if ($prev[6] == $si)   { $pairsScore++; $sameScore++ if $pitch == $prev[5] && $on == $prev[3] + $prev[4] }
  }
  @prev = ($file, $voice, $rank, $on, $dur, $pitch, $si);
}
print "distinct file|voice: ", scalar(keys %fv), "; file|voice|rank: ", scalar(keys %fvr), "; file|rank: ", scalar(keys %fr), "; file|scoreindex: ", scalar(keys %fs), "\n";
print "unsorted kinds: ", join(' ', map {"$_=$unsortedkind{$_}"} sort keys %unsortedkind), "\n";
my $so = 0; $so += $_ for values %sameon; print "same-onset consecutive rows within file|voice: $so in ", scalar(keys %sameon), " files\n";
print "pairs within file|voice|rank: $pairsRank, same-pitch contiguous: $sameRank\n";
print "pairs within file|voice|scoreindex: $pairsScore, same-pitch contiguous: $sameScore\n";
