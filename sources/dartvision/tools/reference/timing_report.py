"""
Auswertung der Zeitmessung der App (timing.csv einer oder mehrerer Sitzungen): Median, P90, Maximum je Schritt.

Phasen (alle Zeitpunkte relativ zu "ruhe" = Ruhe erkannt, Aufnahme ausgelöst):
  Kamera/Speichern  ruhe -> uebergeben   (Aufnahme, JPEG, Speichern von Bild und JSON)
  Warteschlange     uebergeben -> empfangen
  Dekodieren        empfangen -> dekodiert
  Erkennung         dekodiert -> erkannt  (aufgeteilt in die Erkennungsschritte)
  UI                erkannt -> angezeigt  (Protokoll, Zustand, erster Frame)
  Gesamt            ruhe -> angezeigt

Aufruf: python tools/reference/timing_report.py DartVision/<Sitzung> [weitere Sitzungen] [--out bericht.txt]
"""
import argparse, os


def read(path):
    lines = open(path, encoding='utf-8-sig').read().splitlines()
    head = lines[1].lstrip('# ').split(';')
    rows = []
    for l in lines[2:]:
        if l.strip():
            rows.append(dict(zip(head, l.split(';'))))
    return head, rows


def num(v):
    try:
        return float(v)
    except (TypeError, ValueError):
        return None


def stats(vals):
    v = sorted(x for x in vals if x is not None)
    if not v:
        return None
    med = v[len(v) // 2] if len(v) % 2 else (v[len(v) // 2 - 1] + v[len(v) // 2]) / 2
    p90 = v[min(len(v) - 1, int(round(0.9 * (len(v) - 1))))]
    return len(v), med, p90, v[-1]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('sessions', nargs='+')
    ap.add_argument('--out')
    a = ap.parse_args()
    rows, head = [], None
    for s in a.sessions:
        head, r = read(os.path.join(s, 'timing.csv'))
        rows += r
    rows = [r for r in rows if num(r.get('angezeigt_ms')) is not None or num(r.get('erkannt_ms')) is not None]
    def d(r, a_, b_):
        x, y = num(r.get(a_ + '_ms')) if a_ != 'ruhe' else 0.0, num(r.get(b_ + '_ms'))
        return None if x is None or y is None else y - x
    phases = [('Kamera/Speichern', 'ruhe', 'uebergeben'), ('Warteschlange', 'uebergeben', 'empfangen'),
              ('Dekodieren', 'empfangen', 'dekodiert'), ('Erkennung', 'dekodiert', 'erkannt'),
              ('UI', 'erkannt', 'angezeigt'), ('Gesamt (Ruhe -> Anzeige)', 'ruhe', 'angezeigt')]
    L = [f'Zeitmessung {", ".join(os.path.basename(s.rstrip("/")) for s in a.sessions)}: {len(rows)} Würfe, Angaben in ms',
         '', f'{"Phase / Schritt":34s} {"n":>4s} {"Median":>8s} {"P90":>8s} {"Max":>8s}']
    def line(name, vals):
        st = stats(vals)
        L.append(f'{name:34s} ' + ('   - ' if st is None else f'{st[0]:4d} {st[1]:8.0f} {st[2]:8.0f} {st[3]:8.0f}'))
    for name, a_, b_ in phases:
        line(name, [d(r, a_, b_) for r in rows])
    L += ['', 'Erkennungsschritte (Summe je Wurf, beide Verfahren):']
    for k in [h for h in head if h.endswith('_ms') and h[:-3] not in
              ('jpeg_da', 'gespeichert', 'uebergeben', 'empfangen', 'dekodiert', 'erkannt', 'ui_status', 'angezeigt')]:
        line('  ' + k[:-3], [num(r.get(k)) for r in rows])
    L += ['', 'Ressourcen:']
    line('  heap_mb', [num(r.get('heap_mb')) for r in rows])
    fr = [num(r.get('frames_analysed')) for r in rows]
    fr = [x for x in fr if x is not None]
    if len(fr) > 1:
        line('  Analyse-Frames zwischen Würfen', [b - a_ for a_, b in zip(fr, fr[1:])])
    text = '\n'.join(L) + '\n'
    print(text)
    if a.out:
        open(a.out, 'w', encoding='utf-8', newline='\r\n').write(text)


if __name__ == '__main__':
    main()
