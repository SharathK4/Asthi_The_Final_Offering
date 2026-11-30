"""ASTHI — boss-fight typography (same pack format as text_assets3): title card, subtitles for the narrator's lines, retry, ending."""
import json
src = open(__file__.replace("text_boss.py", "text_assets3.py"), encoding="utf-8").read()
exec(src[:src.index("SUBS = {")])
add("bt_vritra", render_line(CINZEL, "VRITRA", 240, 600, 0.22), 9)
add("bt_vritra_sub", render_line(CORM_I, "the serpent who swallowed the rivers", 92, 480, 0.03), 5)
add("bt_again", render_line(CINZEL, "AGAIN", 200, 560, 0.25), 8)
add("bt_rivers", render_line(CINZEL, "THE RIVERS RETURN", 150, 560, 0.16), 7)
add("bt_ch1", render_line(CORM_I, "Chapter I  ·  The First Offering", 88, 480, 0.03), 5)
SUBS = {
 "b1": "Vritra. The serpent who swallowed the rivers.",
 "b2": "Wait for it to strike.",
 "b3": "Its eye. Now.",
 "b4": "He fell... and the waters he had swallowed remembered their way home.",
 "b5": "The rivers ran again. And somewhere beyond the mountains... the next offering was already waiting.",
}
def wrap(text, n=44):
    words, lines, cur = text.split(), [], ""
    for w in words:
        if len(cur) + len(w) + 1 > n and cur: lines.append(cur); cur = w
        else: cur = (cur + " " + w).strip()
    lines.append(cur); return lines
for k, t in SUBS.items():
    add("sub_" + k, multiline(CORM_I, wrap(t), 84, 520, 0.02, 1.3), 5)
json.dump(INDEX, open(f"{OUT}/text_index_boss.json", "w"), indent=1)
print("boss text done", len(INDEX))
