#!/usr/bin/perl
# §7.2 attack-event texture before/during/after blocks, re-derived from notes.csv (attack event = a tick at which >= 1 voice attacks; its
# simultaneity = number of voices attacking at that tick). Windows: pre [S-1536, S), during [S, E), post [E, E+1536).
use strict; use warnings;
my $res = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub mean { my $s = 0; $s += $_ for @_; return @_ ? $s/@_ : 0; }
sub p { sprintf('%.2f%%', 100*shift) }
my %blocks; my %col;
open my $T, '<', "$res/triad_runs.csv" or die; my $h = <$T>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; $h =~ tr/\r//d; my @hd = split /,/, $h; $col{$hd[$_]} = $_ for 0..$#hd;
while (<$T>) { chomp; tr/\r//d; my @c = split /,/; next unless $c[$col{IsBlock}] eq 'True'; push @{$blocks{$c[0]}}, \@c; }
close $T;
my (%att, %fs, %fe, %lastAtt);
open my $N, '<', "$res/notes.csv" or die; $h = <$N>;
while (<$N>) { chomp; tr/\r//d; my @c = split /,/; my ($f,$on,$du) = @c[0,4,5]; $att{$f}{$on}++; $fs{$f} = $on if !defined $fs{$f} || $on < $fs{$f}; my $e = $on+$du; $fe{$f} = $e if !defined $fe{$f} || $e > $fe{$f}; $lastAtt{$f} = $on if !defined $lastAtt{$f} || $on > $lastAtt{$f}; }
close $N;
sub winstat { my ($f, $a, $b) = @_; my ($n,$sum,$c3,$c4) = (0,0,0,0); for my $t (keys %{$att{$f}}) { next if $t < $a || $t >= $b; my $k = $att{$f}{$t}; $n++; $sum += $k; $c3++ if $k >= 3; $c4++ if $k >= 4; } return ($n,$sum,$c3,$c4); }
my %sel; # criterion -> list of [pre,dur,post,len,block]
my %match;
for my $f (sort keys %blocks) { for my $b (@{$blocks{$f}}) { my ($S,$E) = ($b->[$col{StartTick}], $b->[$col{EndTick}]);
  my @pre = winstat($f, $S-1536, $S); my @dur = winstat($f, $S, $E); my @post = winstat($f, $E, $E+1536);
  my $rec = [\@pre, \@dur, \@post, $E-$S, $b];
  push @{$sel{'all blocks'}}, $rec;
  my $ext = ($S - 1536 >= $fs{$f} && $E + 1536 <= $fe{$f});
  push @{$sel{'c1 windows inside extent [first attack, last release]'}}, $rec if $ext;
  push @{$sel{'c2 pre and post windows each hold >= 1 attack'}}, $rec if $pre[0] > 0 && $post[0] > 0;
  push @{$sel{'c3 c1 and c2'}}, $rec if $ext && $pre[0] > 0 && $post[0] > 0;
  push @{$sel{'c4 pre inside extent, post holds >= 1 attack'}}, $rec if $S - 1536 >= $fs{$f} && $post[0] > 0;
  push @{$sel{'c5 pre window starts >= 0, post window ends <= last attack + 1536'}}, $rec if $S - 1536 >= 0 && $E + 1536 <= $lastAtt{$f} + 1536;
  push @{$sel{'c6 pre window starts >= 0, post window ends <= last attack'}}, $rec if $S - 1536 >= 0 && $E + 1536 <= $lastAtt{$f};
  # agreement with the file's own columns
  $match{PreAttackDensity}++ if abs($pre[0]/2 - $b->[$col{PreAttackDensity}]) < 0.002; $match{DurAttackDensity}++ if abs($dur[0]/(($E-$S)/768) - $b->[$col{DurAttackDensity}]) < 0.002; $match{PostAttackDensity}++ if abs($post[0]/2 - $b->[$col{PostAttackDensity}]) < 0.002;
  $match{PreMeanSimul}++ if $pre[0] && abs($pre[1]/$pre[0] - $b->[$col{PreMeanSimul}]) < 0.002; $match{PreSimul3Share}++ if $pre[0] && abs($pre[2]/$pre[0] - $b->[$col{PreSimul3Share}]) < 0.002;
  $match{PostMeanSimul}++ if $post[0] && abs($post[1]/$post[0] - $b->[$col{PostMeanSimul}]) < 0.002; $match{DurSimul3Share}++ if $dur[0] && abs($dur[2]/$dur[0] - $b->[$col{DurSimul3Share}]) < 0.002; } }
my $nall = @{$sel{'all blocks'}};
print "blocks: $nall\nper-block agreement of my window statistics with the triad_runs columns (|diff| < 0.002): ", join(', ', map { "$_ $match{$_}" } sort keys %match), "\n";
for my $crit (sort keys %sel) { my $set = $sel{$crit}; my $n = @$set; printf "\n%s: n = %d\n", $crit, $n;
  for my $wi (0..2) { my $lab = ('before','during','after')[$wi]; my (@dens,@sim,@s3,@s4); my ($pN,$pSum,$p3,$p4,$pLen) = (0,0,0,0,0);
    for my $r (@$set) { my ($n_,$sum,$c3,$c4) = @{$r->[$wi]}; my $len = $wi == 1 ? $r->[3] : 1536; push @dens, $n_/($len/768); if ($n_) { push @sim, $sum/$n_; push @s3, $c3/$n_; push @s4, $c4/$n_ } $pN += $n_; $pSum += $sum; $p3 += $c3; $p4 += $c4; $pLen += $len; }
    printf "  %-6s mean of per-block values: attacks/semibreve %.3f, voices attacking together %.3f, >=3 together %s, >=4 together %s   | pooled: %.3f, %.3f, %s, %s\n", $lab, mean(@dens), mean(@sim), p(mean(@s3)), p(mean(@s4)), $pLen ? $pN/($pLen/768) : 0, $pN ? $pSum/$pN : 0, p($pN ? $p3/$pN : 0), p($pN ? $p4/$pN : 0); }
  # per-block deltas (simultaneity and density), blocks with events in all three windows
  my (@dSimIn,@dSimOut,@dDenIn,@dDenOut); for my $r (@$set) { my ($pr,$du,$po) = @$r[0..2]; next unless $pr->[0] && $du->[0] && $po->[0]; push @dSimIn, $du->[1]/$du->[0] - $pr->[1]/$pr->[0]; push @dSimOut, $po->[1]/$po->[0] - $du->[1]/$du->[0]; push @dDenIn, $du->[0]/($r->[3]/768) - $pr->[0]/2; push @dDenOut, $po->[0]/2 - $du->[0]/($r->[3]/768); }
  printf "  per-block deltas (n %d): simultaneity in %+.3f out %+.3f; attack density in %+.3f out %+.3f\n", scalar(@dSimIn), mean(@dSimIn), mean(@dSimOut), mean(@dDenIn), mean(@dDenOut); }
