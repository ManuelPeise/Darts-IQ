"""
Vergleicht die Ausgabe von ParityRunner.kt mit detections.json aus detect_reference.py.
Aufruf: python compare.py <kotlin.tsv> <detections.json>
"""
import csv, json, math, sys

kt = {r['image']: r for r in csv.DictReader(open(sys.argv[1], encoding='utf-8'), delimiter='\t')}
py = {r['image']: r for r in json.load(open(sys.argv[2], encoding='utf-8'))['results']}
n = same_field = same_status = same_choices = 0
dist = []
for img, p in py.items():
    k = kt.get(img)
    if k is None:
        print(f'{img}: fehlt in Kotlin'); continue
    n += 1
    if not p.get('detected'):
        ok = k['field'] == '-'
        print(f'{img}: Python kein Dart, Kotlin {k["field"]}' if not ok else '', end='\n' if not ok else '')
        same_field += ok; same_status += ok; same_choices += ok
        continue
    sf = k['field'] == p['field']
    ss = k['status'] == p['status']
    sc = set(k['choices'].split('/')) == set(p['choices'])
    d = math.hypot(float(k['tip_x']) - p['tip_px'][0], float(k['tip_y']) - p['tip_px'][1]) if k['tip_x'] else 999
    dist.append(d)
    same_field += sf; same_status += ss; same_choices += sc
    if not (sf and ss and sc) or d > 0.5:
        print(f"{img}: Python {p['field']} {p['status']} {'/'.join(p['choices'])} | Kotlin {k['field']} {k['status']} {k['choices']} | Spitze {d:.2f} px")
dist.sort()
ms = sorted(int(r['ms']) for r in kt.values())
print(f'Würfe {n}: gleiches Feld {same_field}, gleicher Status {same_status}, gleiche Auswahl {same_choices}')
if dist:
    print(f'Abstand der Spitzen: Median {dist[len(dist)//2]:.2f} px, Maximum {dist[-1]:.2f} px, über 0,5 px: {sum(d > 0.5 for d in dist)}')
print(f'Zeit je Wurf (PC, ganzes Bild): Median {ms[len(ms)//2]} ms')
