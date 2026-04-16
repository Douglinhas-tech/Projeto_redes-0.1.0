using Server1._2.GAME;
using System.Collections.Concurrent;
using System.Net;

namespace Server1._2.NETWORK
{
    public class NetworkBroadcaster
    {
        private readonly InterestManager interestManager;
        private readonly Network server;

        public NetworkBroadcaster(Network s, InterestManager i)
        {
            server = s;
            interestManager = i;
        }

        public void Broadcast(ConcurrentDictionary<uint, Player> allPlayers, ulong currentTick)
        {
            foreach (var observer in allPlayers.Values)
            {
                if (observer.IPEndPoint == null) continue;

                InterestResult result = interestManager.AcquireResult();
                try
                {
                    interestManager.UpdateInterest(observer, allPlayers, result);

                    // LOGICA PROFISSIONAL: 
                    // 1. Mudanças no mundo (Enters/Leaves)
                    // 2. Movimentação de vizinhos (Stays)
                    // 3. SEU próprio movimento (Fundamental para Reconciliação)
                    bool hasWorldChanges = result.Enters.Count > 0 || result.Stays.Count > 0 || result.Leaves.Count > 0;
                    bool isSelfMoving = observer.IsDirty; // Verifique se a física do player mudou

                    if (hasWorldChanges || isSelfMoving)
                    {
                        SendSnapshot(observer, result, currentTick, allPlayers);
                        observer.IsDirty = false; // Reseta o estado após enviar
                    }
                }
                finally
                {
                    interestManager.ReleaseResult(result);
                }
            }
        }
        private void SendSnapshot(Player observer, InterestResult result, ulong tick, ConcurrentDictionary<uint, Player> allPlayers)
        {
            var packet = new Packet
            {
                Type = PacketType.Snapshot,
                Tick = tick,
                LastProcessedInputTick = observer.LastProcessedInputTick
            };

            // 1. ENTERS (Quem entrou no raio agora)
            foreach (var id in result.Enters)
            {
                if (allPlayers.TryGetValue(id, out var p))
                {
                    packet.PlayersEnter.Add(new PlayerData
                    {
                        Id = id,
                        Name = p.Name,
                        PosX = p.character.Position.X,
                        PosY = p.character.Position.Y,
                        PosZ = p.character.Position.Z
                    });
                }
            }

            // 2. STAYS (Quem já estava e continua perto)
            foreach (var id in result.Stays)
            {
                if (allPlayers.TryGetValue(id, out var p))
                {
                    packet.PlayersStay.Add(new PlayerData
                    {
                        Id = id,
                        PosX = p.character.Position.X,
                        PosY = p.character.Position.Y,
                        PosZ = p.character.Position.Z
                    });
                }
            }

            // 3. LEAVES (AQUI ESTÁ O QUE FALTAVA!)
            // Passamos a lista de IDs que saíram do InterestManager direto para o pacote
            if (result.Leaves.Count > 0)
            {
                packet.PlayersLeave.AddRange(result.Leaves);
            }

            // Envia para o IPEndPoint do jogador
            server.packetProcessor.SendPacketAsync(observer.IPEndPoint, packet);
        }
    }
}