using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Net.Http.Headers;
using System.Numerics;
using System.Reflection;
using System.Runtime.ConstrainedExecution;
using System.Runtime.InteropServices;
using System.Threading;

namespace SpaceMercsVibed
{
    public class ShipComponent
    {
        public String Name;
        public Ship PartOf;
        public int Slots;
        public int WeaponHardpoints;
        public int MunitionHardpoints;
        public int Armor;
        public int MaxArmor;
        public int Structure;
        public int MaxStructure;
        public bool Destroyed;
        public List<ShipModule> Modules;
        public List<ShipWeapon> Weapons;
        public ShipComponent(string name, int slots)
        {
            Name=name;
            Slots=slots;
            Modules = new();
            Weapons=new();
        }
        public ShipComponent(ShipComponent template, int armor, int structure, int weaponslots,List<ShipModule> modules, List<ShipWeapon> weapons)
        {
            Name=template.Name;
            Slots=template.Slots;
            Armor = armor;
            MaxArmor = armor;
            Structure = structure;
            MaxStructure = structure;
            Destroyed = false;
            WeaponHardpoints = weaponslots < 0 ? 0 : weaponslots;
            Modules=new();
            foreach(ShipModule m in modules)
            {
                Modules.Add(m);
            }
            Weapons=new();
            foreach(ShipWeapon w in weapons)
            {
                Weapons.Add(w);
            }
        }

        public static int CritSlotsOf(ShipWeapon weapon)
        {
            if (weapon == null || weapon.SizeClass < 0)
                return 0;
            return weapon.SizeClass;
        }

        public static int CritSlotsOf(ShipModule module)
        {
            if (module == null || module.CritPips < 0)
                return 0;
            return module.CritPips;
        }

        public int UsedSlots()
        {
            int used = 0;
            if (Weapons != null)
            {
                for (int i = 0; i < Weapons.Count; i++)
                    used += CritSlotsOf(Weapons[i]);
            }
            if (Modules != null)
            {
                for (int i = 0; i < Modules.Count; i++)
                    used += CritSlotsOf(Modules[i]);
            }
            return used;
        }

        public bool CanAccept(int critSlots)
        {
            if (critSlots < 0)
                critSlots = 0;
            return UsedSlots() + critSlots <= Slots;
        }

        // removedSlots is gear about to leave; addedSlots is the part that would take its place.
        public bool CanFitSwap(int removedSlots, int addedSlots)
        {
            if (removedSlots < 0)
                removedSlots = 0;
            if (addedSlots < 0)
                addedSlots = 0;
            int used = UsedSlots() - removedSlots;
            if (used < 0)
                used = 0;
            return used + addedSlots <= Slots;
        }

        public bool TryMountWeapon(ShipWeapon weapon)
        {
            if (weapon == null || !CanAccept(CritSlotsOf(weapon)))
                return false;
            if (PartOf != null && PartOf.WeaponSize < weapon.SizeClass)
                return false;
            if (PartOf != null && PartOf.WeaponPower < weapon.WepPowerCost())
                return false;
            if (Weapons == null)
                Weapons = new List<ShipWeapon>();
            Weapons.Add(weapon);
            weapon.Install(this);
            return true;
        }

        public bool TryMountModule(ShipModule module)
        {
            if (module == null || !CanAccept(CritSlotsOf(module)))
                return false;
            if (PartOf != null && !PartOf.CanInstallModule(module, null))
                return false;
            if (Modules == null)
                Modules = new List<ShipModule>();
            Modules.Add(module);
            module.Install(this);
            return true;
        }
    }
    public class HullType
    {
        public string Name = "ship";

        public int NumComponents {set; get;} = 4;
        public List<ShipComponent> componentConfig;
        public int slotsPerComponent = 10;
        public int baseCpu = 7;
        public int baseWep = 7;
        public int baseEng = 7;
        public int weaponSize = 1;
        public int weaponSlots = 1;
        public int munitionSlots = 1;

        public static Dictionary<string, HullType> AllHullTypes = new Dictionary<string, HullType>();

        public static void PopulateHullTypes()
        {
            AllHullTypes.Clear();
            HullType _scout = new HullType("Scout", 4, 10, 9, 11, 6, 1, 1, 1);
            HullType _explorer = new HullType("Explorer", 5, 9, 10, 8, 8, 2, 2, 1);
            HullType _yacht = new HullType("Yacht", 6, 8, 10, 10, 6, 1, 1, 2);
        }

