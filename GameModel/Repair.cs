using System.Collections.Generic;

namespace SpaceMercsVibed
{
    public enum RepairKind
    {
        RebuildComponent,
        Armor,
        Structure,
        RepairCrits,
        ReplaceWeapon,
        ReplaceModule,
        InstallWeapon,
        InstallModule,
        RemoveWeapon,
        RemoveModule,
        MoveWeapon,
        MoveModule
    }

    public class RepairTask
    {
        public RepairKind Kind;
        public string Label;
        public int Days;
        public int Credits;
        public ShipComponent Component;
        public ShipWeapon Weapon;
        public ShipModule Module;
        public ShipWeapon ReplacementWeapon;
        public ShipModule ReplacementModule;
        public ShipComponent Destination;
    }

    public class RepairOrder
    {
        public Ship Ship;
        public List<RepairTask> Tasks = new();
        public List<string> Unavailable = new();
        public int DaysRemaining;
        public int CreditsPaid;

        public int TotalDays
        {
            get
            {
                int days = 0;
                for (int i = 0; i < Tasks.Count; i++)
                    days += Tasks[i].Days;
                return days;
            }
        }

        public int TotalCredits
        {
            get
            {
                int credits = 0;
                for (int i = 0; i < Tasks.Count; i++)
                    credits += Tasks[i].Credits;
                return credits;
            }
        }

        public bool TryAccept(CompanyRecord company)
        {
            if (company == null || Ship == null || Tasks.Count == 0)
                return false;
            if (company.ActiveRepair != null)
                return false;
            if (company.DeployedShips != null && company.DeployedShips.Contains(Ship))
                return false;

            int cost = TotalCredits;
            if (cost < 0)
                cost = 0;
            if (company.Credits < cost)
                return false;

            for (int i = 0; i < Tasks.Count; i++)
            {
                RepairTask task = Tasks[i];
                if (ReservesWeapon(task.Kind))
                {
                    if (task.ReplacementWeapon == null || company.WeaponInventory == null
                        || !company.WeaponInventory.Contains(task.ReplacementWeapon))
                        return false;
                }
                else if (ReservesModule(task.Kind))
                {
                    if (task.ReplacementModule == null || company.ModuleInventory == null
                        || !company.ModuleInventory.Contains(task.ReplacementModule))
                        return false;
                }
            }

            for (int i = 0; i < Tasks.Count; i++)
            {
                RepairTask task = Tasks[i];
                if (ReservesWeapon(task.Kind))
                    company.WeaponInventory.Remove(task.ReplacementWeapon);
                else if (ReservesModule(task.Kind))
                    company.ModuleInventory.Remove(task.ReplacementModule);
            }

            company.Credits -= cost;
            CreditsPaid = cost;
            DaysRemaining = TotalDays;
            if (DaysRemaining < 1)
                DaysRemaining = 1;
            company.ActiveRepair = this;
            return true;
        }

        public void Cancel(CompanyRecord company)
        {
            if (company == null || company.ActiveRepair != this)
                return;

            company.Credits += CreditsPaid;
            CreditsPaid = 0;
            for (int i = 0; i < Tasks.Count; i++)
            {
                RepairTask task = Tasks[i];
                if (ReservesWeapon(task.Kind) && task.ReplacementWeapon != null
                    && company.WeaponInventory != null && !company.WeaponInventory.Contains(task.ReplacementWeapon))
                    company.WeaponInventory.Add(task.ReplacementWeapon);
                else if (ReservesModule(task.Kind) && task.ReplacementModule != null
                    && company.ModuleInventory != null && !company.ModuleInventory.Contains(task.ReplacementModule))
                    company.ModuleInventory.Add(task.ReplacementModule);
            }
            company.ActiveRepair = null;
        }

        // One day of yard time. Repairs land together when the order reaches zero.
        public bool Advance(CompanyRecord company)
        {
            DaysRemaining--;
            if (DaysRemaining > 0)
                return false;
            Apply(company);
            return true;
        }

        void Apply(CompanyRecord company)
        {
            for (int pass = 0; pass < 3; pass++)
            {
                for (int i = 0; i < Tasks.Count; i++)
                {
                    RepairTask task = Tasks[i];
                    if (pass == 0)
                        ApplyHull(task);
                    else if (pass == 1)
                        ApplyDetach(company, task);
                    else
                        ApplyMount(company, task);
                }
            }
        }

