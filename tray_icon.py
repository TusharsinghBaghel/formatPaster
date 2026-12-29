"""Reproduce the embedded application mark with only the Python standard library."""
from pathlib import Path
import struct

def round_rect(x,y,l,t,r,b,rad):
    a,bottom=max(l+rad-x,0,x-r+rad),max(t+rad-y,0,y-b+rad)
    return a*a+bottom*bottom<=rad*rad

def pixel(x,y):
    if not round_rect(x,y,0,0,32,32,7): return (0,0,0,0)
    ink=(17,60,113,255)
    if round_rect(x,y,10,4,22,10,2): return (54,226,190,255)
    if round_rect(x,y,9,13,23,16,1) or round_rect(x,y,9,19,19,22,1): return ink
    if round_rect(x,y,6,6,26,28,3): return (255,255,255,255)
    return ink

def bitmap(size):
    out=bytearray()
    samples=4 if size<128 else 2
    for y in reversed(range(size)):
        for x in range(size):
            data=[pixel((x+(i+0.5)/samples)*32/size,(y+(j+0.5)/samples)*32/size)
                  for i in range(samples) for j in range(samples)]
            visible=[p for p in data if p[3]]
            for k in (2,1,0):
                out.append(sum(p[k] for p in visible)//max(1,len(visible)))
            out.append(round(255*len(visible)/len(data)))
    mask=bytes(((size+31)//32)*4*size)
    return struct.pack('<IIIHHIIIIII',40,size,size*2,1,32,0,len(out),0,0,0,0)+out+mask

if __name__=='__main__':
    sizes=(16,20,24,32,40,48,64,128,256)
    header=struct.pack('<HHH',0,1,len(sizes))
    body=bytearray()
    for size in sizes:
        block=bitmap(size)
        header+=struct.pack('<BBBBHHII',size%256,size%256,0,0,1,32,len(block),6+16*len(sizes)+len(body))
        body+=block
    Path('Desk/PasteLens.ico').write_bytes(header+body)
