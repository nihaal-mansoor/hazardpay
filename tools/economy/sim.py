"""
Hazard Pay: theory model of the Planet 1 economy. It does not touch the game.

Run: "C:/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe" tools/economy/sim.py [--runs 1500] [--json out.json]

CODE   = read from the game's scripts on 2026-12-24.
GUESS  = an assumption: check it with a real playtest and change it here.
"""
import argparse, json, math, random, statistics as st

# ---------------------------------------------------------------- the clock (CODE: GameBalance)
DAYLIGHT, NIGHT = 435.0, 285.0
CREW_QUOTA = {1: 1.0, 2: 1.7, 3: 2.4, 4: 3.0}
# Night pay by the hour, averaged over the part of the night you stay for (CODE: HazardPayAt 1.2 / 1.5 / 1.8 / 2.2 / 3.0).
def night_pay(stay):
    steps, total, n = [(0.25, 1.2), (0.5, 1.5), (0.75, 1.8), (0.875, 2.2), (1.01, 3.0)], 0.0, 40
    for i in range(n):
        x = (i + 0.5) / n * stay
        total += next(m for lim, m in steps if x < lim)
    return total / n

# ---------------------------------------------------------------- organs (CODE: Organs.cs)
VALUES = (15, 40, 120, 400, 1500)
CHANCE = (1.0, 0.40, 0.08, 0.02, 0.005)
MEAN_DAY = 30 + 16 + 9.6 + 8 + 7.5
MEAN_NIGHT = 30 + 16 + 1.5 * (9.6 + 8 + 7.5)

# ---------------------------------------------------------------- regions
# dist (CODE), search = seconds to find and reach an animal (GUESS), hp (CODE for 1-2, GUESS for 3-5), danger (GUESS),
# big = share of 380 kg bodies, boss = boss health (CODE for 1-2, GUESS for 3-5), key = the item that answers this region.
REGIONS = {
    1: dict(name="The Flats",   dist=0,   search=24, hp=75,  danger=1.0, big=0.00, boss=900,  key=None),
    2: dict(name="Bloomfen",    dist=400, search=22, hp=95,  danger=1.35, big=0.35, boss=1100, key="Waders"),
    3: dict(name="The Ribs",    dist=550, search=22, hp=160, danger=1.7, big=0.55, boss=1700, key="Winch"),
    4: dict(name="Glass Dunes", dist=700, search=24, hp=220, danger=1.95, big=0.25, boss=2600, key="Quiet Boots"),
    5: dict(name="The Canopy",  dist=850, search=24, hp=320, danger=2.3, big=0.40, boss=3800, key="Gas Mask"),
}
# opener = damage of the first, unseen hit; dps in a skilled hand; near = seconds to creep into range;
# ok = chance the animal does not get away; keep = share of organ value the wound leaves; shot = ammo credits per 100 damage. (dps etc. GUESS from weapon stats)
WEAPONS = {
    "Combat Knife":  dict(opener=62,  dps=24,  near=18, ok=.74, keep=.93, shot=0),
    "Crossbow":      dict(opener=68,  dps=22,  near=12, ok=.86, keep=.92, shot=1.5),
    "Service Pistol":dict(opener=45,  dps=48,  near=10, ok=.90, keep=.84, shot=5),
    "SMG":           dict(opener=40,  dps=85,  near=9, ok=.93, keep=.78, shot=8),
    "Sniper Rifle":  dict(opener=230, dps=75,  near=6,  ok=.95, keep=.88, shot=11),
    "Assault Rifle": dict(opener=80,  dps=140, near=8,  ok=.97, keep=.80, shot=15),
}

# How much a gun protects you from whatever attacks while you hunt (GUESS).
GUARD = {"Combat Knife": 1.0, "Crossbow": .95, "Service Pistol": .82, "SMG": .62, "Sniper Rifle": .80, "Assault Rifle": .55}

# ---------------------------------------------------------------- the two rule sets
# item: price, opens (cycle needed, bosses needed), personal = every crew member needs one
TODAY = dict(
    label="Today", tiers={1: 1, 2: 1, 3: 1, 4: 1, 5: 1}, built=2, base=650, growth=1.9, bill=False, organ_night_pay=False,
    heart={r: 1500 for r in range(1, 6)}, licence={}, boss_repeat=False, big_value=1.0,
    items={
        "Hand Sled": (20, 0, 0, False), "Flashlight": (25, 0, 0, True), "Patch Kit": (25, 0, 0, True), "Plate Vest": (100, 0, 0, True),
        "Field Pack": (100, 0, 0, True), "Crossbow": (60, 0, 0, True), "Survey Tablet": (80, 1, 0, False),
        "Ship Floodlights": (150, 1, 0, False), "Service Pistol": (120, 0, 1, True),
    })
