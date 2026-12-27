using SpaceMMO.Shared.Economy;
using SpaceMMO.Shared.Gameplay;
using SpaceMMO.Shared.Progression;
using SpaceMMO.Shared.World;

namespace SpaceMMO.EconomySim;

/// <summary>
/// A pilot from its first minute on (<see cref="CareerPlan"/>): flies on the map that brings it the most (<see cref="PilotSim"/>),
/// learns by the server's own rules, buys what it may use as soon as it can pay (<see cref="Rig"/>), takes the quests and puts
/// their free XP into its main skill. Before it settles on a map it tries each one for a while; those tries cost it nothing.
/// What it looks for is what holds it back: money while there is something to buy, else XP.
/// </summary>
internal sealed class Career
{
    private const double Step = 1 / 60.0;
    private const double TryHours = 0.5;
    private const double ShopSeconds = 60;
    /// <summary>It goes shopping for less than a ship only this often (hours).</summary>
    private const double ShopEvery = 0.1;
    /// <summary>Maps where it is destroyed more often than this in a try are for no one who can go elsewhere.</summary>
    private const int MostDeaths = 1;
    /// <summary>After this many losses within an hour it leaves a map, for good in that ship.</summary>
    private const int LeaveAfterLosses = 3;
    private const long Reserve = 2_000;

    /// <summary>The maps a ship may choose from (and those of the ship before it).</summary>
    private static readonly Dictionary<ShipType, int[]> FightMaps = new()
    {
        [ShipType.Starter] = [101, 102],
        [ShipType.Lancer] = [101, 102, 103, 1021],
        [ShipType.Bastion] = [103, 104, 105, 401, 1041],
        [ShipType.Falcon] = [104, 105, 106, 107, 401, 402, 1061],
        [ShipType.Titan] = [106, 107, 108, 109, 402, 403, 404, 4031],
        [ShipType.Admiral] = [107, 109, 402, 403, 404, 406, 501, 502, 1091, 5022],
    };
    private static readonly Dictionary<ShipType, int[]> MineMaps = new()
    {
        [ShipType.Starter] = [101, 102, 104, 1011, 1021],
        [ShipType.Mole] = [101, 104, 401, 402, 1021],
        [ShipType.Mule] = [104, 110, 401, 402, 403, 1081, 4021],
        [ShipType.Mammoth] = [110, 402, 403, 404, 1081, 4021, 4061],
    };

    private readonly CareerPlan _plan;
    private readonly int _seed;
    private readonly SkillState _skills = new();
    private readonly QuestState _quests = new();
    private readonly List<Rig> _rigs = [];
    private readonly HashSet<int> _visited = [];
    /// <summary>Maps that cost it too many ships, by the ship it flew.</summary>
    private readonly HashSet<(ShipType, int)> _tooHard = [];
    private readonly Queue<double> _lost = new();
    private double _hour;
    private double _credits = HangarState.StarterCredits;
    private double _eter;
    private double _pilotXp;
    private int _tries;

    public List<string> Events { get; } = [];
    public List<string> Hours { get; } = [];
    public const string EventsHeader = "plan;seed;hour;kind;what;level;credits;eter;pilot_level";
    public const string HoursHeader = "plan;seed;hour;map;rig;credits;eter;earned;eter_earned;spent;eter_spent;losses;ammo;pilot_xp;pilot_level;kills;deaths;units;titanium;neon;main;ship;shield;drone";

    private Career(CareerPlan plan, int seed)
    {
        (_plan, _seed) = (plan, seed);
        _skills.Lines = plan.Lines.ToList();
        if (plan.Fights) _rigs.Add(new Rig(miner: false));
        if (plan.Mines) _rigs.Add(new Rig(miner: true));
    }

    public static Career Run(CareerPlan plan, int seed, double hours)
    {
        var career = new Career(plan, seed);
        career.Run(hours);
        return career;
    }

