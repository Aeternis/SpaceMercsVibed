using System;
using System.Collections.Generic;
using System.ComponentModel;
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
        public int Slots;
        public int WeaonHardpoints;
        public int MunitionHardpoints;
        public int Armor;
        public int MaxArmor;
        public int Structure;
        public int MaxStructure;
        List<Module> Modules;
        List<ShipWeapon> Weapons;

        public ShipComponent(string name, int slots)
        {
            Name=name;
            Slots=slots;
            Modules = new();
            Weapons=new();
        }
        public ShipComponent(ShipComponent template, int armor, int structure, List<Module> modules, List<ShipWeapon> weapons)
        {
            Name=template.Name;
            Slots=template.Slots;
            Modules=new();
            foreach(Module m in modules)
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
            HullType _scout = new HullType("Scout", '△', 4, 10, 9, 11, 6, 1, 1, 1);
            HullType _explorer = new HullType("Explorer", '◇', 5, 9, 10, 8, 8, 2, 2, 1);
            HullType _yacht = new HullType("Yacht", '▯', 6, 8, 10, 10, 6, 1, 1, 2);
        }

        public HullType(string name, char symbol, int components, int slots, int cpu, int eng, int wep, int weaponsize, int weaponslots, int munitionSlots)
        {
            Name=name;
            NumComponents = components;
            componentConfig = new List<ShipComponent>();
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
                    componentConfig.Add(new ShipComponent("Port Stern", slots));
                    componentConfig.Add(new ShipComponent("Starboard Stern", slots));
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
        
        public void Install(Ship s)
        {
            
        }
        public void Remove(Ship s)
        {
            
        }
    }
    public class ShipWeaponType
    {
        public string Name;

        public static ShipWeaponType TYPE_BEAM = new ShipWeaponType("Beam");
        public static ShipWeaponType TYPE_KINETIC = new ShipWeaponType("Kinetic");
        public static ShipWeaponType TYPE_PLASMA = new ShipWeaponType("Beam");
        public static ShipWeaponType TYPE_ROCKET = new ShipWeaponType("Beam");

        public static Dictionary<string, ShipWeaponType> AllWeaponTypes = new Dictionary<string, ShipWeaponType>();
        public ShipWeaponType(string name)
        {
            Name=name;
            AllWeaponTypes.Add(name, this);
        }
    }
    public class ShipWeapon
    {
        public string Name;
        public int SizeClass;
        public int Damage;
        public int Range;
        public int Rarity;
        public int Ammunition;
        public List<string> EffectStrings;
        public List<Action<CombatUnit>> WeaponEffects;
        public List<string> Tags;

        public static Dictionary<string, ShipWeapon> AllWeapons = new();

        public ShipWeapon()
        {
            Tags = new List<string>();
            EffectStrings = new List<string>();
            WeaponEffects = new List<Action<CombatUnit>>();
            Range=1;
            SizeClass=1;
            Ammunition=-1;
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
        public int Armor = 0;
        public int Structure = 0;
        public int CpuMod = 0;
        public int WepMod = 0;
        public int EngMod = 0;
        public int Upkeep = 0;

        public List<ShipQuirk> TypeQuirks;
        public List<string> DefaultWeapons;
        public List<ShipWeapon> Weapons;
        public List<ShipModule> Modules;

        public static Dictionary<string, ShipType> AllShipTypes = new Dictionary<string, ShipType>();

        public ShipType()
        {
            Weapons = new List<ShipWeapon>();
            TypeQuirks = new List<ShipQuirk>();
            Modules = new List<ShipModule>();
            DefaultWeapons = new List<string>();
        }
        public ShipType(string i, string n, HullType sc, int a, int s, int r, int mc, int me, int mw, int upk)
        {
            Rarity = r;
            Armor = a;
            Structure = s;
            Identifier = i;
            Name = n;
            HullType = sc;
            CpuMod = mc;
            WepMod = mw;
            EngMod = me;
            DefaultWeapons = new List<string>();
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
    public class Module 
    {

    }

    public class Ship
    {
        public string Identifier;
        public string Name;
        public int TotalArmor = 0;
        public int TotalStructure = 0;
        public int WeaponPower = 0;
        public int ComputerPower = 0;
        public int EnginePower = 0;
        public int MaxWeaponPower = 0;
        public int MaxComputerPower = 0;
        public int MaxEnginePower = 0;
        public int Upkeep = 0;

        public Dictionary<String, ShipComponent> components;
        public HullType ShipClass = null;

        public Ship(string identifier, string name, int armor, int structure, HullType shipclass, int cpu, int eng, int wep, int upkeep)
        {
            Identifier = identifier;
            Name = name;
            TotalArmor = armor;
            TotalStructure = structure;
            ShipClass = shipclass;
            WeaponPower = wep;
            ComputerPower = cpu;
            EnginePower = eng;
            MaxWeaponPower = wep;
            MaxComputerPower = cpu;
            MaxEnginePower = eng;
            Upkeep = upkeep;
            components = new Dictionary<String, ShipComponent>();
            foreach(ShipComponent i in shipclass.componentConfig)
            {
                ShipComponent c = new ShipComponent(i, armor/shipclass.NumComponents, structure/shipclass.NumComponents, [], []);
                components.Add(i.Name, c);
            }

        }
        public Ship(ShipType s)
        {
            Identifier=s.Identifier;
            Name=s.Name;
            TotalArmor=s.Armor;
            TotalStructure=s.Structure;
            ShipClass=s.HullType;
            ComputerPower=s.HullType.baseCpu+s.CpuMod;
            EnginePower=s.HullType.baseEng+s.EngMod;
            WeaponPower=s.HullType.baseWep+s.WepMod;
            MaxComputerPower=ComputerPower;
            MaxEnginePower=EnginePower;
            MaxWeaponPower=WeaponPower;
            Upkeep=s.Upkeep;
            components = new();
            foreach(ShipComponent i in ShipClass.componentConfig)
            {
                ShipComponent c = new ShipComponent(i, TotalArmor/ShipClass.NumComponents, TotalStructure/ShipClass.NumComponents, [], []);
                components.Add(i.Name, c);
            }
        }
    }
}