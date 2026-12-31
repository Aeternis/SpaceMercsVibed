using System;
using System.Collections;
using System.Collections.Generic;

namespace SpaceMercsVibed
{
    // Names from GameData/pilots/generated_pilots.yaml. Callsigns already on the
    // company roster are skipped. The caller passes that set and this adds each
    // callsign it hands out, so one combat can block repeats too.
    public static class PilotNames
    {
        public static readonly List<string> FirstNames = new();
        public static readonly List<string> LastNames = new();
        public static readonly List<string> Callsigns = new();

        public static void Clear()
        {
            FirstNames.Clear();
            LastNames.Clear();
            Callsigns.Clear();
        }

        public static void Load(string path)
        {
            Clear();
            if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path))
                throw new System.IO.FileNotFoundException("Generated pilot names were not found.", path);
            object root = YamlGameLoader.LoadFromFile<object>(path);
            Collect(root);
        }

        public static HashSet<string> RosterCallsigns(CompanyRecord company)
        {
            var blocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HeroPilots.BlockCallsigns(blocked);
            if (company?.Pilots == null)
                return blocked;
            for (int i = 0; i < company.Pilots.Count; i++)
            {
                Pilot pilot = company.Pilots[i];
                if (pilot != null && !string.IsNullOrWhiteSpace(pilot.PilotCallsign))
                    blocked.Add(pilot.PilotCallsign);
            }
            return blocked;
        }

        public static void AssignNpc(NpcPilot pilot, Random random, HashSet<string> used)
        {
            if (pilot == null)
                return;
            Drawn drawn = Draw(random, used, "Jimbob", "", "");
            pilot.Callsign = drawn.Callsign;
            pilot.FirstName = drawn.FirstName;
            pilot.LastName = drawn.LastName;
        }

        public static Drawn Draw(Random random, HashSet<string> used, string callFallback, string firstFallback, string lastFallback)
        {
            string callsign = PickCallsign(random, used, callFallback);
            if (used != null && !string.IsNullOrEmpty(callsign))
                used.Add(callsign);
            return new Drawn(callsign, PickAny(random, FirstNames, firstFallback), PickAny(random, LastNames, lastFallback));
        }

        static string PickCallsign(Random random, HashSet<string> used, string prefix)
        {
            var open = new List<string>();
            for (int i = 0; i < Callsigns.Count; i++)
            {
                string name = Callsigns[i];
                if (string.IsNullOrWhiteSpace(name))
                    continue;
                if (used != null && used.Contains(name))
                    continue;
                open.Add(name);
            }
            if (open.Count == 0)
                return Fallback(prefix, used);
            if (random == null)
                return open[0];
            return open[random.Next() % open.Count];
        }

        // Bare prefix first, matching the old Jimbob / Spiff default, then prefix plus a number.
        static string Fallback(string prefix, HashSet<string> used)
        {
            if (string.IsNullOrEmpty(prefix))
                prefix = "Jimbob";
            if (used == null || !used.Contains(prefix))
                return prefix;
            for (int n = 1; n < 10000; n++)
            {
                string candidate = prefix + n.ToString();
                if (!used.Contains(candidate))
                    return candidate;
            }
            return prefix;
        }

        static string PickAny(Random random, List<string> names, string fallback)
        {
            if (names == null || names.Count == 0)
                return fallback ?? "";
            if (random == null)
                return names[0];
            return names[random.Next() % names.Count] ?? fallback ?? "";
        }

        static void Collect(object node)
        {
            if (node is IDictionary dict)
            {
                foreach (DictionaryEntry entry in dict)
                {
                    string key = entry.Key == null ? "" : entry.Key.ToString();
                    if (key == "FirstNames")
                        AddAll(FirstNames, entry.Value);
                    else if (key == "LastNames")
                        AddAll(LastNames, entry.Value);
                    else if (key == "Callsigns")
                        AddAll(Callsigns, entry.Value);
                    else
                        Collect(entry.Value);
                }
                return;
            }
            if (node is string || node is not IEnumerable seq)
                return;
            foreach (object item in seq)
                Collect(item);
        }

        static void AddAll(List<string> dest, object node)
        {
            if (node is string text)
            {
                if (!string.IsNullOrWhiteSpace(text))
                    dest.Add(text);
                return;
            }
            if (node is not IEnumerable seq)
                return;
            foreach (object item in seq)
                AddAll(dest, item);
        }

        public readonly struct Drawn
        {
            public readonly string Callsign;
            public readonly string FirstName;
            public readonly string LastName;

            public Drawn(string callsign, string firstName, string lastName)
            {
                Callsign = callsign ?? "";
                FirstName = firstName ?? "";
                LastName = lastName ?? "";
            }
        }
    }
}
