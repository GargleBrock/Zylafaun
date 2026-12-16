#!/usr/bin/perl
# Round-2 verifier `cadence-and-line`. Finding 11, first part: does the label
# "2-3 (cantizans below)" fit all 2,048 completed 2-3 cadences? The column
# CantizansAbove is True in 234 of them. Two tests of what the column means:
#  (1) cross-tab CantizansAbove x BassIsKernel for each Susp kind: if False always
#      goes with BassIsKernel=True, the column says "above the LOWEST voice", not
#      "above the tenorizans";
#  (2) notes.csv: at the arrival Tick and at the resolution onset, the pitch of the
#      cantizans voice against the tenorizans voice (voices by name; movements with
#      two voices of the same name are skipped), for all completed 2-3 and 7-6 rows.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub rd { my $f = shift; open my $in, '<', "$R/$f" or die; my $h = <$in>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %c; $c{$h[$_]} = $_ for 0..$#h; return ($in, \%c) }
my ($in, $c) = rd('cadences.csv');
my %x; my @rows; my %need;
while (my $l = <$in>) {
  $l =~ s/\r?\n$//; my @r = split /,/, $l, -1;
  next unless $r[$c->{Evaded}] eq 'False' && $r[$c->{Susp}] ne 'None';
  $x{"$r[$c->{Susp}]|CantizansAbove=$r[$c->{CantizansAbove}]|BassIsKernel=$r[$c->{BassIsKernel}]|BassVoice-is-cantizans=" . ($r[$c->{BassVoice}] eq $r[$c->{CantizansVoice}] ? 'yes' : 'no')}++;
  next if $r[$c->{Susp}] eq 'FourThree';
  my $units = 0; $units += (split /:/)[1] for split / /, $r[$c->{Ornament}];
  push @rows, { file => $r[$c->{File}], tick => $r[$c->{Tick}], res => $r[$c->{Tick}] - 96*$units, susp => $r[$c->{Susp}], above => $r[$c->{CantizansAbove}], cv => $r[$c->{CantizansVoice}], tv => $r[$c->{TenorizansVoice}] };
  $need{$r[$c->{File}]} = 1;
}
close $in;
print "== cross-tab (completed suspension cadences)\n"; printf "  %6d  %s\n", $x{$_}, $_ for sort keys %x;

# notes.csv: collect the notes of the needed files' voices (name -> list), and count duplicate names
my ($nin, $nc) = rd('notes.csv');
my %notes; my %ranksOfName;
while (my $l = <$nin>) {
  $l =~ s/\r?\n$//; my @r = split /,/, $l, -1;
  my $f = $r[$nc->{File}]; next unless $need{$f};
  my ($v,$rank,$on,$dur,$p) = @r[$nc->{Voice},$nc->{Rank},$nc->{OnTick},$nc->{DurTicks},$nc->{Pitch}];
  $ranksOfName{$f}{$v}{$rank} = 1;
  push @{$notes{$f}{$v}}, [$on, $on+$dur, $p];
}
close $nin;
sub sounding { my ($f,$v,$t) = @_; my @p = map { $_->[2] } grep { $_->[0] <= $t && $_->[1] > $t } @{$notes{$f}{$v} || []}; return @p }
my %res; my $skipped = 0;
for my $r (@rows) {
  if (keys %{$ranksOfName{$r->{file}}{$r->{cv}} || {}} != 1 || keys %{$ranksOfName{$r->{file}}{$r->{tv}} || {}} != 1) { $skipped++; next }
  my ($cp) = sounding($r->{file}, $r->{cv}, $r->{res} - 1);    # just before the resolution = during the dissonance
  my ($tp) = sounding($r->{file}, $r->{tv}, $r->{res} - 1);
  my ($ca) = sounding($r->{file}, $r->{cv}, $r->{tick});
  my ($ta) = sounding($r->{file}, $r->{tv}, $r->{tick});
  my $dis = (defined $cp && defined $tp) ? ($cp > $tp ? 'cantizans above' : $cp < $tp ? 'cantizans below' : 'unison') : 'unknown';
  my $arr = (defined $ca && defined $ta) ? ($ca > $ta ? 'cantizans above' : $ca < $ta ? 'cantizans below' : 'unison') : 'unknown';
  $res{"$r->{susp}|column=$r->{above}|at dissonance: $dis|at arrival: $arr"}++;
}
print "\n== notes.csv: cantizans vs tenorizans pitch (rows with uniquely named kernel voices; $skipped rows skipped for duplicate names)\n";
printf "  %6d  %s\n", $res{$_}, $_ for sort keys %res;
