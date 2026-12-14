# Generates the catalog icons in the style of the rqoon 3 icons as SVG (16x16 user units, pixel grid).
import json, os

PAL = {
 'light': dict(W='#ffffff', W2='#f3f3f3', BB1='#5e90cb', BB2='#4c6fa6', GB='#808080', GT1='#a0a0a0', GT2='#c0c0c0',
               INK='#000000'),
 'dark':  dict(W='#3a414b', W2='#323840', BB1='#8cb6e6', BB2='#6f97cf', GB='#a9a9a9', GT1='#8a8a8a', GT2='#6e6e6e',
               INK='#ffffff'),
}

def R(x, y, w, h, f, extra=''):
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="{f}"{extra}/>'

def frame(p, border, t1, t2, title=True):
    # Window frame: 14x14 at (2,1), 1px border, white interior, optional title bar.
    s = R(2, 1, 14, 14, border) + R(3, 2, 12, 12, p['W'])
    if title: s += R(4, 3, 10, 3, t1) + R(5, 4, 8, 1, t2)
    return s

def column(p, c, inner):
    return R(4, 6, 4, 7, c) + R(5, 7, 2, 5, inner)

def grid(p, g, cell):
    s = R(8, 6, 6, 7, g)
    for cx in (8, 11):
        for cy in (7, 10):
            s += R(cx, cy, 2, 2, cell)
    return s

def blueborder(p):
    return 'url(#bb)'

DEFS_BB = '<linearGradient id="bb" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="{BB1}"/><stop offset="1" stop-color="{BB2}"/></linearGradient>'

ICONS = {}

def icon(name, crisp=True):
    def deco(fn):
        ICONS[name] = (fn, crisp)
        return fn
    return deco

@icon('table')
def _(p):
    return DEFS_BB, frame(p, 'url(#bb)', '#9cc4ed', '#c1daf4') + column(p, '#316bb1', p['W']) + grid(p, '#80a5d0', p['W'])

@icon('view')
def _(p):
    return '', frame(p, p['GB'], p['GT1'], p['GT2']) + column(p, '#3f7f47', '#a4c2a8') + grid(p, '#83a187', p['W'])

@icon('mview')
def _(p):
    return '', frame(p, p['GB'], p['GT1'], p['GT2']) + column(p, '#316bb1', p['W']) + grid(p, '#80a5d0', p['W'])

@icon('synonym')
def _(p):
    return '', frame(p, p['GB'], p['GT1'], p['GT2']) + column(p, p['GB'], p['W']) + R(8, 6, 6, 7, p['W2'])

@icon('object')
def _(p):
    return '', frame(p, p['GB'], p['GT1'], p['GT2'])

@icon('column')
def _(p):
    return '', R(4, 3, 10, 3, '#9cc4ed') + R(5, 4, 8, 1, '#c1daf4') + column(p, '#316bb1', p['W']) + R(8, 6, 6, 7, '#c1daf4')

@icon('constraint')
def _(p):
    return '', frame(p, p['GB'], p['GT1'], p['GT2']) + \
        '<path d="M5.5 10.2l2.2 2.4 4.8-5.6" fill="none" stroke="#2f8f3a" stroke-width="1.8" stroke-linecap="square"/>'

@icon('database', crisp=False)
def _(p):
    d = '<linearGradient id="cy" x1="0" x2="1"><stop offset="0" stop-color="#8a8a8a"/><stop offset=".15" stop-color="#bdbdbd"/>' \
        '<stop offset=".7" stop-color="#ffffff"/><stop offset="1" stop-color="#8f8f8f"/></linearGradient>'
    s = '<path d="M3 3.8v10c0 .9 2.2 1.7 5 1.7s5-.8 5-1.7v-10z" fill="url(#cy)" stroke="#6c6c6c" stroke-width=".6"/>'
    for y in (7.3, 10.6):
        s += f'<path d="M3 {y}c0 .9 2.2 1.7 5 1.7s5-.8 5-1.7" fill="none" stroke="#737373" stroke-width=".9"/>'
    s += '<ellipse cx="8" cy="3.8" rx="5" ry="1.6" fill="#f2f2f2" stroke="#8a8a8a" stroke-width=".6"/>'
    return d, s

