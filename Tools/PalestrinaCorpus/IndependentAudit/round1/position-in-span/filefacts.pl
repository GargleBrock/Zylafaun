#!/usr/bin/perl
# filefacts.pl - exact figures straight from the analyzer's own CSVs, for the "does the document quote
# the file correctly" half of the check: table 7 rates per 100 notes per cell, table 4 decile shares,
# table 1's by-position crotchet-or-shorter line, the corpus file kinds.
use strict; use warnings;
my $res = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
my $me  = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/position-in-span";
sub openhdr { my $f = shift; open(my $fh, '<', $f) or die "$f: $!"; my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix) }
my %mix; { my ($fh, $ix) = openhdr("$res/positional_duration_mix.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my %r; $r{$_} = $f[$ix->{$_}] for keys %$ix; $mix{"$r{Reading}|$r{Coordinate}|$r{Cell}|$r{Group}|$r{Declamatory}"} = \%r } }
# table 7 from the episodes file
my (%epi, %epiGroup, $epiAll, $epiIn); my (@nc, @dq);
{ my ($fh, $ix) = openhdr("$res/positional_crotchet_episodes.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my ($g, $nc, $dq, $dec, $bk) = @f[$ix->{Group}, $ix->{NoteCount}, $ix->{DurQuarters}, $ix->{Decile}, $ix->{Bucket}];
  $epiAll++; push @nc, $nc; push @dq, $dq; next if $bk eq ''; $epiIn++; $epi{"decile|$dec"}++ if $dec >= 0; $epi{"bucket|$bk"}++; $epiGroup{$g}++ } }
sub median { my @s = sort { $a <=> $b } @{$_[0]}; my $n = @s; $n % 2 ? $s[($n-1)/2] : ($s[$n/2-1] + $s[$n/2]) / 2 }
printf "TABLE 7 (file): episodes %d rows, %d inside a span; median notes %s, median quarters %s\n", $epiAll, $epiIn, median(\@nc), median(\@dq);
print "  per 100 notes, deciles: ", join(' ', map { my $n = $mix{"written|decile|$_|All|included"}{Notes}; sprintf "%.2f", 100*($epi{"decile|$_"} // 0)/$n } 0..9), "\n";
print "  per 100 notes, buckets: ", join(' ', map { my $n = $mix{"written|bucket|$_|All|included"}{Notes}; sprintf "%s=%.2f (%d/%d)", $_, 100*($epi{"bucket|$_"} // 0)/$n, $epi{"bucket|$_"} // 0, $n } '0-2', '2-4', '4-8', '8+'), "\n";
for my $g ('outer-top', 'internal', 'outer-bottom') { my $n = 0; $n += $mix{"written|bucket|$_|$g|included"}{Notes} for '0-2', '2-4', '4-8', '8+'; printf "  per 100 notes, %s: %.2f (%d/%d)\n", $g, 100*$epiGroup{$g}/$n, $epiGroup{$g}, $n }
# table 4 decile shares from the entries file
my (%ed, $en); { my ($fh, $ix) = openhdr("$res/positional_entries.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my $d = $f[$ix->{Decile}]; next if $d < 0; $ed{$d}++; $en++ } }
print "TABLE 4 (file) entry decile shares (n=$en): ", join(' ', map { sprintf "%.2f", 100*$ed{$_}/$en } 0..9), "\n";
# table 1 by position: crotchet-or-shorter per decile, from the mix file
for my $g ('outer-top', 'internal', 'outer-bottom') { my $n = 0; my @s; for my $d (0..9) { my $r = $mix{"written|decile|$d|$g|included"}; $n += $r->{Notes}; push @s, sprintf "%.2f", $r->{CrotchetPct} + $r->{QuaverPct} } print "TABLE 1 by position (file) $g (n=$n): @s\n" }
# bottom voice final decile = slowest cell among the by-position deciles?
my @cells; for my $g ('outer-top', 'internal', 'outer-bottom') { for my $d (0..9) { my $r = $mix{"written|decile|$d|$g|included"}; push @cells, [$g, $d, $r->{MeanDurQ}, $r->{CrotchetPct} + $r->{QuaverPct}] } }
my ($slowMean) = sort { $b->[2] <=> $a->[2] } @cells; my ($slowCrot) = sort { $a->[3] <=> $b->[3] } @cells;
print "slowest by-position decile cell: by mean duration $slowMean->[0] dec $slowMean->[1] ($slowMean->[2]); by crotchet-or-shorter $slowCrot->[0] dec $slowCrot->[1] ($slowCrot->[3]%)\n";
# "lower voices are slower at every position": compare groups per decile
my @viol; for my $d (0..9) { my ($t, $i, $b) = map { $mix{"written|decile|$d|$_|included"} } 'outer-top', 'internal', 'outer-bottom'; push @viol, "dec $d: bottom crotchet share $b->{CrotchetPct}+$b->{QuaverPct} not below internal" if $b->{CrotchetPct} + $b->{QuaverPct} >= $i->{CrotchetPct} + $i->{QuaverPct}; push @viol, "dec $d: bottom mean $b->{MeanDurQ} not above internal $i->{MeanDurQ}" if $b->{MeanDurQ} <= $i->{MeanDurQ}; push @viol, "dec $d: internal mean $i->{MeanDurQ} not above top $t->{MeanDurQ}" if $i->{MeanDurQ} <= $t->{MeanDurQ} }
print "ordering violations: ", (@viol ? join('; ', @viol) : 'none (bottom slower than internal at every decile on both measures; internal slower than top on mean duration at every decile)'), "\n";
# corpus file kinds
my ($krn, $mid) = (0, 0); { my ($fh, $ix) = openhdr("$me/file_summary.csv"); while (<$fh>) { /\.krn,/ ? $krn++ : /\.mid,/ ? $mid++ : 0 } } print "movements: $krn kern, $mid MIDI\n";
# table 1 prose: mean duration range over deciles 1-8, dec 0, dec 9 (file)
my @m = map { $mix{"written|decile|$_|All|included"}{MeanDurQ} } 0..9; my @mid = sort { $a <=> $b } @m[1..8]; print "TABLE 1 (file) mean duration: dec 0 $m[0]; deciles 1-8 range $mid[0]-$mid[-1]; dec 9 $m[9]\n";
