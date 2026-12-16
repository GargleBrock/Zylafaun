#!/usr/bin/perl
# pitchrank.pl -- Finding 3, last refutation attempt: ornaments per 100 notes by PITCH rank (parts of a movement
# ordered by mean sounding pitch, highest = 0) and, by Rank, for ornament subsets without escape / cambiata.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my (%sum, %cnt); my %nrank;
open my $nf, '<', "$R/notes.csv" or die $!; my $hdr = <$nf>; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr; $hdr =~ s/\r$//; my @h = split /,/, $hdr; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
while (my $l = <$nf>) { chomp $l; $l =~ s/\r$//; my @f = split /,/, $l; my $k = "$f[$ix{File}]\t$f[$ix{Rank}]"; $sum{$k} += $f[$ix{Pitch}]; $cnt{$k}++; $nrank{$f[$ix{Rank}]}++ }
close $nf;
my %byfile; for my $k (keys %cnt) { my ($file, $rank) = split /\t/, $k; push @{$byfile{$file}}, [$rank, $sum{$k}/$cnt{$k}] }
my %prank; my %npr; my $reorder = 0;
for my $file (keys %byfile) { my @parts = sort { $b->[1] <=> $a->[1] || $a->[0] <=> $b->[0] } @{$byfile{$file}}; for my $i (0..$#parts) { $prank{"$file\t$parts[$i][0]"} = $i; $npr{$i} += $cnt{"$file\t$parts[$i][0]"}; $reorder++ if $parts[$i][0] != $i } }
print "parts whose pitch rank differs from Rank: $reorder of ", scalar(keys %cnt), "\n";
my (%o_all, %o_nocamb, %o_noesc, %o_pn, %o_pr);
open my $df, '<', "$R/dissonance_events.csv" or die $!; $hdr = <$df>; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr; $hdr =~ s/\r$//; @h = split /,/, $hdr; %ix = (); $ix{$h[$_]} = $_ for 0..$#h;
while (my $l = <$df>) { chomp $l; $l =~ s/\r$//; my @f = split /,/, $l; my $k = $f[$ix{Kind}]; next unless $k =~ /^(passing|neighbor|cambiata|escape)$/; my $r = $f[$ix{Rank}];
    $o_all{$r}++; $o_noesc{$r}++ unless $k eq 'escape'; $o_nocamb{$r}++ unless $k eq 'cambiata'; $o_pn{$r}++ if $k =~ /^(passing|neighbor)$/; $o_pr{ $prank{"$f[$ix{File}]\t$r"} }++ }
close $df;
print "per 100 notes by Rank:  rank | all four | without escape | without cambiata | passing+neighbor\n";
for my $r (sort { $a <=> $b } keys %nrank) { printf "  %d | %.2f | %.2f | %.2f | %.2f\n", $r, map { 100*($_->{$r} // 0)/$nrank{$r} } (\%o_all, \%o_noesc, \%o_nocamb, \%o_pn) }
print "per 100 notes by PITCH rank (all four kinds): ", join('  ', map { sprintf('p%d=%.2f (n=%d)', $_, 100*($o_pr{$_} // 0)/$npr{$_}, $npr{$_}) } sort { $a <=> $b } keys %npr), "\n";