@icon('connection', crisp=False)
def _(p):
    d, s = ICONS['database'][0](p)
    s += BOLT
    return d + BOLT_DEFS, s

BOLT_DEFS = '<linearGradient id="bolt" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff3a8"/><stop offset="1" stop-color="#f0a020"/></linearGradient>'
BOLT = '<path d="M13.2 6.2l-4.4 4.4h2.6l-3 4.9 5.6-5.7h-2.6l2.6-3.6z" fill="url(#bolt)" stroke="#a8641a" stroke-width=".7" stroke-linejoin="round"/>'

@icon('trigger', crisp=False)
def _(p):
    d, s = ICONS['table'][0](p)
    return d + BOLT_DEFS, s + BOLT

@icon('folder', crisp=False)
def _(p):
    if p['W'] != '#ffffff':
        # Dark theme: white outline only.
        return '', R(2.5, 0.5, 11, 15, 'none', f' stroke="{p["INK"]}"') + f'<path d="M12 9.5v6M13.5 9.5h1.5v6h-1.5" fill="none" stroke="{p["INK"]}"/>'
    d = '<linearGradient id="fo" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#ffeba3"/><stop offset="1" stop-color="#ffe383"/></linearGradient>'
    s = R(2.5, 0.5, 11, 15, 'url(#fo)', ' stroke="#e6c145"') + \
        '<path d="M12 9.5v6M13.5 9.5h1.5v6h-1.5" fill="none" stroke="#e6c145"/>' + R(13, 10, 1.5, 5, '#ffe58a')
    return d, s

def roundbox(p, inner):
    d = '<linearGradient id="rb" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#6587ed"/><stop offset=".55" stop-color="#2244ab"/><stop offset="1" stop-color="#4163e9"/></linearGradient>' \
        '<linearGradient id="rbi" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffffff"/><stop offset=".6" stop-color="#e5e5e7"/><stop offset="1" stop-color="#ececfc"/></linearGradient>'
    if p['W'] != '#ffffff':
        d = d.replace('#ffffff', '#59616d').replace('#e5e5e7', '#3d444f').replace('#ececfc', '#46506a')
    return d, '<rect x="1.5" y="1.5" width="13" height="13" rx="2.2" fill="url(#rbi)" stroke="url(#rb)"/>' + inner

@icon('function', crisp=False)
def _(p):
    return roundbox(p, '<path d="M4 7.5h4.2V5l4 3-4 3V8.5H4z" fill="#2648b7" transform="translate(0 0)"/>'
                       '<path d="M4 7.5h4.2V5l4 3-4 3V8.5H4z" fill="none" stroke="#1d3a9a" stroke-width=".4" stroke-linejoin="round"/>')

@icon('procedure', crisp=False)
def _(p):
    d, s = roundbox(p, '<circle cx="8" cy="8" r="2.8" fill="url(#dot)"/>')
    return d + '<radialGradient id="dot" cx=".4" cy=".35" r=".7"><stop offset="0" stop-color="#b03030"/><stop offset=".6" stop-color="#7f0000"/><stop offset="1" stop-color="#6a0000"/></radialGradient>', s

@icon('sequence')
def _(p):
    b = '#2781cd'
    s = R(0, 0, 16, 16, b) + R(1, 0, 14, 16, '#ffffff') + R(2, 1, 12, 14, b)
    for y in (3, 6, 9, 12):
        s += R(4, y, 8, 1, '#ffffff')
    return '', s

