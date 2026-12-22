using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace SpaceMercsVibed 
{
    public static class YamlGameLoader
    {
        private static readonly IDeserializer Deserializer = new DeserializerBuilder()
            .WithTypeConverter(new ActionTypeConverter())
            .IgnoreUnmatchedProperties()   // tolerant of extra keys in YAML
            // .IgnoreFields()            // uncomment if you ever want to ignore fields
            .Build();

        /// <summary>
        /// Load a single object of type T from a YAML file.
        /// </summary>
        public static T LoadFromFile<T>(string filePath)
        {
            var yaml = File.ReadAllText(filePath);
            return Deserializer.Deserialize<T>(yaml);
        }

        /// <summary>
        /// Load a list of objects. The YAML root may be a sequence or a single mapping.
        /// </summary>
        public static List<T> LoadListFromFile<T>(string filePath)
        {
            var yaml = File.ReadAllText(filePath);
            // Try list first; fall back to single item
            try
            {
                return Deserializer.Deserialize<List<T>>(yaml) ?? new List<T>();
            }
            catch
            {
                var single = Deserializer.Deserialize<T>(yaml);
                return single != null ? new List<T> { single } : new List<T>();
            }
        }

        /// <summary>
        /// Load every *.yaml / *.yml file in a directory (and optionally sub-directories)
        /// into a flat list of T. Each file is expected to contain one object or a list.
        /// </summary>
        public static List<T> LoadAllFromDirectory<T>(
            string directory,
            SearchOption searchOption = SearchOption.TopDirectoryOnly,
            string searchPattern = "*.yaml")
        {
            if (!Directory.Exists(directory))
                throw new DirectoryNotFoundException(directory);

            var results = new List<T>();

            var files = Directory.EnumerateFiles(directory, searchPattern, searchOption)
                .Concat(Directory.EnumerateFiles(directory, "*.yml", searchOption));

            foreach (var file in files.Distinct())
            {
                try
                {
                    results.AddRange(LoadListFromFile<T>(file));
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException(
                        $"Failed to load YAML from '{file}': {ex.Message}", ex);
                }
            }

            return results;
        }

        // Convenience helpers
        public static List<GameEvent>       LoadGameEvents(string dir)       => LoadAllFromDirectory<GameEvent>(dir);
        public static List<CardTemplate>     LoadMissionCards(string dir)     => LoadAllFromDirectory<CardTemplate>(dir);
        public static List<MissionTemplate> LoadMissionTemplates(string dir) => LoadAllFromDirectory<MissionTemplate>(dir);

        public static List<ShipWeaponType> LoadShipWeaponTypes(string dir) => LoadAllFromDirectory<ShipWeaponType>(dir);
        public static List<ShipWeapon> LoadShipWeapons(string dir) => LoadAllFromDirectory<ShipWeapon>(dir);
        public static List<ShipModule> LoadShipModules(string dir) => LoadAllFromDirectory<ShipModule>(dir);

        public static List<ShipType> LoadShipTypes(string dir) => LoadAllFromDirectory<ShipType>(dir);
    }
}