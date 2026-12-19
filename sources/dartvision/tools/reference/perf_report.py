"""
Auswertung der Leistungsmessung der App (perf_events.csv, perf_samples.csv) je Sitzung: App-Start, Kalibrierdauer,
CPU, Speicher, Temperatur und UI-Reaktion, dazu Vergleich erstes/letztes Drittel (Erwärmung, Speicherwachstum).
Zeiten je Wurf: timing_report.py.

Aufruf: python tools/reference/perf_report.py DartVision/<Sitzung> [weitere Sitzungen] [--out bericht.txt]
"""
import argparse, os
from statistics import median

SAMPLE_COLUMNS = [
    ('cpu_prozent', 'CPU (% eines Kerns)'), ('analyse_fps', 'Analyse-Frames/s'), ('java_heap_mb', 'Java-Speicher MB'),
    ('native_heap_mb', 'Nativer Speicher MB'), ('pss_mb', 'Gesamtspeicher MB (PSS)'), ('thermal_status', 'Drosselung 0-6'),
    ('thermal_headroom', 'Thermik (1,0 = Drosselung)'), ('akku_grad', 'Akku Grad C'), ('akku_prozent', 'Akku %'),
    ('ui_median_ms', 'UI-Wartezeit Median ms'), ('ui_p95_ms', 'UI-Wartezeit P95 ms'), ('ui_max_ms', 'UI-Wartezeit Max ms'),
    ('frame_median_ms', 'UI-Frame Median ms'), ('frame_p95_ms', 'UI-Frame P95 ms'), ('frame_max_ms', 'UI-Frame Max ms'),
]


def read(path):
    if not os.path.exists(path):
        return []
    lines = open(path, encoding='utf-8-sig').read().splitlines()
    if len(lines) < 2:
        return []  # leer: App wurde beim Schreiben beendet
    head = lines[1].lstrip('# ').split(';')
    return [dict(zip(head, l.split(';'))) for l in lines[2:] if l.strip()]


def num(v):
    try:
        return float(v)
    except (TypeError, ValueError):
        return None


def values(rows, key):
    return [x for x in (num(r.get(key)) for r in rows) if x is not None]


def fmt(v):
    return '-' if v is None else f'{v:.1f}'


def report(session):
    events = read(os.path.join(session, 'perf_events.csv'))
    samples = read(os.path.join(session, 'perf_samples.csv'))
    out = [f'=== {os.path.basename(os.path.normpath(session))} ===']
    if not events:
        return out + ['Keine Leistungsmessung vorhanden (perf_events.csv fehlt oder ist leer).', '']
    for e in events:
        if e['kategorie'] == 'info':
            out.append(f'{e["name"]:12s} {e["wert"]}')
    out += ['', 'App-Start (ms)']
    for e in events:
        if e['kategorie'] == 'start':
            out.append(f'  {e["name"]:28s} {e["wert"]:>8s}  {e["hinweis"]}')
    out += ['', 'Kalibrierung (ms, nach Ergebnis)']
    groups = {}
    for e in events:
        if e['kategorie'] == 'kalibrierung' and num(e['wert']) is not None:
            groups.setdefault((e['hinweis'], e['name']), []).append(num(e['wert']))
    for (result, name), v in groups.items():
        out.append(f'  {result[:40]:40s} {name:12s} n={len(v):<3d} Median {median(v):7.0f}  Max {max(v):7.0f}')

    # Hintergrund getrennt: dort laufen weder Kamera noch Anzeige
    front = [r for r in samples if r.get('vordergrund') == '1']
    back = [r for r in samples if r.get('vordergrund') == '0']
    if front:
        k = max(1, len(front) // 3)
        minutes = sum(values(front, 'intervall_s')) / 60
        out += ['', f'Systemwerte im Vordergrund: {len(front)} Messpunkte, {minutes:.1f} min',
                f'  {"":28s} {"Median":>8s} {"Min":>8s} {"Max":>8s} {"1. Drittel":>11s} {"3. Drittel":>11s}']
        for key, label in SAMPLE_COLUMNS:
            v = values(front, key)
            if not v:
                continue
            a, b = values(front[:k], key), values(front[-k:], key)
            out.append(f'  {label:28s} {fmt(median(v)):>8s} {fmt(min(v)):>8s} {fmt(max(v)):>8s} '
                       f'{fmt(median(a) if a else None):>11s} {fmt(median(b) if b else None):>11s}')
        frames, late = sum(values(front, 'frames')), sum(values(front, 'frames_spaet'))
        if frames:
            out.append(f'  Verspätete UI-Frames: {late:.0f} von {frames:.0f} ({100 * late / frames:.1f} %)')
        if any(r.get('laedt') == '1' for r in front):
            out.append('  Hinweis: Gerät wurde zeitweise geladen (beeinflusst Temperatur und Akkustand).')
    if back:
        out.append(f'  Im Hintergrund: {len(back)} Messpunkte, CPU Median {fmt(median(values(back, "cpu_prozent")))} %')
    return out + ['']


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('sessions', nargs='+')
    ap.add_argument('--out')
    a = ap.parse_args()
    text = '\n'.join(l for s in a.sessions for l in report(s)) + '\n'
    print(text)
    if a.out:
        open(a.out, 'w', encoding='utf-8', newline='\r\n').write(text)


if __name__ == '__main__':
    main()
