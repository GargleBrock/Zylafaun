#!/usr/bin/perl
# arrivals2.pl - table 5 straight from positional_arrivals.csv (by Evaded), then from notes.csv:
# which entry window and which nearest/earliest rule reproduce the file's QuartersToNearestEntry,
# and what the file's 129 GeneralPause=True arrivals actually are.
use strict; use warnings;
my $res = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
sub openhdr { my $f = shift; open(my $fh, '<', $f) or die "$f: $!"; my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix) }
sub median { my @s = sort { $a <=> $b } @{$_[0]}; my $n = @s; return 'n/a' unless $n; $n % 2 ? $s[($n-1)/2] : ($s[$n/2-1] + $s[$n/2]) / 2 }
my (%F, %arr, %qs);
{ my ($fh, $ix) = openhdr("$res/positional_arrivals.csv");
  while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my ($file, $t, $ev, $q, $sb, $br, $gp, $va, $vm) = @f[$ix->{File}, $ix->{Tick}, $ix->{Evaded}, $ix->{QuartersToNearestEntry}, $ix->{EntryWithinSemibreveAfter}, $ix->{EntryWithinBreveAfter}, $ix->{GeneralPause}, $ix->{VoicesAtArrival}, $ix->{VoicesAfterMinim}];
    my $s = $ev eq 'True' ? 'evaded' : 'resolved'; my $h = $F{$s} //= {}; $h->{n}++; $h->{anyq}++ if $q ne ''; push @{$qs{$s}}, $q if $q ne ''; $h->{sb}++ if $sb eq 'True'; $h->{br}++ if $br eq 'True'; $h->{gp}++ if $gp eq 'True'; $h->{va} += $va; $h->{vm} += $vm;
    push @{$arr{$file}}, { t => $t, ev => $ev, q => $q, gp => $gp } } }
print "TABLE 5 from positional_arrivals.csv\n";
for my $s ('resolved', 'evaded') { my $h = $F{$s}; my $n = $h->{n};
  printf "  %-8s n=%d  nearest-entry present %.2f%%  within semibreve %.2f%%  within breve %.2f%%  nearest median %s  general pause %.2f%% (%d)  voices at %.3f  after minim %.3f\n", $s, $n, 100*$h->{anyq}/$n, 100*$h->{sb}/$n, 100*$h->{br}/$n, median($qs{$s}), 100*$h->{gp}/$n, $h->{gp}, $h->{va}/$n, $h->{vm}/$n }
