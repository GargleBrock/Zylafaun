#!/usr/bin/perl
# Recompute §15.6 / §15.7 (and the §15.5 ornament-removed seventh share) from notes.csv,
# dissonance_events.csv, slices.csv and skeleton_entries.csv (mode per file).
#
# Definitions chosen (stated in the report):
#  - removal: a note is deleted when dissonance_events.csv carries a row for it (File, Voice, Tick =
#    onset, Pitch) with Kind in passing / neighbor / cambiata / escape / anticipation; the whole note goes
#  - timeline: sweep the remaining notes; a segment is a span with no onset or release; a run is a
#    maximal chain of contiguous segments with the same pitch-class SET (inversions, re-voicings and
#    doublings equal); an empty set between two sounding runs is a general pause (GP)
#  - set class: transposition class only (major and minor triads distinct): the rotation of the pc set
#    with the smallest span, ties broken lexicographically, written from 0
#  - sandwich: A-X-A with X a sounding run lasting <= 384 ticks (one minim) and equal flanking sets
#    becomes one A; applied left to right with chaining (A X A X A -> A); the non-chained single pass is
#    also counted
#  - transitions: adjacent runs within a movement; through a GP: A->GP and GP->B
#  - root motion: adjacent runs both complete triads (major, minor, diminished; augmented excluded as
#    rootless); interval root_to - root_from mod 12: 0 same, 1/2/10/11 step, 3/4/8/9 third-class,
#    5/7 fifth-class, 6 tritone
#  - work: the number at the end of the kern file name (one Mass); the motet is its own work
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $OUT = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/sonority-vocabulary';
my %LET = (C=>0, D=>2, E=>4, F=>5, G=>7, A=>9, B=>11);
sub csv_split { my $l = shift; my @f;
    while ($l =~ /\G(?:"([^"]*)"|([^,]*))(?:,|$)/g) { push @f, defined $1 ? $1 : $2; last if pos($l) >= length $l; }
    return @f; }

# ---------- 1. removal set ----------
my %REM = map { $_ => 1 } qw(passing neighbor cambiata escape anticipation);
my (%remove, %kindEvents, %kindNotes, %noteKinds);
open(my $fh, '<', "$R/dissonance_events.csv") or die $!;
my $hdr = <$fh>; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr; my @h = split /,/, $hdr; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
while (my $l = <$fh>) { chomp $l; my @f = split /,/, $l, -1;
    my $kind = $f[$ix{Kind}]; next unless $REM{$kind};
    $kindEvents{$kind}++;
    my $key = join '|', $f[$ix{File}], $f[$ix{Rank}], $f[$ix{Tick}], $f[$ix{Pitch}];   # Rank, not Voice: voice names repeat within a movement
    $noteKinds{$key}{$kind}++;
    $remove{$key} = 1; }
close $fh;
my %matched;   # removal key -> number of notes it matched
for my $key (keys %noteKinds) { $kindNotes{$_}++ for keys %{$noteKinds{$key}}; }
my $multi = grep { scalar(keys %{$noteKinds{$_}}) > 1 } keys %noteKinds;
print "removal events by kind: ", join(' ', map {"$_=$kindEvents{$_}"} sort keys %kindEvents), " total=", eval { my $s=0; $s+=$_ for values %kindEvents; $s }, "\n";
print "removal distinct notes by kind: ", join(' ', map {"$_=$kindNotes{$_}"} sort keys %kindNotes), " distinct notes=", scalar(keys %remove), " notes with 2 kinds=$multi\n";

# ---------- 2. mode per file; final per file (cadences.csv: Pc - DegreeRelFinal) ----------
my %mode;
open($fh, '<', "$R/skeleton_entries.csv") or die $!; <$fh>;
while (my $l = <$fh>) { my ($file,$m) = split /,/, $l; $mode{$file} = $m; }
close $fh;
my %final;
open($fh, '<', "$R/cadences.csv") or die $!;
{ my $ch = <$fh>; $ch =~ s/^\xEF\xBB\xBF//; chomp $ch; my @ch = split /,/, $ch; my %cx; $cx{$ch[$_]} = $_ for 0..$#ch;
  while (my $l = <$fh>) { chomp $l; my @f = split /,/, $l, -1; $final{$f[0]} = ($f[$cx{Pc}] - $f[$cx{DegreeRelFinal}]) % 12; } }
