import sys, json, math, os
sys.path.insert(0, os.path.expanduser('~/mnt/Darts-IQ/sources/dartvision/tools'))
import cv2, numpy as np, calibrate_reference as c
exec(open(''+os.path.dirname(os.path.abspath(__file__))+'/probe.py').read().split('pairs=')[0])  # G,H,bm,load,score
W,Hh=4080,3060
f=23*math.hypot(W,Hh)/43.27; K=np.array([[f,0,W/2],[0,f,Hh/2],[0,0,1.0]])
Hb=H/H[2,2]; M=np.linalg.inv(K)@Hb; lam=1/np.linalg.norm(M[:,0])
r1=M[:,0]*lam; r2=M[:,1]*lam; t=M[:,2]*lam
if t[2]<0: r1,r2,t=-r1,-r2,-t
r3=np.cross(r1,r2); R=np.c_[r1,r2,r3]
C=-R.T@t   # Kamera in Scheibenkoordinaten (mm)
zs=np.sign(C[2])
print('Kamera (mm, Scheibe):', np.round(C), 'Abstand %.0f mm'%np.linalg.norm(C))
def proj(P): X=R@P+t; x=K@X; return x[:2]/x[2]
def dart_dir(img_pt):
    b=c.h_apply(G,[img_pt])[0]; p0=proj(np.array([b[0],b[1],0])); p1=proj(np.array([b[0],b[1],zs*60]))
    v=p1-p0; return v/np.linalg.norm(v), np.linalg.norm(v)/60
os.makedirs('/tmp/det/vis',exist_ok=True)
pairs=[(int(a),int(b)) for a,b in (p.split('-') for p in sys.argv[1:])]
for a,b in pairs:
    A=load(a); B=load(b)
    d=cv2.absdiff(cv2.GaussianBlur(A,(5,5),0),cv2.GaussianBlur(B,(5,5),0)).max(axis=2)
    m=((d>25)&(bm>0)).astype(np.uint8)*255
    m=cv2.morphologyEx(m,cv2.MORPH_OPEN,np.ones((3,3),np.uint8))
    n,lab,st,cen=cv2.connectedComponentsWithStats(m)
    keep=[i for i in range(1,n) if st[i,4]>400]
    if not keep: print(f'{a}->{b}: nichts'); continue
    # größte Komponente als Anker, Richtung aus Geometrie, alle Komponenten nahe der Linie sammeln
    big=max(keep,key=lambda i:st[i,4]); anchor=cen[big]
    u,pxmm=dart_dir(anchor)
    yy,xx=np.nonzero(np.isin(lab,keep)); P=np.c_[xx,yy].astype(float)
    perp=np.array([-u[1],u[0]])
    dist=np.abs((P-anchor)@perp); sel=dist<60
    P=P[sel]; tt=(P-anchor)@u
    tip_t=np.percentile(tt,0.3)        # Spitze = Ende entgegen der Abstandsrichtung
    near=P[tt<tip_t+15]; tip=near.mean(0)+0*u
    tip=np.array([near[:,0].mean(), near[:,1].mean()]) if len(near) else anchor
    tip=tip+u*(tip_t-((tip-anchor)@u))
    sc,rr=score(tip)
    print(f'{a}->{b}: Richtung ({u[0]:.2f},{u[1]:.2f}) {pxmm:.2f}px/mm Höhe | Länge {np.ptp(tt):.0f}px | Spitze ({tip[0]:.0f},{tip[1]:.0f}) -> {sc} r={rr:.1f}mm')
    x0,y0=int(tip[0]-250),int(tip[1]-250)
    vis=B.copy(); vis[m>0]=(0.5*vis[m>0]+[0,0,127]).astype(np.uint8)
    cv2.circle(vis,(int(tip[0]),int(tip[1])),6,(0,255,255),2)
    cv2.line(vis,tuple(tip.astype(int)),tuple((tip+u*200).astype(int)),(255,255,0),2)
    crop=vis[max(0,y0):y0+500,max(0,x0):x0+500]
    cv2.putText(crop,f'{a}->{b} {sc}',(5,25),cv2.FONT_HERSHEY_SIMPLEX,0.8,(0,255,255),2)
    cv2.imwrite(f'/tmp/det/vis/{a:02d}_{b:02d}.jpg',crop)