    private void Run(double hours)
    {
        var levels = new Dictionary<string, int>();
        double earned = 0, eterEarned = 0, spent = 0, eterSpent = 0, losses = 0, ammo = 0, kills = 0, deaths = 0, units = 0, titanium = 0, neon = 0;
        var rig = _rigs[0];
        PilotSim? flight = null;
        var map = 0;
        var loaded = AmmoType.Standard;
        double shoppedAt = -1, nextRow = 1, turnEnds = 1;
        var chosen = new Dictionary<Rig, (int Map, ShipType Ship, double At)>();
        Shop(rig); // a new pilot is at a station
        TakeQuests();
        while (_hour < hours)
        {
            if (_rigs.Count > 1 && _hour >= turnEnds)
            {
                rig = _rigs[(_rigs.IndexOf(rig) + 1) % _rigs.Count];
                turnEnds = _hour + 1;
                EndFlight();
            }
            var known = chosen.GetValueOrDefault(rig);
            var stale = known.Ship != rig.Ship || _hour - known.At > Math.Max(1, _hour * 0.1);
            if (flight is null || stale)
            {
                if (stale) chosen[rig] = known = (Choose(rig), rig.Ship, _hour);
                var best = known.Map;
                if (best != map || flight is null || loaded != AmmoCatalog.Lasers.Last(type => Requirements.Meets(_skills, Requirements.For(type))))
                {
                    EndFlight();
                    map = best;
                    loaded = AmmoCatalog.Lasers.Last(type => Requirements.Meets(_skills, Requirements.For(type)));
                    flight = new PilotSim(rig.Build(_skills, _quests), rig.Miner, map, _seed * 1000 + ++_tries, learns: true);
                    if (_visited.Add(map) && MapCatalog.NumberOf(map) == 3) QuestRules.Progress(_quests, QuestGoal.VisitMap, 3, 1);
                }
            }
            var flown = flight.Fly(Step);
            Take(flown);
            _hour += Step;
            for (var i = 0; i < flown.Deaths; i++) _lost.Enqueue(_hour);
            while (_lost.TryPeek(out var first) && first < _hour - 1) _lost.Dequeue();
            if (_lost.Count >= LeaveAfterLosses)
            {
                _tooHard.Add((rig.Ship, map));
                _lost.Clear();
                chosen.Remove(rig);
                EndFlight();
            }
            Learnt();

            if (rig.Next(_skills) is { } wanted && Affords(wanted.Cost) && (wanted.IsShip || _hour - shoppedAt > ShopEvery))
            {
                EndFlight();
                Shop(rig);
                shoppedAt = _hour;
                var home = Travel.Route(map, MapCatalog.Get(map).Towers[0].Position, 38, null);
                _hour += (ShopSeconds + 2 * home.Seconds) / 3600;
            }
            TakeQuests();
            while (_hour >= nextRow)
            {
                Row(nextRow, rig);
                nextRow++;
            }
        }

        void EndFlight()
        {
            if (flight is null) return;
            var last = flight.Fly(0);
            flight.Sell();
            Take(last);
            flight = null;
        }

        void Take(SimResult result)
        {
            // Sold in the middle of a flight or at its end: it is in the wallet.
            _credits += result.Net;
            _eter += result.NetEter;
            _pilotXp += result.PilotXp;
            earned += result.Bounty + result.Loot + result.Ore;
            eterEarned += result.Eter;
            losses += result.Losses;
            ammo += result.Ammo;
            kills += result.Kills;
            deaths += result.Deaths;
            units += result.Units;
            titanium += result.Dropped.GetValueOrDefault(MaterialType.Aegit);
            neon += result.Dropped.GetValueOrDefault(MaterialType.Lumen);
        }

        void Shop(Rig buyer)
        {
            var bought = new List<string>();
            while (buyer.Next(_skills) is { } next && Affords(next.Cost))
            {
                next.Buy();
                _credits -= next.Cost.Credits;
                _eter -= next.Cost.Eter;
                spent += next.Cost.Credits;
                eterSpent += next.Cost.Eter;
                if (next.IsShip) Note("ship", next.What, 0);
                bought.Add(next.What);
            }
            if (bought.Count > 0) Note("fit", buyer.Describe() + (buyer.Next(_skills) is null ? " (tam)" : ""), 0);
        }

        void Learnt()
        {
            foreach (var skill in _skills.Xp.Keys.ToList())
            {
                var level = _skills.Level(skill);
                if (level > levels.GetValueOrDefault(skill.ToString())) Note("skill", SkillCatalog.Get(skill).Name, level);
                levels[skill.ToString()] = level;
            }
            foreach (var item in _skills.Mastery.Keys.ToList())
            {
                var level = Mastery.Level(_skills, item);
                if (level > levels.GetValueOrDefault(item.ToString())) Note("mastery", ItemCatalog.Get(item).Name, level);
                levels[item.ToString()] = level;
            }
        }

        void Row(double hour, Rig flown) => Hours.Add(string.Join(';', _plan.Name, _seed, hour, map == 0 ? "" : MapCatalog.Get(map).Name, flown.Describe(),
            N(_credits), N(_eter), N(earned), N(eterEarned), N(spent), N(eterSpent), N(losses), N(ammo), N(_pilotXp), PilotLevels.LevelOf((long)_pilotXp),
            N(kills), N(deaths), N(units), N(titanium), N(neon), N(_skills.XpIn(flown.Miner ? SkillType.Mining : SkillType.Laser)), N(_skills.XpIn(SkillCatalog.Of(flown.Ship))),
            N(_skills.XpIn(SkillType.Shield)), N(_skills.XpIn(SkillType.DroneControl))));
    }