close $fh;
my (%finalN, %finalMov, %finalN_aug);   # triad->triad canonical transitions and movements by final pc (and mode)
sub work_of { my $f = shift; $f =~ s/.*\\//; $f =~ s/\.(krn|mid)$//;   # kern names: Movement[_rpt][_NN][_a|b|c]; NN = the Mass's number
    return $f =~ /^Sicut/ ? 'motet' : $f =~ /_(\d+)/ ? "mass$1" : 'mass-unnumbered'; }

# ---------- helpers ----------
sub setclass { my @pcs = @_;   # sorted unique pcs
    return '' unless @pcs; my $best;
    for my $i (0..$#pcs) { my @r = sort {$a<=>$b} map { ($_ - $pcs[$i]) % 12 } @pcs; my $s = join ',', @r;
        if (!defined $best) { $best = \@r; next; }
        if ($r[-1] < $best->[-1] || ($r[-1] == $best->[-1] && $s lt join(',', @$best))) { $best = \@r; } }
    return join ',', @$best; }
my %TRIADROOT;   # setclass -> offset of root from the lowest element of the normal order
sub triad_root { my ($set) = @_;   # $set = sorted pcs string "a,b,c"; returns root pc or undef
    my @p = split /,/, $set; return undef unless @p == 3;
    for my $r (@p) { my %s = map { (($_ - $r) % 12) => 1 } @p;
        return $r if $s{4} && $s{7}; return $r if $s{3} && $s{7}; return $r if $s{3} && $s{6}; }
    return undef; }
# augmented triad: rootless; two conventions tried: 'bass' = pc of the lowest voice at the run start; 'low' = the lowest pc number
sub is_aug { my @p = split /,/, shift; return 0 unless @p == 3; my %s = map { (($_ - $p[0]) % 12) => 1 } @p; return ($s{4} && $s{8}) ? 1 : 0; }
sub aug_root { my ($set, $conv, $bass) = @_; my @p = split /,/, $set; return $conv eq 'bass' ? $bass : $p[0]; }
my (%rm_aug_bass, %rm_aug_low, %rm_mode_aug_bass, %rm_mode_aug_low, %modeN_aug, %rm_rs_aug_bass, %rm_rs_aug_low);
sub motion_class { my $d = shift; $d %= 12;
    return $d == 0 ? 'same' : ($d==1||$d==2||$d==10||$d==11) ? 'step' : ($d==3||$d==4||$d==8||$d==9) ? 'third' : ($d==5||$d==7) ? 'fifth' : 'tritone'; }

# build runs from a list of notes [on, off, pitch]; returns (\@runs, $sev_ticks, $sound_ticks)
# run = [pcset_string, start, end]  ('' = general pause)
sub build_runs { my ($notes) = @_; my %ev;
    for my $n (@$notes) { push @{$ev{$n->[0]}}, [1, $n->[2]]; push @{$ev{$n->[1]}}, [-1, $n->[2]]; }
    my @ticks = sort {$a<=>$b} keys %ev; my %cnt; my @runs; my ($sev, $sound) = (0, 0);
    for my $i (0..$#ticks) { my $t = $ticks[$i];
        for my $e (@{$ev{$t}}) { $cnt{$e->[1]} += $e->[0]; delete $cnt{$e->[1]} if $cnt{$e->[1]} <= 0; }
        last if $i == $#ticks;
        my $len = $ticks[$i+1] - $t;
        my @p = sort {$a<=>$b} keys %cnt; my $set = '';
        if (@p) { my %pc = map { ($_ % 12) => 1 } @p; $set = join ',', sort {$a<=>$b} keys %pc; $sound += $len;
            my $bass = $p[0]; my $has7 = 0; for (@p) { my $iv = ($_ - $bass) % 12; $has7 = 1 if $iv == 10 || $iv == 11; } $sev += $len if $has7; }
        if (@runs && $runs[-1][0] eq $set) { $runs[-1][2] = $t + $len; } else { push @runs, [$set, $t, $t + $len, @p ? $p[0] % 12 : -1]; }   # [3] = bass pc at run start
    }
    # drop leading/trailing GP (none expected)
    shift @runs while @runs && $runs[0][0] eq ''; pop @runs while @runs && $runs[-1][0] eq '';
    return (\@runs, $sev, $sound); }
