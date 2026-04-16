using Google.Protobuf;
using Server1._2.GAME;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading.Channels;

namespace Server1._2.NETWORK
{
    public class PacketProcessor
    {
        private readonly UdpClient udpManager;
        private readonly PacketHanlder packetHanlder;
        public PacketProcessor(UdpClient u, PacketHanlder p)
        {
            udpManager = u;
            packetHanlder = p;
        }
        public async Task StartProcess(ChannelReader<UdpReceiveResult> reader)
        {
            await foreach (var packet in reader.ReadAllAsync())
            {
                try
                {
                    await packetHanlder.ProcessPacket(packet.RemoteEndPoint, packet.Buffer);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[Packet Processor Error]: {ex.Message}");
                }
            }
        }
        public async Task SendPacketAsync(IPEndPoint endPoint, IMessage message)
        {
            try
            {
                await udpManager.SendAsync(message.ToByteArray(), message.ToByteArray().Length, endPoint);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Error] Falha ao enviar dados para {endPoint}: {ex.Message}");
            }
        }
    }
}