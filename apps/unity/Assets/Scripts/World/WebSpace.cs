using System;
using UnityEngine;

namespace Sokak.World
{
    /// <summary>
    /// The server and KPhysics use the web client's right-handed coordinates (Three.js).
    /// Unity is left-handed, so drawing them as-is would mirror the world (the pier and
    /// Kız Kulesi on the wrong side). Rule: simulate in web space, draw with Unity z = −web z.
    /// Web yaw: facing direction (−sin yaw, −cos yaw) in web x/z; 0 faces web −z.
    /// </summary>
    public static class WebSpace
    {
        public static Vector3 ToUnity(double x, double y, double z) => new Vector3((float)x, (float)y, (float)-z);

        /// <summary>Web facing yaw → Unity rotation (web −z = Unity +z, so the angle flips sign).</summary>
        public static Quaternion YawToUnity(double yaw) => Quaternion.Euler(0, (float)(-yaw * Mathf.Rad2Deg), 0);

        /// <summary>Stick (x right, y up) relative to a camera with Unity yaw in degrees → web mx, mz.</summary>
        public static (double mx, double mz) MoveFromCamera(float cameraYawDeg, float stickX, float stickY)
        {
            var r = cameraYawDeg * Mathf.Deg2Rad;
            double fx = Math.Sin(r), fz = Math.Cos(r);   // Unity forward
            double rx = Math.Cos(r), rz = -Math.Sin(r);  // Unity right
            var ux = rx * stickX + fx * stickY;
            var uz = rz * stickX + fz * stickY;
            return (ux, -uz);
        }

        /// <summary>Facing yaw for a web move direction (the web's atan2(−mx, −mz)).</summary>
        public static double FacingOf(double mx, double mz) => Math.Atan2(-mx, -mz);
    }
}
