using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;

namespace Server1._2.GAME
{
    public class GridManager
    {
        private readonly float _cellSize;
        private readonly int _gridWidth;
        private readonly int _gridHeight;

        private readonly uint[] _heads;
        private readonly uint[] _next;

        public GridManager(float size, int x, int z, int maxEntity)
        {
            _cellSize = size;
            _gridWidth = x;
            _gridHeight = z;
            _heads = new uint[_gridHeight * _gridWidth];
            _next = new uint[maxEntity + 1];
        }
        public void Clear() { Array.Clear(_heads, 0, _heads.Length); }
        public void AddEntity(uint id, Vector3 pos)
        {
            int gx = (int) (pos.X / _cellSize);
            int gz = (int) (pos.Z / _cellSize);

            if (gx < 0 || gx >= _gridWidth || gz < 0 || gz >= _gridHeight) return;

            int cellIndex = gx + gz * _gridWidth;

            _next[id] = _heads[cellIndex];
            _heads[cellIndex] = id;
        }
        public void QueryNearby(Vector3 pos, float radius, Action<uint> processor)
        {
            int range = (int)Math.Ceiling(radius / _cellSize);
            int centerX = (int)(pos.X / _cellSize);
            int centerZ = (int)(pos.Z / _cellSize);

            for (int x = centerX - range; x <= centerX + range; x++)
            {
                if (x < 0 || x >= _gridWidth) continue;

                for (int z = centerZ - range; z <= centerZ + range; z++)
                {
                    if (z < 0 || z >= _gridHeight) continue;

                    uint currentId = _heads[x + z * _gridWidth];
                    while (currentId != 0)
                    {
                        processor(currentId);
                        currentId = _next[currentId];
                    }
                }
            }
        }
    }
}