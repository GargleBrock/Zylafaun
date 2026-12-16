#!/usr/bin/perl
# Round 2 `voice-crossing`: Findings 6 (44.4% vs 36.0%: frame and subset) and 8 (top voice below the bass), from my pair sums.
use strict; use warnings;
my $R   = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $OUT = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/voice-crossing';
sub read_csv { my $p = shift; open my $fh, '<', $p or die "$p: $!"; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//;
    my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; my @r; while (<$fh>) { s/\r?\n$//; push @r, [split /,/, $_, -1]; } close $fh; (\%ix, \@r) }
sub norm { my $n = lc shift; $n =~ s/\s+//g; $n =~ s/(\d+|i{1,3}|iv|v)$//; $n }
my ($px, $pr) = read_csv("$OUT/sw_pairs.csv");
my ($cx, $cr) = read_csv("$R/crossing_prevalence.csv");
my ($kx, $kr) = read_csv("$R/crossing_pairs.csv");
printf "my pairs %d; prevalence rows %d; rank pairs rows %d\n", scalar @$pr, scalar @$cr, scalar @$kr;
# --- quote check of my sums against the two analyzer pair files
my %prev; $prev{join '|', @$_[ @$cx{qw(File UpperScoreIndex LowerScoreIndex)} ]} = $_ for @$cr;
my ($ok, $bad) = (0, 0);
for my $p (@$pr) { my $c = $prev{join '|', @$p[ @$px{qw(File SIu SIl)} ]}; unless ($c) { $bad++; next; }
    ($c->[$cx->{BothSoundingTicks}] == $p->[$px->{Both}] && $c->[$cx->{CrossedTicks}] == $p->[$px->{ScoreCrossed}] && $c->[$cx->{UnisonTicks}] == $p->[$px->{Unison}]
     && $c->[$cx->{Episodes}] == $p->[$px->{ScoreEpisodes}] && (($c->[$cx->{EqualNamed}] eq 'True') == !!$p->[$px->{EqNamed}])) ? $ok++ : $bad++; }
printf "score-frame pair rows reproduced exactly (both, crossed, unison, episodes, equal-named): %d, differing %d\n", $ok, $bad;
# --- Finding 6
my %acc;
for my $p (@$pr) { next unless $p->[$px->{EqNamed}]; my $k = $p->[$px->{ScoreAdj}] ? 'score-adjacent' : 'score-non-adjacent';
    for my $g ($k, 'all') { $acc{$g}{n}++; $acc{$g}{both} += $p->[$px->{Both}]; $acc{$g}{crossed} += $p->[$px->{ScoreCrossed}]; $acc{$g}{inverted} += $p->[$px->{RankInverted}]; $acc{$g}{unison} += $p->[$px->{Unison}];
        $acc{$g}{orderDiffers}++ if ($p->[$px->{RankU}] > $p->[$px->{RankL}]); } }
print "\n== Finding 6: equal-named pairs, score frame (crossed) vs rank frame (inverted) ==\n";
for my $g ('score-adjacent', 'score-non-adjacent', 'all') { my $a = $acc{$g};
    printf "  %-20s pairs %4d (rank order differs from written in %d)  both %12d  score-crossed %.2f%%  rank-inverted %.2f%%  unison %.2f%%\n", $g, $a->{n}, $a->{orderDiffers}, $a->{both}, 100*$a->{crossed}/$a->{both}, 100*$a->{inverted}/$a->{both}, 100*$a->{unison}/$a->{both}; }
# rank-frame check: equal-named rows of crossing_pairs.csv
my ($eb, $ei, $en) = (0, 0, 0); for (@$kr) { next unless $_->[$kx->{PairKind}] eq 'equal-named'; $en++; $eb += $_->[$kx->{BothSoundingTicks}]; $ei += $_->[$kx->{InvertedTicks}]; }
printf "  crossing_pairs.csv equal-named rows: %d pairs, inverted %.2f%% of %d ticks\n", $en, 100*$ei/$eb, $eb;
# --- Finding 8: the top voice below the bass
print "\n== Finding 8: top voice below the bass ==\n";
my %cb; for my $p (@$pr) { my ($nu, $nl) = (norm($p->[$px->{NameU}]), norm($p->[$px->{NameL}])); next unless $nu =~ /^cant/ && $nl =~ /^bass/;
    my $k = $p->[$px->{RankAdj}] ? 'rank-adjacent' : 'rank-non-adjacent'; $cb{$k}{n}++; $cb{$k}{both} += $p->[$px->{Both}]; $cb{$k}{inv} += $p->[$px->{RankInverted}]; $cb{$k}{ep} += $p->[$px->{RankEpisodes}];
    $cb{$k}{scoreCrossed} += $p->[$px->{ScoreCrossed}]; $cb{$k}{scoreEp} += $p->[$px->{ScoreEpisodes}]; }
for my $k (sort keys %cb) { my $a = $cb{$k}; printf "  cant/bass by name, %-18s pairs %4d both %11d  rank-inverted ticks %d (%.4f%%) episodes %d | score-crossed ticks %d episodes %d\n", $k, $a->{n}, $a->{both}, $a->{inv}, 100*$a->{inv}/$a->{both}, $a->{ep}, $a->{scoreCrossed}, $a->{scoreEp}; }
# by rank regardless of names: the top-ranked voice against the bottom-ranked voice of each movement
my %top; for my $p (@$pr) { push @{$top{$p->[$px->{File}]}}, $p; }
my ($tb, $ti, $te, $tn, $sc, $se) = (0, 0, 0, 0, 0, 0);
for my $f (keys %top) { my @ps = @{$top{$f}}; my %ranks; for (@ps) { $ranks{$_->[$px->{RankU}]} = 1; $ranks{$_->[$px->{RankL}]} = 1; } my @rk = sort { $a <=> $b } keys %ranks; next if @rk < 2;
    for (@ps) { my ($a, $b) = sort { $a <=> $b } ($_->[$px->{RankU}], $_->[$px->{RankL}]); next unless $a == $rk[0] && $b == $rk[-1]; $tn++; $tb += $_->[$px->{Both}]; $ti += $_->[$px->{RankInverted}]; $te += $_->[$px->{RankEpisodes}]; $sc += $_->[$px->{ScoreCrossed}]; $se += $_->[$px->{ScoreEpisodes}]; } }
printf "  top-ranked vs bottom-ranked voice by RANK (any names): %d pairs, both %d, rank-inverted ticks %d (%.4f%%), rank episodes %d; written-top under written-bottom: %d ticks, %d episodes\n", $tn, $tb, $ti, 100*$ti/$tb, $te, $sc, $se;
# list the rank-frame cant/bass episodes from crossing_rank_episodes.csv
my ($rx, $rr) = read_csv("$R/crossing_rank_episodes.csv");
print "  cant/bass rows of crossing_rank_episodes.csv:\n";
for (@$rr) { next unless norm($_->[$rx->{UpperVoice}]) =~ /^cant/ && norm($_->[$rx->{LowerVoice}]) =~ /^bass/; printf "    %s start %s dur %s ticks (%s q) depth %s kind %s\n", @$_[ @$rx{qw(File StartTick DurTicks DurQuarters MaxDepthSemis PairKind)} ]; }
