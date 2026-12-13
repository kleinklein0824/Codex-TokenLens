from __future__ import annotations
import math, random, subprocess, tempfile, wave
from array import array
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT=Path(__file__).resolve().parents[1]; DOCS=ROOT/'docs'
W,H,FPS=1280,720,24; DURATION=30.0
FONT=Path(r'C:\Windows\Fonts\segoeui.ttf'); BOLD=Path(r'C:\Windows\Fonts\seguisb.ttf')
CJK=Path(r'C:\Windows\Fonts\msyh.ttc'); CJK_BOLD=Path(r'C:\Windows\Fonts\msyhbd.ttc')
BG=(10,12,23); CARD=(23,26,42); CARD2=(30,33,52); WHITE=(246,247,255); MUTED=(164,173,199); PURPLE=(151,123,255); MINT=(76,222,197); BLUE=(86,158,255)

def f(size,bold=False,cjk=False): return ImageFont.truetype(str(CJK_BOLD if cjk and bold else CJK if cjk else BOLD if bold else FONT),size)
def smooth(x): x=max(0,min(1,x)); return x*x*(3-2*x)
def alpha(color,a): return (*color,max(0,min(255,int(a))))
def roundrect(d,box,r,fill,outline=None,width=1): d.rounded_rectangle(box,radius=r,fill=fill,outline=outline,width=width)
def label(d,xy,s,size=14,color=WHITE,bold=False,cjk=False): d.text(xy,s,font=f(size,bold,cjk),fill=color)
def centered(d,cx,y,s,size,color=WHITE,bold=False):
    box=d.textbbox((0,0),s,font=f(size,bold)); d.text((cx-(box[2]-box[0])/2,y),s,font=f(size,bold),fill=color)
_BG=Image.new('RGB',(W,H)); _bgd=ImageDraw.Draw(_BG)
for _y in range(H):
    _q=_y/H; _bgd.line((0,_y,W,_y),fill=(int(8+11*_q),int(10+13*_q),int(20+20*_q)))
_bglow=Image.new('RGBA',(W,H),(0,0,0,0)); _gl=ImageDraw.Draw(_bglow)
_gl.ellipse((430,35,1330,700),fill=(70,53,164,34)); _gl.ellipse((730,380,1320,900),fill=(24,111,105,19))
_BG=Image.alpha_composite(_BG.convert('RGBA'),_bglow.filter(ImageFilter.GaussianBlur(100)))
_PARTICLES=[]
_rng=random.Random(9)
for _ in range(90): _PARTICLES.append((_rng.randrange(W),_rng.randrange(H),_rng.randrange(3,10)))
def base(t):
    im=_BG.copy(); d=ImageDraw.Draw(im,'RGBA')
    # Parallax grid and moving telemetry particles.
    off=(t*34)%80
    for x in range(-80,1400,80): d.line((x+off,0,x+off,H),fill=(30,37,55,9),width=1)
    for y in range(-80,800,80): d.line((0,y+off*.45,W,y+off*.45),fill=(28,35,51,7),width=1)
    for i,(x0,y0,speed) in enumerate(_PARTICLES):
        x=(x0+t*speed*.5)%W; y=(y0+math.sin(t*.5+i)*12)%H
        d.ellipse((x,y,x+2,y+2),fill=(150,178,239,72))
    gx=770+45*math.sin(t*.22); gy=310+26*math.cos(t*.17)
    d.ellipse((gx-260,gy-230,gx+260,gy+230),outline=(111,100,235,20),width=2)
    return im

def brand(d,x=54,y=38,scale=1):
    r=14*scale; d.arc((x,y,x+2*r,y+2*r),210,35,fill=PURPLE,width=max(2,int(3*scale))); d.arc((x,y,x+2*r,y+2*r),25,205,fill=MINT,width=max(2,int(3*scale)))
    label(d,(x+39*scale,y-1*scale),'TokenLens',int(20*scale),WHITE,True); label(d,(x+40*scale,y+22*scale),'LOCAL CODEX TELEMETRY',int(8*scale),MUTED,False)
