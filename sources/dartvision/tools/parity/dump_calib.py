"""
Kalibrierung einer Sitzung wie detect_reference.py berechnen und als JSON für den Kotlin-Vergleich speichern.

Aufruf: python dump_calib.py <sitzungsordner> <ausgabe.json>
"""
import glob, json, os, sys
from PIL import Image

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import calibrate_reference as cal

session, out = sys.argv[1], sys.argv[2]
calib_path = sorted(glob.glob(os.path.join(session, 'calib_*.jpg')))[-1]
_, _, _, _, _, res = cal.calibrate(calib_path)
exif = Image.open(calib_path).getexif().get_ifd(0x8769)
img = Image.open(calib_path)
p = res['profile']
json.dump(dict(
    calib=os.path.basename(calib_path),
    boardFromImage=[float(v) for v in res['boardFromImage']],
    tripleCenter=p['triple_center'], tripleWidth=p['triple_width'],
    doubleCenter=p['double_center'], doubleWidth=p['double_width'],
    focal35=float(exif.get(41989) or 23), width=img.size[0], height=img.size[1],
), open(out, 'w'), indent=2)
print(f'{out}: {os.path.basename(calib_path)}')
