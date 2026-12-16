#!/usr/bin/perl
# arrivals3.pl - table 5 row 1 ("an entry inside [-1 minim, +1 breve]"): which window gives 72.7 / 62.9;
# and the "nearest entry median" if arrivals with no entry in the window are counted as 0.
use strict; use warnings;
my $res = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
sub openhdr { my $f = shift; open(my $fh, '<', $f) or die "$f: $!"; my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix) }
sub median { my @s = sort { $a <=> $b } @{$_[0]}; my $n = @s; return 'n/a' unless $n; $n % 2 ? $s[($n-1)/2] : ($s[$n/2-1] + $s[$n/2]) / 2 }
my (%arr, %qs, %qs0);
{ my ($fh, $ix) = openhdr("$res/positional_arrivals.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my ($file, $t, $ev, $q) = @f[$ix->{File}, $ix->{Tick}, $ix->{Evaded}, $ix->{QuartersToNearestEntry}];
  my $s = $ev eq 'True' ? 'evaded' : 'resolved'; push @{$arr{$file}}, [$t, $s]; push @{$qs{$s}}, $q if $q ne ''; push @{$qs0{$s}}, ($q eq '' ? 0 : $q) } }
for my $s ('resolved', 'evaded') { printf "%s: median of the file's QuartersToNearestEntry %s (n=%d); with empty cells counted as 0: %s (n=%d)\n", $s, median($qs{$s}), scalar @{$qs{$s}}, median($qs0{$s}), scalar @{$qs0{$s}} }
my @win = (['[-1q,+8q]', -192, 1536, 1, 1], ['[-2q,+8q]', -384, 1536, 1, 1], ['[-2q,+8q)', -384, 1536, 1, 0], ['(-2q,+8q]', -384, 1536, 0, 1], ['[-1q,+8q)', -192, 1536, 1, 0], ['[0,+8q]', 0, 1536, 1, 1], ['[-2q,+4q]', -384, 768, 1, 1], ['[-4q,+8q]', -768, 1536, 1, 1], ['[-1q,+4q]', -192, 768, 1, 1]);
my (%hit, %n); my $curFile = ''; my @cur;
sub process_file { my ($file, $notes) = @_; my $rows = $arr{$file} or return;
  my %seen; my @entries; for (@$notes) { my $k = "$_->[0]|$_->[3]"; next if $seen{$k}++; push @entries, $_->[1] } @entries = sort { $a <=> $b } @entries;
  for my $r (@$rows) { my ($t, $s) = @$r; $n{$s}++;
    for my $w (@win) { my ($name, $lo, $hi, $incLo, $incHi) = @$w; my $any = 0;
      for my $e (@entries) { my $off = $e - $t; next if $off < $lo || ($off == $lo && !$incLo); last if $off > $hi; next if $off == $hi && !$incHi; $any = 1; last }
      $hit{$name}{$s} += $any } } }
my ($fh, $ix) = openhdr("$res/notes.csv");
while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my ($file, $rank, $on, $dur, $phrase) = @f[$ix->{File}, $ix->{Rank}, $ix->{OnTick}, $ix->{DurTicks}, $ix->{PhraseIndex}];
  if ($file ne $curFile) { process_file($curFile, \@cur) if @cur; @cur = (); $curFile = $file } push @cur, [$rank, $on, $dur, $phrase] }
process_file($curFile, \@cur) if @cur;
print "share of arrivals with a phrase entry (any voice) inside the window; document row 1 says resolved 72.7% / evaded 62.9%:\n";
for my $w (@win) { my $name = $w->[0]; printf "  %-12s resolved %.1f%%  evaded %.1f%%\n", $name, 100*($hit{$name}{resolved} // 0)/$n{resolved}, 100*($hit{$name}{evaded} // 0)/$n{evaded} }
