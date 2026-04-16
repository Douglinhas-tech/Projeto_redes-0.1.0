using ConsoleApp1.Auxiliares;
using JoltPhysicsSharp;
using System.Collections.Concurrent;
using System.Numerics;

namespace Server1._2.ENGINE
{
    /// <summary>
    /// Wrapper de alto nível para o Jolt Physics.
    /// Responsável pela inicialização do sistema, gerenciamento do ciclo de vida dos corpos
    /// e despacho de eventos de colisão/ativação.
    /// </summary>
    public class EngineJolt
    {
        #region CONFIGURATIONS & CONSTANTS
        // Limites de alocação de memória do Jolt. 
        // Em um servidor autoritativo, esses valores definem o teto de entidades físicas.
        private const int MaxBodies = 65536;
        private const int MaxBodyPairs = 65536;
        private const int MaxContactConstraints = 65536;
        private const int NumBodyMutexes = 0; // 0 usa o lock padrão para economia de recursos

        /// <summary> Camadas de colisão lógica (Object Layers). </summary>
        public static class Layers
        {
            public static readonly ObjectLayer NonMoving = 0; // Ex: Static Mesh, Terreno
            public static readonly ObjectLayer Moving = 1;    // Ex: Players, Projéteis, NPCs
        };

        /// <summary> Camadas de Broadphase (otimização de busca espacial). </summary>
        protected static class BroadPhaseLayers
        {
            public static readonly BroadPhaseLayer NonMoving = 0;
            public static readonly BroadPhaseLayer Moving = 1;
        };
        #endregion

        #region PRIVATE FIELDS
        protected PhysicsSystemSettings _settings;

        /// <summary> 
        /// Mantém referências fortes às instâncias de 'Body'. 
        /// O JoltPhysicsSharp é um wrapper C++: se o objeto C# for coletado pelo GC, 
        /// o ponteiro nativo pode se tornar inválido.
        /// </summary>
        private readonly List<Body> _bodies = new();
        private readonly object _bodiesLock = new();

        /// <summary> 
        /// Rastreia apenas corpos que não estão em "Sleeping" (Dormindo). 
        /// Essencial para o Broadcaster enviar apenas o que realmente mudou na rede.
        /// </summary>
        private readonly ConcurrentDictionary<BodyID, byte> _activeBodies = new();
        #endregion

        #region PROPERTIES
        /// <summary> Gerencia o escalonamento de tarefas em múltiplas threads para a física. </summary>
        public JobSystem JobSystem { get; private set; }

        /// <summary> O núcleo do motor físico Jolt. </summary>
        public PhysicsSystem? System { get; private set; }

        /// <summary> Interface principal para manipular corpos (Posição, Velocidade, Add/Remove). </summary>
        public BodyInterface BodyInterface => System!.BodyInterface;

        /// <summary> Usada para travar corpos durante leituras/escritas complexas e evitar Race Conditions. </summary>
        public BodyLockInterface BodyLockInterface => System!.BodyLockInterface;
        #endregion

        #region LIFECYCLE
        /// <summary>
        /// Construtor: Prepara as configurações e o sistema de jobs (multi-threading).
        /// </summary>
        public EngineJolt()
        {
            _settings = new PhysicsSystemSettings()
            {
                MaxBodies = MaxBodies,
                MaxBodyPairs = MaxBodyPairs,
                MaxContactConstraints = MaxContactConstraints,
                NumBodyMutexes = NumBodyMutexes,
            };

            // Configuração do Multi-threading para a física
            JobSystemThreadPoolConfig config = new JobSystemThreadPoolConfig
            {
                maxJobs = 2048,
                maxBarriers = 16,
                numThreads = Environment.ProcessorCount - 1, // Reserva 1 thread para o loop de rede/OS
            };
            JobSystem = new JobSystemThreadPool(in config);
        }
        /// <summary> Configura filtros, gravidade e callbacks de eventos. </summary>
        public void Initialize()
        {
            SetupCollisionFiltering();
            System = new PhysicsSystem(_settings);

            // Gravidade padrão da Terra em unidades Jolt (metros por segundo ao quadrado)
            System.Gravity = new Vector3(0, -9.81f, 0);

            // Inscrição de Handlers nativos para monitorar colisões e estado dos corpos
            System.OnContactValidate += OnContactValidate;
            System.OnContactAdded += OnContactAdded;
            System.OnContactRemoved += OnContactRemoved;
            System.OnBodyActivated += OnBodyActivated;
            System.OnBodyDeactivated += OnBodyDeactivated;

            // Criação automática do chão estático do mundo
            CreateFloor();
        }
        #endregion