PLAN = dict(
    label="Plan", quotas=[250, 700, 1600, 3500, 7000], crew={1: 1.0, 2: 1.6, 3: 2.1, 4: 2.5}, notice=False, tiers={1: 1, 2: 1.8, 3: 3.0, 4: 5.0, 5: 8.0}, built=5, base=650, growth=1.9, bill=True, organ_night_pay=True,
    heart={1: 250, 2: 450, 3: 750, 4: 1250, 5: 2000}, licence={2: 400, 3: 1000, 4: 2200, 5: 4000}, boss_repeat=False, big_value=1.8,
    items={
        "Flashlight": (40, 0, 0, True), "Hand Sled": (60, 0, 0, False), "Patch Kit": (25, 0, 0, True), "Crossbow": (90, 0, 0, True),
        "Skinning Knife": (120, 0, 0, False), "Animal Call": (80, 0, 0, False), "Plate Vest": (120, 0, 0, True), "Field Pack": (60, 0, 0, True),
        "Survey Tablet": (180, 1, 0, False), "Bed Rails": (220, 1, 0, False), "Ship Floodlights": (150, 1, 0, False),
        "Service Pistol": (350, 0, 1, True), "Waders": (200, 0, 1, True), "Bear Trap": (180, 0, 1, False),
        "SMG": (500, 0, 2, True), "Winch": (600, 0, 2, False), "Suppressor": (300, 0, 2, True),
        "Sniper Rifle": (1400, 0, 3, True), "Quiet Boots": (700, 0, 3, True),
        "Assault Rifle": (2600, 0, 4, True), "Gas Mask": (1400, 0, 4, True),
    })

# ---------------------------------------------------------------- players (GUESS)
PLAYERS = {
    "New to shooters": dict(cap=.70, head=1.0, tau=9.0),
    "Average":         dict(cap=.85, head=2.0, tau=6.0),
    "Experienced":     dict(cap=1.0, head=5.0, tau=5.0),
}
def skill(p, hours): return p["cap"] * (1 - math.exp(-(hours + p["head"]) / p["tau"]))

COUNT_ON = {1: 0.2, 2: 0.8, 3: 1.6}   # days of average income a sensible shopper counts on with 1, 2 or 3 days left (GUESS)
KNOB = dict(time=1.0, danger=1.0, bed=4, value=1.0)   # sensitivity knobs

def weapon_of(kit):
    for w in ("Assault Rifle", "Sniper Rifle", "SMG", "Service Pistol", "Crossbow"):
        if w in kit: return w
    return "Combat Knife"

