using System;
using System.Collections.Generic;

namespace SpaceMercsVibed
{
    public struct RefitDrag
    {
        public ShipWeapon Weapon;
        public ShipModule Module;
        public ShipComponent From;
        public int Index;
        public bool Spare;
    }

    // Edits a copy of the ship and a private view of company stores.
    // The hangar ship and the company lists change only when the work order is accepted.
    public sealed class RefitSession
    {
        sealed class PartLink
        {
            public ShipWeapon OriginWeapon;
            public ShipModule OriginModule;
            public ShipWeapon InventoryWeapon;
            public ShipModule InventoryModule;
        }

        readonly Dictionary<ShipWeapon, PartLink> _weaponLinks = new();
        readonly Dictionary<ShipModule, PartLink> _moduleLinks = new();

        public Ship Real { get; }
        public Ship Working { get; }
        public List<ShipWeapon> Weapons { get; }
        public List<ShipModule> Modules { get; }
        public List<ShipWeapon> RemovedWeapons { get; }
        public List<ShipModule> RemovedModules { get; }

        RefitSession(Ship real, Ship working, List<ShipWeapon> weapons, List<ShipModule> modules)
        {
            Real = real;
            Working = working;
            Weapons = weapons;
            Modules = modules;
            RemovedWeapons = new List<ShipWeapon>();
            RemovedModules = new List<ShipModule>();
        }

        public static RefitSession Open(CompanyRecord company, Ship ship)
        {
            Ship working = ship.CreateWorkingCopy();
            var session = new RefitSession(ship, working, CopyWeapons(company), CopyModules(company));
            session.MountExisting();
            return session;
        }

        static List<ShipWeapon> CopyWeapons(CompanyRecord company)
        {
            List<ShipWeapon> copy = new();
            if (company == null || company.WeaponInventory == null)
                return copy;
            for (int i = 0; i < company.WeaponInventory.Count; i++)
            {
                if (company.WeaponInventory[i] != null)
                    copy.Add(company.WeaponInventory[i]);
            }
            return copy;
        }

        static List<ShipModule> CopyModules(CompanyRecord company)
        {
            List<ShipModule> copy = new();
            if (company == null || company.ModuleInventory == null)
                return copy;
            for (int i = 0; i < company.ModuleInventory.Count; i++)
            {
                if (company.ModuleInventory[i] != null)
                    copy.Add(company.ModuleInventory[i]);
            }
            return copy;
        }

        void MountExisting()
        {
            if (Real.components == null || Working.components == null)
                return;
            int count = Real.components.Count < Working.components.Count ? Real.components.Count : Working.components.Count;
            for (int i = 0; i < count; i++)
            {
                ShipComponent real = Real.components[i];
                ShipComponent twin = Working.components[i];
                if (real == null || twin == null)
                    continue;
                if (real.Weapons != null)
                {
                    for (int w = 0; w < real.Weapons.Count; w++)
                    {
                        ShipWeapon weapon = real.Weapons[w];
                        if (weapon == null)
                            continue;
                        ShipWeapon clone = weapon.Clone();
                        clone.CriticalHits = weapon.CriticalHits;
                        clone.Destroyed = weapon.Destroyed;
                        ForceMountWeapon(twin, clone);
                        _weaponLinks[clone] = new PartLink { OriginWeapon = weapon };
                    }
                }
                if (real.Modules == null)
                    continue;
                for (int m = 0; m < real.Modules.Count; m++)
                {
                    ShipModule module = real.Modules[m];
                    if (module == null)
                        continue;
                    ShipModule clone = CloneModule(module);
                    ForceMountModule(twin, clone);
                    clone.CriticalHits = module.CriticalHits;
                    clone.Broken = module.Broken;
                    _moduleLinks[clone] = new PartLink { OriginModule = module };
                }
            }
        }

        static ShipModule CloneModule(ShipModule source)
        {
            ShipModule clone = source.Clone();
            if (clone.OnRemove != null)
                clone.OnRemove.Clear();
            return clone;
        }

        static void ForceMountWeapon(ShipComponent part, ShipWeapon weapon)
        {
            if (part.TryMountWeapon(weapon))
                return;
            if (part.Weapons == null)
                part.Weapons = new List<ShipWeapon>();
            part.Weapons.Add(weapon);
            weapon.Install(part);
        }

        static void ForceMountModule(ShipComponent part, ShipModule module)
        {
            if (part.TryMountModule(module))
                return;
            if (part.Modules == null)
                part.Modules = new List<ShipModule>();
            part.Modules.Add(module);
            module.Install(part);
        }

        public static bool Wrecked(ShipComponent part)
        {
            return part != null && (part.Destroyed || (part.MaxStructure > 0 && part.Structure <= 0));
        }

        public static string EssentialLabel(string type)
        {
            if (string.Equals(type, "Drive", StringComparison.OrdinalIgnoreCase))
                return "Engines";
            if (string.IsNullOrEmpty(type))
                return "essential";
            return type;
        }

