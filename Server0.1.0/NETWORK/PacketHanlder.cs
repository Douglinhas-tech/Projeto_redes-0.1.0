using Google.Protobuf;
using Server1._2.GAME;
using System.Net;
using System.Net.Sockets;

namespace Server1._2.NETWORK
{
    public class PacketHanlder
    {
        private readonly UdpClient sender;
        private readonly Kernel kernel;
        private readonly ClientHandler clientHandler;
        public PacketHanlder(UdpClient s, Kernel k, ClientHandler c) { sender = s; kernel = k; clientHandler = c;}
        public async Task ProcessPacket(IPEndPoint remoteEndPoint, byte[] data)
        {
            var packet = Packet.Parser.ParseFrom(data);
            switch (packet.Type) 
            {
                case PacketType.JoinRequest:
                    await HandleInitialJoin(remoteEndPoint, packet);
                    break;
                default:
                    Console.WriteLine($"[PacketHandler] Packet desconhecido enviado por {remoteEndPoint}");
                    break;
            }
        }
        private async Task HandleInitialJoin(IPEndPoint endPoint, Packet packet)
        {
            var playerExists = clientHandler.GetPlayer(endPoint);
            if (playerExists != null) return;

            var player = new Player
            {
                ID = packet.PlayerId, // ID que veio do seu sistema de login
                IPEndPoint = endPoint,
                Name = "Name :"+packet.PlayerId, // vira do banco de dados do player.
                LastTick = kernel.CurrentTick // Marca o momento que entrou
            };

            if (kernel.CreatePlayer(player))
            {
                clientHandler.TryAddClient(endPoint, player);

                var welcome = new Packet
                {
                    Type = PacketType.Welcome,
                    PlayerId = player.ID,
                    Tick = kernel.CurrentTick,
                    Welcome = new WelcomeData
                    {
                        Id = player.ID,
                        Name = player.Name,
                        // Pegamos a posição que o servidor (Jolt) definiu como inicial
                        SpawnX = player.character.Position.X,
                        SpawnY = player.character.Position.Y,
                        SpawnZ = player.character.Position.Z
                    }
                };

                // Usamos o sender (UdpClient) que você já tem no Handler
                byte[] buffer = welcome.ToByteArray();
                await sender.SendAsync(buffer, buffer.Length, endPoint);

                Console.WriteLine($"[Join] Player {player.Name} (ID: {player.ID}) entrou no mundo.");
            }
        }
    }
}