"""
Würfe einer App-Sitzung (throws.csv der DartVision-App) für Auswertung und Training aufbereiten.

Aufruf:
  python import_app_session.py <sitzungsordner> [--out-dir groundtruth]

Schreibt:
  <out-dir>/<sitzung>.csv               Prüfdatei (image;reference;dart;field;note) wie die übrigen Prüfdateien.
                                        Feld = Auswahl/Korrektur des Spielers, sonst das BESTÄTIGTE Feld;
                                        GESCHÄTZTE Würfe ohne Auswahl → unknown (werden bei der Auswertung übersprungen).
  <out-dir>/cvat/<sitzung>_vorlage.zip  Vormarkierung für CVAT (Bilder gedreht/Hochformat; _vorlage_roh.zip: ungedreht/Querformat) („CVAT 1.1“ importieren): Spitze und Achse aller Darts der
                                        Runde, Koordinaten in der von CVAT angezeigten (EXIF-gedrehten) Lage.
                                        In CVAT nur noch prüfen und Fehler verschieben statt alles neu zu setzen.
"""
import argparse, csv, glob, io, os, zipfile
from xml.sax.saxutils import quoteattr
from PIL import Image

AXIS_LEN_PX = 300

# Kopf wie im CVAT-Export (Task und Labels); ohne ihn bricht der Import in der CVAT-Oberfläche ab
META = """  <meta>
    <task>
      <name>{name}</name>
      <size>{size}</size>
      <mode>annotation</mode>
      <overlap>0</overlap>
      <start_frame>0</start_frame>
      <stop_frame>{stop}</stop_frame>
      <frame_filter></frame_filter>
      <labels>
        <label>
          <name>tip</name>
          <type>points</type>
          <attributes>
            <attribute>
              <name>visibility</name>
              <mutable>True</mutable>
              <input_type>select</input_type>
              <default_value>sichtbar</default_value>
              <values>sichtbar
teilweise
verdeckt</values>
            </attribute>
            <attribute>
              <name>dart_set</name>
              <mutable>False</mutable>
              <input_type>select</input_type>
              <default_value>rot</default_value>
              <values>rot
blau-gelb
silber-rot
unbekannt</values>
            </attribute>
          </attributes>
        </label>
        <label>
          <name>axis</name>
          <type>polyline</type>
          <attributes>
          </attributes>
        </label>
      </labels>
    </task>
  </meta>
"""   # Länge der vorgeschlagenen Achse (Spitze → Flight), nur als Richtungshilfe


def read_throws(path):
    with open(path, encoding='utf-8') as f:
        lines = [l for l in f if l.strip() and not l.startswith('#')]
    header = ('image;reference;empty;dart_set;field;status;choices;confirmed;tip_x;tip_y;barrel_x;barrel_y;'
              'axis_x;axis_y;board_x;board_y;model_conf;ms;notes').split(';')
    return [dict(zip(header, r)) for r in csv.reader(lines, delimiter=';')]


def final_field(t):
    c = t['confirmed']
    if c == 'kein Dart':
        return 'unknown', 'kein neuer Dart (Spieler)'
    if c:
        return c, 'vom Spieler gewählt' if t['status'] == 'GESCHÄTZT' else ('bestätigt' if c == t['field'] else f"korrigiert (erkannt {t['field']})")
    if t['status'] == 'BESTÄTIGT':
        return t['field'], 'BESTÄTIGT, ungeprüft'
    return 'unknown', f"GESCHÄTZT ohne Auswahl ({t['choices']})" if t['field'] else (t['notes'] or 'nicht ausgewertet')