        public void RepairWorking()
        {
            RestoreHull();
            if (Working.components == null)
                return;
            for (int i = 0; i < Working.components.Count; i++)
            {
                ShipComponent part = Working.components[i];
                if (part == null)
                    continue;
                if (part.Weapons != null)
                {
                    for (int w = 0; w < part.Weapons.Count; w++)
                    {
                        ShipWeapon weapon = part.Weapons[w];
                        if (weapon != null && !weapon.Destroyed && weapon.CriticalHits > 0)
                            weapon.CriticalHits = 0;
                    }
                }
                if (part.Modules == null)
                    continue;
                for (int m = 0; m < part.Modules.Count; m++)
                {
                    ShipModule module = part.Modules[m];
                    if (module != null && !module.Broken && module.CriticalHits > 0)
                        module.Repair();
                }
            }
        }

        void RestoreHull()
        {
            if (Working.components == null)
                return;
            for (int i = 0; i < Working.components.Count; i++)
            {
                ShipComponent part = Working.components[i];
                if (part == null)
                    continue;
                if (Wrecked(part))
                    part.Destroyed = false;
                if (part.Armor < part.MaxArmor)
                    part.Armor = part.MaxArmor;
                if (part.Structure < part.MaxStructure)
                    part.Structure = part.MaxStructure;
            }
        }

        public void StockWorking(List<string> warnings)
        {
            if (warnings == null)
                warnings = new List<string>();
            ShipType type = Working.Archetype != null ? Working.Archetype : Real.Archetype;
            if (type == null)
            {
                warnings.Add("This ship has no class on record.");
                return;
            }
            RestoreHull();
            List<ShipWeapon> holdWeapons = DetachAllWeapons();
            List<ShipModule> holdModules = DetachAllModules();
            if (type.DefaultWeapons != null)
            {
                for (int i = 0; i < type.DefaultWeapons.Count; i++)
                    PlaceStockWeapon(type.DefaultWeapons[i], holdWeapons, warnings);
            }
            if (type.DefaultModules != null)
            {
                for (int i = 0; i < type.DefaultModules.Count; i++)
                    PlaceStockModule(type.DefaultModules[i], holdModules, warnings);
            }
            for (int i = 0; i < holdWeapons.Count; i++)
                SendWeaponToInventory(holdWeapons[i]);
            for (int i = 0; i < holdModules.Count; i++)
                SendModuleToInventory(holdModules[i]);
        }

        void PlaceStockWeapon(string entry, List<ShipWeapon> holding, List<string> warnings)
        {
            if (!SplitMount(entry, out string name, out int index))
                return;
            ShipComponent dest = ComponentAt(index);
            if (dest == null)
            {
                warnings.Add("No component for " + name + ".");
                return;
            }
            ShipWeapon pick = TakeNamed(holding, name, true);
            ShipWeapon spare = null;
            bool fromSpare = false;
            if (pick == null)
                pick = TakeNamed(RemovedWeapons, name, true);
            if (pick == null)
            {
                spare = TakeSpareWeapon(name);
                if (spare != null)
                {
                    pick = SpawnWeapon(spare);
                    fromSpare = true;
                }
            }
            bool fresh = pick != null;
            if (!fresh)
            {
                warnings.Add("No spare " + name + " for " + PartName(dest) + ".");
                pick = TakeNamed(holding, name, false);
                if (pick == null)
                    pick = TakeNamed(RemovedWeapons, name, false);
                if (pick == null)
                    return;
            }
            string error = TryPlaceWeapon(dest, pick);
            if (error == null)
                return;
            ReturnWeaponPick(pick, fromSpare, spare, holding);
            warnings.Add("Could not install " + name + " on " + PartName(dest) + ". " + error);
        }

        void PlaceStockModule(string entry, List<ShipModule> holding, List<string> warnings)
        {
            if (!SplitMount(entry, out string name, out int index))
                return;
            ShipComponent dest = ComponentAt(index);
            if (dest == null)
            {
                warnings.Add("No component for " + name + ".");
                return;
            }
            ShipModule pick = TakeNamed(holding, name, true);
            ShipModule spare = null;
            bool fromSpare = false;
            if (pick == null)
                pick = TakeNamed(RemovedModules, name, true);
            if (pick == null)
            {
                spare = TakeSpareModule(name);
                if (spare != null)
                {
                    pick = SpawnModule(spare);
                    fromSpare = true;
                }
            }
            bool fresh = pick != null;
            if (!fresh)
            {
                warnings.Add("No spare " + name + " for " + PartName(dest) + ".");
                pick = TakeNamed(holding, name, false);
                if (pick == null)
                    pick = TakeNamed(RemovedModules, name, false);
                if (pick == null)
                    return;
            }
            if (dest.TryMountModule(pick))
                return;
            string error = ExplainModule(Working, dest, pick, null);
            ReturnModulePick(pick, fromSpare, spare, holding);
            warnings.Add("Could not install " + name + " on " + PartName(dest) + ". " + error);
        }

