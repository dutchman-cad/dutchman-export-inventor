#!/usr/bin/env python3
import json,pathlib,subprocess,collections,argparse
p = argparse.ArgumentParser(description="Replay non-sheet-metal mass mismatches; identify omitted features (not intermediate geometric divergence).")
p.add_argument("fixtures", type=pathlib.Path)
p.add_argument("cli", type=pathlib.Path)
p.add_argument("output", type=pathlib.Path)
args = p.parse_args()
base=args.fixtures
out=args.output;out.mkdir(parents=True,exist_ok=True)
cli=args.cli
groups=collections.defaultdict(list);records=[]
for line in (base/'summary.txt').read_text().splitlines():
 if '\tmismatch\tmass properties differ' not in line or line[0] in 'AS':continue
 ident=line.split('\t')[0];m=json.loads((base/f'{ident}.model.json').read_text());script=base/f'{ident}.solidcraft.json'
 unsupported=[(i,t) for i,t in enumerate(m['timeline']) if t['kind']=='unsupported' and not t.get('suppressed')]
 if not unsupported:
  raise ValueError(f'{ident}: no omitted feature; intermediate source mass checkpoints required')
 i,t=unsupported[0];reason=t.get('reason','');kind=t.get('source_type',t.get('fusion_type','unknown'))
 groups[(kind,reason.split(':')[0])].append((ident,i,t['name'],reason))
 target=out/f'{ident}.eval.json'
 p=subprocess.run([str(cli),'eval',str(script),'--json-out',str(target),'--quiet'],capture_output=True,text=True,timeout=120)
 actual=json.loads(target.read_text()) if target.exists() else {}
 records.append(dict(row=ident,expected=m['bodies'],actual=actual,exit=p.returncode,first_omitted_timeline_index=i,feature=t['name'],reason=reason,stderr=p.stderr[:1000]))
(out/'measurements.json').write_text(json.dumps(records,indent=2))
lines=['# Non-sheet-metal full17 mass mismatches','',f'{len(records)} rows. Released CLI 0.60.1 replay; private inputs and measurements remain in `.lane/mass`.','', 'Every scoped row contains an active unsupported feature. The table identifies the first omitted timeline item, not a measured first divergent command. Omitted items have no emitted command. Final-only mass records cannot establish intermediate expected volumes; binary search against final volume would falsely identify valid earlier features and is not sound for cuts or joins. No per-feature Inventor mass checkpoints are supplied.','', '| Cluster | Rows | First omitted feature (zero-based timeline index) | What differs |','|---|---|---|---|']
for (kind,shape),rows in sorted(groups.items(),key=lambda x:-len(x[1])):
 lines.append('| '+kind+': '+shape+' | '+', '.join(r[0] for r in rows)+' | '+', '.join(f'{r[0]}: {r[2]} [{r[1]}]' for r in rows)+' | '+rows[0][3].replace('|','/')+' |')
lines+=['','The largest clusters are already explicitly unmapped: axial coil section semantics, joined feature mirror behavior, and loft tangent-face options. This change does not claim to repair these geometry mappings. New Inventor models request complete timeline emission: any active translation failure now stops emission with its feature name and reason. Suppressed features remain allowed. Older neutral models retain their partial-emission contract.','', 'Blocked investigation: exact intermediate divergence needs per-feature source measurements. Synthetic kernel reproductions and geometry mapping fixes remain outstanding; existing warnings alone do not prove a kernel defect. C# compilation requires the Windows builder.']
(out/'report.md').write_text('\n'.join(lines)+'\n')
print(f'{len(records)} rows, {len(groups)} clusters; replay exits',collections.Counter(r['exit'] for r in records))