def to_display(x, y, w_raw, h_raw, orientation):
    """Rohbild → Anzeige in CVAT (Umkehrung von import_cvat.to_raw)."""
    if orientation == 6:
        return h_raw - y, x
    if orientation == 8:
        return y, w_raw - x
    return x, y


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('session')
    ap.add_argument('--out-dir', default=os.path.join(os.path.dirname(os.path.abspath(__file__)), 'groundtruth'))
    a = ap.parse_args()
    name = os.path.basename(os.path.normpath(a.session))
    throws = read_throws(os.path.join(a.session, 'throws.csv'))

    # Prüfdatei: Leerbilder als eigene Zeilen, dann die Würfe
    rows, seen_empty = [], set()
    for t in throws:
        e = t['empty']
        if e and e not in seen_empty:
            seen_empty.add(e)
            rows.append([e, '', '', 'empty', ''])
        field, note = final_field(t)
        if not t['reference']:
            field, note = 'unknown', t['notes'] or 'kein Bild davor'
        rows.append([t['image'], t['reference'], t['dart_set'], field, note])
    gt = os.path.join(a.out_dir, f'{name}.csv')
    with open(gt, 'w', encoding='utf-8', newline='') as f:
        f.write(f'# Prüfdatei aus der App (throws.csv), Sitzung {name}\r\n# image;reference;dart;field;note\r\n')
        for r in rows:
            f.write(';'.join(r) + '\r\n')

    # CVAT-Vormarkierung: alle Darts der Runde in jedem Bild der Runde
    first = os.path.join(a.session, throws[0]['image'])
    img = Image.open(first)
    w_raw, h_raw = img.size
    orientation = img.getexif().get(0x0112, 1)
    w_disp, h_disp = (h_raw, w_raw) if orientation in (6, 8) else (w_raw, h_raw)
    images = {}
    darts = []      # Darts der aktuellen Runde: (tip, axis, dart_set)
    round_empty = None
    for t in throws:
        if t['empty'] != round_empty:
            round_empty, darts = t['empty'], []
            if round_empty:
                images.setdefault(round_empty, [])
        new_dart = t['tip_x'] and t['confirmed'] != 'kein Dart'
        if new_dart:
            tip = (float(t['tip_x']), float(t['tip_y']))
            ax = (float(t['axis_x']), float(t['axis_y']))
            darts = darts + [(tip, (tip[0] + ax[0] * AXIS_LEN_PX, tip[1] + ax[1] * AXIS_LEN_PX), t['dart_set'])]
        images[t['image']] = list(darts)

    # CVAT zeigt die Bilder je nach Task gedreht (EXIF, Hochformat) oder ungedreht (Rohbild): beide Varianten schreiben
    frames = sorted(os.path.basename(f) for f in glob.glob(os.path.join(a.session, 'img_*.jpg')))
    os.makedirs(os.path.join(a.out_dir, 'cvat'), exist_ok=True)
    zpaths = []
    for suffix, orient in (('vorlage', orientation), ('vorlage_roh', 1)):
        w_d, h_d = (h_raw, w_raw) if orient in (6, 8) else (w_raw, h_raw)
        out = io.StringIO()
        out.write('<?xml version="1.0" encoding="utf-8"?>\n<annotations>\n  <version>1.1</version>\n')
        out.write(META.format(name=name, size=len(frames), stop=len(frames) - 1))
        for i, img_name in enumerate(frames):
            ds = images.get(img_name, [])
            out.write(f'  <image id="{i}" name={quoteattr(img_name)} width="{w_d}" height="{h_d}">\n')
            for tip, flight, dart_set in ds:
                tx, ty = to_display(*tip, w_raw, h_raw, orient)
                fx, fy = to_display(*flight, w_raw, h_raw, orient)
                out.write(f'    <points label="tip" source="auto" occluded="0" points="{tx:.2f},{ty:.2f}" z_order="0">\n'
                          f'      <attribute name="visibility">sichtbar</attribute>\n'
                          f'      <attribute name="dart_set">{dart_set}</attribute>\n    </points>\n')
                out.write(f'    <polyline label="axis" source="auto" occluded="0" points="{fx:.2f},{fy:.2f};{tx:.2f},{ty:.2f}" z_order="0">\n'
                          f'    </polyline>\n')
            out.write('  </image>\n')
        out.write('</annotations>\n')
        zpath = os.path.join(a.out_dir, 'cvat', f'{name}_{suffix}.zip')
        with zipfile.ZipFile(zpath, 'w', zipfile.ZIP_DEFLATED) as z:
            z.writestr('annotations.xml', out.getvalue())
        zpaths.append((zpath, w_d, h_d))

    n = len(throws)
    counted = sum(1 for r in rows if r[1] and r[3] not in ('unknown', 'empty'))
    print(f'{n} Würfe: {counted} mit Feld in {gt}')
    print(f'CVAT-Vormarkierung: {sum(len(images.get(f, [])) for f in frames)} Punkte, {len(frames)} Bilder img_*.jpg')
    for zpath, w_d, h_d in zpaths:
        print(f'  {zpath}  (für Tasks, in denen CVAT die Bilder {w_d}×{h_d} anzeigt)')


if __name__ == '__main__':
    main()
