"""
Prüfung der Entnahme-Erkennung (Darts gezogen statt geworfen) über alle App-Sitzungen mit throws.csv.

Je Wurf (nicht erster der Runde): beide Verfahren aus detect_reference.py (größte Veränderung / nur Neues gegen das
Leerbild) und die Kennzahl mittlere Abweichung zum Leerbild nachher/vorher im veränderten Bereich (geöffnete Maske).
Regel der App (DetectionParams.removalRatioMax): Entnahme, wenn nur Neues nichts findet und die Kennzahl < 0,6.
Ergebnis 18.12.2026 (346 Würfe): 5 bestätigte Entnahmen erkannt (0,04–0,33), kein echter Wurf verworfen
(echte Würfe ohne nur Neues: 0,99 / 0,99 / 7,0). Ausgabe prev/reference/removal_detector.jsonl, fortsetzbar.
Aufruf: python tools/reference/removal_check.py   (mehrmals, bis „fertig“)
"""
import sys,cv2,numpy as np,glob,json,os,time
sys.path.insert(0,'tools')
import detect_reference as dr, calibrate_reference as cal
from PIL import Image
OUT='prev/reference/removal_detector.jsonl'
done={(j['s'],j['image']) for j in map(json.loads,open(OUT))} if os.path.exists(OUT) else set()
f=open(OUT,'a'); t0=time.time(); cres={}
g=lambda im: cv2.GaussianBlur(im,(5,5),0)
for csvp in sorted(glob.glob('DartVision/2026*/throws.csv')):
    S=os.path.dirname(csvp); s=os.path.basename(S)
    L=open(csvp,encoding='utf-8-sig').read().splitlines(); h=L[1].lstrip('# ').split(';')
    calibs=sorted(glob.glob(S+'/calib_*.jpg'))
    cache={}
    def ld(n):
        if n not in cache:
            if len(cache)>5: cache.pop(next(iter(cache)))
            cache[n]=dr.load(f'{S}/{n}')
        return cache[n]
    for l in L[2:]:
        x=dict(zip(h,l.split(';')))
        if not l.strip() or (s,x['image']) in done or not x.get('reference') or not x.get('empty') or x['empty']==x['reference']: continue
        if time.time()-t0>150: print('weiter'); sys.exit()
        i=int(x['image'][4:8]); cs=[c for c in calibs if int(c[-8:-4])<i]
        if not cs: continue
        ok=None
        for c in reversed(cs):
            if c not in cres:
                try:
                    res=cal.calibrate(c)[5]; a=ld(x['image']); hh,ww=a.shape[:2]
                    b=dr.Board(res,ww,hh,float(Image.open(c).getexif().get_ifd(0x8769).get(41989) or 23)); cres[c]=(b,b.board_mask(ww,hh))
                except Exception: cres[c]=None
            if cres[c]: ok=cres[c]; break
        if ok is None: continue
        b,mask=ok
        bf,a,e=ld(x['reference']),ld(x['image']),ld(x['empty'])
        plain=dr.detect_dart(b,bf,a,mask); fresh=dr.detect_dart(b,bf,a,mask,e)
        # Kennzahl im Bereich der plain-Maske
        ratio=None
        if plain is not None:
            m=plain['mask']>0
            n,lab,st,_=cv2.connectedComponentsWithStats(plain['mask']); 
            gb,ga,ge=g(bf),g(a),g(e)
            ratio=float(cv2.absdiff(ga,ge).max(2)[m].mean()/max(cv2.absdiff(gb,ge).max(2)[m].mean(),1e-6))
        f.write(json.dumps(dict(s=s,image=x['image'],field=x['field'],status=x['status'],confirmed=x.get('confirmed',''),plain=plain is not None,fresh=fresh is not None,fresh_area=None if fresh is None else int((fresh['mask']>0).sum()),ratio=ratio))+'\n'); f.flush()
print('fertig')
