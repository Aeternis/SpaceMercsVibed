using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace SpaceMercsVibed
{
    public enum DatasphereCategory
    {
        Ships = 0,
        Modules = 1,
        Weapons = 2
    }

    public readonly struct DatasphereRow
    {
        public DatasphereRow(string key, string label)
        {
            Key = key ?? "";
            Label = string.IsNullOrWhiteSpace(label) ? Key : label;
        }

        public string Key { get; }
        public string Label { get; }
    }

    public sealed class DatasphereSnapshot
    {
        public int[] Percent { get; } = new int[3];
        public List<DatasphereRow>[] Rows { get; } = new List<DatasphereRow>[3];
    }

    // One codex for every run. Plain UTF-8 JSON, not the base64 used by .SAV files.
    public static class DatasphereLibrary
    {
        public const string FileName = "Datasphere.DAS";

        // Typed ship constructors record the hull and its mounted gear. Preview copies turn this off.
        public static bool Recording = true;

        static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        static readonly UTF8Encoding Utf8 = new(false);

        public static string FilePath => Path.Combine(SaveLibrary.Folder, FileName);

        public static void EnsureFile()
        {
            try
            {
                Directory.CreateDirectory(SaveLibrary.Folder);
                if (File.Exists(FilePath))
                    return;
                Write(Empty());
            }
            catch (Exception)
            {
            }
        }

        public static void NoteWeapon(string name)
        {
            Note(DatasphereCategory.Weapons, name);
        }

        public static void NoteWeapon(ShipWeapon weapon)
        {
            if (weapon == null)
                return;
            NoteWeapon(weapon.Name);
        }

        public static void NoteModule(string name)
        {
            Note(DatasphereCategory.Modules, name);
        }

        public static void NoteModule(ShipModule module)
        {
            if (module == null)
                return;
            NoteModule(module.Name);
        }

        public static void Observe(Ship ship)
        {
            if (!Recording || ship == null)
                return;
            try
            {
                LoadStatus status = TryLoad(out FileDto doc);
                if (status == LoadStatus.Failed)
                    return;
                bool changed = TryAdd(doc.Ships, ship.Identifier, ShipType.AllShipTypes);
                if (ship.components != null)
                {
                    for (int i = 0; i < ship.components.Count; i++)
                    {
                        ShipComponent part = ship.components[i];
                        if (part == null)
                            continue;
                        if (part.Weapons != null)
                        {
                            for (int w = 0; w < part.Weapons.Count; w++)
                            {
                                ShipWeapon weapon = part.Weapons[w];
                                if (weapon != null)
                                    changed |= TryAdd(doc.Weapons, weapon.Name, ShipWeapon.AllWeapons);
                            }
                        }
                        if (part.Modules != null)
                        {
                            for (int m = 0; m < part.Modules.Count; m++)
                            {
                                ShipModule module = part.Modules[m];
                                if (module != null)
                                    changed |= TryAdd(doc.Modules, module.Name, ShipModule.AllShipModules);
                            }
                        }
                    }
                }
                if (changed)
                    Write(doc);
            }
            catch (Exception)
            {
            }
        }

        // A schematic for the codex. It does not record the hull or its default gear.
        public static Ship CatalogCopy(ShipType type)
        {
            if (type == null)
                return null;
            bool previous = Recording;
            Recording = false;
            try
            {
                return new Ship(type);
            }
            catch (Exception)
            {
                return null;
            }
            finally
            {
                Recording = previous;
            }
        }

        public static DatasphereSnapshot Read()
        {
            LoadStatus status = TryLoad(out FileDto doc);
            if (status != LoadStatus.Ok)
                doc = Empty();
            var snap = new DatasphereSnapshot();
            snap.Rows[(int)DatasphereCategory.Ships] = ShipRows(doc.Ships);
            snap.Rows[(int)DatasphereCategory.Modules] = NamedRows(doc.Modules, ShipModule.AllShipModules);
            snap.Rows[(int)DatasphereCategory.Weapons] = NamedRows(doc.Weapons, ShipWeapon.AllWeapons);
            snap.Percent[(int)DatasphereCategory.Ships] = Percent(snap.Rows[0].Count, ShipType.AllShipTypes != null ? ShipType.AllShipTypes.Count : 0);
            snap.Percent[(int)DatasphereCategory.Modules] = Percent(snap.Rows[1].Count, ShipModule.AllShipModules != null ? ShipModule.AllShipModules.Count : 0);
            snap.Percent[(int)DatasphereCategory.Weapons] = Percent(snap.Rows[2].Count, ShipWeapon.AllWeapons != null ? ShipWeapon.AllWeapons.Count : 0);
            return snap;
        }

        static void Note(DatasphereCategory category, string key)
        {
            try
            {
                LoadStatus status = TryLoad(out FileDto doc);
                if (status == LoadStatus.Failed)
                    return;
                bool changed = category switch
                {
                    DatasphereCategory.Ships => TryAdd(doc.Ships, key, ShipType.AllShipTypes),
                    DatasphereCategory.Modules => TryAdd(doc.Modules, key, ShipModule.AllShipModules),
                    _ => TryAdd(doc.Weapons, key, ShipWeapon.AllWeapons)
                };
                if (changed)
                    Write(doc);
            }
            catch (Exception)
            {
            }
        }

        static int Percent(int discovered, int total)
        {
            if (total <= 0 || discovered <= 0)
                return 0;
            if (discovered > total)
                discovered = total;
            return discovered * 100 / total;
        }

        static bool TryAdd<T>(List<string> list, string key, Dictionary<string, T> catalog)
        {
            if (list == null || catalog == null || string.IsNullOrEmpty(key) || !catalog.ContainsKey(key))
                return false;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], key, StringComparison.Ordinal))
                    return false;
            }
            list.Add(key);
            return true;
        }

        static List<DatasphereRow> ShipRows(List<string> keys)
        {
            var rows = new List<DatasphereRow>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (keys == null || ShipType.AllShipTypes == null)
                return rows;
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                if (string.IsNullOrEmpty(key) || !seen.Add(key))
                    continue;
                if (!ShipType.AllShipTypes.TryGetValue(key, out ShipType type) || type == null)
                    continue;
                rows.Add(new DatasphereRow(key, type.Name));
            }
            rows.Sort((a, b) => string.Compare(a.Label, b.Label, StringComparison.OrdinalIgnoreCase));
            return rows;
        }

        static List<DatasphereRow> NamedRows<T>(List<string> keys, Dictionary<string, T> catalog) where T : class
        {
            var rows = new List<DatasphereRow>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (keys == null || catalog == null)
                return rows;
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                if (string.IsNullOrEmpty(key) || !seen.Add(key) || !catalog.ContainsKey(key))
                    continue;
                rows.Add(new DatasphereRow(key, key));
            }
            rows.Sort((a, b) => string.Compare(a.Label, b.Label, StringComparison.OrdinalIgnoreCase));
            return rows;
        }

        enum LoadStatus
        {
            Missing,
            Ok,
            Corrupt,
            Failed
        }

        sealed class FileDto
        {
            public List<string> Ships { get; set; } = new();
            public List<string> Modules { get; set; } = new();
            public List<string> Weapons { get; set; } = new();
        }

        static FileDto Empty()
        {
            return new FileDto();
        }

        static LoadStatus TryLoad(out FileDto doc)
        {
            doc = Empty();
            try
            {
                if (!File.Exists(FilePath))
                    return LoadStatus.Missing;
                string json = File.ReadAllText(FilePath, Utf8);
                FileDto parsed = JsonSerializer.Deserialize<FileDto>(json, JsonOptions);
                if (parsed == null)
                    return LoadStatus.Corrupt;
                parsed.Ships ??= new List<string>();
                parsed.Modules ??= new List<string>();
                parsed.Weapons ??= new List<string>();
                doc = parsed;
                return LoadStatus.Ok;
            }
            catch (JsonException)
            {
                return LoadStatus.Corrupt;
            }
            catch (Exception)
            {
                return LoadStatus.Failed;
            }
        }

        static void Write(FileDto doc)
        {
            Directory.CreateDirectory(SaveLibrary.Folder);
            if (doc.Ships == null)
                doc.Ships = new List<string>();
            if (doc.Modules == null)
                doc.Modules = new List<string>();
            if (doc.Weapons == null)
                doc.Weapons = new List<string>();
            string temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(doc, JsonOptions), Utf8);
            File.Move(temp, FilePath, true);
        }
    }
}