def day_model(rules, region, kit, buggy, s, crew, boss_evening=False):
    """What one day is worth on average: bodies, credits per body, running costs, deaths, and how long it takes."""
    R, w = REGIONS[region], WEAPONS[weapon_of(kit)]
    stay = 0.30 + 0.60 * s                                              # share of the night spent outside (GUESS)
    if "Flashlight" not in kit: stay *= 0.65
    light = (0.85 if "Flashlight" in kit else 0.55)
    missing = rules["built"] == 5 and R["key"] and R["key"] not in kit
    # one animal
    slow = 1.55 - 0.65 * s
    search = R["search"] * (0.72 if "Survey Tablet" in kit else 1) * (0.78 if "Animal Call" in kit else 1)
    fight = w["near"] + max(0, R["hp"] - w["opener"] * (0.5 + 0.5 * s)) / (w["dps"] * (0.45 + 0.55 * s))
    ok = min(0.98, w["ok"] * (0.70 + 0.30 * s))
    if "Bear Trap" in kit: ok = 1 - (1 - ok) * 0.65
    if "Suppressor" in kit: search *= 0.88
    load = 12 + R["big"] * (6 if "Winch" in kit else 26)
    per = ((search + fight) * slow / ok + load * (1.3 - 0.3 * s)) * KNOB["time"] * (1.25 if missing else 1)
    # getting there and back
    home = 105.0 if region == 1 else R["dist"] - 60
    if buggy and region > 1:
        cap = KNOB["bed"] - R["big"] * (0.5 if "Winch" in kit else 1.5) + (2 if "Bed Rails" in kit else 0)
        trip = 2 * home / 11.0 + 25
        fuel = 2 * home / 11.0 / 300 * 40
    elif buggy:
        cap, trip, fuel = KNOB["bed"] + (2 if "Bed Rails" in kit else 0), 2 * home / 9.0 + 20, 3
    else:
        cap = 2 if "Hand Sled" in kit else 1
        trip = home / 6.0 + home / (3.6 if "Hand Sled" in kit else 3.85)
        fuel = 0
        if "Hauler Frame" in kit: cap += 1
    cap = max(1, cap)
    unload = 10
    cost_each = per / crew ** 0.80 + trip / cap + unload / crew ** 0.8
    day_bodies = DAYLIGHT / cost_each
    night_time = NIGHT * stay * light - (170 if boss_evening else 0)
    night_bodies = max(0, night_time) / cost_each
    supply = 14 + 25 * (1 if crew == 1 else 1.4)
    k = min(1, supply / max(1e-6, day_bodies + night_bodies))
    day_bodies, night_bodies = day_bodies * k, night_bodies * k
    # what a body pays
    nick = (0.42 - 0.34 * s) * (0.45 if "Skinning Knife" in kit else 1)
    keep = w["keep"] * (1 - 0.5 * nick)
    mass = 1 + R["big"] * (rules["big_value"] - 1)
    tier = rules["tiers"][region] * mass * KNOB["value"] * 1.05
    np = night_pay(stay) if rules["organ_night_pay"] else 1.0
    # running costs
    trips = (day_bodies + night_bodies) / cap
    ammo = (day_bodies + night_bodies) * R["hp"] / 100 * w["shot"] / ok
    patch = 25 * (0.5 + 0.5 * R["danger"]) * crew if "Patch Kit" in kit else 0
    # danger
    out = (DAYLIGHT + 2.2 * NIGHT * stay) / 60
    risk = 0.075 * R["danger"] * (1.35 - 1.1 * s) * KNOB["danger"]
    risk *= (0.72 if "Plate Vest" in kit else 1) * (0.78 if "Patch Kit" in kit else 1) * (0.93 if "Field Pack" in kit else 1)
    risk *= GUARD[weapon_of(kit)]
    risk *= (0.9 if "Ship Floodlights" in kit else 1) * (1.4 if missing else 1)
    deaths = min(2.5, risk * out / 5) * crew * (1 - 0.13 * (crew - 1))   # GUESS: a crew covers each other
    real = DAYLIGHT + NIGHT * stay + 200 + 15 * min(12, day_bodies + night_bodies) * 0.6 + 40 * (crew - 1)
    return dict(day=day_bodies, night=night_bodies, keep=keep, tier=tier, np=np, cost=trips * fuel + ammo + patch, deaths=deaths, real=real, each=cost_each, cap=cap)

def quota(rules, cycle, crew):
    q = rules.get("quotas")
    solo = (q[cycle - 1] if cycle <= len(q) else q[-1] * 1.6 ** (cycle - len(q))) if q else rules["base"] * rules["growth"] ** (cycle - 1)
    return round(solo * rules.get("crew", CREW_QUOTA)[crew])

def expected(rules, region, kit, buggy, s, crew, cycle):
    m = day_model(rules, region, kit, buggy, s, crew)
    gross = m["tier"] * m["keep"] * (m["day"] * MEAN_DAY + m["night"] * MEAN_NIGHT * m["np"])
    fee = max(40, 0.08 * quota(rules, cycle, 1))
    per_body = m["tier"] * m["keep"] * MEAN_DAY
    lost = m["deaths"] * (fee * (1 if crew == 1 else 0.5) + 0.5 * per_body * min(m["cap"], 4) + 100 / m["each"] * per_body)
    return gross - m["cost"] - lost

def best_region(rules, opened, kit, buggy, s, crew, cycle):
    top = min(opened, rules["built"])
    options = [r for r in range(1, top + 1) if buggy or r <= 2]
    return max(options, key=lambda r: expected(rules, r, kit, buggy, s, crew, cycle))

def roll(rng, night):
    m = 1.5 if night else 1.0
    v = 2 * VALUES[0]
    if rng.random() < CHANCE[1]: v += VALUES[1]
    for i in (2, 3, 4):
        if rng.random() < CHANCE[i] * m: v += VALUES[i]
    jackpot = v >= 1500
    return v * rng.uniform(0.7, 1.4), jackpot

def poisson(rng, lam):
    if lam <= 0: return 0
    limit, k, p = math.exp(-lam), 0, 1.0
    while True:
        p *= rng.random()
        if p <= limit: return k
        k += 1