        public HullType(string name, int components, int slots, int cpu, int eng, int wep, int weaponsize, int weaponslots, int munitionslots)
        {
            Name=name;
            NumComponents = components;
            componentConfig = new List<ShipComponent>();
            baseCpu = cpu;
            baseEng = eng;
            baseWep = wep;
            munitionSlots = munitionslots;
            weaponSlots = weaponslots;
            weaponSize = weaponsize;
            switch(NumComponents)
            {
                case 3: 
                    componentConfig.Add(new ShipComponent("Hull", slots));
                    componentConfig.Add(new ShipComponent("Port Wing", slots));
                    componentConfig.Add(new ShipComponent("Starboard Wing", slots));
                    break;
                case 4: 
                    componentConfig.Add(new ShipComponent("Forward Hull", slots));
                    componentConfig.Add(new ShipComponent("Aft Hull", slots));
                    componentConfig.Add(new ShipComponent("Port Wing", slots));
                    componentConfig.Add(new ShipComponent("Starboard Wing", slots));
                    break;
                case 5: 
                    componentConfig.Add(new ShipComponent("Forward Hull", slots));
                    componentConfig.Add(new ShipComponent("Center Hull", slots));
                    componentConfig.Add(new ShipComponent("Aft Hull", slots));
                    componentConfig.Add(new ShipComponent("Port Wing", slots));
                    componentConfig.Add(new ShipComponent("Starboard Wing", slots));
                    break;
                case 6: 
                    componentConfig.Add(new ShipComponent("Port Bow", slots));
                    componentConfig.Add(new ShipComponent("Starboard Bow", slots));
                    componentConfig.Add(new ShipComponent("Port Wing", slots));
                    componentConfig.Add(new ShipComponent("Starboard Wing", slots));
                    componentConfig.Add(new ShipComponent("Center Hull", slots));
                    componentConfig.Add(new ShipComponent("Aft Hull", slots));
                    break;
                default:
                    componentConfig.Add(new ShipComponent("Hull", slots));
                    break;
            }
            AllHullTypes.Add(this.Name, this);
        }

    }
    public class ShipQuirk
    {
        public void Install(Ship s)
        {
            
        }
        public void Remove(Ship s)
        {
            
        }
    }    
    public class ShipModule
    {
        public String Name;
        public ShipComponent InstalledLocation = null;
        public int CpuCost = 0;
        public int EngCost = 0;
        public int WepCost = 0;
        public int Tier = 1;
        public int CritPips = 1;
        public int CriticalHits = 0;
        public int Rarity = 0;
        bool Removable = false;
        public bool Optional = false;
        public bool Broken = false;
        public string Description = "";
        public List<string> Tags = new();
        bool _tagsOnShip;
        public List<string> OnInstall = new();
        public List<string> OnRemove = new();
        public List<string> OnCrit = new();
        public List<string> OnDestroy = new();
        public string EssentialType = "";
        public List<string> Requirements = new();
        public string Satisfies = "";
        public List<string> Exclusions = new();
        public bool Unique = true;


        public static Dictionary<string, ShipModule> AllShipModules = new Dictionary<string, ShipModule>();
        
        public ShipModule()
        {
            this.Name = "Broken Module";
        }

        public ShipModule Clone()
        {
            ShipModule sm = new();
            sm.Name = this.Name;
            sm.InstalledLocation = null;
            sm.Removable = this.Removable;
            sm.Optional = this.Optional;
            sm.CritPips = this.CritPips;
            sm.CriticalHits = 0;
            sm.Broken = false;
            sm.CpuCost = this.CpuCost;
            sm.EngCost = this.EngCost;
            sm.WepCost = this.WepCost;
            sm.Tier = this.Tier;
            sm.Rarity = this.Rarity;
            sm.Description = this.Description;
            sm.Tags = CopyNames(this.Tags);
            sm.OnInstall = CopyNames(this.OnInstall);
            sm.OnCrit = CopyNames(this.OnCrit);
            sm.OnDestroy = CopyNames(this.OnDestroy);
            sm.OnRemove = CopyNames(this.OnRemove);
            sm.EssentialType = this.EssentialType;
            sm.Requirements = CopyNames(this.Requirements);
            sm.Satisfies = this.Satisfies ?? "";
            sm.Exclusions = CopyNames(this.Exclusions);
            sm.Unique = this.Unique;
            return sm;
        }

        static List<string> CopyNames(List<string> source)
        {
            if (source == null || source.Count == 0)
                return new List<string>();
            return new List<string>(source);
        }

        public bool IsEngineModule()
        {
            return Name != null && Name.Contains("Drive");
        }

        public bool IsCockpitModule()
        {
            return Name != null && (Name.Contains("Cockpit") || Name.Contains("Cabin"));
        }

        public bool DrawsPower()
        {
            if (Optional)
                return true;
            return PowerCost(CpuCost) + PowerCost(EngCost) + PowerCost(WepCost) > 0;
        }

        public static int PowerCost(int cost)
        {
            return cost < 0 ? 0 : cost;
        }

        public int ModuleTier()
        {
            return Tier < 1 ? 1 : Tier;
        }

        bool _powerSpent;

        void SpendPower()
        {
            if (_powerSpent || !DrawsPower())
                return;
            Ship ship = InstalledLocation != null ? InstalledLocation.PartOf : null;
            if (ship == null)
                return;
            ship.ComputerPower -= PowerCost(CpuCost);
            ship.EnginePower -= PowerCost(EngCost);
            ship.WeaponPower -= PowerCost(WepCost);
            _powerSpent = true;
        }

        void RefundPower()
        {
            if (!_powerSpent)
                return;
            Ship ship = InstalledLocation != null ? InstalledLocation.PartOf : null;
            _powerSpent = false;
            if (ship == null)
                return;
            ship.ComputerPower += PowerCost(CpuCost);
            ship.EnginePower += PowerCost(EngCost);
            ship.WeaponPower += PowerCost(WepCost);
        }

        public void Install(ShipComponent sc)
        {
            this.InstalledLocation = sc;
            ContributeTags();
            ApplyEffects(OnInstall, null, true);
            SpendPower();
        }
        public void Remove()
        {
            RefundPower();
            RetractTags();
            ApplyEffects(OnRemove, null, false);
            this.InstalledLocation = null;
        }

        public bool PowerWasSpent => _powerSpent;
        public bool TagsWereApplied => _tagsOnShip;

