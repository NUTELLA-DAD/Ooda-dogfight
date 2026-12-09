// Hands on the board: the Quest room mode's controls, in place of the screen's cockpit. Compiled only with OODA_QUEST.
//
//   Right trigger (hold)   steer: put your hand where you want your plane's nose to point by the end of the turn; the
//                          blue ghost path and the ghost plane follow it live, as they follow the arrow on the PC
//   Right thumbstick press straight ahead
//   A                      fly the turn
//   B                      a gun burst where the rounds are predicted to hit (F on the PC)
//   Left thumbstick up/down  throttle
//   X (when the fight is over)  fly again
//
// The game's ghosts, paths and tracers are what you read; no panel is needed to play a turn. A line from your hand to
// your plane shows while you steer.
#if OODA_QUEST
using Ooda.Turn;
using UnityEngine;

namespace Ooda.Quest
{
    public class QuestControls : MonoBehaviour
    {
        [Tooltip("The right controller's anchor on the camera rig (RightHandAnchor or RightControllerAnchor).")]
        public Transform rightHand;
        [Tooltip("How far in front of the controller the steering point sits, in room metres (a short reach past the fingertips).")]
        public float reachM = 0.06f;
        public Color lineColor = new Color(0.4f, 0.8f, 1f, 0.9f);

        TurnBattle battle;
        LineRenderer line;

        void Start()
        {
            battle = FindFirstObjectByType<TurnBattle>();
            line = new GameObject("Steer line").AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.material = new Material(Shader.Find("Sprites/Default"));
            line.startColor = line.endColor = lineColor;
            line.enabled = false;
        }

        void Update()
        {
            if (battle == null) { battle = FindFirstObjectByType<TurnBattle>(); if (battle == null) return; }
            float k = Ratio();   // room metres to world metres (the rig's scale)
            bool steering = rightHand != null && OVRInput.Get(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.RTouch);
            if (steering && battle.RoomPlanning)
            {
                Vector3 tip = rightHand.position + rightHand.forward * reachM * k;
                battle.RoomAimAt(tip);
                line.enabled = true;
                line.widthMultiplier = 0.004f * k;
                line.SetPosition(0, tip);
                line.SetPosition(1, battle.RoomPlanePos);
            }
            else line.enabled = false;

            if (OVRInput.GetDown(OVRInput.Button.SecondaryThumbstick)) battle.RoomStraight();   // (the right stick's press)
            if (OVRInput.GetDown(OVRInput.Button.One)) battle.RoomFly();                    // A
            if (OVRInput.GetDown(OVRInput.Button.Two)) battle.RoomFire();                   // B
            Vector2 left = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick);
            battle.RoomThrottle(Mathf.Abs(left.y) > 0.3f ? left.y : 0f, Time.deltaTime);
            if (battle.RoomOver && OVRInput.GetDown(OVRInput.Button.Three)) battle.Restart(); // X
        }

        static float Ratio() => Ooda.Turn.Core.RoomArena.Active != null ? (float)Ooda.Turn.Core.RoomArena.Active.ratio : 1f;
    }
}
#endif