    private bool Affords(Payment cost) => _credits - Reserve >= cost.Credits && (cost.Eter <= 0 || _eter >= cost.Eter);

    /// <summary>The map that brought the most of what the pilot needs, tried with a copy of its skills.</summary>
    private int Choose(Rig rig)
    {
        var before = rig.Line.TakeWhile(ship => ship != rig.Ship).LastOrDefault();
        var maps = rig.Miner ? MineMaps : FightMaps;
        var next = rig.Next(_skills);
        var best = (Map: 0, Score: double.NegativeInfinity);
        foreach (var map in maps[rig.Ship].Union(maps.GetValueOrDefault(before) ?? []).Where(map => !_tooHard.Contains((rig.Ship, map))))
        {
            var hangar = Stage.Copy(rig.Build(_skills, _quests));
            var xp = Learned(hangar.Skills, rig);
            var result = new PilotSim(hangar, rig.Miner, map, _seed * 1000 + ++_tries, learns: true).Run(TryHours);
            var learned = Learned(hangar.Skills, rig) - xp;
            // Never a map that costs more than it brings.
            var score = result.Deaths > MostDeaths ? -1e12 * result.Deaths
                : result.Net < 0 ? result.Net
                : next is { Cost.Eter: > 0 } ? result.NetEter
                : next is not null || learned <= 0 ? result.Net
                : learned;
            if (score > best.Score) best = (map, score);
        }
        return best.Map;
    }

    /// <summary>What the pilot needs of XP: its main skill's and its ship's, as long as they rise.</summary>
    private static double Learned(SkillState skills, Rig rig) =>
        skills.XpIn(rig.Miner ? SkillType.Mining : SkillType.Laser) + skills.XpIn(SkillCatalog.Of(rig.Ship));

    private void TakeQuests()
    {
        foreach (var quest in QuestCatalog.All)
        {
            if (_quests.IsComplete(quest.Id))
            {
                _quests.Active.Remove(quest.Id);
                _quests.Done.Add(quest.Id);
                _credits += quest.Reward.Credits;
                _eter += quest.Reward.Eter;
                _pilotXp += quest.Reward.Xp;
                _skills.FreeXp += quest.Reward.FreeXp;
                Note("quest", quest.Title, 0);
            }
            if (!QuestRules.Accept(_quests, quest.Id).Ok) continue;
            if (quest.Goal == QuestGoal.RaiseSkill && _skills.Xp.Keys.Any(skill => _skills.Level(skill) >= quest.Arg)) _quests.Active[quest.Id] = quest.Target;
        }
        if (_skills.FreeXp >= 1)
        {
            var main = _rigs[0].Miner ? SkillType.Mining : SkillType.Laser;
            SkillRules.AddXp(_skills, main, _skills.FreeXp);
            _skills.FreeXp = 0;
        }
    }

    private void Note(string kind, string what, int level) =>
        Events.Add(string.Join(';', _plan.Name, _seed, $"{_hour:0.000}", kind, what, level, N(_credits), N(_eter), PilotLevels.LevelOf((long)_pilotXp)));

    private static string N(double value) => Math.Round(value).ToString(System.Globalization.CultureInfo.InvariantCulture);
}
