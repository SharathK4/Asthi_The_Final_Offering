"""Thin Higgsfield Cloud helper with a spend ledger (budget is small — every paid call is logged).
Usage from other scripts:  from hf import run, upload
"""
import os, json, time, datetime, requests

ROOT = r"C:/Users/Sharath/OneDrive/Desktop/Asthi_VR"
LEDGER = f"{ROOT}/Docs/higgsfield_ledger.jsonl"

def _key():
    for line in open(f"{ROOT}/.secrets/api_keys.env", encoding="utf-8"):
        if line.startswith("HIGGSFIELD_API_KEY="):
            return line.split("=", 1)[1].strip()
    raise KeyError("HIGGSFIELD_API_KEY")

os.environ["HF_KEY"] = _key()
import higgsfield_client  # noqa: E402  (reads HF_KEY)

def upload(path):
    return higgsfield_client.upload_file(path)

def run(model, arguments, est_usd, note, out_dir, stem):
    """Submit, wait, download every output. Logs model/args/estimate/result to the ledger."""
    os.makedirs(out_dir, exist_ok=True)
    t0 = time.time()
    entry = {"time": datetime.datetime.now().isoformat(timespec="seconds"), "model": model, "est_usd": est_usd, "note": note,
             "arguments": {k: v for k, v in arguments.items()}}
    try:
        ctl = higgsfield_client.submit(model, arguments=arguments)       # never auto-retried: a retry could double-charge
    except Exception as e:
        entry["error"] = "submit: " + repr(e)[:500]
        open(LEDGER, "a", encoding="utf-8").write(json.dumps(entry) + "\n")
        raise
    rid = ctl.request_id
    entry["request_id"] = rid
    open(LEDGER + ".pending", "a", encoding="utf-8").write(json.dumps({"request_id": rid, "model": model, "note": note}) + "\n")
    res = wait(rid)
    if res is None:
        entry["error"] = "request did not complete"
        open(LEDGER, "a", encoding="utf-8").write(json.dumps(entry) + "\n")
        raise RuntimeError(f"request {rid} failed")
    entry["seconds"] = round(time.time() - t0, 1)
    files = []
    urls = []
    for k in ("images", "videos"):
        for it in (res.get(k) or []):
            urls.append(it["url"] if isinstance(it, dict) else it)
    for k in ("image", "video"):
        v = res.get(k)
        if v: urls.append(v["url"] if isinstance(v, dict) else v)
    for i, u in enumerate(urls):
        ext = os.path.splitext(u.split("?")[0])[1] or ".bin"
        p = os.path.join(out_dir, f"{stem}_{i}{ext}")
        open(p, "wb").write(requests.get(u, timeout=600).content)
        files.append(p)
    entry["files"] = files
    entry["raw_keys"] = list(res.keys())
    open(LEDGER, "a", encoding="utf-8").write(json.dumps(entry) + "\n")
    return files, res

def wait(rid, timeout=3600):
    """Poll a request id until it finishes; transient network errors are retried (polling is free)."""
    t0 = time.time()
    while time.time() - t0 < timeout:
        try:
            st = higgsfield_client.status(request_id=rid)
            name = type(st).__name__
            if name == "Completed":
                for _ in range(5):
                    try: return higgsfield_client.result(request_id=rid)
                    except Exception: time.sleep(5)
            if name in ("Failed", "NSFW", "Cancelled"):
                print("request", rid, name); return None
        except Exception as e:
            print("poll retry:", repr(e)[:120])
        time.sleep(6)
    return None

def spent():
    if not os.path.exists(LEDGER): return 0.0
    return sum(json.loads(l).get("est_usd", 0) for l in open(LEDGER, encoding="utf-8") if l.strip() and "error" not in json.loads(l))
