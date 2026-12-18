"""
Vergleich der Erkennungskette auf festen Prüfsätzen (Schritt A der Optimierung, 17.12.2026).

Misst die ganze Kette (Dart finden -> Spitze -> Drähte -> Feld/Status) gegen die CVAT-Markierungen und speichert
je Wurf eine Zeile, damit zwei Varianten Wurf für Wurf (gepaart) verglichen werden können. Ändert nichts an der
Erkennung: verwendet die Funktionen aus detect_reference.py unverändert.

Aufrufe (aus sources/dartvision):
  python tools/compare_pipeline.py run --name basis --model tools/ml/models/tip_net_20261217-1416.onnx
  python tools/compare_pipeline.py run --name klassisch --classic
  python tools/compare_pipeline.py diff basis kandidat

Ergebnisse: prev/compare/<name>/throws.csv (je Wurf), summary.json (Kennzahlen + Konfiguration), report.txt.

Prüfsätze: nur Würfe, die laut tools/groundtruth/sessions.csv als "test" festgelegt sind (bei 20261215-161338 nur
der linke Testteil ab img_0096). Ein Modell, dessen Trainingsprotokoll eine Prüfsitzung nennt, wird abgelehnt.

WICHTIG – was gemessen wird: Markierung und Erkennung werden über DIESELBE Kalibrierung in mm umgerechnet. Ein
Kalibrierfehler hebt sich daher auf; gemessen wird die Lokalisierung im Bild (in mm ausgedrückt), nicht die
Gesamtgenauigkeit der Messkette. Diese braucht unabhängige Referenzpunkte (eigener Schritt). Ebenso begrenzt die
Genauigkeit der CVAT-Markierungen, wie klein ein messbarer Fehler sein kann.

Fehlerzerlegung (mm auf der Scheibe, Fehler = erkannt - markiert):
  x/y        Scheibenachsen (x rechts, y oben)
  entlang    entlang der Dartachse, positiv = erkannte Spitze liegt zum Dartkörper hin (zu kurz)
  quer       senkrecht zur Dartachse
"""
import argparse, csv, glob, hashlib, json, math, os, subprocess, sys, time

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
sys.path.insert(0, HERE)
import calibrate_reference as cal  # noqa: E402
import detect_reference as dr  # noqa: E402

sys.path.insert(0, os.path.join(HERE, 'reference'))
_CURRENT = {}   # Kalibrierung des gerade ausgewerteten Bildes (für zuschaltbare Zusatzschritte)


def enable_tip_offset(radius_mm):
    """Zusatzschritt Spitzenversatz (tools/reference/tip_offset.py) hinter das Spitzen-Modell hängen.
    detect_reference.py bleibt unverändert; die Modellspitze wird als tip_model mitgeführt."""
    import tip_offset
    original = dr.apply_model

    def wrapped(det, after):
        det = original(det, after)
        if det is None or 'model_conf' not in det:
            return det
        r = tip_offset.correct(_CURRENT['board'], det['tip'], det['axis'], radius_mm)
        det = dict(det)
        det.update(tip_model=np.asarray(det['tip'], float), tip=r['tip_img'], tip_offset_mm=r['offset_mm'],
                   tilt_deg=r['tilt_deg'])
        return det
    dr.apply_model = wrapped

VERSION = 1
GT_DIR = os.path.join(HERE, 'groundtruth')
SESSIONS_CSV = os.path.join(GT_DIR, 'sessions.csv')
DATA_DIR = os.path.join(ROOT, 'DartVision')
OUT_DIR = os.path.join(ROOT, 'prev', 'compare')

# Prüfsätze mit Teilbereich (Sitzung -> (erstes, letztes Bild, Seite)); Seite None = aus sessions.csv
TEST_RANGES = {'20261215-161338': ('img_0096.jpg', None, 'links'),
               # 18.12.: blanke Spitzen, Testteil vor der Annotation festgelegt
               '20261218-155647': ('img_0100.jpg', None, 'rechts'),
               '20261218-162637': ('img_0075.jpg', None, 'links')}