        // Places saved gear without running install effects or spending power.
        public void Adopt(ShipComponent home, int criticalHits, bool broken, bool powerSpent, bool tagsOnShip, List<string> onRemove)
        {
            InstalledLocation = home;
            CriticalHits = criticalHits < 0 ? 0 : criticalHits;
            Broken = broken;
            _powerSpent = powerSpent;
            _tagsOnShip = tagsOnShip;
            OnRemove = onRemove == null ? new List<string>() : new List<string>(onRemove);
        }
        public void Crit(Combatant combatant = null)
        {
            if (Broken)
                return;
            this.CriticalHits += 1;
            combatant?.LogModuleCrit(this);
            ApplyEffects(OnCrit, combatant, true);
            if(this.CriticalHits >= this.CritPips) {
                this.Destroy(combatant);
            }
        }
        public void Destroy(Combatant combatant = null)
        {
            if (Broken)
                return;
            RetractTags();
            int slots = CritPips < 0 ? 0 : CritPips;
            if (CriticalHits < slots)
                CriticalHits = slots;
            this.Broken = true;
            // A required module disables the ship and skips configuration effects.
            // Check Explode still runs from OnDestroy. An optional module applies
            // every OnDestroy effect. OnRemove stores the inverse, so a later
            // replacement undoes the penalty instead of stacking it.
            if (!Optional)
            {
                ApplyCheckExplode(OnDestroy, combatant);
                return;
            }
            ApplyEffects(OnDestroy, combatant, true);
        }

        // Uninstall, wipe the crit record and its undo list, then install again.
        public void Repair()
        {
            ShipComponent home = InstalledLocation;
            Remove();
            CriticalHits = 0;
            if (OnRemove == null)
                OnRemove = new List<string>();
            else
                OnRemove.Clear();
            if (home != null)
                Install(home);
        }

        void ApplyEffects(List<string> names, Combatant combatant, bool recordInverse)
        {
            if (names == null || names.Count == 0)
                return;
            Ship ship = InstalledLocation != null ? InstalledLocation.PartOf : null;
            if (ship == null)
                return;
            for (int i = 0; i < names.Count; i++)
            {
                string name = names[i];
                if (name == EffectRegistry.CheckExplodeName)
                {
                    EffectRegistry.CheckExplode(ship, this, combatant);
                    continue;
                }
                if (!EffectRegistry.ApplyShipConfiguration(name, ship, combatant))
                    continue;
                if (!recordInverse)
                    continue;
                string inverse = EffectRegistry.InverseEffectName(name);
                if (string.IsNullOrEmpty(inverse) || !EffectRegistry.HasShipConfiguration(inverse))
                    continue;
                if (OnRemove == null)
                    OnRemove = new List<string>();
                OnRemove.Add(inverse);
            }
        }

        void ApplyCheckExplode(List<string> names, Combatant combatant)
        {
            if (names == null || names.Count == 0)
                return;
            Ship ship = InstalledLocation != null ? InstalledLocation.PartOf : null;
            if (ship == null)
                return;
            for (int i = 0; i < names.Count; i++)
            {
                if (names[i] == EffectRegistry.CheckExplodeName)
                    EffectRegistry.CheckExplode(ship, this, combatant);
            }
        }

        void ContributeTags()
        {
            if (_tagsOnShip || Tags == null)
                return;
            Ship ship = InstalledLocation != null ? InstalledLocation.PartOf : null;
            if (ship == null)
                return;
            for (int i = 0; i < Tags.Count; i++)
                ship.AddEffectTag(Tags[i]);
            _tagsOnShip = true;
        }

        void RetractTags()
        {
            if (!_tagsOnShip)
                return;
            Ship ship = InstalledLocation != null ? InstalledLocation.PartOf : null;
            _tagsOnShip = false;
            if (ship == null || Tags == null)
                return;
            for (int i = 0; i < Tags.Count; i++)
                ship.RemoveEffectTag(Tags[i]);
        }

        public String DisplayName()
        {
            if (this.CriticalHits >= this.CritPips)
            {
                return "[!] "+this.Name+" [DESTROYED]";
            }
            else if(this.CriticalHits != 0)
            {
                return "[!] "+this.Name+" [CRIT: "+this.CriticalHits+"/"+this.CritPips+"]";
            }
            else
            {
                return this.Name;
            }
        }
    }
    public class ShipWeaponType
    {
        public string Name = "";

        public Boolean Ammo = false;
        public static Dictionary<string, ShipWeaponType> AllWeaponTypes = new Dictionary<string, ShipWeaponType>();
        public ShipWeaponType()
        {
        }
    }
    public class ShipWeapon
    {
        public string Name;
        public int SizeClass;
        public int Damage;
        public int CriticalHits;
        public bool Destroyed;
        public int Range;
        public float Cooldown = 10;
        public int Rarity;
        public int Ammunition;
        // Omitted weapons stay in the basic and standard fabrication lists.
        public bool Advanced = false;
        public ShipWeaponType WeaponType;

        public string TypeStr = "";
        public string Description = "";
        public List<string> EffectStrings;
        public List<Action<Combatant>> WeaponEffects;
        public List<string> Tags;
        public ShipComponent InstalledLocation;

        public static Dictionary<string, ShipWeapon> AllWeapons = new();

