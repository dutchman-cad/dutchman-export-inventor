# Flange direction investigation

## Evidence and cause

The supplied invexp-full4 summary contains 28 detailed rows whose first refusal
is flange direction unavailable. HeightExtent, HeightExtent.Type,
HeightExtent.Distance.Value, FlangeAngle and BendPosition were readable.
HeightExtent.Direction was unavailable and Edges returned null. The failure
therefore does not establish that Inventor lacks direction information: the
exporter was probing members without a verified Inventor 2016 direction API.

The current extractor probes HeightExtent.Direction, HeightExtentDirection,
FlangeDirection and Direction and interprets a PartFeatureExtentDirectionEnum.
That enum interpretation also needs verification against the actual source
member before adding a different property spelling or a Boolean side flag.

## Blocker and remaining fix

No direction mapping was changed. Direct reflection of the Inventor 2016
interop on XPS via win-run failed in the sandbox with
PermissionError: [Errno 1] Operation not permitted. A read-only metadata probe
was submitted through buildq as job 1796971897.794317-d4974051; it remained queued
during this investigation. Its script is .lane/flange-metadata.sh.

The necessary next step is to inspect FlangeDefinition's real interop members
and getter signatures, including indexed arguments, then read the verified
direction/side member and test both signs and unreadable/unknown values.
No new Inventor calls were compile-checked. Neither the existing extractor nor
a new mapping was compiled against the 2016 interop in this lane. There is no
local dotnet, mono or mcs executable available.

## Rows to revalidate

S02a, S02b, S02c, S02d, S02h, S02i,
S03a, S03b, S03c, S03d, S03e, S03f,
S04a, S04b, S04c, S04d, S04e, S04f, S04g,
S05a, S06a, S06b, S06c, S06d, S11a, S11b, S12a, S14a.

A verified direction fix should remove that specific refusal from these rows.
A mass-properties pass cannot yet be promised: datum, relief, attachment-edge
and edge-override checks follow direction, and this evidence already shows a
null Edges member.

## Validation and scope

git diff --check passed before this note was written. No cargo commands,
builds or tests were run. Code and regression tests remain blocked on the
source API verification. Shared Fusion-compatible files were not changed.
