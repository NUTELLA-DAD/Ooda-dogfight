using Ooda.App;
using Ooda.Flight;
using Ooda.Turn.Core;
using UnityEngine;

namespace Ooda.UI
{
    /// <summary>
    /// The apron as the hangar's showroom: only your lead's plane and pilot on it, a camera you can swing round them, and
    /// your paint on the plane (also on the squadron briefing, so your lead there wears it too).
    /// </summary>
    public partial class BriefingStage
    {
        // the paint last put on your lead, so it is only set again when the plane or the picks change
        GameObject leadPainted;
        string leadPaint;

        /// <summary>The showroom camera's limits: how high it may swing (degrees), and its distance as a multiple of the plane's size.</summary>
        public const float ShowPitchMin = 2f, ShowPitchMax = 40f, ShowZoomMin = 0.8f, ShowZoomMax = 2.4f;
        /// <summary>How far the plane sits right of the middle (a fraction of the distance), clear of the hangar's panel on the left.</summary>
        const float ShowShift = 0.30f;

        /// <summary>Your lead wears the paint you picked for its type in the hangar.</summary>
        void PaintLead(DogfightSetup s)
        {
            if (ours.Count == 0 || ours[0].plane == null) return;
            var p = ours[0];
            var scheme = PlayerHangar.PaintFor(p.craft);
            string key = scheme.ToText() + "|" + PlayerHangar.KillMarks;
            if (p.plane == leadPainted && key == leadPaint) return;
            leadPainted = p.plane;
            leadPaint = key;
            PaintJob.Apply(p.plane, scheme, PlayerHangar.KillMarks);
        }

        /// <summary>The showroom: everyone but your lead and their pilot put out of sight (call after Sync, which may park new ones).</summary>
        public void ShowLeadOnly()
        {
            for (int side = 0; side < 2; side++)
            {
                var list = side == 0 ? ours : theirs;
                for (int k = 0; k < list.Count; k++)
                {
                    bool show = side == 0 && k == 0;
                    if (list[k].plane != null && list[k].plane.activeSelf != show) list[k].plane.SetActive(show);
                    foreach (var c in list[k].crew) if (c != null && c.gameObject.activeSelf != show) c.gameObject.SetActive(show);
                }
            }
        }

        /// <summary>
        /// The showroom camera round your lead: yaw (degrees round from the apron's usual view), pitch (degrees above the
        /// apron) and zoom (distance as a multiple of the plane's size), with the plane a little right of the middle.
        /// </summary>
        public void PlaceShowroomCamera(float yaw, float pitch, float zoom)
        {
            if (Cam == null || !Built || ours.Count == 0 || ours[0].plane == null) { PlaceCamera(); return; }
            var p = ours[0];
            float size = 10f;
            var any = false;
            var b = new Bounds();
            foreach (var r in p.plane.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (any) size = Mathf.Max(b.size.x, b.size.z);
            // look between the plane's middle and its pilot, so both are in the picture
            Vector3 look = Vector3.Lerp(any ? b.center : p.planeCentre, p.feet + Vector3.up * 1.6f, 0.25f);
            float dist = size * Mathf.Clamp(zoom, ShowZoomMin, ShowZoomMax) + 3f;
            var q = facing * Quaternion.Euler(Mathf.Clamp(pitch, ShowPitchMin, ShowPitchMax), yaw, 0);
            Vector3 at = look + q * new Vector3(0, 0, -dist);
            at.y = Mathf.Max(at.y, origin.y + 0.6f);   // never under the concrete
            Cam.transform.position = at;
            Cam.transform.LookAt(look);
            Cam.transform.position -= Cam.transform.right * dist * ShowShift;
            Cam.fieldOfView = CamFov;
            Cam.nearClipPlane = 0.3f;
        }
    }
}