# mm: ab diesem Fehler gilt eine Spitze als falsch lokalisiert
WRONG_MM = 3.0


# ---------------------------------------------------------------- Prüfsätze

def test_sessions():
    """Sitzungen mit Zweck "test" (bzw. "training/test" mit festem Testteil) aus sessions.csv."""
    out = []
    with open(SESSIONS_CSV, encoding='utf-8') as f:
        for line in f:
            if not line.strip() or line.startswith('#') or line.startswith('('):
                continue
            s, side, purpose = (line.rstrip('\r\n').split(';') + ['', '', ''])[:3]
            if purpose == 'test':
                out.append((s, None, None, side))
            elif s in TEST_RANGES:
                first, last, side_ = TEST_RANGES[s]
                out.append((s, first, last, side_))
    return out


def model_training_sessions(model_path):
    """Sitzungen aus dem Trainingsprotokoll (<modell>.log), leer wenn unbekannt."""
    log = os.path.splitext(model_path)[0] + '.log'
    if not os.path.exists(log):
        return None
    raw = open(log, 'rb').read()
    text = raw.decode('utf-16') if raw[:2] in (b'\xff\xfe', b'\xfe\xff') else raw.decode('utf-8', 'replace')
    for line in text.splitlines():
        if 'Training:' in line and ' aus ' in line:
            part = line.split(' aus ', 1)[1].split('|')[0]
            return [p.strip() for p in part.split(',') if p.strip()]
    return []


def check_leak(model_path, sessions):
    """Bricht ab, wenn das Modell auf einer Prüfsitzung (bzw. deren Testteil) trainiert wurde."""
    trained = model_training_sessions(model_path)
    if trained is None:
        print(f'WARNUNG: kein Trainingsprotokoll zu {os.path.basename(model_path)} – Datenleck nicht prüfbar')
        return
    for s, first, _, _ in sessions:
        for t in trained:
            # Ganze Sitzung im Training, oder Teil, der den Testbereich berührt
            if t == s and first:
                # Protokoll nennt nur den Sitzungsnamen, nicht den Bildbereich (geteilte Sitzung): nicht entscheidbar
                print(f'HINWEIS: {os.path.basename(model_path)} nennt {s} im Training. Die Sitzung ist geteilt; '
                      f'sicherstellen, dass nur der Teil vor {first} trainiert wurde (tools/ml/data/{s}_img_…npz).')
                continue
            if t == s:
                sys.exit(f'Datenleck: {os.path.basename(model_path)} wurde mit der Prüfsitzung {s} trainiert.')
            if t.startswith(s + '_') and first:
                last_trained = t.rsplit('-', 1)[-1] + '.jpg'
                if last_trained >= first:
                    sys.exit(f'Datenleck: Trainingsteil {t} überschneidet den Testteil ab {first}.')


# ---------------------------------------------------------------- Kalibrierung je Bild (wie detect_reference.main)

