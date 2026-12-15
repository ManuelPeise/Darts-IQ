"""
Import der CVAT-Markierungen (Export „CVAT for images 1.1“) in eine Prüfdatei mit Millimeter-Lage.

Aufruf:
  python import_cvat.py <export.zip|annotations.xml> <sitzungsordner> [--gt <prüfdatei.csv>] [--calib calib_0006.jpg] [--out <csv>]

- Rechnet die Punkte in Rohbild-Koordinaten (Sensor-Ausrichtung) um. CVAT zeigt die Bilder ggf. mit angewendeter
  EXIF-Drehung; die Drehung wird über die Bildgröße im Export erkannt und rückgängig gemacht.
- Rechnet jeden Spitzenpunkt über die Kalibrierung in Scheibenkoordinaten (mm) und bestimmt das Feld.
- Ermittelt je Wurf den NEUEN Dart (Spitze ohne Gegenstück im Bild davor).
- Vergleicht mit den bestätigten Feldern einer vorhandenen Prüfdatei (--gt) und meldet Widersprüche.
- Schreibt eine Prüfdatei: image;reference;dart;field;note;tip_x;tip_y;board_x;board_y;visibility
"""
import argparse, csv, glob, io, math, os, sys, zipfile
import xml.etree.ElementTree as ET
import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import calibrate_reference as cal
import detect_reference as dr

MATCH_PX = 25   # Spitzen in aufeinanderfolgenden Bildern gelten als derselbe Dart, wenn sie so nah beieinander liegen


def read_xml(path):
    if path.lower().endswith('.zip'):
        with zipfile.ZipFile(path) as z:
            name = next(n for n in z.namelist() if n.endswith('.xml'))
            return ET.parse(io.BytesIO(z.read(name))).getroot()
    return ET.parse(path).getroot()


def to_raw(x, y, w_xml, h_xml, w_raw, h_raw, orientation):
    """CVAT-Koordinaten (ggf. EXIF-gedreht) → Rohbild."""
    if (w_xml, h_xml) == (w_raw, h_raw):
        return x, y
    if (w_xml, h_xml) == (h_raw, w_raw):
        if orientation == 6:   # Anzeige = Rohbild 90° im Uhrzeigersinn gedreht
            return y, h_raw - x
        if orientation == 8:   # 90° gegen den Uhrzeigersinn
            return w_raw - y, x
    raise ValueError(f'Unbekannte Drehung: CVAT {w_xml}x{h_xml}, Rohbild {w_raw}x{h_raw}, EXIF {orientation}')


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('export')
    ap.add_argument('session')
    ap.add_argument('--gt', help='vorhandene Prüfdatei mit bestätigten Feldern (zum Abgleich)')
    ap.add_argument('--calib')
    ap.add_argument('--out')
    a = ap.parse_args()

    calib_path = os.path.join(a.session, a.calib) if a.calib else sorted(glob.glob(os.path.join(a.session, 'calib_*.jpg')))[-1]
    _, _, _, _, _, cres = cal.calibrate(calib_path)
    raw0 = Image.open(calib_path)
    w_raw, h_raw = raw0.size
    board = dr.Board(cres, w_raw, h_raw, 23.0)

    root = read_xml(a.export)
    images = {}
    for im in root.iter('image'):
        name = os.path.basename(im.get('name'))
        w_xml, h_xml = int(float(im.get('width'))), int(float(im.get('height')))
        orient = Image.open(os.path.join(a.session, name)).getexif().get(274, 1)
        tips, axes = [], []
        for pt in im.iter('points'):
            if pt.get('label') != 'tip':
                continue
            x, y = map(float, pt.get('points').split(';')[0].split(','))
            rx, ry = to_raw(x, y, w_xml, h_xml, w_raw, h_raw, orient)
            attrs = {at.get('name'): at.text for at in pt.iter('attribute')}
            b = board.to_board([rx, ry])
            tips.append(dict(px=(rx, ry), mm=(float(b[0]), float(b[1])), field=board.field(b),
                             visibility=attrs.get('visibility', ''), dart_set=attrs.get('dart_set', '')))
        for pl in im.iter('polyline'):
            if pl.get('label') == 'axis':
                pts = [tuple(map(float, p.split(','))) for p in pl.get('points').split(';')]
                axes.append([to_raw(x, y, w_xml, h_xml, w_raw, h_raw, orient) for x, y in pts])
        images[name] = dict(tips=tips, axes=axes)
    names = sorted(images)
    print(f'{len(names)} Bilder, {sum(len(v["tips"]) for v in images.values())} Spitzen markiert')

    confirmed = {}
    if a.gt:
        for r in dr.read_ground_truth(a.gt):
            confirmed[r['image']] = r

    out = ['# Ground Truth aus CVAT-Markierungen (Lage der neuen Spitze in Rohbild-Pixeln und Scheiben-mm)',
           '# image;reference;dart;field;note;tip_x;tip_y;board_x;board_y;visibility']
    conflicts = 0
    prev_name, prev_tips = None, []
    for n in names:
        tips = images[n]['tips']
        if not tips:
            out.append(f'{n};;;empty;')
            prev_name, prev_tips = n, []
            continue
        # Vergleichsbild: aus der vorhandenen Prüfdatei (Runden ohne Leerbild davor), sonst das Bild davor
        c0 = confirmed.get(n)
        ref = c0['reference'] if c0 and c0['reference'] else (prev_name or '')
        ref_tips = images.get(ref, {}).get('tips', prev_tips) if ref else prev_tips
        new = [t for t in tips if all(math.dist(t['px'], p['px']) > MATCH_PX for p in ref_tips)]
        note = ''
        if len(new) == 1:
            t = new[0]
            field = t['field']
            c = confirmed.get(n)
            if c and c['field'] not in ('', field):
                conflicts += 1
                note = f"Widerspruch: bestätigt {c['field']}, Markierung {field}"
                print(f'{n}: {note} (r={math.hypot(*t["mm"]):.1f} mm)')
            out.append(f"{n};{ref};{t['dart_set']};{field};{note};{t['px'][0]:.1f};{t['px'][1]:.1f};"
                       f"{t['mm'][0]:.2f};{t['mm'][1]:.2f};{t['visibility']}")
        elif len(new) == 0:
            c = confirmed.get(n)
            field = c['field'] if c else 'occluded'
            out.append(f'{n};{ref};;{field};kein neuer Punkt markiert (verdeckt?)')
            print(f'{n}: kein neuer Punkt gegenüber {ref}')
        else:
            out.append(f'{n};{ref};;unknown;{len(new)} neue Punkte – bitte prüfen')
            print(f'{n}: {len(new)} neue Punkte gegenüber {ref} – Markierung prüfen')
        prev_name, prev_tips = n, tips

    target = a.out or os.path.join(os.path.dirname(os.path.abspath(__file__)), 'groundtruth',
                                   os.path.basename(os.path.normpath(a.session)) + '_tips.csv')
    open(target, 'w', encoding='utf-8', newline='').write('\r\n'.join(out) + '\r\n')
    print(f'Geschrieben: {target} | Widersprüche zu bestätigten Feldern: {conflicts}')


if __name__ == '__main__':
    main()