        static void ApplyHull(RepairTask task)
        {
            if (task.Component == null)
                return;
            if (task.Kind == RepairKind.RebuildComponent)
            {
                task.Component.Destroyed = false;
                task.Component.Armor = task.Component.MaxArmor;
                task.Component.Structure = task.Component.MaxStructure;
            }
            else if (task.Kind == RepairKind.Armor && !task.Component.Destroyed)
            {
                task.Component.Armor = task.Component.MaxArmor;
            }
            else if (task.Kind == RepairKind.Structure && !task.Component.Destroyed)
            {
                task.Component.Structure = task.Component.MaxStructure;
            }
            else if (task.Kind == RepairKind.RepairCrits)
            {
                if (task.Weapon != null && !task.Weapon.Destroyed)
                    task.Weapon.CriticalHits = 0;
                if (task.Module != null && !task.Module.Broken)
                    task.Module.Repair();
            }
        }

        static void ApplyDetach(CompanyRecord company, RepairTask task)
        {
            if (task.Kind == RepairKind.ReplaceWeapon && task.ReplacementWeapon != null)
            {
                ShipComponent part = task.Component;
                bool lifted = part != null && part.Weapons != null && task.Weapon != null && part.Weapons.Remove(task.Weapon);
                if (lifted)
                    task.Weapon.Remove();
                if (lifted && part.TryMountWeapon(task.ReplacementWeapon))
                    return;
                if (lifted)
                {
                    part.Weapons.Add(task.Weapon);
                    task.Weapon.Install(part);
                }
                ReturnSpare(company, task);
                return;
            }
            if (task.Kind == RepairKind.ReplaceModule && task.ReplacementModule != null)
            {
                ShipComponent part = task.Component;
                int freed = ShipComponent.CritSlotsOf(task.Module);
                int need = ShipComponent.CritSlotsOf(task.ReplacementModule);
                bool lifted = part != null && part.Modules != null && task.Module != null
                    && part.Modules.Contains(task.Module)
                    && part.CanFitSwap(freed, need)
                    && (part.PartOf == null || part.PartOf.CanInstallModule(task.ReplacementModule, task.Module))
                    && (part.PartOf == null || part.PartOf.RemovalBlockReason(task.Module, task.ReplacementModule) == null)
                    && part.Modules.Remove(task.Module);
                if (!lifted)
                {
                    ReturnSpare(company, task);
                    return;
                }
                task.Module.Remove();
                part.Modules.Add(task.ReplacementModule);
                task.ReplacementModule.Install(part);
                return;
            }
            if (task.Kind == RepairKind.RemoveWeapon || task.Kind == RepairKind.MoveWeapon)
            {
                ShipComponent part = task.Component;
                if (part == null || part.Weapons == null || task.Weapon == null || !part.Weapons.Remove(task.Weapon))
                    return;
                task.Weapon.Remove();
                if (task.Kind == RepairKind.RemoveWeapon && !task.Weapon.Destroyed)
                    AddWeapon(company, task.Weapon);
                return;
            }
            if (task.Kind == RepairKind.RemoveModule || task.Kind == RepairKind.MoveModule)
            {
                ShipComponent part = task.Component;
                if (part == null || part.Modules == null || task.Module == null)
                    return;
                if (task.Kind == RepairKind.RemoveModule && part.PartOf != null
                    && part.PartOf.RemovalBlockReason(task.Module, null) != null)
                    return;
                if (!part.Modules.Remove(task.Module))
                    return;
                task.Module.Remove();
                if (task.Kind == RepairKind.RemoveModule && !task.Module.Broken)
                    AddModule(company, task.Module);
            }
        }

        static void ApplyMount(CompanyRecord company, RepairTask task)
        {
            if (task.Kind == RepairKind.MoveWeapon && task.Weapon != null)
            {
                ShipComponent dest = task.Destination;
                if (dest != null && dest.TryMountWeapon(task.Weapon))
                    return;
                if (task.Component != null)
                {
                    if (task.Component.Weapons == null)
                        task.Component.Weapons = new List<ShipWeapon>();
                    task.Component.Weapons.Add(task.Weapon);
                    task.Weapon.Install(task.Component);
                }
                return;
            }
            if (task.Kind == RepairKind.MoveModule && task.Module != null)
            {
                ShipComponent dest = task.Destination;
                if (dest != null && dest.TryMountModule(task.Module))
                    return;
                if (task.Component != null)
                {
                    if (task.Component.Modules == null)
                        task.Component.Modules = new List<ShipModule>();
                    task.Component.Modules.Add(task.Module);
                    task.Module.Install(task.Component);
                }
                return;
            }
            if (task.Kind == RepairKind.InstallWeapon && task.ReplacementWeapon != null)
            {
                if (task.Component != null && task.Component.TryMountWeapon(task.ReplacementWeapon))
                    return;
                ReturnSpare(company, task);
                return;
            }
            if (task.Kind == RepairKind.InstallModule && task.ReplacementModule != null)
            {
                if (task.Component != null && task.Component.TryMountModule(task.ReplacementModule))
                    return;
                ReturnSpare(company, task);
            }
        }

