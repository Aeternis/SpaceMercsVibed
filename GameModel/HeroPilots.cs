using System;
using System.Collections.Generic;
using System.IO;

namespace SpaceMercsVibed
{
    // One entry from GameData/pilots/hero_pilots.yaml. The same fields live on Pilot.
    public class HeroPilot
    {
        public string Callsign = "";
        public string FirstName = "";
        public string LastName = "";
        public int StartingXp = 0;
        public string BaseBehavior = "";
        public List<string> Traits = new();
        public List<string> StartingBehaviors = new();
        public List<string> PilotingEffects = new();

        public Pilot CreatePilot()
        {
            Pilot pilot = new Pilot(Callsign ?? "", FirstName ?? "", LastName ?? "", StartingXp, 0);
            pilot.StartingXp = StartingXp;
            pilot.BaseBehavior = BaseBehavior ?? "";
            pilot.Traits = Copy(Traits);
            pilot.StartingBehaviors = Copy(StartingBehaviors);
            pilot.PilotingEffects = Copy(PilotingEffects);

            int baseBehavior = NpcPilot.AI_ROOKIE;
            if (!string.IsNullOrWhiteSpace(BaseBehavior))
                NpcPilot.TryParseBehavior(BaseBehavior, out baseBehavior);
            pilot.Behaviors.Clear();
            pilot.Behaviors.Add(baseBehavior);
            if (StartingBehaviors != null)
            {
                for (int i = 0; i < StartingBehaviors.Count; i++)
                {
                    string name = StartingBehaviors[i];
                    if (string.IsNullOrWhiteSpace(name))
                        continue;
                    if (!NpcPilot.TryParseBehavior(name, out int extra))
                        continue;
                    if (!pilot.Behaviors.Contains(extra))
                        pilot.Behaviors.Add(extra);
                }
            }
            pilot.Behaviors.Sort();
            pilot.DefaultBehavior = baseBehavior;
            return pilot;
        }

        static List<string> Copy(List<string> source)
        {
            var copy = new List<string>();
            if (source == null)
                return copy;
            for (int i = 0; i < source.Count; i++)
            {
                if (source[i] != null)
                    copy.Add(source[i]);
            }
            return copy;
        }
    }

    // Hired once per run. The company save keeps the callsigns. Death does not clear them,
    // and refusing the event never adds one, so that event can be offered again.
    public static class HeroPilots
    {
        public static readonly List<HeroPilot> All = new();

        public static void Clear()
        {
            All.Clear();
        }

        public static void Load(string path)
        {
            Clear();
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                throw new FileNotFoundException("Hero pilots were not found.", path);

            List<HeroPilot> loaded = YamlGameLoader.LoadListFromFile<HeroPilot>(path);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (loaded == null)
                return;
            for (int i = 0; i < loaded.Count; i++)
            {
                HeroPilot hero = loaded[i];
                if (hero == null)
                    continue;
                hero.Callsign = hero.Callsign == null ? "" : hero.Callsign.Trim();
                if (hero.Callsign.Length == 0)
                    throw new InvalidDataException("A hero pilot is missing a callsign.");
                if (!seen.Add(hero.Callsign))
                    throw new InvalidDataException("Hero pilot '" + hero.Callsign + "' is listed more than once.");
                if (hero.Traits == null)
                    hero.Traits = new List<string>();
                if (hero.StartingBehaviors == null)
                    hero.StartingBehaviors = new List<string>();
                if (hero.PilotingEffects == null)
                    hero.PilotingEffects = new List<string>();
                RequireBehavior(hero.Callsign, hero.BaseBehavior, true);
                for (int b = 0; b < hero.StartingBehaviors.Count; b++)
                    RequireBehavior(hero.Callsign, hero.StartingBehaviors[b], false);
                All.Add(hero);
            }
        }

