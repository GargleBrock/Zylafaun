#!/usr/bin/perl
# rhythm.pl -- Findings 14, 15, 22, 25(b) from notes.csv.
# Bar grid: a note's bar starts at OnTick - (Beat-1)*192; the bar length of a movement is the commonest
# difference between consecutive distinct bar starts. Strong = quarter 0 (and 4 in an 8-quarter bar);
# weak = the other notated minims (2 and 6 in 8 quarters; 2 and 4 in 6; 2 in 4); off = everything else.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $MOTET = qr/\.mid$/;
open my $fh, '<', "$R/notes.csv" or die $!;
my $hdr = <$fh>; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr; $hdr =~ s/\r$//;
my @h = split /,/, $hdr; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
my %barstarts; my @rows;   # keep rows compactly: [file, pos, rank, on, dur, beat]
while (my $l = <$fh>) {
    chomp $l; $l =~ s/\r$//; next if $l eq '';
    my @f = split /,/, $l;
    my ($file, $pos, $rank, $on, $dur, $beat) = @f[ map { $ix{$_} } qw(File Position Rank OnTick DurTicks Beat) ];
    my $bs = $on - sprintf('%.0f', ($beat - 1) * 192);
    $barstarts{$file}{$bs} = 1 if $beat =~ /^\d+$/;
    push @rows, [$file, $pos, $rank, $on, $dur, $beat];
}
close $fh;
my %barlen; my %lencensus;
for my $file (keys %barstarts) {
    my @bs = sort { $a <=> $b } keys %{$barstarts{$file}}; my %diff;
    for my $i (1..$#bs) { $diff{$bs[$i] - $bs[$i-1]}++ }
    my ($best) = sort { $diff{$b} <=> $diff{$a} || $a <=> $b } keys %diff;
    $barlen{$file} = $best; $lencensus{$best}++;
}
print "bar-length census (ticks => movements): ", join(' ', map {"$_=>$lencensus{$_}"} sort { $a <=> $b } keys %lencensus), "\n";

my %dur; my %durT; my $N = 0; my $T = 0; my ($n24) = 0;
my (%npos, %nrank, %sa, %sb, %sc, %sd, %sub, %sa_r, %sa_x, %npos_x);
my ($min_n, $min_off, $min_strong, $min_weak, %min_off_files) = (0,0,0,0);
my ($long_n, $long_off, $long_strong, %long_off_files) = (0,0,0);
my ($fusa_n, $fusa_off, $semi_n, $semi_off) = (0,0,0,0);
for my $r (@rows) {
    my ($file, $pos, $rank, $on, $dur, $beat) = @$r; $N++; $T += $dur;
    my $L = $barlen{$file}; my $Lq = $L / 192;
    my $off = sprintf('%.0f', ($beat - 1) * 192);          # offset within the bar in ticks
    my $cls; my $qpos = $off / 192;
    if ($off % 192 != 0) { $cls = 'off' }
    elsif ($Lq == 8) { $cls = ($qpos == 0 || $qpos == 4) ? 'strong' : ($qpos == 2 || $qpos == 6) ? 'weak' : 'off' }
    elsif ($Lq == 6) { $cls = $qpos == 0 ? 'strong' : ($qpos == 2 || $qpos == 4) ? 'weak' : 'off' }
    elsif ($Lq == 4) { $cls = $qpos == 0 ? 'strong' : $qpos == 2 ? 'weak' : 'off' }
    else { $cls = '?' }
    my $dq = $dur / 192; my $key = ($dq == 16 || $dq == 12) ? '16/12' : $dq; $dur{$key}++; $durT{$key} += $dur; $n24++ if $dq == 24;
    $npos{$pos}++; $nrank{$rank}++; $npos_x{$pos}++ unless $file =~ $MOTET;
    if ($dur == 384) { $min_n++; if ($cls eq 'off') { $min_off++; $min_off_files{$file}++ } elsif ($cls eq 'strong') { $min_strong++ } else { $min_weak++ } }
    if ($dur >= 576) { $long_n++; if ($cls eq 'off') { $long_off++; $long_off_files{$file}++ } elsif ($cls eq 'strong') { $long_strong++ } }
    if ($dur == 96) { $fusa_n++; $fusa_off++ if $cls eq 'off' } if ($dur == 192) { $semi_n++; $semi_off++ if $cls eq 'off' }
    if ($cls eq 'weak') {
        my $next_strong = ($Lq == 8) ? ($qpos < 4 ? 768 : 1536) : $L;    # tick offset of the strong minim that follows
        my $end = $off + $dur;
        if ($dur >= 768) { $sa{$pos}++; $sa_r{$rank}++; $sa_x{$pos}++ unless $file =~ $MOTET }   # (a) a semibreve or longer
        $sb{$pos}++ if $end > $next_strong;                                 # (b) still sounding at the next strong minim
        $sc{$pos}++ if $end >= $next_strong + 384;                          # (c) covers the whole next strong minim
        $sd{$pos}++ if $dur > 384;                                          # (d) longer than a minim
    }
    $sub{$pos}++ if $cls eq 'off' && $dur >= 192;
}
print "notes $N ; sounding time $T ticks\n";
print "duration table: value  % of notes  % of time\n"; my ($sn, $st) = (0,0);
my %printed = map { $_ => 1 } ('2','4','1','3','8','6','0.5','16/12');
for my $k (sort { $dur{$b} <=> $dur{$a} } keys %dur) { my $pn = 100*$dur{$k}/$N; my $pt = 100*$durT{$k}/$T;
    if ($printed{$k}) { $sn += $pn; $st += $pt; printf "  %-6s %6.2f%%  %6.2f%%  (n=%d)\n", $k, $pn, $pt, $dur{$k} } }
printf "  the eight printed rows sum to %.2f%% of notes and %.2f%% of time ; 24-quarter notes %d (%.3f%%)\n", $sn, $st, $n24, 100*$n24/$N;
my @others = grep { !$printed{$_} } keys %dur; my $no = 0; $no += $dur{$_} for @others;
print "  other values: $no notes: ", join(' ', map {"$_=$dur{$_}"} sort { $dur{$b} <=> $dur{$a} } @others), "\n";
printf "fusae %d off %.2f%% ; semiminims %d off %.2f%%\n", $fusa_n, 100*$fusa_off/$fusa_n, $semi_n, 100*$semi_off/$semi_n;
printf "minims %d : off the tactus %d (%.3f%%) in %d movements ; strong %.2f%% / weak %.2f%% of all minims (of on-tactus minims %.2f / %.2f)\n", $min_n, $min_off, 100*$min_off/$min_n, scalar(keys %min_off_files), 100*$min_strong/$min_n, 100*$min_weak/$min_n, 100*$min_strong/($min_n-$min_off), 100*$min_weak/($min_n-$min_off);
printf "notes of 3 quarters or more %d : off the tactus %d (%.3f%%) in %d movements (%s) ; strong %.2f%%\n", $long_n, $long_off, 100*$long_off/$long_n, scalar(keys %long_off_files), join(',', keys %long_off_files), 100*$long_strong/$long_n;
print "tactus syncope per 100 notes of the position:\n";
printf "  %-34s %s\n", 'reading', join('  ', map { sprintf('%-12s', $_) } qw(outer-top internal outer-bottom));
for my $rd (['(a) weak onset, dur >= semibreve', \%sa], ['(b) weak onset, sounds at next strong', \%sb], ['(c) weak onset, covers next strong minim', \%sc], ['(d) weak onset, dur > minim', \%sd], ['sub-tactus: off onset, dur >= semiminim', \%sub]) {
    my ($nm, $t) = @$rd; printf "  %-34s %s\n", $nm, join('  ', map { sprintf('%-12.2f', 100*($t->{$_} // 0)/$npos{$_}) } qw(outer-top internal outer-bottom)) }
printf "  %-34s %s\n", '(a) motet excluded', join('  ', map { sprintf('%-12.2f', 100*($sa_x{$_} // 0)/$npos_x{$_}) } qw(outer-top internal outer-bottom));
print "  (a) by Rank: ", join('  ', map { sprintf('r%d=%.2f', $_, 100*($sa_r{$_} // 0)/$nrank{$_}) } sort { $a <=> $b } keys %nrank), "\n";