        #region UPDATE MANAGEMENT
        /// <summary> 
        /// Avança a simulação no tempo.
        /// Chamado pelo WorldKernel dentro do acumulador de tempo fixo (FixedUpdate).
        /// </summary>
        /// <param name="deltaTime">Tempo fixo (ex: 1/60s ou 1/120s).</param>
        public void Step(float deltaTime)
        {
            // Usamos 2 sub-passos (collision steps) para garantir estabilidade em colisões rápidas
            System?.Update(deltaTime, 2, JobSystem);
        }
        #endregion

        #region BODY MANAGEMENT
        /// <summary> Cria um plano ou caixa estática para servir de chão e impedir queda infinita. </summary>
        private void CreateFloor()
        {
            // Caixa de 100x100 metros (50 de extensão para cada lado) e 2 metros de espessura
            var floorShape = new BoxShape(new Vector3(50, 1, 50));
            var floorSettings = new BodyCreationSettings(
                floorShape,
                new Vector3(0, -1, 0), // Centralizado em Y=-1 para que o topo fique exatamente em Y=0
                Quaternion.Identity,
                MotionType.Static,
                Layers.NonMoving
            );

            var floorBody = BodyInterface.CreateBody(floorSettings);
            BodyInterface.AddBody(floorBody.ID, Activation.DontActivate);

            lock (_bodiesLock) { _bodies.Add(floorBody); }
            Console.WriteLine("[Physics] World Static Floor Ready.");
        }

        /// <summary>
        /// Cria um personagem virtual (Kinematic) que não sofre forças físicas diretas,
        /// mas resolve colisões manualmente via código. Ideal para players.
        /// </summary>
        public CharacterVirtual CreatePlayerCharacter(uint id, Vector3 initialPosition)
        {
            var settings = new CharacterVirtualSettings
            {
                Shape = new CapsuleShape(0.5f, 0.5f), // Raio e metade da altura
                SupportingVolume = new Plane(Vector3.UnitY, -0.9f),
                MaxSlopeAngle = 45.0f * (MathF.PI / 180.0f),
                Mass = 80.0f,
                CharacterPadding = 0.02f
            };

            var character = new CharacterVirtual(
                settings,
                initialPosition,
                Quaternion.Identity,
                UserDataHelper.Pack(ObjType.Player, id), // Identificador único no UserData
                System
            );

            // Adiciona o corpo interno do personagem ao sistema para que outros o vejam
            BodyInterface.AddBody(character.InnerBodyID, Activation.Activate);

            return character;
        }

        /// <summary> Método genérico para criar e registrar qualquer corpo no sistema. </summary>
        public BodyID CreateBody(BodyCreationSettings settings, Activation activation = Activation.Activate)
        {
            var body = BodyInterface.CreateBody(settings);
            BodyInterface.AddBody(body.ID, activation);

            lock (_bodiesLock) { _bodies.Add(body); }

            // Se o corpo começar ativo, adicionamos ao dicionário de corpos ativos
            if (activation == Activation.Activate)
                _activeBodies.TryAdd(body.ID, 0);

            return body.ID;
        }