@icon('index', crisp=False)
def _(p):
    d = '<linearGradient id="ix" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#f9fdff"/><stop offset="1" stop-color="#79c8ff"/></linearGradient>' \
        '<linearGradient id="ixb" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#5b9be8"/><stop offset="1" stop-color="#4d75b7"/></linearGradient>'
    s = '<path d="M.5 13.5V2.5l1.5-2h5.5l1.5 2h6.5v12H.5z" fill="url(#ix)" stroke="url(#ixb)"/>' \
        '<path d="M2.5 14.5V6.5h6l1.5-1.5h5.5" fill="none" stroke="#4b88e1"/>' + CARD.format(f='#d6d6d6', l='#6d6d80', c='#a5a5a5')
    return d, s

CARD = '<rect x="4.5" y="8.5" width="11" height="7" fill="{f}" stroke="{l}"/><rect x="5" y="9" width="10" height="1" fill="#ffffff"/>' \
       '<rect x="6" y="10.5" width="3" height="3" fill="{c}"/><rect x="10" y="11" width="1.2" height="2" fill="#2c4574"/><rect x="11.4" y="11" width="1.2" height="2" fill="#6797e2"/>' \
       '<rect x="13" y="10.5" width="1.6" height="3" fill="{c}"/>'

@icon('index_unique', crisp=False)
def _(p):
    d, s = ICONS['index'][0](p)
    return d, s.replace(CARD.format(f='#d6d6d6', l='#6d6d80', c='#a5a5a5'), CARD.format(f='#e7867a', l='#8b0d0d', c='#f3b9ae'))

@icon('server')
def _(p):
    g1, g2, l = '#a0a0a0', '#e6e6e6', '#828282'
    if p['W'] != '#ffffff': g2 = '#5a626d'
    s = R(3, 0, 11, 1, g1) + R(2, 1, 12, 14, g1) + R(3, 1, 10, 1, g2) + R(12, 2, 1, 11, g2) + R(13, 1, 1, 13, g1) + R(14, 0, 1, 14, '#808080')
    s += R(1, 2, 11, 14, l) + R(2, 3, 9, 10, g2) + R(1, 15, 11, 1, '#808080') + R(2, 13, 10, 1, '#6b6b6b')
    s += R(2, 4, 5, 1, l) + R(2, 5, 5, 1, '#80c9ff') + R(2, 6, 5, 1, l) + R(2, 7, 5, 1, '#80ff90') + R(2, 8, 5, 1, l)
    return '', s

@icon('schema', crisp=False)
def _(p):
    d = '<linearGradient id="sc" x1="0" x2="1"><stop offset="0" stop-color="#c89412"/><stop offset=".4" stop-color="#ffe066"/><stop offset="1" stop-color="#d9a21a"/></linearGradient>'
    s = ''
    for y in (1.5, 6.5, 11.5):
        s += f'<rect x=".5" y="{y}" width="4" height="3" fill="{p["W"]}" stroke="#2c67af"/>'
    s += '<path d="M4.5 3h2.5M4.5 8h2.5M4.5 13h2.5M7 3v10" fill="none" stroke="#2c67af"/>'
    s += '<path d="M8.5 7.6v6.4c0 .8 1.6 1.5 3.5 1.5s3.5-.7 3.5-1.5V7.6z" fill="url(#sc)" stroke="#9a6a08" stroke-width=".7"/>' \
         '<ellipse cx="12" cy="7.6" rx="3.5" ry="1.3" fill="#fff2b0" stroke="#9a6a08" stroke-width=".7"/>'
    return d, s

@icon('type', crisp=False)
def _(p):
    d = '<linearGradient id="ty" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#f3dcff"/><stop offset="1" stop-color="#c77de8"/></linearGradient>' \
        '<radialGradient id="cp" cx=".4" cy=".35" r=".7"><stop offset="0" stop-color="#ffffff"/><stop offset="1" stop-color="#a9c6e6"/></radialGradient>'
    s = '<rect x=".5" y=".5" width="9" height="11" fill="url(#ty)" stroke="#a52ee0"/>' \
        '<circle cx="10.5" cy="10.5" r="4.8" fill="url(#cp)" stroke="#6b7480" stroke-width="1.1"/>' \
        '<path d="M10.5 6.8l1 3.7-1 .6-1-.6z" fill="#d12f2f"/><path d="M10.5 14.2l-1-3.7 1-.6 1 .6z" fill="#2f5fbf"/>' \
        '<path d="M6.8 10.5l3.7-1 .6 1-.6 1z" fill="#8a8a8a"/><path d="M14.2 10.5l-3.7 1-.6-1 .6-1z" fill="#8a8a8a"/>'
    return d, s

