using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

namespace SpaceMercsVibed
{
    
    public class ShipQuirk
    {
        
    }
    public class ShipClass
    {
        string name = "ship";
        public int numComponents {set; get;} = 4;
        public List<String> componentConfig;
        int slotsPerComponent = 10;
        public int baseCpu = 7;
        public int baseWep = 7;
        public int baseEng = 7;
        public int weaponSize = 1;
        int weaponSlots = 1;
        int munitionSlots = 1;

        public ShipClass(string name, int components, int slots, int cpu, int wep, int eng, int weaponsize, int weaponslots, int munitionSlots)
        {
            numComponents = components;
            componentConfig = new List<String>();
            switch(numComponents)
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
        }
        
        public static ShipClass SCOUT = new ShipClass("Racer", 4, 10, 7, 7, 10, 1, 1, 1);
        public static ShipClass EXPLORER = new ShipClass("Explorer", 5, 9, 10, 7, 7, 2, 2, 1);
        public static ShipClass SHUTTLE = new ShipClass("Yacht", 6, 8, 7, 7, 10, 1, 2, 2);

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
        public string Identifier {get; set;} = "FKN-A-5";
        public string Name {get; set;} = "Frankenfighter 5";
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
        public ShipClass ShipClass = null;

        public Ship(string identifier, string name, int armor, int structure, ShipClass shipclass, int cpu, int eng, int wep, int upkeep)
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
                Component c = new Component(armor/shipclass.numComponents, structure/shipclass.numComponents);
                components.Add(i, c);
            }

        }
    }
}