
using System.Collections.Concurrent;
using System.Numerics;

namespace Server1._2.GAME
{
    public class InterestResult
    {
        public readonly List<uint> Enters = new(32);
        public readonly List<uint> Stays = new(64);
        public readonly List<uint> Leaves = new(16);

        /// <summary>
        /// Limpa as listas sem deletar os arrays internos (reuso de memória).
        /// </summary>
        public void Clear()
        {
            Enters.Clear();
            Stays.Clear();
            Leaves.Clear();
        }
    }

    public class InterestManager
    {
        private readonly GridManager _grid;
        private readonly float _sqrViewDistance;
        private readonly float _viewDistance;

        // Cache para evitar alocação de HashSet no loop.
        private readonly HashSet<uint> _foundBuffer = new();

        // Piscina de objetos para evitar 'new InterestResult()'
        private readonly Stack<InterestResult> _pool = new();

        public InterestManager(GridManager grid, float viewDistance, int playerCount)
        {
            _grid = grid;
            _viewDistance = viewDistance;
            _sqrViewDistance = viewDistance * viewDistance;

            // Pré-aloca o pool para aguentar o pico de jogadores (ex: 1500)
            for (int i = 0; i < playerCount; i++)
            {
                _pool.Push(new InterestResult());
            }
        }
        public InterestResult AcquireResult()
        {
            var res = _pool.Count > 0 ? _pool.Pop() : new InterestResult();
            res.Clear();
            return res;
        }

        /// <summary>
        /// Devolve o InterestResult para o pool após o uso.
        /// </summary>
        public void ReleaseResult(InterestResult result)
        {
            _pool.Push(result);
        }

        public void UpdateInterest(Player observer, ConcurrentDictionary<uint, Player> allPlayers, InterestResult result)
        {
            var observerPos = observer.character.Position;
            var observerId = observer.ID;

            _foundBuffer.Clear();

            // 1. BUSCA ESPACIAL (GRID + CÍRCULO)
            // Usamos _viewDistance puro para o Grid e _sqrViewDistance para o cálculo preciso
            _grid.QueryNearby(observerPos, _viewDistance, (neighborId) =>
            {
                if (neighborId == observerId) return;

                if (allPlayers.TryGetValue(neighborId, out var neighbor))
                {
                    Vector3 neighborPos = neighbor.character.Position;

                    // Pitágoras otimizado (sem Raiz Quadrada)
                    float dx = observerPos.X - neighborPos.X;
                    float dz = observerPos.Z - neighborPos.Z;
                    float distSq = (dx * dx) + (dz * dz);

                    if (distSq <= _sqrViewDistance)
                    {
                        _foundBuffer.Add(neighborId);

                        // Lógica de "Memória" do Jogador
                        if (observer.KnownPlayers.Add(neighborId))
                        {
                            result.Enters.Add(neighborId);
                        }
                        else
                        {
                            result.Stays.Add(neighborId);
                        }
                    }
                }
            });
            foreach (uint knownId in observer.KnownPlayers)
            {
                if (!_foundBuffer.Contains(knownId))
                {
                    result.Leaves.Add(knownId);
                }
            }
            // 3. LIMPEZA DO ESTADO NO JOGADOR
            // Usamos for em vez de foreach em listas de Leaves para evitar alocações de Enumerator
            for (int i = 0; i < result.Leaves.Count; i++)
            {
                observer.KnownPlayers.Remove(result.Leaves[i]);
            }
        }
    }
}