        public ShipWeapon()
        {
            Tags = new List<string>();
            EffectStrings = new List<string>();
            WeaponEffects = new List<Action<Combatant>>();
            Damage=1;
            Range=1;
            SizeClass=1;
            Ammunition=-1;
        }
        public ShipWeapon Clone()
        {
            ShipWeapon cl = new();
            cl.Name = this.Name;
            cl.Advanced = this.Advanced;
            cl.WeaponType = this.WeaponType;
            cl.Ammunition = this.Ammunition;
            cl.Damage = this.Damage;
            cl.Range = this.Range;
            cl.SizeClass = this.SizeClass;
            cl.Cooldown = this.Cooldown;
            cl.Tags = new List<string>();
            if (this.Tags != null)
            {
                for (int i = 0; i < this.Tags.Count; i++)
                {
                    if (this.Tags[i] != null)
                        cl.Tags.Add(this.Tags[i]);
                }
            }
            cl.Description = this.Description;
            cl.EffectStrings = new List<string>(this.EffectStrings);
            cl.WeaponEffects = new List<Action<Combatant>>(this.WeaponEffects);

            return cl;
        }

        // Derived from size. A size 2 weapon draws 4 WEP.
        public int WepPowerCost()
        {
            int size = SizeClass < 0 ? 0 : SizeClass;
            return size * 2;
        }

        bool _powerSpent;

        public void Install(ShipComponent part)
        {
            InstalledLocation = part;
            if (_powerSpent)
                return;
            Ship ship = part != null ? part.PartOf : null;
            if (ship == null)
                return;
            ship.WeaponPower -= WepPowerCost();
            _powerSpent = true;
        }

        public void Remove()
        {
            if (_powerSpent)
            {
                Ship ship = InstalledLocation != null ? InstalledLocation.PartOf : null;
                _powerSpent = false;
                if (ship != null)
                    ship.WeaponPower += WepPowerCost();
            }
            InstalledLocation = null;
        }

        public bool PowerWasSpent => _powerSpent;

        // Places saved gear without running install effects or spending power.
        public void Adopt(ShipComponent home, int criticalHits, bool destroyed, int ammunition, bool powerSpent)
        {
            InstalledLocation = home;
            CriticalHits = criticalHits < 0 ? 0 : criticalHits;
            Destroyed = destroyed;
            Ammunition = ammunition;
            _powerSpent = powerSpent;
        }

        public String DisplayName()
        {
            String ammoStr = "";
            if(this.Ammunition != -1)
            {
                ammoStr = "["+this.Ammunition+"/"+this.Ammunition+"]";
            }
            string damageStr = " - Damage " + HitDamage();
            if(this.Destroyed)
            {
                return "[!] "+ this.Name + ammoStr + damageStr + "[DESTROYED]";
            }
            if(this.CriticalHits>0)
            {
                return "[!] "+ this.Name + ammoStr + damageStr + "[CRITS: "+this.CriticalHits+"/"+this.SizeClass+"]";
            } else {
                return this.Name + ammoStr + damageStr;
            }
        }

        // Damage dealt after critical hits that left the weapon intact. A full bar destroys it instead.
        public int HitDamage()
        {
            int damage = Damage;
            if (!Destroyed && CriticalHits > 0)
                damage -= CriticalHits;
            if (damage < 0)
                damage = 0;
            return damage;
        }

        // A crit that fills the bar destroys the weapon. One that does not cuts its damage by 1.
        // Ammunition above 0 then rolls Check Explode. Infinite (-1) and empty (0) magazines do not.
        public void Crit(Combatant combatant = null)
        {
            if (Destroyed)
                return;
            CriticalHits += 1;
            bool filled = CriticalHits >= SizeClass;
            if (filled)
                Destroy();
            combatant?.LogWeaponCrit(this);
            if (filled)
                return;
            if (Ammunition > 0)
            {
                Ship ship = InstalledLocation != null ? InstalledLocation.PartOf : null;
                EffectRegistry.CheckExplode(ship, this, combatant);
            }
        }

        public void Destroy()
        {
            int slots = SizeClass < 0 ? 0 : SizeClass;
            if (CriticalHits < slots)
                CriticalHits = slots;
            Destroyed = true;
        }
    }
    public class ShipType
    {
        public string Identifier = "";    
        public string Name = "";
        public string Manufacturer = "";
        public int Rarity;   
        public HullType HullType;
        public string HullTypeStr;
        public string Sprite = "";
        public int TotalArmor = 0;
        public int TotalStructure = 0;
        public int CpuMod = 0;
        public int WepMod = 0;
        public int EngMod = 0;

        public int Tier=1;
        public int Upkeep = 0;

        public int WeaponSize = 1;
        public int[] WeaponSlots = [];

        public String Description = "";

        public int TurnSpeed = 180; // degrees per second
        public int Acceleration = 64; // pixels per second squared
        public int MaxVelocity = 256; // pixels per second

        public List<ShipQuirk> TypeQuirks;
        public List<string> DefaultWeapons;
        public List<string> DefaultModules;
        public List<ShipWeapon> Weapons;
        public List<ShipModule> Modules;

        public static Dictionary<string, ShipType> AllShipTypes = new Dictionary<string, ShipType>();

        public ShipType()
        {
            Weapons = new List<ShipWeapon>();
            TypeQuirks = new List<ShipQuirk>();
            Modules = new List<ShipModule>();
            DefaultWeapons = new List<string>();
            DefaultModules = new List<string>();
        }
        public ShipType(string i, string n, HullType sc, int a, int s, int r, int mc, int me, int mw, int upk)
        {
            Rarity = r;
            TotalArmor = a;
            TotalStructure = s;
            Identifier = i;
            Name = n;
            HullType = sc;
            CpuMod = mc;
            WepMod = mw;
            EngMod = me;
            DefaultWeapons = new List<string>();
            DefaultModules = new List<string>();
            Weapons = new List<ShipWeapon>();
            TypeQuirks = new List<ShipQuirk>();
            Modules = new List<ShipModule>();
        }
    }