sub sandwich { my ($runs) = @_; my @out; my $n = 0;
    for my $r (@$runs) {
        if (@out >= 2 && $out[-1][0] ne '' && $r->[0] ne '' && $out[-2][0] eq $r->[0] && ($out[-1][2] - $out[-1][1]) <= 384) {
            pop @out; my $a = pop @out; push @out, [$a->[0], $a->[1], $r->[2], $a->[3]]; $n++; }
        else { push @out, [@$r]; } }
    return (\@out, $n); }
sub sandwich_single { my ($runs) = @_; my $n = 0; my $i = 1;   # non-chained: one left-to-right pass, no re-check
    my @out = ($runs->[0]);
    while ($i < @$runs) {
        if ($i+1 < @$runs && $runs->[$i][0] ne '' && $runs->[$i+1][0] eq $out[-1][0] && $out[-1][0] ne '' && ($runs->[$i][2]-$runs->[$i][1]) <= 384) {
            $out[-1] = [$out[-1][0], $out[-1][1], $runs->[$i+1][2]]; $n++; $i += 2; }
        else { push @out, $runs->[$i]; $i++; } }
    return (\@out, $n); }

# accumulators
my (%M_can, %M_raw, %rowN_can, %rowN_raw);          # matrices by set class
my (%rm_can, %rm_raw, %rm_can_nodim, %rm_mode, %modeWorks, %modeMov, %modeN);
my ($runs_can, $runs_raw, $tr_can, $tr_raw, $gp_can, $gp_raw, $coll_chain, $coll_single, $runs_can_presandwich) = (0,0,0,0,0,0,0,0,0);
my ($sev_raw, $sev_can, $sound_raw, $sound_can) = (0,0,0,0);
my ($dim_raw_runs, $dim_dissolved, $dim_dissolved_any, $dim_after_sandwich) = (0,0,0,0);
my %class_can; my %class_raw;
my (%M_rs, %rowN_rs, %rm_rs); my ($runs_rs, $tr_rs, $gp_rs, $coll_rs) = (0,0,0,0);   # raw + sandwich reading
my ($nfiles, $nnotes, $nremoved) = (0,0,0);
my %hasRunsFile;