        string TryPlaceWeapon(ShipComponent dest, ShipWeapon weapon)
        {
            int count = dest.Weapons == null ? 0 : dest.Weapons.Count;
            if (dest.WeaponHardpoints < 1 || count >= dest.WeaponHardpoints)
                return "No weapon slots.";
            if (dest.TryMountWeapon(weapon))
                return null;
            return ExplainWeapon(Working, dest, weapon);
        }

        ShipComponent ComponentAt(int index)
        {
            if (Working.components == null || index < 0 || index >= Working.components.Count)
                return null;
            return Working.components[index];
        }

        List<ShipWeapon> DetachAllWeapons()
        {
            List<ShipWeapon> held = new();
            if (Working.components == null)
                return held;
            for (int i = 0; i < Working.components.Count; i++)
            {
                ShipComponent part = Working.components[i];
                if (part == null || part.Weapons == null)
                    continue;
                while (part.Weapons.Count > 0)
                {
                    ShipWeapon weapon = part.Weapons[0];
                    part.Weapons.RemoveAt(0);
                    if (weapon == null)
                        continue;
                    weapon.Remove();
                    held.Add(weapon);
                }
            }
            return held;
        }

        List<ShipModule> DetachAllModules()
        {
            List<ShipModule> held = new();
            if (Working.components == null)
                return held;
            for (int i = 0; i < Working.components.Count; i++)
            {
                ShipComponent part = Working.components[i];
                if (part == null || part.Modules == null)
                    continue;
                while (part.Modules.Count > 0)
                {
                    ShipModule module = part.Modules[0];
                    part.Modules.RemoveAt(0);
                    if (module == null)
                        continue;
                    DetachModule(module);
                    held.Add(module);
                }
            }
            return held;
        }

        public bool TryLiftWeapon(ShipWeapon weapon, out RefitDrag drag, out string error)
        {
            drag = default;
            error = null;
            if (weapon == null)
                return false;
            ShipComponent from = weapon.InstalledLocation;
            if (from == null)
            {
                bool spare = Weapons.Contains(weapon);
                bool removed = RemovedWeapons.Contains(weapon);
                if (!spare && !removed)
                    return false;
                if (spare)
                    Weapons.Remove(weapon);
                else
                    RemovedWeapons.Remove(weapon);
                drag = new RefitDrag
                {
                    Weapon = weapon,
                    Index = -1,
                    Spare = spare
                };
                return true;
            }
            if (Wrecked(from))
            {
                error = "Component is destroyed.";
                return false;
            }
            int index = from.Weapons == null ? -1 : from.Weapons.IndexOf(weapon);
            if (index < 0)
                return false;
            from.Weapons.RemoveAt(index);
            weapon.Remove();
            drag = new RefitDrag { Weapon = weapon, From = from, Index = index };
            return true;
        }

        public bool TryLiftModule(ShipModule module, out RefitDrag drag, out string error)
        {
            drag = default;
            error = null;
            if (module == null)
                return false;
            ShipComponent from = module.InstalledLocation;
            if (from == null)
            {
                bool spare = Modules.Contains(module);
                bool removed = RemovedModules.Contains(module);
                if (!spare && !removed)
                    return false;
                if (spare)
                    Modules.Remove(module);
                else
                    RemovedModules.Remove(module);
                drag = new RefitDrag
                {
                    Module = module,
                    Index = -1,
                    Spare = spare
                };
                return true;
            }
            if (Wrecked(from))
            {
                error = "Component is destroyed.";
                return false;
            }
            int index = from.Modules == null ? -1 : from.Modules.IndexOf(module);
            if (index < 0)
                return false;
            from.Modules.RemoveAt(index);
            DetachModule(module);
            drag = new RefitDrag { Module = module, From = from, Index = index };
            return true;
        }

        public void Restore(RefitDrag drag)
        {
            if (drag.Weapon != null)
            {
                if (drag.From != null)
                {
                    if (drag.From.Weapons == null)
                        drag.From.Weapons = new List<ShipWeapon>();
                    int index = drag.Index;
                    if (index < 0 || index > drag.From.Weapons.Count)
                        index = drag.From.Weapons.Count;
                    drag.From.Weapons.Insert(index, drag.Weapon);
                    drag.Weapon.Install(drag.From);
                    return;
                }
                ParkWeapon(drag.Weapon, drag.Spare);
                return;
            }
            if (drag.Module == null)
                return;
            if (drag.From != null)
            {
                if (drag.From.Modules == null)
                    drag.From.Modules = new List<ShipModule>();
                int index = drag.Index;
                if (index < 0 || index > drag.From.Modules.Count)
                    index = drag.From.Modules.Count;
                drag.From.Modules.Insert(index, drag.Module);
                drag.Module.Install(drag.From);
                return;
            }
            ParkModule(drag.Module, drag.Spare);
        }