def boss_odds(region, kit, s, wounds, crew=1):
    R, w = REGIONS[region], WEAPONS[weapon_of(kit)]
    secs = R["boss"] * (1 + 0.6 * (crew - 1)) * wounds / (w["dps"] * (0.45 + 0.55 * s) * crew ** 0.85)   # GUESS: boss health +60% per extra player
    rate = 0.0125 * (1.25 - 0.95 * s) * (1 + 0.30 * (region - 1)) * KNOB["danger"]
    rate *= (0.72 if "Plate Vest" in kit else 1) * (0.78 if "Patch Kit" in kit else 1)
    if R["key"] and R["key"] not in kit: rate *= 1.35
    return math.exp(-secs * rate), secs

def play_run(rng, rules, player, hours, crew=1, max_cycles=14, open_at_start=1):
    """One run from 0 credits to the last boss or a missed quota. Returns the result and how long it took."""
    credits, paid, cycle, opened, buggy = 0.0, 0.0, 1, open_at_start, True   # CODE: issued at the first landing
    kit, lost_guns, wounds, bosses = set(), [], 1.0, 0
    notice = rules.get("notice", False)
    t, events, buys, cycles, jackpots, deaths_total = 0.0, [(0.0, "start")], [], [], 0, 0
    by_region, wish = {}, []
    while True:
        Q = quota(rules, cycle, crew)
        earned = spent = 0.0
        start_credits, start_t = credits, t
        lead_region = 1
        for day in range(1, 4):
            s = skill(player, hours + t)
            region = best_region(rules, opened, kit, buggy, s, crew, cycle)
            wished = False
            # ---- shopping: the best payback you can afford without endangering the quota
            while True:
                region = best_region(rules, opened, kit, buggy, s, crew, cycle)
                base = expected(rules, region, kit, buggy, s, crew, cycle)
                left = 4 - day
                options, all_wants = [], []
                for name, (price, need_c, need_b, personal) in rules["items"].items():
                    if name in kit or cycle - 1 < need_c or bosses < need_b: continue
                    if name == "Crossbow" and t == 0: continue
                    if name in WEAPONS and list(WEAPONS).index(name) <= list(WEAPONS).index(weapon_of(kit)): continue
                    price = price * (crew if personal else 1)
                    trial = kit | {name}
                    gain = max(expected(rules, r, trial, buggy, s, crew, cycle) for r in range(1, min(opened, rules["built"]) + 1) if buggy or r <= 2) - base
                    if (name in WEAPONS or name in ("Plate Vest", "Patch Kit") or name == REGIONS[min(bosses + 1, 5)]["key"]) and bosses < rules["built"]:      # a better weapon also wins the boss
                        target = min(bosses + 1, 5)
                        gain += 0.5 * (boss_odds(target, trial, s, wounds, crew)[0] - boss_odds(target, kit, s, wounds, crew)[0]) * (rules["heart"][target] + 2.5 * base)   # winning the boss = the heart and a richer region (GUESS)
                    if gain <= 0: continue
                    if price / gain < 9: all_wants.append((0, name, price))
                    if price > credits: continue
                    if rules["bill"]: safe = credits - price + COUNT_ON[left] * (base + gain) >= Q
                    else: safe = max(0, paid - price) + COUNT_ON[left] * (base + gain) >= Q
                    if safe and price / gain < 9: options.append((price / gain, name, price, gain))
                if not wished:
                    wished = True
                    want = sum(o[2] for o in all_wants) + (rules["licence"].get(opened + 1, 0) if bosses >= opened else 0)
                    if credits > 0 and want > 0: wish.append((cycle, want / credits))
                nxt = opened + 1
                fee = rules["licence"].get(nxt)
                if fee and bosses >= opened and credits >= fee and (buggy or nxt <= 2):
                    there = expected(rules, nxt, kit, buggy, s, crew, cycle)
                    if credits - fee + COUNT_ON[left] * max(base, there) >= Q:
                        credits -= fee; spent += fee; opened = nxt
                        buys.append(dict(item="Licence: " + REGIONS[nxt]["name"], t=t, cycle=cycle, day=day, price=fee, payback=fee / max(1, there - base) if there > base else 99, share=fee / (credits + fee), again=False))
                        events.append((t, "region %d" % nxt))
                        continue
                if not options: break
                payback, name, price, gain = min(options)
                kit.add(name); credits -= price; paid = max(0, paid - price); spent += price
                buys.append(dict(item=name, t=t, cycle=cycle, day=day, price=price, payback=payback, share=price / max(1.0, credits + price), again=name in lost_guns))
                if name not in lost_guns: events.append((t, "buy " + name))
            # ---- the day
            lead_region = max(lead_region, region)
            target = bosses + 1
            odds, secs = (0, 0)
            try_boss = False
            if target <= rules["built"] and target <= opened and (buggy or target <= 2) and not (cycle == 1 and day == 1):
                odds, secs = boss_odds(target, kit, s, wounds, crew)
                try_boss = odds >= 0.5 and (day < 3 or (credits if rules["bill"] else paid) >= Q)
            elif rules["boss_repeat"] and bosses >= 1:                    # today: the same boss can be called again every night
                odds, secs = boss_odds(1, kit, s, 1.0, crew)
                try_boss = odds >= 0.45
            m = day_model(rules, region, kit, buggy, s, crew, try_boss)
            income = 0.0
            nd, nn = poisson(rng, m["day"]), poisson(rng, m["night"])
            for i in range(nd + nn):
                v, jack = roll(rng, i >= nd)
                if jack: jackpots += 1; events.append((t + m["real"] / 7200, "legendary organ"))
                income += v * m["tier"] * m["keep"] * (m["np"] if i >= nd else 1)
            fee = max(40, 0.08 * quota(rules, cycle, 1))
            d = poisson(rng, m["deaths"])
            deaths_total += d
            per = m["tier"] * m["keep"] * MEAN_DAY
            for _ in range(d):
                income -= min(income, 0.5 * per * min(m["cap"], 4) + 100 / m["each"] * per)
                f = min(credits + income, fee * (1 if crew == 1 else 0.5)); income -= f
                gun = weapon_of(kit)
                if gun != "Combat Knife" and rng.random() < 0.18:         # GUESS: you usually get the gun back from where you fell
                    kit.discard(gun); lost_guns.append(gun)
            income -= min(max(0, credits + income), m["cost"])
            if try_boss:
                income -= 70 * rules["tiers"][min(target, 5)]             # the three organs in the lure
                if rng.random() < odds:
                    if target <= rules["built"] and target <= opened:
                        bosses += 1; wounds = 1.0
                        if not rules["licence"]: opened = min(5, bosses + 1)
                        income += rules["heart"][target] * rng.uniform(0.85, 1.0)
                        events.append((t + m["real"] / 3600 * 0.8, "boss %d" % target))
                        if opened > target and not rules["licence"]: events.append((t + m["real"] / 3600, "region %d" % opened))
                    else: income += rules["heart"][1]
                else:
                    deaths_total += 1
                    wounds = max(0.35, wounds - rng.uniform(0.15, 0.4))
                    income -= min(max(0, credits + income), fee)
            credits += income; earned += income; paid += max(0, income)
            t += m["real"] / 3600
            by_region[region] = by_region.get(region, 0) + m["real"] / 3600
            if rules["built"] == 5 and bosses >= 5:
                cycles.append(dict(cycle=cycle, quota=Q, earned=earned, spent=spent, region=lead_region, start=start_credits, hours=t - start_t, credits=credits))
                return dict(won=True, hours=t, cycle=cycle, events=events, buys=buys, cycles=cycles, deaths=deaths_total, jackpots=jackpots, bosses=bosses, opened=opened, by_region=by_region, wish=wish)
        have = credits if rules["bill"] else paid
        cycles.append(dict(cycle=cycle, quota=Q, earned=earned, spent=spent, region=lead_region, start=start_credits, hours=t - start_t, credits=credits))
        if have < Q and notice and cycle < max_cycles:              # Final Notice: once a run, the company takes your best item and all your credits; same quota again
            notice = False; credits = paid = 0.0; t += 1.5 / 60
            events.append((t, "final notice"))
            if kit: kit.discard(max(kit, key=lambda n: rules["items"][n][0]))
            continue
        if have < Q or cycle >= max_cycles:
            return dict(won=False, hours=t, cycle=cycle, events=events, buys=buys, cycles=cycles, deaths=deaths_total, jackpots=jackpots, bosses=bosses, opened=opened, by_region=by_region, wish=wish, short=Q - have)
        if rules["bill"]: credits -= Q
        paid = 0.0
        if cycle == 1: events.append((t, "first quota"))
        events.append((t, "benefit"))
        cycle += 1
        t += 1.5 / 60

def career(rng, rules, player, crew=1, cap_hours=80):
    """Runs until the planet is finished: failed runs count."""
    hours, runs, known = 0.0, [], 1
    while hours < cap_hours:
        r = play_run(rng, rules, player, hours, crew, open_at_start=known)
        hours += r["hours"]; runs.append(r)
        if rules.get("keep_licences"): known = max(known, r["opened"])
        if r["won"]: return hours, runs
    return None, runs

def pct(xs, p):
    xs = sorted(xs)
    return xs[min(len(xs) - 1, int(p * len(xs)))] if xs else None

