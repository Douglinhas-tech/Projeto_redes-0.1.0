using Server1._2.GAME;
using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;
using System.Threading.Channels;

namespace Server1._2.NETWORK
{
    public class Network
    {
        private static int port = 11000;
        private readonly UdpClient udpManager;
        public readonly PacketProcessor packetProcessor;
        public readonly ClientHandler clientHandler;
        private readonly Kernel kernel;
        private readonly PacketHanlder packetHandler;

        private readonly Channel<UdpReceiveResult> _packQueue;
        public Network(Kernel k,int sendBufferSize = 2 * 1024 * 1024, int receiveBufferSize = 2 * 1024 * 1024)
        {
            udpManager = new UdpClient(port);
            udpManager.Client.SendBufferSize = sendBufferSize;
            udpManager.Client.ReceiveBufferSize = receiveBufferSize;

            kernel = k;
            clientHandler = new ClientHandler();
            packetHandler = new PacketHanlder(udpManager, kernel, clientHandler);
            packetProcessor = new PacketProcessor(udpManager, packetHandler);

            _packQueue = Channel.CreateUnbounded<UdpReceiveResult>(new UnboundedChannelOptions
            {
                SingleReader = true,
                AllowSynchronousContinuations = true
            });
            
            _ = packetProcessor.StartProcess(_packQueue.Reader);

            _ = Listen();
        }

        private async Task Listen()
        {
            Console.WriteLine($"[Network] Servidor ouvindo na porta {port}...");
            while (true)
            {
                try
                {
                    UdpReceiveResult result = await udpManager.ReceiveAsync();
                    await _packQueue.Writer.WriteAsync(result);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[Network Error]: {ex.Message}");
                }
            }
        }

        public void Stop()
        {
            udpManager.Close();
            Console.WriteLine("[Network] Servidor encerrado.");
        }
    }
}
