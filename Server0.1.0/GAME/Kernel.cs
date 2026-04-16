using JoltPhysicsSharp;
using Server1._2.ENGINE;
using Server1._2.NETWORK;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using static Server1._2.ENGINE.EngineJolt;

namespace Server1._2.GAME
{
    public class Kernel
    {
        private readonly ConcurrentDictionary<uint, Player> players = new ConcurrentDictionary<uint, Player>();
        private readonly EngineJolt engine;
        private readonly GridManager gridManager;
        private readonly InterestManager interestManager;
        private readonly Network server;
        public readonly NetworkBroadcaster broadcaster;

        public ulong CurrentTick { get; private set; } = 0;
        private double _accumulator = 0.0;
        private const float FixedDeltaTime = 1.0f / 60.0f;
        private const float MaxAccumulator = 0.25f;


        public Kernel()
        {
            if (Foundation.Init())
            {
                engine = new EngineJolt();
                engine.Initialize();
            }
            else
            {
                Console.WriteLine("[Kernel] Falha na alocação de memoria.");
                return;
            }
            server = new Network(this);
            gridManager = new GridManager(50, 40, 40, 600);
            interestManager = new InterestManager(gridManager, 100f, 300); // Validar quantidade de instancias não esquecer em douglas...
            broadcaster = new NetworkBroadcaster(server, interestManager);
        }
        public void Update(float stepTime)
        {
            _accumulator += stepTime;
            if (_accumulator > MaxAccumulator) _accumulator = MaxAccumulator;

            while (_accumulator >= FixedDeltaTime)
            {
                // 1. PREPARAÇÃO (Input)
                foreach (var player in players.Values)
                {
                    player.PreparePhysicsTick();
                }

                // 2. FÍSICA GLOBAL (Jolt)
                engine.Step(FixedDeltaTime);

                // 3. LÓGICA DE PERSONAGEM (Virtual Character)
                foreach (var player in players.Values)  player.PhysicsUpdate(FixedDeltaTime);

                CurrentTick++;

                // 4. ATUALIZAÇÃO ESPACIAL E REDE (30Hz)
                if (CurrentTick % 2 == 0)
                {
                    //Grid com as novas posições da física
                    UpdateSpatialGrid();
                    //broadcast que usará o Grid recém-montado
                    NetworkTick();
                }

                // 4. ATUALIZAÇÃO ESPACIAL E REDE (1Hz)
                if (CurrentTick % 60 == 0)
                {
                    Console.WriteLine($"[Kernel] FPS: {1 / FixedDeltaTime:F0} | Players: {players.Count}");
                    ProcessTimeouts();
                }

                _accumulator -= FixedDeltaTime;
            }
        }
        private void UpdateSpatialGrid()
        {
            gridManager.Clear();
            foreach (var p in players.Values)
            {
                gridManager.AddEntity(p.ID, p.character.Position);
            }
        }
        public void NetworkTick()
        {
            broadcaster.Broadcast(players, CurrentTick);
        }
        public bool CreatePlayer(Player player)
        {
            try
            {
                if (players.TryGetValue(player.ID, out var oldPlayer))
                {
                    oldPlayer.character.Dispose();
                    players.TryRemove(oldPlayer.ID, out _);
                }

                if (players.TryAdd(player.ID, player))
                {
                    var character = engine.CreatePlayerCharacter(player.ID, new Vector3(3, 10, 3));
                    player.character = character;
                    player.controller = new CharacterController(character, engine.System);
                    return true;
                }
                else
                    return false;
            }
            catch (Exception e) { Console.WriteLine($"[Kernel] Falha na criação do personagem{player.ID}:{e}"); }
            return false;
        }
        private void ProcessTimeouts()
        {
            server.clientHandler.CheckTimeouts(CurrentTick, 360, (id) =>
            {
                if (players.TryGetValue(id, out var player))
                {
                    player.character.Dispose();
                    players.TryRemove(id, out _);
                    Console.WriteLine($"[Kernel] Player {id} removido por timeout.");
                }
            }
            );
        }
    }
}