        public string DropWeapon(RefitDrag drag, ShipComponent to)
        {
            if (drag.Weapon == null)
                return null;
            if (to == null || (drag.From != null && Wrecked(drag.From)) || Wrecked(to))
            {
                Restore(drag);
                return to == null ? null : "Component is destroyed.";
            }
            if (drag.From == to)
            {
                Restore(drag);
                return null;
            }
            if (to.WeaponHardpoints < 1)
            {
                Restore(drag);
                return "No weapon slots.";
            }

            ShipWeapon mounting = drag.Weapon;
            bool spawned = false;
            if (drag.Spare)
            {
                mounting = SpawnWeapon(drag.Weapon);
                spawned = true;
            }

            ShipWeapon ejected = null;
            int count = to.Weapons == null ? 0 : to.Weapons.Count;
            if (count >= to.WeaponHardpoints)
            {
                ejected = to.Weapons[0];
                to.Weapons.RemoveAt(0);
                if (ejected != null)
                    ejected.Remove();
                count--;
            }
            if (count >= to.WeaponHardpoints)
            {
                PutWeaponBack(to, ejected, 0);
                AbandonSpawnedWeapon(spawned, mounting);
                Restore(drag);
                return "No weapon slots.";
            }
            if (to.TryMountWeapon(mounting))
            {
                if (ejected != null)
                    SendWeaponToInventory(ejected);
                return null;
            }

            string error = ExplainWeapon(Working, to, mounting);
            PutWeaponBack(to, ejected, 0);
            AbandonSpawnedWeapon(spawned, mounting);
            Restore(drag);
            return error;
        }

        public string DropModule(RefitDrag drag, ShipComponent to)
        {
            if (drag.Module == null)
                return null;
            if (to == null || (drag.From != null && Wrecked(drag.From)) || Wrecked(to))
            {
                Restore(drag);
                return to == null ? null : "Component is destroyed.";
            }

            ShipModule mounting = drag.Module;
            bool spawned = false;
            if (drag.Spare)
            {
                mounting = SpawnModule(drag.Module);
                spawned = true;
            }

            if (!mounting.Optional)
                return DropEssential(drag, mounting, spawned, to);

            if (drag.From == to)
            {
                AbandonSpawnedModule(spawned, mounting);
                Restore(drag);
                return null;
            }
            if (to.TryMountModule(mounting))
                return null;

            string error = ExplainModule(Working, to, mounting, null);
            AbandonSpawnedModule(spawned, mounting);
            Restore(drag);
            return error;
        }

        string DropEssential(RefitDrag drag, ShipModule mounting, bool spawned, ShipComponent to)
        {
            ShipModule match = FindEssential(to, mounting);
            if (match == null || ReferenceEquals(match, mounting))
            {
                AbandonSpawnedModule(spawned, mounting);
                Restore(drag);
                if (match == null)
                    return "Needs a matching " + EssentialLabel(mounting.EssentialType) + " module.";
                return null;
            }
            if (!to.CanFitSwap(ShipComponent.CritSlotsOf(match), ShipComponent.CritSlotsOf(mounting))
                || Working == null || !Working.CanInstallModule(mounting, match))
            {
                string error = ExplainModule(Working, to, mounting, match);
                AbandonSpawnedModule(spawned, mounting);
                Restore(drag);
                return error;
            }
            string blocked = Working.RemovalBlockReason(match, mounting);
            if (blocked != null)
            {
                AbandonSpawnedModule(spawned, mounting);
                Restore(drag);
                return blocked;
            }

            to.Modules.Remove(match);
            DetachModule(match);
            if (!to.TryMountModule(mounting))
            {
                string error = ExplainModule(Working, to, mounting, null);
                if (to.Modules == null)
                    to.Modules = new List<ShipModule>();
                to.Modules.Add(match);
                match.Install(to);
                AbandonSpawnedModule(spawned, mounting);
                Restore(drag);
                return error;
            }
            SendModuleToInventory(match);
            return null;
        }

        public string DropToInventory(RefitDrag drag)
        {
            if (drag.Spare)
            {
                Restore(drag);
                return null;
            }
            if (drag.Module != null && !drag.Module.Optional)
            {
                Restore(drag);
                return "Essential modules only replace a matching system.";
            }
            if (drag.Weapon != null)
            {
                SendWeaponToInventory(drag.Weapon);
                return null;
            }
            if (drag.Module != null)
            {
                if (drag.From != null && Working != null)
                {
                    string blocked = Working.RemovalBlockReason(drag.Module, null);
                    if (blocked != null)
                    {
                        Restore(drag);
                        return blocked;
                    }
                }
                SendModuleToInventory(drag.Module);
                return null;
            }
            return null;
        }

