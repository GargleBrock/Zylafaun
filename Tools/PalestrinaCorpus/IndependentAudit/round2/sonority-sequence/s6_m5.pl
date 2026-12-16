#!/usr/bin/perl
# Round 2 verifier `sonority-sequence` -- finding 11 (M5, whole-texture literal repeat).
# My own scanner over notes.csv. A window of W ticks starting at T repeats the preceding
# window if every voice's content (pitch, onset relative to the window, duration clipped
# to the window, attacked-or-held) is identical in [T-W,T) and [T,T+W). Window starts are
# tried on several grids; the attack requirement is tried on and off. Hits are compared
# with slice_repeats.csv by (file, tick).
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';

# the file's rows
my %fileset; my $nfile = 0;
open my $fh, '<', "$R/slice_repeats.csv" or die $!; <$fh>;
while (my $line = <$fh>) { $line =~ s/\r?\n$//; my ($f,$m,$w,$t,$meas) = split /,/, $line; $fileset{"$f|$t"} = 1; $nfile++; }
close $fh;

# notes grouped by file (stream; files are contiguous in notes.csv -- verified by the fallback below)
my %byfile; my @files;
open $fh, '<', "$R/notes.csv" or die $!; <$fh>;
while (my $line = <$fh>) {
    $line =~ s/\r?\n$//;
    my ($file,$voice,$rank,$pos,$on,$dur,$pitch) = split /,/, $line;
    push @files, $file unless exists $byfile{$file};
    push @{$byfile{$file}{"$rank|$voice"}}, [$on+0, $dur+0, $pitch+0];
}
close $fh;
print "files: ", scalar(@files), "\n";

my @variants = (
  ['grid768',   768,  1], ['grid768-noattack', 768, 0],
  ['grid384',   768,  1], ['grid192', 768, 1],
  ['bounds',    768,  1], ['bounds-noattack', 768, 0],
  ['bounds384', 768,  1],
  ['breve-grid1536', 1536, 1], ['breve-bounds', 1536, 1], ['breve-bounds-noattack', 1536, 0],
);
my %hits; my %hitset;

sub content {   # per voice content of [start,end)
    my ($arr, $start, $end) = @_;
    my ($lo,$hi) = (0, $#$arr);
    while ($lo < $hi) { my $mid = int(($lo+$hi+1)/2); if ($arr->[$mid][0] < $end) { $lo = $mid } else { $hi = $mid-1 } }
    return ('',0) if $arr->[$lo][0] >= $end;
    my @seg; my $att = 0; my $miss = 0;
    for (my $i = $lo; $i >= 0; $i--) {
        my ($on,$dur,$p) = @{$arr->[$i]};
        if ($on + $dur <= $start) { last if ++$miss > 6; next; }
        my $a = $on >= $start ? 1 : 0; $att += $a;
        my $s = ($on > $start ? $on : $start) - $start; my $e = ($on+$dur < $end ? $on+$dur : $end) - $start;
        unshift @seg, "$s:$e:$p:$a";
    }
    return (join(';', @seg), $att);
}

for my $file (@files) {
    my $voices = $byfile{$file};
    my %bound; my $max = 0;
    for my $v (keys %$voices) { @{$voices->{$v}} = sort { $a->[0] <=> $b->[0] } @{$voices->{$v}};
        for (@{$voices->{$v}}) { $bound{$_->[0]} = 1; $bound{$_->[0]+$_->[1]} = 1; $max = $_->[0]+$_->[1] if $_->[0]+$_->[1] > $max; } }
    my @B = sort { $a <=> $b } keys %bound;
    my @vk = sort keys %$voices;
    for my $var (@variants) {
        my ($name, $W, $need_attack) = @$var;
        my @T;
        if    ($name =~ /^grid(\d+)/ || $name =~ /^breve-grid(\d+)/) { my $g = $1; for (my $t = $g; $t <= $max; $t += $g) { push @T, $t if $t >= $W } }
        elsif ($name =~ /^bounds384/) { @T = grep { $_ >= $W && $_ % 384 == 0 } @B }
        else { @T = grep { $_ >= $W } @B }
        for my $t (@T) {
            my ($ok, $att1, $att2) = (1,0,0);
            for my $v (@vk) {
                my ($c1,$a1) = content($voices->{$v}, $t-$W, $t);
                my ($c2,$a2) = content($voices->{$v}, $t, $t+$W);
                if ($c1 ne $c2) { $ok = 0; last; }
                $att1 += $a1; $att2 += $a2;
            }
            next unless $ok;
            next if $need_attack && !($att1 && $att2);
            $hits{$name}++; $hitset{$name}{"$file|$t"} = 1;
        }
    }
}
print "\nslice_repeats.csv rows: $nfile\n";
printf "%-24s %6s %8s %8s %8s %8s\n", 'variant','hits','=file T','=file T-W','extra(T)','missing(T)';
for my $var (@variants) {
    my ($name,$W) = @$var; my $h = $hitset{$name} || {};
    my ($m1,$m2) = (0,0);
    for my $k (keys %$h) { $m1++ if $fileset{$k}; my ($f,$t) = split /\|/, $k; $m2++ if $fileset{"$f|".($t-$W)}; }
    my $missing = 0; for my $k (keys %fileset) { $missing++ unless $h->{$k}; }
    printf "%-24s %6d %8d %8d %8d %8d\n", $name, $hits{$name}||0, $m1, $m2, ($hits{$name}||0)-$m1, $missing;
}
# where do the bounds hits that are not in the file sit (first few)?
my @extra = grep { !$fileset{$_} } keys %{$hitset{bounds}||{}};
print "\nbounds hits not in the file (up to 10): ", join(' ; ', (sort @extra)[0..($#extra<9?$#extra:9)]), "\n";
my @miss = grep { !$hitset{grid768}{$_} } keys %fileset;
print "file rows missed by grid768 (tick mod 768): ", join(' ', map { my ($f,$t)=split /\|/; $t % 768 } sort @miss), "\n";
