"""Procedural UV swatches for the village kit. Run with Python, NumPy and Pillow."""
from pathlib import Path
import numpy as np
from PIL import Image

OUT = Path(__file__).resolve().parents[2]/'Assets/Game/VerticalSlice/Architecture'
OUT.mkdir(exist_ok=True)
atlas = Image.new('RGB', (2048, 2048))
rng = np.random.default_rng(37)
y, x = np.mgrid[0:240, 0:240]/239
grain = rng.normal(0, 2, x.shape)
sin, cos, pi = np.sin, np.cos, np.pi


def rgb(col):
    return np.array(list(bytes.fromhex(col)), float)


def store(i, colors):
    im = Image.fromarray(np.clip(colors+grain[..., None], 0, 255).astype('uint8'))
    # Duplicate border pixels so minification never reveals the neighbouring tile.
    atlas.paste(Image.fromarray(np.pad(np.asarray(im), ((8,8),(8,8),(0,0)), mode='edge')),
                (256*(i%8), 256*(i//8)))


def tint(col, light):
    return rgb(col)*light[...,None]


# Cedar, lacquer, bronze, ink, painted steel, leaves and highlights
for i,c in enumerate('472733 804331 b86940 eabe68 283045 b5462c e4ce99 376569 294f43 598545 a6b949 f49576 99533f 52677a 6a4052 d68739'.split()):
    g = y*58 + 1.5*sin(7*x+3*y) + sin(21*y+8*x)*.6
    store(i,tint(c, .93+.04*cos(g*2)+.04*sin(g*6)+.13*(y<.06)-.17*(y>.88)))

# Paper and glass with a shaded lintel, sill, fine lattice and reflected sky
for i,c in enumerate('ffda9e ffa764 90c6cb ffeaaf 62849a c7eddc e8ad70 adced1'.split()):
    u = (x*(4 if i%2 else 5))%1
    v = (y*(6 if i%3 else 4))%1
    light = .71+.28*sin(y*2.6)+.11*((x+y*.69)%1<.15) + .07*(u<.14)
    pane = tint(c,light)
    pane += rgb('23405c')*(1-y[...,None])**5
    frame = (u<.085)|(v<.084)|(abs(x-.5)<.018)|(abs(y-.25)<.022)
    edge = (x<.043)|(x>.957)|(y<.04)|(y>.96)
    pane[frame|edge] = rgb('573139')
    pane[(v>.084)&(v<.108)&~edge] = rgb('b06846')
    pane[(abs(x-.5)<.008)|(abs(y-.25)<.007)] = rgb('95503a')
    store(16+i,pane)

# Kiln-fired ceramic tiles, scallop shadows, ridges and reflected edges
for i,c in enumerate('427d73 466381 b34e39 526076 c87939 39768a 855051 657c8b'.split()):
    u = (x*12)%1
    v = (y*7-.11*sin(pi*u))%1
    light = .71+.16*cos(2*pi*u)+.18*v+.16*(v>.83)-.31*(v<.12)
    light += .21*(u<.10)-.16*((u>.12)&(u<.23)) + .05*sin(11*np.floor(x*12)+np.floor(y*7))
    store(24+i,tint(c,light))

# Five-petal blossom, waves, mountain peaks, sunburst, double lozenge, rain and star motifs
for i,c in enumerate('c23c27 147f80 49518c e69530 963932 294960 774269 2e7055'.split()):
    a = np.arctan2(y-.47, x-.5)
    r = np.hypot(y-.47,x-.5)
    u,v = abs(x-.5),abs(y-.47)
    mark = [(r<.155+.055*cos(a*5))&(r>.05),
            (abs((y+.06*sin(x*14))*12%1-.5)<.17)&(r<.215),
            (abs(y-.28-1.3*abs(u-.08))<.045)&(r<.22),
            (r<.103)|((cos(a*12)>.4)&(r<.21)&(r>.131)),
            (abs(u+v-.2)<.033)|(u+v<.08),
            ((x+.38*y)*8%1<.36)&(r<.212),
            (r<.136+.08*cos(4*a))&(r>.048),
            ((r<.212)&(abs(sin(3*a))<.46))|(r<.055)][i]
    mark |= (abs(r-.268)<.014)|(abs(y-.90)<.012)|(abs(y-.95)<.006)|(abs(y-.07)<.014)
    q = tint(c,.9+.1*sin(x*11)+.045*sin(x*37)-.2*(1-y)**4)
    q[mark] = rgb('ffdf99')
    store(32+i,q)
    # Fluted paper lanterns
    store(40+i,tint(['ff6135','85ebeb','ffd092','ffb33c','ff7549','50cff5','ff9781','ffdc93'][i],
                    .85+.28*sin(y*pi)-.19*(cos(24*pi*y)>.74)-.2*(abs(y-.5)>.41)))

# Board siding, copper tiles and gradient plaster
for i,c in enumerate('884736 914d38 804334 476678 b1693c 446e70 a9462d 5e4752'.split()):
    t = (x*14)%1
    store(48+i,tint(c,.88+.11*sin(6*x+2*y)+.075*cos(x*105)+.13*(t<.12)-.29*(t<.05)-.17*y**6))
for i,c in enumerate('f5deb2 f2c295 ebe4c7 ecae83 f9cf83 c3d6ce d28b63 869aa9'.split()):
    store(56+i,tint(c,.99-.26*(1-y)**5-.2*y**8-.1*(abs(x-.5)*2)**9+.013*cos(x*21+y*16)))

# Staggered stone courtyard pavers, bevels, mortar and slight hue variation
u=(x*4+.5*np.floor(y*6))%1
v=(y*6)%1
tone=1+.065*cos(74*np.floor(x*4+.5*np.floor(y*6))+3*np.floor(y*6))
tone+=.105*((u<.056)|(v<.08))-.12*((u>.95)|(v>.93))
tone-=.36*((u<.022)|(v<.034))
store(59,tint('cfa978',tone))
atlas.save(OUT/'VillagePalette.png')

