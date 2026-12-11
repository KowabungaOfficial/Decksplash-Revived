import UnityPy, json
D="/home/claude/game/DeckSplash/Decksplash_Data/"
env = UnityPy.load(D+"resources.assets")
objs = {o.path_id: o for o in env.objects}
for pid, name in [(1156,"deck_arrows"), (1310,"truck_common001"), (1217,"wheel_common002"), (1299,"truck_N"), (432,"truck_MS"), (1235,"wheel_N"), (834, "wheel_MS"), (900, "wheel_AO")]:
    t = objs[pid].read()
    img = t.image
    img.save("ex_" + name + ".png")
    print(name, img.size, img.mode)