sub process_file { my ($file, $notes) = @_; $nfiles++;
    my @kept = grep { !$_->[3] } @$notes; $nremoved += @$notes - @kept;
    my ($rr, $sr, $ssr) = build_runs([ map { [$_->[0], $_->[1], $_->[2]] } @$notes ]);
    my ($rc, $sc, $ssc) = build_runs([ map { [$_->[0], $_->[1], $_->[2]] } @kept ]);
    $sev_raw += $sr; $sound_raw += $ssr; $sev_can += $sc; $sound_can += $ssc;
    # --- raw reading: runs & transitions, no sandwich
    $runs_raw += grep { $_->[0] ne '' } @$rr; $gp_raw += grep { $_->[0] eq '' } @$rr;
    for my $i (1..$#$rr) { my ($a,$b) = ($rr->[$i-1], $rr->[$i]); $tr_raw++;
        my ($ca,$cb) = (setclass(split /,/, $a->[0]), setclass(split /,/, $b->[0])); $ca = 'GP' if $a->[0] eq ''; $cb = 'GP' if $b->[0] eq '';
        $M_raw{$ca}{$cb}++; $rowN_raw{$ca}++;
        my ($ra,$rb) = (triad_root($a->[0]), triad_root($b->[0]));
        if (defined $ra && defined $rb) { $rm_raw{motion_class($rb-$ra)}++; } }
    # --- raw + sandwich reading (tests whether the file's "raw" table has the sandwich applied)
    { my ($rsw, $ncoll) = sandwich($rr); $coll_rs += $ncoll;
      $runs_rs += grep { $_->[0] ne '' } @$rsw; $gp_rs += grep { $_->[0] eq '' } @$rsw;
      for my $i (1..$#$rsw) { my ($a,$b) = ($rsw->[$i-1], $rsw->[$i]); $tr_rs++;
        my ($ca,$cb) = (setclass(split /,/, $a->[0]), setclass(split /,/, $b->[0])); $ca = 'GP' if $a->[0] eq ''; $cb = 'GP' if $b->[0] eq '';
        $M_rs{$ca}{$cb}++; $rowN_rs{$ca}++;
        my ($ra,$rb) = (triad_root($a->[0]), triad_root($b->[0]));
        if (defined $ra && defined $rb) { $rm_rs{motion_class($rb-$ra)}++; }
        if ((defined $ra || is_aug($a->[0])) && (defined $rb || is_aug($b->[0]))) {
            my $r1 = defined $ra ? $ra : $a->[3]; my $r2 = defined $rb ? $rb : $b->[3]; $rm_rs_aug_bass{motion_class($r2-$r1)}++;
            my $l1 = defined $ra ? $ra : (split /,/, $a->[0])[0]; my $l2 = defined $rb ? $rb : (split /,/, $b->[0])[0]; $rm_rs_aug_low{motion_class($l2-$l1)}++; } } }
    # --- diminished-triad runs in the raw reading and whether removal dissolves them
    my @dimraw = grep { $_->[0] ne '' && setclass(split /,/, $_->[0]) eq '0,3,6' } @$rr;
    $dim_raw_runs += @dimraw;
    my $rc_pre = $rc;
    for my $d (@dimraw) { my $alive = 0; my $alive_any = 0;
        for my $c (@$rc_pre) { next if $c->[2] <= $d->[1]; last if $c->[1] >= $d->[2];
            $alive = 1 if $c->[0] eq $d->[0]; $alive_any = 1 if $c->[0] ne '' && setclass(split /,/, $c->[0]) eq '0,3,6'; }
        $dim_dissolved++ unless $alive; $dim_dissolved_any++ unless $alive_any; }
    # --- canonical: sandwich then count
    $runs_can_presandwich += grep { $_->[0] ne '' } @$rc;
    my ($rs, $nc) = sandwich($rc); $coll_chain += $nc;
    my (undef, $ns) = sandwich_single($rc); $coll_single += $ns;
    for my $d (@dimraw) { my $alive = 0; for my $c (@$rs) { next if $c->[2] <= $d->[1]; last if $c->[1] >= $d->[2]; $alive = 1 if $c->[0] eq $d->[0]; } $dim_after_sandwich++ unless $alive; }
    $runs_can += grep { $_->[0] ne '' } @$rs; $gp_can += grep { $_->[0] eq '' } @$rs;
    my $m = $mode{$file} // 'none'; my $w = work_of($file);
    $modeMov{$m}++; $modeWorks{$m}{$w}++;
    my $fin = exists $final{$file} ? $final{$file} : (@$rr ? $rr->[-1][3] : -1); $finalMov{$fin}{$m}++;
    for my $i (1..$#$rs) { my ($a,$b) = ($rs->[$i-1], $rs->[$i]); $tr_can++;
        my ($ca,$cb) = (setclass(split /,/, $a->[0]), setclass(split /,/, $b->[0])); $ca = 'GP' if $a->[0] eq ''; $cb = 'GP' if $b->[0] eq '';
        $M_can{$ca}{$cb}++; $rowN_can{$ca}++;
        my ($ra,$rb) = (triad_root($a->[0]), triad_root($b->[0]));
        if (defined $ra && defined $rb) { my $mc = motion_class($rb-$ra); $rm_can{$mc}++; $rm_mode{$m}{$mc}++; $modeN{$m}++; $finalN{$fin}++;
            $rm_can_nodim{$mc}++ unless setclass(split /,/, $a->[0]) eq '0,3,6' || setclass(split /,/, $b->[0]) eq '0,3,6'; }
        # augmented-inclusive variants
        my ($ta, $tb) = (defined $ra || is_aug($a->[0]), defined $rb || is_aug($b->[0]));
        if ($ta && $tb) { for my $conv ('bass','low') {
            my $r1 = defined $ra ? $ra : aug_root($a->[0], $conv, $a->[3]); my $r2 = defined $rb ? $rb : aug_root($b->[0], $conv, $b->[3]);
            my $mc = motion_class($r2-$r1);
            if ($conv eq 'bass') { $rm_aug_bass{$mc}++; $rm_mode_aug_bass{$m}{$mc}++; } else { $rm_aug_low{$mc}++; $rm_mode_aug_low{$m}{$mc}++; } }
            $modeN_aug{$m}++; $finalN_aug{$fin}++; } }
}

