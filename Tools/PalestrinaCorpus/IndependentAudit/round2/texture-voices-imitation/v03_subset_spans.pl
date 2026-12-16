#!/usr/bin/perl
# v03_subset_spans.pl - Findings 12, 13 and the reduced-section part of Finding 1
#   (a) subset_spans.csv: median DurQuarters of reduced sections, unit check, boundary grid, 3-of-4 count, motet rows
#   (b) the activity grid re-derived from notes.csv at 192- and 384-tick grids, compared row by row with the file
#   (c) bar lengths per movement from notes.csv (Measure/Beat) so the median can be stated in each movement's own bars
use strict; use warnings;
my $dir = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $MOTET = 'Palestrina_Curated_MIDI\Motets\Sicut_cervus_and_Sitivit_anima_mea.mid';
sub med { my @s = sort { $a <=> $b } @_; my $n = @s; return 'n/a' unless $n; return $n % 2 ? $s[($n-1)/2] : ($s[$n/2-1]+$s[$n/2])/2; }
sub pct { my ($p, @v) = @_; my @s = sort { $a <=> $b } @v; return $s[int($p*(@s-1)+0.5)]; }

# ---------- (a) the file
my (@rows, %byfile); my ($bad_unit, $nred, %mod192, %mod384, %kind, $nmotet) = (0,0);
open my $F, '<', "$dir/subset_spans.csv" or die;
my $h = <$F>;
while (my $l = <$F>) {
    $l =~ s/\r?\n$//;
    my @c; # RestingVoices may be quoted with commas
    if ($l =~ /^(.*?),(\d+),(\d+),([\d.]+),(\d+),(\d+),([^,]*),(.*)$/) { @c = ($1,$2,$3,$4,$5,$6,$7,$8); } else { die "parse: $l"; }
    my ($f, $s, $e, $dq, $ac, $tv, $ar, $rv) = @c;
    $bad_unit++ if abs(($e-$s)/192 - $dq) > 0.006;
    push @rows, [$f, $s, $e, ($e-$s)/192, $ac, $tv, $ar];
    push @{$byfile{$f}}, [$s, $e, $ar];
    $nred++ if $ac < $tv;
    $mod192{ ($s % 192 == 0 && $e % 192 == 0) ? 'both' : 'no' }++;
    $mod384{ ($s % 384 == 0 && $e % 384 == 0) ? 'both' : 'no' }++;
    $kind{"$ac-of-$tv"}++;
    $nmotet++ if $f eq $MOTET;
}
close $F;
my @dq = map { $_->[3] } grep { $_->[4] < $_->[5] } @rows;
printf "rows %d; reduced (ActiveCount < TotalVoices) %d (doc 1,803); DurQuarters != (End-Start)/192 on %d rows\n", scalar(@rows), $nred, $bad_unit;
printf "median %s quarters (doc 20), p90 %s (doc 33), max %s (doc 224); in 4/2 bars of 8 quarters the median is %.2f bars; in 3/2 bars %.2f; in old 4/4 transcription bars of 4 quarters %.1f\n", med(@dq), pct(0.9, @dq), (sort { $b <=> $a } @dq)[0], med(@dq)/8, med(@dq)/6, med(@dq)/4;
printf "boundaries multiples of 192: %s; multiples of 384: %s\n", join('/', map {"$_=$mod192{$_}"} sort keys %mod192), join('/', map {"$_=$mod384{$_}"} sort keys %mod384);
printf "kinds: %s\n", join(', ', map {"$_=$kind{$_}"} sort { $kind{$b} <=> $kind{$a} } keys %kind);
printf "motet rows %d: %s\n", $nmotet, join('; ', map { "$_->[1]-$_->[2] = ".(($_->[2]-$_->[1])/192)."q, $_->[4]-of-$_->[5]" } grep { $_->[0] eq $MOTET } @rows);
my @dq_nomotet = map { $_->[3] } grep { $_->[0] ne $MOTET && $_->[4] < $_->[5] } @rows;
printf "without the motet: %d sections, median %s\n", scalar(@dq_nomotet), med(@dq_nomotet);