        /// <summary> Remove o corpo do mundo físico e limpa referências para o Garbage Collector. </summary>
        public void DestroyBody(BodyID id)
        {
            if (id.IsInvalid) return;

            _activeBodies.TryRemove(id, out _);

            lock (_bodiesLock)
            {
                var body = _bodies.Find(b => b.ID == id);
                if (body != null)
                {
                    BodyInterface.RemoveBody(id);
                    BodyInterface.DestroyBody(id);
                    _bodies.Remove(body);
                }
            }
        }
        #endregion

        #region QUERIES
        /// <summary> Retorna a lista de IDs de corpos que estão em movimento/ativos. </summary>
        public IEnumerable<BodyID> GetActiveBodyIDs() => _activeBodies.Keys;

        /// <summary> Retorna a lista de IDs de todos os corpos registrados. </summary>
        public IEnumerable<BodyID> GetAllBodyIDs() => _bodies.Select(b => b.ID);
        #endregion

        #region COLLISION FILTERING
        /// <summary>
        /// Define as regras de quem colide com quem (Matriz de colisão). 
        /// Crucial para performance: evita que o Jolt cheque colisões desnecessárias (ex: cenário vs cenário).
        /// </summary>
        protected virtual void SetupCollisionFiltering()
        {
            // 1. Filtro de Camadas de Objetos
            // Define quais camadas de objetos podem interagir entre si.
            ObjectLayerPairFilterTable objectLayerPairFilter = new(2);
            objectLayerPairFilter.EnableCollision(Layers.Moving, Layers.NonMoving); // Dinâmico vs Estático
            objectLayerPairFilter.EnableCollision(Layers.Moving, Layers.Moving);    // Dinâmico vs Dinâmico

            // 2. Mapeamento para Broadphase
            // Agrupa ObjectLayers em camadas de busca rápida (BroadPhase).
            BroadPhaseLayerInterfaceTable broadPhaseLayerInterface = new(2, 2);
            broadPhaseLayerInterface.MapObjectToBroadPhaseLayer(Layers.NonMoving, BroadPhaseLayers.NonMoving);
            broadPhaseLayerInterface.MapObjectToBroadPhaseLayer(Layers.Moving, BroadPhaseLayers.Moving);

            // 3. Filtro de Broadphase vs Objetos
            // Regra final que cruza a busca espacial com as camadas de colisão.
            ObjectVsBroadPhaseLayerFilterTable objectVsBroadPhaseLayerFilter = new(broadPhaseLayerInterface, 2, objectLayerPairFilter, 2);

            _settings.ObjectLayerPairFilter = objectLayerPairFilter;
            _settings.BroadPhaseLayerInterface = broadPhaseLayerInterface;
            _settings.ObjectVsBroadPhaseLayerFilter = objectVsBroadPhaseLayerFilter;
        }
        #endregion

        #region JOLT CALLBACKS
        // Callbacks disparados pelo motor nativo quando ocorrem eventos físicos.

        protected virtual void OnBodyActivated(PhysicsSystem system, in BodyID bodyID, ulong bodyUserData)
            => _activeBodies.TryAdd(bodyID, 0);

        protected virtual void OnBodyDeactivated(PhysicsSystem system, in BodyID bodyID, ulong bodyUserData)
            => _activeBodies.TryRemove(bodyID, out _);

        /// <summary> Determina se um contato deve ser processado ou ignorado. </summary>
        protected virtual ValidateResult OnContactValidate(PhysicsSystem system, in Body body1, in Body body2, RVector3 baseOffset, in CollideShapeResult collisionResult)
            => ValidateResult.AcceptAllContactsForThisBodyPair;

        protected virtual void OnContactAdded(PhysicsSystem system, in Body body1, in Body body2, in ContactManifold manifold, in ContactSettings settings) { }
        protected virtual void OnContactRemoved(PhysicsSystem system, ref SubShapeIDPair subShapePair) { }
        #endregion
    }
}