        static void AddWeapon(CompanyRecord company, ShipWeapon weapon)
        {
            if (company == null || weapon == null || company.WeaponInventory == null)
                return;
            if (!company.WeaponInventory.Contains(weapon))
                company.WeaponInventory.Add(weapon);
        }

        static void AddModule(CompanyRecord company, ShipModule module)
        {
            if (company == null || module == null || company.ModuleInventory == null)
                return;
            if (!company.ModuleInventory.Contains(module))
                company.ModuleInventory.Add(module);
        }

        static bool ReservesWeapon(RepairKind kind)
        {
            return kind == RepairKind.ReplaceWeapon || kind == RepairKind.InstallWeapon;
        }

        static bool ReservesModule(RepairKind kind)
        {
            return kind == RepairKind.ReplaceModule || kind == RepairKind.InstallModule;
        }

        static void ReturnSpare(CompanyRecord company, RepairTask task)
        {
            if (company == null || task == null)
                return;
            if (ReservesWeapon(task.Kind) && task.ReplacementWeapon != null
                && company.WeaponInventory != null && !company.WeaponInventory.Contains(task.ReplacementWeapon))
                company.WeaponInventory.Add(task.ReplacementWeapon);
            else if (ReservesModule(task.Kind) && task.ReplacementModule != null
                && company.ModuleInventory != null && !company.ModuleInventory.Contains(task.ReplacementModule))
                company.ModuleInventory.Add(task.ReplacementModule);
        }
    }

    public static class RepairWork
    {
        public const int RebuildDays = 50;
        public const int RebuildCreditBase = 3000;
        public const int PointCreditBase = 100;
        public const int CritDays = 10;
        public const int CritCreditBase = 100;
        public const int ReplaceDays = 1;
        public const int ReplaceCredits = 1000;

        public static string DayLabel(int days)
        {
            if (days == 1)
                return "1 day";
            return days + " days";
        }

        // Null when the ship has no hull damage, crits, or destroyed systems.
        public static RepairOrder Quote(CompanyRecord company, Ship ship)
        {
            if (company == null || ship == null || ship.components == null)
                return null;

            int efficiency = company.HangarEfficiency;
            if (efficiency < 1)
                efficiency = 1;
            int tierSquared = TierSquared(ship);
            RepairOrder order = new RepairOrder { Ship = ship };
            List<ShipWeapon> heldWeapons = new();
            List<ShipModule> heldModules = new();

            for (int c = 0; c < ship.components.Count; c++)
            {
                ShipComponent part = ship.components[c];
                if (part == null)
                    continue;
                string partName = string.IsNullOrEmpty(part.Name) ? "Component" : part.Name;
                bool destroyed = part.Destroyed || (part.MaxStructure > 0 && part.Structure <= 0);
                if (destroyed)
                {
                    order.Tasks.Add(new RepairTask
                    {
                        Kind = RepairKind.RebuildComponent,
                        Label = "Rebuild " + partName + " (hull only)",
                        Days = DaysFor(RebuildDays, efficiency),
                        Credits = RebuildCreditBase * tierSquared,
                        Component = part
                    });
                }
                else
                {
                    int armorMissing = part.MaxArmor - part.Armor;
                    if (armorMissing < 0)
                        armorMissing = 0;
                    if (armorMissing > 0)
                    {
                        order.Tasks.Add(new RepairTask
                        {
                            Kind = RepairKind.Armor,
                            Label = "Armor on " + partName + " x" + armorMissing,
                            Days = DaysFor(armorMissing, efficiency),
                            Credits = armorMissing * PointCreditBase * tierSquared,
                            Component = part
                        });
                    }

                    int structureMissing = part.MaxStructure - part.Structure;
                    if (structureMissing < 0)
                        structureMissing = 0;
                    if (structureMissing > 0)
                    {
                        order.Tasks.Add(new RepairTask
                        {
                            Kind = RepairKind.Structure,
                            Label = "Structure on " + partName + " x" + structureMissing,
                            Days = DaysFor(structureMissing, efficiency),
                            Credits = structureMissing * PointCreditBase * tierSquared,
                            Component = part
                        });
                    }
                }

                if (part.Weapons != null)
                {
                    for (int w = 0; w < part.Weapons.Count; w++)
                        QuoteWeapon(company, order, part, partName, part.Weapons[w], efficiency, tierSquared, heldWeapons);
                }
                if (part.Modules != null)
                {
                    for (int m = 0; m < part.Modules.Count; m++)
                        QuoteModule(company, order, part, partName, part.Modules[m], efficiency, tierSquared, heldModules);
                }
            }

            if (order.Tasks.Count == 0 && order.Unavailable.Count == 0)
                return null;
            return order;
        }