def pill(d,x,y,s,color=MINT):
    width=int(len(s)*7.8+32); roundrect(d,(x,y,x+width,y+27),13,(23,27,43,245),(*color,115),1); d.ellipse((x+10,y+10,x+17,y+17),fill=color); label(d,(x+23,y+6),s,10,WHITE,True)
def glowline(d,xy,color=MINT,width=2): d.line(xy,fill=(*color,190),width=width)
def draw_dashboard(im,t,entrance=1):
    # Persistent interface: the dashboard remains on-screen while content animates inside it.
    d=ImageDraw.Draw(im,'RGBA'); x=654+150*(1-smooth(entrance)); y=84+12*(1-smooth(entrance)); w=574; h=570
    roundrect(d,(x+10,y+14,x+w+10,y+h+14),25,(0,0,0,130))
    roundrect(d,(x,y,x+w,y+h),24,(18,20,33,246),(126,137,177,120),1)
    brand(d,x+24,y+18,.83)
    roundrect(d,(x+w-188,y+18,x+w-24,y+51),15,(38,40,59,255))
    label(d,(x+w-171,y+28),'中转',11,MUTED,True,True); roundrect(d,(x+w-113,y+20,x+w-29,y+49),13,(54,46,83,255)); label(d,(x+w-98,y+28),'官方',11,(207,192,255),True,True)
    # Context card, animated ring and moving marker.
    cx=x+105; cy=y+149; r=64; progress=.19+.135*smooth((t-3.2)/3.0); progress=max(.03,min(.77,progress))
    roundrect(d,(x+16,y+67,x+w-16,y+226),18,(33,32,60,255))
    roundrect(d,(x+16,y+67,x+w-16,y+226),18,(35,45,58,95))
    d.ellipse((cx-r,cy-r,cx+r,cy+r),outline=(77,83,112,180),width=8)
    d.arc((cx-r,cy-r,cx+r,cy+r),-90,-90+360*progress,fill=PURPLE,width=8)
    ang=math.radians(-90+360*progress); mx=cx+math.cos(ang)*r; my=cy+math.sin(ang)*r
    d.ellipse((mx-6,my-6,mx+6,my+6),fill=MINT); centered(d,cx,cy-13,f'{progress*100:.1f}%',23,WHITE,True); centered(d,cx,cy+15,'CONTEXT',9,MUTED,True)
    label(d,(x+197,y+91),'GPT-6',13,WHITE,True); label(d,(x+197,y+118),'84k',29,WHITE,True); label(d,(x+254,y+131),'/ 258.4k',12,MUTED)
    label(d,(x+197,y+164),'Remaining 174.4k',11,MUTED); pill(d,x+w-103,y+88,'LIVE')
    # Tokens count up on each turn.
    p=smooth((t-4.3)/2.0); inp=int(128540*p); out=int(6320*p); reason=int(2064*p)
    label(d,(x+20,y+244),'TOKEN USAGE',11,WHITE,True); label(d,(x+w-114,y+244),'TURN   SESSION',9,MUTED,True)
    label(d,(x+22,y+276),'↘  INPUT',10,PURPLE,True); label(d,(x+205,y+276),'↗  OUTPUT',10,MINT,True); label(d,(x+389,y+276),'✦  REASONING',10,(255,194,111),True)
    label(d,(x+22,y+295),f'{inp:,}',19,WHITE,True); label(d,(x+205,y+295),f'{out:,}',19,WHITE,True); label(d,(x+389,y+295),f'{reason:,}',19,WHITE,True)
    d.line((x+20,y+326,x+w-20,y+326),fill=(94,101,128,110),width=1)
    label(d,(x+20,y+340),'CACHE HIT',10,MUTED,True); label(d,(x+118,y+337),f'{min(89.62,89.62*smooth((t-5)/2)):.2f}%',15,MINT,True); label(d,(x+w-131,y+341),'115.2k READ',9,MUTED)
    roundrect(d,(x+20,y+366,x+w-20,y+373),4,(57,61,80,255)); roundrect(d,(x+20,y+366,x+20+(w-40)*.8962*smooth((t-5)/2),y+373),4,(61,187,184,255))
    # Amount row is the new 0.2.2 feature.
    label(d,(x+20,y+388),'未缓存  13,340',9,MUTED,False,True)
    amount=max(0,min(.68,.68*smooth((t-13.5)/2.8)))
    label(d,(x+20,y+414),'TURN COST',10,MUTED,True); label(d,(x+20,y+432),f'${amount:.2f}',20,(210,190,255),True)
    label(d,(x+w-164,y+438),'CACHE SAVED  $0.26',9,MINT,True)
    # Stats with an animated sparkline.
    roundrect(d,(x+16,y+468,x+w-16,y+526),14,(31,34,52,255))
    label(d,(x+28,y+480),'50.2',17,MINT,True); label(d,(x+28,y+504),'TOKENS / SEC',8,MUTED,True)
    label(d,(x+148,y+480),'1.23s',17,WHITE,True); label(d,(x+148,y+504),'FIRST TOKEN',8,MUTED,True)
    label(d,(x+278,y+480),'02:06',17,WHITE,True); label(d,(x+278,y+504),'TURN TIME',8,MUTED,True)
    sx=x+429; sy=y+509; points=[]
    for i in range(25):
        px=sx+i*4.1; py=sy-24*(.5+.5*math.sin(i*1.15+t*2.2))*(.4+.6*smooth((t-18)/1.5)); points.append((px,py))
    if len(points)>1: d.line(points[:int(2+23*smooth((t-17)/3))],fill=PURPLE,width=2)
    label(d,(x+20,y+544),'LOCAL SESSION  ·  PRIVATE BY DESIGN',9,(147,157,183),True)
    return im,(x,y,w,h)