# ---------- 3. stream notes.csv (grouped by file) ----------
open($fh, '<', "$R/notes.csv") or die $!;
$hdr = <$fh>; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr; @h = split /,/, $hdr; %ix = (); $ix{$h[$_]} = $_ for 0..$#h;
my $cur = ''; my @notes;
while (my $l = <$fh>) { chomp $l; my @f = split /,/, $l, -1; $nnotes++;
    my $file = $f[$ix{File}];
    if ($file ne $cur) { process_file($cur, \@notes) if $cur ne ''; $cur = $file; @notes = (); }
    my $key = join '|', $file, $f[$ix{Rank}], $f[$ix{OnTick}], $f[$ix{Pitch}];
    $matched{$key}++ if exists $remove{$key};
    push @notes, [$f[$ix{OnTick}], $f[$ix{OnTick}] + $f[$ix{DurTicks}], $f[$ix{Pitch}], exists $remove{$key} ? 1 : 0]; }
process_file($cur, \@notes) if $cur ne '';
close $fh;
my $unmatched = grep { !exists $matched{$_} } keys %remove; my $multi_matched = grep { $_ > 1 } values %matched;
printf "files=%d notes=%d removed notes=%d (removal keys=%d, unmatched keys=%d, keys matching 2+ notes=%d)\n", $nfiles, $nnotes, $nremoved, scalar(keys %remove), $unmatched, $multi_matched;
printf "RAW+SANDWICH (no removal, chained sandwich): runs=%d transitions=%d GP=%d collapses=%d\n", $runs_rs, $tr_rs, $gp_rs, $coll_rs;
printf "sounding ticks raw=%d canonical=%d ; 7th-above-bass time raw %.2f%% canonical %.2f%% (of raw sounding time %.2f%%) ; removal takes %.1f%%\n",
    $sound_raw, $sound_can, 100*$sev_raw/$sound_raw, 100*$sev_can/$sound_can, 100*$sev_can/$sound_raw, 100*(1-$sev_can/$sev_raw);
printf "RAW: runs=%d transitions=%d GP crossings=%d\n", $runs_raw, $tr_raw, $gp_raw;
printf "CANONICAL: runs before sandwich=%d ; collapses chained=%d single-pass=%d ; runs=%d transitions=%d GP crossings=%d\n",
    $runs_can_presandwich, $coll_chain, $coll_single, $runs_can, $tr_can, $gp_can;
printf "raw/canonical runs = %.3f\n", $runs_raw/$runs_can;
printf "diminished-triad runs (raw, same pc set, contiguous): %d ; dissolved by removal (no run of the same set survives in the span): %d (%.1f%%) ; no dim triad of any set survives: %d ; gone after sandwich too: %d\n",
    $dim_raw_runs, $dim_dissolved, 100*$dim_dissolved/$dim_raw_runs, $dim_dissolved_any, $dim_after_sandwich;

