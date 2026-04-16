using System;
using System.Collections.Generic;
using System.Text;

namespace ConsoleApp1.Auxiliares
{
    public static class UserDataHelper
    {
        public static ulong Pack(ObjType type, uint id)
        {
            return ((ulong)type << 48) | (ulong)id;
        }

        public static (ObjType Type, uint Id) Unpack(ulong userData)
        {
            ObjType type = (ObjType)(userData >> 48);
            uint id = (uint)(userData & 0xFFFFFFFFFFFF);

            return (type, id);
        }
    }
}
