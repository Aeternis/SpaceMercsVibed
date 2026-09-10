using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

namespace SpaceMercsVibed
{
    public class HullType
    {
        public string Name = "ship";
        public int NumComponents {set; get;} = 4;
        public List<String> componentConfig;
        public int slotsPerComponent = 10;
        public int baseCpu = 7;
        public int baseWep = 7;
        public int baseEng = 7;
        public int weaponSize = 1;
        public int weaponSlots = 1;
        public int munitionSlots = 1;

        public static Dictionary<string, HullType> AllHullTypes = new Dictionary<string, HullType>();

        public HullType(string name, int components, int slots, int cpu, int wep, int eng, int weaponsize, int weaponslots, int munitionSlots)
        {
            Name=name;
            NumComponents = components;
            componentConfig = new List<String>();
            switch(NumComponents)
            {
                case 3: 
                    componentConfig.Add("Hull");
                    componentConfig.Add("Port Wing");
                    componentConfig.Add("Starboard Wing");
                    break;
                case 4: 
                    componentConfig.Add("Bow");
                    componentConfig.Add("Stern");
                    componentConfig.Add("Port Wing");
                    componentConfig.Add("Starboard Wing");
                    break;
                case 5: 
                    componentConfig.Add("Port Bow");
                    componentConfig.Add("Starboard Bow");
                    componentConfig.Add("Stern");
                    componentConfig.Add("Port Wing");
                    componentConfig.Add("Starboard Wing");
                    break;
                case 6: 
                    componentConfig.Add("Port Bow");
                    componentConfig.Add("Starboard Bow");
                    componentConfig.Add("Port Stern");
                    componentConfig.Add("Starboard Stern");
                    componentConfig.Add("Port Wing");
                    componentConfig.Add("Starboard Wing");
                    break;
                default:
                    componentConfig.Add("Hull");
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
    public class ShipWeapon
    {
        
    }
    public class ShipType
    {
        public string Identifier = "";    

        public string Name = "";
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
        public List<ShipWeapon> DefaultWeapons;
        public List<ShipModule> Modules;

        public static Dictionary<string, ShipType> AllShipTypes = new Dictionary<string, ShipType>();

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
            Upkeep = upk;
            TypeQuirks = new List<ShipQuirk>();
            if (AllShipTypes.GetValueOrDefault(this.Identifier, null) == null)
            {
                AllShipTypes.Add(this.Identifier, this);
            }
        }
    }

    public class Component
    {
        int armor = 0;
        int structure = 0;
        List<Module> modules;

        public Component(int a, int s)
        {
            armor=a;
            structure=s;
            modules = new List<Module>();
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

        public Dictionary<String, Component> components;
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
            components = new Dictionary<String, Component>();
            foreach(string i in shipclass.componentConfig)
            {
                Component c = new Component(armor/shipclass.NumComponents, structure/shipclass.NumComponents);
                components.Add(i, c);
            }

        }
    }
}