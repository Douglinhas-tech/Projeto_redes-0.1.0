using JoltPhysicsSharp;
using System.Net;
using System.Numerics;

namespace Server1._2.GAME
{
    public class Player
    {
        // Player data
        public IPEndPoint? IPEndPoint { get; set; }
        public uint ID { get; set; }

        // Status 
        public string? Name = "";
        public uint Level = 0;
        public float Health;
        public float Mana;
        public float Speed;

        // Character Stats
        public float STA; // Stamina
        public float INT; // Inteligencia
        public float STR; // Força
        public float DEX; // Destreza
        public float FAI; // Fé

        // Engine data
        public ulong LastTick { get; set; }
        public ulong LastProcessedInputTick { get; set; }

        /// <summary>
        /// Flag que indica se o estado do player mudou e precisa ser enviado via rede.
        /// </summary>
        public bool IsDirty { get; set; } = false;

        // Mantemos uma referência para os dados de rotação/input usados pelo Broadcaster
        public PlayerInput LastInput { get; } = new PlayerInput();
        public HashSet<uint> KnownPlayers = new();

        public CharacterVirtual character;
        public CharacterController controller;

        // --- SISTEMA DE INPUT SEM ALOCAÇÃO (GC FREE) ---

        private readonly PlayerInput _pendingInput = new PlayerInput();
        private readonly PlayerInput _activeInput = new PlayerInput();
        private readonly object _inputLock = new object();

        public void OnInputReceived(PlayerInput incoming)
        {
            if (incoming == null) return;

            lock (_inputLock)
            {
                _pendingInput.Tick = incoming.Tick;
                _pendingInput.MoveX = incoming.MoveX;
                _pendingInput.MoveZ = incoming.MoveZ;
                _pendingInput.MouseYaw = incoming.MouseYaw;
                _pendingInput.Jump = incoming.Jump;
            }
        }

        public void PreparePhysicsTick()
        {
            lock (_inputLock)
            {
                // Detecta se o Input mudou em relação ao tick anterior (Intenção/Animação)
                if (_activeInput.MoveX != _pendingInput.MoveX ||
                    _activeInput.MoveZ != _pendingInput.MoveZ ||
                    _activeInput.MouseYaw != _pendingInput.MouseYaw ||
                    _activeInput.Jump != _pendingInput.Jump)
                {
                    IsDirty = true;
                }

                _activeInput.Tick = _pendingInput.Tick;
                _activeInput.MoveX = _pendingInput.MoveX;
                _activeInput.MoveZ = _pendingInput.MoveZ;
                _activeInput.MouseYaw = _pendingInput.MouseYaw;
                _activeInput.Jump = _pendingInput.Jump;

                this.LastProcessedInputTick = _activeInput.Tick;
                this.LastInput.MouseYaw = _activeInput.MouseYaw;
            }
        }

        public void PhysicsUpdate(float deltaTime)
        {
            if (controller == null) return;

            // 1. Guardamos a posição antes da simulação física
            Vector3 positionBefore = character.Position;

            // 2. Jolt processa a física
            controller.Update(
                deltaTime,
                _activeInput.MoveX,
                _activeInput.MoveZ,
                _activeInput.Jump,
                _activeInput.MouseYaw
            );

            // 3. Verificação de Mudança Física (Ex: Gravidade, Colisão ou Movimento Real)
            // Se a posição mudou mais que um pequeno limiar, marcamos como Dirty
            if (Vector3.DistanceSquared(positionBefore, character.Position) > 0.0001f)
            {
                IsDirty = true;
            }

            // 4. Verificação de Intenção (Mesmo que a posição não mude, se ele estiver "tentando" andar)
            // Isso garante que a animação de corrida continue se ele estiver contra uma parede.
            if (_activeInput.MoveX != 0 || _activeInput.MoveZ != 0)
            {
                IsDirty = true;
            }
        }

        public Vector3 GetPosition() => character?.Position ?? Vector3.Zero;

        /// <summary>
        /// Expõe o input atual para que o Broadcaster possa enviar a "intenção" no snapshot.
        /// </summary>
        public PlayerInput GetActiveInput() => _activeInput;
    }
}