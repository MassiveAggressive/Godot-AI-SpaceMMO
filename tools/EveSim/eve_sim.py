"""Rough model of six EVE Online play styles, for docs/EVE-OYNANIS-RAPORU.md.

This is NOT EVE: it is a Monte Carlo model of what a pilot's hours look like. Every input is tagged
[S] sourced (see the report's source list) or [A] assumed. Amounts are in million ISK.
Pilots play 2 hours a day, so skill training (real time) and played hours advance together.

    python3 tools/EveSim/eve_sim.py            tables of the report
    python3 tools/EveSim/eve_sim.py --json     the same numbers as JSON
"""
import json
import math
import random
import statistics as st
import sys

HOURS, HOURS_PER_DAY, RUNS = 180, 2.0, 400
CHECKPOINTS = (1, 5, 10, 30, 60, 100, 180)
STATES = ("idle", "routine", "tense", "fight", "social")

# [S] Jita sell prices, 26 Dec 2026 (Rifter 27 Nov, Drake 20 Dec).
PRICE = dict(Rifter=0.274, Venture=0.2175, Heron=0.5195, Vexor=11.41, Drake=51.72, Retriever=47.2,
             Raven=155.7, Hulk=197.6, Ishtar=120.0, Astero=83.98)
# [A] price of the modules fitted to it.
FIT = dict(Rifter=8, Venture=1.5, Heron=3, Vexor=15, Drake=30, Retriever=10, Raven=100, Hulk=60, Ishtar=100, Astero=60)
# [S] days of training until the hull can be flown, EVE University Wiki (no implants, Omega clone).
HULL_DAYS = dict(Vexor=0.80, Drake=1.89, Raven=3.87, Retriever=8.98, Hulk=50.95, Ishtar=63.4, Astero=0.75)
# The ship a pilot goes back to when the lost one cannot be bought again.
STEP_DOWN = dict(Raven="Drake", Drake="Vexor", Vexor="Rifter", Hulk="Retriever", Retriever="Venture", Ishtar="Vexor", Astero="Heron")
# [A] days until it is flown well enough for its job (weapon, tank and support skills).
READY_DAYS = dict(Vexor=3, Drake=10, Raven=30, Retriever=9, Hulk=51, Ishtar=63.4, Astero=12)


class Pilot:
    def __init__(self, rng, danger=1.0, equal_loot=False, wealth=0.0):
        self.rng, self.danger, self.equal_loot = rng, danger, equal_loot
        self.hour, self.isk, self.earned, self.ship = 0.0, wealth, 0.0, None
        self.minutes = dict.fromkeys(STATES, 0.0)
        self.events, self.losses, self.unlocked, self.curve = [], [], {}, []

    @property
    def day(self):
        return self.hour / HOURS_PER_DAY

    def spend(self, **minutes):
        for state, value in minutes.items():
            self.minutes[state] += value
        self.hour += sum(minutes.values()) / 60
        self.curve.append((self.hour, self.earned))

    def earn(self, amount):
        self.isk += amount
        self.earned += amount

    def chance(self, p):
        return self.rng.random() < p

    def event(self, kind):
        self.events.append((self.hour, kind))

    def fly(self, ship):
        """Buys and changes to a ship once it is trained for and its price leaves a tenth in hand."""
        cost = PRICE[ship] + FIT[ship]
        if self.ship == ship or self.day < READY_DAYS.get(ship, 0) or self.isk < cost * 1.1:
            return False
        self.isk -= cost
        self.ship = ship
        self.unlocked.setdefault(ship, self.hour)
        self.event("ship")
        return True

    def lose(self, cargo=0.0, refund=0.0):
        """Hull and modules are gone; [S] an uninsured hull still pays 40% of its material value."""
        cost = PRICE[self.ship] * 0.6 + FIT[self.ship]
        cost = cost * (1 - refund)
        before = at(self.curve, self.hour - 10)
        rate = (self.earned - before) / min(10.0, max(self.hour, 1.0))
        self.losses.append((self.hour, cost + cargo, (cost + cargo) / max(rate, 0.1)))
        if self.isk >= cost:
            self.isk -= cost
        else:
            self.isk += PRICE[self.ship] * 0.4
            self.ship = STEP_DOWN.get(self.ship, self.ship)
        self.event("loss")


def between(p, low, high):
    return p.rng.uniform(low, high)