        public RepairOrder Quote(CompanyRecord company)
        {
            if (company == null || Real == null || Working == null)
                return null;
            int efficiency = company.HangarEfficiency;
            if (efficiency < 1)
                efficiency = 1;
            int tierSquared = RepairWork.TierSquared(Real);
            RepairOrder order = new RepairOrder { Ship = Real };
            int count = 0;
            if (Real.components != null && Working.components != null)
                count = Real.components.Count < Working.components.Count ? Real.components.Count : Working.components.Count;

            HashSet<ShipWeapon> seenWeapons = new();
            HashSet<ShipModule> seenModules = new();
            for (int i = 0; i < count; i++)
            {
                ShipComponent realPart = Real.components[i];
                ShipComponent workPart = Working.components[i];
                if (realPart == null || workPart == null)
                    continue;
                QuoteHull(order, realPart, workPart, efficiency, tierSquared);
                QuoteMountedWeapons(order, i, workPart, seenWeapons, efficiency, tierSquared);
                QuoteMountedModules(order, i, workPart, seenModules, efficiency, tierSquared);
            }
            QuoteRemovedWeapons(order, seenWeapons);
            QuoteRemovedModules(order, seenModules);
            if (order.Tasks.Count == 0)
                return null;
            return order;
        }

        void QuoteHull(RepairOrder order, ShipComponent realPart, ShipComponent workPart, int efficiency, int tierSquared)
        {
            bool realWreck = Wrecked(realPart);
            bool workWreck = Wrecked(workPart);
            string name = PartName(realPart);
            if (realWreck && !workWreck)
            {
                order.Tasks.Add(new RepairTask
                {
                    Kind = RepairKind.RebuildComponent,
                    Label = "Rebuild " + name + " (hull only)",
                    Days = RepairWork.DaysFor(RepairWork.RebuildDays, efficiency),
                    Credits = RepairWork.RebuildCreditBase * tierSquared,
                    Component = realPart
                });
                return;
            }
            if (realWreck || workWreck)
                return;
            if (realPart.MaxArmor > realPart.Armor && workPart.Armor >= realPart.MaxArmor)
            {
                int missing = realPart.MaxArmor - realPart.Armor;
                order.Tasks.Add(new RepairTask
                {
                    Kind = RepairKind.Armor,
                    Label = "Armor on " + name + " x" + missing,
                    Days = RepairWork.DaysFor(missing, efficiency),
                    Credits = missing * RepairWork.PointCreditBase * tierSquared,
                    Component = realPart
                });
            }
            if (realPart.MaxStructure > realPart.Structure && workPart.Structure >= realPart.MaxStructure)
            {
                int missing = realPart.MaxStructure - realPart.Structure;
                order.Tasks.Add(new RepairTask
                {
                    Kind = RepairKind.Structure,
                    Label = "Structure on " + name + " x" + missing,
                    Days = RepairWork.DaysFor(missing, efficiency),
                    Credits = missing * RepairWork.PointCreditBase * tierSquared,
                    Component = realPart
                });
            }
        }

        void QuoteMountedWeapons(RepairOrder order, int index, ShipComponent workPart, HashSet<ShipWeapon> seen, int efficiency, int tierSquared)
        {
            if (workPart.Weapons == null)
                return;
            for (int w = 0; w < workPart.Weapons.Count; w++)
            {
                ShipWeapon clone = workPart.Weapons[w];
                if (clone == null || !_weaponLinks.TryGetValue(clone, out PartLink link))
                    continue;
                if (link.OriginWeapon != null)
                {
                    seen.Add(link.OriginWeapon);
                    int origin = FindWeapon(link.OriginWeapon);
                    ShipComponent realPart = origin >= 0 ? Real.components[origin] : null;
                    QuoteWeaponCrit(order, realPart, link.OriginWeapon, clone, efficiency, tierSquared);
                    if (origin >= 0 && origin != index)
                    {
                        order.Tasks.Add(new RepairTask
                        {
                            Kind = RepairKind.MoveWeapon,
                            Label = "Move " + ItemName(link.OriginWeapon.Name, "Weapon") + " from " + PartName(realPart) + " to " + PartName(workPart),
                            Days = RepairWork.ReplaceDays,
                            Credits = RepairWork.ReplaceCredits,
                            Component = realPart,
                            Destination = Real.components[index],
                            Weapon = link.OriginWeapon
                        });
                    }
                }
                else if (link.InventoryWeapon != null)
                {
                    order.Tasks.Add(new RepairTask
                    {
                        Kind = RepairKind.InstallWeapon,
                        Label = "Install " + ItemName(link.InventoryWeapon.Name, "Weapon") + " on " + PartName(workPart),
                        Days = RepairWork.ReplaceDays,
                        Credits = RepairWork.ReplaceCredits,
                        Component = Real.components[index],
                        ReplacementWeapon = link.InventoryWeapon
                    });
                }
            }
        }