@icon('user', crisp=False)
def _(p):
    d = '<radialGradient id="hd" cx=".4" cy=".35" r=".7"><stop offset="0" stop-color="#ffe9c7"/><stop offset=".6" stop-color="#ffc983"/><stop offset="1" stop-color="#ef9235"/></radialGradient>' \
        '<linearGradient id="bd" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#d1f0ff"/><stop offset=".4" stop-color="#81d3ff"/><stop offset="1" stop-color="#0a8af0"/></linearGradient>'
    s = '<path d="M2.5 15c0-3.8 2-6.2 5.5-6.2s5.5 2.4 5.5 6.2c0 .5-2.5 1-5.5 1s-5.5-.5-5.5-1z" fill="url(#bd)" stroke="#3d8fd8" stroke-width=".6"/>' \
        '<ellipse cx="8" cy="4.6" rx="4.6" ry="4.4" fill="url(#hd)" stroke="#e08a30" stroke-width=".6"/>'
    return d, s

@icon('role', crisp=False)
def _(p):
    d = '<linearGradient id="rf" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#7fa0ff"/><stop offset="1" stop-color="#3550d0"/></linearGradient>' \
        '<linearGradient id="rc" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#9fd4ff"/><stop offset="1" stop-color="#e9f3ff"/></linearGradient>'
    s = f'<rect x=".5" y="2.5" width="15" height="10" fill="{p["W"]}" stroke="url(#rf)"/>' \
        '<path d="M3.5 7c1.5-2 7.5-2 9 0v1.5h-9z" fill="url(#rc)" stroke="#8fb0d8" stroke-width=".6"/>' \
        '<rect x="3" y="8.5" width="10" height="1.2" fill="#c8c8d0"/>' \
        '<path d="M11.2 12l-1 3.5 1.8-1 1.8 1-1-3.5z" fill="#3a56d8"/><circle cx="12" cy="11.5" r="2.1" fill="#4a6af0" stroke="#2238a8" stroke-width=".6"/>'
    return d, s

@icon('privilege', crisp=False)
def _(p):
    d = '<linearGradient id="pv" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#f2b57a"/><stop offset="1" stop-color="#df8a45"/></linearGradient>' \
        '<radialGradient id="sl" cx=".4" cy=".35" r=".7"><stop offset="0" stop-color="#fff59a"/><stop offset="1" stop-color="#e9a020"/></radialGradient>'
    w = p['W']
    s = f'<rect x=".5" y="2.5" width="15" height="10" fill="url(#pv)" stroke="#d27a3a"/><rect x="2.5" y="4.5" width="11" height="6" fill="{w}" stroke="#fbd9a9"/>' \
        '<rect x="4" y="5.5" width="6" height="1" fill="#f17266"/><rect x="3" y="7" width="9" height=".8" fill="#cfcfcf"/><rect x="3" y="8.5" width="7" height=".8" fill="#cfcfcf"/>' \
        '<path d="M11 12.5l-.8 3 1.8-1 1.8 1-.8-3z" fill="#e96155"/><circle cx="12" cy="11.2" r="2.2" fill="url(#sl)" stroke="#c8861c" stroke-width=".6"/>'
    return d, s

