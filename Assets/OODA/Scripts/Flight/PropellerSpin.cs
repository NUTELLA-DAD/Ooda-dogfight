using UnityEngine;

namespace Ooda.Flight
{
    /// <summary>Turns the propeller about the aircraft's nose axis, faster with more throttle. Without an AircraftController it follows any IFlightView above it.</summary>
    public class PropellerSpin : MonoBehaviour
    {
        public Transform propeller;
        public AircraftController aircraft;
        public float idleRpm = 400;
        public float maxRpm = 1400; // the Merlin's 3,000 rpm through the 0.479 reduction gear
        [Tooltip("Turn the other way (the P-38's left propeller: its two turn outward at the top).")]
        public bool reverse;
        [Tooltip("Independent engine index (0..3 left-to-right) for multi-engine bombers; -1 follows overall throttle.")]
        public int engineIndex = -1;
        [Tooltip("Optional second engine index averaged with engineIndex (twin-engine bombers pairing 0+1 left and 2+3 right).")]
        public int engineIndex2 = -1;

        IFlightView source;

        void Start()
        {
            source = aircraft != null ? (IFlightView)aircraft : GetComponentInParent<IFlightView>();
        }

        void Update()
        {
            if (propeller == null || source == null || source.Model == null) return;
            double thr = engineIndex >= 0
                ? (engineIndex2 >= 0 ? 0.5 * (source.Model.EngineThrottle(engineIndex) + source.Model.EngineThrottle(engineIndex2))
                                     : source.Model.EngineThrottle(engineIndex))
                : source.Model.throttle;
            float rpm = source.Crashed ? 0 : (thr <= 0.01 ? 80f : Mathf.Lerp(idleRpm, maxRpm, (float)thr));
            propeller.Rotate(source.transform.forward, (reverse ? -rpm : rpm) * 6f * Time.deltaTime, Space.World);
        }
    }
}
