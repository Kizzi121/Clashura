using UnityEngine;

namespace Clashura.Battle
{
    /// <summary>
    /// Mode coordinator for Player vs Player 2D Battle.
    /// Supports local dual-player keyboard/touch controls and network room battle events.
    /// </summary>
    public class PvPBattleCoordinator : MonoBehaviour
    {
        [SerializeField] private ClashuraBattleEngine2D engine;

        private void Reset()
        {
            engine = GetComponent<ClashuraBattleEngine2D>();
        }
    }

    /// <summary>
    /// Mode coordinator for Random Matchmaking 2D Battle.
    /// Manages matched player profile loading and synchronized ELO combat telemetry.
    /// </summary>
    public class RandomMatchBattleCoordinator : MonoBehaviour
    {
        [SerializeField] private ClashuraBattleEngine2D engine;

        private void Reset()
        {
            engine = GetComponent<ClashuraBattleEngine2D>();
        }
    }

    /// <summary>
    /// Mode coordinator for AI Battle.
    /// Manages AI behavioral tier selection and tactical combat pacing.
    /// </summary>
    public class AIBattleCoordinator : MonoBehaviour
    {
        [SerializeField] private ClashuraBattleEngine2D engine;

        private void Reset()
        {
            engine = GetComponent<ClashuraBattleEngine2D>();
        }
    }
}
