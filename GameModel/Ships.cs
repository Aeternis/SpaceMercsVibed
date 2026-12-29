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
    }
    public class HullType
    {
        public string Name = "ship";

        public char Symbol = '?';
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
            HullType _scout = new HullType("Scout", '△', 4, 10, 9, 11, 6, 1, 1, 1);
            HullType _explorer = new HullType("Explorer", '◇', 5, 9, 10, 8, 8, 2, 2, 1);
            HullType _yacht = new HullType("Yacht", '▯', 6, 8, 10, 10, 6, 1, 1, 2);
        }

        public HullType(string name, char symbol, int components, int slots, int cpu, int eng, int wep, int weaponsize, int weaponslots, int munitionslots)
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
            Symbol = symbol;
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
                    componentConfig.Add(new ShipComponent("Main Hull", slots));
                    componentConfig.Add(new ShipComponent("Stern Hull", slots));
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
        int CpuCost = 0;
        int EngCost = 0;
        int WepCost = 0;
        public int CritPips = 1;
        public int CriticalHits = 0;
        public int Rarity = 0;
        bool Removable = false;
        public bool Optional = false;
        public bool Broken = false;
        public string Description = "";
        List<string> Tags = new();
        public List<string> OnInstall = new();
        public List<string> OnRemove = new();
        public List<string> OnCrit = new();
        public List<string> OnDestroy = new();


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
            sm.Rarity = this.Rarity;
            sm.Description = this.Description;
            sm.Tags = CopyNames(this.Tags);
            sm.OnInstall = CopyNames(this.OnInstall);
            sm.OnCrit = CopyNames(this.OnCrit);
            sm.OnDestroy = CopyNames(this.OnDestroy);
            sm.OnRemove = CopyNames(this.OnRemove);
            return sm;
        }

        static List<string> CopyNames(List<string> source)
        {
            if (source == null || source.Count == 0)
                return new List<string>();
            return new List<string>(source);
        }

        public void Install(ShipComponent sc)
        {
            this.InstalledLocation = sc;
            ApplyEffects(OnInstall, null, true);
        }
        public void Remove()
        {
            ApplyEffects(OnRemove, null, false);
            this.InstalledLocation = null;
        }
        public void Crit(Combatant combatant = null)
        {
            if (Broken)
                return;
            this.CriticalHits += 1;
            ApplyEffects(OnCrit, combatant, true);
            if(this.CriticalHits >= this.CritPips) {
                this.Destroy(combatant);
            }
        }
        public void Destroy(Combatant combatant = null)
        {
            if (Broken)
                return;
            int slots = CritPips < 0 ? 0 : CritPips;
            if (CriticalHits < slots)
                CriticalHits = slots;
            this.Broken = true;
            // A required module disables the ship and has no configuration effect.
            // An optional module applies OnDestroy. OnRemove stores the inverse,
            // so a later replacement undoes the penalty instead of stacking it.
            if (!Optional)
                return;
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
        public String DisplayName()
        {
            if(this.CriticalHits != 0)
            {
                return "[!] "+this.Name+" CRIT: "+this.CriticalHits+"/"+this.CritPips;
            }else {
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
        public ShipWeaponType WeaponType;

        public string TypeStr = "";
        public string Description = "";
        public List<string> EffectStrings;
        public List<Action<Combatant>> WeaponEffects;
        public List<string> Tags;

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
            cl.WeaponType = this.WeaponType;
            cl.Ammunition = this.Ammunition;
            cl.Damage = this.Damage;
            cl.Range = this.Range;
            cl.SizeClass = this.SizeClass;
            cl.Cooldown = this.Cooldown;
            cl.Tags = new List<string>();
            cl.Description = this.Description;
            cl.EffectStrings = new List<string>(this.EffectStrings);
            cl.WeaponEffects = new List<Action<Combatant>>(this.WeaponEffects);

            return cl;
        }
        public String DisplayName()
        {
            String ammoStr = "";
            if(this.Ammunition != -1)
            {
                ammoStr = "["+this.Ammunition+"/"+this.Ammunition+"]";
            }
            return this.Name + ammoStr + " - Size " + this.SizeClass;
        }

        public void Crit()
        {
            if (Destroyed)
                return;
            CriticalHits += 1;
            if (CriticalHits >= SizeClass)
                Destroy();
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
        public char Symbol = '?';
        public int Shielding = 0;
        public int WeaponPower = 0;
        public int ComputerPower = 0;
        public int EnginePower = 0;
        public int MaxWeaponPower = 0;
        public int MaxComputerPower = 0;
        public int MaxEnginePower = 0;
        public int Upkeep = 0;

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
        public Dictionary<ShipWeaponType, double> Resistances = new Dictionary<ShipWeaponType, double>();
        public List<ShipComponent> components;
        public HullType ShipClass = null;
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
            return this.Symbol + " " + this.Name + " " + this.Identifier;
        }
        public Ship(string identifier, string name, int armor, int structure, ShipType shipclass, int cpu, int eng, int wep, int upkeep)
        {
            Identifier = identifier;
            Name = name;
            ShipClass = shipclass.HullType;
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
            Symbol = shipclass.HullType.Symbol;
            Tier = shipclass.Tier;
            WeaponSize = shipclass.WeaponSize;
            WeaponSlots = (int[])shipclass.WeaponSlots.Clone();
            Description = shipclass.Description;
            for(int i=0; i < shipclass.HullType.componentConfig.Count;++i)
            {
                ShipComponent componentCfg = shipclass.HullType.componentConfig[i];
                int hardpointCount = 0;
                foreach(int k in this.WeaponSlots)
                {
                    if(k == i)
                    {
                        hardpointCount ++;
                    }
                }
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
                components[componentIndex].Weapons.Add(w);
            }
            foreach(String mod in shipclass.DefaultModules)
            {
                String[] moduleConfig = mod.Split("|");
                int componentIndex = 0;
                componentIndex = Int32.Parse(moduleConfig[1]);

                ShipModule m = ShipModule.AllShipModules[moduleConfig[0]].Clone();
                components[componentIndex].Modules.Add(m);
                m.Install(components[componentIndex]);
            }

        }
        public Ship(ShipType s)
        {
            Identifier=s.Identifier;
            Name=s.Name;
            ShipClass=s.HullType;
            ComputerPower=s.HullType.baseCpu+s.CpuMod;
            EnginePower=s.HullType.baseEng+s.EngMod;
            WeaponPower=s.HullType.baseWep+s.WepMod;
            MaxComputerPower=ComputerPower;
            MaxEnginePower=EnginePower;
            MaxWeaponPower=WeaponPower;
            Upkeep=s.Upkeep;
            components = new();
            Resistances = new();
            this.Acceleration = s.Acceleration;
            this.TurnSpeed = s.TurnSpeed;
            this.MaxVelocity = s.MaxVelocity;
            WeaponSize = s.WeaponSize;
            WeaponSlots = (int[])s.WeaponSlots.Clone();
            Description = s.Description;
            for(int i=0; i < s.HullType.componentConfig.Count;++i)
            {
                ShipComponent componentCfg = s.HullType.componentConfig[i];
                int hardpointCount = 0;
                foreach(int k in this.WeaponSlots)
                {
                    if(k == i)
                    {
                        hardpointCount ++;
                    }
                }
                ShipComponent c = new ShipComponent(componentCfg, s.TotalArmor/ShipClass.NumComponents, s.TotalStructure/ShipClass.NumComponents, hardpointCount, [], []);
                c.PartOf = this;
                components.Add(c);
            }
            foreach(String dw in s.DefaultWeapons)
            {
                String[] weaponConfig = dw.Split("|");
                int componentIndex = 0;
                componentIndex = Int32.Parse(weaponConfig[1]);

                ShipWeapon w = ShipWeapon.AllWeapons[weaponConfig[0]].Clone();
                components[componentIndex].Weapons.Add(w);
            }
            foreach(String mod in s.DefaultModules)
            {
                String[] moduleConfig = mod.Split("|");
                int componentIndex = 0;
                componentIndex = Int32.Parse(moduleConfig[1]);

                ShipModule m = ShipModule.AllShipModules[moduleConfig[0]].Clone();
                components[componentIndex].Modules.Add(m);
                m.Install(components[componentIndex]);
            }
        }
    }
}