    public class Component
    {
        int armor = 0;
        int structure = 0;

        List<ShipModule> modules;

        public Component(int a, int s)
        {
            armor=a;
            structure=s;
            modules = new List<ShipModule>();
        }
    }

    public class Ship
    {
        public string Identifier = "NA-X";
        public string Name = "NA";
        public string Sprite = "";
        public int Shielding = 0;
        public int WeaponPower = 0;
        public int ComputerPower = 0;
        public int EnginePower = 0;
        public int MaxWeaponPower = 0;
        public int MaxComputerPower = 0;
        public int MaxEnginePower = 0;
        public int Upkeep = 0;

        // Eight months of upkeep, then 15% of that total off for every destroyed component.
        // The percent cannot fall below 0. Remainder credits are dropped.
        public int ScrapValue()
        {
            int destroyed = 0;
            if (components != null)
            {
                for (int i = 0; i < components.Count; i++)
                {
                    ShipComponent part = components[i];
                    if (part != null && part.Destroyed)
                        destroyed++;
                }
            }
            int baseValue = Upkeep * 8;
            if (baseValue < 0)
                baseValue = 0;
            int percent = 100 - 15 * destroyed;
            if (percent < 0)
                percent = 0;
            return baseValue * percent / 100;
        }

        public int Tier = 1;
        
        public int WeaponSize = 1;
        public int[] WeaponSlots = [];

        public string Description = "";

        public int TurnSpeed = 180; // degrees per second
        public int Acceleration = 64; // pixels per second squared
        public int MaxVelocity = 256; // pixels per second

        public int PermanentStealthBonus = 0;
        public int PermanentAccuracyBonus = 0;
        public int PermanentSensorBonus = 0;
        public int PermanentShieldingBonus = 0;
        public int PermanentEvasionBonus = 0;
        public int PermanentFiringArcBonus = 0;
        public Dictionary<ShipWeaponType, double> Resistances = new Dictionary<ShipWeaponType, double>();
        public List<ShipComponent> components;
        public HullType ShipClass = null;
        public ShipType Archetype = null;
        public List<string> EffectTags = new();

        public bool HasEffectTag(string tag)
        {
            if (tag == null || EffectTags == null)
                return false;
            for (int i = 0; i < EffectTags.Count; i++)
            {
                if (EffectTags[i] == tag)
                    return true;
            }
            return false;
        }

        public void AddEffectTag(string tag)
        {
            if (string.IsNullOrEmpty(tag))
                return;
            if (EffectTags == null)
                EffectTags = new List<string>();
            EffectTags.Add(tag);
        }

        public void RemoveEffectTag(string tag)
        {
            if (tag == null || EffectTags == null)
                return;
            EffectTags.Remove(tag);
        }
        public List<ShipWeapon> AvailableWeapons()
        {
            List<ShipWeapon> weapons = new();
            foreach(ShipComponent c in this.components)
            {
                foreach(ShipWeapon w in c.Weapons)
                {
                    weapons.Add(w);
                }
            }
            return weapons;
        }
        public String DisplayName()
        {
            bool name = !string.IsNullOrEmpty(Name);
            bool id = !string.IsNullOrEmpty(Identifier);
            if (name && id)
                return Name + " " + Identifier;
            if (name)
                return Name;
            if (id)
                return Identifier;
            return "Ship";
        }

        // A destroyed component, or a destroyed module that is not optional, grounds the ship.
        public bool IsFlightCapable()
        {
            if (components == null)
                return true;
            for (int i = 0; i < components.Count; i++)
            {
                ShipComponent part = components[i];
                if (part == null)
                    continue;
                if (part.Destroyed || (part.MaxStructure > 0 && part.Structure <= 0))
                    return false;
                if (part.Modules == null)
                    continue;
                for (int m = 0; m < part.Modules.Count; m++)
                {
                    ShipModule module = part.Modules[m];
                    if (module != null && module.Broken && !module.Optional)
                        return false;
                }
            }
            return true;
        }

        // Armor, structure, crits, or a broken optional system. A grounded ship is also worn.
        public bool HasWearDamage()
        {
            if (components == null)
                return false;
            for (int i = 0; i < components.Count; i++)
            {
                ShipComponent part = components[i];
                if (part == null)
                    continue;
                if (part.MaxArmor > 0 && part.Armor < part.MaxArmor)
                    return true;
                if (part.MaxStructure > 0 && part.Structure < part.MaxStructure)
                    return true;
                if (part.Modules != null)
                {
                    for (int m = 0; m < part.Modules.Count; m++)
                    {
                        ShipModule module = part.Modules[m];
                        if (module != null && (module.Broken || module.CriticalHits > 0))
                            return true;
                    }
                }
                if (part.Weapons == null)
                    continue;
                for (int w = 0; w < part.Weapons.Count; w++)
                {
                    ShipWeapon weapon = part.Weapons[w];
                    if (weapon != null && (weapon.Destroyed || weapon.CriticalHits > 0))
                        return true;
                }
            }
            return false;
        }

        public static int CountHardpoints(int[] slots, int componentIndex)
        {
            return HardpointsOn(slots, componentIndex);
        }