class SessionBoards:
    def __init__(self, session_dir):
        self.dir = session_dir
        self.calibs = sorted(glob.glob(os.path.join(session_dir, 'calib_*.jpg')))
        if not self.calibs:
            raise RuntimeError(f'{session_dir}: kein Kalibrierfoto')
        self.cache = {}
        img = dr.load(self.calibs[-1])
        self.h, self.w = img.shape[:2]

    @staticmethod
    def _zoom(path):
        m = path[:-4] + '.json'
        return float(json.load(open(m, encoding='utf-8')).get('zoomRatio', 1.0)) if os.path.exists(m) else 1.0

    @staticmethod
    def _idx(path):
        return int(os.path.basename(path).split('_')[1].split('.')[0])

    def _board(self, path):
        if path not in self.cache:
            try:
                _, _, _, _, _, cr = cal.calibrate(path)
                from PIL import Image
                f35 = float(Image.open(path).getexif().get_ifd(0x8769).get(41989) or 23)
                f35 = max(f35, 23.0 * self._zoom(path))
                bd = dr.Board(cr, self.w, self.h, f35)
                self.cache[path] = (bd, bd.board_mask(self.w, self.h), cr, os.path.basename(path))
            except Exception as e:  # noqa: BLE001
                print(f'  {os.path.basename(path)}: Kalibrierung fehlgeschlagen ({e})')
                self.cache[path] = None
        return self.cache[path]

    def for_image(self, name):
        """Letztes Kalibrierfoto vor dem Bild mit gleichem Zoom; sonst das letzte der Sitzung."""
        ip = os.path.join(self.dir, name)
        z, i = self._zoom(ip), self._idx(ip)
        for cp in reversed(self.calibs):
            if self._idx(cp) <= i and abs(self._zoom(cp) - z) < 0.02:
                r = self._board(cp)
                if r is not None:
                    return r
        return self._board(self.calibs[-1])


# ---------------------------------------------------------------- Punkte

def points(label):
    if not label or label in ('Miss', 'empty'):
        return 0
    if label == 'DB':
        return 50
    if label == 'SB':
        return 25
    mult = {'S': 1, 'D': 2, 'T': 3}.get(label[0])
    return mult * int(label[1:]) if mult else 0


# ---------------------------------------------------------------- Lauf

