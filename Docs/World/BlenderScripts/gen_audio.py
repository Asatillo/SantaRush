import numpy as np, wave, os
SR=44100
OUT=r"C:\Users\Boti\New folder\staging\Audio"
def write(name,x,peak_db=-3.0):
    x=np.asarray(x,dtype=np.float64); x=x-np.mean(x)
    x=x/np.max(np.abs(x))*10**(peak_db/20)
    pcm=(np.clip(x,-1,1)*32767).astype('<i2')
    with wave.open(os.path.join(OUT,name),'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())
    print("wrote",name,len(x)/SR,"s")

def bandpass_fft(x,lo,hi):
    X=np.fft.rfft(x); f=np.fft.rfftfreq(len(x),1/SR)
    X[(f<lo)|(f>hi)]=0; return np.fft.irfft(X,len(x))

# --- Sleigh bells loop (circular rendering => seamless) ---
rng=np.random.default_rng(1225)
L=4*SR; y=np.zeros(L)
hits=32; ht=int(0.12*SR); t=np.arange(ht)/SR
for i in range(hits):
    start=int((i/8.0+rng.uniform(-0.012,0.012))*SR)%L
    amp=rng.uniform(0.55,1.0)*(1.0 if i%2==0 else 0.7)
    h=np.zeros(ht)
    for _ in range(rng.integers(3,6)):
        f=rng.uniform(4000,8000)
        h+=rng.uniform(0.4,1)*np.sin(2*np.pi*f*t+rng.uniform(0,2*np.pi))
    h*=np.exp(-t/0.06*3)  # ~60ms decay to ~5%
    att=np.minimum(1,t/0.002); h*=att
    nz=bandpass_fft(rng.standard_normal(ht),5000,11000)
    h+=0.15*nz/np.max(np.abs(nz))*np.exp(-t/0.04)*att
    idx=(start+np.arange(ht))%L   # wrap around boundary
    y[idx]+=amp*h
# gentle continuous shimmer, made circular via FFT filtering of full-length noise
sh=bandpass_fft(rng.standard_normal(L),6000,12000); sh/=np.max(np.abs(sh))
y+=0.03*sh*np.max(np.abs(y))
write("SleighBells_Loop.wav",y)  # -3 dBFS peak; sparse soft hits, set in-game volume low

# --- Boost whoosh ---
n=int(0.8*SR); tt=np.arange(n)/SR
noise=rng.standard_normal(n)
fc=400*(3000/400)**(tt/tt[-1])
out=np.zeros(n); ys=np.zeros(4)
# time-varying 2nd-order resonant bandpass (state variable filter)
low=band=0.0; q=1.2
for k in range(n):
    F=2*np.sin(np.pi*fc[k]/SR)
    high=noise[k]-low-band/q*1.0
    band+=F*high; low+=F*band
    out[k]=band
env=0.5*(1-np.cos(2*np.pi*tt/tt[-1]))
write("Boost_Whoosh.wav",out*env)

# --- Delivery bell fallback E6 -> B6 ---
def bell(f,dur=0.8):
    t=np.arange(int(dur*SR))/SR
    s=(np.sin(2*np.pi*f*t)+0.5*np.sin(2*np.pi*2.76*f*t)*np.exp(-t*3)+0.25*np.sin(2*np.pi*5.4*f*t)*np.exp(-t*6))
    return s*np.exp(-t/0.8*5)*np.minimum(1,t/0.003)
E6,B6=1318.51,1975.53
d=np.zeros(int(1.0*SR)); a=bell(E6); b=bell(B6)
d[:len(a)]+=a; o=int(0.15*SR); d[o:o+len(b)]+=b[:len(d)-o]
write("Delivery_Bell.wav",d)
