using System;
using Ooda.Flight.Core;

namespace Ooda.Turn.Core
{
    /// <summary>
    /// Where on the island a dogfight begins. Each arena is a stretch of open air the world is built to leave clear:
    /// the start line runs along its axis, so every start (head-on, side by side, the perch, at any range) puts both
    /// flights over open ground at any of the three heights. Only the start is fixed: the whole island is open once the
    /// fight begins. The world builder (AlpineWorld) carves and guards the ground round each one from this table, so it
    /// is the one place the arenas are set. Pure C#, no Unity.
    /// </summary>
    public struct Arena
    {
        public string name, blurb;
        /// <summary>The middle of the start line, metres (x east, z north on the map).</summary>
        public double x, z;
        /// <summary>The usual (Medium) height of the start, ft above the sea; Low and High shift it (DogfightSetup.HeightOffsetFt).</summary>
        public double altFt;
        /// <summary>Which way your flight faces in a head-on start, degrees clockwise from north. Every start is turned to it.</summary>
        public double axisDeg;
        /// <summary>How far along the axis either side of the middle, and across it, the ground is kept clear, metres.</summary>
        public double halfLengthM, halfWidthM;

        /// <summary>The middle of the start line in the flight core's frame (ft; x east, y north).</summary>
        public Vec3d CentreFt => new Vec3d(x * Atmosphere.FtPerM, z * Atmosphere.FtPerM, 0);
    }

    public static class Arenas
    {
        /// <summary>
        /// The nine: among the snowy peaks in the north, over the high rail pass, over the chalet lake and its village in
        /// the middle, over the farmland and the strike town in the south, the skyscraper city on the east lands' north
        /// coast past the Alps (City: its towers are the ground there, so they are as solid as the rock), the cloud sea
        /// out over the open water to the south-east (Skyscape: towering cloud all round, a cloud deck under the fight),
        /// the desert valley south of the city, up the river between the pyramids and the obelisks (Eastland: the
        /// stone is ground too), Red Canyon through the mesas east of it, and the volcano crowning the Alps (Island).
        /// </summary>
        public static readonly Arena[] All =
        {
            new Arena { name = "Peak Maze", blurb = "A bowl among the snowy peaks, canyons leading out of it. The rock towers over you.",
                        x = 4200, z = 5600, altFt = 5900, axisDeg = 35, halfLengthM = 3000, halfWidthM = 900 },
            new Arena { name = "High Pass", blurb = "The saddle the railway climbs to, cliffs and tunnels either side.",
                        x = -4500, z = 4200, altFt = 5200, axisDeg = 20, halfLengthM = 3000, halfWidthM = 800 },
            new Arena { name = "Chalet Lake", blurb = "Up the lake past the village and its church, wooded walls either side.",
                        x = 0, z = -1700, altFt = 3000, axisDeg = 0, halfLengthM = 3000, halfWidthM = 800 },
            new Arena { name = "Town & Farmland", blurb = "Open fields, the factory town and the coast. The most room to turn.",
                        x = 1400, z = -5900, altFt = 2600, axisDeg = 90, halfLengthM = 3200, halfWidthM = 1400 },
            new Arena { name = "Skyline City", blurb = "Down the river through a city of towers. Weave the street canyons or climb over the roofs: hit one and you are done.",
                        x = City.CentreX, z = City.CentreZ, altFt = 1100, axisDeg = 0, halfLengthM = 3000, halfWidthM = City.RiverHalfM },
            new Arena { name = "Cloud Sea", blurb = "Out over the open sea in a sky of towering cloud. Weave between the towers, punch through them, or dive into the deck below.",
                        x = Skyscape.CentreX, z = Skyscape.CentreZ, altFt = Skyscape.StartAltFt, axisDeg = Skyscape.AxisDeg, halfLengthM = 3000, halfWidthM = 900 },
            new Arena { name = "Pyramid Valley", blurb = "Up the river through the desert, pyramids on the plateaus either side and obelisks down the banks.",
                        x = City.CentreX, z = -4350, altFt = 1850, axisDeg = 0, halfLengthM = 2900, halfWidthM = 900 },
            new Arena { name = "Red Canyon", blurb = "The run in: up a deep 450 m slot canyon through towering Navajo mesas from the sea, to the enemy's fuel depot at its head. Fly the rim, or drop into the slot and hope it bends your way.",
                        x = 22450, z = -3200, altFt = 3150, axisDeg = 298, halfLengthM = 2600, halfWidthM = 900 },
            new Arena { name = "Volcano Peak", blurb = "Round the volcano crowning the Alps, 4,600 m high, lava running down its face. Go round the cone, or over the smoking crater.",
                        x = Island.VolcanoX, z = Island.VolcanoZ, altFt = 17000, axisDeg = 20, halfLengthM = 3000, halfWidthM = 900 },
        };

        /// <summary>The city's arena's number in All.</summary>
        public const int CityIndex = 4;
        public static bool IsCity(int i) => i == CityIndex;

        /// <summary>The cloud sea's arena's number in All.</summary>
        public const int CloudIndex = 5;
        public static bool IsCloud(int i) => i == CloudIndex;

        /// <summary>The desert's arena's number in All.</summary>
        public const int DesertIndex = 6;

        /// <summary>Red Canyon's and the volcano's numbers in All.</summary>
        public const int CanyonIndex = 7, VolcanoIndex = 8;

        public static int Count => All.Length;

        /// <summary>The arena by its number, the first one if it is out of range (an older setup, or a newer one's).</summary>
        public static Arena Get(int i) => All[i >= 0 && i < All.Length ? i : 0];
    }
}