# ---------- (b)+(c) from notes.csv
my (%notes, %barstart_by_meas); my $cur = ''; my %barlen; my %res; my %fullshare;
my %sections; # grid -> list of [file, s, e, ranks]
my %sample_counts; # grid -> [all, full, one resting, two+ resting]
sub flush {
    my $f = $cur; return unless %notes;
    my @ranks = sort { $a <=> $b } keys %notes; my $tv = @ranks;
    my $end = 0; for my $r (@ranks) { for my $nt (@{$notes{$r}}) { $end = $nt->[1] if $nt->[1] > $end; } }
    # bar length: mode of differences of consecutive measure starts
    my %ms = %{ $barstart_by_meas{$f} || {} }; my @m = sort { $a <=> $b } keys %ms; my %mode;
    for my $k (0..$#m-1) { $mode{ $ms{$m[$k+1]} - $ms{$m[$k]} }++ if $m[$k+1] == $m[$k]+1; }
    my ($bl) = sort { $mode{$b} <=> $mode{$a} || $a <=> $b } keys %mode; $barlen{$f} = $bl // 1536;
    # expanded active intervals per rank: (on-1536, off+1536) open; merge
    my %act;
    for my $r (@ranks) {
        my @iv = sort { $a->[0] <=> $b->[0] } map { [$_->[0]-1536, $_->[1]+1536] } @{$notes{$r}};
        my @mg; for my $iv (@iv) { if (@mg && $iv->[0] < $mg[-1][1]) { $mg[-1][1] = $iv->[1] if $iv->[1] > $mg[-1][1]; } else { push @mg, [@$iv]; } }
        $act{$r} = \@mg;
    }
    for my $g (192, 384) {
        my %ptr = map { $_ => 0 } @ranks;
        my ($prev_key, $run_start, $run_n) = ('', 0, 0);
        my @out;
        my $close = sub { my ($t_end) = @_; if ($prev_key ne '' && $prev_key ne 'FULL') { my $len = $t_end - $run_start; push @out, [$run_start, $t_end, $prev_key] if $len >= 3072; } };
        for (my $t = 0; $t < $end; $t += $g) {
            my @on;
            for my $r (@ranks) { my $mg = $act{$r}; my $p = $ptr{$r}; while ($p < @$mg && $mg->[$p][1] <= $t) { $p++; } $ptr{$r} = $p; push @on, $r if $p < @$mg && $mg->[$p][0] < $t; }
            my $key = (@on == $tv) ? 'FULL' : join('+', @on);
            $sample_counts{$g}[0]++; if (@on == $tv) { $sample_counts{$g}[1]++ } elsif (@on == $tv-1) { $sample_counts{$g}[2]++ } else { $sample_counts{$g}[3]++ }
            if ($key ne $prev_key) { $close->($t); $prev_key = $key; $run_start = $t; }
        }
        $close->($end - (($end - 0) % $g == 0 ? 0 : 0)); # last run closes at the end of the last cell
        push @{$sections{$g}}, map { [$f, @$_] } @out;
    }
    %notes = ();
}
open my $N, '<', "$dir/notes.csv" or die;
$h = <$N>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @H = split /,/, $h; my %ix; $ix{$H[$_]} = $_ for 0..$#H;
my %seen;
while (my $l = <$N>) {
    $l =~ s/\r?\n$//; my @c = split /,/, $l, -1;
    if ($c[0] ne $cur) { flush(); die "notes.csv: $c[0] not contiguous" if $seen{$c[0]}++; $cur = $c[0]; }
    my ($r, $on, $du, $ms, $bt) = ($c[$ix{Rank}], $c[$ix{OnTick}], $c[$ix{DurTicks}], $c[$ix{Measure}], $c[$ix{Beat}]);
    push @{$notes{$r}}, [$on, $on+$du];
    my $bs = $on - ($bt-1)*192; $barstart_by_meas{$cur}{$ms} = $bs unless defined $barstart_by_meas{$cur}{$ms};
}
flush(); close $N;

print "\n== activity grid re-derived from notes.csv ==\n";
for my $g (192, 384) {
    my $sc = $sample_counts{$g};
    my %mine = map { join('|', @$_) => 1 } @{$sections{$g}};
    my %file = map { join('|', $_->[0], $_->[1], $_->[2], $_->[6]) => 1 } @rows;
    my $match = grep { $mine{$_} } keys %file;
    my $match_bounds = do { my %mb = map { join('|', @$_[0..2]) => 1 } @{$sections{$g}}; scalar grep { $mb{$_} } map { join('|', @$_[0..2]) } @rows };
    printf "grid %d ticks: %d samples; full ensemble %.2f%%, one resting %.2f%%, two+ resting %.2f%% (doc 80.8 / 11.7 / 7.6); sections %d; file rows reproduced exactly %d of %d (bounds only %d)\n",
        $g, $sc->[0], 100*$sc->[1]/$sc->[0], 100*$sc->[2]/$sc->[0], 100*$sc->[3]/$sc->[0], scalar(@{$sections{$g}}), $match, scalar(@rows), $match_bounds;
}
# median in each movement's own bars
my @bars = map { $_->[3] / ($barlen{$_->[0]} / 192) } grep { $_->[4] < $_->[5] } @rows;
my %bl_hist; $bl_hist{$barlen{$_}}++ for keys %barlen;
printf "\nbar lengths (ticks) over %d movements: %s\n", scalar(keys %barlen), join(', ', map {"$_=$bl_hist{$_}"} sort { $a <=> $b } keys %bl_hist);
printf "median reduced section in the movement's own bars: %.3f bars (mean %.3f); sections in 3/2 movements: %d\n", med(@bars), eval { my $s = 0; $s += $_ for @bars; $s/@bars }, scalar(grep { $barlen{$_->[0]} == 1152 } @rows);
my @bars8 = map { $_->[3]/8 } grep { $_->[4] < $_->[5] } @rows;
printf "median in 4/2 bars (8 quarters) for every section: %.2f; share of reduced sections of 5 bars (40q) or longer: %.1f%%\n", med(@bars8), 100*(grep { $_ >= 40 } @dq)/@dq;
