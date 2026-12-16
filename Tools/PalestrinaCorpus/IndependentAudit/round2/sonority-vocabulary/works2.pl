#!/usr/bin/perl
# Round-2 verifier `sonority-vocabulary`. Finding 9, second look: outer_motion_events.csv carries a Mass column. Does it cover the corpus,
# and does it reproduce the "works" column of the section 15.6 by-mode table (53 / 56 / 54 / 25 / 28 / 16 / 3)?
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my %files; { open my $fh, '<', "$R/slices.csv" or die; <$fh>; while (my $l = <$fh>) { my ($f) = split /,/, $l, 2; $files{$f} = 1 } }
my %mode; { open my $fh, '<', "$R/skeleton_entries.csv" or die; <$fh>; while (my $l = <$fh>) { my @f = split /,/, $l; $mode{$f[0]} = $f[1] } }
my (%mass, %massVals, $rows, %conflict);
{ open my $fh, '<', "$R/outer_motion_events.csv" or die; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
  die "no Mass column" unless defined $ix{Mass};
  while (my $l = <$fh>) { $l =~ s/\r?\n$//; my @f; push @f, defined $1 ? $1 : $2 while $l =~ /\G(?:"([^"]*)"|([^,]*))(?:,|$)/g; $rows++; my ($file, $m) = ($f[$ix{File}], $f[$ix{Mass}]);
      if (exists $mass{$file} && $mass{$file} ne $m) { $conflict{$file}++ } $mass{$file} = $m; $massVals{$m}++; } }
printf "outer_motion_events.csv rows=%d; movements with a Mass value=%d; movements with conflicting values=%d; distinct Mass values=%d\n", $rows, scalar keys %mass, scalar keys %conflict, scalar keys %massVals;
my @sample = (sort keys %massVals)[0..9]; print "   sample Mass values: ", join(' | ', @sample), "\n";
my @missing = grep { !exists $mass{$_} } sort keys %files; printf "   movements in slices.csv without a Mass: %d %s\n", scalar @missing, @missing <= 6 ? "(@missing)" : '';
my @extra = grep { !exists $files{$_} } sort keys %mass; printf "   Mass-bearing files not in slices.csv: %d\n", scalar @extra;
my (%works, %movs);
for my $f (keys %files) { my $md = $mode{$f} // 'none'; $movs{$md}++; next unless exists $mass{$f}; $works{$md}{ $mass{$f} }++; }
print "\n== by-mode: movements and distinct Mass values (document: Dorian 360/53, Mixolydian 346/56, Aeolian 223/54, Lydian 174/25, Ionian 94/28, Phrygian 117/16, unclassified 4/3)\n";
for my $md (qw(Dorian Mixolydian Aeolian Lydian Ionian Phrygian unclassified unknown)) { printf "   %-12s movements=%d works=%d\n", $md, $movs{$md} // 0, scalar keys %{ $works{$md} || {} }; }
print "   unclassified movements and their Mass: ", join('; ', map { "$_ -> " . ($mass{$_} // '?') } grep { ($mode{$_} // '') eq 'unclassified' } sort keys %files), "\n";
print "   the motet: ", join('; ', map { "$_ -> " . ($mass{$_} // '(no Mass row)') } grep { !/\.krn$/ } sort keys %files), "\n";
# how the file-name number relates to the Mass: does one Mass span several numbers, or one number several Masses?
my (%numToMass, %massToNum);
for my $f (keys %mass) { my ($num) = $f =~ /_(\d+)(?:_[a-z]|_I{1,2})?\.krn$/; next unless defined $num; $numToMass{$num}{ $mass{$f} }++; $massToNum{ $mass{$f} }{$num}++; }
printf "   file-name numbers mapping to more than one Mass: %d of %d; Masses spanning more than one number: %d of %d\n",
    scalar(grep { keys %{ $numToMass{$_} } > 1 } keys %numToMass), scalar keys %numToMass, scalar(grep { keys %{ $massToNum{$_} } > 1 } keys %massToNum), scalar keys %massToNum;