def hud(d,t):
    # Soft orbiting rings keep motion alive around the interface.
    cx,cy=590,360
    for i,r in enumerate((176,208,242)):
        start=(t*34+i*42)%360
        d.arc((cx-r,cy-r,cx+r,cy+r),start,start+82,fill=(*((PURPLE,MINT,BLUE)[i]),55),width=1)

def scene_text(d,t):
    beats=[(0.0,'YOUR CODEX SESSION','IN MOTION.'),(3.2,'ONE GLANCE.','THE WHOLE TURN.'),(8.0,'FOUR RATES.','YOUR MODEL.'),(13.0,'KNOW THE COST.','PER TURN.'),(19.0,'CACHE. SPEED.','CONTEXT.'),(24.5,'STAY IN THE FLOW.','SEE EVERY TURN.')]
    idx=max(i for i,b in enumerate(beats) if t>=b[0]);
    if idx==5: return
    start,kicker,title=beats[idx]; u=smooth((t-start)/.52); x=54+38*(1-u); a=int(255*u)
    if t>start+4.2: a=int(255*(1-smooth((t-start-4.2)/.5)))
    label(d,(x,202),kicker,13,alpha(MINT,a),True); label(d,(x-2,238),title,43 if len(title)<16 else 36,alpha(WHITE,a),True)
    if idx==0 and a: label(d,(x,302),'A clear view of every Codex turn.',16,alpha(MUTED,a),False)
    if idx==1 and a: label(d,(x,302),'Context, usage and performance\nmove with the conversation.',15,alpha(MUTED,a),False)
    if idx==2 and a: label(d,(x,302),'Input · output · cache read · cache write',14,alpha(MUTED,a),False)
    if idx==3 and a: label(d,(x,302),'Usage rolls into a readable estimate.',15,alpha(MUTED,a),False)
    if idx==4 and a: label(d,(x,302),'See what matters. Stay in the work.',15,alpha(MUTED,a),False)
    if idx==5 and a: label(d,(x,302),'TokenLens for Codex  ·  Windows',14,alpha(MUTED,a),False)

