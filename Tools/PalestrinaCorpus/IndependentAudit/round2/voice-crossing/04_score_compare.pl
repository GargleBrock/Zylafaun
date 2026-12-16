#!/usr/bin/perl
# Round 2 `voice-crossing`: join my score-frame episodes to crossing_episodes.csv.
# Findings 2, 3 (counts), 4 (entry rule: who attacks, who comes from a rest), 5 (Station label rules).
use strict; use warnings;
my $R   = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $OUT = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/voice-crossing';
sub read_csv { my $p = shift; open my $fh, '<', $p or die "$p: $!"; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//;
    my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; my @r; while (<$fh>) { s/\r?\n$//; push @r, [split /,/, $_, -1]; } close $fh; (\%ix, \@r) }
my ($cx, $cr) = read_csv("$R/crossing_episodes.csv");
my ($mx, $mr) = read_csv("$OUT/sw_score_episodes.csv");
printf "analyzer episodes %d; mine %d (adjacent %d)\n", scalar @$cr, scalar @$mr, scalar(grep { $_->[$mx->{ScoreAdj}] } @$mr);
my %mine; $mine{join '|', @$_[ @$mx{qw(File SIu SIl Start)} ]} = $_ for @$mr;
my ($matched, $durOK, $unmatched) = (0, 0, 0);
my %entryRule; my %exitAgree; my %stateAgree; my %station; my %stationConf;
my ($reBoth, $reTotal, $reBothNoRestEither, $reSingle) = (0, 0, 0, 0);
my %ruleCount;
my @rules = qw(A_firstIsRest A_gapOnly B_firstIsRest B_gapOnly);
my %bothAtkByEntry;
for my $e (@$cr) {
    my $k = join '|', @$e[ @$cx{qw(File UpperScoreIndex LowerScoreIndex StartTick)} ];
    my $m = $mine{$k}; unless ($m) { $unmatched++; next; } $matched++;
    $durOK++ if $m->[$mx->{Dur}] == $e->[$cx->{DurTicks}];
    our $depthOK; $depthOK++ if $m->[$mx->{Depth}] == $e->[$cx->{MaxDepthSemis}];
    my ($ua, $la, $ur, $lr, $uf, $lf) = @$m[ @$mx{qw(UpAtk LoAtk UpFromRest LoFromRest UpFirst LoFirst)} ];
    my $urG = $ur && !$uf; my $lrG = $lr && !$lf;    # from a rest, gap only (first note excluded)
    my %pred;
    $pred{A_firstIsRest} = (($ua && $ur) || ($la && $lr)) ? 're-entry' : ($ua && $la) ? 'both-move' : $ua ? 'upper-moves' : $la ? 'lower-moves' : 'none';
    $pred{A_gapOnly}     = (($ua && $urG) || ($la && $lrG)) ? 're-entry' : ($ua && $la) ? 'both-move' : $ua ? 'upper-moves' : $la ? 'lower-moves' : 'none';
    $pred{B_firstIsRest} = ($ua && $la) ? 'both-move' : $ua ? ($ur ? 're-entry' : 'upper-moves') : $la ? ($lr ? 're-entry' : 'lower-moves') : 'none';
    $pred{B_gapOnly}     = ($ua && $la) ? 'both-move' : $ua ? ($urG ? 're-entry' : 'upper-moves') : $la ? ($lrG ? 're-entry' : 'lower-moves') : 'none';
    my $adj = $e->[$cx->{PairKind}] eq 'adjacent';
    for my $r (@rules) { $entryRule{$r}{all}++ if $pred{$r} eq $e->[$cx->{Entry}]; $entryRule{$r}{adj}++ if $adj && $pred{$r} eq $e->[$cx->{Entry}]; $ruleCount{$r}{$pred{$r}}++ if $adj; }
    if ($adj) {
        $bothAtkByEntry{$e->[$cx->{Entry}]}{($ua && $la) ? 'both attack' : 'one attacks'}++;
        if ($e->[$cx->{Entry}] eq 're-entry') { $reTotal++; if ($ua && $la) { $reBoth++; } else { $reSingle++; } }
        $exitAgree{$m->[$mx->{Exit}] eq $e->[$cx->{Exit}] ? 'agree' : "mine=$m->[$mx->{Exit}] csv=$e->[$cx->{Exit}]"}++;
        $stateAgree{$m->[$mx->{ExitState}] eq $e->[$cx->{ExitState}] ? 'agree' : 'differ'}++;
    }
    for my $col (qw(RegStartA RegStartAstrict RegMidA RegEndA RegMajA RegStartB RegMidB RegMajB)) {
        my $lab = $m->[$mx->{$col}]; my $lab2 = $lab eq 'none' ? 'after-last-arrival' : $lab;
        $station{$col}{raw}++ if $lab eq $e->[$cx->{Station}]; $station{$col}{noneFolded}++ if $lab2 eq $e->[$cx->{Station}];
        $stationConf{$col}{"$lab2 -> $e->[$cx->{Station}]"}++ if $lab2 ne $e->[$cx->{Station}];
    }
}
printf "matched %d (unmatched %d); duration equal in %d; depth equal in %d\n", $matched, $unmatched, $durOK, our $depthOK;
print "\n== Finding 3/4: entry rule agreement with the CSV's Entry column ==\n";
for my $r (@rules) { printf "  rule %-14s all %5d / %d   adjacent %5d / 23855   predicted adjacent counts: %s\n", $r, $entryRule{$r}{all}//0, scalar @$cr, $entryRule{$r}{adj}//0,
    join(', ', map { "$_=$ruleCount{$r}{$_}" } sort keys %{$ruleCount{$r}}); }
print "  (A = 're-entry' whenever an attacking voice comes from a rest, before the both-attack test; B = both-attack tested first)\n";
printf "\n== Finding 4: adjacent CSV re-entry episodes %d; both voices attack at the first tick in %d (%.1f%%); one attacks in %d\n", $reTotal, $reBoth, 100*$reBoth/$reTotal, $reSingle;
for my $en (sort keys %bothAtkByEntry) { printf "  CSV Entry=%-12s %s\n", $en, join(', ', map { "$_=$bothAtkByEntry{$en}{$_}" } sort keys %{$bothAtkByEntry{$en}}); }
print "\n== Exit agreement (adjacent) ==\n"; printf "  %-40s %d\n", $_, $exitAgree{$_} for sort keys %exitAgree;
print "== ExitState agreement (adjacent) ==\n"; printf "  %s %d\n", $_, $stateAgree{$_} for sort keys %stateAgree;
print "\n== Finding 5: per-episode Station label vs rules (all 33,431 episodes) ==\n";
for my $col (sort keys %station) { printf "  %-16s agree raw %5d (%.2f%%)  with 'none' folded into after-last-arrival %5d (%.2f%%)\n", $col, $station{$col}{raw}//0, 100*($station{$col}{raw}//0)/$matched, $station{$col}{noneFolded}//0, 100*($station{$col}{noneFolded}//0)/$matched; }
for my $col (qw(RegStartA RegMidA RegMajA)) { print "  confusion for $col (mine -> csv):\n"; my $h = $stationConf{$col};
    printf "    %-40s %d\n", $_, $h->{$_} for sort { $h->{$b} <=> $h->{$a} } keys %$h; }
# the motet's Tenor / Bass 1 episode at tick 68352
print "\n== motet episode at tick 68352 (Tenor over Bass 1) ==\n";
for my $m (@$mr) { next unless $m->[$mx->{File}] =~ /Sicut/ && $m->[$mx->{Start}] == 68352; print "  ", join(',', @$m), "\n"; }
