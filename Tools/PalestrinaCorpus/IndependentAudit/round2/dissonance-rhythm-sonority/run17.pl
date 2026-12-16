#!/usr/bin/perl
# run17.pl -- Finding 9: the slices of Credo_77_c.krn in bars 16-18, and that movement's diminished runs
# in those bars, to see whether the 8-quarter run is one sonority or two adjacent runs.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $want = qr/Credo_77_c\.krn$/;
for my $spec (['slices.csv', 'Measure', 16, 18], ['diminished_triads.csv', 'Measure', 15, 19]) {
    my ($file, $mcol, $lo, $hi) = @$spec;
    open my $fh, '<', "$R/$file" or die $!;
    my $hdr = <$fh>; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr; $hdr =~ s/\r$//;
    my @h = split /,/, $hdr; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
    print "== $file\n";
    while (my $l = <$fh>) { chomp $l; $l =~ s/\r$//; my @f = split /,/, $l, -1;
        next unless $f[$ix{File}] =~ $want; my $m = $f[$ix{$mcol}]; next unless $m >= $lo && $m <= $hi;
        if ($file eq 'slices.csv') { printf "  bar %s beat %-4s start %6d dur %4d (%.2f q) voices %s attacks %s class %-12s %-4s root %-3s %-7s [%s]\n",
            @f[ map { $ix{$_} } qw(Measure Beat StartTick DurTicks) ], $f[$ix{DurTicks}]/192, @f[ map { $ix{$_} } qw(Voices Attacks Class Quality Root Inversion Pitches) ] }
        else { print "  ", join(' ', map { "$_=$f[$ix{$_}]" } qw(Measure Beat BeatClass StartTick EndTick DurQuarters Slices RootPc Inversion BassName VoicesSounding Onset AttacksAtStart PrecedeClass FollowClass LowerVoice LowerPitch UpperVoice UpperPitch LowerApproach UpperApproach LowerDeparture UpperDeparture)), "\n" }
    }
    close $fh;
}
