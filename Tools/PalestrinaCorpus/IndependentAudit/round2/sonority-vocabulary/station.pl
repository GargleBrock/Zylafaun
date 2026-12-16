#!/usr/bin/perl
# Round-2 verifier `sonority-vocabulary`. Findings 12, 13 and 15 (station part): section 15.3.
# Arrival = cadences.csv row with Susp != None and Evaded = False. Opening = before the first arrival; at or after the last = after-last-arrival;
# otherwise by distance d from the point to the NEXT arrival: d <= 2q arrival, 2-4q suspension, 4-8q approach, > 8q body. Each slice is split at every
# boundary it crosses (overlap weighting); a start-tick binning is computed beside it. Movements with no arrival: filed under after-last-arrival (file's practice), tallied separately.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my %BASE = (C=>0, D=>2, E=>4, F=>5, G=>7, A=>9, B=>11);
sub midi { my $n = shift; my ($l, $acc, $oct) = $n =~ /^([A-G])([#b]*)(-?\d+)$/ or die "bad pitch '$n'";
    return 12 * ($oct + 1) + $BASE{$l} + ($acc =~ tr/#//) - ($acc =~ tr/b//); }
sub csvsplit { my $l = shift; my @f; push @f, defined $1 ? $1 : $2 while $l =~ /\G(?:"([^"]*)"|([^,]*))(?:,|$)/g; pop @f if @f && $f[-1] eq '' && $l !~ /,$/; return @f; }

my (%arr, $arrRows);
{ open my $fh, '<', "$R/cadences.csv" or die; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; my @h = split /,/, $h; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
  while (my $l = <$fh>) { chomp $l; my @f = split /,/, $l, -1;
      next unless $f[$ix{Susp}] ne 'None' && $f[$ix{Evaded}] eq 'False'; $arrRows++; $arr{ $f[0] }{ $f[$ix{Tick}] } = 1; } }
my $distinct = 0; $distinct += keys %{ $arr{$_} } for keys %arr;
printf "arrival rows=%d distinct arrival ticks=%d movements with an arrival=%d\n", $arrRows, $distinct, scalar keys %arr;

my @CELLS = qw(opening body approach suspension arrival after-last-arrival);
my (%cell, %cellStart, %figCell, %figCellStart, $total, %noArrTicks, $noArrMovements, %fileTicks);
my (@buf, $cur);
sub cellAt { my ($t, $a) = @_;   # $a sorted arrival ticks; returns (cell, boundary tick where the cell may change)
    return ('opening', $a->[0]) if $t < $a->[0];
    return ('after-last-arrival', 1e18) if $t >= $a->[-1];
    my ($lo, $hi) = (0, $#$a); while ($hi - $lo > 1) { my $m = int(($lo + $hi) / 2); if ($a->[$m] <= $t) { $lo = $m } else { $hi = $m } }
    my $next = $a->[$hi]; my $d = $next - $t;
    return ('arrival', $next) if $d <= 384; return ('suspension', $next - 384) if $d <= 768; return ('approach', $next - 768) if $d <= 1536; return ('body', $next - 1536); }
my %cellStrict;   # start-tick binning with STRICT bands: d < 2q arrival, 2 <= d < 4 suspension, 4 <= d < 8 approach, >= 8 body
sub cellAtStrict { my ($t, $a) = @_;
    return ('opening') if $t < $a->[0]; return ('after-last-arrival') if $t >= $a->[-1];
    my ($lo, $hi) = (0, $#$a); while ($hi - $lo > 1) { my $m = int(($lo + $hi) / 2); if ($a->[$m] <= $t) { $lo = $m } else { $hi = $m } }
    my $d = $a->[$hi] - $t; return $d < 384 ? 'arrival' : $d < 768 ? 'suspension' : $d < 1536 ? 'approach' : 'body'; }
sub flush {
    return unless @buf;
    my @a = sort { $a <=> $b } keys %{ $arr{$cur} || {} };
    unless (@a) { $cellStrict{'after-last-arrival'} += $_->[1] for @buf; }
    my $ft = 0; $ft += $_->[1] for @buf; $fileTicks{$cur} = $ft;
    if (!@a) { $noArrMovements++; for (@buf) { my ($s, $du, $fig) = @$_; $noArrTicks{$fig} += $du; $noArrTicks{_all} += $du;
            $cell{'after-last-arrival'} += $du; $figCell{$fig}{'after-last-arrival'} += $du; $cellStart{'after-last-arrival'} += $du; $figCellStart{$fig}{'after-last-arrival'} += $du; } @buf = (); return; }
    for (@buf) { my ($s, $du, $fig) = @$_; my $e = $s + $du;
        my ($c0) = cellAt($s, \@a); $cellStart{$c0} += $du; $figCellStart{$fig}{$c0} += $du;
        my ($cs) = cellAtStrict($s, \@a); $cellStrict{$cs} += $du;
        my $t = $s; while ($t < $e) { my ($c, $b) = cellAt($t, \@a); my $end = $b < $e ? $b : $e; $cell{$c} += $end - $t; $figCell{$fig}{$c} += $end - $t; $t = $end; } }
    @buf = ();
}
open my $fh, '<', "$R/slices.csv" or die; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; my @h = split /,/, $h; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
while (my $l = <$fh>) { chomp $l; my @f = split /,/, $l, -1;
    my ($file, $st, $du, $pitches) = @f[ $ix{File}, $ix{StartTick}, $ix{DurTicks}, $ix{Pitches} ];
    if (defined $cur && $file ne $cur) { flush() } $cur = $file; $total += $du;
    my @m = map { midi($_) } split / /, $pitches; my $L = $m[0]; for (@m) { $L = $_ if $_ < $L }
    my %iv; $iv{ ($_ - $L) % 12 } = 1 for @m; delete $iv{0}; my $fig = join ',', sort { $a <=> $b } keys %iv; $fig = '(none)' if $fig eq '';
    push @buf, [$st, $du, $fig]; }
flush();

sub pct { my ($a, $b) = @_; $b ? 100 * $a / $b : 0 }
printf "\ntotal sounding ticks=%d\n", $total;
print "== Station shares of the whole corpus, overlap-weighted (as the document) and by start tick\n";
for my $c (@CELLS) { printf "   %-20s overlap %.3f%% (%d ticks)   start-tick (d<=2q arrival) %.3f%%   start-tick (d<2q arrival) %.3f%%\n", $c, pct($cell{$c} // 0, $total), $cell{$c} // 0, pct($cellStart{$c} // 0, $total), pct($cellStrict{$c} // 0, $total); }
printf "\n== Finding 12: movements with no arrival at all: %d, holding %d ticks = %.3f%% of sounding time\n", $noArrMovements // 0, $noArrTicks{_all} // 0, pct($noArrTicks{_all} // 0, $total);
printf "   after-last-arrival INCLUDING them: %.3f%%; EXCLUDING them: %.3f%% of all time, %.3f%% of the remaining movements' time\n",
    pct($cell{'after-last-arrival'}, $total), pct($cell{'after-last-arrival'} - ($noArrTicks{_all} // 0), $total), pct($cell{'after-last-arrival'} - ($noArrTicks{_all} // 0), $total - ($noArrTicks{_all} // 0));

print "\n== Section 15.3 table recomputed: share of each station's time (overlap)\n";
for my $fig ('4,7', '3,7', '5,7', '3,10', '3,9', '4,9', '(none)') { printf "   %-7s %s\n", $fig, join('  ', map { sprintf "%s=%.2f", $_, pct($figCell{$fig}{$_} // 0, $cell{$_}) } @CELLS[0..4]); }
printf "\n== Finding 13: 3,10 suspension %.3f%% against body %.3f%% = %.1fx (on the printed 13.3 / 0.6 = %.1fx); 5,7 suspension %.3f%% against body %.3f%% = %.1fx\n",
    pct($figCell{'3,10'}{suspension}, $cell{suspension}), pct($figCell{'3,10'}{body}, $cell{body}), pct($figCell{'3,10'}{suspension}, $cell{suspension}) / pct($figCell{'3,10'}{body}, $cell{body}), 13.3 / 0.6,
    pct($figCell{'5,7'}{suspension}, $cell{suspension}), pct($figCell{'5,7'}{body}, $cell{body}), pct($figCell{'5,7'}{suspension}, $cell{suspension}) / pct($figCell{'5,7'}{body}, $cell{body});
printf "   three fifths claim: 5,7 + 3,10 = %.2f%% of the suspension cell\n", pct(($figCell{'5,7'}{suspension} // 0) + ($figCell{'3,10'}{suspension} // 0), $cell{suspension});

print "\n== sonority_census_by_station.csv against my overlap recount\n";
open my $sf, '<', "$R/sonority_census_by_station.csv" or die; my $sh = <$sf>; $sh =~ s/^\xEF\xBB\xBF//; chomp $sh; my @sh = split /,/, $sh; my %six; $six{$sh[$_]} = $_ for 0..$#sh;
my ($n, $mism, %fileCell, %fileFig) = (0, 0);
while (my $l = <$sf>) { chomp $l; my @f = csvsplit($l); my $fig = $f[$six{Figure}]; $fig = '(none)' if $fig eq '' || $fig =~ /none/; my $c = $f[$six{Station}]; my $t = $f[$six{Ticks}]; $n++;
    $fileCell{$c} += $t; $fileFig{$fig}{$c} = $t; $mism++ if $t != ($figCell{$fig}{$c} // 0); }
printf "file rows=%d tick mismatches=%d; file station totals: %s\n", $n, $mism, join(' ', map { sprintf "%s=%.3f%%", $_, pct($fileCell{$_}, $total) } sort keys %fileCell);
printf "   file: 3,10 suspension %.3f%% body %.3f%%; 5,7 suspension %.3f%%; 4,7 arrival %.3f%%; 3,9 arrival %.3f%%\n", pct($fileFig{'3,10'}{suspension}, $fileCell{suspension}), pct($fileFig{'3,10'}{body}, $fileCell{body}),
    pct($fileFig{'5,7'}{suspension}, $fileCell{suspension}), pct($fileFig{'4,7'}{arrival}, $fileCell{arrival}), pct($fileFig{'3,9'}{arrival}, $fileCell{arrival});
printf "   file: (none) in after-last-arrival ticks=%d; my no-arrival movements hold %d ticks of (none)\n", $fileFig{'(none)'}{'after-last-arrival'} // 0, $noArrTicks{'(none)'} // 0;
