import UnityPy, sys, json
D="/home/claude/game/DeckSplash/Decksplash_Data/"
env = UnityPy.load(D+"resources.assets")
for obj in env.objects:
    if obj.type.name == "TextAsset":
        d = obj.read()
        name = d.m_Name
        if "boardVisual" in name or "Inventory" in name.lower():
            print(name)
            txt = d.m_Script if isinstance(d.m_Script, str) else bytes(d.m_Script).decode('utf-8','replace')
            open("lookup.json","w").write(txt)
