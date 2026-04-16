using Server1._2.GAME;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;

namespace Server1._2.NETWORK
{
    public class ClientHandler
    {
        private readonly ConcurrentDictionary<IPEndPoint, Player> sessionPlayers = new ConcurrentDictionary<IPEndPoint, Player>();
        private readonly List<IPEndPoint> _expiredCache = new List<IPEndPoint>(100);
        public int ClientCount => sessionPlayers.Count;
        public Player GetPlayer(IPEndPoint endPoint)
        {
            sessionPlayers.TryGetValue(endPoint, out var player);
            return player;
        }
        public bool TryAddClient(IPEndPoint endPoint, Player player)
        {
            return sessionPlayers.TryAdd(endPoint, player);
        }
        public void CheckTimeouts(ulong currentTick, ulong threshold, Action<uint> onPlayerTimedOut)
        {
            _expiredCache.Clear();
            foreach (var kvp in sessionPlayers)
            {
                ulong lastTick = kvp.Value.LastTick;
                if (currentTick > lastTick + threshold)
                {
                    _expiredCache.Add(kvp.Key);
                }
            }
            if (_expiredCache.Count == 0) return;
            int removedCount = 0;
            foreach (var endPoint in _expiredCache)
            {
                if (sessionPlayers.TryRemove(endPoint, out var player))
                {
                    removedCount++;
                    if (player.ID != 0)
                    {
                        onPlayerTimedOut?.Invoke(player.ID);
                    }
                }
            }
            if (removedCount > 0)
            {
                Console.WriteLine($"[Session] {removedCount} conexões removidas por inatividade (Timeout).");
            }
        }
    }
}