def mission(p):
    p.ship = "Rifter"
    while p.hour < HOURS:
        if p.hour < 5:  # [A] the career agents pay 10 in the first five hours
            p.earn(1)
            p.spend(idle=7, routine=22, social=1)
            continue
        # [S] standing 1 / 3 / 5 opens level 2 / 3 / 4; [A] the hours it takes.
        if p.hour >= 40 and p.ship == "Drake":
            p.fly("Raven")
        elif p.hour >= 14 and p.ship == "Vexor":
            p.fly("Drake")
        elif p.hour >= 4 and p.ship == "Rifter":
            p.fly("Vexor")
        # [S] 1, 2-4, 5-10, level 4 60-90 without a special fit; [A] a new level 4 pilot 30-60.
        rate = {"Rifter": (0.8, 1.2), "Vexor": (2, 4), "Drake": (5, 10),
                "Raven": (60, 90) if p.hour > 120 else (30, 60)}[p.ship]
        p.earn(between(p, *rate) / 2)
        p.spend(idle=7, routine=20.5, tense=1.5, fight=0, social=1)
        if p.chance(0.005 * p.danger):  # [A] one ship per 100 hours, usually a mistake
            p.lose()
        if p.chance(0.01):  # [A] a valuable drop
            p.event("jackpot")


def miner(p):
    p.ship = "Venture"
    while p.hour < HOURS:
        if p.ship == "Venture":
            p.fly("Retriever")
        elif p.ship == "Retriever":
            p.fly("Hulk")
        # [S] 2-4; "difficult to earn much more than 10" alone in high-sec; T2 without boosts 15-22.
        rate = {"Venture": (2, 4), "Retriever": (7, 10), "Hulk": (15, 22)}[p.ship]
        p.earn(between(p, *rate) / 2)
        p.spend(idle=4, routine=24.5, tense=0.5, social=1)
        if p.ship != "Venture" and p.chance(0.005 * p.danger):  # [A] ganked once per 100 hours
            p.lose()


def explorer(p):
    p.ship, cargo, sites, held = "Heron", 0.0, 0, 0
    while p.hour < HOURS:
        if p.hour < 3:  # [S] about 1 per high-sec site, 3 an hour
            p.earn(between(p, 0.5, 1.5))
            p.spend(idle=6, routine=14)
            continue
        if p.ship == "Heron" and p.isk > 400:
            p.fly("Astero")
        # [S] a null-sec site is worth 2-50, 25 on average, up to 130; 30-50 an hour for a new pilot.
        loot = 24.0 if p.equal_loot else min(130.0, max(2.0, p.rng.lognormvariate(math.log(16), 0.95)))
        p.spend(idle=9, tense=22, routine=3, fight=0.5)
        sites += 1
        risk = (0.18 if sites <= 10 else 0.06) * p.danger  # [S] "will die your first couple times"; [A] the rate
        if p.chance(risk):
            p.lose(cargo=cargo)
            cargo, held = 0.0, 0
            p.spend(idle=20)
            continue
        if p.chance(0.12 * min(1, p.danger) if p.danger else 0):  # [A]
            p.event("escape")
        if loot >= 60:
            p.event("jackpot")
        cargo, held = cargo + loot, held + 1
        if held >= 5:  # [A] sells after five sites
            p.spend(idle=22, tense=8)
            p.earn(cargo)
            cargo, held = 0.0, 0


def trader(p):
    p.isk = 10.0  # [A] what the career agents and a few hauls leave
    while p.hour < HOURS:
        if p.hour < 5:
            p.earn(1.5)
            p.spend(idle=18, routine=12)
            continue
        # [A] the whole curve: no source gives a trader's income.
        mean = 0.08 if p.isk < 100 else 0.05 if p.isk < 500 else 0.03 if p.isk < 2000 else 0.015
        change = p.rng.gauss(mean, mean * 0.9)
        p.earn(p.isk * change)
        p.spend(idle=10, routine=65, social=45)
        if change < -mean * 0.25:
            p.losses.append((p.hour, -change * p.isk, 0.0))
            p.event("loss")
        elif change > mean * 2.3:
            p.event("jackpot")


def hunter(p):
    p.ship, fights = "Rifter", 0
    p.isk = 20.0
    while p.hour < HOURS:
        # [A] faction warfare points turned into ISK while hunting; the 2026 guide's 200-260 is for a tuned pilot.
        low, high = (3, 10) if p.hour < 10 else (15, 40) if p.hour < 60 else (40, 90)
        p.earn(between(p, low, high) / 2)
        p.spend(idle=9, routine=5, tense=12, fight=0, social=1)
        if not p.chance(0.5 if p.hour < 40 else 0.7):  # [A]; [S] a veteran group pilot: two kills an hour
            p.spend(idle=3)
            continue
        fights += 1
        p.spend(fight=3)
        win = 0.15 + 0.30 * min(1, fights / 100)  # [A]
        roll = p.rng.random()
        if roll < win:
            p.earn(3)
            p.event("kill")
        elif roll < win + 0.15:
            p.event("escape")
        elif p.danger:
            p.lose()


