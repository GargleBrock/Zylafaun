#!/usr/bin/perl
# Round-2 verifier `sonority-vocabulary`: vocabularies and file layout checks.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';

sub hdr { my $l = shift; $l =~ s/^\x{EF}\x{BB}\x{BF}//; $l =~ s/^\xEF\xBB\xBF//; chomp $l; return split /,/, $l; }

# --- slices.csv: contiguity by File, pitch-name alphabet, Pcs format, Attacks/Voices values
{
    open my $fh, '<', "$R/slices.csv" or die;
    my @h = hdr(scalar <$fh>);
    my %ix; $ix{$h[$_]} = $_ for 0..$#h;
    my ($prev, $blocks, $rows, %files, %alpha, %pcsfmt, %att, %cls) = ('', 0, 0);
    my $sum = 0; my $gaps = 0; my $overlaps = 0; my $prevEnd = -1;
    while (my $l = <$fh>) {
        chomp $l; $rows++;
        my @f = split /,/, $l, -1;
        # Pitches/Pcs may be quoted if they contain commas; check
        my $file = $f[$ix{File}];
        if ($file ne $prev) { $blocks++; $files{$file}++; $prev = $file; $prevEnd = -1; }
        my $st = $f[$ix{StartTick}]; my $du = $f[$ix{DurTicks}];
        if ($prevEnd >= 0) { $gaps++ if $st > $prevEnd; $overlaps++ if $st < $prevEnd; }
        $prevEnd = $st + $du;
        $sum += $du;
        my $p = $f[$ix{Pitches}];
        for my $tok (split / /, $p) { my $n = $tok; $n =~ s/-?\d+$//; $alpha{$n}++; }
        my $pcs = $f[$ix{Pcs}]; $pcsfmt{ ($pcs =~ /^[0-9]+( [0-9]+)*$/) ? 'space-sep ints' : "other:$pcs" }++ if $rows < 200000;
        $att{$f[$ix{Attacks}]}++;
        $cls{$f[$ix{Class}]}++;
    }
    print "slices.csv rows=$rows blocks=$blocks distinct files=", scalar(keys %files), " sum DurTicks=$sum gaps(within file)=$gaps overlaps=$overlaps\n";
    print "  pitch-name alphabet: ", join(' ', map {"$_=$alpha{$_}"} sort keys %alpha), "\n";
    print "  Pcs formats: ", join('; ', map {"$_=$pcsfmt{$_}"} (sort keys %pcsfmt)[0..(keys %pcsfmt > 5 ? 5 : keys(%pcsfmt)-1)]), "\n";
    print "  Attacks values: ", join(' ', map {"$_=$att{$_}"} sort {$a<=>$b} keys %att), "\n";
    print "  Class values: ", join(' ', map {"$_=$cls{$_}"} sort keys %cls), "\n";
    my @nonkrn = grep { !/\.krn$/ } keys %files;
    print "  non-.krn files: @nonkrn\n";
    my %dirs; for (keys %files) { my $d = $_; $d =~ s/[^\\\/]*$//; $dirs{$d}++ }
    print "  directory patterns: ", scalar(keys %dirs), "\n";
    my @samp = (sort keys %files)[0..4, 600..604];
    print "  sample files: $_\n" for @samp;
}

# --- notes.csv contiguity
{
    open my $fh, '<', "$R/notes.csv" or die;
    my @h = hdr(scalar <$fh>);
    my ($prev, $blocks, $rows) = ('', 0, 0);
    while (my $l = <$fh>) { $rows++; my ($file) = split /,/, $l, 2; if ($file ne $prev) { $blocks++; $prev = $file; } }
    print "notes.csv rows=$rows blocks=$blocks\n";
}

# --- dissonance_events.csv: Kind values, contiguity
{
    open my $fh, '<', "$R/dissonance_events.csv" or die;
    my @h = hdr(scalar <$fh>);
    my %ix; $ix{$h[$_]} = $_ for 0..$#h;
    my (%kind, $rows); my ($prev, $blocks) = ('', 0);
    while (my $l = <$fh>) { chomp $l; $rows++; my @f = split /,/, $l, -1; $kind{$f[$ix{Kind}]}++; if ($f[0] ne $prev) { $blocks++; $prev = $f[0]; } }
    print "dissonance_events.csv rows=$rows blocks=$blocks\n  Kind: ", join(' ', map {"$_=$kind{$_}"} sort keys %kind), "\n";
}

# --- cadences.csv: Susp, Evaded, MovementFinal values; files with/without rows
{
    open my $fh, '<', "$R/cadences.csv" or die;
    my @h = hdr(scalar <$fh>);
    my %ix; $ix{$h[$_]} = $_ for 0..$#h;
    my (%susp, %ev, %mf, %files, $rows, %finalsPerFile);
    while (my $l = <$fh>) { chomp $l; $rows++; my @f = split /,/, $l, -1;
        $susp{$f[$ix{Susp}]}++; $ev{$f[$ix{Evaded}]}++; $mf{$f[$ix{MovementFinal}]}++; $files{$f[0]}++;
        my $fin = ($f[$ix{Pc}] - $f[$ix{DegreeRelFinal}]) % 12;
        $finalsPerFile{$f[0]}{$fin}++; }
    print "cadences.csv rows=$rows files=", scalar(keys %files), "\n";
    print "  Susp: ", join(' ', map {"$_=$susp{$_}"} sort keys %susp), "\n";
    print "  Evaded: ", join(' ', map {"$_=$ev{$_}"} sort keys %ev), "\n";
    print "  MovementFinal: ", join(' ', map {"$_=$mf{$_}"} sort keys %mf), "\n";
    my $incons = grep { keys %{$finalsPerFile{$_}} > 1 } keys %finalsPerFile;
    print "  files whose (Pc-DegreeRelFinal) mod 12 is not constant: $incons\n";
}

# --- sonority_transitions.csv: readings and totals
{
    open my $fh, '<', "$R/sonority_transitions.csv" or die;
    my @h = hdr(scalar <$fh>);
    my (%tot, %rows, %gp);
    while (my $l = <$fh>) { chomp $l;
        my @f; # handle quoted fields
        push @f, defined $1 ? $1 : $2 while $l =~ /\G(?:"([^"]*)"|([^,]*))(?:,|$)/g;
        pop @f if @f > 6;
        my ($rd, $fs, $fn, $ts, $tn, $c) = @f;
        $tot{$rd} += $c; $rows{$rd}++;
        $gp{$rd}{from} += $c if $fn =~ /pause/i; $gp{$rd}{to} += $c if $tn =~ /pause/i; }
    for my $rd (sort keys %tot) { print "transitions.csv reading=$rd rows=$rows{$rd} total=$tot{$rd} fromGP=", $gp{$rd}{from}//0, " toGP=", $gp{$rd}{to}//0, "\n"; }
}

# --- skeleton_entries.csv: mode per file
{
    open my $fh, '<', "$R/skeleton_entries.csv" or die;
    my @h = hdr(scalar <$fh>);
    my %mode;
    while (my $l = <$fh>) { chomp $l; my @f = split /,/, $l, -1; $mode{$f[0]}{$f[1]}++; }
    my %cnt; my $multi = 0;
    for my $f (keys %mode) { my @m = keys %{$mode{$f}}; $multi++ if @m > 1; $cnt{$m[0]}++; }
    print "skeleton_entries.csv files=", scalar(keys %mode), " multi-mode files=$multi\n  modes: ", join(' ', map {"$_=$cnt{$_}"} sort keys %cnt), "\n";
}