        // WeaponSlots lists component indexes. A repeated index is another slot on that part.
        static int HardpointsOn(int[] slots, int componentIndex)
        {
            if (slots == null)
                return 0;
            int count = 0;
            for (int n = 0; n < slots.Length; n++)
            {
                if (slots[n] == componentIndex)
                    count++;
            }
            return count;
        }

        void MountDefaultWeapon(int componentIndex, ShipWeapon weapon)
        {
            ShipComponent part = components[componentIndex];
            if (!part.TryMountWeapon(weapon))
                throw new InvalidOperationException(Identifier + " cannot mount " + weapon.Name + " on " + part.Name + " (" + WeaponRejectReason(part, weapon) + ").");
        }

        string WeaponRejectReason(ShipComponent part, ShipWeapon weapon)
        {
            if (part != null && !part.CanAccept(ShipComponent.CritSlotsOf(weapon)))
                return "not enough slots";
            if (weapon != null && WeaponSize < weapon.SizeClass)
                return "weapon size";
            if (weapon != null && WeaponPower < weapon.WepPowerCost())
                return "power pool";
            return "cannot mount";
        }

        void MountDefaultModule(int componentIndex, ShipModule module)
        {
            ShipComponent part = components[componentIndex];
            if (!part.TryMountModule(module))
                throw new InvalidOperationException(Identifier + " cannot mount " + module.Name + " on " + part.Name + " (" + ModuleRejectReason(part, module) + ").");
        }

        string ModuleRejectReason(ShipComponent part, ShipModule module)
        {
            if (part != null && !part.CanAccept(ShipComponent.CritSlotsOf(module)))
                return "not enough slots";
            if (!HasTierRoom(module, null))
                return "tier limit";
            if (!HasPowerFor(module, null))
                return "power pool";
            string limit = ModuleLimitReason(module, null);
            if (limit != null)
                return limit;
            return "cannot mount";
        }

        // Optional modules of this tier already on the ship. removing is about to leave.
        public int OptionalTierCount(int tier, ShipModule removing)
        {
            if (tier < 1)
                tier = 1;
            int count = 0;
            if (components == null)
                return 0;
            for (int i = 0; i < components.Count; i++)
            {
                ShipComponent part = components[i];
                if (part == null || part.Modules == null)
                    continue;
                for (int m = 0; m < part.Modules.Count; m++)
                {
                    ShipModule module = part.Modules[m];
                    if (module == null || !module.Optional || module.ModuleTier() != tier)
                        continue;
                    if (removing != null && ReferenceEquals(module, removing))
                        continue;
                    count++;
                }
            }
            return count;
        }

        public int OptionalTierCap(int tier)
        {
            int shipTier = Tier < 1 ? 1 : Tier;
            if (tier <= 1)
                return 2 * shipTier + 3;
            if (tier > shipTier)
                return 0;
            return 3;
        }

        public bool HasTierRoom(ShipModule module, ShipModule removing)
        {
            if (module == null)
                return false;
            int tier = module.ModuleTier();
            int shipTier = Tier < 1 ? 1 : Tier;
            if (tier > shipTier)
                return false;
            if (!module.Optional)
                return true;
            return OptionalTierCount(tier, removing) < OptionalTierCap(tier);
        }

        public bool HasPowerFor(ShipModule module, ShipModule removing)
        {
            if (module == null)
                return false;
            int cpu = ComputerPower;
            int eng = EnginePower;
            int wep = WeaponPower;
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
            return cpu >= 0 && eng >= 0 && wep >= 0;
        }

        public bool CanInstallModule(ShipModule module, ShipModule removing)
        {
            return HasTierRoom(module, removing) && HasPowerFor(module, removing) && ModuleLimitReason(module, removing) == null;
        }

        // Requirements each need another installed module that satisfies them.
        // An exclusion blocks install while another module satisfies that value.
        // A non-empty Satisfies blocks install while another module excludes that value.
        // A unique module cannot share its name with another module already on the ship.
        // The incoming module and the one being removed do not count.
        public string ModuleLimitReason(ShipModule module, ShipModule removing)
        {
            if (module == null)
                return "Cannot install.";
            if (module.Unique && HasSameName(module, removing))
                return "Duplicate Module.";
            if (module.Requirements != null)
            {
                for (int i = 0; i < module.Requirements.Count; i++)
                {
                    string need = module.Requirements[i];
                    if (string.IsNullOrWhiteSpace(need))
                        continue;
                    if (!OtherSatisfies(need, module, removing))
                        return "Requires " + need + ".";
                }
            }
            if (module.Exclusions != null)
            {
                for (int i = 0; i < module.Exclusions.Count; i++)
                {
                    string ban = module.Exclusions[i];
                    if (string.IsNullOrWhiteSpace(ban))
                        continue;
                    if (OtherSatisfies(ban, module, removing))
                        return "Excludes " + ban + ".";
                }
            }
            if (!string.IsNullOrWhiteSpace(module.Satisfies) && OtherExcludes(module.Satisfies, module, removing))
                return "Excluded by " + module.Satisfies + ".";
            return null;
        }

