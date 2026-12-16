use strict; use warnings;
use FindBin; my $dir = "$FindBin::Bin/Results"; # phrase-contour-classes.pl (2026-08-20): a pass over the analyzer's Results files - no score is re-read. Groups phrases by File+Rank (never by voice name).

# Entry flags per phrase start: File|Voice|Tick -> [imitative, movementOpening]
my %entry;
open(my $pe, '<', "$dir/positional_entries.csv") or die "pe: $!";
my $h = <$pe>;
while (<$pe>) { chomp; my @f = split /,/; $entry{"$f[0]|$f[2]|$f[4]"} = [($f[7] eq 'True') ? 1 : 0, ($f[8] eq 'True') ? 1 : 0]; }
close $pe;

# Notes grouped into phrases.
open(my $nf, '<', "$dir/notes.csv") or die "nf: $!";
$h = <$nf>;
my (%ph, @order);
while (<$nf>) {
    chomp; my @f = split /,/;
    my $k = "$f[0]|$f[2]|$f[10]";
    if (!exists $ph{$k}) { $ph{$k} = { pos => $f[3], file => $f[0], voice => $f[2], notes => [] }; push @order, $k; }
    push @{ $ph{$k}{notes} }, [ $f[4] + 0, $f[5] + 0, $f[6] + 0 ];
}
close $nf;

my %G; # group name -> stats accumulator
sub acc {
    my ($g, $r) = @_;
    my $s = $G{$g} //= { n => 0, cls => {}, peakIdx => [], peakTime => [], rise => [], fall => [], turns => [], per10 => [], endLower => 0, endHigher => 0, endSame => 0, firstUp => 0, firstDown => 0, firstRep => 0, archRise => [], archFall => [], archFallGtRise => 0, archN => 0, peakFirstTenth => 0, peakLastTenth => 0 };
    $s->{n}++;
    $s->{cls}{ $r->{cls} }++;
    push @{ $s->{peakIdx} }, $r->{peakIdx};
    push @{ $s->{peakTime} }, $r->{peakTime};
    push @{ $s->{rise} }, $r->{rise};
    push @{ $s->{fall} }, $r->{fall};
    push @{ $s->{turns} }, $r->{turns};
    push @{ $s->{per10} }, $r->{per10};
    $s->{peakFirstTenth}++ if $r->{peakTime} <= 0.1;
    $s->{peakLastTenth}++ if $r->{peakTime} >= 0.9;
    if ($r->{endDelta} < 0) { $s->{endLower}++ } elsif ($r->{endDelta} > 0) { $s->{endHigher}++ } else { $s->{endSame}++ }
    if ($r->{firstMove} > 0) { $s->{firstUp}++ } elsif ($r->{firstMove} < 0) { $s->{firstDown}++ } else { $s->{firstRep}++ }
    if ($r->{cls} eq 'arch') { $s->{archN}++; push @{ $s->{archRise} }, $r->{rise}; push @{ $s->{archFall} }, $r->{fall}; $s->{archFallGtRise}++ if $r->{fall} > $r->{rise}; }
}
sub median { my @s = sort { $a <=> $b } @{ $_[0] }; return 'n/a' unless @s; my $m = $s[int(@s / 2)]; return $m; }
sub mean { my $l = $_[0]; return 'n/a' unless @$l; my $t = 0; $t += $_ for @$l; return sprintf('%.2f', $t / @$l); }
sub pct { my ($a, $b) = @_; return $b ? sprintf('%.1f%%', 100 * $a / $b) : 'n/a'; }