        // PopulateSideEffects clears the company effect map, so this runs after that
        // and before event YAML is read. The key is "Gain Hero " plus the callsign.
        public static void RegisterEffects()
        {
            for (int i = 0; i < All.Count; i++)
            {
                HeroPilot hero = All[i];
                if (hero == null || string.IsNullOrWhiteSpace(hero.Callsign))
                    continue;
                string callsign = hero.Callsign;
                EffectRegistry.CompanyLevelEffects["Gain Hero " + callsign] = company => Gain(company, callsign);
            }
        }

        public static void BlockCallsigns(HashSet<string> used)
        {
            if (used == null)
                return;
            for (int i = 0; i < All.Count; i++)
            {
                string callsign = All[i]?.Callsign;
                if (!string.IsNullOrWhiteSpace(callsign))
                    used.Add(callsign);
            }
        }

        public static bool IsHired(CompanyRecord company, string callsign)
        {
            if (company?.HiredHeroes == null || string.IsNullOrWhiteSpace(callsign))
                return false;
            for (int i = 0; i < company.HiredHeroes.Count; i++)
            {
                if (string.Equals(company.HiredHeroes[i], callsign, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        // True when this event, or one it leads to, would grant a hero already hired this run.
        public static bool OffersHiredHero(GameEvent ev, CompanyRecord company)
        {
            return Walk(ev, company, new HashSet<GameEvent>());
        }

        public static HeroPilot Find(string callsign)
        {
            if (string.IsNullOrWhiteSpace(callsign))
                return null;
            for (int i = 0; i < All.Count; i++)
            {
                HeroPilot hero = All[i];
                if (hero != null && string.Equals(hero.Callsign, callsign, StringComparison.OrdinalIgnoreCase))
                    return hero;
            }
            return null;
        }

        public static void Gain(CompanyRecord company, string callsign)
        {
            if (company == null || string.IsNullOrWhiteSpace(callsign) || IsHired(company, callsign))
                return;
            HeroPilot hero = Find(callsign);
            if (hero == null)
                return;

            Pilot pilot = hero.CreatePilot();
            if (company.HiredHeroes == null)
                company.HiredHeroes = new List<string>();
            company.HiredHeroes.Add(hero.Callsign);
            EffectRegistry.RegisterEffect("Obtained pilot: " + pilot.PilotCallsign, EffectRegistry.POSITIVE_RESULT);
            if (company.ActiveMission != null)
            {
                if (company.ActiveMission.Reward == null)
                    company.ActiveMission.Reward = new RewardCollection();
                company.ActiveMission.Reward.Add(pilot);
            }
            else
            {
                if (company.Pilots == null)
                    company.Pilots = new List<Pilot>();
                company.Pilots.Add(pilot);
            }
        }

        static bool Walk(GameEvent ev, CompanyRecord company, HashSet<GameEvent> seen)
        {
            if (ev == null || !seen.Add(ev))
                return false;
            if (ev.Choices != null)
            {
                for (int i = 0; i < ev.Choices.Count; i++)
                {
                    CardChoice choice = ev.Choices[i];
                    if (choice?.SideEffects == null)
                        continue;
                    for (int s = 0; s < choice.SideEffects.Count; s++)
                    {
                        if (HeroGainCallsign(choice.SideEffects[s], out string callsign) && IsHired(company, callsign))
                            return true;
                    }
                }
            }
            return Walk(ev.SequentialEvent, company, seen);
        }

        static bool HeroGainCallsign(string key, out string callsign)
        {
            const string prefix = "Gain Hero ";
            callsign = "";
            if (string.IsNullOrWhiteSpace(key) || !key.StartsWith(prefix, StringComparison.Ordinal))
                return false;
            callsign = key.Substring(prefix.Length).Trim();
            return callsign.Length > 0;
        }

        static void RequireBehavior(string callsign, string name, bool allowEmpty)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                if (allowEmpty)
                    return;
                throw new InvalidDataException("Hero pilot '" + callsign + "' has a blank behavior.");
            }
            if (!NpcPilot.TryParseBehavior(name, out _))
                throw new InvalidDataException("Hero pilot '" + callsign + "' has unknown behavior '" + name.Trim() + "'.");
        }
    }
}
