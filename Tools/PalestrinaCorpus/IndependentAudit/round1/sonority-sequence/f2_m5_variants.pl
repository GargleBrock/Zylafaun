#!/usr/bin/perl
# Audit sonority-sequence / §18.6 M5 : probe candidate definitions of "a semibreve-long passage in which every
# voice literally repeats the preceding semibreve" against slice_repeats.csv, from notes.csv (voice-exact).
# Also prints the texture around the file rows my base definition does not reproduce.
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
sub rd { my $l = shift; chomp $l; $l =~ s/\r$//; return split /,/, $l; }

my (%srKey, @srRows); open my $SR, '<', "$R/slice_repeats.csv" or die $!; <$SR>;
while (<$SR>) { my @f = rd($_); $srKey{"$f[0]|$f[3]"} = 1; push @srRows, [@f]; } close $SR;

open my $N, '<', "$R/notes.csv" or die $!; <$N>;
my (%byFile);   # file -> voice key -> [ [on, dur, pitch], ... ]
while (<$N>) { my @f = rd($_); push @{$byFile{$f[0]}{"$f[2]|$f[1]"}}, [$f[4], $f[5], $f[6]]; }
close $N;

# per window (grid 768, length W) and per voice: segments + flags
sub windows { my ($notes, $W) = @_;
  # returns hash: start -> { sig => string(all voices), attacks => count, crossIn => n notes held across the window start,
  #                          crossOut => n notes held across the window end, voicesSounding => n, voicesAttacking => n, allAttackAtStart => bool }
  my %w;
  for my $vk (sort keys %$notes) { my %vAtt; my %vSound; my %vStartAtt;
    for my $x (@{$notes->{$vk}}) { my ($on, $dur, $p) = @$x; my $end = $on + $dur;
      for (my $s = int(($on - $W + 768) / 768) * 768; $s < $end; $s += 768) { next if $s < 0 || $s + $W <= $on;
        my $a = $on > $s ? $on : $s; my $b = $end < $s + $W ? $end : $s + $W; next if $b <= $a;
        my $att = $on >= $s ? 1 : 0;
        $w{$s}{sig} .= sprintf("%s:%d:%d:%d:%d;", $vk, $a - $s, $b - $a, $p, $att);
        $w{$s}{sigNoAtt} .= sprintf("%s:%d:%d:%d;", $vk, $a - $s, $b - $a, $p);
        $w{$s}{attacks} += $att; $w{$s}{crossIn}++ if $on < $s; $w{$s}{crossOut}++ if $end > $s + $W;
        $vAtt{$s} = 1 if $att; $vSound{$s} = 1; $vStartAtt{$s} = 1 if $on == $s; } }
    $w{$_}{voicesAttacking}++ for keys %vAtt; $w{$_}{voicesSounding}++ for keys %vSound; $w{$_}{voicesStartAtt}++ for keys %vStartAtt; }
  return \%w; }

my %variants = (
  'A base: identical content incl. held notes'            => sub { my ($p, $c) = @_; return $p->{sig} eq $c->{sig}; },
  'B + at least one attack in each window'                => sub { my ($p, $c) = @_; return $p->{sig} eq $c->{sig} && $p->{attacks} && $c->{attacks}; },
  'C + every sounding voice attacks in the window'        => sub { my ($p, $c) = @_; return $p->{sig} eq $c->{sig} && $c->{voicesAttacking} == $c->{voicesSounding} && $p->{voicesAttacking} == $p->{voicesSounding}; },
  'D + no note held across either window start'           => sub { my ($p, $c) = @_; return $p->{sig} eq $c->{sig} && !$p->{crossIn} && !$c->{crossIn}; },
  'E + no note held across window start or end (closed)'  => sub { my ($p, $c) = @_; return $p->{sig} eq $c->{sig} && !$p->{crossIn} && !$c->{crossIn} && !$c->{crossOut}; },
  'F + every voice attacks at the window start'           => sub { my ($p, $c) = @_; return $p->{sig} eq $c->{sig} && $c->{voicesStartAtt} == $c->{voicesSounding} && $p->{voicesStartAtt} == $p->{voicesSounding}; },
  'G pitches+durations only, attacks ignored, >=1 attack' => sub { my ($p, $c) = @_; return $p->{sigNoAtt} eq $c->{sigNoAtt} && $c->{attacks}; },
  'H = D but second window may be held across its end'    => sub { my ($p, $c) = @_; return $p->{sig} eq $c->{sig} && !$p->{crossIn} && !$c->{crossIn} && $c->{attacks} >= 2; },
);
my %res; my %unmatchedBase;
for my $file (sort keys %byFile) { my $w = windows($byFile{$file}, 768);
  for my $s (sort { $a <=> $b } keys %$w) { my $prev = $s - 768; next unless exists $w->{$prev};
    for my $v (sort keys %variants) { if ($variants{$v}->($w->{$prev}, $w->{$s})) { $res{$v}{count}++; $res{$v}{matched}++ if $srKey{"$file|$s"}; $res{$v}{files}{$file} = 1; } } } }
for my $v (sort keys %res) { printf "%-56s repeats %5d in %4d files ; file rows reproduced %3d / 111\n", $v, $res{$v}{count}, scalar(keys %{$res{$v}{files}}), $res{$v}{matched}||0; }

# the file rows not reproduced by the base definition: show the texture
print "\nFile rows NOT reproduced by variant A, with the notes of each voice in [Tick-768, Tick+768):\n";
my $shown = 0;
for my $r (@srRows) { my ($file, $mode, $win, $t, $meas) = @$r; my $w = windows($byFile{$file}, 768);
  next if exists $w->{$t} && exists $w->{$t-768} && $w->{$t}{sig} eq $w->{$t-768}{sig};
  last if ++$shown > 8;
  print "  $file  Tick $t  Measure $meas\n";
  for my $vk (sort keys %{$byFile{$file}}) { my @seg = grep { $_->[0] + $_->[1] > $t - 768 && $_->[0] < $t + 768 } @{$byFile{$file}{$vk}};
    print "    $vk : ", join(' ', map { sprintf("%d+%d:%d", $_->[0] - ($t-768), $_->[1], $_->[2]) } @seg), "\n"; } }
