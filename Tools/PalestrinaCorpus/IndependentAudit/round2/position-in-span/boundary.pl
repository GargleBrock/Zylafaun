# boundary.pl — finding 7: how does the analyzer place an event that falls exactly on a span
# boundary tick? Uses the analyzer's own Decile/Bucket columns in positional_entries.csv,
# positional_crotchet_episodes.csv and positional_suspension_preparations.csv as the oracle and
# tests four lookup conventions (A next-span, B ending-span, S binary search floor-mid,
# S2 binary search ceil-mid) against every row.
use strict; use warnings;
require "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/position-in-span/common.pl";
our ($RES, $OUT);
my $spans = load_spans();

sub predict { my ($sp, $i, $t) = @_; return ('-1', '') if $i < 0; my $s = $sp->[$i];
    my $dq = ($s->[1] - $t) / 192; return (decile($s, $t), bucket($dq)) }

sub check_file {
    my ($name, $tickcol, $label) = @_;
    my ($fh, $ix) = open_csv($name);
    my (%agree, %total, %bnd, %way, %mixed, %perarr);
    my $n = 0; my $nb = 0; my %bndtick;
    while (<$fh>) { s/\r?\n$//; my @f = split /,/; my $file = $f[$ix->{File}]; my $sp = $spans->{$file} or next;
        my $t = $f[$ix->{$tickcol}]; my ($fd, $fb) = ($f[$ix->{Decile}], $f[$ix->{Bucket}] // ''); $n++;
        for my $c (qw(A B S S2)) { my $i = $c eq 'A' ? span_A($sp, $t) : $c eq 'B' ? span_B($sp, $t) : $c eq 'S' ? span_S($sp, $t) : span_S2($sp, $t);
            my ($pd, $pb) = predict($sp, $i, $t); $total{$c}++; $agree{$c}++ if $pd eq $fd && $pb eq $fb;
            $agree{"$c-decile"}++ if $pd eq $fd; $agree{"$c-bucket"}++ if $pb eq $fb }
        # is t an interior boundary (end of span i = start of span i+1)?
        my $isb = 0; for my $i (0..$#$sp - 1) { if ($sp->[$i][1] == $t) { $isb = 1; last } }
        next unless $isb; $nb++;
        # which way did the file send it? ending span: decile 9, or below-floor span at distance 0 (bucket 0-2 with decile -1 and
        # the ending span below the floor). next span: decile 0, or below-floor next span (bucket by its length).
        my $w;
        if ($fd eq '9') { $w = 'end' } elsif ($fd eq '0') { $w = 'next' }
        elsif ($fd eq '-1') { # below-floor: decide by the bucket the two candidates would give
            my ($ie, $in) = (span_B($sp, $t), span_A($sp, $t)); my (undef, $be) = predict($sp, $ie, $t); my (undef, $bn) = predict($sp, $in, $t);
            $w = ($fb eq $be && $fb ne $bn) ? 'end' : ($fb eq $bn && $fb ne $be) ? 'next' : 'ambig' }
        else { $w = "other($fd)" }
        $way{$w}++; push @{$perarr{"$file|$t"}}, $w;
    }
    close $fh;
    print "== $label ($name, tick column $tickcol): $n rows in movements with spans, $nb at an interior boundary tick\n";
    for my $c (qw(A B S S2)) { printf "   convention %-2s reproduces decile+bucket on %6d of %6d rows (decile alone %6d, bucket alone %6d)\n", $c, $agree{$c} // 0, $total{$c}, $agree{"$c-decile"} // 0, $agree{"$c-bucket"} // 0 }
    print "   boundary rows by the file's direction: ", join(', ', map { "$_ => $way{$_}" } sort keys %way), "\n";
    my ($cons_end, $cons_next, $mix, $amb) = (0, 0, 0, 0);
    for my $k (keys %perarr) { my %h; $h{$_}++ for @{$perarr{$k}}; delete $h{ambig};
        if (keys %h == 0) { $amb++ } elsif (keys %h > 1) { $mix++ } elsif (exists $h{end}) { $cons_end++ } else { $cons_next++ } }
    printf "   distinct boundary ticks carrying such rows: %d; all rows to the ENDING span: %d; all to the NEXT span: %d; MIXED within one tick: %d; undecidable: %d\n",
        scalar(keys %perarr), $cons_end, $cons_next, $mix, $amb;
    # how many rows per boundary tick (so the 'mixed' test has teeth)
    my %sz; $sz{scalar @{$perarr{$_}}}++ for keys %perarr; print "   rows per boundary tick: ", join(', ', map { "$_ => $sz{$_}" } sort { $a <=> $b } keys %sz), "\n";
    return \%perarr;
}
my $ent = check_file('positional_entries.csv', 'Tick', 'phrase entries');
my $epi = check_file('positional_crotchet_episodes.csv', 'StartTick', 'crotchet episodes');
my $prp = check_file('positional_suspension_preparations.csv', 'DissonanceTick', 'suspension preparations (dissonance tick)');
my $prp2 = check_file('positional_suspension_preparations.csv', 'PreparationOnset', 'suspension preparations (preparation onset)');
# cross-file consistency: where an entry and an episode (or a preparation) share a boundary tick, do they agree?
my %dir; for my $src ([$ent, 'entry'], [$epi, 'episode'], [$prp, 'prep']) { my ($h, $lab) = @$src;
    for my $k (keys %$h) { my %w; $w{$_}++ for grep { $_ ne 'ambig' } @{$h->{$k}}; next unless keys %w == 1; my ($d) = keys %w; $dir{$k}{$lab} = $d } }
my ($same, $diff) = (0, 0); for my $k (keys %dir) { my %v; $v{$_}++ for values %{$dir{$k}}; next unless keys %{$dir{$k}} > 1; if (keys %v == 1) { $same++ } else { $diff++ } }
print "== boundary ticks seen in more than one file: same direction $same, different direction $diff\n";
