"""Pool Courtyard (1.9.22): a Mediterranean villa pool - travertine, terracotta, white stucco, polished plaster ramps,
aqua pool mosaic, zellige bands, encaustic-tile team bases, marble ledges, stainless rails, cypress and bougainvillea."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from texlib import *


def encaustic(fg, bg, accent):
    """Cement-tile motif: a quatrefoil with a centre star, mirrored per tile."""
    def pat(u, v, cid, col):
        x = np.abs(u - 0.5) * 2; y = np.abs(v - 0.5) * 2
        rr = np.sqrt(x * x + y * y)
        petals = np.sqrt((x - 0.5) ** 2 + y ** 2) < 0.42
        petals |= np.sqrt(x ** 2 + (y - 0.5) ** 2) < 0.42
        corner = np.sqrt((1 - x) ** 2 + (1 - y) ** 2) < 0.34
        star = (np.abs(x) + np.abs(y) < 0.36) | (np.maximum(x, y) < 0.18)
        out = np.zeros_like(col) + hexc(bg)
        out = np.where(petals[..., None], hexc(fg), out)
        out = np.where(corner[..., None], hexc(accent), out)
        out = np.where(star[..., None], hexc(accent), out)
        ring = np.abs(rr - 0.9) < 0.035
        out = np.where(ring[..., None], hexc(fg), out)
        return out * (col / np.maximum(col.mean(axis=-1, keepdims=True), 1e-3)).clip(0.9, 1.1)
    return pat


def lane_floor(name, N=1024, seed=0):
    """Pool floor: pale aqua glass mosaic with a dark-blue lane line down the middle and a T end mark (u across)."""
    def pat(u, v, cid, col):
        return col
    cid, u, v, edge = tile_grid(N, 48, 48, 0, seed)
    pal = np.array([hexc(c) for c in ['#bfe8ee', '#a9dde6', '#d4f1f3', '#93d3df']])
    pick = per_cell(cid, seed + 1, 0, 3.999).astype(int)
    col = pal[pick] * per_cell(cid, seed + 2, 0.93, 1.05)[..., None]
    yy, xx = np.mgrid[0:N, 0:N] / N
    cx = (np.floor(xx * 48) + 0.5) / 48
    lane = np.abs(cx - 0.5) < 0.035
    col = np.where(lane[..., None], hexc('#1d3f8f') * per_cell(cid, seed + 3, 0.9, 1.05)[..., None], col)
    t = np.clip((edge - 1.0) / 1.0, 0, 1)
    col = mix(hexc('#e9eef0'), col, t)
    col = painted(col, 0.06, seed)
    h = 0.3 + 0.6 * t * bevel(edge - 1, 3)
    save_set(name, col, h, strength=3.0, smooth=mix(0.3, 0.9, t))


if __name__ == '__main__':
    veined_stone('pc_travertine', base=[(0, '#d9c8ac'), (0.5, '#e6d8bf'), (1, '#f1e7d4')], vein='#c2ab86', vein_amt=0.5, pores=0.7,
                 slabs=(2, 4), joint='#cbbb9f', seed=301, smooth=0.35, layered=True)
    square_tiles('pc_terracotta', n=5, colours=['#c4683f', '#b45a35', '#d27a4c', '#a9502f'], grout='#d8c7ad', gap=5, glaze=0.1, wonk=6,
                 seed=302, smooth=0.3, bevel_w=6, painted_amt=0.14)
    plaster('pc_stucco', stops=[(0, '#ede7dc'), (1, '#faf7f1')], trowel=0.8, seed=303, smooth=0.12, cracks=0.4, stains=0.4)
    plaster('pc_plaster', stops=[(0, '#e7e1d6'), (0.6, '#f3eee5'), (1, '#fbf8f2')], trowel=1.0, seed=304, smooth=0.55, painted_amt=0.05)
    plaster('pc_ochre', N=512, stops=[(0, '#c98b3e'), (1, '#e2ab5e')], trowel=0.8, seed=305, smooth=0.12, cracks=0.3)
    square_tiles('pc_pooltile', n=40, colours=['#2fa9bd', '#45bccc', '#1e93ab', '#62cbd8', '#a8e3ea'], weights=[4, 3, 2, 2, 0.6],
                 grout='#e8f0ee', gap=2.2, glaze=0.4, seed=306, smooth=0.92, bevel_w=2)
    lane_floor('pc_poolfloor', seed=307)
    square_tiles('pc_zellige', N=512, n=8, colours=['#1e7a5a', '#249068', '#176648', '#2fa078'], grout='#e9e3d6', gap=3, glaze=1.0,
                 wonk=4, crackle=0.6, seed=308, smooth=0.95, bevel_w=5)
    square_tiles('pc_team1', n=4, colours=['#ffffff'], grout='#ddd6c8', gap=3, glaze=0.0, seed=309, smooth=0.4, bevel_w=3,
                 pattern=encaustic('#f2a516', '#fbf3e0', '#c55a12'))
    square_tiles('pc_team2', n=4, colours=['#ffffff'], grout='#d6dadf', gap=3, glaze=0.0, seed=310, smooth=0.4, bevel_w=3,
                 pattern=encaustic('#2466c9', '#eef3fa', '#0f2f6e'))
    veined_stone('pc_marble', base=[(0, '#e8e8ea'), (1, '#fbfbfc')], vein='#8c8f98', vein_amt=0.7, slabs=(1, 1), seed=311, smooth=0.85)
    clay('pc_pot', c='#c0653c', seed=312, bands=1.0)
    brushed_metal('pc_steel', c='#cfd3d8', seed=313)
    foliage('pc_cypress', dark='#13261a', mid='#24452b', light='#4b7344', seed=314, count=3600)
    plaster('pc_agave', N=512, stops=[(0, '#4f7f79'), (0.6, '#7aa8a0'), (1, '#b7d3c6')], trowel=1.0, seed=315, smooth=0.35, painted_amt=0.05)
    foliage('pc_bougain', dark='#1f3d22', mid='#3d6b35', light='#6b9a46', seed=316, count=2400, flowers=['#d81b7a', '#ff3c9a', '#b3126a', '#ff74b8'], flower_amt=0.75)
    square_tiles('pc_rooftile', N=512, n=6, ny=3, colours=['#b8562f', '#c4633a', '#a84a2a', '#cf7444'], grout='#6b3a26', gap=2, glaze=0, wonk=3,
                 stagger=0.5, seed=317, smooth=0.2, bevel_w=20, strength=8)
    from lagoon import stripes
    stripes('pc_cushion', '#1d3557', '#f6f1e7', 5, seed=318)
    plaster('pc_canvas', N=512, stops=[(0, '#efe6d3'), (1, '#f8f2e4')], trowel=0.1, seed=319, smooth=0.1)
    gravel = None
    from sandcastle import sand
    sand('pc_gravel', N=512, stops=[(0, '#bdb6aa'), (1, '#e9e5dc')], ripple=0, pebbles=2.5, seed=320)
    wood_planks('pc_beam', N=512, rows=3, min_len=0.98, max_len=0.98, early='#8a5a36', late='#5e3a22', tint_var=0.08, gap=2, gap_col='#2a1a10', nails=False, seed=321, smooth=0.3, knots=0.3, ring_freq=2.0)
    contact(['pc_travertine', 'pc_terracotta', 'pc_stucco', 'pc_plaster', 'pc_ochre', 'pc_pooltile', 'pc_poolfloor', 'pc_zellige',
             'pc_team1', 'pc_team2', 'pc_marble', 'pc_pot', 'pc_steel', 'pc_cypress', 'pc_agave', 'pc_bougain', 'pc_rooftile', 'pc_gravel'],
            '/tmp/pc_contact.jpg', 200)
