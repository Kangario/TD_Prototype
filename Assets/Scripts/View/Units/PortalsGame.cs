using Game.Logic;
using UnityEngine;

namespace Game.View
{
    public sealed class PortalsGame : BuildingGame
    {
        [SerializeField, Min(0.01f)] private double intervalSeconds = 3;
        [SerializeField] private EnemyPath path;

        public Portal Portal => (Portal)Entity;

        protected override Buildings CreateBuilding(Room room, Cell cell, Stats stats, int size)
        {
            var roster = new EnemyType[Units.Count];
            for (int i = 0; i < roster.Length; i++)
                roster[i] = new EnemyType(Units[i].Stats, Units[i].energyCost,
                    Units[i].firstWave, Units[i].halfBudget, Units[i].isBeast);

            var portal = room.SpawnPortal($"{name}-{cell.X}-{cell.Y}", cell, stats, intervalSeconds, roster, size);
            if (path != null)
                portal.SetRoute(path.ReadPoints(Grid));
            portal.EnemySpawned += ShowUnit;
            return portal;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (Portal != null)
                Portal.EnemySpawned -= ShowUnit;
        }
    }
}
