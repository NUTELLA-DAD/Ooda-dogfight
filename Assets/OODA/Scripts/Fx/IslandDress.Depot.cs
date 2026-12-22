using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.Fx
{
    /// <summary>
    /// The enemy's fuel and ammunition depot at the head of Red Canyon (Eastland.CanyonX/Z's first point), the end of the
    /// run in up the slot canyon from the sea (Arenas: Red Canyon): squat concrete bunkers dug in on the canyon floor, a
    /// farm of fuel tanks, a fuel train's sidings, a radio mast, and red flags. Built at run time with the island's dressing.
    /// </summary>
    public partial class IslandDress
    {
        static readonly Color32 Bunker = C(0x6b675f), BunkerRoof = C(0x4f4c47), TankWall = C(0x7a7f74), TankTop = C(0x5c6158),
                                Rust = C(0x8a4a2c), MastGrey = C(0x3e413a), FlagRed = C(0xd9251e), Hazard = C(0xe0b030);

        void CanyonDepot(Material land)
        {
            var p = new EastlandScape.Part();
            // the head of the canyon and the way down it, to the sea
            var head = new Vector2((float)Eastland.CanyonX[0], (float)Eastland.CanyonZ[0]);
            var next = new Vector2((float)Eastland.CanyonX[1], (float)Eastland.CanyonZ[1]);
            Vector2 down = (next - head).normalized, side = new Vector2(down.y, -down.x);
            float yaw = Mathf.Atan2(down.x, down.y) * Mathf.Rad2Deg;
            Vector3 At(float along, float across) { var q = head + down * along + side * across; return new Vector3(q.x, GroundY(q.x, q.y), q.y); }

            // the bunkers, end on to the canyon, the run in coming straight at them
            for (int k = 0; k < 4; k++)
                Shed(p, At(190f + k * 70f, (k % 2 == 0 ? -1 : 1) * 32f), yaw, 26f, 14f, 9f, 0f, Bunker, BunkerRoof);
            // the command bunker, bigger, its roof painted with a hazard band
            Shed(p, At(120f, 0f), yaw, 40f, 22f, 13f, 0f, Bunker, BunkerRoof);
            Shed(p, At(120f, 0f) + Vector3.up * 13.2f, yaw, 40f, 4f, 0.4f, 0f, Hazard, Hazard);
            // the tank farm: two rows of fuel tanks on the canyon floor below the bunkers
            for (int row = 0; row < 2; row++)
                for (int k = 0; k < 4; k++)
                    Tank(p, At(500f + k * 46f, (row == 0 ? -1 : 1) * 36f), 17f, 22f, k % 3 == 1 ? Rust : TankWall, TankTop);
            // the radio mast and the flags
            Vector3 mast = At(70f, 50f);
            Cylinder(p, mast, 1.6f, 0.6f, 90f, 6, MastGrey);
            foreach (var (a, b) in new[] { (150f, 0f), (420f, -40f), (420f, 40f), (720f, 0f) })
            {
                Vector3 pole = At(a, b);
                Cylinder(p, pole, 0.5f, 0.4f, 26f, 5, MastGrey);
                Vector3 top = pole + Vector3.up * 26f;
                Vector3 fly = new Vector3(side.x, 0, side.y) * 12f;
                p.Quad(top, top + fly, top + fly - Vector3.up * 7f, top - Vector3.up * 7f, new Vector3(-down.x, 0, -down.y), FlagRed);
            }
            Add("Red Canyon depot", p, land, true);
            Debug.Log($"OODA: the enemy depot at the head of Red Canyon ({head.x:F0}, {GroundY(head.x, head.y):F0}, {head.y:F0}): 5 bunkers, 8 fuel tanks, a radio mast.");
        }

        /// <summary>A fuel tank: a squat many-sided drum on the ground with a shallow cone roof.</summary>
        static void Tank(EastlandScape.Part p, Vector3 foot, float r, float h, Color32 wall, Color32 top)
        {
            Cylinder(p, foot - Vector3.up * 2f, r, r, h + 2f, 16, wall);
            Vector3 c = foot + Vector3.up * h, apex = c + Vector3.up * r * 0.22f;
            for (int k = 0; k < 16; k++)
            {
                float a0 = k * Mathf.PI * 2 / 16, a1 = (k + 1) * Mathf.PI * 2 / 16;
                p.Tri(c + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * r, c + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * r, apex, Vector3.up, top);
            }
        }

        /// <summary>An upright many-sided cylinder (or a tapering one), its foot at a point.</summary>
        static void Cylinder(EastlandScape.Part p, Vector3 foot, float r0, float r1, float h, int n, Color32 col)
        {
            for (int k = 0; k < n; k++)
            {
                float a0 = k * Mathf.PI * 2 / n, a1 = (k + 1) * Mathf.PI * 2 / n;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                p.Quad(foot + d0 * r0, foot + d1 * r0, foot + d1 * r1 + Vector3.up * h, foot + d0 * r1 + Vector3.up * h, (d0 + d1).normalized, col);
            }
        }
    }
}
