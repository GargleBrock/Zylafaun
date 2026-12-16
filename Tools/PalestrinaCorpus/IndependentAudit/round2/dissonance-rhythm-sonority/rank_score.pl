#!/usr/bin/perl
# rank_score.pl -- Finding 3 refutation attempt: was the superseded "rank cut" by score order (ScoreIndex)
# rather than by Rank? Map (File, Rank) -> ScoreIndex from notes.csv and tabulate ornaments per 100 notes
# by ScoreIndex (over its own values). Also report how Rank and ScoreIndex relate.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my %ORN = map { $_ => 1 } qw(passing neighbor cambiata escape);
my (%si, %siconf, %nsi, %nrank, %rel); my $n = 0;
open my $nf, '<', "$R/notes.csv" or die $!;
my $hdr = <$nf>; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr; $hdr =~ s/\r$//; my @h = split /,/, $hdr; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
while (my $l = <$nf>) { chomp $l; my @f = split /,/, $l; $n++; my ($file, $rank, $s) = @f[ map { $ix{$_} } qw(File Rank ScoreIndex) ];
    my $k = "$file\t$rank"; $siconf{$k}++ if defined $si{$k} && $si{$k} ne $s; $si{$k} = $s; $nsi{$s}++; $nrank{$rank}++; $rel{"$rank->$s"}++ }
close $nf;
printf "notes %d ; parts whose ScoreIndex varies %d\n", $n, scalar keys %siconf;
print "Rank -> ScoreIndex pairs (top 24): ", join('  ', map { "$_ x$rel{$_}" } (sort { $rel{$b} <=> $rel{$a} } keys %rel)[0..23]), "\n";
my (%osi, %orank);
open my $df, '<', "$R/dissonance_events.csv" or die $!;
$hdr = <$df>; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr; $hdr =~ s/\r$//; @h = split /,/, $hdr; %ix = (); $ix{$h[$_]} = $_ for 0..$#h;
while (my $l = <$df>) { chomp $l; my @f = split /,/, $l; next unless $ORN{$f[$ix{Kind}]}; my $k = "$f[$ix{File}]\t$f[$ix{Rank}]"; $orank{$f[$ix{Rank}]}++; $osi{ $si{$k} // '?' }++ }
close $df;
print "ornaments per 100 notes by Rank: ", join('  ', map { sprintf('r%s=%.2f', $_, 100*($orank{$_} // 0)/$nrank{$_}) } sort { $a <=> $b } keys %nrank), "\n";
print "ornaments per 100 notes by ScoreIndex: ", join('  ', map { sprintf('s%s=%.2f (n=%d)', $_, 100*($osi{$_} // 0)/$nsi{$_}, $nsi{$_}) } sort { $a <=> $b } keys %nsi), "\n";