my %lastEnd; { my ($fh, $ix) = openhdr("$res/positional_spans.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my ($file, $e) = @f[$ix->{File}, $ix->{EndTick}]; $lastEnd{$file} = $e if !defined $lastEnd{$file} || $e > $lastEnd{$file} } }
my (%agree, %anyShare, %meds, %gpk);
my $curFile = ''; my @cur;
sub process_file { my ($file, $notes) = @_; my $rows = $arr{$file} or return;
  my %delta; for (@$notes) { $delta{$_->[1]}++; $delta{$_->[1] + $_->[2]}-- }
  my @ticks = sort { $a <=> $b } keys %delta; my @cnt; my $c = 0; for (@ticks) { $c += $delta{$_}; push @cnt, $c }
  my $end = 0; for (@$notes) { my $e = $_->[1] + $_->[2]; $end = $e if $e > $end }
  my %seen; my @entries; for (@$notes) { my $k = "$_->[0]|$_->[3]"; next if $seen{$k}++; push @entries, $_->[1] } @entries = sort { $a <=> $b } @entries;
  for my $r (@$rows) { my $t = $r->{t}; my $s = $r->{ev} eq 'True' ? 'evaded' : 'resolved';
    my %cand = ('nearest[-2,+4]' => undef, 'earliest[-2,+4]' => undef, 'nearest[-2,+8]' => undef, 'earliest[-2,+8]' => undef, 'nearest-neg-tie[-2,+8]' => undef, 'nearest[-4,+8]' => undef);
    for my $e (@entries) { my $off = $e - $t; next if $off < -768; last if $off > 1536;
      for my $w (['[-2,+4]', -384, 768], ['[-2,+8]', -384, 1536], ['[-4,+8]', -768, 1536]) { my ($name, $lo, $hi) = @$w; next if $off < $lo || $off > $hi;
        my $k = "nearest$name"; if (exists $cand{$k}) { $cand{$k} = $off if !defined $cand{$k} || abs($off) < abs($cand{$k}) || (abs($off) == abs($cand{$k}) && $off > $cand{$k}) }
        $k = "earliest$name"; if (exists $cand{$k}) { $cand{$k} = $off if !defined $cand{$k} }
        $k = "nearest-neg-tie$name"; if (exists $cand{$k}) { $cand{$k} = $off if !defined $cand{$k} || abs($off) < abs($cand{$k}) } } }
    for my $k (keys %cand) { my $mine = defined $cand{$k} ? sprintf("%.2f", $cand{$k}/192) + 0 : ''; my $theirs = $r->{q} eq '' ? '' : $r->{q} + 0;
      $agree{$k}++ if $mine eq $theirs; $anyShare{$k}{$s}{n}++; $anyShare{$k}{$s}{any}++ if defined $cand{$k}; push @{$meds{$k}{$s}}, $cand{$k}/192 if defined $cand{$k} }
    # general pause investigation
    my $isFinal = (exists $lastEnd{$file} && $t == $lastEnd{$file}) ? 1 : 0;
    my $silentAtEnd = 0; { my ($lo, $hi) = (0, $#ticks); my $x = $t + 768; if ($x >= $ticks[0]) { while ($lo < $hi) { my $m = int(($lo+$hi+1)/2); if ($ticks[$m] <= $x) { $lo = $m } else { $hi = $m - 1 } } $silentAtEnd = $cnt[$lo] == 0 ? 1 : 0 } }
    my $minInside = undef; { for my $j (0..$#ticks) { next if $ticks[$j] < $t; last if $ticks[$j] >= $t + 768; $minInside = $cnt[$j] if !defined $minInside || $cnt[$j] < $minInside } }
    my $soundingAtT = 0; { my ($lo, $hi) = (0, $#ticks); while ($lo < $hi) { my $m = int(($lo+$hi+1)/2); if ($ticks[$m] <= $t) { $lo = $m } else { $hi = $m - 1 } } $soundingAtT = $cnt[$lo] }
    my $minAll = defined $minInside && $minInside < $soundingAtT ? $minInside : $soundingAtT;
    my $endsWithin = ($end <= $t + 768) ? 1 : 0;
    if ($r->{gp} eq "True") { $gpk{"file-true [$s]: " . ($isFinal ? 'final arrival' : 'interior') . ", movement ends within the semibreve=$endsWithin, min voices inside [t,t+4q)=$minAll, silent at t+4q=$silentAtEnd"}++ }
    $gpk{'mine-true(min inside=0)'}++ if $minAll == 0; $gpk{'mine-true-incl-endpoint'}++ if $minAll == 0 || $silentAtEnd;
    $gpk{"incl-endpoint by set: $s"}++ if $minAll == 0 || $silentAtEnd;
  } }
my ($fh, $ix) = openhdr("$res/notes.csv");
while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my ($file, $rank, $on, $dur, $phrase) = @f[$ix->{File}, $ix->{Rank}, $ix->{OnTick}, $ix->{DurTicks}, $ix->{PhraseIndex}];
  if ($file ne $curFile) { process_file($curFile, \@cur) if @cur; @cur = (); $curFile = $file } push @cur, [$rank, $on, $dur, $phrase] }
process_file($curFile, \@cur) if @cur;
print "nearest-entry rule agreement with the file's QuartersToNearestEntry (of 26439 rows):\n";
for my $k (sort keys %agree) { printf "  %-24s agree %d; any-entry share resolved %.1f%% evaded %.1f%%; median resolved %s evaded %s\n", $k, $agree{$k}, 100*$anyShare{$k}{resolved}{any}/$anyShare{$k}{resolved}{n}, 100*$anyShare{$k}{evaded}{any}/$anyShare{$k}{evaded}{n}, median($meds{$k}{resolved}), median($meds{$k}{evaded}) }
print "general pause: ", join("\n  ", '', map {"$_ => $gpk{$_}"} sort keys %gpk), "\n";
