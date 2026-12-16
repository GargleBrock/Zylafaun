use strict; use warnings;
# Synthetic top line, second pass (his rule 1, 2026-08-20): a NEW ATTACK at the held top pitch
# takes the top from the voice holding it (transfer by unison arrival). Then: the points where
# the ear hears a new voice ARRIVING ABOVE (= trades where the new owner attacks at the trade
# instant), related statistically to imitation entries (imitation_entries.csv, clusters >= 2).
use FindBin; my $dir = "$FindBin::Bin/Results";
my $out = "$dir/arriving_above_points.csv";
my $Q = 192; my $SB = 4 * $Q; my $HEAD = 4; my $BREVE = 8 * $Q;

# ---- imitation entries ----
my (%clusterSize, @entryRows);
open(my $ie, '<', "$dir/imitation_entries.csv") or die "entries: $!";
my $h = <$ie>;
while (<$ie>) { chomp; my @f = split /,/; # File,Voice,Rank,Tick,Pitch,Name,Head,HeadDurs,Cluster
    $clusterSize{"$f[0]|$f[8]"}++; push @entryRows, [ $f[0], $f[2] + 0, $f[3] + 0, $f[8] ]; }
close $ie;
my %entryStart; # File|Rank|Tick -> 1 (imitative entries only)
my $imitativeEntries = 0;
for my $e (@entryRows) { next unless $clusterSize{"$e->[0]|$e->[3]"} >= 2; $entryStart{"$e->[0]|$e->[1]|$e->[2]"} = 1; $imitativeEntries++; }

# ---- notes ----
open(my $nf, '<', "$dir/notes.csv") or die "notes: $!";
$h = <$nf>;
my (%byFile, @files);
while (<$nf>) { chomp; my @f = split /,/;
    my $file = $f[0]; push @files, $file unless exists $byFile{$file};
    # on, off, pitch, rank, phrase, measure, beat, voiceName
    push @{ $byFile{$file} }, [ $f[4] + 0, $f[4] + $f[5], $f[6] + 0, $f[2] + 0, $f[10] + 0, $f[8], $f[9], $f[1] ]; }
close $nf;

sub pct { my ($x, $y) = @_; return $y ? sprintf('%.1f%%', 100 * $x / $y) : 'n/a'; }
sub icls { my $d = abs($_[0]); return $d == 0 ? 'unison' : $d <= 2 ? 'step' : $d <= 4 ? 'third' : $d == 5 ? 'fourth' : $d == 6 ? 'tritone' : $d == 7 ? 'fifth' : $d <= 9 ? 'sixth' : $d <= 11 ? 'seventh' : $d == 12 ? 'octave' : 'beyond octave'; }

open(my $csv, '>', $out) or die "out: $!";
print $csv "File,Measure,Beat,Tick,NewOwnerVoice,NewOwnerRank,OldOwnerRank,Category,IntervalClass,SyntheticDelta,ImitationEntryStart,WithinEntryHead,NewOwnerPhraseStart\n";

my %cat; my %catEntry; my %catHead; my %catPhraseStart; my %catInt;
my (%catAllAttack, %catTwoVoices, %catNewIsRank0, %catOldIsRank0);
my ($allAttacks, $allAttacksEntry, $allAttacksHead) = (0, 0, 0);
my ($trades, $arriving) = (0, 0);
# converse: entries taking the top
my ($entN, $entTopAtStart, $entTopInHead, $entTopInBreve, $entTopEver) = (0, 0, 0, 0, 0);
my %entTopHow; # how an imitative entry that takes the top at its first note does so
my %entByRank; # entering voice's rank -> {n, start, head, ever}

