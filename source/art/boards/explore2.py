import UnityPy
D="/home/claude/game/DeckSplash/Decksplash_Data/"
env = UnityPy.load(D+"resources.assets")
from collections import Counter
c = Counter(o.type.name for o in env.objects)
print(c.most_common(20))
# ResourceManager lives in globalgamemanagers
env2 = UnityPy.load(D+"globalgamemanagers")
for o in env2.objects:
    if o.type.name == "ResourceManager":
        rm = o.read_typetree()
        cont = rm["m_Container"]
        print(len(cont))
        hits = [(k, v) for k, v in cont if "customisation/inventory/deck/common/default" in k.lower() or "customisation/inventory/truck/common/default" in k.lower() or "customisation/inventory/wheel/common/default" in k.lower() or "deckthumbnails/default" in k.lower()]
        for h in hits: print(h)
        import json
        json.dump([[k, v["m_FileID"], v["m_PathID"]] for k, v in cont], open("container.json", "w"))
