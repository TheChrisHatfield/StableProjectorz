import json
from pathlib import Path

p = Path(__file__).with_name("refcontrol_workflow.json")
d = json.loads(p.read_text(encoding="utf-8"))
nodes = {n["id"]: n for n in d["nodes"]}
# links: [link_id, from_node, from_slot, to_node, to_slot, type]
by_to = {}
for l in d["links"]:
    by_to.setdefault(l[3], []).append(l)

def safe(s):
    return str(s).encode("ascii", "replace").decode("ascii")

for n in sorted(d["nodes"], key=lambda x: x["id"]):
    print(safe(f"{n['id']:4} {n['type']:45} widgets={n.get('widgets_values')}"))

print("\n=== Interesting nodes + inbound ===")
for n in d["nodes"]:
    t = n["type"]
    if any(k in t for k in ("Reference", "Flux", "Condition", "Sampler", "Concat", "Batch", "Stitch", "VAEEncode", "Lora", "LoadImage", "Depth", "Image")):
        print(safe(f"\nNODE {n['id']} {t}"))
        for inp in n.get("inputs") or []:
            lid = inp.get("link")
            src = None
            if lid is not None:
                for l in d["links"]:
                    if l[0] == lid:
                        src_n = nodes.get(l[1])
                        src = f"{l[1]}:{src_n['type'] if src_n else '?'} slot{l[2]}"
                        break
            print(safe(f"  <- {inp.get('name')}: {src}"))
