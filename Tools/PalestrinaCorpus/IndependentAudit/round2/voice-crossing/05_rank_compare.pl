#!/usr/bin/perl
# Round 2 `voice-crossing`: Finding 7 — which phrase-position definition reproduces
# crossing_rank_episodes.csv's PosInUpperPhrase / PosInLowerPhrase, and how many episodes sit at exactly 1.0.
use strict; use warnings;
my $R   = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $OUT = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/voice-crossing';
sub read_csv { my $p = shift; open my $fh, '<', $p or die "$p: $!"; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//;
    my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; my @r; while (<$fh>) { s/\r?\n$//; push @r, [split /,/, $_, -1]; } close $fh; (\%ix, \@r) }
sub norm { my $n = lc shift; $n =~ s/\s+//g; $n =~ s/(\d+|i{1,3}|iv|v)$//; $n }
my ($cx, $cr) = read_csv("$R/crossing_rank_episodes.csv");
my ($mx, $mr) = read_csv("$OUT/sw_rank_episodes.csv");
printf "analyzer rank episodes %d; mine %d\n", scalar @$cr, scalar @$mr;
# my episode kinds
my %kind; for (@$mr) { my $k = norm($_->[$mx->{NameU}]) eq norm($_->[$mx->{NameL}]) ? 'equal-named' : $_->[$mx->{RankAdj}] ? 'adjacent' : 'non-adjacent'; $kind{$k}++; $_->[99] = $k; }
print "my rank-frame episodes by kind: ", join(', ', map { "$_=$kind{$_}" } sort keys %kind), "\n";
# join: File|NameU|NameL|Start|Dur (multiple matches possible for same-named pairs)
my %mine; push @{$mine{join '|', @$_[ @$mx{qw(File NameU NameL Start Dur)} ]}}, $_ for @$mr;
my @defs = qw(D1 D2 D3 D4 D5);
my %agreeU; my %agreeL; my ($matched, $unmatched, $ambig) = (0, 0, 0);
for my $e (@$cr) {
    my $k = join '|', @$e[ @$cx{qw(File UpperVoice LowerVoice StartTick DurTicks)} ];
    my $list = $mine{$k}; unless ($list && @$list) { $unmatched++; next; }
    $ambig++ if @$list > 1; my $m = shift @$list; $matched++;
    for my $d (@defs) { $agreeU{$d}++ if abs($m->[$mx->{"${d}u"}] - $e->[$cx->{PosInUpperPhrase}]) < 0.0015; $agreeL{$d}++ if abs($m->[$mx->{"${d}l"}] - $e->[$cx->{PosInLowerPhrase}]) < 0.0015; }
}
printf "matched %d, unmatched %d, ambiguous keys %d\n", $matched, $unmatched, $ambig;
print "definitions: D1 = episode MIDPOINT vs phrase span first-onset..last-ONSET; D2 = episode START vs onset span;\n";
print "             D3 = midpoint vs first-onset..last-note-END; D4 = start vs ..END; D5 = phrase chosen at the start tick, midpoint in its onset span\n";
printf "  %s: upper agrees %5d (%.2f%%)  lower agrees %5d (%.2f%%)\n", $_, $agreeU{$_}//0, 100*($agreeU{$_}//0)/$matched, $agreeL{$_}//0, 100*($agreeL{$_}//0)/$matched for @defs;
print "\n== episodes at exactly 1.000 under each definition (my sweep, all rank-frame episodes) ==\n";
sub is1 { my $v = shift; $v =~ s/\s+$//; return $v ne 'NA' && abs($v - 1) < 1e-9 }
for my $d (@defs) { my $u = grep { is1($_->[$mx->{"${d}u"}]) } @$mr; my $l = grep { is1($_->[$mx->{"${d}l"}]) } @$mr;
    printf "  %s: upper %5d (%.1f%%)  lower %5d (%.1f%%)\n", $d, $u, 100*$u/@$mr, $l, 100*$l/@$mr; }
my $csvU1 = grep { is1($_->[$cx->{PosInUpperPhrase}]) } @$cr; my $csvL1 = grep { is1($_->[$cx->{PosInLowerPhrase}]) } @$cr;
printf "  CSV: upper %d (%.1f%%)  lower %d (%.1f%%)\n", $csvU1, 100*$csvU1/@$cr, $csvL1, 100*$csvL1/@$cr;
# what is an upper 1.000 under D1?  midpoint on/after the last onset => the crossing's middle falls during the phrase's LAST note
my $single = grep { $_->[$mx->{D1u}] eq '1.000' && $_->[$mx->{UpperPhraseNotes}] == 1 } @$mr;
printf "  of my D1 upper 1.000 rows, %d are single-note phrases\n", $single;
# deciles under D1 / D2 by kind, CSV deciles beside
print "\n== decile histograms (share of episodes, %%) ==\n";
for my $kd ('adjacent', 'non-adjacent', 'equal-named') {
    for my $spec (['CSV upper', $cr, $cx->{PosInUpperPhrase}, 'csv'], ['CSV lower', $cr, $cx->{PosInLowerPhrase}, 'csv'], ['D1 upper', $mr, $mx->{D1u}, 'mine'], ['D1 lower', $mr, $mx->{D1l}, 'mine'],
                  ['D2 upper', $mr, $mx->{D2u}, 'mine'], ['D3 upper', $mr, $mx->{D3u}, 'mine'], ['D1 upper excl 1.0', $mr, $mx->{D1u}, 'excl']) {
        my ($lab, $rows, $col, $src) = @$spec; my @h = (0) x 10; my $n = 0;
        for my $r (@$rows) { my $k = $src eq 'csv' ? $r->[$cx->{PairKind}] : $r->[99]; next unless $k eq $kd; my $p = $r->[$col]; next if $p eq 'NA';
            next if $src eq 'excl' && is1($p); my $d = int($p*10); $d = 9 if $d > 9; $h[$d]++; $n++; }
        printf "  %-13s %-18s n=%5d  %s\n", $kd, $lab, $n, join(' ', map { sprintf '%5.1f', 100*$_/$n } @h);
    }
}
