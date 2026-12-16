#!/usr/bin/perl
# phrases.pl -- Finding 7: phrase counts at fusa / semiminim / minim gap thresholds.
# A phrase = a run of one part's notes with no internal rest of (threshold) or longer.
# Parts are keyed by File + Rank (voice NAMES repeat inside a movement; Rank is the part's index).
# Gap = next OnTick - (OnTick + DurTicks) within the part, notes sorted by OnTick.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $MOTET = qr/\.mid$/;

open my $fh, '<', "$R/notes.csv" or die $!;
my $hdr = <$fh>; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr; $hdr =~ s/\r$//;
my @h = split /,/, $hdr; my %ix; $ix{$h[$_]} = $_ for 0..$#h;

my %bypart;    # "File\tRank" -> [[on, dur], ...]
my %pidx;      # "File\tRank" -> set of PhraseIndex
my %byname;    # "File\tVoice" count (to show why names are not a key)
my $n = 0;
while (my $l = <$fh>) {
    chomp $l; $l =~ s/\r$//; next if $l eq '';
    my @f = split /,/, $l;
    my $k = "$f[$ix{File}]\t$f[$ix{Rank}]";
    push @{$bypart{$k}}, [ $f[$ix{OnTick}], $f[$ix{DurTicks}] ];
    $pidx{$k}{ $f[$ix{PhraseIndex}] } = 1;
    $byname{"$f[$ix{File}]\t$f[$ix{Voice}]"} = 1;
    $n++;
}
close $fh;
print "notes: $n ; parts (File,Rank): ", scalar(keys %bypart), " ; (File,Voice) keys: ", scalar(keys %byname), "\n";

my @thr = (96, 192, 384);
my (%ge, %gt, %ge_x, %gt_x, %old); $ge{$_} = $gt{$_} = $ge_x{$_} = $gt_x{$_} = $old{$_} = 0 for @thr;
my ($pi_total, $pi_x, $unsorted) = (0, 0, 0);
for my $k (keys %bypart) {
    my @a = sort { $a->[0] <=> $b->[0] } @{$bypart{$k}};
    $unsorted++ if join(',', map { $_->[0] } @{$bypart{$k}}) ne join(',', map { $_->[0] } @a);
    my $ismot = ($k =~ $MOTET) ? 1 : 0;
    my $npi = scalar keys %{$pidx{$k}};
    $pi_total += $npi; $pi_x += $npi unless $ismot;
    for my $t (@thr) {
        my ($cge, $cgt, $cold) = (1, 1, 1);
        for my $i (1..$#a) {
            my $gap = $a[$i][0] - ($a[$i-1][0] + $a[$i-1][1]);
            $cge++ if $gap >= $t;
            $cgt++ if $gap >  $t;
            $cold++ if $gap / 2 >= $t;     # the motet in its old, halved frame
        }
        $ge{$t} += $cge; $gt{$t} += $cgt;
        unless ($ismot) { $ge_x{$t} += $cge; $gt_x{$t} += $cgt }
        else { $old{$t} += $cold }
    }
}
print "parts whose rows were not in OnTick order: $unsorted\n";
print "PhraseIndex column: distinct (File,Rank,PhraseIndex) = $pi_total ; motet excluded $pi_x\n";
for my $t (@thr) {
    printf "threshold %3d ticks: gap>=t %d (motet excl %d; motet in old frame %d) ; gap>t %d (motet excl %d)\n",
        $t, $ge{$t}, $ge_x{$t}, $ge_x{$t} + $old{$t}, $gt{$t}, $gt_x{$t};
}