def run(a):
    sessions = test_sessions()
    if a.sessions:
        sessions = [s for s in sessions if s[0] in a.sessions]
    if a.classic:
        dr.TIP_MODEL = None
        model_info = dict(kind='klassisch')
    else:
        import onnxruntime as ort
        check_leak(a.model, sessions)
        dr.TIP_MODEL = ort.InferenceSession(a.model, providers=['CPUExecutionProvider'])
        model_info = dict(kind='modell', file=os.path.basename(a.model),
                          sha256=hashlib.sha256(open(a.model, 'rb').read()).hexdigest(),
                          trained_on=model_training_sessions(a.model))
        if a.tip_radius:
            enable_tip_offset(a.tip_radius)
            model_info['tip_offset_radius_mm'] = a.tip_radius

    out = os.path.join(OUT_DIR, a.name)
    os.makedirs(out, exist_ok=True)
    rows = []
    t_start = time.time()
    # Fortsetzen: bereits gemessene Würfe stehen in partial.jsonl (je Zeile ein Wurf)
    partial = os.path.join(out, 'partial.jsonl')
    done = {}
    if a.resume and os.path.exists(partial):
        for line in open(partial, encoding='utf-8'):
            r = json.loads(line)
            done[(r['session'], r['image'])] = r
        print(f'Fortsetzen: {len(done)} Würfe bereits gemessen')
    elif os.path.exists(partial):
        os.remove(partial)
    pf = open(partial, 'a', encoding='utf-8')
    stopped = False
    for s, first, last, side in sessions:
        sdir = os.path.join(DATA_DIR, s)
        gt_path = os.path.join(GT_DIR, f'{s}_tips.csv')
        if not os.path.isdir(sdir) or not os.path.exists(gt_path):
            print(f'{s}: Bilder oder Markierungen fehlen, übersprungen')
            continue
        gt_all = dr.read_ground_truth(gt_path)
        last_empty, cur = {}, None
        for r in gt_all:
            if r['field'] == 'empty':
                cur = r['image']
            last_empty[r['image']] = cur
        throws = [r for r in gt_all if r['reference'] and (not first or r['image'] >= first)
                  and (not last or r['image'] <= last)]
        boards = SessionBoards(sdir)
        print(f'{s} ({side}): {len(throws)} Würfe', flush=True)
        imgs = {}

        def img(name):
            if name not in imgs:
                if len(imgs) > 4:
                    imgs.pop(next(iter(imgs)))
                imgs[name] = dr.load(os.path.join(sdir, name))
            return imgs[name]

        for t in throws:
            if (s, t['image']) in done:
                rows.append(done[(s, t['image'])])
                continue
            if a.budget and time.time() - t_start > a.budget:
                stopped = True
                break
            row = dict(session=s, side=side, image=t['image'], expected=t['field'],
                       visibility=t.get('visibility', ''), dart_set=t['dart'])
            rows.append(row)
            if t['field'] in ('occluded', 'unknown'):
                row['outcome'] = 'nicht_bewertbar'
                save(pf, row)
                continue
            board, mask, cres, calib_name = boards.for_image(t['image'])
            before, after = img(t['reference']), img(t['image'])
            en = last_empty.get(t['image'])
            empty = img(en) if en and en != t['reference'] else None
            gray = dr.cv2.cvtColor(before, dr.cv2.COLOR_BGR2GRAY).astype(np.float32)
            _CURRENT['board'] = board
            det, c = dr.detect_and_classify(board, before, after, mask, empty, gray)
            row.update(calib=calib_name, calib_rings_rms=cres['rings']['rms'], calib_wires_rms=cres['wires']['rms'])
            if det is None:
                row['outcome'] = 'uebersehen'
                print(f"  {t['image']}: kein Dart gefunden (soll {t['field']})")
                save(pf, row)
                continue
            tip = np.asarray(det['tip'], float)
            u = np.asarray(det['axis'], float)
            row.update(outcome='erkannt', field=c['field'], status=c['status'], boundary_mm=c['boundary_mm'],
                       choices='/'.join(c['choices']), field_ok=c['field'] == t['field'],
                       in_choices=t['field'] in c['choices'],
                       points_det=points(c['field']), points_gt=points(t['field']),
                       tip_x=tip[0], tip_y=tip[1], board_x=c['board_mm'][0], board_y=c['board_mm'][1],
                       model_conf=det.get('model_conf'), along_barrel_mm=det.get('along_mm'),
                       px_per_mm=det.get('px_per_mm') or (det['max_extension'] / dr.MAX_TIP_MM if det.get('max_extension') else None),
                       notes=' | '.join(c['notes']))
            if det.get('tip_model') is not None:
                tm = det['tip_model']
                row.update(tip_model_x=float(tm[0]), tip_model_y=float(tm[1]),
                           offset_mm=det.get('tip_offset_mm'), tilt_deg=det.get('tilt_deg'))
            if 'tip_mm' in t:
                gt_mm = np.asarray(t['tip_mm'], float)
                # Gemessen wird die Position NACH der Drahtkorrektur (das, was als Koordinate ausgegeben würde)
                det_mm = np.asarray(c['board_mm'], float)
                raw_mm = np.asarray(board.to_board(tip), float)
                err = det_mm - gt_mm
                b0 = raw_mm
                b1 = np.asarray(board.to_board(tip + u * 20.0), float)
                along_dir = (b1 - b0) / max(np.linalg.norm(b1 - b0), 1e-9)
                cross_dir = np.array([-along_dir[1], along_dir[0]])
                row.update(gt_x=gt_mm[0], gt_y=gt_mm[1], err_mm=float(np.linalg.norm(err)),
                           err_raw_mm=float(np.linalg.norm(raw_mm - gt_mm)),
                           err_x=float(err[0]), err_y=float(err[1]),
                           err_along=float(err @ along_dir), err_cross=float(err @ cross_dir),
                           err_px=float(np.linalg.norm(tip - np.asarray(t['tip_px'], float))),
                           field_from_gt_tip=board.field(gt_mm))
            flag = ''
            if row.get('err_mm', 0) > WRONG_MM:
                flag = '  <-- falsch lokalisiert' + (' (BESTÄTIGT!)' if c['status'] == 'BESTÄTIGT' else '')
            if not row['field_ok']:
                flag += '  <-- falsches Feld' + (' (BESTÄTIGT!)' if c['status'] == 'BESTÄTIGT' else '')
            print(f"  {t['image']}: {c['field']:4s} soll {t['field']:4s} {c['status']:9s}"
                  + (f" Fehler {row['err_mm']:5.2f} mm" if 'err_mm' in row else '') + flag, flush=True)
            save(pf, row)
        if stopped:
            break

    pf.close()
    if stopped:
        print(f'Zeitbudget erreicht nach {len(rows)} Würfen – mit --resume erneut aufrufen, um fortzusetzen.')
        return

    write_rows(os.path.join(out, 'throws.csv'), rows)
    summary = dict(version=VERSION, name=a.name, created=time.strftime('%Y-%m-%d %H:%M:%S'), model=model_info,
                   git=git_rev(), params=detection_params(), wrong_mm=WRONG_MM,
                   sessions=[dict(session=s, first=f, last=l, side=sd) for s, f, l, sd in sessions],
                   runtime_s=round(time.time() - t_start, 1), metrics=metrics_by_group(rows))
    json.dump(summary, open(os.path.join(out, 'summary.json'), 'w', encoding='utf-8'), indent=2, ensure_ascii=False,
              default=float)
    report = format_report(summary)
    open(os.path.join(out, 'report.txt'), 'w', encoding='utf-8', newline='\r\n').write(report)
    print('\n' + report)


