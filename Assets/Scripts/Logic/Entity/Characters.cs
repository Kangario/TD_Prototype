namespace Game.Logic
{
    public sealed class Characters : MobileEntity
    {
        private readonly DistanceCombat ranged = new DistanceCombat();
        public WeaponType Weapon { get; private set; }
        public bool Unarmed { get; private set; }
        public event System.Action<WeaponType> WeaponChanged;

        internal void SetWeapon(WeaponType type)
        {
            Weapon = type;
            Unarmed = type == WeaponType.None;
            ChangeCombat(type.Ranged() ? ranged : base.DefaultCombat(Stats),type.Reach());
            if (Unarmed)
            {
                Engagement.Disarm();
                Abilities.Status.Interrupt();
            }
            WeaponChanged?.Invoke(type);
        }

        public CharacterProgression Progression { get; }

        internal Characters(Room room) : base(room) => Progression = new CharacterProgression(this);

        internal override void Release()
        {
            WeaponChanged = null;
            Weapon = WeaponType.None;
            Unarmed = false;
            Progression.Reset();
            base.Release();
        }

        internal void TryHeal()
        {
            if (Abilities.UsesBasicSkills && Stats.Health < Stats.MaxHealth)
                UseSkill(1, this);
        }

        internal void TryAttackSkill(BaseEntity target) => UseSkill(0, target);
    }
}
