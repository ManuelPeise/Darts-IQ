import sys, json, math, glob, os
sys.path.insert(0, os.path.expanduser('~/mnt/Darts-IQ/sources/dartvision/tools'))
import cv2, numpy as np, calibrate_reference as c
D=os.path.expanduser('~/mnt/Darts-IQ/sources/dartvision/DartVision/20261214-140322')
r=json.load(open(os.path.expanduser('~/mnt/Darts-IQ/sources/dartvision/prev/s3/results.json')))[0]
G=np.array(r['boardFromImage']).reshape(3,3); H=np.linalg.inv(G)
# board mask (r<185mm) in image
h,w=3060,4080
ys,xs=np.mgrid[0:h:4,0:w:4]
q=c.h_apply(G,np.c_[xs.ravel(),ys.ravel()]); rad=np.hypot(q[:,0],q[:,1]).reshape(xs.shape)
bm=cv2.resize((rad<200).astype(np.uint8),(w,h),interpolation=cv2.INTER_NEAREST)
def load(i): return cv2.imread(f'{D}/img_{i:04d}.jpg', cv2.IMREAD_IGNORE_ORIENTATION|cv2.IMREAD_COLOR)
def score(p):
    x,y=c.h_apply(G,[p])[0]; rr=math.hypot(x,y); a=math.atan2(y,x)
    i=int(((math.pi/2+c.SECTOR/2-a)%(2*math.pi))//c.SECTOR); n=c.SECTORS[i]
    prof=dict(ti=101.57-4.85,to=101.57+4.85,di=166-4.85,do=166+4.85)
    if rr<6.35: s='DB'
    elif rr<15.9: s='SB'
    elif prof['ti']<=rr<=prof['to']: s=f'T{n}'
    elif prof['di']<=rr<=prof['do']: s=f'D{n}'
    elif rr>prof['do']: s='Miss'
    else: s=f'S{n}'
    return s, rr
pairs=[(int(a),int(b)) for a,b in (p.split('-') for p in sys.argv[1:])]
for a,b in pairs:
    A=load(a); B=load(b)
    d=cv2.absdiff(cv2.GaussianBlur(A,(5,5),0),cv2.GaussianBlur(B,(5,5),0)).max(axis=2)
    m=((d>35)&(bm>0)).astype(np.uint8)*255
    m=cv2.morphologyEx(m,cv2.MORPH_OPEN,np.ones((5,5),np.uint8))
    m=cv2.morphologyEx(m,cv2.MORPH_CLOSE,np.ones((15,15),np.uint8))
    n,lab,st,cen=cv2.connectedComponentsWithStats(m)
    comps=[i for i in range(1,n) if st[i,4]>3000]
    out=[]
    for i in comps:
        yy,xx=np.nonzero(lab==i); P=np.c_[xx,yy].astype(float); mu=P.mean(0)
        u,s_,vt=np.linalg.svd(P-mu,full_matrices=False); ax=vt[0]
        t=(P-mu)@ax; perp=(P-mu)@vt[1]
        lo,hi=np.percentile(t,[0.5,99.5])
        def width(t0,t1):
            sel=(t>=t0)&(t<=t1); return np.ptp(perp[sel]) if sel.sum()>10 else 0
        L=hi-lo; w_lo=width(lo,lo+0.15*L); w_hi=width(hi-0.15*L,hi)
        tip_t = lo if w_lo<w_hi else hi
        sel=np.abs(t-tip_t)<8; tip=mu+ax*tip_t
        sc,rr=score(tip)
        out.append(f'Fläche {st[i,4]} Länge {L:.0f}px Breite Ende {w_lo:.0f}/{w_hi:.0f} Spitze ({tip[0]:.0f},{tip[1]:.0f}) -> {sc} r={rr:.1f}mm')
    print(f'{a}->{b}: {len(comps)} Bereich(e)'); [print('   ',o) for o in out]