def save(f, row):
    f.write(json.dumps({k: (bool(v) if isinstance(v, np.bool_) else float(v) if isinstance(v, np.floating) else v)
                        for k, v in row.items()}, ensure_ascii=False) + '\n')
    f.flush()


def detection_params():
    return {k: getattr(dr, k) for k in dir(dr) if k.isupper() and isinstance(getattr(dr, k), (int, float, bool, str))}


def git_rev():
    try:
        rev = subprocess.run(['git', 'rev-parse', '--short', 'HEAD'], cwd=ROOT, capture_output=True, text=True).stdout.strip()
        dirty = subprocess.run(['git', 'status', '--porcelain', '--', 'tools', 'vision'], cwd=ROOT,
                               capture_output=True, text=True).stdout.strip()
        return rev + ('+geändert' if dirty else '')
    except OSError:
        return None


FIELDS = ['session', 'side', 'image', 'expected', 'visibility', 'dart_set', 'outcome', 'field', 'status', 'field_ok',
          'in_choices', 'points_gt', 'points_det', 'boundary_mm', 'choices', 'err_mm', 'err_raw_mm', 'err_x', 'err_y',
          'err_along', 'err_cross', 'err_px', 'gt_x', 'gt_y', 'board_x', 'board_y', 'tip_x', 'tip_y', 'px_per_mm',
          'model_conf', 'along_barrel_mm', 'tip_model_x', 'tip_model_y', 'offset_mm', 'tilt_deg', 'field_from_gt_tip', 'calib', 'calib_rings_rms', 'calib_wires_rms', 'notes']


def write_rows(path, rows):
    with open(path, 'w', encoding='utf-8', newline='') as f:
        w = csv.DictWriter(f, FIELDS, delimiter=';', extrasaction='ignore', lineterminator='\r\n')
        w.writeheader()
        for r in rows:
            w.writerow({k: (f'{v:.4f}' if isinstance(v, float) else v) for k, v in r.items()})


def read_rows(path):
    out = []
    with open(path, encoding='utf-8') as f:
        for r in csv.DictReader(f, delimiter=';'):
            for k, v in list(r.items()):
                if v in ('', None):
                    r[k] = None
                elif v in ('True', 'False'):
                    r[k] = v == 'True'
                else:
                    try:
                        r[k] = float(v)
                    except ValueError:
                        pass
            out.append(r)
    return out


# ---------------------------------------------------------------- Kennzahlen

