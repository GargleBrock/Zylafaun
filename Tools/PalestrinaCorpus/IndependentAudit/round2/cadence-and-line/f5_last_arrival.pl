#!/usr/bin/perl
# Round-2 verifier `cadence-and-line`. Finding 5: "The very last arrival of all is
# often a plagal-type extension after it (lowest voice falling a fourth)."
# Reading 1 (cadence rows): the last row of each movement in cadences.csv, by Tick,
#   (a) any row, (b) completed rows only, (c) only movements whose last row comes
#   AFTER their last suspension cadence; BassMotion distribution of each.
# Reading 2 (notes.csv, independent of the cadence detector): the movement's final
#   onset; the lowest voice sounding there; its motion into that final sonority.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub rd { my $f = shift; open my $in, '<', "$R/$f" or die; my $h = <$in>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %c; $c{$h[$_]} = $_ for 0..$#h; return ($in, \%c) }
sub show { my ($t, $h) = @_; my $n = 0; $n += $_ for values %$h; print "\n$t  (n = $n)\n"; printf "  %-18s %5d  %5.1f%%\n", $_, $h->{$_}, 100*$h->{$_}/$n for sort { $h->{$b} <=> $h->{$a} } keys %$h }

my ($in, $c) = rd('cadences.csv');
my (%lastAny, %lastDone, %lastSusp);
while (my $l = <$in>) {
  $l =~ s/\r?\n$//; my @r = split /,/, $l, -1;
  my ($f,$t,$ev,$susp,$bm,$deg) = @r[$c->{File},$c->{Tick},$c->{Evaded},$c->{Susp},$c->{BassMotion},$c->{DegreeRelFinal}];
  my $rec = [$t, $bm, $susp, $ev, $deg];
  $lastAny{$f} = $rec if !$lastAny{$f} || $t > $lastAny{$f}[0];
  if ($ev eq 'False') { $lastDone{$f} = $rec if !$lastDone{$f} || $t > $lastDone{$f}[0] }
  if ($ev eq 'False' && $susp ne 'None') { $lastSusp{$f} = $rec if !$lastSusp{$f} || $t > $lastSusp{$f}[0] }
}
close $in;
my (%a, %b, %cc, %kindAfter); my $after = 0; my $sameTick = 0;
for my $f (keys %lastAny) { $a{$lastAny{$f}[1]}++ }
for my $f (keys %lastDone) { $b{$lastDone{$f}[1]}++ }
for my $f (keys %lastSusp) {
  if ($lastDone{$f}[0] > $lastSusp{$f}[0]) { $after++; $cc{$lastDone{$f}[1]}++; $kindAfter{ $lastDone{$f}[2] }++ } else { $sameTick++ }
}
show('1a. BassMotion of the LAST cadence row of each movement (any kind)', \%a);
show('1b. BassMotion of the last COMPLETED row (plain or suspension)', \%b);
printf "\nmovements with a suspension cadence: %d; of these, the last completed row comes after the last suspension cadence in %d, and IS it in %d\n", scalar(keys %lastSusp), $after, $sameTick;
show('1c. BassMotion of that later row (the "extension after it")', \%cc);

# Reading 2: notes.csv
my ($nin, $nc) = rd('notes.csv');
my %notes;   # file -> list of [on, dur, pitch, rank]
my %prev;    # file|rank -> list of pitches in order (we only need the previous note of each)
my %lastNoteOf; # file|rank -> [on, dur, pitch, prevPitch]
while (my $l = <$nin>) {
  $l =~ s/\r?\n$//; my @r = split /,/, $l, -1;
  my ($f,$rank,$on,$dur,$p) = @r[$nc->{File},$nc->{Rank},$nc->{OnTick},$nc->{DurTicks},$nc->{Pitch}];
  my $k = "$f|$rank";
  my $pp = $lastNoteOf{$k} ? $lastNoteOf{$k}[2] : undef;
  $lastNoteOf{$k} = [$on, $dur, $p, $pp, $rank, $f];
}
close $nin;
# per movement: final onset T = max onset over all voices; lowest sounding voice at T
my %byFile; push @{$byFile{$_->[5]}}, $_ for values %lastNoteOf;
my (%m2, %m2b);
for my $f (keys %byFile) {
  my @v = @{$byFile{$f}};
  my ($T) = sort { $b <=> $a } map { $_->[0] } @v;          # last onset in the movement
  my @sounding = grep { $_->[0] <= $T && $_->[0] + $_->[1] > $T } @v;   # last notes sounding at T
  my ($low) = sort { $a->[2] <=> $b->[2] } @sounding;
  my $motion;
  if ($low->[0] < $T) { $motion = 'held' }
  elsif (!defined $low->[3]) { $motion = 'first-note' }
  else { my $d = $low->[2] - $low->[3]; $motion = $d == 0 ? 'repeat' : $d == -5 ? 'falls-4th' : $d == 7 ? 'rises-5th' : $d == -7 ? 'falls-5th' : $d == 5 ? 'rises-4th' : (abs($d) <= 2 ? ($d < 0 ? 'steps-down' : 'steps-up') : ($d == -12 ? 'falls-8ve' : $d == 12 ? 'rises-8ve' : "leap($d)")) }
  $m2{$motion}++;
  # alternative: the outer-bottom voice (greatest rank) regardless of who is lowest at T
  my ($bot) = sort { $b->[4] <=> $a->[4] } @v;
  my $mb;
  if (!defined $bot->[3]) { $mb = 'first-note' } else { my $d = $bot->[2] - $bot->[3]; $mb = $d == 0 ? 'repeat' : $d == -5 ? 'falls-4th' : $d == 7 ? 'rises-5th' : $d == -7 ? 'falls-5th' : $d == 5 ? 'rises-4th' : (abs($d) <= 2 ? ($d < 0 ? 'steps-down' : 'steps-up') : ($d == -12 ? 'falls-8ve' : $d == 12 ? 'rises-8ve' : "leap($d)")) }
  $m2b{$mb}++;
}
show('2a. notes.csv: motion of the LOWEST voice sounding at the movement\'s final onset, into that onset', \%m2);
show('2b. notes.csv: the bottom-ranked voice\'s last melodic interval (its final two notes)', \%m2b);
my $plagal = ($m2{'falls-4th'}//0) + ($m2{'rises-5th'}//0);
my $auth = ($m2{'falls-5th'}//0) + ($m2{'rises-4th'}//0);
printf "\n2a summary: plagal-type (falls a 4th or rises a 5th) %d = %.1f%%; authentic-type (falls a 5th or rises a 4th) %d = %.1f%%\n", $plagal, 100*$plagal/1319, $auth, 100*$auth/1319;
