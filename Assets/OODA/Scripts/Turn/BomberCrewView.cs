using UnityEngine;

namespace Ooda.Turn
{
    /// <summary>
    /// Animates the visible waist door gunners and articulated swivel machine guns inside a modded bomber's open doors.
    /// During Bomber Defense planning and playback, swivels the port and starboard waist .50-cal guns and turns each
    /// standing cartoon animal gunner smoothly toward the player's manually aimed direction (with recoil kick while firing).
    /// </summary>
    public class BomberCrewView : MonoBehaviour
    {
        public Transform portGunPivot;
        public Transform stbdGunPivot;
        public Transform portGunner;
        public Transform stbdGunner;

        Vector3 aimWorldDir;
        bool hasAim;
        bool firingNow;
        float recoilPhase;

        /// <summary>Point the bomber's open-door waist guns and gunners toward worldDir (unit Unity vector).</summary>
        public void SetAim(Vector3 worldDir, bool firing)
        {
            if (worldDir.sqrMagnitude > 1e-4f)
            {
                aimWorldDir = worldDir.normalized;
                hasAim = true;
            }
            firingNow = firing;
        }

        void LateUpdate()
        {
            if (!hasAim) return;
            recoilPhase += Time.deltaTime * (firingNow ? 58f : 0f);
            float kick = firingNow ? Mathf.Sin(recoilPhase) * 2.5f : 0f;
            Vector3 localDir = transform.InverseTransformDirection(aimWorldDir);
            AimStation(portGunPivot, portGunner, localDir, -1f, kick);
            AimStation(stbdGunPivot, stbdGunner, localDir, +1f, kick);
        }

        static void AimStation(Transform gun, Transform gunner, Vector3 localDir, float sideSign, float kickDeg)
        {
            // Keep each waist gun sweeping cleanly outside its own open door frame so barrels never clip through the hull
            Vector3 d = localDir;
            if (d.x * sideSign < 0.28f) d.x = sideSign * 0.28f;
            d.y = Mathf.Clamp(d.y, -0.58f, 0.58f);
            d.z = Mathf.Clamp(d.z, -0.78f, 0.72f);
            if (d.sqrMagnitude < 1e-4f) d = new Vector3(sideSign, 0f, 0f);
            d.Normalize();

            if (gun != null)
            {
                Quaternion targetRot = Quaternion.LookRotation(d, Vector3.up) * Quaternion.Euler(-kickDeg, 0f, 0f);
                gun.localRotation = Quaternion.Slerp(gun.localRotation, targetRot, Mathf.Clamp01(Time.deltaTime * 14f));
            }
            if (gunner != null)
            {
                Vector3 flat = new Vector3(d.x, 0f, d.z);
                if (flat.sqrMagnitude > 1e-4f)
                {
                    Quaternion gRot = Quaternion.LookRotation(flat.normalized, Vector3.up);
                    gunner.localRotation = Quaternion.Slerp(gunner.localRotation, gRot, Mathf.Clamp01(Time.deltaTime * 10f));
                }
            }
        }
    }
}