        void QuoteMountedModules(RepairOrder order, int index, ShipComponent workPart, HashSet<ShipModule> seen, int efficiency, int tierSquared)
        {
            if (workPart.Modules == null)
                return;
            for (int m = 0; m < workPart.Modules.Count; m++)
            {
                ShipModule clone = workPart.Modules[m];
                if (clone == null || !_moduleLinks.TryGetValue(clone, out PartLink link))
                    continue;
                if (link.OriginModule != null)
                {
                    seen.Add(link.OriginModule);
                    int origin = FindModule(link.OriginModule);
                    ShipComponent realPart = origin >= 0 ? Real.components[origin] : null;
                    QuoteModuleCrit(order, realPart, link.OriginModule, clone, efficiency, tierSquared);
                    if (origin >= 0 && origin != index)
                    {
                        order.Tasks.Add(new RepairTask
                        {
                            Kind = RepairKind.MoveModule,
                            Label = "Move " + ItemName(link.OriginModule.Name, "Module") + " from " + PartName(realPart) + " to " + PartName(workPart),
                            Days = RepairWork.ReplaceDays,
                            Credits = RepairWork.ReplaceCredits,
                            Component = realPart,
                            Destination = Real.components[index],
                            Module = link.OriginModule
                        });
                    }
                }
                else if (link.InventoryModule != null)
                {
                    order.Tasks.Add(new RepairTask
                    {
                        Kind = RepairKind.InstallModule,
                        Label = "Install " + ItemName(link.InventoryModule.Name, "Module") + " on " + PartName(workPart),
                        Days = RepairWork.ReplaceDays,
                        Credits = RepairWork.ReplaceCredits,
                        Component = Real.components[index],
                        ReplacementModule = link.InventoryModule
                    });
                }
            }
        }

        void QuoteRemovedWeapons(RepairOrder order, HashSet<ShipWeapon> seen)
        {
            if (Real.components == null)
                return;
            for (int i = 0; i < Real.components.Count; i++)
            {
                ShipComponent part = Real.components[i];
                if (part == null || part.Weapons == null)
                    continue;
                for (int w = 0; w < part.Weapons.Count; w++)
                {
                    ShipWeapon weapon = part.Weapons[w];
                    if (weapon == null || seen.Contains(weapon))
                        continue;
                    order.Tasks.Add(new RepairTask
                    {
                        Kind = RepairKind.RemoveWeapon,
                        Label = "Remove " + ItemName(weapon.Name, "Weapon") + " from " + PartName(part),
                        Days = RepairWork.ReplaceDays,
                        Credits = RepairWork.ReplaceCredits,
                        Component = part,
                        Weapon = weapon
                    });
                }
            }
        }

        void QuoteRemovedModules(RepairOrder order, HashSet<ShipModule> seen)
        {
            if (Real.components == null)
                return;
            for (int i = 0; i < Real.components.Count; i++)
            {
                ShipComponent part = Real.components[i];
                if (part == null || part.Modules == null)
                    continue;
                for (int m = 0; m < part.Modules.Count; m++)
                {
                    ShipModule module = part.Modules[m];
                    if (module == null || seen.Contains(module))
                        continue;
                    order.Tasks.Add(new RepairTask
                    {
                        Kind = RepairKind.RemoveModule,
                        Label = "Remove " + ItemName(module.Name, "Module") + " from " + PartName(part),
                        Days = RepairWork.ReplaceDays,
                        Credits = RepairWork.ReplaceCredits,
                        Component = part,
                        Module = module
                    });
                }
            }
        }

        static void QuoteWeaponCrit(RepairOrder order, ShipComponent part, ShipWeapon origin, ShipWeapon clone, int efficiency, int tierSquared)
        {
            if (origin == null || clone == null || origin.Destroyed || clone.Destroyed)
                return;
            if (clone.CriticalHits > 0 || origin.CriticalHits <= 0)
                return;
            order.Tasks.Add(new RepairTask
            {
                Kind = RepairKind.RepairCrits,
                Label = "Critical hits on " + ItemName(origin.Name, "Weapon") + " x" + origin.CriticalHits,
                Days = RepairWork.DaysFor(RepairWork.CritDays, efficiency) * origin.CriticalHits,
                Credits = origin.CriticalHits * RepairWork.CritCreditBase * tierSquared,
                Component = part,
                Weapon = origin
            });
        }

        static void QuoteModuleCrit(RepairOrder order, ShipComponent part, ShipModule origin, ShipModule clone, int efficiency, int tierSquared)
        {
            if (origin == null || clone == null || origin.Broken || clone.Broken)
                return;
            if (clone.CriticalHits > 0 || origin.CriticalHits <= 0)
                return;
            order.Tasks.Add(new RepairTask
            {
                Kind = RepairKind.RepairCrits,
                Label = "Critical hits on " + ItemName(origin.Name, "Module") + " x" + origin.CriticalHits,
                Days = RepairWork.DaysFor(RepairWork.CritDays, efficiency) * origin.CriticalHits,
                Credits = origin.CriticalHits * RepairWork.CritCreditBase * tierSquared,
                Component = part,
                Module = origin
            });
        }

