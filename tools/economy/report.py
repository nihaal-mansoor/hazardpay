"""Runs every study for docs/ECONOMY-PLAN.html and writes the numbers to tools/economy/results.json (about 30 s, 4 processes)."""
import copy, json, os, sys
from multiprocessing import Pool
import sim
from sim import *

def but(**kw):
    r = copy.deepcopy(PLAN); r.update(kw); return r
RULES = {
    "plan": PLAN, "today": TODAY,
    "no bill": but(bill=False), "flat tiers": but(tiers={r: 1 for r in range(1, 6)}), "hearts 1500": but(heart={r: 1500 for r in range(1, 6)}),
    "old quota": but(quotas=None, base=650, growth=1.9), "no licence fee": but(licence={}), "final notice": but(notice=True), "old crew": but(crew=CREW_QUOTA), "keep licences": but(keep_licences=True),
}
def career_job(a):
    key, rule, player, crew, n, knob, seed = a
    sim.KNOB.update(dict(time=1.0, danger=1.0, bed=4, value=1.0)); sim.KNOB.update(knob)
    rng, out = random.Random(seed), dict(total=[], runs=[], win=[], cyc=[], gap=[], fails={}, region={}, left=[], items=[], n=n)
    for _ in range(n):
        total, runs = career(rng, RULES[rule], PLAYERS[player], crew, cap_hours=60)
        if total is None: continue
        w = runs[-1]
        out["total"].append(total); out["runs"].append(len(runs)); out["win"].append(w["hours"]); out["cyc"].append(len(w["cycles"]))
        ts = sorted(e[0] for e in w["events"] if e[1] != "benefit") + [w["hours"]]
        out["gap"].append(max(b - a for a, b in zip(ts, ts[1:])) * 60)
        out["left"].append(w["cycles"][-1]["credits"]); out["items"].append(len({b["item"] for b in w["buys"]}))
        for r in runs:
            for k, v in r["by_region"].items(): out["region"][k] = out["region"].get(k, 0) + v
            if not r["won"]:
                c = len(r["cycles"]); out["fails"][c] = out["fails"].get(c, 0) + 1
    return key, out
def run_job(a):
    key, rule, player, hours, n = a
    sim.KNOB.update(dict(time=1.0, danger=1.0, bed=4, value=1.0))
    rng = random.Random(11); rs = [play_run(rng, RULES[rule], PLAYERS[player], hours) for _ in range(n)]
    rows, buys, wish = [], {}, {}
    for c in range(1, 9):
        x = [r["cycles"][c - 1] for r in rs if len(r["cycles"]) >= c]
        if len(x) < n * .05: break
        q = lambda f, p: round(pct([y[f] for y in x], p))
        rows.append(dict(c=c, share=len(x) / n, quota=quota(RULES[rule], c, 1), lo=q("earned", .25), mid=q("earned", .5), hi=q("earned", .75), spent=q("spent", .5), left=q("credits", .5), region=q("region", .5)))
    for r in rs:
        seen = set()
        for b in r["buys"]:
            if b["item"] in seen: continue
            seen.add(b["item"]); buys.setdefault(b["item"], []).append(b)
        for c, w in r["wish"]: wish.setdefault(c, []).append(w)
    items = [dict(item=k, share=len(v) / n, cycle=pct([b["cycle"] for b in v], .5), t=pct([b["t"] for b in v], .5), price=v[0]["price"], payback=pct([b["payback"] for b in v], .5), money=pct([b["share"] for b in v], .5)) for k, v in buys.items()]
    ends = [r for r in rs if not r["won"]]
    return key, dict(rows=rows, items=sorted(items, key=lambda i: i["t"]), won=sum(r["won"] for r in rs) / n, wish={c: pct(w, .5) for c, w in sorted(wish.items()) if len(w) > 50},
                     end_credits=pct([r["cycles"][-1]["credits"] for r in ends], .5), end_cycle=pct([len(r["cycles"]) for r in ends], .5), end_hours=pct([r["hours"] for r in ends], .5))
def summary(o):
    q = lambda k, ps: [round(pct(o[k], p), 1) if o[k] else None for p in ps]
    tot = sum(o["region"].values()) or 1
    return dict(finished=len(o["total"]) / o["n"], total=q("total", (.1, .25, .5, .75, .9)), runs=q("runs", (.1, .5, .9)), win=q("win", (.1, .5, .9)), cyc=q("cyc", (.1, .5, .9)), gap=q("gap", (.5, .9)),
                left=q("left", (.5,)), items=q("items", (.5,)), fails=dict(sorted(o["fails"].items())), region={k: round(v / tot, 3) for k, v in sorted(o["region"].items())})
def go(a): return ("career", career_job(a[1])) if a[0] == "c" else ("run", run_job(a[1]))

if __name__ == "__main__":
    jobs = [("c", ("players/" + p, "plan", p, 1, 400, {}, 5)) for p in PLAYERS]
    jobs += [("c", ("crew/%d" % c, "plan", "Average", c, 300, {}, 5)) for c in (2, 3, 4)] + [("c", ("oldcrew/%d" % c, "old crew", "Average", c, 200, {}, 5)) for c in (2, 3, 4)]
    jobs += [("c", ("without/" + k, k, "Average", 1, 250, {}, 5)) for k in ("no bill", "flat tiers", "hearts 1500", "old quota", "no licence fee", "final notice")]
    for name, k in (("Hunting 25% faster", dict(time=.75)), ("Hunting 25% slower", dict(time=1.25)), ("25% fewer deaths", dict(danger=.75)), ("25% more deaths", dict(danger=1.25)),
                    ("Buggy bed holds 6", dict(bed=6)), ("Buggy bed holds 3", dict(bed=3)), ("Organs pay 25% more", dict(value=1.25)), ("Organs pay 25% less", dict(value=.75))):
        jobs.append(("c", ("guess/" + name, "plan", "Average", 1, 250, k, 5)))
    jobs += [("r", ("run/plan", "plan", "Average", 8, 2000)), ("r", ("run/today", "today", "Average", 8, 2000))]
    jobs += [("c", ("keep/" + p, "keep licences", p, 1, 300, {}, 5)) for p in PLAYERS]
    path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "results.json")
    only = sys.argv[1:]                                       # e.g. "report.py keep run" re-runs only those studies
    out = json.load(open(path)) if only else {}
    if only: jobs = [j for j in jobs if j[1][0].split("/")[0] in only]
    with Pool(4) as pool:
        for kind, (key, o) in pool.imap(go, jobs): out[key] = summary(o) if kind == "career" else o
    json.dump(out, open(path, "w"), indent=1)
    for k, v in out.items():
        if not k.startswith("run/"): print("%-28s fin %.2f total %s runs %s win %s cyc %s gap %s left %s items %s regions %s fails %s" % (k, v["finished"], v["total"], v["runs"], v["win"], v["cyc"], v["gap"], v["left"], v["items"], v["region"], v["fails"]))
        else:
            print(k, "won %.2f" % v["won"], "end credits", v["end_credits"], "cycle", v["end_cycle"], "hours", v["end_hours"], "wish", {a: round(b, 1) for a, b in v["wish"].items()})
            for r in v["rows"]: print("  ", r)
            for i in v["items"]: print("   %-22s %4.0f%% c%d %5.2fh price %d payback %.1f money %.0f%%" % (i["item"], 100 * i["share"], i["cycle"], i["t"], i["price"], i["payback"], 100 * i["money"]))
