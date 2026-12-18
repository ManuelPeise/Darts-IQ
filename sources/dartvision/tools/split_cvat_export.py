"""
Gemeinsamen CVAT-Export (ein Task mit mehreren Sitzungsordnern, „CVAT for images 1.1“) in je eine Datei pro Sitzung
aufteilen, wie sie tools/import_cvat.py und tools/ml/build_dataset.py erwarten.

Die Bildnamen im Export lauten „<sitzung>/img_0001.jpg“. Je Sitzung entsteht tools/groundtruth/cvat/<sitzung>.zip
mit annotations.xml, das nur deren Bilder enthält (Kopf mit Labels bleibt erhalten). Vorhandene Dateien werden
nur mit --force überschrieben.

Aufruf: python tools/split_cvat_export.py <export.zip> [--out-dir tools/groundtruth/cvat] [--force]
"""
import argparse, copy, io, os, sys, zipfile
import xml.etree.ElementTree as ET

HERE = os.path.dirname(os.path.abspath(__file__))


def main():
    ap = argparse.ArgumentParser(description='Gemeinsamen CVAT-Export je Sitzung aufteilen')
    ap.add_argument('export')
    ap.add_argument('--out-dir', default=os.path.join(HERE, 'groundtruth', 'cvat'))
    ap.add_argument('--force', action='store_true', help='vorhandene Sitzungsdateien überschreiben')
    a = ap.parse_args()

    with zipfile.ZipFile(a.export) as z:
        xml_name = next(n for n in z.namelist() if n.endswith('.xml'))
        root = ET.parse(io.BytesIO(z.read(xml_name))).getroot()

    images = root.findall('image')
    by_session = {}
    for im in images:
        name = im.get('name').replace('\\', '/')
        if '/' not in name:
            sys.exit(f'Bild ohne Sitzungsordner im Namen: {name} – Export stammt nicht aus einem gemeinsamen Task?')
        session = name.split('/')[-2]
        by_session.setdefault(session, []).append(im)

    os.makedirs(a.out_dir, exist_ok=True)
    for session, ims in sorted(by_session.items()):
        target = os.path.join(a.out_dir, session + '.zip')
        if os.path.exists(target) and not a.force:
            sys.exit(f'{target} existiert bereits (mit --force überschreiben)')
        new = copy.deepcopy(root)
        for im in new.findall('image'):
            new.remove(im)
        for i, im in enumerate(sorted(ims, key=lambda e: e.get('name'))):
            im = copy.deepcopy(im)
            im.set('id', str(i))
            new.append(im)
        data = ET.tostring(new, encoding='utf-8', xml_declaration=True)
        with zipfile.ZipFile(target, 'w', zipfile.ZIP_DEFLATED) as z:
            z.writestr('annotations.xml', data)
        n_pts = sum(len(im.findall('points')) for im in ims)
        print(f'{target}: {len(ims)} Bilder, {n_pts} Punkte')


if __name__ == '__main__':
    main()
