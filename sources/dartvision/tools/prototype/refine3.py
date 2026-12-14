import math, numpy as np, os, cv2, csv
exec(open(''+os.path.dirname(os.path.abspath(__file__))+'/probe2.py').read().split('os.makedirs')[0])
GT=os.path.expanduser('~/mnt/Darts-IQ/sources/dartvision/tools/groundtruth/20261214-140322.csv')
rows=[r for r in csv.reader((l for l in open(GT) if not l.startswith('#')), delimiter=';') if r and r[3] not in ('empty','occluded')]
def boundary_dist(b):
    rr=math.hypot(*b); a=math.atan2(b[1],b[0])
    radii=[6.35,15.9,101.57-4.85,101.57+4.85,166-4.85,166+4.85]
    dr=min(abs(rr-x) for x in radii)
    da=min(abs(rr*math.sin(a-c.wire_angle(i))) for i in range(20) if math.cos(a-c.wire_angle(i))>0) if rr>15.9 else 99
    return min(dr,da)
MAXEXT=int(os.environ.get('MAXEXT','45'))
UNC=2.0
def neighbours(b):
    out=set()
    for dx in (-UNC,0,UNC):
        for dy in (-UNC,0,UNC):
            p=c.h_apply(np.linalg.inv(G),[b+np.array([dx,dy])])[0]; out.add(score(p)[0])
    return out
def detect(A,B):
    d=cv2.absdiff(cv2.GaussianBlur(A,(5,5),0),cv2.GaussianBlur(B,(5,5),0)).max(axis=2)
    m=((d>25)&(bm>0)).astype(np.uint8)
    m=cv2.morphologyEx(m,cv2.MORPH_OPEN,np.ones((3,3),np.uint8))
    n,lab,st,cen=cv2.connectedComponentsWithStats(m)
    keep=[i for i in range(1,n) if st[i,4]>400]
    if not keep: return None
    big=max(keep,key=lambda i:st[i,4]); anchor=cen[big]
    u,pxmm=dart_dir(anchor); perp=np.array([-u[1],u[0]])
    yy,xx=np.nonzero(np.isin(lab,keep)); P=np.c_[xx,yy].astype(float)
    P=P[np.abs((P-anchor)@perp)<60]; tt=(P-anchor)@u
    # Achse quer festlegen: Mittellinie des unteren Drittels
    lo=np.percentile(tt,0.3); low=P[tt<lo+60]
    c0=anchor+u*lo+perp*np.median((low-anchor)@perp)
    barrel=c0
    # Feinsuche: in Gegenrichtung (Richtung Scheibe) im schmalen Streifen
    dg=d.astype(np.float32)
    gB=cv2.cvtColor(B,cv2.COLOR_BGR2GRAY).astype(np.float32)
    def at(img,p,k): return img[int(round(p[1]+perp[1]*k)),int(round(p[0]+perp[0]*k))]
    RIDGE_IMG = os.environ.get('RIDGE', 'diff')
    def ridge_at(img,p,k0):
        cen=np.mean([at(img,p,k) for k in (k0-1,k0,k0+1)])
        l=np.mean([at(img,p,k) for k in (k0-5,k0-4)]); r=np.mean([at(img,p,k) for k in (k0+4,k0+5)])
        return min(abs(cen-l),abs(cen-r)) if (cen-l)*(cen-r)>0 else 0.0
    def ridge(p, k_prev):
        # Spitze quer suchen (±2 px um die letzte Lage), dort schmale Linie im Differenzbild prüfen
        best=(0.0,k_prev)
        for k in range(k_prev-2,k_prev+3):
            if abs(k)>4: continue
            r_=ridge_at(dg,p,k)
            if r_>best[0]: best=(r_,k)
        return best
    ref=np.median([ridge(c0+u*k,0)[0] for k in range(2,12)])  # Stärke am Barrel-Ende als Maßstab
    last=0; k_cur=0; lateral=0
    rmin=float(os.environ.get('RMIN','4')); rrel=float(os.environ.get('RREL','0.2')); gap=int(os.environ.get('GAP','6'))
    for s in range(1,MAXEXT+1):
        p=c0-u*s
        vals=[at(dg,p,k) for k in range(-4,5)]
        ring=[at(dg,p,k) for k in (-12,-10,10,12)]
        changed = max(vals) > 10 and max(vals) > 2.0*max(np.median(ring),3)
        rv,k_new = ridge(p,k_cur)
        if changed and rv > max(rmin, rrel*ref):
            last=s; k_cur=k_new; lateral=k_new
        elif s-last>gap: break
    c0=c0+perp*lateral
    tip=c0-u*last
    return barrel, tip, last, u
ok_b=ok_t=0
for img,ref,dart,field,_ in rows:
    A=load(int(ref[4:8])); B=load(int(img[4:8]))
    r_=detect(A,B)
    if r_ is None: print(img,'nichts'); continue
    barrel,tip,ext,u=r_
    sb,_=score(barrel); st_,rr=score(tip); bd=boundary_dist(c.h_apply(G,[tip])[0])
    bb=c.h_apply(G,[tip])[0]; alts=neighbours(bb)
    status='BESTÄTIGT' if bd>=UNC else 'GESCHÄTZT'
    ok_b+=sb==field; ok_t+=st_==field
    good='OK' if st_==field else ('in Auswahl' if field in alts else 'FALSCH')
    print(f'{img} soll {field:4s} | Spitze +{ext:3d}px {st_:4s} {good:10s} | Grenze {bd:4.1f} mm | {status:9s} Auswahl {"/".join(sorted(alts)) if status=="GESCHÄTZT" else "-"}')
    x,y=tip.astype(int); cr=B[y-100:y+100,x-100:x+100].copy()
    cv2.circle(cr,(100,100),4,(0,255,255),2); bx,by=(barrel-tip+100).astype(int); cv2.circle(cr,(bx,by),4,(255,0,255),2)
    cv2.imwrite(f'/tmp/det/vis/t_{img}',cv2.resize(cr,(300,300),interpolation=cv2.INTER_NEAREST))
print(f'Barrel-Ende richtig {ok_b}/{len(rows)}, mit Feinsuche {ok_t}/{len(rows)}')
