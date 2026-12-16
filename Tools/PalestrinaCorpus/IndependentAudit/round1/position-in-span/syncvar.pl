#!/usr/bin/perl
# syncvar.pl - which definition of "minim syncope" reproduces the file's MinimSyncopePer100?
# Rates per 100 notes in deciles 1-8 (All, included, written reading), where my note counts equal the file's.
use strict; use warnings;
my $res = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
my $me  = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/position-in-span";
sub openhdr { my $f = shift; open(my $fh, '<', $f) or die "$f: $!"; my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix) }
my %tpb; { my ($fh, $ix) = openhdr("$me/file_summary.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; $tpb{$f[0]} = $f[5] } }
my %spans; { my ($fh, $ix) = openhdr("$res/positional_spans.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; push @{$spans{$f[$ix->{File}]}}, [$f[$ix->{StartTick}], $f[$ix->{EndTick}], $f[$ix->{BelowDecileFloor}] eq 'True' ? 1 : 0] } }
$_ = [ sort { $a->[0] <=> $b->[0] } @$_ ] for values %spans;
sub decile { my ($sp, $t) = @_; return -1 if $t > $sp->[-1][1] || $t < $sp->[0][0];
  my ($lo, $hi) = (0, $#$sp); while ($lo < $hi) { my $m = int(($lo+$hi+1)/2); if ($sp->[$m][0] < $t) { $lo = $m } else { $hi = $m - 1 } }
  my $s = $sp->[$lo]; return -1 if $s->[2]; my $d = int(10 * ($t - $s->[0]) / ($s->[1] - $s->[0])); $d > 9 ? 9 : $d }
my @names = ('V1 weak-minim onset, dur>2q', 'V2 V1 and dur<=4q', 'V3 V1 and preceded contiguously (gap 0)', 'V4 V1 and not a phrase entry (gap<1q)',
  'V5 V1 and dur is 3q or 4q exactly', 'V6 weak-minim onset, dur>=4q', 'V7 V1 and dur not 3q (no dotted minim)', 'V8 V1, strong = every other minim counted from bar start (3/2 too)',
  'V9 V1 and ends on a weak minim or later (dur>=4q or dur=3q... ) -> dur>2q and (on+dur) not on strong', 'V10 onset on ANY minim position (q even), dur>2q', 'V11 V1 and the note is a MINIM-class value (2q<=dur<4q) i.e. 3q only',
  'V12 onset on weak minim, dur>2q, and NOT followed contiguously by a same-pitch note');
my (%n, %hit, $prevFile, $prevRank, $prevEnd, @buf);
my ($fh, $ix) = openhdr("$res/notes.csv");
my @rows;
sub flush { # process one voice's rows
  for my $i (0..$#rows) { my ($file, $on, $dur, $beat, $phrase, $pitch) = @{$rows[$i]};
    my $sp = $spans{$file} or next; my $d = decile($sp, $on); next if $d < 1 || $d > 8; $n{$d}++;
    my $tb = $tpb{$file}; next if $beat != int($beat); my $q = $beat - 1; next if $q % 2;
    my $strong42 = ($tb == 1536) ? ($q == 0 || $q == 4) : ($q == 0);
    my $gap = $i > 0 ? $on - ($rows[$i-1][1] + $rows[$i-1][2]) : -1;
    my $nextSame = ($i < $#rows && $rows[$i+1][5] == $pitch && $rows[$i+1][1] == $on + $dur) ? 1 : 0;
    my $v1 = (!$strong42 && $dur > 384) ? 1 : 0;
    my @v = ($v1, ($v1 && $dur <= 768) ? 1 : 0, ($v1 && $gap == 0) ? 1 : 0, ($v1 && $gap >= 0 && $gap < 192) ? 1 : 0, ($v1 && ($dur == 576 || $dur == 768)) ? 1 : 0,
      (!$strong42 && $dur >= 768) ? 1 : 0, ($v1 && $dur != 576) ? 1 : 0, (($q % 4 == 2) && $dur > 384) ? 1 : 0,
      ($v1 && (($on + $dur - ($on - $q * 192)) / 192) % 4 != 0) ? 1 : 0, ($dur > 384) ? 1 : 0, ($v1 && $dur < 768) ? 1 : 0, ($v1 && !$nextSame) ? 1 : 0);
    $hit{$_}{$d} += $v[$_] for 0..$#v } }
while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my ($file, $rank, $on, $dur, $pitch, $beat, $phrase) = @f[$ix->{File}, $ix->{Rank}, $ix->{OnTick}, $ix->{DurTicks}, $ix->{Pitch}, $ix->{Beat}, $ix->{PhraseIndex}];
  if (!defined $prevFile || $file ne $prevFile || $rank != $prevRank) { @rows = sort { $a->[1] <=> $b->[1] } @rows; flush(); @rows = () }
  push @rows, [$file, $on, $dur, $beat, $phrase, $pitch]; ($prevFile, $prevRank) = ($file, $rank) }
@rows = sort { $a->[1] <=> $b->[1] } @rows; flush();
print "file (written, All, included) deciles 1-8: 6.13 5.38 5.91 5.67 6.37 6.39 7.56 8.01\n";
for my $k (0..$#names) { printf "%-100s %s\n", $names[$k], join(' ', map { sprintf "%.2f", 100*($hit{$k}{$_} // 0)/$n{$_} } 1..8) }