my $phrasesTotal = 0; my $phrasesShort = 0;
for my $k (@order) {
    my $p = $ph{$k};
    my @n = sort { $a->[0] <=> $b->[0] } @{ $p->{notes} };
    $phrasesTotal++;
    if (@n < 4) { $phrasesShort++; next; }
    my @pi = map { $_->[2] } @n;
    my $cnt = scalar @pi;
    my $max = $pi[0]; for (@pi) { $max = $_ if $_ > $max; }
    my ($iFirst) = grep { $pi[$_] == $max } 0 .. $#pi;
    my $p0 = $pi[0]; my $pl = $pi[-1];
    my $cls = ($p0 == $max && $pl == $max) ? 'level-ends'
            : ($p0 == $max) ? 'falls-from-first'
            : ($pl == $max) ? 'rises-to-last'
            : 'arch';
    my $span = $n[-1][0] - $n[0][0];
    my $peakTime = $span > 0 ? ($n[$iFirst][0] - $n[0][0]) / $span : 0;
    my $peakIdx = $cnt > 1 ? $iFirst / ($cnt - 1) : 0;
    # direction changes over non-repeat moves
    my @dirs; for my $i (1 .. $#pi) { my $d = $pi[$i] - $pi[$i - 1]; push @dirs, ($d > 0 ? 1 : -1) if $d != 0; }
    my $turns = 0; for my $i (1 .. $#dirs) { $turns++ if $dirs[$i] != $dirs[$i - 1]; }
    my $firstMove = 0; for my $i (1 .. $#pi) { my $d = $pi[$i] - $pi[$i - 1]; if ($d != 0) { $firstMove = $d; last; } }
    my $r = { cls => $cls, peakIdx => $peakIdx, peakTime => $peakTime, rise => $max - $p0, fall => $max - $pl,
              turns => $turns, per10 => 10 * $turns / $cnt, endDelta => $pl - $p0, firstMove => $firstMove };
    my $e = $entry{"$p->{file}|$p->{voice}|$n[0][0]"};
    my ($imit, $open) = $e ? @$e : (0, 0);
    acc('ALL phrases', $r);
    acc("ALL / $p->{pos}", $r);
    if ($open) { acc('MOVEMENT-OPENING entries', $r); acc("MOVEMENT-OPENING / $p->{pos}", $r); }
    if ($open && $imit) { acc('MOVEMENT-OPENING AND IMITATIVE', $r); }
    if ($imit) { acc('IMITATIVE entries (anywhere)', $r); } else { acc('NON-IMITATIVE phrases', $r); }
    if ($open && !$imit) { acc('MOVEMENT-OPENING, NOT imitative', $r); }
}
print "phrases read: $phrasesTotal; skipped (<4 notes): $phrasesShort; entry keys: " . scalar(keys %entry) . "\n\n";
for my $g ('ALL phrases', 'ALL / outer-top', 'ALL / internal', 'ALL / outer-bottom',
           'MOVEMENT-OPENING entries', 'MOVEMENT-OPENING AND IMITATIVE', 'MOVEMENT-OPENING, NOT imitative',
           'MOVEMENT-OPENING / outer-top', 'MOVEMENT-OPENING / internal', 'MOVEMENT-OPENING / outer-bottom',
           'IMITATIVE entries (anywhere)', 'NON-IMITATIVE phrases') {
    my $s = $G{$g} or next;
    my $n = $s->{n};
    print "== $g  (n=$n) ==\n";
    printf "  contour: arch %s | falls-from-first %s | rises-to-last %s | level-ends %s\n",
        pct($s->{cls}{arch} // 0, $n), pct($s->{cls}{'falls-from-first'} // 0, $n), pct($s->{cls}{'rises-to-last'} // 0, $n), pct($s->{cls}{'level-ends'} // 0, $n);
    printf "  peak position: median by time %.3f, by note index %.3f; in first tenth %s, in last tenth %s\n",
        median($s->{peakTime}), median($s->{peakIdx}), pct($s->{peakFirstTenth}, $n), pct($s->{peakLastTenth}, $n);
    printf "  rise to peak (semitones): median %s mean %s | fall from peak: median %s mean %s\n",
        median($s->{rise}), mean($s->{rise}), median($s->{fall}), mean($s->{fall});
    printf "  arches only (n=%d): rise median %s mean %s, fall median %s mean %s, fall>rise %s\n",
        $s->{archN}, median($s->{archRise}), mean($s->{archRise}), median($s->{archFall}), mean($s->{archFall}), pct($s->{archFallGtRise}, $s->{archN});
    printf "  ends lower than it began %s | higher %s | same %s\n", pct($s->{endLower}, $n), pct($s->{endHigher}, $n), pct($s->{endSame}, $n);
    printf "  first move: up %s down %s (repeat-only %s)\n", pct($s->{firstUp}, $n), pct($s->{firstDown}, $n), pct($s->{firstRep}, $n);
    printf "  direction changes per phrase: median %s mean %s; per 10 notes mean %s\n\n", median($s->{turns}), mean($s->{turns}), mean($s->{per10});
}