# overlays in the lower right quadrant
@icon('overlay.pk', crisp=False)
def _(p):
    d = '<linearGradient id="ky" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#fbf3c9"/><stop offset=".5" stop-color="#f6da55"/><stop offset="1" stop-color="#d19432"/></linearGradient>'
    s = '<path d="M9.2 11.6l-3.3 3.3.4 1.1 1.2-.1.2-1 1-.2.2-1 1.1-.4" fill="url(#ky)" stroke="#a8721e" stroke-width=".6" stroke-linejoin="round"/>' \
        '<circle cx="12" cy="9.6" r="3.4" fill="url(#ky)" stroke="#a8721e" stroke-width=".6"/><circle cx="13" cy="8.6" r=".9" fill="#a8721e"/>'
    return d, s

@icon('overlay.fk', crisp=False)
def _(p):
    s = ''
    for (x, y) in ((6.6, 11.8), (10.6, 7.8)):
        s += f'<rect x="{x}" y="{y}" width="5.6" height="3.4" rx="1.7" transform="rotate(-45 {x + 2.8} {y + 1.7})" fill="none" stroke="#7d7d7d" stroke-width="2.2"/>'
        s += f'<rect x="{x}" y="{y}" width="5.6" height="3.4" rx="1.7" transform="rotate(-45 {x + 2.8} {y + 1.7})" fill="none" stroke="#e8e8e8" stroke-width="1"/>'
    return '', s

@icon('overlay.nn', crisp=False)
def _(p):
    d = '<linearGradient id="nn" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#a6d98f"/><stop offset="1" stop-color="#5fae47"/></linearGradient>'
    s = '<rect x="8.5" y="8.5" width="7" height="7" rx="1" fill="url(#nn)" stroke="#4f8f3a"/>' \
        '<path d="M10.2 12l1.5 1.5 2.6-3" fill="none" stroke="#ffffff" stroke-width="1.2" stroke-linecap="round" stroke-linejoin="round"/>'
    return d, s

@icon('overlay.invalid', crisp=False)
def _(p):
    d = '<radialGradient id="iv" cx=".4" cy=".35" r=".7"><stop offset="0" stop-color="#ff9a8a"/><stop offset=".6" stop-color="#e5372a"/><stop offset="1" stop-color="#b01d12"/></radialGradient>'
    s = '<circle cx="12" cy="12" r="3.6" fill="url(#iv)" stroke="#ffffff" stroke-width=".8"/>' \
        '<path d="M10.6 10.6l2.8 2.8M13.4 10.6l-2.8 2.8" stroke="#ffffff" stroke-width="1.2" stroke-linecap="round"/>'
    return d, s

@icon('file', crisp=False)
def _(p):
    # Connection file: page with a folded corner and a small database.
    d = '<linearGradient id="cf" x1="0" x2="1"><stop offset="0" stop-color="#4c6fa6"/><stop offset=".25" stop-color="#7ea4d6"/>' \
        '<stop offset=".7" stop-color="#c1daf4"/><stop offset="1" stop-color="#5e90cb"/></linearGradient>'
    s = f'<path d="M2.5 .5h7.5l3.5 3.5v11.5h-11z" fill="{p['W']}" stroke="{p['GB']}"/>' \
        f'<path d="M9.5 .5v4h4" fill="{p['W2']}" stroke="{p['GB']}" stroke-linejoin="round"/>' \
        '<path d="M4.5 7.6v5.4c0 .7 1.6 1.2 3.5 1.2s3.5-.5 3.5-1.2v-5.4z" fill="url(#cf)" stroke="#3d5f93" stroke-width=".6"/>' \
        '<path d="M4.5 10.3c0 .7 1.6 1.2 3.5 1.2s3.5-.5 3.5-1.2" fill="none" stroke="#3d5f93" stroke-width=".7"/>' \
        '<ellipse cx="8" cy="7.6" rx="3.5" ry="1.2" fill="#e3eefa" stroke="#3d5f93" stroke-width=".6"/>'
    return d, s