def pricing_overlay(im,t):
    # Model-rate editor glides over the living dashboard; each rate types in.
    q=smooth((t-8.0)/.7)*(1-smooth((t-13.1)/.7));
    if q<=0:return
    d=ImageDraw.Draw(im,'RGBA'); x=760+170*(1-q); y=130+55*(1-q); w=390; h=438
    roundrect(d,(x+8,y+12,x+w+8,y+h+12),22,(0,0,0,int(120*q)))
    roundrect(d,(x,y,x+w,y+h),20,(23,25,41,int(250*q)),(161,137,255,int(160*q)),1)
    label(d,(x+24,y+22),'MODEL PRICING',10,alpha(MINT,255*q),True); label(d,(x+24,y+47),'Your rates. Your route.',20,alpha(WHITE,255*q),True)
    label(d,(x+24,y+82),'GPT-6  ·  USD / 1M TOKENS',10,alpha(MUTED,255*q),True)
    rates=[('INPUT','$2.50'),('OUTPUT','$10.00'),('CACHE READ','$0.25'),('CACHE WRITE','$3.00')]
    for i,(name,val) in enumerate(rates):
        xx=x+22+(i%2)*171; yy=y+112+(i//2)*102
        roundrect(d,(xx,yy,xx+153,yy+78),11,(34,37,56,int(255*q)),(100,108,143,int(80*q)),1)
        label(d,(xx+12,yy+11),name,9,alpha(MUTED,255*q),True)
        shown=val if t>8.7+i*.32 else ('$'+'_'*(4+i%2))
        label(d,(xx+12,yy+37),shown,17,alpha(WHITE,255*q),True)
        caret=1 if int(t*2)%2 else 0
        if t<8.7+i*.32+.7 and caret: roundrect(d,(xx+80,yy+41,xx+82,yy+60),1,alpha(MINT,220*q))
    roundrect(d,(x+22,y+330,x+w-22,y+372),12,(62,47,100,int(245*q)))
    label(d,(x+44,y+344),'SAVE MODEL RATES',11,alpha(WHITE,255*q),True)
    label(d,(x+24,y+393),'Saved separately by model and mode',10,alpha(MUTED,255*q))

def cursor(im,t):
    # Small pointer traces the turn/session toggle and confirms it with a light pulse.
    if not 14<t<18:return
    d=ImageDraw.Draw(im,'RGBA'); p=smooth((t-14)/1.2); x=970+140*p; y=330+6*math.sin(t*5)
    d.ellipse((x-11,y-11,x+11,y+11),outline=(*MINT,190),width=2); d.ellipse((x-3,y-3,x+3,y+3),fill=(*WHITE,220))
    if 15.0<t<15.55:
        r=12+(t-15)*70; d.ellipse((x-r,y-r,x+r,y+r),outline=(*MINT,int(190*(1-(t-15)/.55))),width=2)

def frame(t):
    im=base(t); underlay=im.copy(); d=ImageDraw.Draw(im,'RGBA'); brand(d); hud(d,t); scene_text(d,t)
    entrance=smooth((t-2.35)/1.05); draw_dashboard(im,t,entrance)
    pricing_overlay(im,t); cursor(im,t)
    # Count-up cost lives beside the panel as a callout and settles into the app value.
    cp=smooth((t-13.5)/2.7)
    if 13.0<t<19.5:
        a=int(255*min(smooth((t-13)/.35),1-smooth((t-18.9)/.6))); d=ImageDraw.Draw(im,'RGBA')
        label(d,(60,476),'THIS TURN',10,alpha(MINT,a),True); label(d,(56,503),f'${.68*cp:.2f}',50,alpha(WHITE,a),True)
        label(d,(62,566),f'SESSION  ${min(3.42,3.42*smooth((t-15.5)/2.5)):.2f}',14,alpha((205,190,255),a),True)
    # Closing resolves into a luminous signature and a clean call to action.
    end=smooth((t-24.5)/1.0)
    if end>0:
        d=ImageDraw.Draw(im,'RGBA'); a=int(230*end); cx,cy=640,360
        for r in (75,101,130):
            start=(t*34+r)%360; d.arc((cx-r,cy-r,cx+r,cy+r),start,start+120,fill=(*PURPLE,int(a*.55)),width=2)
        # translucent wash gently pulls focus toward the brand without freezing the interface.
        wash=Image.new('RGBA',(W,H),(7,9,18,int(255*end))); im=Image.alpha_composite(im,wash); d=ImageDraw.Draw(im,'RGBA')
        brand(d,505,255,1.45); centered(d,640,372,'STAY IN THE FLOW.',28,alpha(WHITE,a),True); centered(d,640,421,'Every turn, in focus.',16,alpha(MINT,a));
        roundrect(d,(535,474,745,520),23,alpha((107,81,226),a)); centered(d,640,488,'EXPLORE TOKENLENS',11,alpha(WHITE,a),True)
    # Moving scanline and progress trace.
    sx=int((t/DURATION)*W); d=ImageDraw.Draw(im,'RGBA'); d.line((sx,0,sx,H),fill=(99,190,226,20),width=1)
    d.rounded_rectangle((0,H-4,sx,H),radius=2,fill=(*PURPLE,170))
    return Image.alpha_composite(underlay,im).convert('RGB')

def audio_file(path):
    rate=48000; pcm=array('h'); chords=((55,82.4,110),(49,73.4,98),(65.4,98,130.8),(43.7,65.4,87.3)); arp=(440,523.3,659.3,783.99,1046.5,783.99,659.3,587.3); beat=0.75
    for n in range(int(rate*DURATION)):
        t=n/rate; fade=min(1,t/1.1,max(0,(DURATION-t)/1.6)); ch=chords[int(t/3)%4]; phase=t%beat
        pad=sum(math.sin(2*math.pi*x*t) for x in ch)*.016
        note=arp[int(t/.1875)%len(arp)]; pluck=.025*math.exp(-(t%.1875)*15)*math.sin(2*math.pi*note*t)
        kick=.055*math.exp(-phase*12)*math.sin(2*math.pi*(48+18*math.exp(-phase*18))*phase) if phase<.28 else 0
        bass=.018*math.sin(2*math.pi*ch[0]*t); sweep=.012*math.sin(2*math.pi*(100+(t%3)*75)*t)*max(0,((t%3)-2.5)*2)
        v=(pad+pluck+kick+bass+sweep)*fade
        pcm.extend((int(max(-1,min(1,v))*32767),int(max(-1,min(1,v*.95+.002*math.sin(2*math.pi*330*t)*fade))*32767)))
    with wave.open(str(path),'wb') as f: f.setnchannels(2); f.setsampwidth(2); f.setframerate(rate); f.writeframes(pcm.tobytes())

def main():
    DOCS.mkdir(exist_ok=True); out=DOCS/'tokenlens-demo-0.2.2.mp4'
    with tempfile.TemporaryDirectory(prefix='tokenlens-motion-') as td:
        raw=Path(td)/'frames.rgb'; wav=Path(td)/'score.wav'
        with raw.open('wb') as fstream:
            for i in range(round(DURATION*FPS)): fstream.write(frame(i/FPS).tobytes())
        audio_file(wav)
        subprocess.run(['ffmpeg','-y','-hide_banner','-loglevel','error','-f','rawvideo','-pix_fmt','rgb24','-s',f'{W}x{H}','-r',str(FPS),'-i',str(raw),'-i',str(wav),'-c:v','libx264','-preset','slow','-crf','18','-pix_fmt','yuv420p','-c:a','aac','-b:a','160k','-movflags','+faststart','-shortest',str(out)],check=True)
        # Select a strong moving product frame for the cover, then export a lightweight animated README preview.
        subprocess.run(['ffmpeg','-y','-hide_banner','-loglevel','error','-ss','16.5','-i',str(out),'-frames:v','1',str(DOCS/'demo-poster.png')],check=True)
        subprocess.run(['ffmpeg','-y','-hide_banner','-loglevel','error','-i',str(DOCS/'demo-poster.png'),'-vf','scale=1280:640:force_original_aspect_ratio=increase,crop=1280:640','-frames:v','1',str(DOCS/'social-preview.png')],check=True)
        subprocess.run(['ffmpeg','-y','-hide_banner','-loglevel','error','-i',str(out),'-vf','fps=7,scale=720:-1:flags=lanczos,split[s0][s1];[s0]palettegen=max_colors=80:stats_mode=diff[p];[s1][p]paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle','-loop','0',str(DOCS/'demo-preview.gif')],check=True)
    print(f'{out} · {DURATION:.0f}s · {W}×{H} · {FPS}fps')
if __name__=='__main__': main()