        // leaving is the module coming off. arriving is its replacement, or null when it is only being removed.
        // A dependent that still has another provider, including arriving, does not block the removal.
        public string RemovalBlockReason(ShipModule leaving, ShipModule arriving)
        {
            if (leaving == null || string.IsNullOrWhiteSpace(leaving.Satisfies) || components == null)
                return null;
            string value = leaving.Satisfies;
            var names = new List<string>();
            for (int i = 0; i < components.Count; i++)
            {
                ShipComponent part = components[i];
                if (part == null || part.Modules == null)
                    continue;
                for (int m = 0; m < part.Modules.Count; m++)
                {
                    ShipModule other = part.Modules[m];
                    if (other == null || ReferenceEquals(other, leaving) || ReferenceEquals(other, arriving))
                        continue;
                    if (!Requires(other, value) || ProviderRemains(value, leaving, arriving, other))
                        continue;
                    string name = string.IsNullOrWhiteSpace(other.Name) ? other.DisplayName() : other.Name;
                    names.Add(name);
                }
            }
            if (names.Count == 0)
                return null;
            if (names.Count == 1)
                return names[0] + " depends on this module. Remove it first.";
            string list = names[0];
            for (int n = 1; n < names.Count - 1; n++)
                list += ", " + names[n];
            list += " and " + names[names.Count - 1];
            return list + " depend on this module. Remove them first.";
        }

        bool ProviderRemains(string value, ShipModule leaving, ShipModule arriving, ShipModule dependent)
        {
            if (arriving != null && !ReferenceEquals(arriving, leaving) && !ReferenceEquals(arriving, dependent)
                && string.Equals(arriving.Satisfies, value, StringComparison.Ordinal))
                return true;
            for (int i = 0; i < components.Count; i++)
            {
                ShipComponent part = components[i];
                if (part == null || part.Modules == null)
                    continue;
                for (int m = 0; m < part.Modules.Count; m++)
                {
                    ShipModule other = part.Modules[m];
                    if (other == null || ReferenceEquals(other, leaving) || ReferenceEquals(other, dependent))
                        continue;
                    if (string.Equals(other.Satisfies, value, StringComparison.Ordinal))
                        return true;
                }
            }
            return false;
        }