@icon('overlay.lock', crisp=False)
def _(p):
    d = '<linearGradient id="lk" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#fbf3c9"/><stop offset=".5" stop-color="#f6da55"/><stop offset="1" stop-color="#d19432"/></linearGradient>'
    s = '<path d="M10.2 10.5V8.9a1.8 1.8 0 0 1 3.6 0v1.6" fill="none" stroke="#6c6c6c" stroke-width="1.3"/>' \
        '<path d="M10.2 10.5V8.9a1.8 1.8 0 0 1 3.6 0v1.6" fill="none" stroke="#c8c8c8" stroke-width=".5"/>' \
        '<rect x="8.6" y="10.4" width="6.8" height="5.1" rx=".8" fill="url(#lk)" stroke="#a8721e" stroke-width=".7"/>' \
        '<circle cx="12" cy="12.5" r=".8" fill="#8a5a14"/><rect x="11.65" y="12.8" width=".7" height="1.6" fill="#8a5a14"/>'
    return d, s


@icon('keyword', crisp=False)
def _(p):
    # Keyword: blue box with text lines.
    d, s = roundbox(p, '<path d="M4 5h8M4 8h5.5M4 11h7" fill="none" stroke="#2648b7" stroke-width="1.4" stroke-linecap="round"/>')
    return d, s

@icon('command', crisp=False)
def _(p):
    # Client command: prompt in a dark console window.
    s = '<rect x=".5" y="1.5" width="15" height="13" rx="1.5" fill="#2b2b2b" stroke="#7d7d7d"/>' \
        '<path d="M3.2 5.2l3 2.8-3 2.8" fill="none" stroke="#7fe08a" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round"/>' \
        '<path d="M7.8 11h4.5" stroke="#ffffff" stroke-width="1.4" stroke-linecap="round"/>'
    return '', s

@icon('join', crisp=False)
def _(p):
    # Join condition: two tables linked by a key.
    s = f'<rect x=".5" y=".5" width="8" height="7" fill="{p['W']}" stroke="#4c6fa6"/><rect x="1" y="1" width="7" height="2" fill="#9cc4ed"/>' \
        f'<rect x="7.5" y="8.5" width="8" height="7" fill="{p['W']}" stroke="#4c6fa6"/><rect x="8" y="9" width="7" height="2" fill="#9cc4ed"/>' \
        '<path d="M4.5 7.5v4.5h3" fill="none" stroke="#e08a30" stroke-width="1.4"/><circle cx="4.5" cy="5.3" r="1.1" fill="#e08a30"/>' \
        '<circle cx="9.8" cy="12" r="1.1" fill="#e08a30"/>'
    return '', s

@icon('package', crisp=False)
def _(p):
    # Package: brown box.
    d = '<linearGradient id="pk" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#f3d39b"/><stop offset="1" stop-color="#c99650"/></linearGradient>'
    s = '<path d="M1.5 5l6.5-3.5 6.5 3.5v7l-6.5 3.5-6.5-3.5z" fill="url(#pk)" stroke="#8a6020" stroke-linejoin="round"/>' \
        '<path d="M1.5 5l6.5 3.5 6.5-3.5M8 8.5v7" fill="none" stroke="#8a6020" stroke-linejoin="round"/>' \
        '<path d="M4.8 3.2l6.5 3.6v2.4" fill="none" stroke="#fff3d8" stroke-width="1.2"/>'
    return d, s

os.makedirs('svg', exist_ok=True)
out = {}
for theme, p in PAL.items():
    for name, (fn, crisp) in ICONS.items():
        defs, body = fn(p)
        defs = defs.format(**p) if '{' in defs else defs
        svg = ('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 16 16" width="SIZE" height="SIZE"'
               + (' shape-rendering="crispEdges"' if crisp else '') + '>' + (f'<defs>{defs}</defs>' if defs else '') + body + '</svg>')
        fname = name + ('_dark' if theme == 'dark' else '')
        open(f'svg/{fname}.svg', 'w').write(svg.replace('SIZE', '16'))
        out[f'{name}|{theme}'] = svg
json.dump(out, open('svgs.json', 'w'))
print(len(out))
