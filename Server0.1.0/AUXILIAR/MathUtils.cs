using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;

namespace ConsoleApp1.Auxiliares
{
    public static class MathUtils
    {
        public static float GetYawFromQuaternion(Quaternion q) // Agora usa System.Numerics.Quaternion
        {
            float siny_cosp = 2 * (q.W * q.Y + q.X * q.Z);
            float cosy_cosp = 1 - 2 * (q.Y * q.Y + q.X * q.X);

            return (float)Math.Atan2(siny_cosp, cosy_cosp);
        }
    }
}
