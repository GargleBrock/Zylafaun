#!/usr/bin/perl
# Exploration: vocabularies and oddities in the raw CSVs needed for the §15 audit.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';

# --- slices.csv ---
open(my $fh, '<', "$R/slices.csv") or die $!;
my $hdr = <$fh>; $hdr =~ s/^\xEF\xBB\xBF//;
my (%pname, %voices, %class, $rows, $zero, %files, $gaps, $overlaps, $totdur, $totdur_sounding);
my ($prevfile, $prevend) = ('', 0);
my %card_vs_voices;
while (my $l = <$fh>) {
    chomp $l;
    my @f = split /,/, $l, -1;
    my ($file,$st,$dur,$meas,$beat,$v,$att,$pitches,$pcs,$cls,$qual,$root,$inv) = @f;
    $rows++;
    $files{$file}++;
    $voices{$v}++;
    $class{$cls}++;
    $totdur += $dur;
    $totdur_sounding += $dur if $v > 0;
    $zero++ if $dur == 0;
    for my $p (split / /, $pitches) { $p =~ s/-?\d+$//; $pname{$p}++; }
    if ($file eq $prevfile) {
        $gaps++ if $st > $prevend;
        $overlaps++ if $st < $prevend;
    }
    $prevfile = $file; $prevend = $st + $dur;
}
close $fh;
print "slices rows=$rows files=".scalar(keys %files)." zero-dur=$zero gaps=$gaps overlaps=$overlaps totdur=$totdur sounding=$totdur_sounding\n";
print "Voices: ", join(' ', map {"$_=$voices{$_}"} sort {$a<=>$b} keys %voices), "\n";
print "Class: ", join(' ', map {"$_=$class{$_}"} sort keys %class), "\n";
print "Pitch letters: ", join(' ', map {"$_=$pname{$_}"} sort keys %pname), "\n";

# --- cadences.csv ---
open($fh, '<', "$R/cadences.csv") or die $!;
$hdr = <$fh>; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr;
my @h = split /,/, $hdr; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
my (%susp, %evaded, %se, %mf, %fs, %pf, $crow, %cfiles);
while (my $l = <$fh>) {
    chomp $l; my @f = split /,/, $l, -1;
    $crow++; $cfiles{$f[0]}++;
    $susp{$f[$ix{Susp}]}++; $evaded{$f[$ix{Evaded}]}++;
    $se{"$f[$ix{Susp}]/$f[$ix{Evaded}]"}++;
    $mf{$f[$ix{MovementFinal}]}++; $fs{$f[$ix{FullStop}]}++; $pf{$f[$ix{PhraseFinal}]}++;
}
close $fh;
print "cadences rows=$crow files=".scalar(keys %cfiles)."\n";
print "Susp: ", join(' ', map {"$_=$susp{$_}"} sort keys %susp), "\n";
print "Evaded: ", join(' ', map {"$_=$evaded{$_}"} sort keys %evaded), "\n";
print "Susp/Evaded: ", join(' ', map {"$_=$se{$_}"} sort keys %se), "\n";
print "MovementFinal: ", join(' ', map {"$_=$mf{$_}"} sort keys %mf), "\n";
print "FullStop: ", join(' ', map {"$_=$fs{$_}"} sort keys %fs), "\n";
print "PhraseFinal: ", join(' ', map {"$_=$pf{$_}"} sort keys %pf), "\n";

# --- seventh_onsets.csv ---
open($fh, '<', "$R/seventh_onsets.csv") or die $!;
$hdr = <$fh>; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr;
my (%bc, %unp, %po, %mo, %stn, $srow);
while (my $l = <$fh>) {
    chomp $l;
    # Figure is quoted when it has commas; parse with a simple CSV splitter
    my @f; while ($l =~ /\G(?:"([^"]*)"|([^,]*))(?:,|$)/g) { push @f, defined $1 ? $1 : $2; last if pos($l) >= length $l; }
    $srow++;
    $bc{$f[4]}++; $unp{$f[8]}++; $po{$f[9]}++; $mo{$f[10]}++; $stn{$f[7]}++;
}
close $fh;
print "seventh rows=$srow\n";
print "BeatClass: ", join(' ', map {"$_=$bc{$_}"} sort keys %bc), "\n";
print "Unprepared: ", join(' ', map {"$_=$unp{$_}"} sort keys %unp), "\n";
print "PhraseOpening: ", join(' ', map {"$_=$po{$_}"} sort keys %po), "\n";
print "MovementOpening: ", join(' ', map {"$_=$mo{$_}"} sort keys %mo), "\n";
print "Station: ", join(' ', map {"$_=$stn{$_}"} sort keys %stn), "\n";

# --- mode per file from skeleton_entries.csv ---
open($fh, '<', "$R/skeleton_entries.csv") or die $!;
$hdr = <$fh>;
my %mode; my %conflict;
while (my $l = <$fh>) {
    chomp $l; my ($file,$mode) = split /,/, $l;
    if (exists $mode{$file} && $mode{$file} ne $mode) { $conflict{$file}++; }
    $mode{$file} = $mode;
}
close $fh;
my %mcount; $mcount{$_}++ for values %mode;
print "mode files=".scalar(keys %mode)." conflicts=".scalar(keys %conflict)."\n";
print "Modes: ", join(' ', map {"$_=$mcount{$_}"} sort keys %mcount), "\n";

# --- notes.csv names ---
open($fh, '<', "$R/notes.csv") or die $!;
$hdr = <$fh>;
my (%nname, $nrow, %nfiles, %phr);
while (my $l = <$fh>) {
    chomp $l; my @f = split /,/, $l, -1;
    $nrow++; $nfiles{$f[0]}++;
    my $n = $f[7]; $n =~ s/-?\d+$//; $nname{$n}++;
}
close $fh;
print "notes rows=$nrow files=".scalar(keys %nfiles)."\n";
print "Note letters: ", join(' ', map {"$_=$nname{$_}"} sort keys %nname), "\n";