        int FindWeapon(ShipWeapon weapon)
        {
            if (Real.components == null || weapon == null)
                return -1;
            for (int i = 0; i < Real.components.Count; i++)
            {
                ShipComponent part = Real.components[i];
                if (part != null && part.Weapons != null && part.Weapons.Contains(weapon))
                    return i;
            }
            return -1;
        }

        int FindModule(ShipModule module)
        {
            if (Real.components == null || module == null)
                return -1;
            for (int i = 0; i < Real.components.Count; i++)
            {
                ShipComponent part = Real.components[i];
                if (part != null && part.Modules != null && part.Modules.Contains(module))
                    return i;
            }
            return -1;
        }

        ShipWeapon SpawnWeapon(ShipWeapon spare)
        {
            ShipWeapon clone = spare.Clone();
            clone.CriticalHits = spare.CriticalHits;
            clone.Destroyed = spare.Destroyed;
            _weaponLinks[clone] = new PartLink { InventoryWeapon = spare };
            return clone;
        }

        ShipModule SpawnModule(ShipModule spare)
        {
            ShipModule clone = CloneModule(spare);
            clone.CriticalHits = spare.CriticalHits;
            clone.Broken = spare.Broken;
            _moduleLinks[clone] = new PartLink { InventoryModule = spare };
            return clone;
        }

        void AbandonSpawnedWeapon(bool spawned, ShipWeapon clone)
        {
            if (spawned && clone != null)
                _weaponLinks.Remove(clone);
        }

        void AbandonSpawnedModule(bool spawned, ShipModule clone)
        {
            if (spawned && clone != null)
                _moduleLinks.Remove(clone);
        }

        void ReturnWeaponPick(ShipWeapon pick, bool fromSpare, ShipWeapon spare, List<ShipWeapon> holding)
        {
            if (fromSpare)
            {
                if (pick != null)
                    _weaponLinks.Remove(pick);
                if (spare != null && !Weapons.Contains(spare))
                    Weapons.Add(spare);
                return;
            }
            if (pick != null)
                holding.Add(pick);
        }

        void ReturnModulePick(ShipModule pick, bool fromSpare, ShipModule spare, List<ShipModule> holding)
        {
            if (fromSpare)
            {
                if (pick != null)
                    _moduleLinks.Remove(pick);
                if (spare != null && !Modules.Contains(spare))
                    Modules.Add(spare);
                return;
            }
            if (pick != null)
                holding.Add(pick);
        }

        static void PutWeaponBack(ShipComponent part, ShipWeapon weapon, int index)
        {
            if (part == null || weapon == null)
                return;
            if (part.Weapons == null)
                part.Weapons = new List<ShipWeapon>();
            if (index < 0 || index > part.Weapons.Count)
                index = part.Weapons.Count;
            part.Weapons.Insert(index, weapon);
            weapon.Install(part);
        }

        void SendWeaponToInventory(ShipWeapon weapon)
        {
            if (weapon == null)
                return;
            if (_weaponLinks.TryGetValue(weapon, out PartLink link) && link.InventoryWeapon != null)
            {
                _weaponLinks.Remove(weapon);
                ParkWeapon(link.InventoryWeapon, true);
                return;
            }
            ParkWeapon(weapon, false);
        }

        void SendModuleToInventory(ShipModule module)
        {
            if (module == null)
                return;
            if (_moduleLinks.TryGetValue(module, out PartLink link) && link.InventoryModule != null)
            {
                _moduleLinks.Remove(module);
                ParkModule(link.InventoryModule, true);
                return;
            }
            ParkModule(module, false);
        }

        void ParkWeapon(ShipWeapon weapon, bool spare)
        {
            if (weapon == null)
                return;
            if (spare)
            {
                if (!Weapons.Contains(weapon))
                    Weapons.Add(weapon);
                return;
            }
            if (!RemovedWeapons.Contains(weapon))
                RemovedWeapons.Add(weapon);
        }

        void ParkModule(ShipModule module, bool spare)
        {
            if (module == null)
                return;
            if (spare)
            {
                if (!Modules.Contains(module))
                    Modules.Add(module);
                return;
            }
            if (!RemovedModules.Contains(module))
                RemovedModules.Add(module);
        }

        static void DetachModule(ShipModule module)
        {
            module.Remove();
            if (module.OnRemove != null)
                module.OnRemove.Clear();
        }

        static ShipModule FindEssential(ShipComponent part, ShipModule incoming)
        {
            if (part == null || part.Modules == null || incoming == null || string.IsNullOrEmpty(incoming.EssentialType))
                return null;
            for (int i = 0; i < part.Modules.Count; i++)
            {
                ShipModule module = part.Modules[i];
                if (module == null || module.Optional || ReferenceEquals(module, incoming))
                    continue;
                if (string.Equals(module.EssentialType, incoming.EssentialType, StringComparison.OrdinalIgnoreCase))
                    return module;
            }
            return null;
        }