        static void QuoteWeapon(CompanyRecord company, RepairOrder order, ShipComponent part, string partName, ShipWeapon weapon, int efficiency, int tierSquared, List<ShipWeapon> held)
        {
            if (weapon == null)
                return;
            string name = string.IsNullOrEmpty(weapon.Name) ? "Weapon" : weapon.Name;
            if (weapon.Destroyed)
            {
                ShipWeapon spare = TakeWeapon(company, name, held);
                if (spare == null)
                {
                    order.Unavailable.Add("No spare " + name + " for " + partName);
                    return;
                }
                order.Tasks.Add(new RepairTask
                {
                    Kind = RepairKind.ReplaceWeapon,
                    Label = "Replace " + name + " on " + partName,
                    Days = ReplaceDays,
                    Credits = ReplaceCredits,
                    Component = part,
                    Weapon = weapon,
                    ReplacementWeapon = spare
                });
                return;
            }

            if (weapon.CriticalHits <= 0)
                return;
            order.Tasks.Add(new RepairTask
            {
                Kind = RepairKind.RepairCrits,
                Label = "Critical hits on " + name + " x" + weapon.CriticalHits,
                Days = DaysFor(CritDays, efficiency) * weapon.CriticalHits,
                Credits = weapon.CriticalHits * CritCreditBase * tierSquared,
                Component = part,
                Weapon = weapon
            });
        }

        static void QuoteModule(CompanyRecord company, RepairOrder order, ShipComponent part, string partName, ShipModule module, int efficiency, int tierSquared, List<ShipModule> held)
        {
            if (module == null)
                return;
            string name = string.IsNullOrEmpty(module.Name) ? "Module" : module.Name;
            if (module.Broken)
            {
                ShipModule spare = TakeModule(company, name, held);
                if (spare == null)
                {
                    order.Unavailable.Add("No spare " + name + " for " + partName);
                    return;
                }
                order.Tasks.Add(new RepairTask
                {
                    Kind = RepairKind.ReplaceModule,
                    Label = "Replace " + name + " on " + partName,
                    Days = ReplaceDays,
                    Credits = ReplaceCredits,
                    Component = part,
                    Module = module,
                    ReplacementModule = spare
                });
                return;
            }

            if (module.CriticalHits <= 0)
                return;
            order.Tasks.Add(new RepairTask
            {
                Kind = RepairKind.RepairCrits,
                Label = "Critical hits on " + name + " x" + module.CriticalHits,
                Days = DaysFor(CritDays, efficiency) * module.CriticalHits,
                Credits = module.CriticalHits * CritCreditBase * tierSquared,
                Component = part,
                Module = module
            });
        }

        static ShipWeapon TakeWeapon(CompanyRecord company, string name, List<ShipWeapon> held)
        {
            List<ShipWeapon> inventory = company.WeaponInventory;
            if (inventory == null)
                return null;
            for (int i = 0; i < inventory.Count; i++)
            {
                ShipWeapon item = inventory[i];
                if (item == null || item.Destroyed || item.Name != name || held.Contains(item))
                    continue;
                held.Add(item);
                return item;
            }
            return null;
        }

        static ShipModule TakeModule(CompanyRecord company, string name, List<ShipModule> held)
        {
            List<ShipModule> inventory = company.ModuleInventory;
            if (inventory == null)
                return null;
            for (int i = 0; i < inventory.Count; i++)
            {
                ShipModule item = inventory[i];
                if (item == null || item.Broken || item.Name != name || held.Contains(item))
                    continue;
                held.Add(item);
                return item;
            }
            return null;
        }

        public static int TierSquared(Ship ship)
        {
            int tier = ship.Tier;
            if (tier < 0)
                tier = 0;
            return tier * tier;
        }

        // numerator / perDay, rounded up. perDay below 1 is treated as 1.
        public static int DaysFor(int numerator, int perDay)
        {
            if (numerator <= 0)
                return 0;
            if (perDay < 1)
                perDay = 1;
            return (numerator + perDay - 1) / perDay;
        }
    }
}