def metrics(rows):
    judged = [r for r in rows if r.get('outcome') in ('erkannt', 'uebersehen')]
    det = [r for r in judged if r['outcome'] == 'erkannt']
    loc = [r for r in det if r.get('err_mm') is not None and r.get('visibility') != 'verdeckt']
    conf = [r for r in det if r.get('status') == 'BESTÄTIGT']
    m = dict(wuerfe=len(judged), nicht_bewertbar=sum(r.get('outcome') == 'nicht_bewertbar' for r in rows),
             uebersehen=len(judged) - len(det), feld_richtig=sum(bool(r.get('field_ok')) for r in det),
             bestaetigt=len(conf), bestaetigt_feld_falsch=sum(not r.get('field_ok') for r in conf),
             geschaetzt=len(det) - len(conf),
             geschaetzt_richtig_in_auswahl=sum(bool(r.get('in_choices')) for r in det if r.get('status') != 'BESTÄTIGT'),
             punkte_abweichung_summe=sum(abs((r.get('points_det') or 0) - (r.get('points_gt') or 0)) for r in det),
             punkte_abweichung_bestaetigt=sum(abs((r.get('points_det') or 0) - (r.get('points_gt') or 0)) for r in conf))
    if loc:
        e = np.array([r['err_mm'] for r in loc])
        m.update(n_lage=len(loc), median_mm=float(np.median(e)), p90_mm=float(np.percentile(e, 90)),
                 p95_mm=float(np.percentile(e, 95)), max_mm=float(e.max()),
                 falsch_lokalisiert=int((e > WRONG_MM).sum()),
                 falsch_lokalisiert_bestaetigt=sum(r['err_mm'] > WRONG_MM for r in loc if r.get('status') == 'BESTÄTIGT'),
                 median_ohne_draht_mm=float(np.median([r['err_raw_mm'] for r in loc])))
        for k in ('err_x', 'err_y', 'err_along', 'err_cross'):
            v = np.array([r[k] for r in loc])
            m[f'{k}_median_betrag'] = float(np.median(np.abs(v)))
            m[f'{k}_versatz'] = float(np.median(v))  # systematischer Versatz (Median mit Vorzeichen)
        ec = [r['err_mm'] for r in loc if r.get('status') == 'BESTÄTIGT']
        if ec:
            m.update(bestaetigt_median_mm=float(np.median(ec)), bestaetigt_max_mm=float(max(ec)))
    return m


def metrics_by_group(rows):
    out = dict(gesamt=metrics(rows))
    for side in sorted({r['side'] for r in rows if r.get('side')}):
        out[f'seite_{side}'] = metrics([r for r in rows if r.get('side') == side])
    for s in sorted({r['session'] for r in rows}):
        out[f'sitzung_{s}'] = metrics([r for r in rows if r['session'] == s])
    return out


