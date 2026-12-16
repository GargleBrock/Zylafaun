#!/usr/bin/perl
# Round 2 `voice-crossing`: two last readings for Finding 1 — (i) "differently-named" under the superseded
# fixed-pair classifier ((0,1),(2,3),(4,5),(6,7) = equal-named, all else differently-named), in both frames;
# (ii) the double-choir seam pairs (written bass directly above a written cant): how many episodes, how long.
use strict; use warnings;
my $R   = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $OUT = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/voice-crossing';
sub read_csv { my $p = shift; open my $fh, '<', $p or die "$p: $!"; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//;
    my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; my @r; while (<$fh>) { s/\r?\n$//; push @r, [split /,/, $_, -1]; } close $fh; (\%ix, \@r) }
sub stats { my ($label, @q) = @_; my $n = @q; return printf "%-55s n=0\n", $label unless $n; my @s = sort { $a <=> $b } @q;
    my ($m1,$m2) = $n % 2 ? ($s[($n-1)/2]) x 2 : ($s[$n/2-1], $s[$n/2]); my $nr = $s[int(0.9*$n+0.999999)-1]; my $gt = grep { $_ > 8 } @s;
    printf "%-55s n=%6d med=%s/%s p90=%g  >breve %.2f%% (%d)\n", $label, $n, $m1, $m2, $nr, 100*$gt/$n, $gt; }
my %fixed = map { $_ => 1 } ('0,1', '2,3', '4,5', '6,7');
my ($sx, $sr) = read_csv("$OUT/sw_score_episodes.csv");
my ($rx, $rr) = read_csv("$OUT/sw_rank_episodes.csv");
print "== (i) the superseded fixed-pair classifier ==\n";
stats("score frame, adjacent, SI pair NOT in fixed list", map { $_->[$sx->{Dur}]/192 } grep { $_->[$sx->{ScoreAdj}] && !$fixed{"$_->[$sx->{SIu}],$_->[$sx->{SIl}]"} } @$sr);
stats("score frame, adjacent, SI pair in fixed list", map { $_->[$sx->{Dur}]/192 } grep { $_->[$sx->{ScoreAdj}] && $fixed{"$_->[$sx->{SIu}],$_->[$sx->{SIl}]"} } @$sr);
stats("rank frame, adjacent, rank pair NOT in fixed list", map { $_->[$rx->{Dur}]/192 } grep { $_->[$rx->{RankAdj}] && !$fixed{"$_->[$rx->{RankU}],$_->[$rx->{RankL}]"} } @$rr);
stats("rank frame, adjacent, rank pair in fixed list", map { $_->[$rx->{Dur}]/192 } grep { $_->[$rx->{RankAdj}] && $fixed{"$_->[$rx->{RankU}],$_->[$rx->{RankL}]"} } @$rr);
stats("rank frame, all, rank pair NOT in fixed list", map { $_->[$rx->{Dur}]/192 } grep { !$fixed{"$_->[$rx->{RankU}],$_->[$rx->{RankL}]"} } @$rr);
print "\n== (ii) the double-choir seam: written bass directly above a written cant ==\n";
my @seam = grep { $_->[$sx->{ScoreAdj}] && lc($_->[$sx->{NameU}]) =~ /^bass/ && lc($_->[$sx->{NameL}]) =~ /^cant/ } @$sr;
my %files; $files{$_->[$sx->{File}]}++ for @seam;
stats(sprintf("seam episodes (%d movements)", scalar keys %files), map { $_->[$sx->{Dur}]/192 } @seam);
my @dn = grep { $_->[$sx->{ScoreAdj}] && lc($_->[$sx->{NameU}]) ne lc($_->[$sx->{NameL}]) } @$sr;
stats("all differently-named adjacent (check: 11,807)", map { $_->[$sx->{Dur}]/192 } @dn);
stats("differently-named adjacent WITHOUT the seam pairs", map { $_->[$sx->{Dur}]/192 } grep { !(lc($_->[$sx->{NameU}]) =~ /^bass/ && lc($_->[$sx->{NameL}]) =~ /^cant/) } @dn);
my $longest = (sort { $b->[$sx->{Dur}] <=> $a->[$sx->{Dur}] } @seam)[0];
printf "longest seam episode: %s start %d, %d ticks = %g quarters\n", $longest->[$sx->{File}], $longest->[$sx->{Start}], $longest->[$sx->{Dur}], $longest->[$sx->{Dur}]/192 if $longest;
# how many of the 1,283 differently-named episodes longer than a breve are seam episodes?
my $seamLong = grep { $_->[$sx->{Dur}] > 1536 } @seam; my $dnLong = grep { $_->[$sx->{Dur}] > 1536 } @dn;
printf "differently-named adjacent episodes > breve: %d, of which seam %d\n", $dnLong, $seamLong;
