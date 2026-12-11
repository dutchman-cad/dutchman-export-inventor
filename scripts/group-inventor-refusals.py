"""Group first active refusals in the private r6 part exports; print no geometry."""
import collections
import json
from pathlib import Path
import sys

handled = {'FlangeFeature', 'ContourFlangeFeature', 'RectangularPatternFeature',
           'CircularPatternFeature', 'CoilFeature', 'SweepFeature', 'CornerRoundFeature',
           'SplitFeature', 'ShellFeature'}
counts = collections.Counter()
excluded = collections.Counter()
models = sorted(Path(sys.argv[1]).glob('*.model.json'))
for path in models:
    for item in json.loads(path.read_text()).get('timeline', []):
        if item.get('kind') != 'unsupported' or item.get('suppressed'):
            continue
        kind = item.get('source_type', item.get('fusion_type', 'Unknown'))
        reason = item.get('reason', '')
        # Classify the original first refusal, never advance to a later feature.
        if (kind in handled or 'kToExtent' in reason or
                'two-sided extrusion' in reason or 'extrude_single_body_multiple_regions' in reason):
            excluded[kind] += 1
        else:
            counts[(kind, reason)] += 1
        break
print('part models:', len(models))
print('excluded first refusals:', sum(excluded.values()))
for (kind, reason), count in counts.most_common():
    print(f'{count}\t{kind}\t{reason}')