def corporation(p):
    p.ship, night = "Rifter", 0
    while p.hour < HOURS:
        if p.hour < 10:
            p.earn(between(p, 1, 3) / 2)
            p.spend(idle=8, routine=20, social=2)
            continue
        if p.ship == "Rifter":
            p.isk = max(p.isk, 30)  # [S] corporations hand out ships; [A] the first cruiser is one of them
            p.fly("Vexor")
        elif p.ship == "Vexor":
            p.fly("Ishtar")
        if int(p.day) % 7 in (2, 5):  # [A] two fleet nights a week, half of them find a fight
            night += 1
            p.spend(idle=50, social=35, tense=15)
            if p.chance(0.5):
                p.spend(fight=20)
                p.event("fleet")
                if p.chance(0.25 * p.danger):
                    p.lose(refund=0.8)  # [S] corporations replace ships lost in fleets; [A] the share
            else:
                p.spend(idle=20)
            continue
        # [S] null-sec ratting 25+, 50-90 in a good ship
        p.earn((between(p, 50, 90) if p.ship == "Ishtar" else between(p, 20, 35)) / 2)
        p.spend(idle=5, routine=17, tense=3, social=5)
        if p.chance(0.01 * p.danger):  # [A]
            p.lose()
        elif p.chance(0.03 * min(1, p.danger)):  # [A]
            p.event("escape")


STYLES = dict(mission=mission, miner=miner, explorer=explorer, trader=trader, hunter=hunter, corporation=corporation)


def at(curve, hour):
    last = 0.0
    for h, value in curve:
        if h > hour:
            break
        last = value
    return last


def simulate(style, runs=RUNS, seed=1, **options):
    pilots = []
    for run in range(runs):
        p = Pilot(random.Random(f"{style}-{seed}-{run}"), **options)
        STYLES[style](p)
        pilots.append(p)
    total = [sum(p.minutes.values()) for p in pilots]
    # A new ship is progress, not a story; everything else that is marked is a story.
    stories = [[h for h, kind in p.events if kind != "ship"] for p in pilots]
    gaps = [max(b - a for a, b in zip([0.0] + s, s + [p.hour])) for s, p in zip(stories, pilots)]
    late = [(at(p.curve, HOURS) - at(p.curve, HOURS - 60)) / 60 for p in pilots]
    share = lambda f: round(100 * st.mean(f))
    q = lambda values, x: sorted(values)[int(x * (len(values) - 1))]
    kinds = {k: round(st.mean(sum(1 for _, e in p.events if e == k) for p in pilots), 1)
             for k in ("kill", "loss", "escape", "jackpot", "fleet")}
    blocks = [at(p.curve, h + 10) - at(p.curve, h) for p in pilots for h in range(60, 180, 10)]
    costs = [c for p in pilots for _, _, c in p.losses] or [0.0]
    ships = {s for p in pilots for s in p.unlocked}
    return dict(
        earned={h: round(st.median(at(p.curve, h) for p in pilots), 1) for h in CHECKPOINTS},
        spread180=[round(q([at(p.curve, HOURS) for p in pilots], x)) for x in (0.1, 0.9)],
        per_hour_late=round(st.median(late), 1),
        ships={s: (round(st.median(p.unlocked[s] for p in pilots if s in p.unlocked)),
                   share([s in p.unlocked for p in pilots])) for s in ships},
        time={s: share([p.minutes[s] / t for p, t in zip(pilots, total)]) for s in STATES},
        stories_per_10h=round(st.mean(len(s) / p.hour * 10 for s, p in zip(stories, pilots)), 1),
        longest_gap=round(st.median(gaps), 1), kinds=kinds,
        first_30h_losses=round(st.mean(sum(h <= 30 for h, *_ in p.losses) for p in pilots), 1),
        biggest_loss=round(st.median(max([c for _, c, _ in p.losses], default=0) for p in pilots)),
        loss_in_hours=[round(q(costs, x), 1) for x in (0.5, 0.9)],
        ten_hours=[round(q(blocks, x)) for x in (0.1, 0.5, 0.9)])


def main():
    result = {name: simulate(name) for name in STYLES}
    result["explorer_variants"] = {
        "base": simulate("explorer"), "no danger": simulate("explorer", danger=0.0),
        "equal loot": simulate("explorer", equal_loot=True),
        "neither": simulate("explorer", danger=0.0, equal_loot=True)}
    result["danger_sensitivity"] = {f: {n: simulate(n, runs=150, danger=f)["stories_per_10h"] for n in STYLES} for f in (0.5, 2.0)}
    if "--json" in sys.argv:
        print(json.dumps(result, indent=1))
        return
    for name, r in result.items():
        if name == "danger_sensitivity":
            print(name, r)
        elif name == "explorer_variants":
            for label, v in r.items():
                print(label, {k: v[k] for k in ("per_hour_late", "stories_per_10h", "longest_gap", "ten_hours", "kinds")})
        else:
            print(name, *(f"\n   {k}: {v}" for k, v in r.items()))


if __name__ == "__main__":
    main()
