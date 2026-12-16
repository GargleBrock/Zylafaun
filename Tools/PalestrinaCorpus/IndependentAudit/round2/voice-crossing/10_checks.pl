#!/usr/bin/perl
# Round 2 `voice-crossing`: two small checks for the report — (a) the superseded fixed-rank-pair classifier's
# inverted share from my pair sums (the §8.1 text says the bucket read 11.9%); (b) depth agreement between my
# rank-frame episodes and crossing_rank_episodes.csv.
use strict; use warnings;
my $R   = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $OUT = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/voice-crossing';
sub read_csv { my $p = shift; open my $fh, '<', $p or die "$p: $!"; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//;
    my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; my @r; while (<$fh>) { s/\r?\n$//; push @r, [split /,/, $_, -1]; } close $fh; (\%ix, \@r) }
my ($px, $pr) = read_csv("$OUT/sw_pairs.csv");
my %fixed = map { $_ => 1 } ('0,1', '2,3', '4,5', '6,7');
my (%acc);
for my $p (@$pr) { my ($ru, $rl) = sort { $a <=> $b } ($p->[$px->{RankU}], $p->[$px->{RankL}]);
    my $g = $fixed{"$ru,$rl"} ? 'fixed-list pair' : ($p->[$px->{RankAdj}] ? 'other rank-adjacent' : 'rank-non-adjacent');
    $acc{$g}{n}++; $acc{$g}{both} += $p->[$px->{Both}]; $acc{$g}{inv} += $p->[$px->{RankInverted}]; $acc{$g}{eq} += $p->[$px->{EqNamed}]; }
print "(a) superseded classifier, rank frame:\n";
printf "  %-20s pairs %5d (of which truly equal-named %4d)  inverted %.2f%% of %d ticks\n", $_, $acc{$_}{n}, $acc{$_}{eq}, 100*$acc{$_}{inv}/$acc{$_}{both}, $acc{$_}{both} for sort keys %acc;
my ($cx, $cr) = read_csv("$R/crossing_rank_episodes.csv");
my ($mx, $mr) = read_csv("$OUT/sw_rank_episodes.csv");
my %mine; push @{$mine{join '|', @$_[ @$mx{qw(File NameU NameL Start Dur)} ]}}, $_ for @$mr;
my ($m, $dOK, $badAmbig, $badClean) = (0, 0, 0, 0);
my %size; $size{$_} = scalar @{$mine{$_}} for keys %mine;
for my $e (@$cr) { my $k = join '|', @$e[ @$cx{qw(File UpperVoice LowerVoice StartTick DurTicks)} ]; my $l = $mine{$k}; next unless $l && @$l; my $x = shift @$l; $m++;
    if ($x->[$mx->{Depth}] == $e->[$cx->{MaxDepthSemis}]) { $dOK++ } elsif ($size{$k} > 1) { $badAmbig++ } else { $badClean++; print "  clean-key depth mismatch: $k mine=$x->[$mx->{Depth}] csv=$e->[$cx->{MaxDepthSemis}]\n" if $badClean <= 5; } }
printf "(b) rank episodes matched %d; depth equal in %d; mismatches on ambiguous (same-named collision) keys %d, on unambiguous keys %d\n", $m, $dOK, $badAmbig, $badClean;
