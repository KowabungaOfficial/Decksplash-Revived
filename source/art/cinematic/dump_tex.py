import UnityPy
D = "/home/claude/game/DeckSplash/Decksplash_Data/"
env = UnityPy.load(D + "resources.assets")
want = {468: 'VFX_Splats', 663: 'Splatter_256', 669: 'SplatImpactx4_256', 1004: 'VFX_Splash_512', 1047: 'VFX_paintBlobs512', 1257: 'VFX_paintBlobs', 673: 'VFX_TrailLines', 750: 'VFX_Trail_Tile', 545: 'UI_splat_LRG', 1259: 'HUD_Splat', 445: 'VFX_ElectricTrails'}
for o in env.objects:
    if o.path_id in want:
        t = o.read()
        im = t.image
        im.save('/home/claude/work/cine/g_%s.png' % want[o.path_id])
        print(want[o.path_id], im.size, im.mode)