def format_report(summary):
    lines = [f"Vergleichslauf {summary['name']} ({summary['created']}, git {summary['git']})",
             f"Spitze: {summary['model'].get('file', 'klassisch')}  | Laufzeit {summary['runtime_s']} s", '']
    keys = [('wuerfe', 'Würfe (bewertbar)', 'd'), ('uebersehen', 'übersehen', 'd'), ('feld_richtig', 'Feld richtig', 'd'),
            ('bestaetigt', 'BESTÄTIGT', 'd'), ('bestaetigt_feld_falsch', '  davon Feld falsch', 'd'),
            ('geschaetzt', 'GESCHÄTZT', 'd'), ('geschaetzt_richtig_in_auswahl', '  richtiges Feld in Auswahl', 'd'),
            ('punkte_abweichung_summe', 'Punkte-Abweichung (Summe)', 'd'),
            ('n_lage', 'Spitzen mit Markierung (sichtbar)', 'd'), ('median_mm', 'Fehler Median mm', '.2f'),
            ('p90_mm', 'Fehler P90 mm', '.2f'), ('p95_mm', 'Fehler P95 mm', '.2f'), ('max_mm', 'Fehler Maximum mm', '.1f'),
            ('median_ohne_draht_mm', 'Median ohne Drahtkorrektur mm', '.2f'),
            ('falsch_lokalisiert', f'falsch lokalisiert (> {WRONG_MM:g} mm)', 'd'),
            ('falsch_lokalisiert_bestaetigt', '  davon BESTÄTIGT', 'd'),
            ('bestaetigt_median_mm', 'nur BESTÄTIGT: Median mm', '.2f'), ('bestaetigt_max_mm', 'nur BESTÄTIGT: Maximum mm', '.1f'),
            ('err_x_median_betrag', '|x| Median mm', '.2f'), ('err_y_median_betrag', '|y| Median mm', '.2f'),
            ('err_along_median_betrag', '|entlang Achse| Median mm', '.2f'),
            ('err_cross_median_betrag', '|quer zur Achse| Median mm', '.2f'),
            ('err_x_versatz', 'Versatz x mm', '+.2f'), ('err_y_versatz', 'Versatz y mm', '+.2f'),
            ('err_along_versatz', 'Versatz entlang mm (+ = zu kurz)', '+.2f'), ('err_cross_versatz', 'Versatz quer mm', '+.2f')]
    groups = [g for g in summary['metrics'] if not g.startswith('sitzung_')]
    lines.append(f"{'':38s}" + ''.join(f'{g:>16s}' for g in groups))
    for k, label, fmt in keys:
        cells = []
        for g in groups:
            v = summary['metrics'][g].get(k)
            spec = ('>+16' + fmt[1:]) if fmt.startswith('+') else ('>16' + fmt)
            cells.append(format(v, spec) if v is not None else f"{'-':>16s}")
        lines.append(f'{label:38s}' + ''.join(cells))
    lines.append('')
    lines.append('Je Sitzung: ' + ', '.join(
        f"{g[8:]} Median {m.get('median_mm', float('nan')):.2f} mm (n={m.get('n_lage', 0)})"
        for g, m in summary['metrics'].items() if g.startswith('sitzung_')))
    return '\n'.join(lines) + '\n'


# ---------------------------------------------------------------- Vergleich zweier Läufe

