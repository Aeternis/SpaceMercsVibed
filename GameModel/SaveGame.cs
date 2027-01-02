using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace SpaceMercsVibed
{
    public sealed class SaveEntry
    {
        public string Name = "";
        public string Path = "";
        public DateTime Saved;
        public string Company = "?";
        public string Mothership = "?";
        public int Day;
        public bool Readable;
    }

    public static class SaveLibrary
    {
        const int Version = 1;
        const int MaxStemLength = 64;
        const string Extension = ".SAV";

        static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        public static string Folder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Saved Games", "SpaceMercs");

        public static bool HasAny()
        {
            try
            {
                if (!Directory.Exists(Folder))
                    return false;
                foreach (string _ in Directory.EnumerateFiles(Folder, "*" + Extension))
                    return true;
                return false;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        public static List<SaveEntry> List()
        {
            var entries = new List<SaveEntry>();
            string[] files;
            try
            {
                if (!Directory.Exists(Folder))
                    return entries;
                files = Directory.GetFiles(Folder, "*" + Extension);
            }
            catch (IOException)
            {
                return entries;
            }
            catch (UnauthorizedAccessException)
            {
                return entries;
            }

            Array.Sort(files, (a, b) => File.GetLastWriteTime(b).CompareTo(File.GetLastWriteTime(a)));
            for (int i = 0; i < files.Length; i++)
                entries.Add(Describe(files[i]));
            return entries;
        }

        public static bool TryStem(string typed, out string stem)
        {
            stem = "";
            if (typed == null)
                return false;
            string text = typed.Trim();
            if (text.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
                text = text.Substring(0, text.Length - Extension.Length).TrimEnd();
            if (text.Length == 0 || text.Length > MaxStemLength)
                return false;
            if (text.EndsWith(" ") || text.EndsWith("."))
                return false;
            char[] invalid = Path.GetInvalidFileNameChars();
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                for (int n = 0; n < invalid.Length; n++)
                {
                    if (c == invalid[n])
                        return false;
                }
            }
            string head = text;
            int dot = head.IndexOf('.');
            if (dot >= 0)
                head = head.Substring(0, dot);
            if (head.Length == 0 || ReservedNames.Contains(head))
                return false;
            stem = text;
            return true;
        }

        public static bool Exists(string typed)
        {
            if (!TryStem(typed, out string stem))
                return false;
            return File.Exists(FilePath(stem));
        }

        public static void Write(CompanyRecord company, string typed)
        {
            if (company == null)
                throw new ArgumentNullException(nameof(company));
            if (!TryStem(typed, out string stem))
                throw new ArgumentException("Invalid save name.");

            Directory.CreateDirectory(Folder);
            SaveFileDto dto = Capture(company);
            string json = JsonSerializer.Serialize(dto, JsonOptions);
            string encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
            File.WriteAllText(FilePath(stem), encoded);
        }

        public static CompanyRecord Read(string path)
        {
            SaveFileDto dto = Decode(path);
            if (dto.Version != Version || dto.State == null)
                throw new InvalidDataException("Unreadable save.");

            CompanyRecord fresh = new DataLoader().NewRun();
            CompanyRecord company = Restore(dto.State, fresh.Generator);
            RestoreRandom(company.Generator != null ? company.Generator.seed : null, dto.State.Random);
            return company;
        }

        static string MothershipLabel(CompanyDto state)
        {
            if (state == null)
                return "?";
            if (!string.IsNullOrWhiteSpace(state.MothershipName))
                return state.MothershipName;
            if (state.Mothership != null && !string.IsNullOrWhiteSpace(state.Mothership.Name))
                return state.Mothership.Name;
            return "?";
        }

        static string FilePath(string stem)
        {
            return Path.Combine(Folder, stem + Extension);
        }

        static SaveEntry Describe(string path)
        {
            var entry = new SaveEntry
            {
                Path = path,
                Name = Path.GetFileNameWithoutExtension(path),
                Saved = File.GetLastWriteTime(path),
                Company = "?",
                Mothership = "?",
                Readable = false
            };
            try
            {
                SaveFileDto dto = Decode(path);
                if (dto.Version == Version && dto.State != null)
                {
                    entry.Readable = true;
                    entry.Company = string.IsNullOrWhiteSpace(dto.Company) ? "?" : dto.Company;
                    entry.Mothership = MothershipLabel(dto.State);
                    entry.Day = dto.Day;
                }
            }
            catch (Exception)
            {
                entry.Readable = false;
                entry.Company = "?";
                entry.Mothership = "?";
            }
            return entry;
        }

        static SaveFileDto Decode(string path)
        {
            string encoded = File.ReadAllText(path).Trim();
            byte[] bytes = Convert.FromBase64String(encoded);
            string json = Encoding.UTF8.GetString(bytes);
            SaveFileDto dto = JsonSerializer.Deserialize<SaveFileDto>(json, JsonOptions);
            if (dto == null)
                throw new InvalidDataException("Empty save.");
            return dto;
        }

        static SaveFileDto Capture(CompanyRecord company)
        {
            var state = new CompanyDto
            {
                CurrentDay = company.CurrentDay,
                RunScore = company.RunScore,
                Credits = company.Credits,
                Morale = company.Morale,
                HangarEfficiency = company.HangarEfficiency,
                BillsDue = company.BillsDue,
                MothershipUpkeep = company.MothershipUpkeep,
                MaintenancePoints = company.MaintenanceEfficiency,
                FabricatorEfficiency = company.FabricatorEfficiency,
                LocalTravelBlocks = company.LocalTravelBlocks,
                FtlTravelBlocks = company.FtlTravelBlocks,
                ViewMissionsBlocks = company.ViewMissionsBlocks,
                DeploySquadronBlocks = company.DeploySquadronBlocks,
                RefitShipBlocks = company.RefitShipBlocks,
                RepairShipBlocks = company.RepairShipBlocks,
                OpenCommsBlocks = company.OpenCommsBlocks,
                FabricationBlocks = company.FabricationBlocks,
                StandardWeaponsFabBlocks = company.StandardWeaponsFabBlocks,
                AdvancedWeaponsFabBlocks = company.AdvancedWeaponsFabBlocks,
                LifeSupportSystems = company.LifeSupportSystems,
                AbandonmentDays = company.AbandonmentDays,
                BreakageChanceTenths = company.BreakageChanceTenths,
                BreakageDaysSinceTick = company.BreakageDaysSinceTick,
                CanTrade = company.CanTrade,
                CanTransmit = company.CanTransmit,
                CommanderName = company.CommanderName ?? "",
                MothershipName = company.MothershipName ?? "",
                Faction = company.Faction ?? "",
                Difficulty = company.Difficulty,
                ActiveMissionCard = company.ActiveMissionCard,
                ActiveEvent = company.ActiveEvent != null ? company.ActiveEvent.Title : null,
                ActiveEventChoice = company.ActiveEventChoice,
                Random = CaptureRandom(company.Generator != null ? company.Generator.seed : null)
            };

            if (company.Mothership != null)
            {
                state.Mothership = new MothershipDto
                {
                    Name = company.Mothership.Name ?? "",
                    Upkeep = company.Mothership.upkeep,
                    MothershipType = company.Mothership.MothershipType ?? ""
                };
            }

            state.Installations = CaptureInstallations(company.Installations);

            if (company.Pilots != null)
            {
                for (int i = 0; i < company.Pilots.Count; i++)
                    state.Pilots.Add(CapturePilot(company.Pilots[i]));
            }
            if (company.HiredHeroes != null)
            {
                for (int i = 0; i < company.HiredHeroes.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(company.HiredHeroes[i]))
                        state.HiredHeroes.Add(company.HiredHeroes[i]);
                }
            }
            if (company.Ships != null)
            {
                for (int i = 0; i < company.Ships.Count; i++)
                    state.Ships.Add(CaptureShip(company.Ships[i]));
            }
            if (company.WeaponInventory != null)
            {
                for (int i = 0; i < company.WeaponInventory.Count; i++)
                    state.WeaponInventory.Add(CaptureWeapon(company.WeaponInventory[i]));
            }
            if (company.ModuleInventory != null)
            {
                for (int i = 0; i < company.ModuleInventory.Count; i++)
                    state.ModuleInventory.Add(CaptureModule(company.ModuleInventory[i]));
            }
            if (company.Missions != null)
            {
                for (int i = 0; i < company.Missions.Count; i++)
                    state.Missions.Add(CaptureMission(company.Missions[i]));
            }

            state.ActiveMission = IndexOf(company.Missions, company.ActiveMission);
            state.DeployedPilots = IndexesOf(company.Pilots, company.DeployedPilots);
            state.DeployedShips = IndexesOf(company.Ships, company.DeployedShips);
            state.LastSquadronShips = SlotIndexes(company.Ships, company.LastSquadronShips);
            state.LastSquadronPilots = SlotIndexes(company.Pilots, company.LastSquadronPilots);
            state.ActiveRepair = CaptureRepair(company);
            state.PastEvents = EventTitles(company.pastEvents);

            if (company.Generator != null && company.Generator.EventsDeck != null)
                state.EventsDeck = EventTitles(company.Generator.EventsDeck);

            state.ModuleTierBlocks = new List<int>();
            company.EnsureTierBlocks();
            for (int tier = 1; tier <= 6; tier++)
                state.ModuleTierBlocks.Add(company.ModuleTierBlocks[tier]);
            if (company.ActiveFabrication != null && !string.IsNullOrEmpty(company.ActiveFabrication.Name))
            {
                state.ActiveFabrication = new FabricationDto
                {
                    Name = company.ActiveFabrication.Name,
                    Weapon = company.ActiveFabrication.Weapon,
                    DaysRemaining = company.ActiveFabrication.DaysRemaining
                };
            }

            return new SaveFileDto
            {
                Version = Version,
                Company = state.CommanderName,
                Day = state.CurrentDay,
                State = state
            };
        }

        static int RestoredBlocks(int? saved, CompanyRecord company, string effect)
        {
            if (saved.HasValue)
                return saved.Value < 0 ? 0 : saved.Value;
            return company.CountEffectBlocks(effect);
        }

        // A missing older save uses the same starting lock as a new company.
        static int RestoredBaseBlocks(int? saved, CompanyRecord company, string effect, string alias)
        {
            if (saved.HasValue)
                return saved.Value < 0 ? 0 : saved.Value;
            if (company == null)
                return 1;
            return company.StartingFabBlocks(effect, alias);
        }

        static FabricationJob RestoreFabrication(FabricationDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.Name) || dto.DaysRemaining <= 0)
                return null;
            return new FabricationJob
            {
                Name = dto.Name,
                Weapon = dto.Weapon,
                DaysRemaining = dto.DaysRemaining
            };
        }

        static CompanyRecord Restore(CompanyDto state, Generator generator)
        {
            var company = new CompanyRecord
            {
                CurrentDay = state.CurrentDay,
                RunScore = state.RunScore,
                Credits = state.Credits,
                Morale = state.Morale,
                HangarEfficiency = state.HangarEfficiency,
                BillsDue = state.BillsDue,
                MothershipUpkeep = state.MothershipUpkeep,
                MaintenanceEfficiency = state.MaintenancePoints,
                FabricatorEfficiency = state.FabricatorEfficiency,
                CanTrade = state.CanTrade,
                CanTransmit = state.CanTransmit,
                CommanderName = state.CommanderName ?? "Commander",
                MothershipName = state.MothershipName ?? "Starseeker",
                Faction = state.Faction ?? "Freelancer",
                Difficulty = state.Difficulty,
                ActiveMissionCard = state.ActiveMissionCard,
                Generator = generator
            };

            if (state.Mothership != null)
            {
                var hull = new Mothership(state.Mothership.Name ?? "", state.Mothership.MothershipType ?? "");
                hull.Name = state.Mothership.Name ?? "";
                hull.upkeep = state.Mothership.Upkeep;
                hull.MothershipType = state.Mothership.MothershipType ?? "";
                company.Mothership = hull;
            }

            if (state.Installations == null)
                company.Installations = MothershipInstallation.CloneCatalog();
            else
                company.Installations = RestoreInstallations(state.Installations);

            company.LocalTravelBlocks = RestoredBlocks(state.LocalTravelBlocks, company, CompanyRecord.RemoveLocalTravelEffect);
            company.FtlTravelBlocks = RestoredBlocks(state.FtlTravelBlocks, company, CompanyRecord.RemoveFtlTravelEffect);
            company.ViewMissionsBlocks = RestoredBlocks(state.ViewMissionsBlocks, company, CompanyRecord.RemoveViewMissionsEffect);
            company.DeploySquadronBlocks = RestoredBlocks(state.DeploySquadronBlocks, company, CompanyRecord.RemoveDeploySquadronEffect);
            company.RefitShipBlocks = RestoredBlocks(state.RefitShipBlocks, company, CompanyRecord.RemoveRefitShipEffect);
            company.RepairShipBlocks = RestoredBlocks(state.RepairShipBlocks, company, CompanyRecord.RemoveRepairShipEffect);
            company.OpenCommsBlocks = RestoredBlocks(state.OpenCommsBlocks, company, CompanyRecord.RemoveOpenCommsEffect);
            company.FabricationBlocks = RestoredBlocks(state.FabricationBlocks, company, CompanyRecord.RemoveFabricationEffect);
            company.StandardWeaponsFabBlocks = RestoredBaseBlocks(state.StandardWeaponsFabBlocks, company, CompanyRecord.RemoveStandardWeaponsFabEffect, null);
            company.AdvancedWeaponsFabBlocks = RestoredBaseBlocks(state.AdvancedWeaponsFabBlocks, company, CompanyRecord.RemoveAdvancedWeaponsFabEffect, null);
            company.EnsureTierBlocks();
            for (int tier = 1; tier <= 6; tier++)
            {
                int? savedTier = null;
                if (state.ModuleTierBlocks != null && state.ModuleTierBlocks.Count >= tier)
                    savedTier = state.ModuleTierBlocks[tier - 1];
                company.ModuleTierBlocks[tier] = RestoredBaseBlocks(savedTier, company, CompanyRecord.RemoveTierFabEffect(tier), CompanyRecord.RemoveTechFabEffect(tier));
            }
            company.ActiveFabrication = RestoreFabrication(state.ActiveFabrication);
            if (state.LifeSupportSystems.HasValue)
            {
                company.LifeSupportSystems = state.LifeSupportSystems.Value < 0 ? 0 : state.LifeSupportSystems.Value;
                company.AbandonmentDays = state.AbandonmentDays ?? -1;
            }
            else
                company.SyncLifeSupportFromInstallations();
            if (company.LifeSupportSystems > 0)
                company.AbandonmentDays = -1;
            else if (company.AbandonmentDays < 0)
                company.AbandonmentDays = CompanyRecord.AbandonmentStart;
            company.BreakageChanceTenths = state.BreakageChanceTenths < 0 ? 0 : state.BreakageChanceTenths;
            if (state.BreakageDaysSinceTick.HasValue)
                company.BreakageDaysSinceTick = state.BreakageDaysSinceTick.Value < 0 ? 0 : state.BreakageDaysSinceTick.Value;
            else
                company.BreakageDaysSinceTick = int.MaxValue;

            company.Pilots = new List<Pilot>();
            if (state.Pilots != null)
            {
                for (int i = 0; i < state.Pilots.Count; i++)
                {
                    Pilot pilot = RestorePilot(state.Pilots[i]);
                    if (pilot != null)
                        company.Pilots.Add(pilot);
                }
            }
            company.HiredHeroes = new List<string>();
            if (state.HiredHeroes != null)
            {
                for (int i = 0; i < state.HiredHeroes.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(state.HiredHeroes[i]))
                        company.HiredHeroes.Add(state.HiredHeroes[i]);
                }
            }

            company.Ships = new List<Ship>();
            if (state.Ships != null)
            {
                for (int i = 0; i < state.Ships.Count; i++)
                {
                    Ship ship = RestoreShip(state.Ships[i]);
                    if (ship != null)
                        company.Ships.Add(ship);
                }
            }

            company.WeaponInventory = new List<ShipWeapon>();
            if (state.WeaponInventory != null)
            {
                for (int i = 0; i < state.WeaponInventory.Count; i++)
                {
                    ShipWeapon weapon = RestoreWeapon(state.WeaponInventory[i], null);
                    if (weapon != null)
                        company.WeaponInventory.Add(weapon);
                }
            }

            company.ModuleInventory = new List<ShipModule>();
            if (state.ModuleInventory != null)
            {
                for (int i = 0; i < state.ModuleInventory.Count; i++)
                {
                    ShipModule module = RestoreModule(state.ModuleInventory[i], null);
                    if (module != null)
                        company.ModuleInventory.Add(module);
                }
            }

            company.Missions = new List<Mission>();
            if (state.Missions != null)
            {
                for (int i = 0; i < state.Missions.Count; i++)
                {
                    Mission mission = RestoreMission(state.Missions[i], generator);
                    if (mission != null)
                        company.Missions.Add(mission);
                }
            }

            company.ActiveMission = At(company.Missions, state.ActiveMission);
            company.DeployedPilots = Gather(company.Pilots, state.DeployedPilots);
            company.DeployedShips = Gather(company.Ships, state.DeployedShips);
            company.LastSquadronPilots = GatherSlots(company.Pilots, state.LastSquadronPilots);
            company.LastSquadronShips = GatherSlots(company.Ships, state.LastSquadronShips);
            company.pastEvents = new List<GameEvent>();
            if (state.PastEvents != null)
            {
                for (int i = 0; i < state.PastEvents.Count; i++)
                {
                    GameEvent ev = FindEvent(state.PastEvents[i]);
                    if (ev != null)
                        company.pastEvents.Add(ev);
                }
            }
            company.ActiveEvent = FindEvent(state.ActiveEvent);
            company.ActiveEventChoice = state.ActiveEventChoice;
            if (company.ActiveEvent?.Choices == null
                || company.ActiveEventChoice < 0
                || company.ActiveEventChoice >= company.ActiveEvent.Choices.Count)
                company.ActiveEventChoice = -1;
            company.ActiveRepair = RestoreRepair(company, state.ActiveRepair);

            if (generator != null && state.EventsDeck != null)
            {
                generator.EventsDeck = new List<GameEvent>();
                for (int i = 0; i < state.EventsDeck.Count; i++)
                {
                    GameEvent ev = FindEvent(state.EventsDeck[i]);
                    if (ev != null)
                        generator.EventsDeck.Add(ev);
                }
            }

            return company;
        }

        static PilotDto CapturePilot(Pilot pilot)
        {
            var dto = new PilotDto();
            if (pilot == null)
                return dto;
            dto.Callsign = pilot.PilotCallsign ?? "";
            dto.FirstName = pilot.FirstName ?? "";
            dto.LastName = pilot.LastName ?? "";
            dto.Salary = pilot.Salary;
            dto.Experience = pilot.Experience;
            dto.DefaultBehavior = pilot.DefaultBehavior;
            dto.QuirkCount = pilot.Quirks != null ? pilot.Quirks.Count : 0;
            dto.StartingXp = pilot.StartingXp;
            dto.BaseBehavior = pilot.BaseBehavior ?? "";
            CopyNames(dto.Traits, pilot.Traits);
            CopyNames(dto.StartingBehaviors, pilot.StartingBehaviors);
            CopyNames(dto.PilotingEffects, pilot.PilotingEffects);
            if (pilot.Behaviors != null)
            {
                for (int i = 0; i < pilot.Behaviors.Count; i++)
                    dto.Behaviors.Add(pilot.Behaviors[i]);
            }
            return dto;
        }

        static void CopyNames(List<string> dest, List<string> source)
        {
            if (dest == null || source == null)
                return;
            for (int i = 0; i < source.Count; i++)
            {
                if (source[i] != null)
                    dest.Add(source[i]);
            }
        }

        static Pilot RestorePilot(PilotDto dto)
        {
            if (dto == null)
                return null;
            int quirks = dto.QuirkCount < 0 ? 0 : dto.QuirkCount;
            var pilot = new Pilot(dto.Callsign ?? "", dto.FirstName ?? "", dto.LastName ?? "", dto.Experience, quirks);
            pilot.Salary = dto.Salary;
            pilot.DefaultBehavior = dto.DefaultBehavior;
            pilot.StartingXp = dto.StartingXp;
            pilot.BaseBehavior = dto.BaseBehavior ?? "";
            pilot.Traits = dto.Traits ?? new List<string>();
            pilot.StartingBehaviors = dto.StartingBehaviors ?? new List<string>();
            pilot.PilotingEffects = dto.PilotingEffects ?? new List<string>();
            pilot.Behaviors.Clear();
            if (dto.Behaviors != null)
            {
                for (int i = 0; i < dto.Behaviors.Count; i++)
                    pilot.Behaviors.Add(dto.Behaviors[i]);
            }
            if (pilot.Behaviors.Count == 0)
                pilot.Behaviors.Add(NpcPilot.AI_ROOKIE);
            return pilot;
        }

        static ShipDto CaptureShip(Ship ship)
        {
            var dto = new ShipDto();
            if (ship == null)
                return dto;
            dto.Identifier = ship.Identifier ?? "";
            dto.Name = ship.Name ?? "";
            dto.Sprite = ship.Sprite ?? "";
            dto.Shielding = ship.Shielding;
            dto.WeaponPower = ship.WeaponPower;
            dto.ComputerPower = ship.ComputerPower;
            dto.EnginePower = ship.EnginePower;
            dto.MaxWeaponPower = ship.MaxWeaponPower;
            dto.MaxComputerPower = ship.MaxComputerPower;
            dto.MaxEnginePower = ship.MaxEnginePower;
            dto.Upkeep = ship.Upkeep;
            dto.Tier = ship.Tier;
            dto.WeaponSize = ship.WeaponSize;
            dto.WeaponSlots = ship.WeaponSlots != null ? (int[])ship.WeaponSlots.Clone() : Array.Empty<int>();
            dto.Description = ship.Description ?? "";
            dto.TurnSpeed = ship.TurnSpeed;
            dto.Acceleration = ship.Acceleration;
            dto.MaxVelocity = ship.MaxVelocity;
            dto.PermanentStealthBonus = ship.PermanentStealthBonus;
            dto.PermanentAccuracyBonus = ship.PermanentAccuracyBonus;
            dto.PermanentSensorBonus = ship.PermanentSensorBonus;
            dto.PermanentShieldingBonus = ship.PermanentShieldingBonus;
            dto.PermanentEvasionBonus = ship.PermanentEvasionBonus;
            dto.PermanentFiringArcBonus = ship.PermanentFiringArcBonus;
            if (ship.EffectTags != null)
            {
                for (int i = 0; i < ship.EffectTags.Count; i++)
                {
                    if (ship.EffectTags[i] != null)
                        dto.EffectTags.Add(ship.EffectTags[i]);
                }
            }
            if (ship.Resistances != null)
            {
                foreach (KeyValuePair<ShipWeaponType, double> pair in ship.Resistances)
                {
                    if (pair.Key == null || string.IsNullOrEmpty(pair.Key.Name))
                        continue;
                    dto.Resistances[pair.Key.Name] = pair.Value;
                }
            }
            if (ship.components != null)
            {
                for (int i = 0; i < ship.components.Count; i++)
                    dto.Components.Add(CaptureComponent(ship.components[i]));
            }
            return dto;
        }

        static Ship RestoreShip(ShipDto dto)
        {
            if (dto == null)
                return null;
            var ship = new Ship
            {
                Identifier = dto.Identifier ?? "",
                Name = dto.Name ?? "",
                Sprite = dto.Sprite ?? "",
                Shielding = dto.Shielding,
                WeaponPower = dto.WeaponPower,
                ComputerPower = dto.ComputerPower,
                EnginePower = dto.EnginePower,
                MaxWeaponPower = dto.MaxWeaponPower,
                MaxComputerPower = dto.MaxComputerPower,
                MaxEnginePower = dto.MaxEnginePower,
                Upkeep = dto.Upkeep,
                Tier = dto.Tier,
                WeaponSize = dto.WeaponSize,
                WeaponSlots = dto.WeaponSlots != null ? (int[])dto.WeaponSlots.Clone() : Array.Empty<int>(),
                Description = dto.Description ?? "",
                TurnSpeed = dto.TurnSpeed,
                Acceleration = dto.Acceleration,
                MaxVelocity = dto.MaxVelocity,
                PermanentStealthBonus = dto.PermanentStealthBonus,
                PermanentAccuracyBonus = dto.PermanentAccuracyBonus,
                PermanentSensorBonus = dto.PermanentSensorBonus,
                PermanentShieldingBonus = dto.PermanentShieldingBonus,
                PermanentEvasionBonus = dto.PermanentEvasionBonus,
                PermanentFiringArcBonus = dto.PermanentFiringArcBonus
            };
            ship.EffectTags = dto.EffectTags != null ? new List<string>(dto.EffectTags) : new List<string>();
            ship.Resistances = new Dictionary<ShipWeaponType, double>();
            if (dto.Resistances != null)
            {
                foreach (KeyValuePair<string, double> pair in dto.Resistances)
                {
                    if (string.IsNullOrEmpty(pair.Key))
                        continue;
                    if (ShipWeaponType.AllWeaponTypes != null && ShipWeaponType.AllWeaponTypes.TryGetValue(pair.Key, out ShipWeaponType kind) && kind != null)
                        ship.Resistances[kind] = pair.Value;
                }
            }
            if (!string.IsNullOrEmpty(ship.Identifier)
                && ShipType.AllShipTypes != null
                && ShipType.AllShipTypes.TryGetValue(ship.Identifier, out ShipType type)
                && type != null)
            {
                ship.Archetype = type;
                ship.ShipClass = type.HullType;
                if (string.IsNullOrEmpty(ship.Sprite))
                    ship.Sprite = type.Sprite ?? "";
            }

            ship.components = new List<ShipComponent>();
            if (dto.Components == null)
                return ship;
            for (int i = 0; i < dto.Components.Count; i++)
            {
                ComponentDto partDto = dto.Components[i];
                if (partDto == null)
                {
                    ship.components.Add(null);
                    continue;
                }
                var part = new ShipComponent(string.IsNullOrEmpty(partDto.Name) ? "Component" : partDto.Name, partDto.Slots);
                part.PartOf = ship;
                part.Armor = partDto.Armor;
                part.MaxArmor = partDto.MaxArmor;
                part.Structure = partDto.Structure;
                part.MaxStructure = partDto.MaxStructure;
                part.Destroyed = partDto.Destroyed;
                part.MunitionHardpoints = partDto.MunitionHardpoints;
                int hardpoints = partDto.WeaponHardpoints;
                if (hardpoints == 0)
                {
                    int counted = Ship.CountHardpoints(ship.WeaponSlots, i);
                    if (counted > 0)
                        hardpoints = counted;
                }
                part.WeaponHardpoints = hardpoints < 0 ? 0 : hardpoints;
                part.Modules = new List<ShipModule>();
                part.Weapons = new List<ShipWeapon>();
                if (partDto.Modules != null)
                {
                    for (int m = 0; m < partDto.Modules.Count; m++)
                    {
                        ShipModule module = RestoreModule(partDto.Modules[m], part);
                        if (module != null)
                            part.Modules.Add(module);
                    }
                }
                if (partDto.Weapons != null)
                {
                    for (int w = 0; w < partDto.Weapons.Count; w++)
                    {
                        ShipWeapon weapon = RestoreWeapon(partDto.Weapons[w], part);
                        if (weapon != null)
                            part.Weapons.Add(weapon);
                    }
                }
                ship.components.Add(part);
            }
            return ship;
        }

        static ComponentDto CaptureComponent(ShipComponent part)
        {
            var dto = new ComponentDto();
            if (part == null)
                return dto;
            dto.Name = part.Name ?? "";
            dto.Slots = part.Slots;
            dto.WeaponHardpoints = part.WeaponHardpoints;
            dto.MunitionHardpoints = part.MunitionHardpoints;
            dto.Armor = part.Armor;
            dto.MaxArmor = part.MaxArmor;
            dto.Structure = part.Structure;
            dto.MaxStructure = part.MaxStructure;
            dto.Destroyed = part.Destroyed;
            if (part.Modules != null)
            {
                for (int i = 0; i < part.Modules.Count; i++)
                    dto.Modules.Add(CaptureModule(part.Modules[i]));
            }
            if (part.Weapons != null)
            {
                for (int i = 0; i < part.Weapons.Count; i++)
                    dto.Weapons.Add(CaptureWeapon(part.Weapons[i]));
            }
            return dto;
        }

        static ModuleDto CaptureModule(ShipModule module)
        {
            var dto = new ModuleDto();
            if (module == null)
                return dto;
            dto.Name = module.Name ?? "";
            dto.CriticalHits = module.CriticalHits;
            dto.Broken = module.Broken;
            dto.PowerSpent = module.PowerWasSpent;
            dto.TagsOnShip = module.TagsWereApplied;
            if (module.OnRemove != null)
            {
                for (int i = 0; i < module.OnRemove.Count; i++)
                {
                    if (module.OnRemove[i] != null)
                        dto.OnRemove.Add(module.OnRemove[i]);
                }
            }
            return dto;
        }

        static ShipModule RestoreModule(ModuleDto dto, ShipComponent home)
        {
            if (dto == null || string.IsNullOrEmpty(dto.Name))
                return null;
            if (ShipModule.AllShipModules == null || !ShipModule.AllShipModules.TryGetValue(dto.Name, out ShipModule template) || template == null)
                return null;
            ShipModule module = template.Clone();
            module.Adopt(home, dto.CriticalHits, dto.Broken, dto.PowerSpent, dto.TagsOnShip, dto.OnRemove);
            return module;
        }

        static WeaponDto CaptureWeapon(ShipWeapon weapon)
        {
            var dto = new WeaponDto();
            if (weapon == null)
                return dto;
            dto.Name = weapon.Name ?? "";
            dto.CriticalHits = weapon.CriticalHits;
            dto.Destroyed = weapon.Destroyed;
            dto.Ammunition = weapon.Ammunition;
            dto.PowerSpent = weapon.PowerWasSpent;
            return dto;
        }

        static ShipWeapon RestoreWeapon(WeaponDto dto, ShipComponent home)
        {
            if (dto == null || string.IsNullOrEmpty(dto.Name))
                return null;
            if (ShipWeapon.AllWeapons == null || !ShipWeapon.AllWeapons.TryGetValue(dto.Name, out ShipWeapon template) || template == null)
                return null;
            ShipWeapon weapon = template.Clone();
            weapon.Adopt(home, dto.CriticalHits, dto.Destroyed, dto.Ammunition, dto.PowerSpent);
            return weapon;
        }

        static MissionDto CaptureMission(Mission mission)
        {
            var dto = new MissionDto();
            if (mission == null)
                return dto;
            dto.Name = mission.Name ?? "";
            dto.Description = mission.Description ?? "";
            dto.Pay = mission.Pay;
            dto.BasePay = mission.BasePay;
            dto.Failed = mission.Failed;
            dto.FailureFee = mission.FailureFee;
            dto.Difficulty = mission.Difficulty;
            dto.Duration = mission.Duration;
            dto.MaxShips = mission.MaxShips;
            dto.DayPosted = mission.DayPosted;
            dto.DayExpires = mission.DayExpires;
            dto.NumCards = mission.NumCards;
            dto.CombatCount = mission.CombatCount;
            dto.ReportedCombatMin = mission.ReportedCombatMin;
            dto.ReportedCombatMax = mission.ReportedCombatMax;
            if (mission.Reward != null)
            {
                dto.Rewarded = mission.Reward.rewarded;
                dto.RewardCredits = mission.Reward.credits;
                if (mission.Reward.weapons != null)
                {
                    for (int i = 0; i < mission.Reward.weapons.Count; i++)
                        dto.RewardWeapons.Add(CaptureWeapon(mission.Reward.weapons[i]));
                }
                if (mission.Reward.modules != null)
                {
                    for (int i = 0; i < mission.Reward.modules.Count; i++)
                        dto.RewardModules.Add(CaptureModule(mission.Reward.modules[i]));
                }
                if (mission.Reward.pilots != null)
                {
                    for (int i = 0; i < mission.Reward.pilots.Count; i++)
                        dto.RewardPilots.Add(CapturePilot(mission.Reward.pilots[i]));
                }
                if (mission.Reward.ships != null)
                {
                    for (int i = 0; i < mission.Reward.ships.Count; i++)
                        dto.RewardShips.Add(CaptureShip(mission.Reward.ships[i]));
                }
            }
            if (mission.CardDeck != null)
            {
                for (int i = 0; i < mission.CardDeck.Count; i++)
                {
                    MissionCard card = mission.CardDeck[i];
                    var cardDto = new CardDto();
                    if (card != null)
                    {
                        cardDto.Name = card.Name ?? "";
                        cardDto.Title = card.Title ?? "";
                        cardDto.Text = card.Text ?? "";
                        cardDto.AdvancesDay = card.AdvancesDay;
                        cardDto.ResolvedIndex = card.ResolvedIndex;
                    }
                    dto.Cards.Add(cardDto);
                }
            }
            return dto;
        }

        static Mission RestoreMission(MissionDto dto, Generator generator)
        {
            if (dto == null)
                return null;
            var mission = new Mission
            {
                Name = dto.Name ?? "",
                Description = dto.Description ?? "",
                Pay = dto.Pay,
                BasePay = dto.BasePay,
                Failed = dto.Failed,
                FailureFee = dto.FailureFee,
                Difficulty = dto.Difficulty,
                Duration = dto.Duration,
                MaxShips = dto.MaxShips,
                DayPosted = dto.DayPosted,
                DayExpires = dto.DayExpires,
                NumCards = dto.NumCards,
                CombatCount = dto.CombatCount ?? 0,
                ReportedCombatMin = dto.ReportedCombatMin ?? 0,
                ReportedCombatMax = dto.ReportedCombatMax ?? 0
            };
            mission.Reward.rewarded = dto.Rewarded;
            mission.Reward.credits = dto.RewardCredits;
            if (dto.RewardWeapons != null)
            {
                for (int i = 0; i < dto.RewardWeapons.Count; i++)
                {
                    ShipWeapon weapon = RestoreWeapon(dto.RewardWeapons[i], null);
                    if (weapon != null)
                        mission.Reward.weapons.Add(weapon);
                }
            }
            if (dto.RewardModules != null)
            {
                for (int i = 0; i < dto.RewardModules.Count; i++)
                {
                    ShipModule module = RestoreModule(dto.RewardModules[i], null);
                    if (module != null)
                        mission.Reward.modules.Add(module);
                }
            }
            if (dto.RewardPilots != null)
            {
                for (int i = 0; i < dto.RewardPilots.Count; i++)
                {
                    Pilot pilot = RestorePilot(dto.RewardPilots[i]);
                    if (pilot != null)
                        mission.Reward.pilots.Add(pilot);
                }
            }
            if (dto.RewardShips != null)
            {
                for (int i = 0; i < dto.RewardShips.Count; i++)
                {
                    Ship ship = RestoreShip(dto.RewardShips[i]);
                    if (ship != null)
                        mission.Reward.ships.Add(ship);
                }
            }
            mission.CardDeck = new List<MissionCard>();
            if (dto.Cards != null)
            {
                for (int i = 0; i < dto.Cards.Count; i++)
                    mission.CardDeck.Add(RestoreCard(dto.Cards[i]));
            }
            if (!dto.CombatCount.HasValue || !dto.ReportedCombatMin.HasValue || !dto.ReportedCombatMax.HasValue)
                mission.RecordCombats(generator);
            return mission;
        }

        static MissionCard RestoreCard(CardDto dto)
        {
            if (dto == null)
                dto = new CardDto();
            MissionCard card = null;
            if (!string.IsNullOrEmpty(dto.Name)
                && CardTemplate.AllCardTemplates != null
                && CardTemplate.AllCardTemplates.TryGetValue(dto.Name, out CardTemplate template)
                && template != null
                && template.CardChoices != null
                && template.CardChoices.Count > 0)
            {
                card = new MissionCard(template.Name, template.Title, template.Text, template.CardChoices);
            }
            if (card == null)
            {
                string title = string.IsNullOrEmpty(dto.Title) ? "Card" : dto.Title;
                card = new MissionCard(title, dto.Text ?? "", "Continue");
                card.Name = dto.Name ?? "";
            }
            card.AdvancesDay = dto.AdvancesDay;
            card.ResolvedIndex = dto.ResolvedIndex;
            return card;
        }

        static RepairDto CaptureRepair(CompanyRecord company)
        {
            RepairOrder order = company.ActiveRepair;
            if (order == null)
                return null;
            var dto = new RepairDto
            {
                ShipIndex = IndexOf(company.Ships, order.Ship),
                DaysRemaining = order.DaysRemaining,
                CreditsPaid = order.CreditsPaid
            };
            if (order.Unavailable != null)
            {
                for (int i = 0; i < order.Unavailable.Count; i++)
                {
                    if (order.Unavailable[i] != null)
                        dto.Unavailable.Add(order.Unavailable[i]);
                }
            }
            if (order.Tasks == null)
                return dto;
            for (int i = 0; i < order.Tasks.Count; i++)
            {
                RepairTask task = order.Tasks[i];
                var taskDto = new RepairTaskDto();
                if (task == null)
                {
                    dto.Tasks.Add(taskDto);
                    continue;
                }
                taskDto.Kind = (int)task.Kind;
                taskDto.Label = task.Label ?? "";
                taskDto.Days = task.Days;
                taskDto.Credits = task.Credits;
                taskDto.ComponentIndex = IndexOf(order.Ship != null ? order.Ship.components : null, task.Component);
                taskDto.DestinationIndex = IndexOf(order.Ship != null ? order.Ship.components : null, task.Destination);
                taskDto.WeaponIndex = IndexOf(task.Component != null ? task.Component.Weapons : null, task.Weapon);
                taskDto.ModuleIndex = IndexOf(task.Component != null ? task.Component.Modules : null, task.Module);
                taskDto.WeaponName = task.Weapon != null ? task.Weapon.Name ?? "" : "";
                taskDto.ModuleName = task.Module != null ? task.Module.Name ?? "" : "";
                if (task.ReplacementWeapon != null)
                    taskDto.ReplacementWeapon = CaptureWeapon(task.ReplacementWeapon);
                if (task.ReplacementModule != null)
                    taskDto.ReplacementModule = CaptureModule(task.ReplacementModule);
                dto.Tasks.Add(taskDto);
            }
            return dto;
        }

        static RepairOrder RestoreRepair(CompanyRecord company, RepairDto dto)
        {
            if (dto == null || company == null)
                return null;
            Ship ship = At(company.Ships, dto.ShipIndex);
            if (ship == null)
            {
                RefundLostRepair(company, dto);
                return null;
            }

            var order = new RepairOrder
            {
                Ship = ship,
                DaysRemaining = dto.DaysRemaining,
                CreditsPaid = dto.CreditsPaid
            };
            if (dto.Unavailable != null)
            {
                for (int i = 0; i < dto.Unavailable.Count; i++)
                {
                    if (dto.Unavailable[i] != null)
                        order.Unavailable.Add(dto.Unavailable[i]);
                }
            }
            if (dto.Tasks != null)
            {
                for (int i = 0; i < dto.Tasks.Count; i++)
                    order.Tasks.Add(RestoreTask(ship, dto.Tasks[i]));
            }
            return order;
        }

        static void RefundLostRepair(CompanyRecord company, RepairDto dto)
        {
            if (dto.CreditsPaid != 0)
                company.Credits += dto.CreditsPaid;
            if (dto.Tasks == null)
                return;
            for (int i = 0; i < dto.Tasks.Count; i++)
            {
                RepairTaskDto task = dto.Tasks[i];
                if (task == null)
                    continue;
                ShipWeapon weapon = RestoreWeapon(task.ReplacementWeapon, null);
                if (weapon != null && company.WeaponInventory != null)
                    company.WeaponInventory.Add(weapon);
                ShipModule module = RestoreModule(task.ReplacementModule, null);
                if (module != null && company.ModuleInventory != null)
                    company.ModuleInventory.Add(module);
            }
        }

        static RepairTask RestoreTask(Ship ship, RepairTaskDto dto)
        {
            var task = new RepairTask();
            if (dto == null)
                return task;
            task.Kind = Enum.IsDefined(typeof(RepairKind), dto.Kind) ? (RepairKind)dto.Kind : RepairKind.Armor;
            task.Label = dto.Label ?? "";
            task.Days = dto.Days;
            task.Credits = dto.Credits;
            task.Component = At(ship != null ? ship.components : null, dto.ComponentIndex);
            task.Destination = At(ship != null ? ship.components : null, dto.DestinationIndex);
            task.Weapon = FindWeapon(task.Component, dto.WeaponIndex, dto.WeaponName);
            task.Module = FindModule(task.Component, dto.ModuleIndex, dto.ModuleName);
            task.ReplacementWeapon = RestoreWeapon(dto.ReplacementWeapon, null);
            task.ReplacementModule = RestoreModule(dto.ReplacementModule, null);
            return task;
        }

        static ShipWeapon FindWeapon(ShipComponent part, int index, string name)
        {
            if (part == null || part.Weapons == null)
                return null;
            if (index >= 0 && index < part.Weapons.Count)
            {
                ShipWeapon at = part.Weapons[index];
                if (at != null && (string.IsNullOrEmpty(name) || at.Name == name))
                    return at;
            }
            if (string.IsNullOrEmpty(name))
                return null;
            for (int i = 0; i < part.Weapons.Count; i++)
            {
                ShipWeapon weapon = part.Weapons[i];
                if (weapon != null && weapon.Name == name)
                    return weapon;
            }
            return null;
        }

        static ShipModule FindModule(ShipComponent part, int index, string name)
        {
            if (part == null || part.Modules == null)
                return null;
            if (index >= 0 && index < part.Modules.Count)
            {
                ShipModule at = part.Modules[index];
                if (at != null && (string.IsNullOrEmpty(name) || at.Name == name))
                    return at;
            }
            if (string.IsNullOrEmpty(name))
                return null;
            for (int i = 0; i < part.Modules.Count; i++)
            {
                ShipModule module = part.Modules[i];
                if (module != null && module.Name == name)
                    return module;
            }
            return null;
        }

        static List<string> EventTitles(List<GameEvent> events)
        {
            var titles = new List<string>();
            if (events == null)
                return titles;
            for (int i = 0; i < events.Count; i++)
            {
                GameEvent ev = events[i];
                titles.Add(ev != null ? ev.Title ?? "" : "");
            }
            return titles;
        }

        static GameEvent FindEvent(string title)
        {
            if (string.IsNullOrEmpty(title) || GameEvent.AllGameEvents == null)
                return null;
            if (GameEvent.AllGameEvents.TryGetValue(title, out GameEvent direct) && direct != null)
                return direct;

            var seen = new HashSet<GameEvent>();
            foreach (GameEvent root in GameEvent.AllGameEvents.Values)
            {
                GameEvent walk = root;
                while (walk != null && seen.Add(walk))
                {
                    if (walk.Title == title)
                        return walk;
                    walk = walk.SequentialEvent;
                }
            }
            return null;
        }

        static RandomDto CaptureRandom(Random random)
        {
            var dto = new RandomDto();
            if (random == null)
                return dto;
            try
            {
                FieldInfo implField = typeof(Random).GetField("_impl", BindingFlags.Instance | BindingFlags.NonPublic);
                object impl = implField?.GetValue(random);
                if (impl == null)
                    return dto;
                Type type = impl.GetType();
                if (!TryUlong(type, impl, "_s0", out ulong s0)
                    || !TryUlong(type, impl, "_s1", out ulong s1)
                    || !TryUlong(type, impl, "_s2", out ulong s2)
                    || !TryUlong(type, impl, "_s3", out ulong s3))
                    return dto;
                dto.Captured = true;
                dto.S0 = s0;
                dto.S1 = s1;
                dto.S2 = s2;
                dto.S3 = s3;
            }
            catch (Exception)
            {
                dto.Captured = false;
            }
            return dto;
        }

        static void RestoreRandom(Random random, RandomDto dto)
        {
            if (random == null || dto == null || !dto.Captured)
                return;
            try
            {
                FieldInfo implField = typeof(Random).GetField("_impl", BindingFlags.Instance | BindingFlags.NonPublic);
                object impl = implField?.GetValue(random);
                if (impl == null)
                    return;
                Type type = impl.GetType();
                FieldInfo s0 = type.GetField("_s0", BindingFlags.Instance | BindingFlags.NonPublic);
                FieldInfo s1 = type.GetField("_s1", BindingFlags.Instance | BindingFlags.NonPublic);
                FieldInfo s2 = type.GetField("_s2", BindingFlags.Instance | BindingFlags.NonPublic);
                FieldInfo s3 = type.GetField("_s3", BindingFlags.Instance | BindingFlags.NonPublic);
                if (s0 == null || s1 == null || s2 == null || s3 == null)
                    return;
                s0.SetValue(impl, dto.S0);
                s1.SetValue(impl, dto.S1);
                s2.SetValue(impl, dto.S2);
                s3.SetValue(impl, dto.S3);
            }
            catch (Exception)
            {
            }
        }

        static bool TryUlong(Type type, object target, string name, out ulong value)
        {
            value = 0;
            FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null || field.FieldType != typeof(ulong))
                return false;
            value = (ulong)field.GetValue(target);
            return true;
        }

        static int IndexOf<T>(IList<T> list, T item) where T : class
        {
            if (list == null || item == null)
                return -1;
            for (int i = 0; i < list.Count; i++)
            {
                if (ReferenceEquals(list[i], item))
                    return i;
            }
            return -1;
        }

        static List<int> IndexesOf<T>(IList<T> all, IList<T> picked) where T : class
        {
            var indexes = new List<int>();
            if (picked == null)
                return indexes;
            for (int i = 0; i < picked.Count; i++)
            {
                int index = IndexOf(all, picked[i]);
                if (index >= 0)
                    indexes.Add(index);
            }
            return indexes;
        }

        static List<int> SlotIndexes<T>(IList<T> all, T[] slots) where T : class
        {
            var indexes = new List<int>();
            for (int i = 0; i < 6; i++)
            {
                T item = slots != null && i < slots.Length ? slots[i] : null;
                indexes.Add(IndexOf(all, item));
            }
            return indexes;
        }

        static T At<T>(IList<T> list, int index) where T : class
        {
            if (list == null || index < 0 || index >= list.Count)
                return null;
            return list[index];
        }

        static List<T> Gather<T>(IList<T> all, List<int> indexes) where T : class
        {
            var list = new List<T>();
            if (indexes == null)
                return list;
            for (int i = 0; i < indexes.Count; i++)
            {
                T item = At(all, indexes[i]);
                if (item != null)
                    list.Add(item);
            }
            return list;
        }

        static T[] GatherSlots<T>(IList<T> all, List<int> indexes) where T : class
        {
            var slots = new T[6];
            if (indexes == null)
                return slots;
            for (int i = 0; i < slots.Length && i < indexes.Count; i++)
                slots[i] = At(all, indexes[i]);
            return slots;
        }

        public sealed class SaveFileDto
        {
            public int Version { get; set; }
            public string Company { get; set; }
            public int Day { get; set; }
            public CompanyDto State { get; set; }
        }

        public sealed class CompanyDto
        {
            public int CurrentDay { get; set; }
            public int RunScore { get; set; }
            public int Credits { get; set; }
            public int Morale { get; set; }
            public int HangarEfficiency { get; set; }
            public bool BillsDue { get; set; }
            public int MothershipUpkeep { get; set; }
            public int MaintenancePoints { get; set; } = 10;
            public int FabricatorEfficiency { get; set; } = 10;
            public int? LocalTravelBlocks { get; set; }
            public int? FtlTravelBlocks { get; set; }
            public int? ViewMissionsBlocks { get; set; }
            public int? DeploySquadronBlocks { get; set; }
            public int? RefitShipBlocks { get; set; }
            public int? RepairShipBlocks { get; set; }
            public int? OpenCommsBlocks { get; set; }
            public int? FabricationBlocks { get; set; }
            public int? StandardWeaponsFabBlocks { get; set; }
            public int? AdvancedWeaponsFabBlocks { get; set; }
            public List<int> ModuleTierBlocks { get; set; }
            public FabricationDto ActiveFabrication { get; set; }
            public int? LifeSupportSystems { get; set; }
            public int? AbandonmentDays { get; set; }
            public int BreakageChanceTenths { get; set; }
            public int? BreakageDaysSinceTick { get; set; }
            public bool CanTrade { get; set; }
            public bool CanTransmit { get; set; }
            public string CommanderName { get; set; }
            public string MothershipName { get; set; }
            public string Faction { get; set; }
            public int Difficulty { get; set; }
            public int ActiveMissionCard { get; set; }
            public int ActiveMission { get; set; } = -1;
            public string ActiveEvent { get; set; }
            public int ActiveEventChoice { get; set; } = -1;
            public MothershipDto Mothership { get; set; }
            public List<InstallationDto> Installations { get; set; }
            public List<PilotDto> Pilots { get; set; } = new();
            public List<string> HiredHeroes { get; set; } = new();
            public List<ShipDto> Ships { get; set; } = new();
            public List<int> DeployedPilots { get; set; } = new();
            public List<int> DeployedShips { get; set; } = new();
            public List<int> LastSquadronShips { get; set; } = new();
            public List<int> LastSquadronPilots { get; set; } = new();
            public List<WeaponDto> WeaponInventory { get; set; } = new();
            public List<ModuleDto> ModuleInventory { get; set; } = new();
            public List<MissionDto> Missions { get; set; } = new();
            public List<string> PastEvents { get; set; } = new();
            public List<string> EventsDeck { get; set; }
            public RepairDto ActiveRepair { get; set; }
            public RandomDto Random { get; set; }
        }

        public sealed class MothershipDto
        {
            public string Name { get; set; }
            public int Upkeep { get; set; }
            public string MothershipType { get; set; }
        }

        public sealed class InstallationDto
        {
            public string Name { get; set; }
            public string Description { get; set; }
            public string State { get; set; }
            public int InstallCost { get; set; }
            public int RepairCost { get; set; }
            public int InstallCredits { get; set; }
            public int RepairCredits { get; set; }
            public int ChargedCredits { get; set; }
            public int PointsRemaining { get; set; }
            public List<string> BrokenEffects { get; set; }
            public List<string> FixedEffects { get; set; }
            public List<string> InstallEffects { get; set; }
            public bool Installing { get; set; }
            public List<InstallationDto> Children { get; set; }
        }

        static List<InstallationDto> CaptureInstallations(List<MothershipInstallation> nodes)
        {
            var list = new List<InstallationDto>();
            if (nodes == null)
                return list;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i] != null)
                    list.Add(CaptureInstallation(nodes[i]));
            }
            return list;
        }

        static InstallationDto CaptureInstallation(MothershipInstallation item)
        {
            var dto = new InstallationDto
            {
                Name = item.Name ?? "",
                Description = item.Description ?? "",
                State = item.Label,
                InstallCost = item.InstallCost,
                RepairCost = item.RepairCost,
                InstallCredits = item.InstallCredits,
                RepairCredits = item.RepairCredits,
                ChargedCredits = item.ChargedCredits,
                PointsRemaining = item.Condition == MothershipCondition.WorkInProgress ? item.PointsRemaining : 0,
                BrokenEffects = new List<string>(),
                FixedEffects = new List<string>(),
                InstallEffects = new List<string>(),
                Installing = item.Installing,
                Children = new List<InstallationDto>()
            };
            if (item.BrokenEffects != null)
            {
                for (int i = 0; i < item.BrokenEffects.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(item.BrokenEffects[i]))
                        dto.BrokenEffects.Add(item.BrokenEffects[i]);
                }
            }
            if (item.FixedEffects != null)
            {
                for (int i = 0; i < item.FixedEffects.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(item.FixedEffects[i]))
                        dto.FixedEffects.Add(item.FixedEffects[i]);
                }
            }
            if (item.InstallEffects != null)
            {
                for (int i = 0; i < item.InstallEffects.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(item.InstallEffects[i]))
                        dto.InstallEffects.Add(item.InstallEffects[i]);
                }
            }
            if (item.Children != null)
            {
                for (int i = 0; i < item.Children.Count; i++)
                {
                    if (item.Children[i] != null)
                        dto.Children.Add(CaptureInstallation(item.Children[i]));
                }
            }
            return dto;
        }

        static List<MothershipInstallation> RestoreInstallations(List<InstallationDto> nodes)
        {
            var list = new List<MothershipInstallation>();
            if (nodes == null)
                return list;
            for (int i = 0; i < nodes.Count; i++)
            {
                MothershipInstallation item = RestoreInstallation(nodes[i]);
                if (item != null)
                    list.Add(item);
            }
            return list;
        }

        static MothershipInstallation RestoreInstallation(InstallationDto dto)
        {
            if (dto == null)
                return null;
            if (!MothershipInstallation.TryParseState(dto.State, out MothershipCondition condition))
                throw new InvalidDataException("Installation '" + (dto.Name ?? "") + "' has state '" + (dto.State ?? "") + "'.");
            var item = new MothershipInstallation
            {
                Name = dto.Name ?? "",
                Description = dto.Description ?? "",
                InstallCost = dto.InstallCost,
                RepairCost = dto.RepairCost,
                InstallCredits = dto.InstallCredits < 0 ? 0 : dto.InstallCredits,
                RepairCredits = dto.RepairCredits < 0 ? 0 : dto.RepairCredits,
                ChargedCredits = dto.ChargedCredits < 0 ? 0 : dto.ChargedCredits,
                Condition = condition,
                State = MothershipInstallation.LabelOf(condition),
                PointsRemaining = condition == MothershipCondition.WorkInProgress ? dto.PointsRemaining : 0,
                BrokenEffects = new List<string>(),
                FixedEffects = new List<string>(),
                InstallEffects = new List<string>(),
                Installing = condition == MothershipCondition.WorkInProgress && dto.Installing,
                Children = new List<MothershipInstallation>()
            };
            if (item.PointsRemaining < 0)
                item.PointsRemaining = 0;
            if (dto.BrokenEffects != null)
            {
                for (int i = 0; i < dto.BrokenEffects.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(dto.BrokenEffects[i]))
                        item.BrokenEffects.Add(dto.BrokenEffects[i]);
                }
            }
            if (dto.FixedEffects != null)
            {
                for (int i = 0; i < dto.FixedEffects.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(dto.FixedEffects[i]))
                        item.FixedEffects.Add(dto.FixedEffects[i]);
                }
            }
            if (dto.InstallEffects != null)
            {
                for (int i = 0; i < dto.InstallEffects.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(dto.InstallEffects[i]))
                        item.InstallEffects.Add(dto.InstallEffects[i]);
                }
            }
            if (dto.Children != null)
            {
                for (int i = 0; i < dto.Children.Count; i++)
                {
                    MothershipInstallation child = RestoreInstallation(dto.Children[i]);
                    if (child != null)
                        item.Children.Add(child);
                }
            }
            return item;
        }

        public sealed class PilotDto
        {
            public string Callsign { get; set; }
            public string FirstName { get; set; }
            public string LastName { get; set; }
            public int Salary { get; set; }
            public int Experience { get; set; }
            public int DefaultBehavior { get; set; }
            public int QuirkCount { get; set; }
            public int StartingXp { get; set; }
            public string BaseBehavior { get; set; }
            public List<string> Traits { get; set; } = new();
            public List<string> StartingBehaviors { get; set; } = new();
            public List<string> PilotingEffects { get; set; } = new();
            public List<int> Behaviors { get; set; } = new();
        }

        public sealed class ShipDto
        {
            public string Identifier { get; set; }
            public string Name { get; set; }
            public string Sprite { get; set; }
            public int Shielding { get; set; }
            public int WeaponPower { get; set; }
            public int ComputerPower { get; set; }
            public int EnginePower { get; set; }
            public int MaxWeaponPower { get; set; }
            public int MaxComputerPower { get; set; }
            public int MaxEnginePower { get; set; }
            public int Upkeep { get; set; }
            public int Tier { get; set; }
            public int WeaponSize { get; set; }
            public int[] WeaponSlots { get; set; }
            public string Description { get; set; }
            public int TurnSpeed { get; set; }
            public int Acceleration { get; set; }
            public int MaxVelocity { get; set; }
            public int PermanentStealthBonus { get; set; }
            public int PermanentAccuracyBonus { get; set; }
            public int PermanentSensorBonus { get; set; }
            public int PermanentShieldingBonus { get; set; }
            public int PermanentEvasionBonus { get; set; }
            public int PermanentFiringArcBonus { get; set; }
            public List<string> EffectTags { get; set; } = new();
            public Dictionary<string, double> Resistances { get; set; } = new();
            public List<ComponentDto> Components { get; set; } = new();
        }

        public sealed class ComponentDto
        {
            public string Name { get; set; }
            public int Slots { get; set; }
            public int WeaponHardpoints { get; set; }
            public int MunitionHardpoints { get; set; }
            public int Armor { get; set; }
            public int MaxArmor { get; set; }
            public int Structure { get; set; }
            public int MaxStructure { get; set; }
            public bool Destroyed { get; set; }
            public List<ModuleDto> Modules { get; set; } = new();
            public List<WeaponDto> Weapons { get; set; } = new();
        }

        public sealed class ModuleDto
        {
            public string Name { get; set; }
            public int CriticalHits { get; set; }
            public bool Broken { get; set; }
            public bool PowerSpent { get; set; }
            public bool TagsOnShip { get; set; }
            public List<string> OnRemove { get; set; } = new();
        }

        public sealed class WeaponDto
        {
            public string Name { get; set; }
            public int CriticalHits { get; set; }
            public bool Destroyed { get; set; }
            public int Ammunition { get; set; }
            public bool PowerSpent { get; set; }
        }

        public sealed class MissionDto
        {
            public string Name { get; set; }
            public string Description { get; set; }
            public int Pay { get; set; }
            public int BasePay { get; set; }
            public bool Failed { get; set; }
            public int FailureFee { get; set; }
            public int Difficulty { get; set; }
            public int Duration { get; set; }
            public int MaxShips { get; set; }
            public int DayPosted { get; set; }
            public int DayExpires { get; set; }
            public int NumCards { get; set; }
            public int? CombatCount { get; set; }
            public int? ReportedCombatMin { get; set; }
            public int? ReportedCombatMax { get; set; }
            public bool Rewarded { get; set; }
            public int RewardCredits { get; set; }
            public List<WeaponDto> RewardWeapons { get; set; } = new();
            public List<ModuleDto> RewardModules { get; set; } = new();
            public List<PilotDto> RewardPilots { get; set; } = new();
            public List<ShipDto> RewardShips { get; set; } = new();
            public List<CardDto> Cards { get; set; } = new();
        }

        public sealed class CardDto
        {
            public string Name { get; set; }
            public string Title { get; set; }
            public string Text { get; set; }
            public bool AdvancesDay { get; set; }
            public int ResolvedIndex { get; set; } = -1;
        }

        public sealed class FabricationDto
        {
            public string Name { get; set; }
            public bool Weapon { get; set; }
            public int DaysRemaining { get; set; }
        }

        public sealed class RepairDto
        {
            public int ShipIndex { get; set; } = -1;
            public int DaysRemaining { get; set; }
            public int CreditsPaid { get; set; }
            public List<string> Unavailable { get; set; } = new();
            public List<RepairTaskDto> Tasks { get; set; } = new();
        }

        public sealed class RepairTaskDto
        {
            public int Kind { get; set; }
            public string Label { get; set; }
            public int Days { get; set; }
            public int Credits { get; set; }
            public int ComponentIndex { get; set; } = -1;
            public int DestinationIndex { get; set; } = -1;
            public int WeaponIndex { get; set; } = -1;
            public int ModuleIndex { get; set; } = -1;
            public string WeaponName { get; set; }
            public string ModuleName { get; set; }
            public WeaponDto ReplacementWeapon { get; set; }
            public ModuleDto ReplacementModule { get; set; }
        }

        public sealed class RandomDto
        {
            public bool Captured { get; set; }
            public ulong S0 { get; set; }
            public ulong S1 { get; set; }
            public ulong S2 { get; set; }
            public ulong S3 { get; set; }
        }
    }
}
