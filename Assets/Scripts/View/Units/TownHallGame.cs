using Game.Logic;
using UnityEngine;

namespace Game.View
{
    public sealed class TownHallGame : BuildingGame
    {
        [SerializeField] private UnitAnimationSet unarmedAnimations;
        [SerializeField] private UnitAnimationSet swordAnimations;
        [SerializeField] private UnitAnimationSet bowAnimations;
        [SerializeField] private UnitAnimationSet staffAnimations;

        internal UnitAnimationSet Animations(WeaponType weapon) => weapon switch
        {
            WeaponType.Sword => swordAnimations,
            WeaponType.Bow => bowAnimations,
            WeaponType.Staff => staffAnimations,
            _ => unarmedAnimations
        };

        private long hires;

        public TownHall TownHall => (TownHall)Entity;

        protected override Buildings CreateBuilding(Room room, Cell cell, Stats stats, int size)
        {
            return room.SpawnTownHall($"{name}-{cell.X}-{cell.Y}", cell, stats, size);
        }

        internal override GameObject CreateModel(int index, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            var instance = base.CreateModel(index, position, rotation, parent);
            if (unarmedAnimations && instance.TryGetComponent(out UnitAnimator animator))
                animator.SetAnimationSet(unarmedAnimations);
            return instance;
        }

        public Characters Hire()
        {
            if (!CanOpen || Units.Count == 0)
                return null;

            var unit = Units[0];
            Characters character = TownHall.Hire($"{TownHall.Id}-{unit.title}-{hires + 1}", unit.Stats);
            if (character != null)
            {
                hires++;
                ShowUnit(character, 0);
            }
            return character;
        }
    }
}