# ---------- matrices ----------
my %NAME = ('0,4,7'=>'major triad','0,3,7'=>'minor triad','0,4'=>'3rd/6th maj','0,3'=>'3rd/6th min','0,5'=>'bare 5th','0,2,7'=>'add-2','0'=>'unison','0,3,6'=>'dim triad','0,2,5'=>'4/2 set');
my @COLS = ('0,4,7','0,3,7','0,4','0,3','0,5','0,2,7','0','0,3,6');
sub print_matrix { my ($M, $N, $label) = @_;
    print "\n== $label: rows normalized (eight commonest named classes, other = everything else incl. GP) ==\n";
    my @rows = sort { $N->{$b} <=> $N->{$a} } grep { $_ ne 'GP' } keys %$N;
    print "ranking by row total: ", join('  ', map { sprintf "%s(%s)=%d", $_, $NAME{$_}//'?', $N->{$_} } @rows[0..11]), "\n";
    printf "%-14s %s %7s %7s\n", 'from', join(' ', map { sprintf "%7s", substr($NAME{$_},0,7) } @COLS), 'other', 'n';
    for my $r (@COLS) { my $n = $N->{$r}; my $named = 0;
        my @v = map { my $c = $M->{$r}{$_}//0; $named += $c; 100*$c/$n } @COLS;
        printf "%-14s %s %6.1f%% %7d\n", $NAME{$r}, join(' ', map { sprintf "%6.1f%%", $_ } @v), 100*($n-$named)/$n, $n; }
    # derived prose numbers
    my $maj = $N->{'0,4,7'};
    printf "to a major or minor triad: %s\n", join('  ', map { sprintf "%s %.1f", $NAME{$_}, 100*(($M->{$_}{'0,4,7'}//0)+($M->{$_}{'0,3,7'}//0))/$N->{$_} } @COLS);
    printf "unison -> 3rd/6th: %.1f ; bare 5th -> 3rd/6th: %.1f ; dim->dim %.2f ; add2->add2 %.2f ; GP transitions from named rows: %d\n",
        100*(($M->{'0'}{'0,4'}//0)+($M->{'0'}{'0,3'}//0))/$N->{'0'}, 100*(($M->{'0,5'}{'0,4'}//0)+($M->{'0,5'}{'0,3'}//0))/$N->{'0,5'},
        100*($M->{'0,3,6'}{'0,3,6'}//0)/$N->{'0,3,6'}, 100*($M->{'0,2,7'}{'0,2,7'}//0)/$N->{'0,2,7'}, eval { my $s=0; $s += $M->{$_}{GP}//0 for @COLS; $s };
}
print_matrix(\%M_can, \%rowN_can, 'CANONICAL');
print_matrix(\%M_raw, \%rowN_raw, 'RAW (no sandwich)');
print_matrix(\%M_rs, \%rowN_rs, 'RAW + SANDWICH');
# major-triad row: share to "other" under the canonical eight and under the raw eight (4/2 set in, unison out)
for my $set (['raw+sandwich', \%M_rs, \%rowN_rs], ['raw', \%M_raw, \%rowN_raw], ['canonical', \%M_can, \%rowN_can]) { my ($lab,$M,$N) = @$set;
    my $n = $N->{'0,4,7'}; my $c8 = 0; $c8 += $M->{'0,4,7'}{$_}//0 for @COLS; my $r8 = $c8 - ($M->{'0,4,7'}{'0'}//0) + ($M->{'0,4,7'}{'0,2,5'}//0);
    printf "%s major-triad row -> other: canonical-eight %.1f%% ; raw-eight (4/2 set in, unison out) %.1f%%\n", $lab, 100*($n-$c8)/$n, 100*($n-$r8)/$n; }

# ---------- root motion ----------
sub print_rm { my ($h, $label) = @_; my $n = 0; $n += $_ for values %$h;
    printf "%s n=%d : %s\n", $label, $n, join(' ', map { sprintf "%s %.1f%%", $_, 100*($h->{$_}//0)/$n } qw(fifth step third tritone same)); }
print "\n== root motion between adjacent complete triads ==\n";
print_rm(\%rm_can, 'canonical (maj/min/dim)'); print_rm(\%rm_can_nodim, 'canonical (maj/min only)'); print_rm(\%rm_raw, 'raw runs, no sandwich (maj/min/dim)'); print_rm(\%rm_rs, 'raw runs + sandwich (maj/min/dim)');
print_rm(\%rm_aug_bass, 'canonical incl. augmented (aug root = bass at run start)'); print_rm(\%rm_aug_low, 'canonical incl. augmented (aug root = lowest pc number)');
print_rm(\%rm_rs_aug_bass, 'raw+sandwich incl. augmented (aug root = bass)'); print_rm(\%rm_rs_aug_low, 'raw+sandwich incl. augmented (aug root = lowest pc number)');
print "\nby FINAL pc (canonical maj/min/dim triad->triad transitions; movements by mode):\n";
for my $fp (sort { $a <=> $b } keys %finalMov) { printf "  final %2d: n=%6d (incl. aug %6d) movements: %s\n", $fp, $finalN{$fp}//0, $finalN_aug{$fp}//0, join(' ', map {"$_=$finalMov{$fp}{$_}"} sort keys %{$finalMov{$fp}}); }
print "\nby mode (canonical; maj/min/dim | incl. aug with bass root | incl. aug with lowest-pc root):\n";
for my $m (sort { $modeN{$b} <=> $modeN{$a} } keys %modeN) { my $h = $rm_mode{$m}; my $n = $modeN{$m}; my $na = $modeN_aug{$m};
    printf "  %-12s mov=%4d works(file-number)=%3d n=%6d : %s | n=%6d : %s | %s\n", $m, $modeMov{$m}, scalar(keys %{$modeWorks{$m}}), $n,
        join(' ', map { sprintf "%s %.1f", $_, 100*($h->{$_}//0)/$n } qw(fifth step third tritone same)), $na,
        join(' ', map { sprintf "%s %.1f", $_, 100*($rm_mode_aug_bass{$m}{$_}//0)/$na } qw(fifth step third tritone)),
        join(' ', map { sprintf "%s %.1f", $_, 100*($rm_mode_aug_low{$m}{$_}//0)/$na } qw(fifth step third tritone)); }

# ---------- compare with sonority_transitions.csv ----------
print "\n== compare sonority_transitions.csv ==\n";
open($fh, '<', "$R/sonority_transitions.csv") or die $!; <$fh>;
my (%F, %FN);
while (my $l = <$fh>) { chomp $l; my @f = csv_split($l); my ($rd,$from,$fn,$to,$tn,$c) = @f;
    $from = 'GP' if $from eq 'general pause'; $to = 'GP' if $to eq 'general pause';
    $F{$rd}{$from}{$to} = $c; $FN{$rd}{$from} += $c; }
close $fh;
for my $myrd ('canonical','raw','raw+sandwich') { my ($M,$N) = $myrd eq 'canonical' ? (\%M_can,\%rowN_can) : $myrd eq 'raw' ? (\%M_raw,\%rowN_raw) : (\%M_rs,\%rowN_rs);
    my $rd = $myrd eq 'canonical' ? 'canonical' : 'raw';
    my $tot = 0; $tot += $_ for values %{$FN{$rd}}; my $mytot = 0; $mytot += $_ for values %$N;
    printf "%s (file reading %s): file total=%d mine=%d ; file classes=%d mine=%d\n", $myrd, $rd, $tot, $mytot, scalar(keys %{$FN{$rd}}), scalar(keys %$N);
    my ($cells_eq, $cells_ne) = (0,0); for my $a (keys %$N) { for my $b (keys %{$M->{$a}}) { if (($F{$rd}{$a}{$b}//0) == $M->{$a}{$b}) { $cells_eq++ } else { $cells_ne++ } } }
    for my $a (keys %{$FN{$rd}}) { for my $b (keys %{$F{$rd}{$a}}) { $cells_ne++ unless exists $M->{$a}{$b}; } }
    print "  cells equal=$cells_eq cells differing (incl. one-sided)=$cells_ne\n";
    for my $r (@COLS, 'GP', '0,2,5') { printf "  row %-6s file n=%6d mine n=%6d ; cells: %s\n", $r, $FN{$rd}{$r}//0, $N->{$r}//0,
        join(' ', map { sprintf "%s:%d/%d", $_, $F{$rd}{$r}{$_}//0, $M->{$r}{$_}//0 } @COLS, 'GP'); }
    my @mine_missing = grep { !exists $FN{$rd}{$_} } keys %$N; my @file_missing = grep { !exists $N->{$_} } keys %{$FN{$rd}};
    print "  classes only in mine: @mine_missing\n  classes only in file: @file_missing\n"; }