        public static string ExplainWeapon(Ship ship, ShipComponent part, ShipWeapon weapon)
        {
            if (part == null || weapon == null)
                return "Cannot install.";
            if (Wrecked(part))
                return "Component is destroyed.";
            if (ship != null && ship.WeaponSize < weapon.SizeClass)
                return "Too large for this hull.";
            if (part.WeaponHardpoints < 1)
                return "No weapon slots.";
            if (!part.CanAccept(ShipComponent.CritSlotsOf(weapon)))
                return "Not enough slots.";
            if (ship != null && weapon.WepPowerCost() > ship.WeaponPower)
                return "Not enough weapon power.";
            return "Cannot install.";
        }

        public static string ExplainModule(Ship ship, ShipComponent part, ShipModule module, ShipModule removing)
        {
            if (part == null || module == null)
                return "Cannot install.";
            if (Wrecked(part))
                return "Component is destroyed.";
            if (!part.CanFitSwap(ShipComponent.CritSlotsOf(removing), ShipComponent.CritSlotsOf(module)))
                return "Not enough slots.";
            if (ship == null)
                return "Cannot install.";
            int tier = module.ModuleTier();
            int shipTier = ship.Tier < 1 ? 1 : ship.Tier;
            if (tier > shipTier)
                return "Above the ship's tier.";
            if (module.Optional && !ship.HasTierRoom(module, removing))
                return "Too many tier " + tier + " modules.";
            string power = PowerGap(ship, module, removing);
            if (power != null)
                return power;
            string limit = ship.ModuleLimitReason(module, removing);
            if (limit != null)
                return limit;
            return "Cannot install.";
        }

        static string PowerGap(Ship ship, ShipModule module, ShipModule removing)
        {
            int cpu = ship.ComputerPower;
            int eng = ship.EnginePower;
            int wep = ship.WeaponPower;
            if (removing != null && removing.DrawsPower())
            {
                cpu += ShipModule.PowerCost(removing.CpuCost);
                eng += ShipModule.PowerCost(removing.EngCost);
                wep += ShipModule.PowerCost(removing.WepCost);
            }
            if (module.DrawsPower())
            {
                cpu -= ShipModule.PowerCost(module.CpuCost);
                eng -= ShipModule.PowerCost(module.EngCost);
                wep -= ShipModule.PowerCost(module.WepCost);
            }
            if (cpu >= 0 && eng >= 0 && wep >= 0)
                return null;
            string missing = "";
            if (cpu < 0)
                missing = JoinPool(missing, "CPU");
            if (eng < 0)
                missing = JoinPool(missing, "ENG");
            if (wep < 0)
                missing = JoinPool(missing, "WEP");
            return "Not enough " + missing + ".";
        }

        static string JoinPool(string text, string pool)
        {
            if (text.Length == 0)
                return pool;
            return text + " and " + pool;
        }

        ShipWeapon TakeSpareWeapon(string name)
        {
            for (int i = 0; i < Weapons.Count; i++)
            {
                ShipWeapon item = Weapons[i];
                if (item == null || item.Destroyed || item.Name != name || _weaponLinks.ContainsKey(item))
                    continue;
                Weapons.RemoveAt(i);
                return item;
            }
            return null;
        }

        ShipModule TakeSpareModule(string name)
        {
            for (int i = 0; i < Modules.Count; i++)
            {
                ShipModule item = Modules[i];
                if (item == null || item.Broken || item.Name != name || _moduleLinks.ContainsKey(item))
                    continue;
                Modules.RemoveAt(i);
                return item;
            }
            return null;
        }

        static ShipWeapon TakeNamed(List<ShipWeapon> list, string name, bool undamagedOnly)
        {
            if (list == null)
                return null;
            for (int i = 0; i < list.Count; i++)
            {
                ShipWeapon item = list[i];
                if (item == null || item.Name != name)
                    continue;
                if (undamagedOnly && item.Destroyed)
                    continue;
                list.RemoveAt(i);
                return item;
            }
            return null;
        }

        static ShipModule TakeNamed(List<ShipModule> list, string name, bool undamagedOnly)
        {
            if (list == null)
                return null;
            for (int i = 0; i < list.Count; i++)
            {
                ShipModule item = list[i];
                if (item == null || item.Name != name)
                    continue;
                if (undamagedOnly && item.Broken)
                    continue;
                list.RemoveAt(i);
                return item;
            }
            return null;
        }

        static bool SplitMount(string entry, out string name, out int index)
        {
            name = null;
            index = -1;
            if (string.IsNullOrWhiteSpace(entry))
                return false;
            int bar = entry.LastIndexOf('|');
            if (bar <= 0 || bar >= entry.Length - 1)
                return false;
            name = entry.Substring(0, bar);
            return int.TryParse(entry.Substring(bar + 1), out index);
        }

        static string PartName(ShipComponent part)
        {
            if (part == null || string.IsNullOrEmpty(part.Name))
                return "Component";
            return part.Name;
        }

        static string ItemName(string name, string fallback)
        {
            return string.IsNullOrEmpty(name) ? fallback : name;
        }
    }
}