for my $file (@files) {
    my @notes = @{ $byFile{$file} };
    # per-rank note lists (sorted) to find entry heads
    my %perRank; push @{ $perRank{$_->[3]} }, $_ for @notes;
    my %headNote; # "rank|tick" -> 1 for the first HEAD notes of each imitative entry (incl. start)
    my %entryNotesByKey; # "rank|startTick" -> [notes of the head]
    for my $r (keys %perRank) {
        my @L = sort { $a->[0] <=> $b->[0] } @{ $perRank{$r} };
        $perRank{$r} = \@L;
        for my $i (0 .. $#L) {
            next unless $entryStart{"$file|$r|$L[$i][0]"};
            my @head = @L[$i .. ($i + $HEAD - 1 < $#L ? $i + $HEAD - 1 : $#L)];
            $headNote{"$r|$_->[0]"} = 1 for @head;
            $entryNotesByKey{"$r|$L[$i][0]"} = \@head;
        }
    }
    # phrase starts
    my %pStart; for my $n (@notes) { my $k = "$n->[3]|$n->[4]"; $pStart{$k} = $n->[0] if !exists $pStart{$k} || $n->[0] < $pStart{$k}; }
    # base rates over all attacks
    for my $n (@notes) { $allAttacks++; $allAttacksEntry++ if $entryStart{"$file|$n->[3]|$n->[0]"}; $allAttacksHead++ if $headNote{"$n->[3]|$n->[0]"}; }

    # ---- sweep ----
    my %pts; for my $n (@notes) { $pts{$n->[0]} = 1; $pts{$n->[1]} = 1; }
    my @T = sort { $a <=> $b } keys %pts;
    my @byOn = sort { $a->[0] <=> $b->[0] } @notes; my @byOff = sort { $a->[1] <=> $b->[1] } @notes;
    my ($io, $ioff) = (0, 0); my %active; my %idOf; my $nid = 0; $idOf{$_} = $nid++ for @notes;
    my @segs; # [start, end, note, rank, pitch, attackedRanks, activeRanks]
    for my $i (0 .. $#T - 1) {
        my ($t, $tn) = ($T[$i], $T[$i + 1]);
        while ($ioff < @byOff && $byOff[$ioff][1] <= $t) { delete $active{ $idOf{$byOff[$ioff]} }; $ioff++; }
        my %attacked;
        while ($io < @byOn && $byOn[$io][0] <= $t) { $active{ $idOf{$byOn[$io]} } = $byOn[$io]; $attacked{ $byOn[$io][3] } = 1 if $byOn[$io][0] == $t; $io++; }
        my %activeRanks; $activeRanks{ $_->[3] } = 1 for values %active;
        if (!%active) { push @segs, [ $t, $tn, undef, -1, undef, {}, {} ]; next; }
        my $max; for my $n (values %active) { $max = $n->[2] if !defined $max || $n->[2] > $max; }
        my @cands = grep { $_->[2] == $max } values %active;
        my $last = @segs ? $segs[-1] : undef;
        my $pick;
        # HIS RULE 1: a new attack at the top pitch takes the top from a voice holding it.
        my @attackers = sort { $a->[3] <=> $b->[3] } grep { $_->[0] == $t } @cands;
        if (@attackers) { $pick = $attackers[0]; }
        elsif ($last && defined $last->[2]) { for my $c (@cands) { if ($c == $last->[2]) { $pick = $c; last; } } }
        if (!$pick) { @cands = sort { $a->[3] <=> $b->[3] } @cands; $pick = $cands[0]; }
        if ($last && defined $last->[2] && $last->[2] == $pick && $last->[1] == $t) { $last->[1] = $tn; next; }
        push @segs, [ $t, $tn, $pick, $pick->[3], $pick->[2], \%attacked, \%activeRanks ];
    }
    # owner lookup by note: which notes ever own a segment, and at which start
    my %ownsAt; for my $s (@segs) { next unless defined $s->[2]; $ownsAt{ $idOf{$s->[2]} }{ $s->[0] } = 1; }
    my @segStarts = map { $_->[0] } @segs;

    # ---- trades ----
    for my $i (1 .. $#segs) {
        my ($p, $s) = ($segs[$i - 1], $segs[$i]);
        next unless defined $p->[2] && defined $s->[2] && $p->[1] == $s->[0];
        next if $p->[3] == $s->[3];
        $trades++;
        my ($r1, $r2, $t) = ($p->[3], $s->[3], $s->[0]);
        my $r1Sounding = $s->[6]{$r1} ? 1 : 0; my $r2Attacked = $s->[5]{$r2} ? 1 : 0; my $r1Attacked = $s->[5]{$r1} ? 1 : 0;
        my $delta = $s->[4] - $p->[4];
        my $c;
        if ($r2Attacked && $r1Sounding && !$r1Attacked) { $c = $delta == 0 ? 'D: new owner attacks the SAME pitch the old owner is holding (unison transfer)' : 'A: new owner attacks ABOVE the held old owner'; }
        elsif ($r2Attacked && !$r1Sounding) { $c = 'B: new owner attacks as the old top voice falls silent'; }
        elsif ($r2Attacked && $r1Attacked) { $c = $delta == 0 ? "C0: both attack, new owner lands on the same pitch as the old owner's new note" : 'C: both attack, new owner lands higher'; }
        elsif (!$r2Attacked && !$r1Sounding) { $c = 'E1: no new attack - old top voice falls silent, next-highest held voice inherits'; }
        elsif (!$r2Attacked && $r1Attacked) { $c = 'E2: no new attack - old owner moves beneath the held new owner'; }
        else { $c = 'E3: other'; }
        $cat{$c}++;
        { my $nActive = scalar keys %{ $s->[6] }; my $nAtt = scalar grep { $s->[6]{$_} } keys %{ $s->[5] };
          $catAllAttack{$c}++ if $nAtt == $nActive && $nActive >= 3;
          $catTwoVoices{$c}++ if $nActive <= 2;
          $catNewIsRank0{$c}++ if $r2 == 0;
          $catOldIsRank0{$c}++ if $r1 == 0; }
        my $isEntry = $entryStart{"$file|$r2|$t"} ? 1 : 0; my $isHead = $headNote{"$r2|$t"} ? 1 : 0;
        my $isPhraseStart = (exists $pStart{"$r2|$s->[2][4]"} && $pStart{"$r2|$s->[2][4]"} == $t) ? 1 : 0;
        if ($r2Attacked) {
            $arriving++; $catEntry{$c} += $isEntry; $catHead{$c} += $isHead; $catPhraseStart{$c} += $isPhraseStart; $catInt{$c}{ icls($delta) }++;
            my $short = $file; $short =~ s/^.*[\\\/]//;
            print $csv join(',', $short, $s->[2][5], $s->[2][6], $t, $s->[2][7], $r2, $r1, substr($c, 0, 2), icls($delta), $delta, $isEntry, $isHead, $isPhraseStart), "\n";
        }
    }
    # ---- converse: imitative entries taking the top ----
    for my $k (keys %entryNotesByKey) {
        my ($r, $t0) = split /\|/, $k; my $head = $entryNotesByKey{$k};
        $entN++;
        my $first = $head->[0];
        my $atStart = $ownsAt{ $idOf{$first} }{ $t0 } ? 1 : 0;
        $entTopAtStart += $atStart;
        my $inHead = 0; for my $n (@$head) { if ($ownsAt{ $idOf{$n} } && $ownsAt{ $idOf{$n} }{ $n->[0] }) { $inHead = 1; last; } }
        $entTopInHead += $inHead;
        my $inBreve = 0; for my $s (@segs) { next unless defined $s->[2]; next if $s->[0] < $t0; last if $s->[0] > $t0 + $BREVE; if ($s->[3] == $r) { $inBreve = 1; last; } }
        $entTopInBreve += $inBreve;
        my $ever = 0; for my $n (@{ $perRank{$r} }) { next if $n->[0] < $t0; last if $n->[4] != $first->[4]; if (exists $ownsAt{ $idOf{$n} } && scalar(keys %{ $ownsAt{ $idOf{$n} } })) { $ever = 1; last; } }
        $entTopEver += $ever;
        my $rb = $r >= 3 ? '3+' : $r; $entByRank{$rb}{n}++; $entByRank{$rb}{start} += $atStart; $entByRank{$rb}{head} += $inHead; $entByRank{$rb}{ever} += $ever;
        if ($atStart) {
            # how: find the seg starting at t0 owned by this note and classify vs previous seg
            my $how = 'entry is the first sound (no previous owner)';
            for my $i (0 .. $#segs) { my $s = $segs[$i]; next unless defined $s->[2] && $s->[2] == $first && $s->[0] == $t0;
                if ($i > 0 && defined $segs[$i-1][2] && $segs[$i-1][1] == $t0) { my $p = $segs[$i-1];
                    if ($p->[3] == $r) { $how = 'the entering voice already held the top'; }
                    else { my $r1 = $p->[3]; my $r1S = $s->[6]{$r1} ? 1 : 0; my $r1A = $s->[5]{$r1} ? 1 : 0; my $d = $s->[4] - $p->[4];
                        $how = (!$r1S) ? 'old top voice falls silent at the entry' : ($r1A ? 'both attack, entry lands higher/same' : ($d == 0 ? 'unison transfer onto the held top pitch' : 'entry attacks above the held old owner')); } }
                elsif ($i > 0 && !defined $segs[$i-1][2]) { $how = 'entry follows silence (general pause)'; }
                last; }
            $entTopHow{$how}++;
        }
    }
}
close $csv;

print "imitative entries in the corpus (clusters >= 2): $imitativeEntries\n";
print "all note attacks: $allAttacks; of which imitative-entry starts ", pct($allAttacksEntry, $allAttacks), ", within an entry head (first $HEAD notes) ", pct($allAttacksHead, $allAttacks), "\n";
print "trades (his rule 1 in force): $trades; of which the new owner ATTACKS at the trade instant ('arriving above'): $arriving (", pct($arriving, $trades), ")\n\n";
my @order = sort { $cat{$b} <=> $cat{$a} } keys %cat;
printf "%-95s %7s %7s | %-14s %-14s %-14s\n", 'category', 'count', 'share', 'entry start', 'in entry head', 'phrase start';
for my $c (@order) {
    my $n = $cat{$c};
    if (exists $catEntry{$c}) { printf "%-95s %7d %6s | %-14s %-14s %-14s\n", $c, $n, pct($n, $trades), pct($catEntry{$c}, $n), pct($catHead{$c}, $n), pct($catPhraseStart{$c}, $n); }
    else { printf "%-95s %7d %6s | %-14s %-14s %-14s\n", $c, $n, pct($n, $trades), '-', '-', '-'; }
}
print "\nper kind: share where ALL sounding voices (3+) attack at that instant (chordal moment) | only two voices sounding | new owner is rank 0 (the top voice resuming) | old owner was rank 0\n";
for my $c (@order) { my $n = $cat{$c}; printf "  %s: all-attack %s | two voices %s | new owner rank 0 %s | old owner rank 0 %s\n", substr($c, 0, 2), pct($catAllAttack{$c} // 0, $n), pct($catTwoVoices{$c} // 0, $n), pct($catNewIsRank0{$c} // 0, $n), pct($catOldIsRank0{$c} // 0, $n); }
print "\ninterval of the synthetic line at each arriving-above category:\n";
for my $c (@order) { next unless exists $catInt{$c}; my $n = $cat{$c}; print "  ", substr($c, 0, 2), " ", join(', ', map { "$_ " . pct($catInt{$c}{$_} // 0, $n) } grep { $catInt{$c}{$_} } ('unison', 'step', 'third', 'fourth', 'tritone', 'fifth', 'sixth', 'seventh', 'octave', 'beyond octave')), "\n"; }
print "\nconverse - imitative entries (n=$entN): take the top AT their first note ", pct($entTopAtStart, $entN),
      "; within the first $HEAD notes ", pct($entTopInHead, $entN), "; within a breve of the start ", pct($entTopInBreve, $entN), "; at any note of the entry phrase ", pct($entTopEver, $entN), "\n";
print "how an entry that takes the top at its first note gets it:\n";
for my $k (sort { $entTopHow{$b} <=> $entTopHow{$a} } keys %entTopHow) { printf "  %s: %s\n", $k, pct($entTopHow{$k}, $entTopAtStart); }
print "imitative entries by the entering voice's rank (0 = highest mean pitch): entries / take the top at first note / within first $HEAD notes / at any note of the entry phrase\n";
for my $rb ('0', '1', '2', '3+') { my $e = $entByRank{$rb} or next; printf "  rank %s: %d / %s / %s / %s\n", $rb, $e->{n}, pct($e->{start}, $e->{n}), pct($e->{head}, $e->{n}), pct($e->{ever}, $e->{n}); }
print "\npoints written: $out\n";