        static bool Requires(ShipModule module, string value)
        {
            if (module == null || module.Requirements == null)
                return false;
            for (int i = 0; i < module.Requirements.Count; i++)
            {
                if (string.Equals(module.Requirements[i], value, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        bool HasSameName(ShipModule incoming, ShipModule removing)
        {
            if (incoming == null || string.IsNullOrEmpty(incoming.Name) || components == null)
                return false;
            for (int i = 0; i < components.Count; i++)
            {
                ShipComponent part = components[i];
                if (part == null || part.Modules == null)
                    continue;
                for (int m = 0; m < part.Modules.Count; m++)
                {
                    ShipModule other = part.Modules[m];
                    if (other == null || ReferenceEquals(other, incoming) || ReferenceEquals(other, removing))
                        continue;
                    if (string.Equals(other.Name, incoming.Name, StringComparison.Ordinal))
                        return true;
                }
            }
            return false;
        }

        bool OtherSatisfies(string value, ShipModule incoming, ShipModule removing)
        {
            return OtherMatch(incoming, removing, value, true);
        }

        bool OtherExcludes(string value, ShipModule incoming, ShipModule removing)
        {
            return OtherMatch(incoming, removing, value, false);
        }

        bool OtherMatch(ShipModule incoming, ShipModule removing, string value, bool matchSatisfies)
        {
            if (components == null || string.IsNullOrEmpty(value))
                return false;
            for (int i = 0; i < components.Count; i++)
            {
                ShipComponent part = components[i];
                if (part == null || part.Modules == null)
                    continue;
                for (int m = 0; m < part.Modules.Count; m++)
                {
                    ShipModule other = part.Modules[m];
                    if (other == null || ReferenceEquals(other, incoming) || ReferenceEquals(other, removing))
                        continue;
                    if (matchSatisfies)
                    {
                        if (string.Equals(other.Satisfies, value, StringComparison.Ordinal))
                            return true;
                    }
                    else if (ListHas(other.Exclusions, value))
                        return true;
                }
            }
            return false;
        }

        static bool ListHas(List<string> list, string value)
        {
            if (list == null)
                return false;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], value, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        public Ship()
        {
            components = new List<ShipComponent>();
            EffectTags = new List<string>();
            Resistances = new Dictionary<ShipWeaponType, double>();
            WeaponSlots = Array.Empty<int>();
        }

        // Hull and class only. Equipment is mounted afterwards so install rules spend the pools.
        public Ship CreateWorkingCopy()
        {
            Ship copy = new Ship();
            copy.Identifier = Identifier;
            copy.Name = Name;
            copy.Sprite = Sprite;
            copy.ShipClass = ShipClass;
            ShipType type = Archetype;
            if (type == null && !string.IsNullOrEmpty(Identifier)
                && ShipType.AllShipTypes != null
                && ShipType.AllShipTypes.ContainsKey(Identifier))
                type = ShipType.AllShipTypes[Identifier];
            copy.Archetype = type;
            copy.Tier = Tier;
            copy.Upkeep = Upkeep;
            copy.WeaponSize = WeaponSize;
            copy.WeaponSlots = WeaponSlots != null ? (int[])WeaponSlots.Clone() : Array.Empty<int>();
            copy.Description = Description;
            copy.MaxWeaponPower = MaxWeaponPower;
            copy.MaxComputerPower = MaxComputerPower;
            copy.MaxEnginePower = MaxEnginePower;
            copy.WeaponPower = MaxWeaponPower;
            copy.ComputerPower = MaxComputerPower;
            copy.EnginePower = MaxEnginePower;
            if (type != null)
            {
                copy.Acceleration = type.Acceleration;
                copy.TurnSpeed = type.TurnSpeed;
                copy.MaxVelocity = type.MaxVelocity;
            }
            else
            {
                copy.Acceleration = Acceleration;
                copy.TurnSpeed = TurnSpeed;
                copy.MaxVelocity = MaxVelocity;
            }
            copy.components = new List<ShipComponent>();
            if (components == null)
                return copy;
            for (int i = 0; i < components.Count; i++)
            {
                ShipComponent part = components[i];
                if (part == null)
                {
                    copy.components.Add(null);
                    continue;
                }
                ShipComponent twin = new ShipComponent(part.Name, part.Slots);
                twin.PartOf = copy;
                twin.Armor = part.Armor;
                twin.MaxArmor = part.MaxArmor;
                twin.Structure = part.Structure;
                twin.MaxStructure = part.MaxStructure;
                twin.Destroyed = part.Destroyed;
                twin.WeaponHardpoints = part.WeaponHardpoints;
                twin.MunitionHardpoints = part.MunitionHardpoints;
                copy.components.Add(twin);
            }
            return copy;
        }

        public Ship(string identifier, string name, int armor, int structure, ShipType shipclass, int cpu, int eng, int wep, int upkeep)
        {
            Identifier = identifier;
            Name = name;
            ShipClass = shipclass.HullType;
            Archetype = shipclass;
            WeaponPower = wep;
            ComputerPower = cpu;
            EnginePower = eng;
            MaxWeaponPower = wep;
            MaxComputerPower = cpu;
            MaxEnginePower = eng;
            Upkeep = upkeep;
            Acceleration = shipclass.Acceleration;
            TurnSpeed = shipclass.TurnSpeed;
            MaxVelocity = shipclass.MaxVelocity;
            components = new List<ShipComponent>();
            Sprite = shipclass.Sprite ?? "";
            Tier = shipclass.Tier;
            WeaponSize = shipclass.WeaponSize;
            WeaponSlots = shipclass.WeaponSlots != null ? (int[])shipclass.WeaponSlots.Clone() : Array.Empty<int>();
            Description = shipclass.Description;
            for(int i=0; i < shipclass.HullType.componentConfig.Count;++i)
            {
                ShipComponent componentCfg = shipclass.HullType.componentConfig[i];
                int hardpointCount = HardpointsOn(WeaponSlots, i);
                ShipComponent c = new ShipComponent(componentCfg, armor/shipclass.HullType.NumComponents, structure/shipclass.HullType.NumComponents, hardpointCount, [], []);
                c.PartOf = this;
                c.WeaponHardpoints = hardpointCount;
                components.Add(c);
            }
            foreach(String dw in shipclass.DefaultWeapons)
            {
                String[] weaponConfig = dw.Split("|");
                int componentIndex = 0;
                componentIndex = Int32.Parse(weaponConfig[1]);

                ShipWeapon w = ShipWeapon.AllWeapons[weaponConfig[0]].Clone();
                MountDefaultWeapon(componentIndex, w);
            }
            foreach(String mod in shipclass.DefaultModules)
            {
                String[] moduleConfig = mod.Split("|");
                int componentIndex = 0;
                componentIndex = Int32.Parse(moduleConfig[1]);

                ShipModule m = ShipModule.AllShipModules[moduleConfig[0]].Clone();
                MountDefaultModule(componentIndex, m);
            }
            DatasphereLibrary.Observe(this);
        }
        public Ship(ShipType s)
        {
            Identifier=s.Identifier;
            Name=s.Name;
            ShipClass=s.HullType;
            Archetype=s;
            ComputerPower=s.HullType.baseCpu+s.CpuMod;
            EnginePower=s.HullType.baseEng+s.EngMod;
            WeaponPower=s.HullType.baseWep+s.WepMod;
            MaxComputerPower=ComputerPower;
            MaxEnginePower=EnginePower;
            MaxWeaponPower=WeaponPower;
            Upkeep=s.Upkeep;
            Tier = s.Tier;
            Sprite = s.Sprite ?? "";
            components = new();
            Resistances = new();
            this.Acceleration = s.Acceleration;
            this.TurnSpeed = s.TurnSpeed;
            this.MaxVelocity = s.MaxVelocity;
            WeaponSize = s.WeaponSize;
            WeaponSlots = s.WeaponSlots != null ? (int[])s.WeaponSlots.Clone() : Array.Empty<int>();
            Description = s.Description;
            for(int i=0; i < s.HullType.componentConfig.Count;++i)
            {
                ShipComponent componentCfg = s.HullType.componentConfig[i];
                int hardpointCount = HardpointsOn(WeaponSlots, i);
                ShipComponent c = new ShipComponent(componentCfg, s.TotalArmor/ShipClass.NumComponents, s.TotalStructure/ShipClass.NumComponents, hardpointCount, [], []);
                c.PartOf = this;
                c.WeaponHardpoints = hardpointCount;
                components.Add(c);
            }
            foreach(String dw in s.DefaultWeapons)
            {
                String[] weaponConfig = dw.Split("|");
                int componentIndex = 0;
                componentIndex = Int32.Parse(weaponConfig[1]);

                ShipWeapon w = ShipWeapon.AllWeapons[weaponConfig[0]].Clone();
                MountDefaultWeapon(componentIndex, w);
            }
            foreach(String mod in s.DefaultModules)
            {
                String[] moduleConfig = mod.Split("|");
                int componentIndex = 0;
                componentIndex = Int32.Parse(moduleConfig[1]);

                ShipModule m = ShipModule.AllShipModules[moduleConfig[0]].Clone();
                MountDefaultModule(componentIndex, m);
            }
            DatasphereLibrary.Observe(this);
        }
    }
}