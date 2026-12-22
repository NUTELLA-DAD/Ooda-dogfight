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
        /// The nine, round the horseshoe (Horseshoe): among the snowy peaks at the head of the lake's valley, over the high
        /// pass between the Alps and the volcano, over the mountain lake, over the farmland at the green arm's tip, the city
        /// under the peaks (City: its towers are the ground there, so they are as solid as the rock), the cloud sea out over
        /// the open water to the south-east (Skyscape: towering cloud all round, a cloud deck under the fight), the desert
        /// with its pyramids (Eastland: the stone is ground too), Red Canyon on its way to the castle, and the volcano.
        /// </summary>
        public static readonly Arena[] All =
        {
            new Arena { name = "Peak Maze", blurb = "Up the high valley among the snowy peaks, the rock towering over you on both sides.",
                        x = -1300, z = 6300, altFt = 6600, axisDeg = 35, halfLengthM = 3000, halfWidthM = 900 },
            new Arena { name = "High Pass", blurb = "The saddle between the Alps and the volcano, snow on one side and black rock on the other.",
                        x = 4000, z = 5400, altFt = 5200, axisDeg = 20, halfLengthM = 3000, halfWidthM = 800 },
            new Arena { name = "Chalet Lake", blurb = "Up the mountain lake past the village and its church, wooded walls either side.",
                        x = -1600, z = 2900, altFt = 3600, axisDeg = 0, halfLengthM = 3000, halfWidthM = 800 },
            new Arena { name = "Town & Farmland", blurb = "Open fields, the factory town and the coast. The most room to turn.",
                        x = -2600, z = -8300, altFt = 2600, axisDeg = 90, halfLengthM = 3200, halfWidthM = 1400 },
            new Arena { name = "Skyline City", blurb = "Down the river through a city of towers with the Alps rising straight behind it. Weave the street canyons or climb over the roofs: hit one and you are done.",
                        x = City.CentreX, z = City.CentreZ, altFt = 1100, axisDeg = 0, halfLengthM = 3000, halfWidthM = City.RiverHalfM },
            new Arena { name = "Cloud Sea", blurb = "Out over the open sea in a sky of towering cloud. Weave between the towers, punch through them, or dive into the deck below.",
                        x = Skyscape.CentreX, z = Skyscape.CentreZ, altFt = Skyscape.StartAltFt, axisDeg = Skyscape.AxisDeg, halfLengthM = 3000, halfWidthM = 900 },
            new Arena { name = "Pyramid Valley", blurb = "Low over the dunes past the great pyramids and the avenue of obelisks, the red mesas on one side and the sea on the other.",
                        x = 21000, z = -6900, altFt = 2100, axisDeg = 48, halfLengthM = 2900, halfWidthM = 900 },
            new Arena { name = "Red Canyon", blurb = "The run in: up the slot canyon through the red mesas toward the castle under the volcano. Fly the rim, or drop into the slot and hope it bends your way.",
                        x = 20300, z = -1300, altFt = 3700, axisDeg = 5, halfLengthM = 2600, halfWidthM = 900 },
            new Arena { name = "Volcano Peak", blurb = "Round the volcano, the highest ground there is, its lava running down to the lagoon. Go round the cone, or over the smoking crater.",
                        x = Island.VolcanoX, z = Island.VolcanoZ, altFt = 12600, axisDeg = 20, halfLengthM = 3000, halfWidthM = 900 },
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