def diff(a):
    sa = json.load(open(os.path.join(OUT_DIR, a.base, 'summary.json'), encoding='utf-8'))
    sb = json.load(open(os.path.join(OUT_DIR, a.cand, 'summary.json'), encoding='utf-8'))
    ra = {(r['session'], r['image']): r for r in read_rows(os.path.join(OUT_DIR, a.base, 'throws.csv'))}
    rb = {(r['session'], r['image']): r for r in read_rows(os.path.join(OUT_DIR, a.cand, 'throws.csv'))}
    if sa['sessions'] != sb['sessions']:
        print('WARNUNG: unterschiedliche Prüfsätze – nur gemeinsame Würfe werden gepaart verglichen')
    lines = [f"Vergleich {a.base} -> {a.cand}", '']
    for g in [k for k in sa['metrics'] if not k.startswith('sitzung_')]:
        ma, mb = sa['metrics'][g], sb['metrics'].get(g, {})
        lines.append(f'[{g}]')
        for k in ('uebersehen', 'feld_richtig', 'bestaetigt', 'bestaetigt_feld_falsch', 'falsch_lokalisiert',
                  'falsch_lokalisiert_bestaetigt', 'punkte_abweichung_summe', 'median_mm', 'p90_mm', 'p95_mm', 'max_mm',
                  'err_along_median_betrag', 'err_cross_median_betrag'):
            va, vb = ma.get(k), mb.get(k)
            if va is None or vb is None:
                continue
            fmt = '>8.2f' if isinstance(va, float) else '>8d'
            lines.append(f'  {k:32s} {format(va, fmt)} -> {format(vb, fmt)}  ({vb - va:+.2f})')
    # Gepaart: gleiche Würfe, beide mit Lage
    keys = [k for k in ra if k in rb and ra[k].get('err_mm') is not None and rb[k].get('err_mm') is not None
            and ra[k].get('visibility') != 'verdeckt']
    if keys:
        ea = np.array([ra[k]['err_mm'] for k in keys])
        eb = np.array([rb[k]['err_mm'] for k in keys])
        d = eb - ea
        rng = np.random.default_rng(0)
        boots = [np.median(eb[i]) - np.median(ea[i]) for i in (rng.integers(0, len(d), len(d)) for _ in range(2000))]
        lo, hi = np.percentile(boots, [2.5, 97.5])
        lines += ['', f'Gepaart (n={len(keys)} gleiche Würfe):',
                  f'  Median-Fehler {np.median(ea):.2f} -> {np.median(eb):.2f} mm, Differenz {np.median(eb) - np.median(ea):+.2f} mm '
                  f'(95-%-Bereich {lo:+.2f} … {hi:+.2f} mm)',
                  f'  besser um > 0,2 mm: {int((d < -0.2).sum())}, schlechter um > 0,2 mm: {int((d > 0.2).sum())}',
                  '  Bewertung: ' + ('Verbesserung belegt' if hi < 0 else 'Verschlechterung belegt' if lo > 0
                                     else 'kein belegbarer Unterschied (Bereich enthält 0)')]
        worst = sorted(keys, key=lambda k: -(rb[k]['err_mm'] - ra[k]['err_mm']))[:5]
        lines.append('  größte Verschlechterungen: ' + ', '.join(
            f"{k[0][-6:]}/{k[1][4:8]} {ra[k]['err_mm']:.1f}->{rb[k]['err_mm']:.1f}" for k in worst if rb[k]['err_mm'] > ra[k]['err_mm']))
    changed = [k for k in ra if k in rb and ra[k].get('field') != rb[k].get('field')]
    if changed:
        lines.append('  Feld geändert: ' + ', '.join(
            f"{k[0][-6:]}/{k[1][4:8]} {ra[k].get('field')}->{rb[k].get('field')} (soll {ra[k].get('expected')})" for k in changed))
    text = '\n'.join(lines) + '\n'
    path = os.path.join(OUT_DIR, f'diff_{a.base}_vs_{a.cand}.txt')
    open(path, 'w', encoding='utf-8', newline='\r\n').write(text)
    print(text)
    print(f'gespeichert: {path}')


def main():
    ap = argparse.ArgumentParser(description='Erkennungskette auf den Prüfsätzen messen und vergleichen')
    sub = ap.add_subparsers(dest='cmd', required=True)
    r = sub.add_parser('run', help='eine Variante messen')
    r.add_argument('--name', required=True, help='Name des Laufs (Ordner unter prev/compare)')
    g = r.add_mutually_exclusive_group(required=True)
    g.add_argument('--model', help='Spitzen-Modell (ONNX)')
    g.add_argument('--classic', action='store_true', help='ohne Modell (klassische Spitzenverfolgung)')
    r.add_argument('--sessions', nargs='*', help='nur diese Prüfsitzungen')
    r.add_argument('--tip-radius', type=float, default=0.0,
                   help='Zusatzschritt Spitzenversatz mit diesem Spitzenradius in mm (0 = aus)')
    r.add_argument('--resume', action='store_true', help='bereits gemessene Würfe dieses Laufs übernehmen')
    r.add_argument('--budget', type=float, default=0, help='nach so vielen Sekunden anhalten (0 = ohne Grenze)')
    d = sub.add_parser('diff', help='zwei Läufe Wurf für Wurf vergleichen')
    d.add_argument('base')
    d.add_argument('cand')
    a = ap.parse_args()
    run(a) if a.cmd == 'run' else diff(a)


if __name__ == '__main__':
    main()
